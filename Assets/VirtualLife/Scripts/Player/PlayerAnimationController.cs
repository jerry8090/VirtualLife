using System.Collections.Generic;
using UnityEngine;

namespace VirtualLife.Player
{
    /// <summary>
    /// Drives Animator parameters from PlayerState. Fully optional: with no Animator, no controller
    /// or missing parameters it quietly does nothing, so the player stays playable with a plain capsule.
    /// Parameters: Speed (normalised 0 / 0.5 / 1), IsGrounded, VerticalVelocity, IsFalling (+ triggers Jump, Land).
    /// Air states are debounced so tiny drops (curbs, steps) never leave the Animator stuck in a fall pose.
    /// </summary>
    public sealed class PlayerAnimationController : MonoBehaviour
    {
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private Animator animator;
        [SerializeField] private float speedDampTime = 0.08f;
        [Tooltip("Seconds airborne before IsGrounded=false / IsFalling=true are reported to the Animator.")]
        [SerializeField] private float airAnimDelay = 0.12f;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int GroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int VerticalHash = Animator.StringToHash("VerticalVelocity");
        private static readonly int FallingHash = Animator.StringToHash("IsFalling");
        private static readonly int JumpHash = Animator.StringToHash("Jump");
        private static readonly int LandHash = Animator.StringToHash("Land");

        private readonly HashSet<int> available = new();
        private bool active, wasGrounded = true, jumpedInAir, fallStarted;
        private float airTime;
        private int jumpFrame = -1;

        private void Awake()
        {
            if (animator == null)
            {
                foreach (Animator a in GetComponentsInChildren<Animator>(true))
                    if (a.enabled && a.runtimeAnimatorController != null) { animator = a; break; }
            }
            if (animator == null || animator.runtimeAnimatorController == null) return;

            // The CharacterController owns world movement; animation must never displace the character.
            if (animator.applyRootMotion)
            {
                Debug.LogWarning("[Player] Animator had Apply Root Motion enabled; disabling it (movement is controlled by PlayerMovement).", animator);
                animator.applyRootMotion = false;
            }
            foreach (AnimatorControllerParameter p in animator.parameters) available.Add(p.nameHash);
            active = available.Count > 0;
        }

        private void OnEnable() { if (movement != null) movement.Jumped += OnJumped; }
        private void OnDisable() { if (movement != null) movement.Jumped -= OnJumped; }

        public void Tick(PlayerState state, float dt)
        {
            if (!active) return;

            bool grounded = state.IsGrounded;
            if (grounded)
            {
                // Landed after a jump or a real fall: always fire Land (any impact), so controllers waiting on it never stick.
                if (!wasGrounded && (jumpedInAir || fallStarted) && available.Contains(LandHash)) animator.SetTrigger(LandHash);
                if (Time.frameCount != jumpFrame) { airTime = 0f; jumpedInAir = false; fallStarted = false; }
            }
            else airTime += dt;

            bool airborneLong = !grounded && airTime > airAnimDelay;
            bool falling = airborneLong && state.VerticalVelocity < -0.5f;
            if (falling) fallStarted = true;

            if (available.Contains(SpeedHash)) animator.SetFloat(SpeedHash, ToBlendValue(state.HorizontalSpeed), speedDampTime, dt);
            if (available.Contains(GroundedHash)) animator.SetBool(GroundedHash, !airborneLong);
            if (available.Contains(VerticalHash)) animator.SetFloat(VerticalHash, state.VerticalVelocity);
            if (available.Contains(FallingHash)) animator.SetBool(FallingHash, falling);

            wasGrounded = grounded;
        }

        /// <summary>
        /// Converts real speed (m/s) to the blend-tree scale: 0 = Idle, 0.5 = Walking, 1 = Running.
        /// Based on the configured walk/sprint speeds, so only actually sprinting can reach Running.
        /// </summary>
        private float ToBlendValue(float speed)
        {
            if (speed <= 0.05f) return 0f;
            PlayerConfig cfg = movement != null ? movement.Config : null;
            if (cfg == null) return 0.5f;
            float walk = Mathf.Max(0.01f, cfg.WalkSpeed);
            float run = Mathf.Max(walk + 0.01f, cfg.SprintSpeed);
            if (speed <= walk) return 0.5f * speed / walk;
            return Mathf.Clamp01(0.5f + 0.5f * (speed - walk) / (run - walk));
        }

        private void OnJumped()
        {
            if (!active) return;
            jumpedInAir = true; jumpFrame = Time.frameCount;
            if (available.Contains(LandHash)) animator.ResetTrigger(LandHash);
            if (available.Contains(JumpHash)) animator.SetTrigger(JumpHash);
        }
    }
}
