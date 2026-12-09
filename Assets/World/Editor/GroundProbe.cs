using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Finds the floor under a point for placing props and bodies. Unlike a plain raycast it skips triggers, the object
    /// being placed, the player, and terrain hits that fall inside a terrain hole (the cave mouths are holes in the
    /// island terrain; in the editor the terrain collider can still be solid there, so props landed on thin air over
    /// the cave floor - play-test session 1: the cave body, lighter and torch floated).
    /// </summary>
    public static class GroundProbe
    {
        /// <summary>The nearest real surface below p (from `above` metres over it, down to `depth` under it).</summary>
        public static bool Floor(Vector3 p, float above, float depth, Transform ignore, out RaycastHit floor)
        {
            floor = default;
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * above, Vector3.down, above + depth, ~0, QueryTriggerInteraction.Ignore))
            {
                if (ignore != null && h.collider.transform.IsChildOf(ignore)) continue;
                var n = h.collider.name;
                if (n == "Placeholder" || n == "PickupCollider" || n == "PickupModel") continue;
                if (h.collider.GetComponentInParent<Subject22.Player.FirstPersonController>() != null) continue;
                if (OnBody(h.collider.transform)) continue;   // a body's collider is a loose box over its limbs
                if (InTerrainHole(h)) continue;
                if (h.distance < best) { best = h.distance; floor = h; }
            }
            return best < float.MaxValue;
        }

        static bool OnBody(Transform t)
        {
            for (; t != null; t = t.parent) if (t.name.StartsWith("Body_")) return true;
            return false;
        }

        /// <summary>True when the hit is on a terrain collider where the terrain has a hole (nothing is really there).</summary>
        public static bool InTerrainHole(RaycastHit h)
        {
            if (!(h.collider is TerrainCollider tc) || tc.terrainData == null) return false;
            var td = tc.terrainData;
            var local = h.point - tc.transform.position;
            int res = td.holesResolution;
            int x = Mathf.Clamp((int)(local.x / td.size.x * res), 0, res - 1);
            int z = Mathf.Clamp((int)(local.z / td.size.z * res), 0, res - 1);
            return !td.GetHoles(x, z, 1, 1)[0, 0];   // GetHoles: true = solid ground
        }

        /// <summary>A name for the log: the collider and its parent.</summary>
        public static string Describe(RaycastHit h) =>
            h.collider == null ? "nothing" : (h.collider.transform.parent != null ? h.collider.transform.parent.name + "/" : "") + h.collider.name;
    }
}
