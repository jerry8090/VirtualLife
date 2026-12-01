using UnityEngine;

namespace VirtualLife.Player
{
    /// <summary>
    /// VISUAL-ONLY foot/ground alignment. The CharacterController keeps ownership of the player's real
    /// position; this nudges only the visual model's height so the lowest foot touches the actual surface
    /// under it. That removes floating (CharacterController skin gap, clip root height) and sinking
    /// (crouching landing clips) regardless of pose, without scaling the model or touching physics.
    /// It does nothing while airborne and never changes gameplay position.
    /// </summary>
    public sealed class PlayerFootAligner : MonoBehaviour
    {
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private Animator animator;
        [Tooltip("The transform that is raised/lowered (usually Visuals/AvatarModel).")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private LayerMask groundMask = ~(1 << 2); // everything except Ignore Raycast
        [Tooltip("Distance from the Toes bone down to the sole of the shoe.")]
        [SerializeField] private float toeSoleOffset = 0.03f;
        [Tooltip("Used only if the avatar has no Toes bones (Foot bone = ankle).")]
        [SerializeField] private float footSoleOffset = 0.09f;
        [SerializeField] private float maxOffset = 0.35f;
        [SerializeField] private float raiseSmoothTime = 0.05f;   // fix sinking quickly
        [SerializeField] private float lowerSmoothTime = 0.25f;   // lower slowly (ignores run-cycle flight phases)
        [SerializeField] private float deadZone = 0.004f;
        [Tooltip("Logs foot gap / offset twice a second (diagnostics).")]
        [SerializeField] private bool logDiagnostics;

        private static readonly RaycastHit[] Hits = new RaycastHit[6];
        private Transform leftFoot, rightFoot;
        private bool usingToes;
        private Vector3 baseLocalPosition;
        private float offset, velocity, nextLog;

        public float CurrentOffset => offset;

        private void Awake()
        {
            if (movement == null) movement = GetComponentInParent<PlayerMovement>();
            if (animator == null)
                foreach (Animator a in GetComponentsInChildren<Animator>(true))
                    if (a.enabled && a.isHuman) { animator = a; break; }
            if (animator == null || !animator.isHuman) { enabled = false; return; }
            if (visualRoot == null) visualRoot = animator.transform.parent != null ? animator.transform.parent : animator.transform;

            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightToes);
            usingToes = leftFoot != null && rightFoot != null;
            if (!usingToes)
            {
                leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }
            if (leftFoot == null || rightFoot == null) { enabled = false; return; }
            baseLocalPosition = visualRoot.localPosition;
        }

        /// <summary>Disable while the avatar is posed by something else (e.g. sitting) and restore the base height.</summary>
        public void SetAlignmentActive(bool value)
        {
            enabled = value;
            if (!value && visualRoot != null) { offset = 0f; velocity = 0f; visualRoot.localPosition = baseLocalPosition; }
        }

        // LateUpdate runs after the Animator has posed the bones this frame.
        private void LateUpdate()
        {
            if (movement != null && !movement.IsGrounded) return; // hold the last offset while airborne

            float gap = MeasureGap();
            if (float.IsNaN(gap)) return;

            float target = Mathf.Clamp(offset - gap, -maxOffset, maxOffset);
            if (Mathf.Abs(target - offset) > deadZone)
            {
                float smooth = target < offset ? lowerSmoothTime : raiseSmoothTime;
                offset = Mathf.SmoothDamp(offset, target, ref velocity, smooth);
                visualRoot.localPosition = baseLocalPosition + Vector3.up * offset;
            }

            if (logDiagnostics && Time.unscaledTime >= nextLog)
            {
                nextLog = Time.unscaledTime + 0.5f;
                var clips = animator.GetCurrentAnimatorClipInfo(0);
                Debug.Log($"[Foot] gap {gap:0.000} m, offset {offset:0.000} m, clip {(clips.Length > 0 ? clips[0].clip.name : "none")}");
            }
        }

        /// <summary>Smallest distance between a sole and the surface directly under it (negative = sunk in).</summary>
        private float MeasureGap()
        {
            float best = float.PositiveInfinity;
            float sole = usingToes ? toeSoleOffset : footSoleOffset;
            foreach (Transform foot in new[] { leftFoot, rightFoot })
            {
                Vector3 p = foot.position;
                int count = Physics.RaycastNonAlloc(new Vector3(p.x, p.y + 0.6f, p.z), Vector3.down, Hits, 2.1f, groundMask, QueryTriggerInteraction.Ignore);
                float groundY = float.NegativeInfinity;
                for (int i = 0; i < count; i++)
                {
                    if (Hits[i].collider.transform.IsChildOf(transform.root)) continue; // ignore the player itself
                    if (Hits[i].point.y > groundY) groundY = Hits[i].point.y;            // highest surface under the foot
                }
                if (groundY == float.NegativeInfinity) continue;
                best = Mathf.Min(best, (p.y - sole) - groundY);
            }
            return float.IsPositiveInfinity(best) ? float.NaN : best;
        }
    }
}
