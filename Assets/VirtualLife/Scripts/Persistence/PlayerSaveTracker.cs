using UnityEngine;
using VirtualLife.Player;

namespace VirtualLife.Persistence
{
    /// <summary>
    /// Added at runtime to the player (no prefab edit). Remembers the last position where the player was
    /// grounded and above the kill plane, so airborne/falling/out-of-world frames are never saved.
    /// Two assignments per grounded frame; no allocations.
    /// </summary>
    public sealed class PlayerSaveTracker : MonoBehaviour
    {
        private PlayerMovement movement;
        public Vector3 Position { get; private set; }
        public float Yaw { get; private set; }
        public bool HasValid { get; private set; }

        public void Init(PlayerMovement m, Vector3 spawnPosition, float spawnYaw)
        {
            movement = m; Position = spawnPosition; Yaw = spawnYaw; HasValid = true;
        }

        private void Update()
        {
            if (movement == null || !movement.IsGrounded) return;
            Vector3 p = transform.position;
            if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z)) return;
            float kill = movement.Config != null ? movement.Config.KillPlaneY : -20f;
            if (p.y < kill + 1f) return;
            Position = p; Yaw = transform.eulerAngles.y; HasValid = true;
        }
    }
}
