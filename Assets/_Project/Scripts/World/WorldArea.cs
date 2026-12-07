using System.Collections.Generic;
using Subject22.Story;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// A named place on the map (TODO U2, M1): "The Abandoned Town", "Cavern of Echoes". Entering it for the first
    /// time shows its title (AreaDiscovery), and once found its name shows on the world map (WorldMap).
    /// The area is a circle on the ground (radius) with an optional height band. Underground areas (bunkers, the
    /// cave) count only with terrain overhead; surface areas only without it, so walking through the cave doesn't
    /// discover the woods above it. Placed by Subject 22 > Build Steps > 8.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldArea : MonoBehaviour
    {
        [SerializeField] string id = "area";
        [SerializeField] string title = "Unnamed Place";
        [SerializeField] string subtitle = "";
        [SerializeField, Min(1f)] float radius = 30f;
        [Tooltip("Inside only with terrain overhead (bunkers, caves).")]
        [SerializeField] bool underground;
        [SerializeField] float minY = -1000f;
        [SerializeField] float maxY = 1000f;

        static readonly List<WorldArea> Active = new List<WorldArea>();

        public string Id => id;
        public string Title => title;
        public string Subtitle => subtitle;
        public float Radius => radius;
        public bool Underground => underground;
        public float MinY => minY;
        public float MaxY => maxY;
        /// <summary>The StoryState flag set when the area is found, so it is saved with the other flags.</summary>
        public string Flag => "area_" + id;
        public bool Discovered => StoryState.Has(Flag);
        public static IReadOnlyList<WorldArea> All => Active;

        public void Configure(string areaId, string areaTitle, string areaSubtitle, float areaRadius, bool isUnderground,
                              float lowest = -1000f, float highest = 1000f)
        {
            id = areaId;
            title = areaTitle;
            subtitle = areaSubtitle;
            radius = areaRadius;
            underground = isUnderground;
            minY = lowest;
            maxY = highest;
        }

        void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        void OnDisable() => Active.Remove(this);

        public bool Contains(Vector3 p)
        {
            var c = transform.position;
            float dx = p.x - c.x, dz = p.z - c.z;
            if (dx * dx + dz * dz > radius * radius) return false;
            if (p.y < minY || p.y > maxY) return false;
            return UnderTerrain(p) == underground;
        }

        /// <summary>Every area the point is in, biggest first (so the woods are found before the camp inside them).</summary>
        public static void AllAt(Vector3 p, List<WorldArea> into)
        {
            into.Clear();
            foreach (var a in Active)
                if (a != null && a.Contains(p)) into.Add(a);
            into.Sort((x, y) => y.radius.CompareTo(x.radius));
        }

        /// <summary>The most specific area at a point (the smallest one containing it), or null.</summary>
        public static WorldArea At(Vector3 p)
        {
            WorldArea best = null;
            foreach (var a in Active)
                if (a != null && a.Contains(p) && (best == null || a.radius < best.radius)) best = a;
            return best;
        }

        /// <summary>True when the terrain surface is well above the point: inside a bunker or the cave.</summary>
        public static bool UnderTerrain(Vector3 p)
        {
            foreach (var t in Terrain.activeTerrains)
            {
                var o = t.transform.position;
                var s = t.terrainData.size;
                if (p.x < o.x || p.z < o.z || p.x > o.x + s.x || p.z > o.z + s.z) continue;
                return t.SampleHeight(p) + o.y > p.y + 2.5f;
            }
            return false;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = underground ? new Color(0.6f, 0.4f, 1f, 0.8f) : new Color(1f, 0.85f, 0.3f, 0.8f);
            const int n = 48;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Gizmos.DrawLine(transform.position + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius,
                                transform.position + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius);
            }
        }
    }
}
