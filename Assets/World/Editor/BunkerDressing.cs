using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Fills both bunkers with real Flooded Grounds furniture instead of the grey-box props, and lights them:
    /// caged ceiling bulbs (warm point lights) and a handful of glowsticks lying about (small emissive sticks with
    /// a faint coloured light). Story props stay as they are: the war radio (Interactable), the antenna junction
    /// box and conduit, the loot shelf and the crowbar.
    /// The grey boxes keep their GameObjects (other code finds them by name) but lose their renderers and colliders.
    /// The bed in the starting bunker sits clear of the player's spawn point. Runs in step 6. Safe to run again.
    /// </summary>
    public static class BunkerDressing
    {
        static readonly string[] StartGreybox =
        {
            "Prop_BunkBed", "Prop_Counter", "Prop_Can_0", "Prop_Can_1", "Prop_Can_2", "Prop_Sink", "Prop_Mirror",
            "Prop_WeaponTable", "Prop_GreenLamp_Base", "Prop_GreenLamp_Stem", "Prop_GreenLamp_Shade",
        };

        public static string Build()
        {
            int n = 0;
            var start = GameObject.Find("Zone01_StartingBunker");
            if (start != null) n += DressStart(start.transform);
            var church = GameObject.Find("Zone06_ChurchBunker_Campsite3");
            if (church != null) n += DressChurch(church.transform);
            n += SleepSpots();
            // Furniture without colliders (most Flooded Grounds props) gets a box fitted to it, so it can't be walked
            // through and things can be put on it. Flat or wall-hung things stay as they are.
            foreach (var setRoot in new[] { start, church })
            {
                var realSet = setRoot != null ? setRoot.transform.Find("Bunker_RealProps") : null;
                if (realSet == null) continue;
                foreach (Transform prop in realSet) Solid(prop.gameObject);
            }
            // The camp generator is still a red grey-box (no model yet, see TODO): keep the marker, hide the box.
            var gen = GameObject.Find("Generator_Broken");
            if (gen != null) HideGreybox(gen.transform);
            return $"BunkerDressing: {n} props, bulbs and glowsticks";
        }

        static Transform Fresh(Transform root, string name)
        {
            var old = root.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var g = new GameObject(name).transform;
            g.SetParent(root, false);
            return g;
        }

        static void HideGreybox(Transform t)
        {
            if (t == null) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>()) r.enabled = false;
            foreach (var c in t.GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        /// <summary>A Flooded Grounds prop with its base on the floor at (local x, z) of the bunker origin.</summary>
        static GameObject Prop(Transform parent, Transform origin, float floorY, string name, float x, float z, float yaw, float scale)
        {
            var world = origin.TransformPoint(new Vector3(x, 0f, z));
            world.y = floorY;
            var go = PrefabDressing.Place(parent, PrefabDressing.FgProp(name), world, origin.eulerAngles.y + yaw, null, scale);
            if (go != null) go.name = "FG_" + name;
            return go;
        }

        static GameObject PropOn(Transform parent, GameObject under, string name, float yaw, float scale)
        {
            if (under == null) return null;
            var b = PrefabDressing.Bounds(under);
            var go = PrefabDressing.Place(parent, PrefabDressing.FgProp(name), new Vector3(b.center.x, b.max.y, b.center.z), yaw, null, scale);
            if (go != null) go.name = "FG_" + name;
            return go;
        }

        static int DressStart(Transform root)
        {
            var props = root.Find("Bunker_Props");
            foreach (var g in StartGreybox) HideGreybox(props != null ? props.Find(g) : null);
            var set = Fresh(root, "Bunker_RealProps");
            float floor = WorldLayout.BunkerFloorY;
            int n = 0;
            // Room interior: x -4..4, z -5..5 (bunker-local); the ladder shaft is in the north-east corner, the radio on the west wall.
            var bed = Prop(set, root, floor, "Prop_Bed_A", -2.95f, -3.4f, 0f, 0.8f);          // clear of the spawn by the bed (x -1.6)
            if (bed) n++;
            n += RadioTable(set, props);
            if (Prop(set, root, floor, "Prop_Cabinet_A", 1.2f, -4.6f, 0f, 0.8f)) n++;
            if (Prop(set, root, floor, "Prop_Cabinet_B", 3.6f, -2.2f, 270f, 0.75f)) n++;
            var table = Prop(set, root, floor, "Prop_SmallTable_B", 0.6f, -1.2f, 15f, 1f);
            if (table) n++;
            if (Prop(set, root, floor, "Prop_Chair_A", 0.6f, -2.2f, 0f, 1f)) n++;
            if (Prop(set, root, floor, "Prop_Chair_A", 1.6f, -0.6f, 250f, 1f)) n++;
            if (PropOn(set, table, "Prop_Lamp_A", 30f, 0.8f)) n++;
            if (Prop(set, root, floor, "Prop_Rug_B", 0.4f, -1.4f, 10f, 1f)) n++;
            if (Prop(set, root, floor, "Prop_Clock_A", -0.8f, 4.55f, 180f, 0.72f)) n++;
            var painting = Prop(set, root, floor, "Prop_Painting_A", -2.2f, 4.9f, 180f, 0.8f);
            if (painting) { painting.transform.position += Vector3.up * 1.2f; n++; }
            n += Bulbs(set, root, floor + 3.3f, new[] { new Vector2(-1.6f, -2.2f), new Vector2(1.4f, 1.2f) });
            n += Glowsticks(set, root, floor, new[] { new Vector3(-0.6f, 0f, 0.6f), new Vector3(2.4f, 0f, -3.6f), new Vector3(-1.4f, 0f, 2.8f),
                                                     new Vector3(0.9f, 0f, 3.6f), new Vector3(2.9f, 0f, 0.4f), new Vector3(-3.4f, 0f, 0.2f) }, 5);
            return n;
        }

        static int DressChurch(Transform root)
        {
            var bed = root.Find("Bed");
            HideGreybox(bed);
            var set = Fresh(root, "Bunker_RealProps");
            var room = root.Find("Room_Floor");
            if (room == null) return 0;
            var rb = room.GetComponent<Collider>() != null ? room.GetComponent<Collider>().bounds : PrefabDressing.Bounds(room.gameObject);
            float floor = rb.max.y;
            var origin = new GameObject("_origin").transform;
            origin.position = new Vector3(rb.center.x, floor, rb.center.z);
            int n = 0;
            // Room interior about 6 x 6 m; the doorway to the corridor is on the east wall.
            var bedB = Prop(set, origin, floor, "Prop_Bed_B", -1.6f, 1.6f, 90f, 0.78f);
            if (bedB) n++;
            if (Prop(set, origin, floor, "Prop_Cabinet_B", -2.55f, -1.4f, 90f, 0.72f)) n++;
            var table = Prop(set, origin, floor, "Prop_SmallTable_A", 0.9f, -1.6f, 0f, 1f);
            if (table) n++;
            if (Prop(set, origin, floor, "Prop_Chair_B", 0.2f, -1.1f, 120f, 0.85f)) n++;
            if (Prop(set, origin, floor, "Prop_Rug_A", 0f, 0f, 0f, 1f)) n++;
            Object.DestroyImmediate(origin.gameObject);
            var o2 = new GameObject("_origin").transform;
            o2.position = new Vector3(rb.center.x, floor, rb.center.z);
            n += Bulbs(set, o2, floor + 2.45f, new[] { new Vector2(0f, 0f) });
            n += Glowsticks(set, o2, floor, new[] { new Vector3(1.6f, 0f, 1.8f), new Vector3(-0.4f, 0f, -2.2f), new Vector3(2.2f, 0f, -0.4f), new Vector3(-2.2f, 0f, 0.4f) }, 11);
            Object.DestroyImmediate(o2.gameObject);
            return n;
        }

        /// <summary>
        /// The war radio sits on a real Flooded Grounds table: the grey-box table top and legs are hidden, a large
        /// table goes underneath, and the radio parts are lifted (or lowered) so the radio body rests on its top.
        /// Measured from the radio body itself, so running it again doesn't move anything.
        /// </summary>
        static int RadioTable(Transform set, Transform props)
        {
            var radio = props != null ? props.Find("Prop_WarRadio") : null;
            if (radio == null) return 0;
            foreach (Transform c in radio)
                if (c.name.StartsWith("Radio_Table")) HideGreybox(c);
            var at = radio.position;
            var table = PrefabDressing.Place(set, PrefabDressing.FgProp("Prop_LargeTable_A"), at, radio.eulerAngles.y, null, 1f);
            if (table == null) return 0;
            table.name = "FG_RadioTable";
            table.transform.position = new Vector3(at.x, WorldLayout.BunkerFloorY, at.z);
            // Long side along the radio's long side (bunker-local x), fit to about 1.7 m.
            var b = PrefabDressing.Bounds(table);
            var right = radio.right;
            float alongX = Mathf.Abs(Vector3.Dot(right, Vector3.right)) > 0.5f ? b.size.x : b.size.z;
            float alongZ = Mathf.Abs(Vector3.Dot(right, Vector3.right)) > 0.5f ? b.size.z : b.size.x;
            if (alongZ > alongX) { table.transform.Rotate(0f, 90f, 0f, Space.World); (alongX, alongZ) = (alongZ, alongX); }
            // Desk height (the grey-box top was at 0.82 m), length about 1.7 m.
            float sy = 0.8f / Mathf.Max(0.1f, b.size.y);
            float sl = Mathf.Clamp(1.7f / Mathf.Max(0.1f, alongX * sy), 0.4f, 1.3f);
            table.transform.localScale = Vector3.Scale(table.transform.localScale, new Vector3(sy * sl, sy, sy * sl));
            b = PrefabDressing.Bounds(table);
            table.transform.position += new Vector3(at.x - b.center.x, WorldLayout.BunkerFloorY - b.min.y, at.z - b.center.z);
            b = PrefabDressing.Bounds(table);
            // The hidden grey-box top follows the real table (step 5's radio models and the checks measure from it);
            // the radio itself rests on the top. Each is measured from where it is now, so running again moves nothing.
            var gTop = radio.Find("Radio_Table");
            if (gTop != null)
            {
                float lt = b.max.y - gTop.TransformPoint(new Vector3(0f, 0.5f, 0f)).y;
                foreach (Transform c in radio) if (c.name.StartsWith("Radio_Table")) c.position += Vector3.up * lt;
            }
            var rest = radio.Find("MilitaryRadio_Model") ?? radio.Find("WarRadio_Body");
            if (rest != null)
            {
                float lo = b.max.y - PrefabDressing.Bounds(rest.gameObject).min.y;
                foreach (Transform c in radio) if (!c.name.StartsWith("Radio_Table")) c.position += Vector3.up * lo;
            }
            return 1;
        }

        static void Solid(GameObject go)
        {
            string n = go.name;
            if (!n.StartsWith("FG_") || n.Contains("Rug") || n.Contains("Painting") || n.Contains("Lamp")) return;
            if (go.GetComponentInChildren<Collider>() != null) return;
            var b = PrefabDressing.Bounds(go);
            if (b.size.sqrMagnitude < 1e-4f) return;
            var box = go.AddComponent<BoxCollider>();
            // Bounds are world-aligned; fit the box in the prop's own space (props only turn about Y).
            box.center = go.transform.InverseTransformPoint(b.center);
            var ls = go.transform.lossyScale;
            var local = Quaternion.Inverse(go.transform.rotation) * b.size;
            box.size = new Vector3(Mathf.Abs(local.x / ls.x), Mathf.Abs(local.y / ls.y), Mathf.Abs(local.z / ls.z));
        }

        /// <summary>Hold-E sleep points (SleepSpot) on the bunker beds and the rock shelter bedroll.</summary>
        static int SleepSpots()
        {
            int n = 0;
            foreach (var (path, label) in new[]
            {
                ("Zone01_StartingBunker/Bunker_RealProps/FG_Prop_Bed_A", "Sleep"),
                ("Zone06_ChurchBunker_Campsite3/Bunker_RealProps/FG_Prop_Bed_B", "Sleep"),
            })
            {
                var bed = GameObject.Find(path);
                if (bed != null && Sleep(bed, label)) n++;
                // Play-test: not in the church bunker until the girl is buried (the burial video at Act V's return).
                if (bed != null && path.StartsWith("Zone06"))
                {
                    bed.GetComponent<Subject22.Story.SleepSpot>().Lock(ChurchSleepFlag, "Not with her lying in there.");
                    EditorUtility.SetDirty(bed.GetComponent<Subject22.Story.SleepSpot>());
                }
            }
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (t.name == "Bedroll" && Sleep(t.gameObject, "Sleep")) n++;
            return n;
        }

        public const string ChurchSleepFlag = "cutscene_burial_seen";

        /// <summary>Name of the point beside a bunker bed (+ "_" + the bed's name) where the objective marker shows, not on top of the bed.</summary>
        public const string SideMarker = "Marker_SleepSide";

        static bool Sleep(GameObject bed, string label)
        {
            foreach (var n in new[] { "SleepSpot", SideMarker + "_" + bed.name })
            {
                var old = bed.transform.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            // A grey-box bedroll has its own collider: the spot goes straight on it.
            var own = bed.GetComponent<Collider>();
            if (own != null && own.enabled && !own.isTrigger)
            {
                if (bed.GetComponent<Subject22.Story.SleepSpot>() == null) bed.AddComponent<Subject22.Story.SleepSpot>();
                return true;
            }
            // Play-test: E didn't sleep. The spot was a small box inside the bed, hidden behind the bed's own colliders,
            // which belong to no interactable. The whole bed is the sleep spot now: aiming at any part of it works.
            if (bed.GetComponent<Subject22.Story.SleepSpot>() == null) bed.AddComponent<Subject22.Story.SleepSpot>();
            var b = PrefabDressing.Bounds(bed);
            bool solid = false;
            foreach (var c in bed.GetComponentsInChildren<Collider>()) if (c.enabled && !c.isTrigger) solid = true;
            if (!solid)
            {
                // No collider on the model at all: one over the mattress to aim at.
                var go = new GameObject("SleepSpot");
                go.transform.SetParent(bed.transform, true);
                go.transform.rotation = Quaternion.identity;
                var lossy = bed.transform.lossyScale;
                var size = new Vector3(b.size.x * 0.9f, Mathf.Max(0.3f, b.size.y * 0.6f), b.size.z * 0.9f);
                go.transform.position = new Vector3(b.center.x, b.min.y + size.y * 0.5f, b.center.z);
                go.AddComponent<BoxCollider>().size = new Vector3(size.x / Mathf.Max(0.01f, Mathf.Abs(lossy.x)),
                    size.y / Mathf.Max(0.01f, Mathf.Abs(lossy.y)), size.z / Mathf.Max(0.01f, Mathf.Abs(lossy.z)));
            }

            // The objective marker goes beside the bed, on its open long side, at mattress height.
            Physics.SyncTransforms();
            var across = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
            float half = (b.size.x < b.size.z ? b.size.x : b.size.z) * 0.5f;
            var mid = new Vector3(b.center.x, b.min.y + Mathf.Min(0.6f, b.size.y * 0.8f), b.center.z);
            float Room(Vector3 dir)
            {
                var from = mid + dir * (half + 0.05f);
                return Physics.Raycast(from, dir, out var h, 3f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 3f;
            }
            var side = Room(across) >= Room(-across) ? across : -across;
            var marker = new GameObject(SideMarker + "_" + bed.name);   // one per bed: the objectives find it by name
            marker.transform.SetParent(bed.transform, true);
            marker.transform.position = mid + side * (half + 0.45f);
            return true;
        }

        /// <summary>Caged bulbs hanging from the ceiling, each with a warm point light.</summary>
        static int Bulbs(Transform parent, Transform origin, float y, Vector2[] spots)
        {
            var glass = WorldAssets.GetEmissive("M_BulbWarm", new Color(1f, 0.78f, 0.45f), 2.5f);
            var wire = WorldAssets.Get("M_MetalDark", new Color(0.18f, 0.18f, 0.19f), 0.35f, 0.6f);
            int n = 0;
            foreach (var s in spots)
            {
                var p = origin.TransformPoint(new Vector3(s.x, 0f, s.y)); p.y = y;
                var g = new GameObject("CageBulb").transform;
                g.SetParent(parent, false);
                g.position = p;
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(g, false); bulb.transform.localScale = Vector3.one * 0.13f;
                bulb.GetComponent<Renderer>().sharedMaterial = glass;
                for (int k = 0; k < 4; k++)
                {
                    var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(bar.GetComponent<Collider>());
                    bar.transform.SetParent(g, false);
                    float a = k * Mathf.PI * 0.5f;
                    bar.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.09f, 0f, Mathf.Sin(a) * 0.09f);
                    bar.transform.localScale = new Vector3(0.012f, 0.2f, 0.012f);
                    bar.GetComponent<Renderer>().sharedMaterial = wire;
                }
                var cord = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(cord.GetComponent<Collider>());
                cord.transform.SetParent(g, false); cord.transform.localPosition = Vector3.up * 0.15f; cord.transform.localScale = new Vector3(0.01f, 0.2f, 0.01f);
                cord.GetComponent<Renderer>().sharedMaterial = wire;
                var l = g.gameObject.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.8f, 0.55f); l.range = 6f; l.intensity = 1.6f; l.shadows = LightShadows.Soft;
                n++;
            }
            return n;
        }

        /// <summary>Glowsticks lying on the floor: small emissive sticks with a faint coloured light each.</summary>
        static int Glowsticks(Transform parent, Transform origin, float floorY, Vector3[] spots, int seed)
        {
            // All green (8 Dec: the small bunker lights should be green), in two shades so they aren't identical.
            var colours = new[] { new Color(0.35f, 1f, 0.3f), new Color(0.5f, 1f, 0.45f) };
            var rng = new System.Random(seed);
            int n = 0;
            foreach (var s in spots)
            {
                var c = colours[rng.Next(colours.Length)];
                var mat = WorldAssets.GetEmissive("M_Glowstick_" + ColorUtility.ToHtmlStringRGB(c), c, 3f);
                var p = origin.TransformPoint(new Vector3(s.x, 0f, s.z));
                // Find what's underneath (floor or furniture top).
                float y = floorY;
                if (Physics.Raycast(new Vector3(p.x, floorY + 2.5f, p.z), Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) y = hit.point.y;
                var stick = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.DestroyImmediate(stick.GetComponent<Collider>());
                stick.name = "Glowstick";
                stick.transform.SetParent(parent, false);
                stick.transform.position = new Vector3(p.x, y + 0.013f, p.z);
                stick.transform.rotation = Quaternion.Euler(90f, (float)rng.NextDouble() * 360f, 0f);
                stick.transform.localScale = new Vector3(0.026f, 0.08f, 0.026f);
                stick.GetComponent<Renderer>().sharedMaterial = mat;
                var lg = new GameObject("GlowstickLight");
                lg.transform.SetParent(stick.transform, true);
                lg.transform.position = stick.transform.position + Vector3.up * 0.08f;
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point; l.color = c; l.range = 1.8f; l.intensity = 0.8f; l.shadows = LightShadows.None;
                n++;
            }
            return n;
        }
    }
}
