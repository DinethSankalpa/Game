using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Real models for story pickups that were still grey boxes or primitives (9 Dec, from 3dmodels), step 6 after
    /// PlayableBuilder: food cans (7 labels), binoculars, the grappling hook (hook head + a coil of rope), the
    /// firetorch, the two loot bags (a military backpack), the 10-battery crate (a box of batteries); rats that
    /// bolt squeaking in the Act I clock building; two paddles in the Act IV boat.
    /// Each pickup keeps its object and collider (resized to the model); only the look changes. Safe to run again.
    /// Models: Assets/Environment/Props/*.
    /// </summary>
    public static class PropsBuilder
    {
        const string P = "Assets/Environment/Props/";

        [MenuItem("Subject 22/Build Steps/Prop models (cans, binoculars, hook...)", false, 31)]
        public static void BuildMenu() => Debug.Log(Build());

        public static string Build()
        {
            Physics.SyncTransforms();
            int n = 0;
            string[] cans = { "Can_Beans", "Can_Chicken_Soup", "Can_CornSoup", "Can_MeatBalls", "Can_Peaches", "Can_Tomato", "Can_Tuna" };
            int ci = 0;
            foreach (var p in Object.FindObjectsByType<Items.Pickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string name = p.name;
                if (name.StartsWith("Pickup_CanOfFood_"))
                {
                    var can = cans[ci++ % cans.Length];
                    if (Swap(p.gameObject, P + "Cans/" + can + ".fbx", 0.12f, CanMats, true)) n++;
                }
                else if (name == "Pickup_Binoculars") { if (Swap(p.gameObject, P + "Binoculars/Binoculars.fbx", 0.22f, r => Pbr("M_Prop_Binoculars", P + "Binoculars/Binoculars_Diffuse.png", P + "Binoculars/Binoculars_Normal.png", 0.4f, 0.2f), false)) n++; }
                else if (name == "Pickup_Firetorch") { if (Swap(p.gameObject, P + "Torch/Torch.fbx", 0.65f, r => Pbr("M_Prop_OldTorch", P + "Torch/Torch_Basecolor.png", P + "Torch/Torch_Normal.png", 0.2f, 0f), false, lying: true)) n++; }
                else if (name == "Loot_2Batteries_Tape_Wires" || name == "Loot_Bag_5Scrap_15Wires") { if (Swap(p.gameObject, P + "Backpack/Backpack.fbx", 0.62f, BackpackMat, false, lying: true)) n++; }
                else if (name == "Pickup_GrapplingHook_Y65") { if (Hook(p.gameObject)) n++; }
                else if (name == "Crate_10_Batteries") { if (BatteryBox(p.gameObject)) n++; }
            }
            int rats = Rats();
            int paddles = Paddles();
            int bags = SleepingBags();
            return $"PropsBuilder: {n} pickups with real models, {rats} rats, {paddles} paddles in the boat, {bags} sleeping bags";
        }

        // ---------------------------------------------------------------- swapping a pickup's look

        static GameObject Model(string path, Transform parent, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            foreach (var l in go.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l.gameObject);    // models' own lights / cameras
            foreach (var c in go.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c.gameObject);
            var native = go.transform.localRotation;
            go.transform.SetParent(parent, false);
            go.transform.localRotation = native;
            return go;
        }

        /// <summary>
        /// Gives a pickup a model: its own shape and grey stand-ins are hidden (sparkles kept), its scale reset,
        /// the model sized so its longest side is <paramref name="length"/>, set on the floor it stood on.
        /// </summary>
        static bool Swap(GameObject pick, string path, float length, System.Func<Renderer, Material> mat, bool upright, bool lying = false)
        {
            var t = pick.transform;
            // Where it stands now (its visible bounds, or the model from an earlier run), before anything changes.
            var rs = pick.GetComponentsInChildren<Renderer>(true)
                .Where(r => !(r is ParticleSystemRenderer) && !(r.GetComponent<MeshFilter>() is MeshFilter f && f.sharedMesh == null)).ToArray();
            Bounds was = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.one * 0.2f);
            foreach (var r in rs) was.Encapsulate(r.bounds);
            var old = t.Find("PropModel");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            foreach (var r in pick.GetComponentsInChildren<Renderer>(true)) if (!(r is ParticleSystemRenderer)) r.enabled = false;
            var floor = Floor(new Vector3(was.center.x, was.max.y, was.center.z), pick);
            var keepPos = new Vector3(was.center.x, floor, was.center.z);

            if (t.lossyScale != Vector3.one && t.GetComponent<Items.Pickup>() != null && t.childCount >= 0)
            {
                // A scaled primitive (the cans): reset to scale 1 so the model isn't stretched.
                var kids = new List<Transform>(); foreach (Transform k in t) kids.Add(k);
                foreach (var k in kids) k.SetParent(null, true);
                t.localScale = Vector3.one;
                t.rotation = Quaternion.identity;
                foreach (var k in kids) k.SetParent(t, true);
                var mf = t.GetComponent<MeshFilter>(); if (mf != null) mf.sharedMesh = null;
            }

            var go = Model(path, t, "PropModel");
            if (go == null) return false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat(r) ?? mats[i];
                if (mat == CanMats) for (int i = 0; i < mats.Length; i++) mats[i] = CanMat(r.sharedMaterials[i] != null ? r.sharedMaterials[i].name : "");
                r.sharedMaterials = mats;
                r.enabled = true;
            }
            go.transform.rotation = Quaternion.Euler(0f, pick.name.Length * 47f % 360f, 0f) * go.transform.localRotation;
            var b = Bounds(go);
            float longest = Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (longest > 1e-5f) go.transform.localScale *= length / longest;
            if (lying)
            {
                // Lay it flat: turn the longest side horizontal.
                b = Bounds(go);
                if (b.size.y >= Mathf.Max(b.size.x, b.size.z) * 0.99f) go.transform.rotation = Quaternion.Euler(0f, 0f, 90f) * go.transform.rotation;
            }
            b = Bounds(go);
            go.transform.position += new Vector3(keepPos.x - b.center.x, keepPos.y - b.min.y + 0.005f, keepPos.z - b.center.z);
            b = Bounds(go);
            // The pickup's collider: a box round the model, a bit bigger to aim at.
            foreach (var c in pick.GetComponents<Collider>()) Object.DestroyImmediate(c);
            var box = pick.AddComponent<BoxCollider>();
            box.center = t.InverseTransformPoint(b.center);
            var s = t.InverseTransformVector(b.size);
            box.size = new Vector3(Mathf.Max(Mathf.Abs(s.x), 0.22f), Mathf.Max(Mathf.Abs(s.y), 0.18f), Mathf.Max(Mathf.Abs(s.z), 0.22f));
            return true;
        }

        static float Floor(Vector3 from, GameObject self)
        {
            foreach (var h in Physics.RaycastAll(from + Vector3.up * 0.3f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!h.transform.IsChildOf(self.transform)) return h.point.y;
            return from.y - 0.1f;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // ---------------------------------------------------------------- materials

        static Material Pbr(string name, string albedo, string normal, float smooth, float metal, Color? tint = null)
        {
            var m = WorldAssets.Get(name, tint ?? Color.white, smooth, metal);
            if (albedo != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedo));
            m.SetColor("_BaseColor", tint ?? Color.white);
            if (normal != null && AssetDatabase.LoadAssetAtPath<Texture2D>(normal) is Texture2D n)
            {
                var ti = AssetImporter.GetAtPath(normal) as TextureImporter;
                if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
                m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material CanMats(Renderer r) => null;   // marker: Swap picks per slot with CanMat

        static Material CanMat(string slot)
        {
            string s = slot.ToLowerInvariant();
            if (s.Contains("updown") || s.Contains("up")) return Pbr("M_Prop_CanMetal", P + "Cans/Textures/CanMetal.png", null, 0.6f, 0.9f);
            string tex = s.Contains("bean") ? "Beans" : s.Contains("chicken") ? "Chicken" : s.Contains("corn") ? "CornSoup_Texture"
                       : s.Contains("meat") ? "MeatBalls" : s.Contains("peach") ? "Peaches" : s.Contains("tomato") ? "Tomato" : s.Contains("tuna") ? "Tuna_Texture" : null;
            return tex == null ? Pbr("M_Prop_CanMetal", P + "Cans/Textures/CanMetal.png", null, 0.6f, 0.9f)
                               : Pbr("M_Prop_CanLabel_" + tex, P + "Cans/Textures/" + tex + ".png", null, 0.35f, 0.1f);
        }

        static Material BackpackMat(Renderer r)
        {
            string n = r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : "";
            if (n.Contains("buckle") || n.Contains("slider") || n.Contains("zipper")) return WorldAssets.Get("M_Prop_BackpackMetal", new Color(0.25f, 0.25f, 0.23f), 0.5f, 0.8f);
            if (n.Contains("strap") || n.Contains("plate")) return WorldAssets.Get("M_Prop_BackpackStrap", new Color(0.2f, 0.21f, 0.15f), 0.15f, 0f);
            return WorldAssets.Get("M_Prop_BackpackCloth", new Color(0.33f, 0.34f, 0.22f), 0.12f, 0f);
        }

        // ---------------------------------------------------------------- special pickups

        /// <summary>The grappling hook: the hook head on a coil of rope (the rope model has no usable rest pose).</summary>
        static bool Hook(GameObject pick)
        {
            var metal = WorldAssets.Get("M_Prop_HookMetal", new Color(0.32f, 0.31f, 0.3f), 0.55f, 0.9f);
            if (!Swap(pick, P + "GrapplingHook/HookHead.obj", 0.32f, r => metal, false)) return false;
            var model = pick.transform.Find("PropModel");
            var b = Bounds(model.gameObject);
            var rope = Pbr("M_Prop_Rope", P + "GrapplingHook/Rope_BaseColor.png", P + "GrapplingHook/Rope_Normal.png", 0.1f, 0f);
            var coil = new GameObject("RopeCoil").transform;
            coil.SetParent(model, true);
            coil.position = new Vector3(b.center.x + 0.28f, b.min.y, b.center.z);
            for (int layer = 0; layer < 3; layer++)
                for (int i = 0; i < 16; i++)
                {
                    float a = i / 16f * Mathf.PI * 2f, r = 0.17f - layer * 0.012f;
                    var seg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.DestroyImmediate(seg.GetComponent<Collider>());
                    seg.name = "Rope";
                    seg.transform.SetParent(coil, false);
                    seg.transform.localPosition = new Vector3(Mathf.Cos(a) * r, 0.014f + layer * 0.026f, Mathf.Sin(a) * r);
                    seg.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 90f);
                    seg.transform.localScale = new Vector3(0.024f, 0.036f, 0.024f);
                    seg.GetComponent<Renderer>().sharedMaterial = rope;
                }
            var box = pick.GetComponent<BoxCollider>();
            var all = Bounds(model.gameObject);
            box.center = pick.transform.InverseTransformPoint(all.center);
            box.size = pick.transform.InverseTransformVector(all.size + Vector3.one * 0.05f);
            return true;
        }

        /// <summary>The supply crate with 10 batteries: a wooden box with batteries lying in it.</summary>
        static bool BatteryBox(GameObject pick)
        {
            var t = pick.transform;
            var rs = pick.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer)).ToArray();
            Bounds was = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.one * 0.4f);
            foreach (var r in rs) was.Encapsulate(r.bounds);
            var old = t.Find("PropModel");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            foreach (var r in pick.GetComponentsInChildren<Renderer>(true)) if (!(r is ParticleSystemRenderer)) r.enabled = false;
            float floor = Floor(new Vector3(was.center.x, was.max.y, was.center.z), pick);
            var root = new GameObject("PropModel").transform;
            root.SetParent(t, true);
            root.position = new Vector3(was.center.x, floor, was.center.z);
            root.rotation = Quaternion.Euler(0f, 20f, 0f);
            var wood = WorldAssets.Get("M_Prop_CrateWood", new Color(0.45f, 0.33f, 0.2f), 0.15f, 0f);
            void Board(Vector3 c, Vector3 s)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(root, false); g.transform.localPosition = c; g.transform.localScale = s;
                g.GetComponent<Renderer>().sharedMaterial = wood;
            }
            Board(new Vector3(0f, 0.02f, 0f), new Vector3(0.5f, 0.04f, 0.36f));
            Board(new Vector3(0f, 0.11f, 0.17f), new Vector3(0.5f, 0.18f, 0.02f));
            Board(new Vector3(0f, 0.11f, -0.17f), new Vector3(0.5f, 0.18f, 0.02f));
            Board(new Vector3(0.24f, 0.11f, 0f), new Vector3(0.02f, 0.18f, 0.36f));
            Board(new Vector3(-0.24f, 0.11f, 0f), new Vector3(0.02f, 0.18f, 0.36f));
            var bat = Pbr("M_Prop_Battery", P + "Battery/Battery_BaseColor.png", P + "Battery/Battery_Normal.png", 0.5f, 0.6f);
            for (int i = 0; i < 10; i++)
            {
                var m = Model(P + "Battery/Battery.fbx", root, "Battery_" + i);
                if (m == null) break;
                foreach (var r in m.GetComponentsInChildren<Renderer>()) r.sharedMaterial = bat;
                var b = Bounds(m);
                m.transform.localScale *= 0.09f / Mathf.Max(b.size.x, b.size.y, b.size.z);   // big lantern cells, readable at a glance
                m.transform.rotation = Quaternion.Euler(0f, 0f, 90f) * m.transform.rotation;
                b = Bounds(m);
                var want = root.TransformPoint(new Vector3(-0.17f + (i % 5) * 0.085f, 0.04f + (i / 5) * 0.035f, (i / 5) * 0.06f - 0.03f));
                m.transform.position += want - new Vector3(b.center.x, b.min.y, b.center.z);
            }
            foreach (var c in pick.GetComponents<Collider>()) Object.DestroyImmediate(c);
            var box = pick.AddComponent<BoxCollider>();
            box.center = t.InverseTransformPoint(root.position + Vector3.up * 0.12f);
            box.size = t.InverseTransformVector(new Vector3(0.55f, 0.26f, 0.45f));
            box.size = new Vector3(Mathf.Abs(box.size.x), Mathf.Abs(box.size.y), Mathf.Abs(box.size.z));
            return true;
        }

        // ---------------------------------------------------------------- rats and paddles

        static int Rats()
        {
            // (Rats_ClockBuilding is the teammate's RatScare trigger with its sound: leave it alone.)
            var old = GameObject.Find("RatModels_ClockBuilding");
            if (old != null) Object.DestroyImmediate(old);
            var clock = GameObject.Find("Prop_WallClock_2Batteries");
            if (clock == null) return 0;
            var root = new GameObject("RatModels_ClockBuilding").transform;
            root.SetParent(clock.transform.parent, true);
            var mat = Pbr("M_Prop_Rat", P + "Rat/Rat_BaseColor.png", null, 0.2f, 0f);
            int n = 0;
            // Upper floor (where the clock ticks) and the stairs below it.
            // Round the food cans on the building's upper floor (the clock itself hangs high on a wall).
            var anchors = Object.FindObjectsByType<Items.Pickup>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(p => p.name.StartsWith("Pickup_CanOfFood_ClockBuilding")).Select(p => p.transform.position).ToList();
            if (anchors.Count == 0) anchors.Add(clock.transform.position);
            var offsets = new[] { new Vector3(1.0f, 0.4f, 0.7f), new Vector3(-0.9f, 0.4f, 1.1f), new Vector3(0.7f, 0.4f, -1.0f),
                                  new Vector3(-1.2f, 0.4f, -0.6f), new Vector3(1.6f, 0.4f, -0.3f), new Vector3(-0.4f, 0.4f, 1.6f) };
            for (int k = 0; k < offsets.Length * anchors.Count; k++)
            {
                if (n >= 3) break;
                var at = anchors[k % anchors.Count] + offsets[k / anchors.Count % offsets.Length];
                // The same floor as the cans (within 1 m below the spot), with room for a rat.
                if (!Physics.Raycast(at, Vector3.down, out var h, 1f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckSphere(h.point + Vector3.up * 0.2f, 0.12f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var go = Model(P + "Rat/Rat.fbx", root, "Rat_" + n);
                if (go == null) break;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
                var holder = new GameObject("Rat_" + n).transform;
                holder.SetParent(root, false);
                holder.position = h.point;
                holder.rotation = Quaternion.Euler(0f, n * 120f, 0f);
                go.transform.SetParent(holder, true);
                var b = Bounds(go);
                go.transform.localScale *= 0.26f / Mathf.Max(b.size.x, b.size.y, b.size.z);
                b = Bounds(go);
                go.transform.position += h.point - new Vector3(b.center.x, b.min.y, b.center.z);
                go.name = "Model";
                var rat = holder.gameObject.AddComponent<Rat>();
                rat.fleeTo = h.point + Quaternion.Euler(0f, n * 120f, 0f) * Vector3.forward * 3.5f;
                n++;
            }
            return n;
        }

        /// <summary>Sleeping bags: on the rock shelter bedroll (cave exit camp, its SleepSpot kept) and on the lighthouse gallery.</summary>
        static int SleepingBags()
        {
            var mat = Pbr("M_Prop_SleepingBag", P + "SleepingBag/SleepingBagDiffuse.png", P + "SleepingBag/SleepingBagNormal.png", 0.15f, 0f);
            int n = 0;
            var shelter = GameObject.Find("Campsite2_RockShelter");
            if (shelter != null)
                foreach (var spot in Object.FindObjectsByType<Story.SleepSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if ((spot.transform.position - shelter.transform.position).magnitude > 15f) continue;
                    var bed = spot.transform.parent != null ? spot.transform.parent : spot.transform;
                    // The bedroll's own renderers are hidden after the first run: measure its sleep collider.
                    var sc = spot.GetComponent<Collider>();
                    var b = sc != null ? sc.bounds : Bounds(bed.gameObject);
                    // Hide only the grey-box bedroll the bag replaces. (This used to hide everything in the camp but the bag,
                    // the campfire's logs included: play-test, "no wood in the fire place".)
                    foreach (var r in spot.GetComponentsInChildren<Renderer>()) if (!r.transform.IsChildOf(bed.Find("SleepingBag") ?? spot.transform)) r.enabled = false;
                    float yaw = b.size.x > b.size.z ? 90f : 0f;
                    // Play-test: the bag floated on the grey-box bedroll, which hangs over the slope. Lay the bag on the
                    // ground itself, then sink the (hidden) bedroll, whose collider is the sleep spot, to the ground under it.
                    var roll = spot.transform;
                    if (Bag(bed, new Vector3(b.center.x, b.min.y, b.center.z), yaw, mat, roll, out float ground))
                    {
                        n++;
                        if (sc != null)
                        {
                            roll.position += Vector3.up * (ground - sc.bounds.min.y);
                            var rr = roll.GetComponent<Renderer>();
                            if (rr != null) rr.enabled = false;
                            Physics.SyncTransforms();
                        }
                    }
                }
            var lh = GameObject.Find("Campsite4_Bedroll");
            if (lh != null)
            {
                var c = new Vector3(425.4f, lh.transform.position.y, 256.6f);
                var tangent = Vector3.Cross(Vector3.up, lh.transform.position - c).normalized;   // along the gallery ring
                if (Bag(lh.transform, lh.transform.position, Quaternion.LookRotation(tangent).eulerAngles.y, mat, null, out _)) n++;
            }
            return n;
        }

        static bool Bag(Transform parent, Vector3 at, float yaw, Material mat, Transform skip, out float ground)
        {
            ground = at.y;
            var old = parent.Find("SleepingBag");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = Model(P + "SleepingBag/SleepingBag.fbx", parent, "SleepingBag");
            if (go == null) return false;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = mat; r.enabled = true; }
            var b = Bounds(go);
            go.transform.localScale *= 2.0f / Mathf.Max(b.size.x, b.size.y, b.size.z) / Mathf.Max(1e-4f, parent.lossyScale.x);
            b = Bounds(go);
            // Long side along yaw, lying flat.
            if (b.size.y > Mathf.Max(b.size.x, b.size.z)) go.transform.rotation = Quaternion.Euler(90f, 0f, 0f) * go.transform.rotation;
            b = Bounds(go);
            float longAxis = b.size.x >= b.size.z ? 90f : 0f;
            go.transform.rotation = Quaternion.Euler(0f, yaw - longAxis, 0f) * go.transform.rotation;
            b = Bounds(go);
            float floor;
            if (skip != null)   // the real ground: not the bedroll it replaces (nor a terrain hole)
            {
                var own = go.GetComponentsInChildren<Collider>();
                foreach (var c in own) c.enabled = false;
                Physics.SyncTransforms();
                floor = GroundProbe.Floor(new Vector3(at.x, at.y, at.z), 1.5f, 3f, skip, out var hit) ? hit.point.y : at.y;
                foreach (var c in own) c.enabled = true;
                Debug.Log($"[World] {parent.name}/SleepingBag rests on {(hit.collider != null ? GroundProbe.Describe(hit) : "nothing")}");
            }
            else floor = Floor(new Vector3(at.x, at.y + 0.3f, at.z), go);
            ground = floor;
            go.transform.position += new Vector3(at.x - b.center.x, floor - b.min.y + 0.01f, at.z - b.center.z);
            if (skip != null) LieOnSlope(go, yaw, skip);
            return true;
        }

        /// <summary>
        /// Play-test 2: the camp's sleeping bag still floated where the ground dips under one end. Tilt it to the ground
        /// under its head, foot and sides, then sink it to the lowest of them, so no end hangs in the air.
        /// </summary>
        static void LieOnSlope(GameObject go, float yaw, Transform skip)
        {
            var own = go.GetComponentsInChildren<Collider>();
            foreach (var c in own) c.enabled = false;
            Physics.SyncTransforms();
            var b = Bounds(go);
            var along = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var across = Vector3.Cross(Vector3.up, along);
            float halfL = Mathf.Max(b.extents.x, b.extents.z) * 0.85f, halfW = Mathf.Min(b.extents.x, b.extents.z) * 0.8f;
            float H(Vector3 off) => GroundProbe.Floor(b.center + off, 1.5f, 3f, skip, out var h) ? h.point.y : b.min.y;
            float head = H(along * halfL), foot = H(-along * halfL), left = H(-across * halfW), right = H(across * halfW);
            float pitch = Mathf.Atan2(head - foot, halfL * 2f) * Mathf.Rad2Deg;
            float roll = Mathf.Atan2(right - left, halfW * 2f) * Mathf.Rad2Deg;
            go.transform.RotateAround(b.center, across, -pitch);
            go.transform.RotateAround(b.center, along, roll);
            // Each end onto its own ground: the bag's lowest point onto the lowest ground under it.
            b = Bounds(go);
            float lowest = Mathf.Min(Mathf.Min(head, foot), Mathf.Min(left, right));
            go.transform.position += Vector3.up * (lowest - b.min.y + 0.01f);
            foreach (var c in own) c.enabled = true;
        }

        static int Paddles()
        {
            var boat = GameObject.Find("Boat_ActIV");
            if (boat == null) return 0;
            var old = boat.transform.Find("Paddles");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Paddles").transform;
            root.SetParent(boat.transform, false);
            var b = Bounds(boat);
            var wood = WorldAssets.Get("M_Prop_Paddle", new Color(0.5f, 0.37f, 0.23f), 0.2f, 0f);
            var fwd = boat.transform.forward; fwd.y = 0f; fwd.Normalize();
            var side = Vector3.Cross(Vector3.up, fwd);
            int n = 0;
            foreach (float s in new[] { -0.22f, 0.22f })
            {
                var p = Model(P + "Paddle/Paddle.fbx", root, "Paddle");
                if (p == null) break;
                foreach (var r in p.GetComponentsInChildren<Renderer>()) r.sharedMaterial = wood;
                var pb = Bounds(p);
                p.transform.localScale *= 1.6f / Mathf.Max(pb.size.x, pb.size.y, pb.size.z) / Mathf.Max(1e-4f, boat.transform.lossyScale.x);
                // The paddle model is long along z: lay it along the boat.
                p.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, s > 0 ? 4f : -4f, 0f);
                pb = Bounds(p);
                var at = b.center + side * s + Vector3.up * (b.extents.y * 0.1f);
                p.transform.position += at - pb.center;
                n++;
            }
            return n;
        }
    }
}
