using System.Collections.Generic;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// A body of water the player can swim in: the Great Lake and moat, the ledge pond, the rad pond.
    /// Put it on the water's surface mesh. The water has no collider; a point is "in water" when it is
    /// over the water's footprint, below the surface, and the ground under it is lower than the surface.
    /// </summary>
    [ExecuteAlways]
    public class WaterVolume : MonoBehaviour
    {
        [Tooltip("World height of the water surface.")]
        public float surfaceY;
        [Tooltip("On: the footprint is read from the mesh's vertices (for big, irregular water like the lake). " +
                 "Off: the footprint is the ellipse inside the renderer's bounds (round ponds).")]
        public bool footprintFromMesh;
        [Tooltip("Grid size used for the mesh footprint, in metres. Match the mesh's vertex spacing.")]
        public float cellSize = 2f;
        [Tooltip("Water under the terrain (the flooded cave): depth is measured down to the floor below the point, " +
                 "not to the terrain surface far above.")]
        public bool underground;

        static readonly List<WaterVolume> Active = new List<WaterVolume>();

        HashSet<long> _cells;
        Bounds _bounds;
        bool _ready;

        void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            _ready = false;
        }

        void OnValidate() => _ready = false;

        void EnsureReady()
        {
            if (_ready) return;
            _ready = true;
            var r = GetComponent<Renderer>();
            _bounds = r != null ? r.bounds : new Bounds(transform.position, Vector3.one * 10f);
            _cells = null;
            if (footprintFromMesh) BuildCells();
        }

        void OnDisable() => Active.Remove(this);

        /// <summary>The surface height of the water at this point, if the point is in swimmable water.</summary>
        public static bool TryGetSurface(Vector3 point, out float surface)
        {
            foreach (var w in Active)
            {
                if (!w.Contains(point)) continue;
                surface = w.surfaceY;
                return true;
            }
            surface = 0f;
            return false;
        }

        /// <summary>Like <see cref="TryGetSurface"/> but also true over shallows and banks under the water's footprint.</summary>
        public static bool TryGetSurfaceIgnoringDepth(Vector3 point, out float surface)
        {
            foreach (var w in Active)
            {
                if (!w.Contains(point, false)) continue;
                surface = w.surfaceY;
                return true;
            }
            surface = 0f;
            return false;
        }

        bool Contains(Vector3 p) => Contains(p, true);

        bool Contains(Vector3 p, bool needDepth)
        {
            EnsureReady();
            if (p.y > surfaceY + 0.5f) return false;
            if (p.x < _bounds.min.x || p.x > _bounds.max.x || p.z < _bounds.min.z || p.z > _bounds.max.z) return false;
            if (_cells != null)
            {
                if (!_cells.Contains(Key(p.x, p.z))) return false;
            }
            else
            {
                float dx = (p.x - _bounds.center.x) / Mathf.Max(0.01f, _bounds.extents.x);
                float dz = (p.z - _bounds.center.z) / Mathf.Max(0.01f, _bounds.extents.z);
                if (dx * dx + dz * dz > 1f) return false;
            }
            // Shallows and banks are walked on, not swum in.
            if (!needDepth) return true;
            return (underground ? FloorHeight(p, surfaceY) : GroundHeight(p)) < surfaceY - 0.15f;
        }

        /// <summary>The first floor under a point (from the surface down, or from the point if it is lower).</summary>
        static float FloorHeight(Vector3 p, float surfaceY)
        {
            var from = new Vector3(p.x, Mathf.Min(p.y + 0.5f, surfaceY), p.z);
            float best = float.NegativeInfinity;   // the nearest floor below (RaycastAll isn't sorted)
            foreach (var h in Physics.RaycastAll(from, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.collider.CompareTag("Player") && h.collider.GetComponent<CharacterController>() == null)
                    best = Mathf.Max(best, h.point.y);
            return best;
        }

        static float GroundHeight(Vector3 p)
        {
            foreach (var t in Terrain.activeTerrains)
            {
                var o = t.transform.position;
                var s = t.terrainData.size;
                if (p.x < o.x || p.z < o.z || p.x > o.x + s.x || p.z > o.z + s.z) continue;
                return t.SampleHeight(p) + o.y;
            }
            return float.NegativeInfinity;
        }

        void BuildCells()
        {
            var mf = GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return;
            _cells = new HashSet<long>();
            var verts = mf.sharedMesh.vertices;
            var tris = mf.sharedMesh.triangles;
            // Mark every cell a triangle's centre or corner falls in, so the edge of the water counts too.
            for (int i = 0; i < tris.Length; i += 3)
            {
                var a = transform.TransformPoint(verts[tris[i]]);
                var b = transform.TransformPoint(verts[tris[i + 1]]);
                var c = transform.TransformPoint(verts[tris[i + 2]]);
                var m = (a + b + c) / 3f;
                _cells.Add(Key(a.x, a.z)); _cells.Add(Key(b.x, b.z)); _cells.Add(Key(c.x, c.z)); _cells.Add(Key(m.x, m.z));
            }
        }

        long Key(float x, float z)
        {
            long ix = Mathf.FloorToInt(x / cellSize) + 100000;
            long iz = Mathf.FloorToInt(z / cellSize) + 100000;
            return ix * 1000000L + iz;
        }
    }
}
