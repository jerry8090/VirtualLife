using UnityEngine;

namespace VirtualLife.Persistence
{
    /// <summary>
    /// Checks a saved position against the live scene. Generic on purpose (no hard-coded map size):
    /// the point must be inside the play-area walls, have ground just below it, and not overlap solids.
    /// </summary>
    public static class SpawnValidator
    {
        private const int IgnoreRaycastLayer = 2;                 // invisible PlayAreaBoundary walls live here
        private const int GroundMask = ~(1 << IgnoreRaycastLayer);
        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private static readonly Collider[] Overlaps = new Collider[16];

        public static bool TryValidate(Vector3 saved, Vector3 knownInsidePoint, Transform ignoreRoot, out Vector3 safe, out string reason)
        {
            safe = saved; reason = null;
            if (float.IsNaN(saved.x) || float.IsNaN(saved.y) || float.IsNaN(saved.z) ||
                float.IsInfinity(saved.x) || float.IsInfinity(saved.y) || float.IsInfinity(saved.z))
            { reason = "position is not finite"; return false; }

            // Saved point must not be beyond the boundary walls (line from a known-good point to it crosses a wall).
            if (Physics.Linecast(knownInsidePoint + Vector3.up, saved + Vector3.up, 1 << IgnoreRaycastLayer, QueryTriggerInteraction.Ignore))
            { reason = "outside the play-area boundary"; return false; }

            // Ground must exist close below (rejects underground and high-in-the-air positions).
            int n = Physics.RaycastNonAlloc(saved + Vector3.up, Vector3.down, Hits, 7f, GroundMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; bool found = false; Vector3 point = default;
            for (int i = 0; i < n; i++)
            {
                if (IsOwn(Hits[i].collider, ignoreRoot)) continue;
                if (Hits[i].distance < best) { best = Hits[i].distance; point = Hits[i].point; found = true; }
            }
            if (!found) { reason = "no ground below the saved position"; return false; }

            safe = new Vector3(saved.x, point.y + 0.05f, saved.z);

            // Standing capsule must not be inside a wall/building.
            int c = Physics.OverlapCapsuleNonAlloc(safe + Vector3.up * 0.35f, safe + Vector3.up * 1.45f, 0.28f, Overlaps, GroundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < c; i++)
                if (!IsOwn(Overlaps[i], ignoreRoot)) { reason = "overlaps solid geometry"; return false; }
            return true;
        }

        private static bool IsOwn(Collider col, Transform root) => root != null && col != null && col.transform.IsChildOf(root);
    }
}
