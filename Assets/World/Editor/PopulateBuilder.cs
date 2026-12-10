using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Step 6: fills the world with life-size set dressing.
    ///  - furnishes every dressed building's floors with Flooded Grounds household props
    ///    (physics-checked: inside, under a ceiling, no wall or prop overlap)
    ///  - street clutter from Low Poly Street Pack in the town (if imported)
    ///  - creature stand-ins (bear boss, mutated dogs) at their story spawn markers
    ///  - the makeshift bow at the Act IV shore corpse
    /// Everything goes under groups named Populate_* so the step is re-runnable.
    /// </summary>
    public static class PopulateBuilder
    {
        private const string CharRoot = "Assets/Characters";
        private const string BowRoot = "Assets/Weapons/MakeshiftBow";
        private const string StreetRoot = "Assets/LowpolyStreetPack/Prefabs";

        // Household props (Flooded Grounds) with how many of each a typical floor gets.
        private static readonly (string name, int perFloor, bool knockable)[] Household = {
            ("Prop_Bed_A", 1, false), ("Prop_Bed_B", 1, false), ("Prop_Cabinet_A", 1, false), ("Prop_Cabinet_B", 1, false),
            ("Prop_LargeTable_A", 1, false), ("Prop_SmallTable_A", 1, true), ("Prop_SmallTable_B", 1, true),
            ("Prop_Chair_A", 2, true), ("Prop_Chair_B", 2, true), ("Prop_Sofa_A", 1, false),
            ("Prop_Rug_A", 1, false), ("Prop_Rug_C", 1, false), ("Prop_Vase_A", 1, true), ("Prop_Vase_B", 1, true),
        };

        private static readonly string[] FurnishSlots = {
            "ClockBuilding_2Storey", "Ruin_A", "Ruin_B", "Ruin_C", "Ruin_D", "Ruin_E",
            "House_Large_GlassBox", "House_B", "House_C", "House_D",
        };

        public static void Build()
        {
            Physics.SyncTransforms();
            FurnishInteriors();
            StreetClutter();
            AbandonedDressing.Build();
            Creatures();
            Crocodile();
            PlaceBow();
        }

        // ------------------------------------------------------------------
        // Interiors
        // ------------------------------------------------------------------
        private static void FurnishInteriors()
        {
            if (!PrefabDressing.PackPresent) return;
            var rng = new System.Random(2032);
            foreach (var slotName in FurnishSlots)
            {
                var slot = GameObject.Find(slotName)?.transform;
                if (slot == null) continue;
                Transform model = null;
                foreach (Transform c in slot) if (c.name.StartsWith("Model_")) model = c;
                if (model == null) continue;

                var old = slot.Find("Populate_Interior");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var group = new GameObject("Populate_Interior").transform;
                group.SetParent(slot, false);
                Physics.SyncTransforms();

                var b = PrefabDressing.Bounds(model.gameObject);
                // Candidate spots on a 1.5 m grid inside the footprint (1.2 m in from the walls).
                var spots = new List<Vector2>();
                for (float x = b.min.x + 1.2f; x <= b.max.x - 1.2f; x += 1.5f)
                    for (float z = b.min.z + 1.2f; z <= b.max.z - 1.2f; z += 1.5f)
                        spots.Add(new Vector2(x, z));
                Shuffle(spots, rng);

                // Floors: every distinct upward surface of the building under each spot.
                var floors = new SortedSet<float>();
                foreach (var s in spots)
                    foreach (var y in PrefabDressing.FloorsAt(new Vector3(s.x, 0f, s.y), model.gameObject))
                        floors.Add(Mathf.Round(y * 2f) / 2f);
                var floorList = MergeLevels(floors, b.max.y - 1.5f);

                foreach (float floorY in floorList)
                {
                    var queue = new List<(string, bool)>();
                    foreach (var (n, k, knock) in Household) for (int i = 0; i < k; i++) queue.Add((n, knock));
                    Shuffle(queue, rng);
                    int si = 0;
                    foreach (var (propName, knock) in queue)
                    {
                        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDressing.FgProp(propName));
                        if (prefab == null) continue;
                        for (int tries = 0; tries < 6 && si < spots.Count; tries++, si++)
                        {
                            var s = spots[si];
                            if (!InteriorFloorAt(s, floorY, model, out float y)) continue;
                            float yaw = (float)rng.NextDouble() * 360f;
                            if (!Fits(prefab, new Vector3(s.x, y, s.y), yaw)) continue;
                            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
                            inst.transform.SetPositionAndRotation(new Vector3(s.x, y, s.y), Quaternion.Euler(0f, yaw, 0f));
                            SeatOnFloor(inst, y);
                            if (knock && rng.NextDouble() < 0.35)   // abandoned: some things knocked over
                                inst.transform.rotation = Quaternion.Euler(0f, yaw, 90f);
                            Physics.SyncTransforms();
                            si++;
                            break;
                        }
                    }
                }
            }
        }

        /// <summary>Collapse floor hits less than 2.2 m apart into one level (stairs, rugs, sills).</summary>
        private static List<float> MergeLevels(SortedSet<float> ys, float maxY)
        {
            var levels = new List<float>();
            foreach (var y in ys)
            {
                if (y > maxY) continue;
                if (levels.Count == 0 || y - levels[levels.Count - 1] > 2.2f) levels.Add(y);
            }
            return levels;
        }

        /// <summary>Floor of the building at this spot near floorY, with a ceiling or upper floor above it.</summary>
        private static bool InteriorFloorAt(Vector2 s, float floorY, Transform model, out float y)
        {
            y = 0f;
            var from = new Vector3(s.x, floorY + 1.6f, s.y);
            if (!Physics.Raycast(from, Vector3.down, out var down, 2.4f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (!down.collider.transform.IsChildOf(model) || down.normal.y < 0.9f) return false;
            if (Mathf.Abs(down.point.y - floorY) > 0.6f) return false;
            // Needs a roof / next floor above: we're indoors.
            if (!Physics.Raycast(down.point + Vector3.up * 0.3f, Vector3.up, out var up, 12f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (!up.collider.transform.IsChildOf(model) || up.point.y - down.point.y < 2.2f) return false;
            y = down.point.y;
            return true;
        }

        /// <summary>True if the prop's box at this spot doesn't touch walls or other props.</summary>
        private static bool Fits(GameObject prefab, Vector3 pos, float yaw)
        {
            var b = PrefabBounds(prefab);
            var half = new Vector3(b.size.x * 0.5f + 0.15f, b.size.y * 0.5f, b.size.z * 0.5f + 0.15f);
            var centre = pos + Vector3.up * (b.size.y * 0.5f + 0.08f);
            return !Physics.CheckBox(centre, half, Quaternion.Euler(0f, yaw, 0f), ~0, QueryTriggerInteraction.Ignore);
        }

        private static readonly Dictionary<GameObject, Bounds> _bounds = new Dictionary<GameObject, Bounds>();
        private static Bounds PrefabBounds(GameObject prefab)
        {
            if (_bounds.TryGetValue(prefab, out var b)) return b;
            var tmp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            tmp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            b = PrefabDressing.Bounds(tmp);
            Object.DestroyImmediate(tmp);
            _bounds[prefab] = b;
            return b;
        }

        private static void SeatOnFloor(GameObject inst, float floorY)
        {
            var b = PrefabDressing.Bounds(inst);
            inst.transform.position += Vector3.up * (floorY + 0.01f - b.min.y);
        }

        // ------------------------------------------------------------------
        // Town street clutter (Low Poly Street Pack)
        // ------------------------------------------------------------------
        private static void StreetClutter()
        {
            var town = GameObject.Find("Zone02_Town_Buildings")?.transform;
            if (town == null) return;
            var old = town.Find("Populate_Street");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            if (!AssetDatabase.IsValidFolder(StreetRoot)) return;

            var group = new GameObject("Populate_Street").transform;
            group.SetParent(town, false);
            var terrain = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            var picks = new List<GameObject>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { StreetRoot + "/StreetProps" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                string n = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (n.StartsWith("bench") || n.StartsWith("hidrant") || n.StartsWith("mailbox") || n.StartsWith("newsboard") || n.StartsWith("phone") ||
                    n.StartsWith("roadblock") || n.StartsWith("roadcone") || n.StartsWith("fusebox") || n.StartsWith("sewercap"))
                    picks.Add(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            }
            if (picks.Count == 0) return;

            var rng = new System.Random(1212);
            var c = WorldLayout.TownCenter;
            Physics.SyncTransforms();
            for (int i = 0; i < 20; i++)
            {
                var prefab = picks[rng.Next(picks.Count)];
                // Along both kerbs, just off the 9 m street.
                float x = c.x - 46f + (float)rng.NextDouble() * 92f;
                float z = c.z + (rng.Next(2) == 0 ? -1f : 1f) * (5.3f + (float)rng.NextDouble() * 1.4f);
                float yaw = rng.Next(4) * 90f + (float)rng.NextDouble() * 20f - 10f;
                float gy = terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) : c.y;
                if (!Fits(prefab, new Vector3(x, gy, z), yaw)) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
                // Abandoned: some cones, blocks and benches knocked over.
                bool knock = prefab.name.StartsWith("RoadCone") || prefab.name.StartsWith("RoadBlock") || prefab.name.StartsWith("Bench") || prefab.name.StartsWith("NewsBoard");
                float tilt = knock && rng.NextDouble() < 0.4 ? 80f + (float)rng.NextDouble() * 15f : (float)rng.NextDouble() * 4f;
                inst.transform.SetPositionAndRotation(new Vector3(x, gy, z), Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, tilt));
                SeatOnFloor(inst, gy);
                Physics.SyncTransforms();
            }
            HandMoved.Apply(group, HandMoved.StreetKey);   // props moved by hand (Subject 22 > Remember Moved Town Props)
        }

        // ------------------------------------------------------------------
        // Creatures (visual stand-ins at spawn markers; AI comes later)
        // ------------------------------------------------------------------
        /// <summary>Some downloaded models carry their own scene lights / cameras (the alligator has two 100000-lux suns). Never import those.</summary>
        private static void StripImportedLights(string modelPath)
        {
            if (AssetImporter.GetAtPath(modelPath) is ModelImporter mi && (mi.importLights || mi.importCameras))
            {
                mi.importLights = false; mi.importCameras = false;
                mi.SaveAndReimport();
            }
        }

        private static void Creatures()
        {
            foreach (var mp in new[] { CharRoot + "/Bear/GrizzlyBear.fbx", CharRoot + "/Wolf/Wolf.fbx", CharRoot + "/Crocodile/Alligator.fbx", BowRoot + "/RecurveBow.fbx" })
                StripImportedLights(mp);
            // The wolf mesh is exported Z-up, facing -Y: stand it up facing +Z.
            var wolfRot = Quaternion.Euler(-90f, 0f, 0f);

            // Mutated looks: desaturated, washed out, blood round the mouth.
            var bearTex = MutatedFor(CharRoot + "/Bear/GrizzlyBear.fbx", Quaternion.identity, CharRoot + "/Bear/Textures/Bear_BaseColor.png",
                r => r.name.Contains("Body"), 0.92f, 0.55f, 11);
            var furTex = CreatureLook.MutatedTexture(CharRoot + "/Bear/Textures/Bear_Fur.png", null, null, 0.95f, 0.6f, 0);
            var dogTex = MutatedFor(CharRoot + "/MutatedDog/MutatedDog.obj", Quaternion.identity, CharRoot + "/MutatedDog/Textures/MutatedDog_BaseColor.png",
                r => true, 0.65f, 0.15f, 23);
            var wolfTex = MutatedFor(CharRoot + "/Wolf/Wolf.fbx", wolfRot, CharRoot + "/Wolf/Textures/Wolf_BaseColor.png",
                r => true, 0.85f, 0.45f, 37);

            var bearMat = CharacterMat("M_Bear", bearTex, CharRoot + "/Bear/Textures/Bear_Normal.png", new Color(0.97f, 0.96f, 0.95f));
            var furMat = CharacterMat("M_BearFur", furTex, null, new Color(0.97f, 0.96f, 0.95f), cutout: true);
            var collarMat = WorldAssets.Get("M_Bear_LabCollar", new Color(0.12f, 0.12f, 0.13f), 0.5f);
            var dogMat = CharacterMat("M_MutatedDog", dogTex, null, new Color(0.9f, 0.92f, 0.86f));
            var whiteWolfMat = CharacterMat("M_WhiteWolf", wolfTex, null, Color.white);
            var wolfMat = CharacterMat("M_Wolf", wolfTex, null, new Color(0.55f, 0.55f, 0.57f));
            var alphaMat = CharacterMat("M_AlphaWolf", wolfTex, null, new Color(0.36f, 0.35f, 0.38f));

            // Bear boss: ~1.6 m at the shoulder on all fours ("massive"), on the ledge over the cave exit.
            Spawn("Spawn_BearBoss_Ambush", CharRoot + "/Bear/GrizzlyBear.fbx", "Creature_BearBoss", CreatureHeights["Creature_BearBoss"], 0f, Quaternion.identity,
                r => r.name.Contains("Hair") ? furMat : r.name.Contains("Collar") ? collarMat : bearMat);

            // Mutated dogs: ~0.8 m tall.
            Spawn("Spawn_MutatedDog_ActI", CharRoot + "/MutatedDog/MutatedDog.obj", "Creature_MutatedDog", CreatureHeights["Creature_MutatedDog"], 0f, Quaternion.identity, r => dogMat);
            Spawn("Spawn_Eagle_And_2Dogs_ActVII", CharRoot + "/MutatedDog/MutatedDog.obj", "Creature_MutatedDog_A", CreatureHeights["Creature_MutatedDog_A"], 0f, Quaternion.identity, r => dogMat, new Vector3(-2f, 0f, 1f));
            Spawn("Spawn_Eagle_And_2Dogs_ActVII", CharRoot + "/MutatedDog/MutatedDog.obj", "Creature_MutatedDog_B", CreatureHeights["Creature_MutatedDog_B"], 140f, Quaternion.identity, r => dogMat, new Vector3(2f, 0f, -1.5f));

            // Act II: the radiation-mutated white wolf guarding the camp (~1.05 m to the ears).
            Spawn("Spawn_WhiteWolf_ActII", CharRoot + "/Wolf/Wolf.fbx", "Creature_WhiteWolf", CreatureHeights["Creature_WhiteWolf"], 200f, wolfRot, r => whiteWolfMat);
            // Act VII: alpha wolf (bigger, darker) + 3 wolves at the island 2 port.
            Spawn("Spawn_AlphaWolf_Pack", CharRoot + "/Wolf/Wolf.fbx", "Creature_AlphaWolf", CreatureHeights["Creature_AlphaWolf"], 210f, wolfRot, r => alphaMat);
            Spawn("Spawn_AlphaWolf_Pack", CharRoot + "/Wolf/Wolf.fbx", "Creature_Wolf_A", CreatureHeights["Creature_Wolf_A"], 170f, wolfRot, r => wolfMat, new Vector3(-3.5f, 0f, 2.5f));
            Spawn("Spawn_AlphaWolf_Pack", CharRoot + "/Wolf/Wolf.fbx", "Creature_Wolf_B", CreatureHeights["Creature_Wolf_B"], 250f, wolfRot, r => wolfMat, new Vector3(3.2f, 0f, 3f));
            Spawn("Spawn_AlphaWolf_Pack", CharRoot + "/Wolf/Wolf.fbx", "Creature_Wolf_C", CreatureHeights["Creature_Wolf_C"], 225f, wolfRot, r => wolfMat, new Vector3(0.5f, 0f, -3.8f));
        }

        /// <summary>
        /// Act IV: the mutated crocodile that wrecks the boat 9 s from the mountain shore.
        /// Lurks just under the surface beside the boat-break trigger, back and eyes showing.
        /// (The model ships without its textures, so a mottled hide is generated.)
        /// </summary>
        private static void Crocodile()
        {
            string model = CharRoot + "/Crocodile/Alligator.fbx";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(model);
            var trigger = GameObject.Find("Trigger_BoatBreak_9sFromEastShore")?.transform;
            if (src == null || trigger == null) return;
            var faceZ = Quaternion.Euler(0f, 180f, 0f);   // model faces -Z

            string hide = CharRoot + "/Crocodile/Textures/Alligator_BaseColor.png";
            if (!System.IO.File.Exists(hide))
            {
                var t = new Texture2D(1024, 1024, TextureFormat.RGBA32, false);
                for (int y = 0; y < 1024; y++)
                    for (int x = 0; x < 1024; x++)
                    {
                        float u = x / 1024f, v = y / 1024f;
                        float big = Mathf.PerlinNoise(u * 9f, v * 9f);
                        float scales = Mathf.Abs(Mathf.Sin(u * 260f + Mathf.PerlinNoise(u * 30f, v * 30f) * 3f) * Mathf.Sin(v * 210f));
                        float n = big * 0.6f + scales * 0.25f + Mathf.PerlinNoise(u * 80f, v * 80f) * 0.15f;
                        var c = Color.Lerp(new Color(0.13f, 0.14f, 0.09f), new Color(0.36f, 0.35f, 0.24f), n);
                        t.SetPixel(x, y, c);
                    }
                t.Apply();
                System.IO.File.WriteAllBytes(hide, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(hide);
            }
            var tex = MutatedFor(model, faceZ, hide, r => r.name == "American_Alligator", 0.55f, 0.12f, 51);
            var skin = CharacterMat("M_Crocodile", tex, null, new Color(0.85f, 0.86f, 0.8f));
            var eyes = WorldAssets.Get("M_Crocodile_Eyes", new Color(0.9f, 0.75f, 0.2f), 0.8f);
            eyes.SetColor("_EmissionColor", new Color(1.2f, 0.35f, 0.6f)); eyes.EnableKeyword("_EMISSION");
            var teeth = WorldAssets.Get("M_Crocodile_Teeth", new Color(0.85f, 0.8f, 0.68f), 0.3f);

            var parent = trigger.parent;
            var old = parent.Find("Creature_Crocodile_ActIV");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            inst.name = "Creature_Crocodile_ActIV";
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var m = r.name.Contains("Teeth") ? teeth : r.name.Contains("Eye") ? eyes : skin;
                var arr = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = m;
                r.sharedMaterials = arr;
            }
            // Facing the boat's path (back toward the dock), 4 m past the trigger toward the landing.
            var landing = Island01Builder.BoatLandingPoint();
            var toDock = trigger.position - new Vector3(landing.x, trigger.position.y, landing.z);
            toDock.y = 0f; toDock.Normalize();
            inst.transform.rotation = Quaternion.LookRotation(toDock, Vector3.up) * faceZ;
            // Measured from the mesh itself: a skinned mesh's renderer bounds are a loose box.
            var b = PrefabDressing.MeshBounds(inst);
            inst.transform.localScale *= 6f / Mathf.Max(b.size.x, b.size.z);   // mutated: 6 m long (B19)
            b = PrefabDressing.MeshBounds(inst);
            var pos = trigger.position - toDock * 4f;
            float waterY = WorldLayout.GreatLakeWaterY;
            // A5 / B14: lurking, so only the eyes break the surface; the back stays awash. Whichever is higher, the
            // eyes or the top of the head and back, sits 0.12 m above the water.
            float lift = waterY + 0.12f - b.max.y;   // b holds every part, the eyes included
            inst.transform.position += new Vector3(pos.x - b.center.x, lift, pos.z - b.center.z);
            // No colliders: it swims through the boat's path and must not stop it (no combat yet).
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var ambush = inst.AddComponent<CrocodileAmbush>();
            ambush.Configure(waterY, inst.transform.position.y, 180f);
            b = PrefabDressing.Bounds(inst);
            CreatureLook.AttachFx(inst.transform, Mathf.Max(b.size.x, b.size.z) * 0.7f, waterY);
        }

        /// <summary>Makes the mutated texture using a temporary upright instance to find the mouth.</summary>
        private static Texture2D MutatedFor(string modelPath, Quaternion modelRot, string texPath, System.Func<Renderer, bool> uses, float desat, float lift, int seed)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            var tmp = (GameObject)PrefabUtility.InstantiatePrefab(model);
            tmp.transform.SetPositionAndRotation(new Vector3(0f, -500f, 0f), modelRot);
            try { return CreatureLook.MutatedTexture(texPath, tmp, uses, desat, lift, seed) ?? AssetDatabase.LoadAssetAtPath<Texture2D>(texPath); }
            finally { Object.DestroyImmediate(tmp); }
        }

        /// <summary>
        /// A6 / B19: how tall each creature stands, in metres, measured on its mesh. Mutated, so bigger than life:
        /// wolves x1.3, the alpha x1.5, dogs x1.25, the bear 2.6 m (the crocodile is 6 m long, see Crocodile).
        /// The verifier checks these.
        /// </summary>
        public static readonly Dictionary<string, float> CreatureHeights = new Dictionary<string, float>
        {
            { "Creature_BearBoss", 2.6f },
            { "Creature_MutatedDog", 1.0f }, { "Creature_MutatedDog_A", 1.0f }, { "Creature_MutatedDog_B", 1.0f },
            { "Creature_WhiteWolf", 1.37f },
            { "Creature_AlphaWolf", 2.1f },
            { "Creature_Wolf_A", 1.24f }, { "Creature_Wolf_B", 1.24f }, { "Creature_Wolf_C", 1.17f },
        };

        private static void Spawn(string markerName, string modelPath, string instName, float targetHeight, float yaw, Quaternion modelRot,
            System.Func<Renderer, Material> mat, Vector3 offset = default)
        {
            var marker = GameObject.Find(markerName)?.transform;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (marker == null || model == null) return;
            var old = marker.Find(instName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, marker);
            inst.name = instName;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * modelRot;
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var m = mat(r);
                var arr = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = m;
                r.sharedMaterials = arr;
            }

            // Measured from the meshes: a skinned mesh's renderer bounds are a loose box, which made every animal
            // smaller than its target and left some standing above the ground (B19).
            var b = PrefabDressing.MeshBounds(inst);
            if (b.size.y > 0.001f) inst.transform.localScale *= targetHeight / b.size.y;

            // Stand on whatever is under the marker.
            var p = marker.position + offset;
            Physics.SyncTransforms();
            float groundY = p.y;
            bool found = false;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(inst.transform) && h.normal.y > 0.5f && (!found || h.point.y > groundY)) { groundY = h.point.y; found = true; }
            inst.transform.position = new Vector3(p.x, groundY, p.z);
            b = PrefabDressing.MeshBounds(inst);
            inst.transform.position += Vector3.up * (groundY - b.min.y);
            b = PrefabDressing.MeshBounds(inst);

            CreatureLook.AttachFx(inst.transform, Mathf.Max(b.size.x, b.size.z), groundY);
        }

        // ------------------------------------------------------------------
        // Makeshift bow at the Act IV shore corpse (mountain side of the Great Lake)
        // ------------------------------------------------------------------
        private static void PlaceBow()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BowRoot + "/RecurveBow.fbx");
            var zones = GameObject.Find("World_Root/ISLAND_01_MAIN/Zones")?.transform;
            var terrain = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            if (zones == null || terrain == null) return;

            var old = zones.Find("Pickup_MakeshiftBow_ShoreCorpse");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            // On the mountain's boat landing, at the foot of road A.
            var spot = Island01Builder.BoatLandingPoint() + new Vector3(0f, 0f, 1.5f);
            spot.y = terrain.SampleHeight(spot) + terrain.transform.position.y;
            var marker = new GameObject("Pickup_MakeshiftBow_ShoreCorpse");
            marker.transform.SetParent(zones, false);
            marker.transform.position = spot;
            var zm = marker.AddComponent<ZoneMarker>();
            zm.act = "Act IV"; zm.radius = 2f; zm.color = new Color(1f, 0.3f, 0.8f, 0.9f);
            zm.notes = "Shore corpse: Makeshift Bow + 5 arrows.";
            if (model == null) return;

            var bowMat = CharacterMat("M_Bow", BowRoot + "/Textures/bow_basecolor.png", BowRoot + "/Textures/bow_normal.png", Color.white);
            var arrowMat = CharacterMat("M_Arrow", BowRoot + "/Textures/arrow_basecolor.png", BowRoot + "/Textures/arrow_normal.png", Color.white);
            var bow = (GameObject)PrefabUtility.InstantiatePrefab(model, marker.transform);
            bow.name = "MakeshiftBow_Model";
            foreach (var r in bow.GetComponentsInChildren<Renderer>())
                r.sharedMaterial = r.name.ToLowerInvariant().Contains("arrow") ? arrowMat : bowMat;
            // Real recurve bow ~1.5 m long, lying flat on the ground.
            var b = PrefabDressing.Bounds(bow);
            float len = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (len > 0.001f) bow.transform.localScale *= 1.5f / len;
            bow.transform.rotation = Quaternion.Euler(b.size.y >= b.size.x && b.size.y >= b.size.z ? 90f : 0f, 35f, 0f);
            b = PrefabDressing.Bounds(bow);
            bow.transform.position += new Vector3(spot.x - b.center.x, spot.y + 0.02f - b.min.y, spot.z - b.center.z);
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------
        private static Material CharacterMat(string name, string albedo, string normal, Color tint, bool cutout = false)
            => CharacterMat(name, AssetDatabase.LoadAssetAtPath<Texture2D>(albedo), normal, tint, cutout);

        private static Material CharacterMat(string name, Texture2D a, string normal, Color tint, bool cutout = false)
        {
            var mat = WorldAssets.Get(name, tint, 0.15f);
            mat.SetColor("_BaseColor", tint);
            if (a != null) mat.SetTexture("_BaseMap", a);
            if (normal != null)
            {
                var imp = AssetImporter.GetAtPath(normal) as TextureImporter;
                if (imp != null && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; imp.SaveAndReimport(); }
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
                if (n != null) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); }
            }
            if (cutout)
            {
                mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", 0.4f); mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_Cull", 0f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (list[i], list[j]) = (list[j], list[i]); }
        }
    }
}
