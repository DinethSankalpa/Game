using System.Collections.Generic;
using System.Linq;
using Subject22.Items;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Last placement pass over the loot in the abandoned buildings (play-test), run at the end of step 6 once every
    /// model is in:
    /// - organizer crates stuck in a wall (their fixed spots on the terrain fall inside some buildings) move to the
    ///   nearest free ground;
    /// - loot on a roof (open sky above, standing on a building well over the ground) goes down to the lowest floor
    ///   under it, inside the building;
    /// - loot floating over its floor is set down on it.
    /// Everything it moves is logged. Safe to run again.
    /// </summary>
    public static class LootPlacement
    {
        /// <summary>Groups whose pickups are checked (the town, the housing, the port, the camp and the food cans).</summary>
        public static readonly string[] Zones =
            { "Zone02_Town_Buildings", "Zone07_Housing_Buildings", "Zone08_AbandonedPort", "Zone03_AbandonedCamp", "Food_Cans" };

        public const float FloatTolerance = 0.08f;

        public static string Build()
        {
            Physics.SyncTransforms();
            var moved = new List<string>();
            Crates(moved);
            foreach (var zone in Zones)
            {
                var z = GameObject.Find(zone);
                if (z == null) continue;
                foreach (var p in z.GetComponentsInChildren<Pickup>())
                {
                    if (p.name.Contains("WallClock")) continue;   // hangs on the wall on purpose
                    if (!Shown(p.transform, out var b)) continue;
                    if (OnRoof(p.transform, b, out _))
                    {
                        if (Lowest(p.transform, b, out float y)) { Move(p.transform, Vector3.up * (y - b.min.y)); moved.Add($"{p.name}: off the roof, down {b.min.y - y:0.0} m"); }
                        continue;
                    }
                    if (GroundProbe.Floor(new Vector3(b.center.x, b.min.y, b.center.z), 0.3f, 4f, p.transform, out var f) && b.min.y - f.point.y > FloatTolerance)
                    {
                        Move(p.transform, Vector3.down * (b.min.y - f.point.y));
                        moved.Add($"{p.name}: set down {b.min.y - f.point.y:0.00} m onto {GroundProbe.Describe(f)}");
                    }
                }
            }
            foreach (var m in moved) Debug.Log("[Loot placement] " + m);
            return $"LootPlacement: {moved.Count} moved";
        }

        // ------------------------------------------------------------------ crates

        static void Crates(List<string> moved)
        {
            var group = GameObject.Find("OrganizerLootBoxes_CrowbarT2");
            if (group == null) return;
            foreach (Transform box in group.transform)
            {
                if (!box.name.StartsWith("OrganizerLootBox")) continue;
                if (HandPlaced.Has(box.name.Replace("OrganizerLootBox", "LootCrate"))) continue;   // placed by hand: leave it
                var model = group.transform.Find(box.name.Replace("OrganizerLootBox", "LootCrate"));
                if (!Stuck(box, model, out var hit)) continue;
                var start = box.position;
                bool found = false;
                for (float r = 1f; r <= 6f && !found; r += 0.5f)
                    for (int a = 0; a < 16 && !found; a++)
                    {
                        float ang = a * Mathf.PI / 8f;
                        var at = start + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
                        if (!GroundProbe.Floor(at, 3f, 6f, box, out var g) || !(g.collider is TerrainCollider)) continue;
                        var delta = new Vector3(at.x - start.x, 0f, at.z - start.z);
                        // The stand-in's bottom (a unit cube scaled) onto the ground there.
                        float bottom = box.TransformPoint(new Vector3(0f, -0.5f, 0f)).y;
                        delta.y = g.point.y - bottom;
                        Move(box, delta);
                        if (model != null) Move(model, delta);
                        Physics.SyncTransforms();
                        if (Stuck(box, model, out _)) { Move(box, -delta); if (model != null) Move(model, -delta); Physics.SyncTransforms(); continue; }
                        moved.Add($"{box.name}: out of {hit} by {r:0.0} m");
                        found = true;
                    }
                if (!found) Debug.LogWarning($"[Loot placement] {box.name} is stuck in {hit} and has no free ground within 6 m");
            }
        }

        /// <summary>The crate overlaps something solid that isn't the ground under it (a wall, a fence, a rock).</summary>
        public static bool Stuck(Transform box, Transform model, out string what)
        {
            what = null;
            var col = box.GetComponent<BoxCollider>();
            if (col == null) return false;
            var size = Vector3.Scale(col.size, box.lossyScale);
            var centre = box.TransformPoint(col.center) + Vector3.up * 0.1f;   // lifted off the ground it stands on
            var half = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y) - 0.2f, Mathf.Abs(size.z)) * 0.45f;
            foreach (var c in Physics.OverlapBox(centre, half, box.rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c is TerrainCollider || c.transform.IsChildOf(box) || (model != null && c.transform.IsChildOf(model))) continue;
                if (c.GetComponentInParent<Subject22.Player.FirstPersonController>() != null) continue;
                what = (c.transform.parent != null ? c.transform.parent.name + "/" : "") + c.name;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ pickups

        /// <summary>The bounds of what the player sees of it (no particles).</summary>
        public static bool Shown(Transform t, out Bounds b)
        {
            b = default;
            var rs = t.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
            if (rs.Length == 0) return false;
            b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return true;
        }

        /// <summary>Open sky over it, and it stands on something (not the terrain) well above the ground there.</summary>
        public static bool OnRoof(Transform t, Bounds b, out RaycastHit floor)
        {
            floor = default;
            foreach (var h in Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 0.05f, b.center.z), Vector3.up, 60f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(t)) return false;
            if (!GroundProbe.Floor(new Vector3(b.center.x, b.min.y, b.center.z), 0.3f, 4f, t, out floor) || floor.collider is TerrainCollider) return false;
            return floor.point.y - Ground(b.center) > 2f;
        }

        static float Ground(Vector3 p)
        {
            foreach (var tr in Terrain.activeTerrains)
            {
                var d = tr.terrainData; var o = tr.transform.position;
                if (p.x < o.x || p.z < o.z || p.x > o.x + d.size.x || p.z > o.z + d.size.z) continue;
                return tr.SampleHeight(p) + o.y;
            }
            return float.NegativeInfinity;
        }

        /// <summary>The lowest floor under it where it fits (inside the building, or the ground beside it).</summary>
        static bool Lowest(Transform t, Bounds b, out float y)
        {
            y = 0f;
            var hits = Physics.RaycastAll(new Vector3(b.center.x, b.min.y + 0.1f, b.center.z), Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.normal.y > 0.7f && !h.collider.transform.IsChildOf(t) && !GroundProbe.InTerrainHole(h))
                .OrderBy(h => h.point.y);
            foreach (var h in hits)
            {
                var c = new Vector3(b.center.x, h.point.y + b.extents.y + 0.03f, b.center.z);
                bool blocked = Physics.OverlapBox(c, b.extents * 0.9f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Any(x => !x.transform.IsChildOf(t));
                if (blocked) continue;
                y = h.point.y;
                return true;
            }
            return false;
        }

        static void Move(Transform t, Vector3 delta)
        {
            Undo.RecordObject(t, "Loot placement");
            t.position += delta;
            EditorUtility.SetDirty(t);
        }
    }
}
