using System.Linq;
using System.Collections.Generic;
using Subject22.Interaction;
using Subject22.Items;
using Subject22.Player;
using Subject22.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Step 8: makes the generated world playable. It adds:
    /// - the first-person Player (the team's controller, interaction and inventory, plus PlayerTraversal
    ///   and PlayerDevTools), standing by the bed in the starting bunker
    /// - Ladder volumes in both bunker shafts and an opening hatch lid on both bunkers
    /// - WaterVolumes on the lakes and ponds so the player swims instead of walking on the lake bed
    /// - Pickups on the story items and searchable loot on the organizer crates
    /// - Interactables on the radio and the Interact_* story points (they show the marker notes as subtitles)
    /// - the F2-F12 teleport list for play-testing
    /// Runs at the end of step 6 too, so every rebuild stays playable. Safe to run again.
    /// </summary>
    public static class PlayableBuilder
    {
        const string ItemFolder = "Assets/_Project/Data/Items/";

        [MenuItem("Subject 22/Build Steps/8 - Player and interactions", false, 8)]
        public static void MenuBuild()
        {
            if (!WorldBootstrapper.NotPlaying()) return;
            Build();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("Step 8 done: press Play. F1 in game shows the controls.");
        }

        public static void Build()
        {
            var report = new List<string>();
            // The camp toolboxes are rebuilt near the end (they follow the fast travel spots). Remove the old ones
            // first: things placed before then (the beacon, the fast travel spots) landed on top of them, then hung
            // in the air once they were rebuilt somewhere else.
            var oldCrafting = Find(CraftingRoot);
            if (oldCrafting != null) Object.DestroyImmediate(oldCrafting.gameObject);
            var player = BuildPlayer(report);
            AddWater(report);
            AddLadderAndHatch(report, "Zone01_StartingBunker", "Bunker_Ladder", "Bunker_LadderShaft");
            AddLadderAndHatch(report, "Zone06_ChurchBunker_Campsite3", "Ladder", "Zone06_ChurchBunker_Campsite3");
            AddPickups(report);
            AddLightPickups(report);
            AddLakeTrinkets(report);
            AddBrambleBarrier(report);
            AddCrawlGap(report);
            AddLootCrates(report);
            AddFoodCans(report);
            AddFloorBandage(report);
            AddStoryInteractions(report);
            AddGrappleRopes(report);
            AddActGates(report);
            AddLighthouseGate(report);
            Act7Builder.Build(report);
            AddBoat(report);
            AddCaveFlood(report);
            FixParticleVelocityModes(report);
            AddCreatureCombat(report);
            AddEagles(report);
            AddAmbientLife(report);
            AddAreas(report);
            AddFastTravel(player, report);
            AddCraftingStations(report);
            AddPaddleWood(report);
            AddHookGuide(report);
            AddWorldMap(player, report);
            AddTeleports(player, report);
            Debug.Log("PlayableBuilder:\n  " + string.Join("\n  ", report));
        }

        // ------------------------------------------------------------------ player

        static GameObject BuildPlayer(List<string> report)
        {
            foreach (var old in Object.FindObjectsByType<FirstPersonController>(FindObjectsInactive.Include))
                Object.DestroyImmediate(old.gameObject);

            var spawn = Find("Marker_Spawn_Bed");
            Vector3 pos = spawn != null ? Ground(spawn.position, 0.5f, 3f) : WorldLayout.BunkerCenter;

            var player = new GameObject("Player") { tag = "Player" };
            player.transform.position = pos + Vector3.up * 0.05f;
            var radio = Find("Prop_WarRadio");
            if (radio != null)
            {
                var d = radio.position - pos; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) player.transform.rotation = Quaternion.LookRotation(d);
            }

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.4f;

            // Take over the scene's camera settings (far clip for the distant peaks, URP data), then turn it off.
            Camera sceneCam = null;
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
                if (c.name == "Main Camera" || c.CompareTag("MainCamera")) { sceneCam = c; break; }

            var camGo = new GameObject("PlayerCamera") { tag = "MainCamera" };
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            var cam = camGo.AddComponent<Camera>();
            if (sceneCam != null) cam.CopyFrom(sceneCam);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 6000f); // the distant peaks stand 2-4.5 km out
            cam.fieldOfView = 70f;
            camGo.AddComponent<AudioListener>();
            if (sceneCam != null) sceneCam.gameObject.SetActive(false);

            player.AddComponent<PlayerStamina>();
            player.AddComponent<FirstPersonController>();
            var inv = player.AddComponent<Inventory>();
            var knife = Item("RustyKnife");
            if (knife != null)
            {
                var so = new SerializedObject(inv);
                var list = so.FindProperty("startingItems");
                list.arraySize = 1;
                list.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = knife;
                list.GetArrayElementAtIndex(0).FindPropertyRelative("amount").intValue = 1;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            player.AddComponent<PlayerInteractor>();
            player.AddComponent<InteractionPromptUI>();
            player.AddComponent<PickupFeedUI>();
            player.AddComponent<PlayerDebugHUD>();
            player.AddComponent<PlayerTraversal>();
            player.AddComponent<HandLight>().Configure(Item("ElectricTorch"), Item("Lantern"), Item("Firetorch"), Item("Lighter"));
            // F1 / F2: melee, parry and dodge, with the GDD weapon damage table (light / heavy).
            var weapons = new List<Subject22.Combat.PlayerCombat.Weapon>();
            foreach (var (item, light, heavy, reach, blade) in WeaponTable)
            {
                var def = Item(item);
                if (def == null) continue;
                var w = new Subject22.Combat.PlayerCombat.Weapon { item = def, light = light, heavy = heavy, reach = reach, bladeLength = blade };
                // Real models from 3dmodels (8 Dec): kitchen knife = rusty knife, machete, katana = rusty sword.
                if (WeaponModels.TryGetValue(item, out var wm))
                {
                    w.model = AssetDatabase.LoadAssetAtPath<GameObject>(wm.path);
                    w.modelMaterial = PbrMaterial(wm.mat, wm.texPrefix, wm.albedo, wm.normal, wm.ao, 0.45f, 0.75f);
                    w.modelTip = wm.tip; w.modelUp = wm.up; w.modelLength = wm.length;
                }
                weapons.Add(w);
            }
            player.AddComponent<Subject22.Combat.PlayerCombat>().Configure(weapons);
            // F4: the bow (RMB draw, LMB loose), with the GDD damage (100 body, 200 headshot).
            var bows = new List<Subject22.Combat.PlayerBow.Bow>();
            foreach (var (item, damage, head) in BowTable)
            {
                var def = Item(item);
                if (def != null) bows.Add(new Subject22.Combat.PlayerBow.Bow { item = def, damage = damage, headMultiplier = head });
            }
            player.AddComponent<Subject22.Combat.PlayerBow>().Configure(bows, Item("Arrow"));
            player.AddComponent<Subject22.UI.AreaDiscovery>();
            player.AddComponent<Subject22.UI.WorldMap>();
            player.AddComponent<PlayerDevTools>();
            player.AddComponent<Survivor>();   // the team's health system (radiation zones and falls hurt through it)
            // F5: hit reactions, and the death screen that wakes you at the last camp found.
            player.AddComponent<Subject22.Combat.PlayerHitReaction>();
            player.AddComponent<Subject22.UI.DeathScreen>();
            var wheel = player.AddComponent<Subject22.UI.InventoryWheel>();   // hold Tab (I1)
            {
                // Fixed slots: weapons, lights, food and tools always in the same place, empty until found.
                var so = new SerializedObject(wheel);
                var list = so.FindProperty("fixedSlots");
                list.arraySize = 0;
                foreach (var name in new[] { "RustyKnife", "MacheteKnife", "RustySword", "SwordBowHybrid", "MakeshiftBow", "Crowbar",
                                             "ElectricTorch", "Lantern", "Firetorch", "CanOfFood", "GrapplingHook", "Binoculars" })
                {
                    var def = Item(name);
                    if (def == null) continue;
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = def;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            player.AddComponent<Subject22.UI.WorldMarkers>();     // loot markers (the objective marker is Objectives')
            // I4: crafting at the camps (the stations are placed by AddCraftingStations).
            var recipes = new List<Crafting.Recipe>();
            foreach (var r in RecipeTable)
            {
                var output = Item(r.output);
                if (output == null) { report.Add($"recipe {r.id}: no item {r.output}"); continue; }
                var inputs = new List<ItemAmount>();
                foreach (var (item, n) in r.inputs)
                {
                    var def = Item(item);
                    if (def != null) inputs.Add(new ItemAmount(def, n)); else report.Add($"recipe {r.id}: no item {item}");
                }
                var needs = new List<ItemDefinition>();
                foreach (var t in r.needsAny) { var def = Item(t); if (def != null) needs.Add(def); }
                recipes.Add(new Crafting.Recipe { id = r.id, label = r.label, description = r.description, inputs = inputs, output = output,
                                                  outputCount = r.count, minLevel = r.level, needsAny = needs });
            }
            player.AddComponent<Crafting>().Configure(recipes);
            // U3, S4: XP and levels, and the objective chain with its HUD marker.
            player.AddComponent<Subject22.Progress.Experience>();
            player.AddComponent<Subject22.Progress.Objectives>();
            player.AddComponent<Subject22.UI.ActBanner>();        // "ACT N ... COMPLETED" title card
            player.AddComponent<Subject22.UI.TutorialCards>();    // field-guide cards the first time a mechanic comes up

            report.Add($"Player at {player.transform.position:F1} (scene camera '{(sceneCam ? sceneCam.name : "none")}' turned off)");
            return player;
        }

        // ------------------------------------------------------------------ water

        static void AddWater(List<string> report)
        {
            int n = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
            {
                if (!r.name.StartsWith("Water_") || r.GetComponentInParent<FirstPersonController>() != null) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                // B20: the Great Lake (with the moat and lower lake) sits at WorldLayout.GreatLakeWaterY. Older scenes have
                // the mesh built at 8 m, some moved down by hand: move the object so the surface is at the layout height.
                if (r.name == "Water_GreatLake" && Mathf.Abs(r.bounds.max.y - WorldLayout.GreatLakeWaterY) > 0.01f)
                {
                    float shift = WorldLayout.GreatLakeWaterY - r.bounds.max.y;
                    r.transform.position += Vector3.up * shift;
                    report.Add($"lake moved {shift:+0.0;-0.0} m to y {WorldLayout.GreatLakeWaterY}");
                }
                var w = GetOrAdd<WaterVolume>(r.gameObject);
                w.surfaceY = r.bounds.max.y;
                w.footprintFromMesh = mf.sharedMesh.vertexCount > 200 && mf.sharedMesh.isReadable;
                w.cellSize = 2f;
                n++;
            }
            report.Add($"{n} water volumes");
        }

        // ------------------------------------------------------------------ ladders and hatches

        static void AddLadderAndHatch(List<string> report, string rootName, string ladderName, string lidParentName)
        {
            var root = Find(rootName);
            if (root == null) { report.Add($"skipped {rootName}: not found"); return; }
            var ladder = FindUnder(root, ladderName);
            var lidParent = lidParentName == rootName ? root : FindUnder(root, lidParentName);
            var lid = lidParent != null ? FindUnder(lidParent, "Hatch_Lid") : null;
            if (ladder == null || lid == null) { report.Add($"skipped {rootName}: ladder or hatch lid missing"); return; }

            var rungs = Bounds(ladder);
            var lidCol = lid.GetComponent<Collider>();
            var lidB = lidCol != null ? lidCol.bounds : Bounds(lid);

            // Ladder faces from the hole's centre towards the rungs, snapped to the main axis.
            Vector3 d = rungs.center - lidB.center; d.y = 0f;
            Vector3 facing = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));

            var old = FindUnder(root, "Ladder_ClimbVolume");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var vol = new GameObject("Ladder_ClimbVolume");
            vol.transform.SetParent(root, true);
            float bottom = rungs.min.y - 0.15f;
            float top = lidB.min.y + 0.05f; // floor level at the hatch
            vol.transform.position = new Vector3(lidB.center.x, (bottom + top + 0.3f) * 0.5f, lidB.center.z);
            vol.transform.rotation = Quaternion.LookRotation(facing);
            var box = vol.AddComponent<BoxCollider>();
            box.isTrigger = true;
            float w = Mathf.Max(0.8f, Mathf.Min(lidB.size.x, lidB.size.z) - 0.2f);
            box.size = new Vector3(w, top + 0.3f - bottom, w);
            vol.AddComponent<Ladder>();

            // Hinge the lid on the side away from the ladder, so it swings up out of the way of the exit.
            Transform hinge = lid.parent != null && lid.parent.name == "Hatch_Hinge" ? lid.parent : null;
            if (hinge == null)
            {
                var hg = new GameObject("Hatch_Hinge");
                hinge = hg.transform;
                hinge.SetParent(lid.parent, true);
                float half = Mathf.Abs(Vector3.Dot(lidB.extents, new Vector3(Mathf.Abs(facing.x), 0f, Mathf.Abs(facing.z))));
                hinge.position = new Vector3(lidB.center.x, lidB.max.y, lidB.center.z) - facing * half;
                hinge.rotation = Quaternion.LookRotation(facing);
                lid.SetParent(hinge, true);
            }
            var open = GetOrAdd<Openable>(hinge.gameObject);
            var so = new SerializedObject(open);
            so.FindProperty("movingPart").objectReferenceValue = hinge;
            so.FindProperty("motion").enumValueIndex = 0; // swing
            so.FindProperty("swingAngle").floatValue = -115f;
            so.FindProperty("swingAxis").vector3Value = Vector3.right;
            so.FindProperty("openSeconds").floatValue = 0.9f;
            so.FindProperty("openPrompt").stringValue = "Open hatch";
            so.FindProperty("closePrompt").stringValue = "Close hatch";
            so.ApplyModifiedPropertiesWithoutUndo();
            var wallT = FindUnder(root, "Shaft_W");
            AddHatchCollar(root, lidB, top - 0.05f, wallT);
            AddShaftLamp(root, lidB, top, facing);
            report.Add($"{rootName}: ladder {bottom:0.0}-{top:0.0} m facing {facing}, hatch opens");
        }

        /// <summary>
        /// B12: an open hatch showed only black (an unlit shaft against dark walls). A caged bulb on the shaft wall
        /// opposite the ladder, 1 m under the hatch, so the opening reads from above and the ladder can be seen.
        /// </summary>
        static void AddShaftLamp(Transform root, Bounds lid, float top, Vector3 facing)
        {
            var old = FindUnder(root, "Shaft_Lamp");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var lamp = new GameObject("Shaft_Lamp").transform;
            lamp.SetParent(root, true);
            lamp.position = new Vector3(lid.center.x, top - 1f, lid.center.z) - facing * 0.9f;
            lamp.rotation = Quaternion.LookRotation(facing);
            var glow = WorldAssets.Get("M_ShaftBulb", new Color(1f, 0.85f, 0.55f), 0.6f);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(2.2f, 1.6f, 0.8f));
            EditorUtility.SetDirty(glow);
            var metal = WorldAssets.Get("M_MetalDark", new Color(0.18f, 0.18f, 0.18f), 0.4f, 0.7f);
            Part(lamp, PrimitiveType.Cube, new Vector3(0f, 0f, -0.04f), new Vector3(0.14f, 0.14f, 0.04f), metal);   // wall plate
            Part(lamp, PrimitiveType.Sphere, new Vector3(0f, 0f, 0.06f), new Vector3(0.09f, 0.09f, 0.09f), glow);
            Part(lamp, PrimitiveType.Cube, new Vector3(0f, 0f, 0.06f), new Vector3(0.13f, 0.012f, 0.13f), metal);  // cage bar
            var lightGo = new GameObject("Shaft_Lamp_Light");
            lightGo.transform.SetParent(lamp, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.82f, 0.55f);
            light.range = 7f;
            light.intensity = 2.5f;
            light.shadows = LightShadows.None;
        }

        /// <summary>
        /// The terrain hole for a hatch is cut on the heightmap grid, so it reaches up to ~0.5 m past
        /// the shaft walls and leaves a crack to fall into. A concrete collar at ground level covers it.
        /// </summary>
        static void AddHatchCollar(Transform root, Bounds lid, float groundY, Transform wallForMaterial)
        {
            // Ground height from the terrain just outside the hole (SampleHeight ignores holes).
            var terrain = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            if (terrain != null)
            {
                float sum = 0f;
                for (int k = 0; k < 4; k++)
                {
                    var q = lid.center + Quaternion.Euler(0f, k * 90f, 0f) * new Vector3(2.2f, 0f, 0f);
                    sum += terrain.SampleHeight(q) + terrain.transform.position.y;
                }
                groundY = sum / 4f;
            }
            var old = FindUnder(root, "Hatch_Collar");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var collar = new GameObject("Hatch_Collar").transform;
            collar.SetParent(root, true);
            var mat = wallForMaterial != null ? wallForMaterial.GetComponent<Renderer>()?.sharedMaterial : null;
            if (mat == null) mat = WorldAssets.Get("M_HatchCollar", new Color(0.45f, 0.44f, 0.42f), 0.1f);

            const float inner = 1.1f, outer = 2.0f, thick = 0.3f;   // shaft walls end 1.1 m out
            Vector3 c = new Vector3(lid.center.x, groundY + 0.02f - thick * 0.5f, lid.center.z);
            float w = outer - inner, mid = (outer + inner) * 0.5f;
            WorldAssets.Box(collar, "Collar_N", c + new Vector3(0f, 0f, mid) - collar.position, new Vector3(outer * 2f, thick, w), mat);
            WorldAssets.Box(collar, "Collar_S", c + new Vector3(0f, 0f, -mid) - collar.position, new Vector3(outer * 2f, thick, w), mat);
            WorldAssets.Box(collar, "Collar_E", c + new Vector3(mid, 0f, 0f) - collar.position, new Vector3(w, thick, inner * 2f), mat);
            WorldAssets.Box(collar, "Collar_W", c + new Vector3(-mid, 0f, 0f) - collar.position, new Vector3(w, thick, inner * 2f), mat);
        }

        // ------------------------------------------------------------------ pickups

        struct Loot
        {
            public string marker, prompt; public float hold; public (string item, int n)[] items; public string lockFlag, lockedPrompt;
            public Loot(string marker, string prompt, float hold, params (string, int)[] items)
            { this.marker = marker; this.prompt = prompt; this.hold = hold; this.items = items; lockFlag = null; lockedPrompt = null; }
            public Loot Locked(string flag, string text) { lockFlag = flag; lockedPrompt = text; return this; }
        }

        /// <summary>Story-needed loot is a long press of E; everything else (crates, food, trinkets, bodies) is a quick tap.</summary>
        public const float StoryHold = 1.5f;

        static readonly Loot[] StoryLoot =
        {
            // GDD Act II: the rusty sword, 5 scrap and 15 wires are in the bag by the camp generator, reachable once the white wolf is dead.
            new Loot("Pickup_Crowbar_T1", "", StoryHold, ("Crowbar", 1)),
            new Loot("Pickup_GrapplingHook_Y65", "", StoryHold, ("GrapplingHook", 1)),
            new Loot("Pickup_Binoculars", "", StoryHold, ("Binoculars", 1)),
            new Loot("Pickup_MakeshiftBow_ShoreCorpse", "Take the makeshift bow", StoryHold, ("MakeshiftBow", 1), ("Arrow", 10)),   // play-test: 10 arrows at first
            new Loot("Loot_Bag_5Scrap_15Wires", "Search the bag", StoryHold, ("RustySword", 1), ("ScrapMetal", 5), ("Wire", 15))
                .Locked("act2_white_wolf_defeated", "The wolf won't let you near the camp"),
            new Loot("Loot_2Batteries_Tape_Wires", "Search the shelf", StoryHold, ("Battery", 2), ("Tape", 1), ("Wire", 5)),
            new Loot("Crate_10_Batteries", "Open the battery crate", StoryHold, ("Battery", 10)),
        };

        static void AddPickups(List<string> report)
        {
            int n = 0;
            var missing = new List<string>();
            foreach (var l in StoryLoot)
            {
                var m = Find(l.marker);
                if (m == null) { missing.Add(l.marker); continue; }
                // A real model where we have one (the crowbar), else the marker's own model, else a small stand-in.
                if (Models.TryGetValue(l.marker, out var model)) PlaceModel(m, model.path, model.length, model.mat());
                var target = ColliderTarget(m, l.marker.StartsWith("Pickup_") ? Placeholder.Tool : Placeholder.Box);
                MakePickup(target, l.items, l.prompt, l.hold, l.lockFlag, l.lockedPrompt);
                n++;
            }
            if (AddClockBeat()) n++;
            // The old camp sword stand-in: no longer a pickup (the wolf carries the sword).
            var oldSword = Find("Pickup_RustySword");
            if (oldSword != null)
            {
                foreach (var pk in oldSword.GetComponents<Pickup>()) Object.DestroyImmediate(pk);
                foreach (var n2 in new[] { "Placeholder", "PickupModel", "PickupCollider" })
                {
                    var ch = oldSword.Find(n2);
                    if (ch != null) Object.DestroyImmediate(ch.gameObject);
                }
            }
            report.Add($"{n} story pickups" + (missing.Count > 0 ? " (missing: " + string.Join(", ", missing) + ")" : ""));
        }

        /// <summary>
        /// Act I clock (playtest): it lies among loose rubble on the upper floor of the two-storey house. Hold E to pick
        /// it up, a short close-up, then E takes the 2 batteries out of its back (ClockBeat). No battery lies on the floor.
        /// </summary>
        static bool AddClockBeat()
        {
            var m = Find("Prop_WallClock_2Batteries");
            if (m == null) return false;
            foreach (var pk in m.GetComponentsInChildren<Pickup>(true)) Object.DestroyImmediate(pk);   // the old "take the batteries" pickup
            if (Models.TryGetValue(m.name, out var model)) PlaceModel(m, model.path, model.length, model.mat());
            var oldBox = m.Find("Placeholder");   // a grey box here looked like batteries on the floor
            if (oldBox != null) Object.DestroyImmediate(oldBox.gameObject);
            var clock = m.Find("PickupModel");
            // Step 6 also drops the pack's clock (Prop_Clock_A) on this spot: keep one clock only.
            var packClock = m.Find("Prop_Clock_A");
            if (packClock != null)
            {
                if (clock != null) Object.DestroyImmediate(packClock.gameObject);
                else { clock = packClock; if (clock.GetComponentInChildren<Collider>() == null) clock.gameObject.AddComponent<BoxCollider>(); }
            }
            if (clock != null && clock.name == "PickupModel")
            {
                // Lying on its back on the boards, not standing upright.
                var b = StoneLibrary.RenderBounds(clock.gameObject);
                clock.rotation = Quaternion.Euler(-90f, m.name.Length * 41f % 360f, 0f);
                var b2 = StoneLibrary.RenderBounds(clock.gameObject);
                clock.position += new Vector3(b.center.x - b2.center.x, b.min.y - b2.min.y, b.center.z - b2.center.z);
            }
            if (clock != null && clock.name == "PickupModel")
            {
                // Play-test: the dial showed as a small ellipse, and there was no battery box on the back.
                float restY = StoneLibrary.RenderBounds(clock.gameObject).min.y;
                DressClock(clock);
                clock.position += Vector3.up * (restY - StoneLibrary.RenderBounds(clock.gameObject).min.y);   // still lying on the boards
            }
            if (clock == null) { ColliderTarget(m, Placeholder.Box); clock = m.Find("Placeholder"); }   // no clock model at all
            var beat = GetOrAdd<Subject22.Story.ClockBeat>(m.gameObject);
            beat.Configure(Item("Battery"), 2, clock != null ? clock : m);
            EditorUtility.SetDirty(beat);
            // Loose broken plaster round it: it fell off the wall with part of it.
            var floorAt = clock != null ? StoneLibrary.RenderBounds(clock.gameObject).center : m.position;
            AbandonedDressing.Debris(m.parent != null ? m.parent : m, "Clock_Rubble", new Vector3(floorAt.x, m.position.y, floorAt.z), 1.1f, 14, 22);
            return true;
        }

        /// <summary>Where the white dial is in Clock.jpg (a photo of a clock on a wall), as a texture scale and offset.</summary>
        static readonly Vector2 DialScale = new Vector2(985f / 2654f, 1019f / 3868f), DialOffset = new Vector2(795f / 2654f, 1f - 2437f / 3868f);

        /// <summary>
        /// The clock model maps the whole photo onto its face, so the dial was a small ellipse in a white field. A disc
        /// with just the dial (cropped by texture scale and offset) lies on the face, and a black battery box sits on the
        /// back, where the close-up (ClockBeat) turns the clock over to show it. The face is the model's thinnest axis,
        /// on its + side (ClockBeat shows +Z to the camera first).
        /// </summary>
        static void DressClock(Transform model)
        {
            foreach (var n in new[] { "Clock_Dial", "Clock_BatteryBox" })
            {
                var old = model.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            bool any = false;
            var lb = new Bounds();
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) >> 1) - 1));
                    var lp = model.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any) { lb = new Bounds(lp, Vector3.zero); any = true; } else lb.Encapsulate(lp);
                }
            }
            if (!any) return;
            int thin = lb.size.z <= lb.size.x && lb.size.z <= lb.size.y ? 2 : lb.size.y <= lb.size.x ? 1 : 0;
            var normal = thin == 2 ? Vector3.forward : thin == 1 ? Vector3.up : Vector3.right;
            float dia = thin == 2 ? Mathf.Min(lb.size.x, lb.size.y) : thin == 1 ? Mathf.Min(lb.size.x, lb.size.z) : Mathf.Min(lb.size.y, lb.size.z);
            var turn = Quaternion.FromToRotation(Vector3.forward, normal);
            Vector3 Along(float t) { var c = lb.center; c[thin] = t; return c; }

            // The dial.
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Environment/Clock/Textures/Clock.jpg");
            var dialMat = WorldAssets.Get("M_Clock_Dial", Color.white, 0.55f, 0f);
            if (tex != null) dialMat.SetTexture("_BaseMap", tex);
            // Mirrored left-right (play-test: 1, 2, 3 were on the left of the 12), seen from the front.
            dialMat.SetTextureScale("_BaseMap", new Vector2(-DialScale.x, DialScale.y));
            dialMat.SetTextureOffset("_BaseMap", new Vector2(DialOffset.x + DialScale.x, DialOffset.y));
            dialMat.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(dialMat);
            var dial = new GameObject("Clock_Dial");
            dial.transform.SetParent(model, false);
            dial.transform.localPosition = Along(lb.max[thin] + dia * 0.004f);
            dial.transform.localRotation = turn;
            dial.transform.localScale = new Vector3(dia * 0.86f, dia * 0.86f, 1f);
            dial.AddComponent<MeshFilter>().sharedMesh = DialDisc();
            var dr = dial.AddComponent<MeshRenderer>();
            dr.sharedMaterial = dialMat;
            dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The battery box on the back, in the lower half, as on a real wall clock.
            var black = WorldAssets.Get("M_Clock_BatteryBox", new Color(0.03f, 0.03f, 0.035f), 0.35f, 0.1f);
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Clock_BatteryBox";
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.transform.SetParent(model, false);
            float depth = dia * 0.07f;
            box.transform.localRotation = turn;
            box.transform.localPosition = Along(lb.min[thin] - depth * 0.5f) + turn * Vector3.down * (dia * 0.1f);
            box.transform.localScale = new Vector3(dia * 0.34f, dia * 0.2f, depth);
            box.GetComponent<Renderer>().sharedMaterial = black;
        }

        /// <summary>A flat disc of radius 0.5 facing +Z, UVs 0-1 across it (saved once).</summary>
        static Mesh DialDisc()
        {
            const string path = "Assets/World/Prefabs/Generated/Clock_DialDisc.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            WorldAssets.EnsureFolder("Assets/World/Prefabs/Generated");
            const int n = 48;
            var v = new List<Vector3> { Vector3.zero };
            var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var tri = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f, 0f);
                v.Add(p); uv.Add(new Vector2(p.x + 0.5f, p.y + 0.5f));
                if (i > 0) { tri.Add(0); tri.Add(i + 1); tri.Add(i); }   // clockwise seen from +Z
            }
            mesh = new Mesh { name = "Clock_DialDisc" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            var normals = new Vector3[v.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.forward;
            mesh.normals = normals;
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // ------------------------------------------------------------------ hand lights (TODO P5, B3)

        enum LightModel { Lantern, Firetorch, Lighter, Electric }

        /// <summary>
        /// The lights the player carries (HandLight, F): the lantern on the dock (Act IV), the firetorch at the woods
        /// camp (Act II, for the Act III cave) and the lighter on the cave's survivor corpse. A trigger at the cave's
        /// "torch dies" spot burns the firetorch out. Small grey-box models until real ones are downloaded.
        /// </summary>
        static void AddLightPickups(List<string> report)
        {
            var made = new List<string>();
            TerrainPaintKeeper.RefreshColliders();   // terrain holes (the cave mouth) up to date before placing

            var lantern = Find("Pickup_Lantern");
            var deck = Find("Dock_Deck");
            if (lantern != null && deck != null)
            {
                // The step 3 marker hangs over the water where the old stand-in boat was: put it on the deck's end.
                var db = deck.GetComponent<Collider>().bounds;
                lantern.position = new Vector3(db.max.x - 1.2f, db.max.y + 0.3f, db.center.z - 0.6f);
            }
            if (LightPickup(lantern, LightModel.Lantern, "Lantern", "Take the lantern")) made.Add("lantern (dock)");

            // GDD Act III: the firetorch lies at the cave entrance by a dead survivor, with the lighter to light it.
            // (Was at the woods camp.) The body is still to come (TODO P10).
            var camp = Find("Camp_ActII");
            var oldTorch = camp != null ? FindUnder(camp, "Pickup_Firetorch") : null;
            if (oldTorch != null) Object.DestroyImmediate(oldTorch.gameObject);
            var mouth = Find("Marker_CaveMouth_Entrance");
            if (mouth != null)
            {
                var into = mouth.position - WorldLayout.RadPondCenter; into.y = 0f; into.Normalize();
                var side = Vector3.Cross(Vector3.up, into);
                var world = Find("World_Root");
                var spot = world != null ? world.Find("CaveEntrance_Survivor") : null;
                if (spot == null) { spot = new GameObject("CaveEntrance_Survivor").transform; spot.SetParent(world, false); }
                var torch = FindUnder(spot, "Pickup_Firetorch");
                if (torch == null) { torch = new GameObject("Pickup_Firetorch").transform; torch.SetParent(spot, false); }
                // Beside the lighter, on the side away from the body (BodiesBuilder lays it 0.9 m +x, 0.4 m +z of the lighter).
                var lighterSpot = mouth.position + into * 1.9f + side * 0.8f;
                torch.position = Ground(lighterSpot - new Vector3(0.9f, 0f, 0.4f).normalized * 1.1f, 1.2f, 6f) + Vector3.up * 0.3f;   // from head height: not onto the rock above
                if (LightPickup(torch, LightModel.Firetorch, "Firetorch", "Take the torch")) made.Add("firetorch (cave entrance)");
                LogFloor(torch);
                var lighterAt = Find("Marker_SurvivorCorpse_Lighter");
                if (lighterAt != null)
                {
                    lighterAt.position = Ground(lighterSpot, 1.2f, 6f) + Vector3.up * 0.3f;
                    if (LightPickup(lighterAt, LightModel.Lighter, "Lighter", "Take the lighter")) made.Add("lighter (cave entrance)");
                    LogFloor(lighterAt);
                }
            }

            // The electric torch in the starting bunker, on the small table by the lamp (the player asked for one there;
            // in the GDD it comes out of the backpack in Act III - S8).
            var smallTable = Find("FG_Prop_SmallTable_B");
            if (smallTable != null)
            {
                Physics.SyncTransforms();   // the bunker furniture was just rebuilt in this step
                var tb = PrefabDressing.Bounds(smallTable.gameObject);
                var et = FindUnder(smallTable.parent, "Pickup_ElectricTorch_Bunker");
                if (et == null) { et = new GameObject("Pickup_ElectricTorch_Bunker").transform; et.SetParent(smallTable.parent, false); }
                et.position = new Vector3(tb.center.x + tb.extents.x * 0.35f, tb.max.y + 0.3f, tb.center.z - tb.extents.z * 0.4f);   // clear of the lamp
                if (LightPickup(et, LightModel.Electric, "ElectricTorch", "Take the electric torch")) made.Add("electric torch (bunker table)");
            }

            var dies = Find("Marker_TorchDies_BearRoar");
            if (dies != null)
            {
                var box = GetOrAdd<BoxCollider>(dies.gameObject);
                box.isTrigger = true;
                box.size = new Vector3(5f, 3.5f, 5f);
                var t = GetOrAdd<Subject22.Story.StoryTrigger>(dies.gameObject);
                var so = new SerializedObject(t);
                so.FindProperty("setsFlag").stringValue = "act3_torch_died";
                so.FindProperty("skipIfFlag").stringValue = "act3_torch_died";
                var say = so.FindProperty("sayLines");
                say.arraySize = 2;
                say.GetArrayElementAtIndex(0).stringValue = "The torch... it's burning out.";
                say.GetArrayElementAtIndex(1).stringValue = "What was that? Something big, up ahead.";
                so.ApplyModifiedPropertiesWithoutUndo();
                made.Add("torch-dies trigger");
            }
            report.Add("hand lights: " + string.Join(", ", made));
        }

        // ------------------------------------------------------------------ Act III bramble barrier (torch puzzle)

        /// <summary>
        /// Makes the cave's bramble barrier (step 2, decoration only) a real block on the main route, burned away with
        /// the lit firetorch (BrambleBarrier). The wall fills the tunnel from below the floor to above the ceiling and
        /// runs into the rock either side, so it can't be crawled under or squeezed past.
        /// </summary>
        /// <summary>Height of the crawl gap's invisible ceiling over its floor: under a crouch (1.0 m), over a crawl (0.6 m).</summary>
        public const float CrawlCeiling = 0.8f;

        /// <summary>
        /// The cave's tight gap (main route nodes 4-5) is crawl-only (play-test: crouching got through its 1.07 m).
        /// An invisible ceiling 0.8 m over the floor runs the length of it, and a CrawlHint trigger before each end
        /// says "Press Z to crawl".
        /// </summary>
        static void AddCrawlGap(List<string> report)
        {
            var marker = Find("Marker_CrouchGap_MainRoute");
            if (marker == null) { report.Add("crawl gap: Marker_CrouchGap_MainRoute missing (run step 2)"); return; }
            foreach (var n in new[] { "CrawlGap_Ceiling", "CrawlGap_Hint_In", "CrawlGap_Hint_Out" })
            {
                var old = marker.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            var M = WorldLayout.CaveMainPath;
            Vector3 a = M[4].p, b = M[5].p;
            var along = b - a; along.y = 0f;
            float len = along.magnitude;
            var rot = Quaternion.LookRotation(along.normalized, Vector3.up);
            float width = Mathf.Max(M[4].rx, M[5].rx) * 2f + 1.5f;   // into the rock either side
            float floor = Mathf.Max(a.y, b.y);

            var ceiling = new GameObject("CrawlGap_Ceiling");
            ceiling.transform.SetParent(marker, false);
            ceiling.transform.SetPositionAndRotation(new Vector3((a.x + b.x) * 0.5f, floor + CrawlCeiling + 1f, (a.z + b.z) * 0.5f), rot);
            ceiling.AddComponent<BoxCollider>().size = new Vector3(width, 2f, len + 0.6f);

            foreach (var (name, at, dir) in new[] { ("CrawlGap_Hint_In", a, -along.normalized), ("CrawlGap_Hint_Out", b, along.normalized) })
            {
                var hint = new GameObject(name);
                hint.transform.SetParent(marker, false);
                hint.transform.SetPositionAndRotation(new Vector3(at.x, floor + 1f, at.z) + dir * 1.8f, rot);
                var box = hint.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(width, 2f, 2.4f);
                hint.AddComponent<CrawlHint>();
            }
            report.Add($"crawl gap: ceiling {CrawlCeiling} m over {len:0.0} m, hints at both ends");
        }

        /// <summary>
        /// Play-test: the brambles were grey-box sticks. They're dead tree branches now: the Flooded Grounds branch
        /// cards in a dry, dark tint, piled across the tunnel. The sticks from step 2 are removed (re-run safe).
        /// </summary>
        static void DeadBranches(Transform brambles, float halfWidth)
        {
            var kill = new List<GameObject>();
            foreach (Transform c in brambles) if (c.name.StartsWith("Bramble_") && c.name != "Bramble_Block" && c.name != "Bramble_Flames") kill.Add(c.gameObject);
            foreach (var k in kill) Object.DestroyImmediate(k);
            const string dir = "Assets/Flooded_Grounds/Content/Trees/SrcPrefabs/";
            var prefabs = new[] { "Branch1_Yellow", "Branch2", "Branch3", "Branch1" }
                .Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(dir + n + ".prefab")).Where(x => x != null).ToArray();
            if (prefabs.Length == 0) return;   // the pack isn't imported: keep none (the block still closes the way)
            var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/Flooded_Grounds/Content/Trees/SrcMaterials/Branch2.mat");
            const string matPath = "Assets/World/Materials/M_Bramble_DeadBranch.mat";
            var dead = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (dead == null && src != null) { dead = new Material(src); AssetDatabase.CreateAsset(dead, matPath); }
            if (dead != null && src != null)
            {
                dead.CopyPropertiesFromMaterial(src);
                if (dead.HasProperty("_BaseColor")) dead.SetColor("_BaseColor", new Color(0.42f, 0.33f, 0.22f));
                if (dead.HasProperty("_Color")) dead.SetColor("_Color", new Color(0.42f, 0.33f, 0.22f));
                EditorUtility.SetDirty(dead);
            }
            var rng = new System.Random(11);
            for (int i = 0; i < 22; i++)
            {
                var pf = prefabs[i % prefabs.Length];
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, brambles);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = $"Bramble_Branch_{i:00}";
                foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                foreach (var lod in go.GetComponentsInChildren<LODGroup>()) Object.DestroyImmediate(lod);
                if (dead != null) foreach (var r in go.GetComponentsInChildren<Renderer>()) { var ms = r.sharedMaterials; for (int k = 0; k < ms.Length; k++) ms[k] = dead; r.sharedMaterials = ms; }
                float x = (float)(rng.NextDouble() * 2.0 - 1.0) * halfWidth * 0.95f;
                float z = (float)(rng.NextDouble() * 1.4 - 0.7);
                go.transform.localPosition = new Vector3(x, 0f, z);
                // Upright or leaning, turned every way, so the pile reads as a thicket from the front.
                go.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 50f - 25f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 50f - 25f);
                var b = PrefabDressing.Bounds(go);
                float tallest = Mathf.Max(b.size.y, 0.01f);
                float want = 1.6f + (float)rng.NextDouble() * 1.0f;
                go.transform.localScale *= want / tallest;
                b = PrefabDressing.Bounds(go);
                go.transform.position += Vector3.up * (brambles.position.y - 0.1f - b.min.y);   // rooted on the floor
            }
        }

        static void AddBrambleBarrier(List<string> report)
        {
            var brambles = Find("Prop_BrambleBarrier");
            if (brambles == null) { report.Add("brambles: Prop_BrambleBarrier missing (run step 2)"); return; }
            var old = brambles.Find("Bramble_Block");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var node = WorldLayout.CaveMainPath[3];
            float h = node.CeilingY - node.p.y + 1.5f;
            var block = new GameObject("Bramble_Block");
            block.transform.SetParent(brambles, false);
            block.transform.localPosition = new Vector3(0f, h * 0.5f - 0.5f, 0f);
            var box = block.AddComponent<BoxCollider>();
            box.size = new Vector3(node.rx * 2f + 1.5f, h, 1.2f);
            DeadBranches(brambles, node.rx);
            // Flames across the brambles, hidden until they're set alight (play-test: no fire when it burned).
            var oldFlames = brambles.Find("Bramble_Flames");
            if (oldFlames != null) Object.DestroyImmediate(oldFlames.gameObject);
            var flames = new GameObject("Bramble_Flames").transform;
            flames.SetParent(brambles, false);
            float across = node.rx * 0.8f;
            for (int i = -1; i <= 1; i++)
                CampfireBuilder.AddFlames(flames, brambles.TransformPoint(new Vector3(i * across, 0.3f, 0f)), 1.6f);
            flames.gameObject.SetActive(false);
            var b = GetOrAdd<BrambleBarrier>(brambles.gameObject);
            b.Configure(box, flames.gameObject);
            EditorUtility.SetDirty(b);
            report.Add("bramble barrier blocks the cave's main route (burn it with the firetorch)");
        }

        // ------------------------------------------------------------------ lake-bed trinkets (B10)

        public const string TrinketsRoot = "Lake_Trinkets";

        /// <summary>
        /// The trinkets the player dives for (C dives, 25 s of breath): Ironhide and Rad-Shield on the two sunken boats
        /// in the Great Lake, Stamina on the lower lake's bed under the waterfall. The boats (step 4) are set down on the
        /// real lake bed first. Each trinket glows faintly so it can be found in the murky water.
        /// </summary>
        static void AddLakeTrinkets(List<string> report)
        {
            var old = Find(TrinketsRoot);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(TrinketsRoot).transform;
            var made = new List<string>();
            float surface = WorldLayout.GreatLakeWaterY;

            foreach (var (boatName, item, colour) in new[] {
                ("SunkenBoat_A_Ironhide", "IronhideTrinket", new Color(0.75f, 0.78f, 0.85f)),
                ("SunkenBoat_B_RadShield", "RadShieldTrinket", new Color(0.4f, 1f, 0.35f)) })
            {
                var boat = Find(boatName);
                if (boat == null) { made.Add(boatName + " missing"); continue; }
                var col = boat.GetComponent<Collider>();
                if (col != null) col.enabled = false;
                Physics.SyncTransforms();
                bool bed = RopeFloor(new Vector3(boat.position.x, surface - 0.1f, boat.position.z), out Vector3 floor);
                if (col != null) col.enabled = true;
                if (!bed) { made.Add(boatName + ": no lake bed"); continue; }
                // Settled on the bed, a little sunk into the silt.
                boat.position = new Vector3(boat.position.x, floor.y + boat.lossyScale.y * 0.3f, boat.position.z);
                Physics.SyncTransforms();
                // On the tilted hull itself, straight above its middle (the box's corners stick up past it).
                var spot = boat.position;
                if (col != null && col.Raycast(new Ray(boat.position + Vector3.up * 5f, Vector3.down), out var hullTop, 10f)) spot = hullTop.point;
                if (TrinketPickup(root, item, spot, colour)) made.Add($"{item} {surface - spot.y:0.0} m down");
            }

            // Stamina: on the lower lake's bed, a few metres off the waterfall's splash. The pool's edge is shallow bank,
            // so search outward from the preferred spot for bed that is in the swimmable water and 3-10 m down.
            var low = WorldLayout.LowerLakeCenter;
            float lowSurface = WorldLayout.LowerLakeWaterY;
            bool placed = false;
            for (float r = 0f; r <= 14f && !placed; r += 2f)
            {
                int steps = r == 0f ? 1 : Mathf.Max(8, Mathf.RoundToInt(r * 2f));
                for (int i = 0; i < steps && !placed; i++)
                {
                    float a = i * Mathf.PI * 2f / steps;
                    var probe = new Vector3(low.x + 6f + Mathf.Cos(a) * r, lowSurface - 0.1f, low.z - 4f + Mathf.Sin(a) * r);
                    if (!RopeFloor(probe, out Vector3 lowBed)) continue;
                    float depth = lowSurface - lowBed.y;
                    if (depth < 3f || depth > 10f) continue;
                    if (!WaterVolume.TryGetSurface(lowBed + Vector3.up * 0.2f, out _)) continue;
                    placed = TrinketPickup(root, "StaminaTrinket", lowBed, new Color(1f, 0.75f, 0.25f));
                    if (placed) made.Add($"StaminaTrinket {depth:0.0} m down");
                }
            }
            if (!placed) made.Add("StaminaTrinket: no swimmable bed 3-10 m deep near the lower lake");
            report.Add("lake trinkets: " + string.Join(", ", made));
        }

        static bool TrinketPickup(Transform root, string item, Vector3 at, Color colour)
        {
            if (Item(item) == null) return false;
            var marker = new GameObject("Pickup_" + item).transform;
            marker.SetParent(root, false);
            marker.position = at + Vector3.up * 0.3f;
            var model = new GameObject("PickupModel").transform;
            model.SetParent(marker, false);
            model.position = at;
            var mat = WorldAssets.Get("M_Trinket_" + item, colour, 0.85f, 0.6f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", colour * 0.8f);
            EditorUtility.SetDirty(mat);
            var gem = Part(model, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(0.14f, 0.14f, 0.14f), mat);
            gem.localRotation = Quaternion.Euler(45f, 0f, 45f);
            var metal = WorldAssets.Get("M_MetalDark", new Color(0.18f, 0.18f, 0.18f), 0.4f, 0.7f);
            Part(model, PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), new Vector3(0.2f, 0.02f, 0.2f), metal);
            ColliderTarget(marker, Placeholder.Tool);
            MakePickup(marker.gameObject, new[] { (item, 1) }, "", 0f);
            return true;
        }

        /// <summary>Logs what a pickup's model rests on (to check the cave entrance by eye in the Console).</summary>
        static void LogFloor(Transform marker)
        {
            var model = marker.Find("PickupModel");
            if (model == null) return;
            Physics.SyncTransforms();
            var b = PrefabDressing.Bounds(model.gameObject);
            string on = GroundProbe.Floor(b.center, 0.3f, 3f, marker, out var hit) ? $"{GroundProbe.Describe(hit)}, {b.min.y - hit.point.y:0.00} m above it" : "nothing below it";
            Debug.Log($"[World] {marker.name} at {b.center:F1} rests on {on}");
        }

        static bool LightPickup(Transform marker, LightModel kind, string item, string prompt)
        {
            if (marker == null || Item(item) == null) return false;
            foreach (var n in new[] { "Placeholder", "PickupModel", "PickupCollider" })
            {
                var old = marker.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            var model = new GameObject("PickupModel").transform;
            model.SetParent(marker, false);
            Vector3 ground = Ground(marker.position, 1f, 4f);
            model.SetPositionAndRotation(ground, Quaternion.Euler(0f, marker.name.Length * 41f % 360f, 0f));
            var wood = WorldAssets.Get("M_Rope", new Color(0.46f, 0.37f, 0.24f), 0.05f);
            var metal = WorldAssets.Get("M_MetalDark", new Color(0.18f, 0.18f, 0.18f), 0.4f, 0.7f);
            switch (kind)
            {
                case LightModel.Lantern:
                    var glass = WorldAssets.Get("M_LanternGlass", new Color(0.95f, 0.85f, 0.6f), 0.8f);
                    Part(model, PrimitiveType.Cube, new Vector3(0f, 0.03f, 0f), new Vector3(0.2f, 0.06f, 0.2f), metal);
                    Part(model, PrimitiveType.Cube, new Vector3(0f, 0.17f, 0f), new Vector3(0.15f, 0.22f, 0.15f), glass);
                    Part(model, PrimitiveType.Cube, new Vector3(0f, 0.31f, 0f), new Vector3(0.18f, 0.05f, 0.18f), metal);
                    Part(model, PrimitiveType.Cylinder, new Vector3(0f, 0.38f, 0f), new Vector3(0.02f, 0.05f, 0.02f), metal);
                    break;
                case LightModel.Firetorch:
                    var cloth = WorldAssets.Get("M_TorchHead", new Color(0.12f, 0.1f, 0.08f), 0.05f);
                    Part(model, PrimitiveType.Cylinder, new Vector3(0f, 0.035f, 0f), new Vector3(0.05f, 0.3f, 0.05f), wood).localRotation = Quaternion.Euler(0f, 0f, 90f);
                    Part(model, PrimitiveType.Cylinder, new Vector3(0.3f, 0.05f, 0f), new Vector3(0.09f, 0.08f, 0.09f), cloth).localRotation = Quaternion.Euler(0f, 0f, 90f);
                    break;
                case LightModel.Electric:
                    var lens = WorldAssets.GetEmissive("M_TorchLens", new Color(1f, 0.95f, 0.8f), 0.6f);
                    var body = WorldAssets.Get("M_TorchBody", new Color(0.12f, 0.16f, 0.12f), 0.35f, 0.3f);
                    Part(model, PrimitiveType.Cylinder, new Vector3(0f, 0.025f, 0f), new Vector3(0.045f, 0.09f, 0.045f), body).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(model, PrimitiveType.Cylinder, new Vector3(0f, 0.033f, 0.11f), new Vector3(0.065f, 0.025f, 0.065f), body).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Part(model, PrimitiveType.Cylinder, new Vector3(0f, 0.033f, 0.136f), new Vector3(0.055f, 0.003f, 0.055f), lens).localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
                case LightModel.Lighter:
                    var red = WorldAssets.Get("M_LighterRed", new Color(0.55f, 0.08f, 0.06f), 0.6f);
                    Part(model, PrimitiveType.Cube, new Vector3(0f, 0.0075f, 0f), new Vector3(0.035f, 0.015f, 0.06f), red);
                    Part(model, PrimitiveType.Cube, new Vector3(0f, 0.0075f, 0.035f), new Vector3(0.033f, 0.013f, 0.012f), metal);
                    break;
            }
            ColliderTarget(marker, Placeholder.Tool);
            MakePickup(marker.gameObject, new[] { (item, 1) }, prompt, StoryHold);   // lantern, torches, lighter: story-needed
            return true;
        }

        static Transform Part(Transform parent, PrimitiveType type, Vector3 local, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        /// <summary>Downloaded models for story pickups: model path, longest side in metres, material.</summary>
        static readonly Dictionary<string, (string path, float length, System.Func<Material> mat)> Models =
            new Dictionary<string, (string, float, System.Func<Material>)>
            {
                { "Pickup_Crowbar_T1", ("Assets/Weapons/Crowbar/Crowbar.fbx", 0.8f, () => PbrMaterial("M_Crowbar", "Assets/Weapons/Crowbar/Textures/Crowbar_",
                    "Base_color.png", "Normal_OpenGL.png", "Mixed_AO.png", 0.45f, 0.8f)) },
                // Act I: the ticking clock in the town (its 2 batteries go into the radio). From 3dmodels/Clock+Fbx.zip.
                { "Prop_WallClock_2Batteries", ("Assets/Environment/Clock/Clock.fbx", 0.45f, () => PbrMaterial("M_Clock", "Assets/Environment/Clock/Textures/",
                    "Clock.jpg", "", "", 0.35f, 0.1f)) },
            };

        /// <summary>Weapon models: path, material, texture prefix and names, handle-to-tip axis, spine axis, length in the hand.</summary>
        static readonly Dictionary<string, (string path, string mat, string texPrefix, string albedo, string normal, string ao, Vector3 tip, Vector3 up, float length)> WeaponModels =
            new Dictionary<string, (string, string, string, string, string, string, Vector3, Vector3, float)>
            {
                { "RustyKnife", ("Assets/Weapons/Knife/KitchenKnife.fbx", "M_Weapon_Knife", "Assets/Weapons/Knife/Textures/KitchenKnife", "Albedo.png", "Normal.png", "AO.png",
                                 new Vector3(0.8f, -0.6f, 0f), new Vector3(0.6f, 0.8f, 0f), 0.3f) },
                { "MacheteKnife", ("Assets/Weapons/Machete/RustyMachete.fbx", "M_Weapon_Machete", "Assets/Weapons/Machete/Textures/Machete_", "ALBEDO.png", "NORMAL.png", "",
                                 new Vector3(-1f, 0f, 0f), new Vector3(0f, 1f, 0f), 0.62f) },
                { "RustySword", ("Assets/Weapons/Katana/Katana.fbx", "M_Weapon_Katana", "Assets/Weapons/Katana/Textures/Katana_", "BaseColor.png", "Normal.png", "",
                                 new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 1f), 0.95f) },
            };

        static Material PbrMaterial(string name, string prefix, string albedo, string normal, string ao, float smooth, float metal)
        {
            var mat = WorldAssets.Get(name, Color.white, smooth, metal);
            var a = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + albedo);
            if (a != null) mat.SetTexture("_BaseMap", a);
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + normal);
            if (n != null) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); }
            var o = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + ao);
            if (o != null) { mat.SetTexture("_OcclusionMap", o); mat.EnableKeyword("_OCCLUSIONMAP"); }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Lays a downloaded model flat on the ground at the marker (replacing the grey stand-in), with a box collider to aim at.</summary>
        static void PlaceModel(Transform marker, string path, float length, Material mat)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return;
            foreach (var n in new[] { "Placeholder", "PickupModel" })
            {
                var old = marker.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, marker);
            go.name = "PickupModel";
            go.transform.localPosition = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            var b = StoneLibrary.RenderBounds(go);
            float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (longest > 1e-4f) go.transform.localScale *= length / longest;
            go.transform.rotation = Quaternion.Euler(0f, marker.name.Length * 41f % 360f, 0f);
            b = StoneLibrary.RenderBounds(go);
            Vector3 ground = Ground(marker.position, 1.0f, 4f);
            go.transform.position += new Vector3(ground.x - b.center.x, ground.y + 0.01f - b.min.y, ground.z - b.center.z);
            var col = go.AddComponent<BoxCollider>();
            var lb = new Bounds();
            bool first = true;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) >> 1) - 1));
                    var lp = go.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (first) { lb = new Bounds(lp, Vector3.zero); first = false; } else lb.Encapsulate(lp);
                }
            }
            col.center = lb.center;
            col.size = Vector3.Max(lb.size, Vector3.one * 0.05f / Mathf.Max(1e-4f, go.transform.lossyScale.x));
        }

        static readonly (string, int)[][] CrateMixes =
        {
            new[] { ("Wood", 2), ("ScrapMetal", 1) },
            new[] { ("Wire", 3), ("Tape", 1) },
            new[] { ("Wire", 2), ("CanOfFood", 1) },   // no batteries: they're rare, only from the clock and the story shelves (play-test)
            new[] { ("Tape", 1), ("Wood", 2) },   // no bandages or arrows: GDD - bandages aren't loot, arrows are crafted
            new[] { ("ScrapMetal", 2), ("Wood", 1) },   // no cardboard: it isn't a lootable item
        };

        static void AddLootCrates(List<string> report)
        {
            var group = Find("OrganizerLootBoxes_CrowbarT2");
            if (group == null) { report.Add("no organizer loot boxes"); return; }
            int i = 0;
            foreach (Transform box in group)
            {
                if (!box.name.StartsWith("OrganizerLootBox")) continue;
                var target = LootChild(box);
                if (target == null) continue;
                // GDD: the organizer loot boxes open with the Tier 2 crowbar (level 7).
                MakePickup(target, CrateMixes[i % CrateMixes.Length], "Pry open the crate", 0f, "crowbar_tier2", "Needs a stronger crowbar (Tier 2)");
                AddLootSparkle(target.transform, Bounds(box));
                i++;
            }
            report.Add($"{i} searchable crates");
        }

        /// <summary>
        /// A child collider slightly bigger than the crate carries the Pickup, so the crate stays
        /// in the world (and can't be looted again) after the loot child hides itself.
        /// </summary>
        static GameObject LootChild(Transform box)
        {
            var old = box.Find("Loot");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var b = Bounds(box);
            if (b.size == Vector3.zero) return null;
            var go = new GameObject("Loot");
            go.transform.SetParent(box, false);
            go.transform.position = b.center;
            go.transform.rotation = Quaternion.identity;
            var lossy = box.lossyScale;
            go.transform.localScale = new Vector3(1f / Mathf.Max(0.001f, lossy.x), 1f / Mathf.Max(0.001f, lossy.y), 1f / Mathf.Max(0.001f, lossy.z));
            go.transform.rotation = Quaternion.identity;
            var col = go.AddComponent<BoxCollider>();
            col.size = b.size + Vector3.one * 0.06f;
            return go;
        }

        /// <summary>
        /// Faint golden motes drifting up round a crate that still has loot, and a soft glow, so loot boxes can be
        /// spotted. They sit on the "Loot" child, which hides itself when the crate is searched, so they go with it.
        /// </summary>
        /// <summary>
        /// Food in the abandoned buildings (GDD: stamina is also hunger; cans restore it). Two or three tins on the
        /// ground floor of each dressed town and housing building, each a pickup that goes into the bag (eat from the
        /// wheel). Placed by raycasting the building's own floor, so they sit on the real model.
        /// </summary>
        static void AddFoodCans(List<string> report)
        {
            var world = Find("World_Root");
            if (world == null) return;
            var old = world.Find("Food_Cans");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var group = new GameObject("Food_Cans").transform;
            group.SetParent(world, false);
            var tin = WorldAssets.Get("M_TinCan", new Color(0.62f, 0.6f, 0.56f), 0.6f, 0.75f);
            var label = WorldAssets.Get("M_TinCanLabel", new Color(0.55f, 0.16f, 0.1f), 0.2f, 0f);
            var offsets = new[] { new Vector2(1.6f, 1.2f), new Vector2(-1.8f, -1.0f), new Vector2(0.4f, -2.2f), new Vector2(-1.2f, 2.0f) };
            int n = 0;
            string[] buildings = { "ClockBuilding_2Storey", "Ruin_A", "Ruin_B", "House_Large_GlassBox", "House_B", "House_C", "House_D" };
            for (int bi = 0; bi < buildings.Length; bi++)
            {
                var b = Find(buildings[bi]);
                if (b == null) continue;
                Transform model = null;
                foreach (Transform c in b) if (c.name.StartsWith("Model_")) { model = c; break; }
                if (model == null) continue;
                var mbb = PrefabDressing.Bounds(model.gameObject);
                int want = 2 + bi % 2, placed = 0;
                for (int k = 0; k < offsets.Length && placed < want; k++)
                {
                    var o = offsets[(k + bi) % offsets.Length];
                    var xz = b.position + b.right * o.x + b.forward * o.y;
                    var floors = PrefabDressing.FloorsAt(xz, model.gameObject);
                    if (floors.Count == 0) continue;
                    // The ground floor under a ceiling (play-test: where the building has no floor, the lowest hit was the
                    // roof, and the tins sat up there out of reach).
                    if (floors[0] > mbb.min.y + 1.2f) continue;
                    var at = new Vector3(xz.x, floors[0], xz.z);
                    if (!Physics.Raycast(at + Vector3.up * 0.2f, Vector3.up, 8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    // Room for it: nothing solid just above the floor there.
                    if (Physics.CheckSphere(at + Vector3.up * 0.35f, 0.25f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var can = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    can.name = $"Pickup_CanOfFood_{buildings[bi]}_{placed}";
                    can.transform.SetParent(group, false);
                    can.transform.position = at + Vector3.up * 0.065f;
                    can.transform.localScale = new Vector3(0.09f, 0.065f, 0.09f);
                    can.GetComponent<Renderer>().sharedMaterial = tin;
                    var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.DestroyImmediate(band.GetComponent<Collider>());
                    band.name = "Label";
                    band.transform.SetParent(can.transform, false);
                    band.transform.localScale = new Vector3(1.04f, 0.6f, 1.04f);
                    band.GetComponent<Renderer>().sharedMaterial = label;
                    // A bigger collider than the tin so it's easy to aim at.
                    Object.DestroyImmediate(can.GetComponent<Collider>());
                    var box = can.AddComponent<BoxCollider>();
                    box.size = new Vector3(2.4f, 2.4f, 2.4f);
                    MakePickup(can, new[] { ("CanOfFood", 1) }, "", 0f);
                    AddLootSparkle(can.transform, new Bounds(can.transform.position, Vector3.one * 0.25f));
                    placed++; n++;
                }
            }
            report.Add($"{n} food cans in buildings");
        }

        public const string FloorBandageName = "Pickup_Bandage_Floor";

        /// <summary>
        /// A bandage lying on the ground floor of a town building (play-test: one on a floor, not in a loot box). Under
        /// Food_Cans, so LootPlacement checks it too. Tried in the Act I buildings first.
        /// </summary>
        static void AddFloorBandage(List<string> report)
        {
            var group = Find("Food_Cans");
            if (group == null) return;
            var cloth = WorldAssets.Get("M_Bandage", new Color(0.9f, 0.88f, 0.82f), 0.1f, 0f);
            var offsets = new[] { new Vector2(-1.4f, 1.6f), new Vector2(1.9f, -0.6f), new Vector2(-0.6f, -1.8f), new Vector2(0.8f, 2.4f), new Vector2(2.2f, 1.4f) };
            foreach (var name in new[] { "ClockBuilding_2Storey", "Ruin_A", "Ruin_B", "House_B", "House_C" })
            {
                var b = Find(name);
                if (b == null) continue;
                Transform model = null;
                foreach (Transform c in b) if (c.name.StartsWith("Model_")) { model = c; break; }
                if (model == null) continue;
                var bb = PrefabDressing.Bounds(model.gameObject);
                foreach (var o in offsets)
                {
                    var xz = b.position + b.right * o.x + b.forward * o.y;
                    var floors = PrefabDressing.FloorsAt(xz, model.gameObject);
                    if (floors.Count == 0 || floors[0] > bb.min.y + 1.2f) continue;   // the ground floor, not a roof
                    var at = new Vector3(xz.x, floors[0], xz.z);
                    if (!Physics.Raycast(at + Vector3.up * 0.2f, Vector3.up, 8f, ~0, QueryTriggerInteraction.Ignore)) continue;   // under a ceiling
                    if (Physics.CheckSphere(at + Vector3.up * 0.35f, 0.25f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    var roll = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    roll.name = FloorBandageName;
                    roll.transform.SetParent(group, false);
                    roll.transform.SetPositionAndRotation(at + Vector3.up * 0.045f, Quaternion.Euler(0f, 35f, 90f));   // a roll on its side
                    roll.transform.localScale = new Vector3(0.09f, 0.05f, 0.09f);
                    roll.GetComponent<Renderer>().sharedMaterial = cloth;
                    Object.DestroyImmediate(roll.GetComponent<Collider>());
                    roll.AddComponent<BoxCollider>().size = new Vector3(3f, 3f, 3f);   // easy to aim at
                    MakePickup(roll, new[] { ("Bandage", 1) }, "", 0f);
                    AddLootSparkle(roll.transform, new Bounds(roll.transform.position, Vector3.one * 0.2f));
                    report.Add($"bandage on the floor of {name}");
                    return;
                }
            }
            report.Add("bandage: no free ground floor found in the town buildings");
        }

        static void AddLootSparkle(Transform loot, Bounds crate)
        {
            var fx = new GameObject("LootSparkle").transform;
            fx.SetParent(loot, false);
            fx.position = new Vector3(crate.center.x, crate.max.y - 0.1f, crate.center.z);
            fx.rotation = Quaternion.identity;
            var ps = CreatureLook.NewSystem(fx, "Motes", Vector3.zero);
            var m = ps.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = true;
            m.duration = 3f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(2.2f, 1.6f, 0.6f, 0.9f), new Color(1.6f, 1.1f, 0.4f, 0.7f));
            m.gravityModifier = -0.04f;
            m.maxParticles = 30;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.rateOverTime = 7f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(crate.size.x * 0.9f, 0.1f, crate.size.z * 0.9f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.15f; noise.frequency = 0.8f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = CreatureLook.Fade(0.15f, 0.6f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = CreatureLook.ParticleMaterial("M_FX_LootMote", CreatureLook.DotTexture(), true);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            var lg = new GameObject("LootGlow");
            lg.transform.SetParent(fx, false);
            lg.transform.localPosition = Vector3.up * 0.3f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.8f, 0.45f); l.range = 2.2f; l.intensity = 0.7f; l.shadows = LightShadows.None;
        }

        internal static void MakePickup(GameObject go, (string item, int n)[] items, string prompt, float hold, string lockFlag = null, string lockedPrompt = null)
        {
            var p = GetOrAdd<Pickup>(go);
            var so = new SerializedObject(p);
            var list = so.FindProperty("items");
            list.arraySize = 0;
            foreach (var (name, n) in items)
            {
                var def = Item(name);
                if (def == null) continue;
                list.arraySize++;
                var e = list.GetArrayElementAtIndex(list.arraySize - 1);
                e.FindPropertyRelative("item").objectReferenceValue = def;
                e.FindPropertyRelative("amount").intValue = n;
            }
            so.FindProperty("customPrompt").stringValue = prompt ?? "";
            so.FindProperty("holdDuration").floatValue = hold;
            so.FindProperty("afterPickup").enumValueIndex = 0; // hide
            so.FindProperty("requiresFlag").stringValue = lockFlag ?? "";
            so.FindProperty("lockedPrompt").stringValue = string.IsNullOrEmpty(lockedPrompt) ? "Locked" : lockedPrompt;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ story interactions

        static void AddStoryInteractions(List<string> report)
        {
            int n = 0;
            var radio = Find("Prop_WarRadio");
            if (radio != null)
            {
                MakeInteractable(radio.gameObject, "Use radio", 0f,
                    new[] { "Static... nothing but static.", "Maybe there's an antenna up top I can fix." }, "act1_radio_tested");
                n++;
            }

            var prompts = new Dictionary<string, string>
            {
                { "Interact_AntennaJunction", "Repair antenna junction" },
                { "Interact_CableConnector", "Start the generator" },
            };
            foreach (var kv in prompts)
            {
                var m = Find(kv.Key);
                if (m == null) continue;
                var zm = m.GetComponent<ZoneMarker>();
                var sc = GetOrAdd<SphereCollider>(m.gameObject);
                sc.radius = 0.45f;
                string note = zm != null && !string.IsNullOrEmpty(zm.notes) ? zm.notes : kv.Value;
                if (kv.Key == "Interact_CableConnector")
                    MakeInteractable(m.gameObject, "Connect the cable and start the generator", StoryHold,
                        new[] { "Come on... start. ...There we go.", "Now the fuse, down in the bunker." }, Subject22.World.BunkerPower.GeneratorFlag);
                else
                    MakeInteractable(m.gameObject, kv.Value, 1f, new[] { note }, kv.Key.Replace("Interact_", "").ToLowerInvariant() + "_done");
                n++;
            }
            if (AddBunkerPower()) n++;
            report.Add($"{n} story interactions");
        }

        /// <summary>
        /// Playtest: the church bunker is dark until it's powered. The generator up top (Interact_CableConnector) starts
        /// it, then the electric box on the corridor wall by the ladder is wired; BunkerPower keeps every light in the
        /// bunker off until then. (The cable-carry puzzle itself is TODO P4.)
        /// </summary>
        static bool AddBunkerPower()
        {
            var bunker = Find("Zone06_ChurchBunker_Campsite3");
            var corridor = bunker != null ? FindUnder(bunker, "Corridor_Lights_PoweredByCable") : null;
            if (bunker == null || corridor == null) return false;
            var old = FindUnder(bunker, "Interact_ElectricBox");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            // The corridor group sits at the corridor's middle on the floor; the corridor is 14 m long and 2.4 m wide and
            // starts at the ladder shaft on its east end (LandmarksBuilder.BuildChurchBunker).
            foreach (var n in new[] { DarkBlockName, ShaftDaylightName })
            {
                var o = FindUnder(bunker, n);
                if (o != null) Object.DestroyImmediate(o.gameObject);
            }
            var c = corridor.position;
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Interact_ElectricBox";
            box.transform.SetParent(bunker, true);
            box.transform.position = new Vector3(c.x + 7f - 1.6f, c.y + 1.35f, c.z + 1.2f - 0.13f);
            box.transform.localScale = new Vector3(0.55f, 0.7f, 0.22f);
            box.GetComponent<Renderer>().sharedMaterial = WorldAssets.Get("M_ElectricBox", new Color(0.32f, 0.36f, 0.3f), 0.5f, 0.6f);
            // Two steps on the one box (play-test order): wire the church cables to it, later switch on the fuse.
            var fuse = box.AddComponent<Subject22.World.FuseBox>();
            fuse.Configure(Item("ConnectorCable"));

            // Play-test: the girl's room could be reached in the dark, before any power step. A wall across the
            // corridor 1.8 m past the fuse box (towards the room), solid until the lights come on.
            var block = new GameObject(DarkBlockName);
            block.transform.SetParent(bunker, true);
            block.transform.SetPositionAndRotation(new Vector3(c.x + 7f - 3.4f, c.y + 1.3f, c.z), Quaternion.identity);
            block.transform.localScale = Vector3.one;
            var bc = block.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.3f, 2.6f, 2.6f);

            // Play-test: from the open hatch the shaft was pitch black (no ladder to be seen). A soft daylight spill
            // down the shaft, kept on whatever the power (BunkerPower leaves it alone).
            var hatch = FindUnder(bunker, "Hatch_Frame");
            Light spill = null;
            if (hatch != null)
            {
                var sg = new GameObject(ShaftDaylightName);
                sg.transform.SetParent(bunker, true);
                sg.transform.position = hatch.position + Vector3.down * 1.2f;
                spill = sg.AddComponent<Light>();
                spill.type = LightType.Point; spill.color = new Color(0.85f, 0.9f, 1f); spill.range = 7f; spill.intensity = 1.6f;
                spill.shadows = LightShadows.None;
            }

            var power = GetOrAdd<Subject22.World.BunkerPower>(bunker.gameObject);
            var gen = Find("Interact_CableConnector");
            power.Configure(fuse, new[] { corridor.gameObject }, gen != null ? gen.GetComponent<Interactable>() : null, bc,
                spill != null ? new[] { spill } : new Light[0]);
            EditorUtility.SetDirty(power);
            AddChurchCables();
            return true;
        }

        public const string DarkBlockName = "Bunker_DarkBlock", ShaftDaylightName = "Shaft_Daylight", ChurchCablesName = "Pickup_ConnectorCables";

        /// <summary>
        /// The must-use connector cables (play-test: lost, the model sat inside the generator): a coil on the church
        /// floor by its crates, a pickup that gives the Connector Cables (wired to the bunker's fuse box). Not an
        /// objective; he says what they're for when he picks them up (A4_15).
        /// </summary>
        public const string PaddleWoodName = "Pickup_PaddleWood";

        /// <summary>
        /// Play-test: the boat has no oars, and the tester never had the wood and tape to make anything. Planks and a
        /// roll of tape lie beside the rock shelter's toolbox: exactly a paddle's worth (2 Wood, 1 Tape).
        /// </summary>
        static void AddPaddleWood(List<string> report)
        {
            var old = Find(PaddleWoodName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var station = Find("Crafting_rock_shelter");
            if (station == null) { report.Add("paddle wood: no Crafting_rock_shelter"); return; }
            Physics.SyncTransforms();
            Vector3 from = station.position + station.right * 0.9f;
            float y = GroundProbe.Floor(from, 0.6f, 2f, station, out var f) ? f.point.y : station.position.y;
            var go = new GameObject(PaddleWoodName);
            go.transform.SetParent(station.parent, true);
            go.transform.SetPositionAndRotation(new Vector3(from.x, y, from.z), station.rotation);
            var model = new GameObject("PickupModel").transform;
            model.SetParent(go.transform, false);
            var wood = WorldAssets.Get("M_Prop_Firewood", new Color(0.45f, 0.32f, 0.2f), 0.15f);
            var tape = WorldAssets.Get("M_Prop_TapeRoll", new Color(0.55f, 0.55f, 0.52f), 0.3f);
            WorldAssets.Box(model, "Plank_A", new Vector3(0f, 0.025f, 0f), new Vector3(0.18f, 0.04f, 1.1f), wood, false);
            var b2 = WorldAssets.Box(model, "Plank_B", new Vector3(0.06f, 0.065f, 0.02f), new Vector3(0.18f, 0.04f, 1.05f), wood, false);
            b2.transform.localRotation = Quaternion.Euler(0f, 9f, 0f);
            var roll = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            roll.name = "TapeRoll";
            Object.DestroyImmediate(roll.GetComponent<Collider>());
            roll.transform.SetParent(model, false);
            roll.transform.localPosition = new Vector3(-0.22f, 0.03f, 0.25f);
            roll.transform.localScale = new Vector3(0.12f, 0.03f, 0.12f);
            roll.GetComponent<Renderer>().sharedMaterial = tape;
            var col = go.AddComponent<BoxCollider>();
            col.center = Vector3.up * 0.15f; col.size = new Vector3(0.7f, 0.3f, 1.2f);
            MakePickup(go, new[] { ("Wood", 2), ("Tape", 1) }, "Take the planks and tape", 0.5f);
            AddLootSparkle(go.transform, new Bounds(go.transform.position + Vector3.up * 0.1f, new Vector3(0.7f, 0.2f, 1.1f)));
            report.Add("paddle wood beside the rock shelter toolbox");
        }

        public const string HookGuideName = "HookGuide";

        /// <summary>
        /// Play-test: "Where is the grappling hook? There was nowhere to jump to." Below the hook platform there are no
        /// more ledges, and nothing said the hook was there. It now has the story-loot sparkle and a warm glint you can
        /// see from the ledges above, and on the platform a hint says the way on is the hook and the rope anchor.
        /// </summary>
        static void AddHookGuide(List<string> report)
        {
            var hook = Find("Pickup_GrapplingHook_Y65");
            var platform = Find("Descent_Platform_GrapplingHook");
            if (hook == null || platform == null) { report.Add("hook guide: hook or its platform missing (run step 4)"); return; }
            foreach (var n in new[] { HookGuideName, "HookGlint" })
            {
                var o = hook.Find(n) ?? platform.Find(n);
                if (o != null) Object.DestroyImmediate(o.gameObject);
            }
            if (hook.Find("LootSparkle") == null)
                AddLootSparkle(hook, new Bounds(hook.position, new Vector3(0.6f, 0.3f, 0.6f)));
            var glint = new GameObject("HookGlint").AddComponent<Light>();
            glint.transform.SetParent(hook, false);
            glint.transform.localPosition = Vector3.up * 0.6f;
            glint.type = LightType.Point; glint.range = 5f; glint.intensity = 2.2f;
            glint.color = new Color(1f, 0.78f, 0.45f);
            glint.shadows = LightShadows.None;

            var col = platform.GetComponent<BoxCollider>() ?? platform.GetComponentInChildren<BoxCollider>();
            var guide = new GameObject(HookGuideName);
            guide.transform.SetParent(platform, false);
            var box = guide.AddComponent<BoxCollider>();
            box.isTrigger = true;
            if (col != null)
            {
                guide.transform.position = col.bounds.center + Vector3.up * (col.bounds.extents.y + 1f);
                guide.transform.rotation = Quaternion.identity;
                box.size = new Vector3(col.bounds.size.x, 2f, col.bounds.size.z);
                guide.transform.SetParent(platform, true);
            }
            else box.size = new Vector3(4f, 2f, 4f);
            guide.AddComponent<Subject22.World.CrawlHint>().Configure(
                "No more ledges below. Take the *grappling hook* (the glint), then hold *E* at the rope anchor to rope down.", true);
            report.Add("hook guide: sparkle, glint and hint on the hook platform");
        }

        static void AddChurchCables()
        {
            var church = Find("Zone06_Church");
            var near = Find("Loot_ChurchCrates");
            if (church == null) return;
            var oldPick = Find(ChurchCablesName);
            if (oldPick != null) Object.DestroyImmediate(oldPick.gameObject);
            // The coil that used to be placed at the generator (MustUsePropsPlacer) is moved here.
            var atGen = Find("ConnectorCable_Model");
            if (atGen != null) Object.DestroyImmediate(atGen.gameObject);
            var from = near != null ? near.position + church.right * -1.6f + church.forward * -1.2f : church.position + Vector3.up;
            Physics.SyncTransforms();
            float y = GroundProbe.Floor(from, 0.5f, 3f, null, out var f) ? f.point.y : church.position.y + 0.3f;
            var go = new GameObject(ChurchCablesName);
            go.transform.SetParent(church, true);
            go.transform.position = new Vector3(from.x, y, from.z);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MustUse/PowerCable/PowerCable.fbx");
            if (prefab != null)
            {
                var m = (GameObject)PrefabUtility.InstantiatePrefab(prefab, go.transform);
                m.name = "PickupModel";
                foreach (var c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/World/Materials/M_MU_PowerCable.mat");
                if (mat != null) foreach (var r in m.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
                var b = PrefabDressing.Bounds(m);
                float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (longest > 1e-4f) m.transform.localScale *= 0.9f / longest;
                b = PrefabDressing.Bounds(m);
                m.transform.position += new Vector3(go.transform.position.x - b.center.x, y - b.min.y, go.transform.position.z - b.center.z);
            }
            else
            {
                var coil = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                coil.name = "PickupModel";
                Object.DestroyImmediate(coil.GetComponent<Collider>());
                coil.transform.SetParent(go.transform, false);
                coil.transform.localPosition = Vector3.up * 0.08f;
                coil.transform.localScale = new Vector3(0.6f, 0.08f, 0.6f);
                coil.GetComponent<Renderer>().sharedMaterial = WorldAssets.Get("M_CableCoil", new Color(0.08f, 0.08f, 0.08f), 0.4f);
            }
            var col = go.AddComponent<BoxCollider>();
            col.center = Vector3.up * 0.3f; col.size = new Vector3(1.2f, 0.6f, 1.2f);
            MakePickup(go, new[] { ("ConnectorCable", 1) }, "Take the cables", 0.5f);
            var p = go.GetComponent<Pickup>();
            var line = go.AddComponent<Subject22.Story.SayLine>();
            line.Configure("A4_15", "Cables. Long enough to run power somewhere.");
            UnityEditor.Events.UnityEventTools.AddPersistentListener(p.OnPickedUp, line.Say);
            AddLootSparkle(go.transform, new Bounds(go.transform.position + Vector3.up * 0.2f, new Vector3(0.9f, 0.3f, 0.9f)));
        }

        static void MakeInteractable(GameObject go, string prompt, float hold, string[] lines, string flag)
        {
            var it = GetOrAdd<Interactable>(go);
            var so = new SerializedObject(it);
            so.FindProperty("prompt").stringValue = prompt;
            so.FindProperty("holdDuration").floatValue = hold;
            so.FindProperty("oneShot").boolValue = true;
            var say = so.FindProperty("sayLines");
            say.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++) say.GetArrayElementAtIndex(i).stringValue = lines[i];
            so.FindProperty("setsFlag").stringValue = flag;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ grappling-hook ropes (TODO W2)

        /// <summary>The rope anchors: two on the waterfall descent, and the lighthouse gallery on island 2.</summary>
        static readonly string[] RopeAnchors = { "RappelAnchor_1", "RappelAnchor_2", "Grapple_Anchor_Top" };

        static void AddGrappleRopes(List<string> report)
        {
            var hook = Item("GrapplingHook");
            var mat = WorldAssets.Get("M_Rope", new Color(0.46f, 0.37f, 0.24f), 0.05f);

            // The lighthouse rope climbs onto the gallery deck. Scenes built before step 3 gave it a mesh collider have
            // a 5.5 m dome there (a flattened primitive's capsule collider): swap it here so step 3 needn't be re-run.
            var deck = Find("Gallery_Deck");
            if (deck != null && deck.GetComponent<CapsuleCollider>() is CapsuleCollider cap)
            {
                Object.DestroyImmediate(cap);
                deck.gameObject.AddComponent<MeshCollider>().sharedMesh = deck.GetComponent<MeshFilter>().sharedMesh;
            }
            var made = new List<string>();
            foreach (var name in RopeAnchors)
            {
                var m = Find(name);
                if (m == null) { made.Add(name + " missing"); continue; }
                bool lighthouse = name == "Grapple_Anchor_Top";
                // The descent anchors face out from the cliff. The lighthouse one sits on the gallery rail: out is away
                // from the tower, and the rope hangs 0.6 m out so it clears the gallery deck.
                Vector3 outward = lighthouse ? m.position - m.parent.position : m.forward;
                outward.y = 0f;
                outward = outward.sqrMagnitude < 1e-6f ? Vector3.forward : outward.normalized;
                m.rotation = Quaternion.LookRotation(outward, Vector3.up);
                Vector3 top = m.position + outward * (lighthouse ? 0.6f : LandmarksBuilder.RopeOut);

                // The rope's foot: the first floor or ground under the top, or the water surface over it.
                foreach (var old in m.GetComponentsInChildren<Collider>()) old.enabled = false;   // not its own post or coil
                Physics.SyncTransforms();
                bool hit = RopeFloor(top, out Vector3 floor);
                foreach (var old in m.GetComponentsInChildren<Collider>(true)) old.enabled = true;
                if (!hit) { made.Add(name + ": nothing under it"); continue; }
                Vector3 bottom = floor;
                bool water = WaterVolume.TryGetSurface(floor + Vector3.up * 0.1f, out float surface) && surface > floor.y;
                if (water) bottom.y = surface;
                Vector3 shore = water ? NearestShore(bottom, surface) : bottom;

                var rope = GetOrAdd<GrappleRope>(m.gameObject);
                rope.Configure(top, bottom, water, shore, hook, lighthouse, mat);
                EditorUtility.SetDirty(rope);
                made.Add($"{name} {top.y - bottom.y:0} m" + (water ? " into water" : ""));
            }
            report.Add("ropes: " + string.Join(", ", made));
        }

        // ------------------------------------------------------------------ act gates (TODO S3)

        public const string ActGatesRoot = "ActGates";

        /// <summary>
        /// Invisible walls that keep the player out of places before their act (Subject22.Story.ActGate):
        /// - both cave mouths until Act III (the cave is Act III; the exit side is reachable on foot round the lake);
        /// - the foot of road A, the only way up the mountain from the boat landing, until Act IV;
        /// - the island 1 end of the bridge, until Act VII (island 2).
        /// The mountain itself needs the boat anyway (moat, swim limit); road A is the backstop.
        /// </summary>
        // ------------------------------------------------------------------ Act V cave flood (TODO S5)

        public const string CaveFloodName = "CaveFlood_ActV";

        /// <summary>
        /// Makes FloodWater_Cave_ActV (step 1, switched off) swimmable cave water, and adds the CaveFlood switch that
        /// turns it on in Act V. The water stays off in the saved scene.
        /// </summary>
        static void AddCaveFlood(List<string> report)
        {
            var old = Find(CaveFloodName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var bodies = Find("Water_Bodies");
            var flood = bodies != null ? bodies.Find("FloodWater_Cave_ActV") : null;
            if (flood == null) { report.Add("cave flood: FloodWater_Cave_ActV missing (run step 1)"); return; }
            flood.gameObject.SetActive(false);
            // The surface follows the shortcut tunnel, only where its floor is under the water (play-test: a flat box
            // hung over dry floor, above the player's head). The swim area is the same cells.
            flood.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            flood.localScale = Vector3.one;
            flood.GetComponent<MeshFilter>().sharedMesh = FloodSurface();
            foreach (var c in flood.GetComponents<Collider>()) Object.DestroyImmediate(c);
            var line = Find("Marker_FloodLine_ActV");
            if (line != null) line.position = new Vector3(line.position.x, WorldLayout.CaveFloodY, line.position.z);
            var w = GetOrAdd<WaterVolume>(flood.gameObject);
            w.surfaceY = WorldLayout.CaveFloodY;
            w.footprintFromMesh = true;
            w.cellSize = FloodCell;
            w.underground = true;
            EditorUtility.SetDirty(w);
            var go = new GameObject(CaveFloodName);
            go.AddComponent<CaveFlood>().Configure(flood.gameObject, 5);
            report.Add($"cave flood at y {WorldLayout.CaveFloodY} (on in Act V)");
        }

        public const float FloodCell = 1f;
        public const string FloodMeshName = "FloodWater_Cave_Shortcut";

        /// <summary>
        /// The flood's water surface: 1 m cells along the shortcut tunnel (a little past its walls, hidden in the rock)
        /// wherever the tunnel floor is under the flood line. Both faces, so it shows from under the water too.
        /// </summary>
        static Mesh FloodSurface()
        {
            const string path = "Assets/World/Prefabs/Generated/" + FloodMeshName + ".asset";
            WorldAssets.EnsureFolder("Assets/World/Prefabs/Generated");
            var s = WorldLayout.CaveShortcut;
            float y = WorldLayout.CaveFloodY;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var n in s) { x0 = Mathf.Min(x0, n.p.x - n.rx); x1 = Mathf.Max(x1, n.p.x + n.rx); z0 = Mathf.Min(z0, n.p.z - n.rx); z1 = Mathf.Max(z1, n.p.z + n.rx); }
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var up = new List<int>();
            var down = new List<int>();
            for (float x = Mathf.Floor(x0); x < x1; x += FloodCell)
                for (float z = Mathf.Floor(z0); z < z1; z += FloodCell)
                {
                    var c = new Vector2(x + FloodCell * 0.5f, z + FloodCell * 0.5f);
                    float best = float.MaxValue, floor = 0f, rx = 0f;
                    for (int i = 0; i + 1 < s.Length; i++)
                    {
                        var a = new Vector2(s[i].p.x, s[i].p.z);
                        var b = new Vector2(s[i + 1].p.x, s[i + 1].p.z);
                        float t = Mathf.Clamp01(Vector2.Dot(c - a, b - a) / Mathf.Max(0.001f, (b - a).sqrMagnitude));
                        float d = Vector2.Distance(c, Vector2.Lerp(a, b, t));
                        if (d < best) { best = d; floor = Mathf.Lerp(s[i].p.y, s[i + 1].p.y, t); rx = Mathf.Lerp(s[i].rx, s[i + 1].rx, t); }
                    }
                    if (best > rx + 0.6f || floor > y - 0.15f) continue;
                    int k = v.Count;
                    v.Add(new Vector3(x, y, z)); v.Add(new Vector3(x + FloodCell, y, z));
                    v.Add(new Vector3(x, y, z + FloodCell)); v.Add(new Vector3(x + FloodCell, y, z + FloodCell));
                    foreach (var p in v.GetRange(k, 4)) uv.Add(new Vector2(p.x / 8f, p.z / 8f));
                    up.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                    down.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
                }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = FloodMeshName };
            mesh.Clear();
            // The underside gets its own copies of the corners, so its normals face down and don't cancel the top's.
            int top = v.Count;
            v.AddRange(v.GetRange(0, top));
            uv.AddRange(uv.GetRange(0, top));
            for (int i = 0; i < down.Count; i++) down[i] += top;
            mesh.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            up.AddRange(down);
            mesh.SetTriangles(up, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        // ------------------------------------------------------------------ boat (TODO P3)

        public const string BoatName = "Boat_ActIV";
        /// <summary>A rowing boat, not the pack's 11 m one: longer models are scaled down to this length.</summary>
        const float BoatLength = 4.6f;
        const string FlippedMarker = "Turned180";

        /// <summary>
        /// Makes the dock's boat model (Model_Boat, step 3) rowable: a Boat_ActIV root on the water surface with the
        /// Boat component and a box collider, a bobbing "Hull" child holding the model, and a stern lantern.
        /// It breaks at the Trigger_BoatBreak_9sFromEastShore distance from the mountain landing.
        /// Safe to run again: the model is taken back out of the old root first.
        /// </summary>
        static void AddBoat(List<string> report)
        {
            Transform model = null;
            foreach (var old in Object.FindObjectsByType<Boat>(FindObjectsInactive.Include))
            {
                var m = FindUnder(old.transform, "Model_Boat");
                if (m != null)
                {
                    m.SetParent(old.transform.parent, true); m.gameObject.SetActive(true); model = m;
                    // Undo last run's half turn first, so running the step again doesn't flip it back.
                    var flip = m.Find(FlippedMarker);
                    if (flip != null)
                    {
                        m.RotateAround(PrefabDressing.Bounds(m.gameObject).center, Vector3.up, -180f);
                        Object.DestroyImmediate(flip.gameObject);
                    }
                }
                Object.DestroyImmediate(old.gameObject);
            }
            if (model == null) model = Find("Model_Boat");
            if (model == null) { report.Add("boat: Model_Boat missing (run step 3)"); return; }
            // The lake's real surface (AddWater puts it at WorldLayout.GreatLakeWaterY): rowing checks the water ahead
            // against the swimmable water, so the two must agree.
            var lake = Find("Water_GreatLake")?.GetComponent<WaterVolume>();
            float waterY = lake != null ? lake.surfaceY : WorldLayout.GreatLakeWaterY;
            var landingT = Find("BoatLanding_MountainShore");
            Vector3 landing = landingT != null ? landingT.position : Island01Builder.BoatLandingPoint();
            var brk = Find("Trigger_BoatBreak_9sFromEastShore");
            float breakDistance = 31f;
            if (brk != null) { var d = brk.position - landing; d.y = 0f; breakDistance = d.magnitude; }

            // Rowing-boat size, still moored alongside the deck's south edge, sitting 0.3 m deep.
            var b = PrefabDressing.Bounds(model.gameObject);
            float len = Mathf.Max(b.size.x, b.size.z);
            if (len > BoatLength + 0.5f)
            {
                Vector3 c = b.center;
                model.localScale *= BoatLength / len;
                b = PrefabDressing.Bounds(model.gameObject);
                model.position += new Vector3(c.x - b.center.x, 0f, c.z - b.center.z);
                b = PrefabDressing.Bounds(model.gameObject);
            }
            var deck = Find("Dock_Deck");
            if (deck != null && deck.GetComponent<Collider>() is Collider dc)
            {
                var db = dc.bounds;
                if (b.center.z < db.min.z) model.position += new Vector3(0f, 0f, db.min.z - 0.3f - b.max.z);
            }
            model.position += Vector3.up * (waterY - 0.3f - b.min.y);
            Physics.SyncTransforms();
            b = PrefabDressing.Bounds(model.gameObject);

            // The bow points along the long side, toward the open lake (the mountain).
            bool alongX = b.size.x >= b.size.z;
            Vector3 axis = alongX ? Vector3.right : Vector3.forward;
            Vector3 toLanding = landing - b.center; toLanding.y = 0f;
            if (Vector3.Dot(axis, toLanding) < 0f) axis = -axis;
            float length = alongX ? b.size.x : b.size.z, width = alongX ? b.size.z : b.size.x;

            var root = new GameObject(BoatName);
            root.transform.SetParent(model.parent, false);
            root.transform.SetPositionAndRotation(new Vector3(b.center.x, waterY, b.center.z), Quaternion.LookRotation(axis, Vector3.up));
            var hull = new GameObject("Hull").transform;
            hull.SetParent(root.transform, false);
            model.SetParent(hull, true);
            // The model's own bow is at the other end from the way the boat rows (play-test: "the boat is on the wrong
            // side at the dock, turn it 180"): turn the model half round in place. A marker child records it.
            model.RotateAround(new Vector3(b.center.x, model.position.y, b.center.z), Vector3.up, 180f);
            new GameObject(FlippedMarker).transform.SetParent(model, false);
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, b.center.y - waterY, 0f);
            box.size = new Vector3(width, b.size.y, length);

            // Stern lantern on a short pole.
            float top = b.max.y - waterY;
            var wood = WorldAssets.Get("M_Rope", new Color(0.46f, 0.37f, 0.24f), 0.05f);
            var glow = WorldAssets.Get("M_BoatLanternGlow", new Color(1f, 0.78f, 0.42f), 0.6f);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(2.4f, 1.5f, 0.6f));
            EditorUtility.SetDirty(glow);
            Vector3 stern = new Vector3(0f, top, -length * 0.5f + 0.35f);
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Lantern_Pole";
            Object.DestroyImmediate(pole.GetComponent<Collider>());
            pole.transform.SetParent(hull, false);
            pole.transform.localPosition = stern + Vector3.up * 0.35f;
            pole.transform.localScale = new Vector3(0.04f, 0.35f, 0.04f);
            pole.GetComponent<Renderer>().sharedMaterial = wood;
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lamp.name = "Lantern";
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            lamp.transform.SetParent(hull, false);
            lamp.transform.localPosition = stern + Vector3.up * 0.82f;
            lamp.transform.localScale = new Vector3(0.16f, 0.24f, 0.16f);
            lamp.GetComponent<Renderer>().sharedMaterial = glow;
            lamp.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lightGo = new GameObject("Lantern_Light");
            lightGo.transform.SetParent(lamp.transform, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.74f, 0.42f);
            light.range = 14f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;

            var boat = root.AddComponent<Boat>();
            // Sitting on the middle thwart: feet below the waterline so the eyes are about 1 m above the water.
            boat.Configure(hull, light, new Vector3(0f, -0.6f, -length * 0.1f), length * 0.5f, width * 0.5f,
                           waterY, landing, breakDistance, true);
            EditorUtility.SetDirty(boat);
            report.Add($"boat {length:0.0} x {width:0.0} m, breaks {breakDistance:0} m from the landing");
        }

        /// <summary>
        /// Velocity over Lifetime needs X, Y and Z in the same curve mode, or Unity logs
        /// "Particle Velocity curves must all be in the same mode" every frame. Older SkyBuilder clouds
        /// set Y to a single constant and X/Z to two constants. SkyBuilder is fixed now, but it only runs in step 1,
        /// so repair any scene that was built before the fix.
        /// </summary>
        static void FixParticleVelocityModes(List<string> report)
        {
            int fixedCount = 0;
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include))
            {
                var v = ps.velocityOverLifetime;
                if (!v.enabled) continue;
                if (v.x.mode == v.y.mode && v.y.mode == v.z.mode) continue;
                if (v.x.mode != ParticleSystemCurveMode.TwoConstants || v.z.mode != ParticleSystemCurveMode.TwoConstants
                    || v.y.mode != ParticleSystemCurveMode.Constant)
                {
                    Debug.LogWarning($"[Subject22] {ps.name}: velocity curve modes differ ({v.x.mode}/{v.y.mode}/{v.z.mode}), not auto-fixed.", ps);
                    continue;
                }
                Undo.RecordObject(ps, "Fix particle velocity modes");
                float y = v.y.constant;
                v.y = new ParticleSystem.MinMaxCurve(y, y);
                EditorUtility.SetDirty(ps);
                fixedCount++;
            }
            if (fixedCount > 0) report.Add($"fixed velocity curve modes on {fixedCount} particle system(s)");
        }

        static void AddActGates(List<string> report)
        {
            var old = Find(ActGatesRoot);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(ActGatesRoot).transform;
            var made = new List<string>();

            // Cave mouths: across the tunnel, 60% of the way from the mouth node to the next one in.
            void CaveGate(string name, CaveNode mouth, CaveNode inner, string line)
            {
                var p = Vector3.Lerp(mouth.p, inner.p, 0.6f);
                float half = Mathf.Lerp(mouth.rx, inner.rx, 0.6f), head = 1.72f * Mathf.Lerp(mouth.ry, inner.ry, 0.6f);
                Gate(root, name, p, inner.p - mouth.p, half * 2f + 3f, head + 2f, 3, 0, line);
                made.Add(name);
            }
            CaveGate("ActGate_Cave_Entrance", WorldLayout.CaveEntry[0], WorldLayout.CaveEntry[1], "I should check the camp first.");
            CaveGate("ActGate_Cave_Exit", WorldLayout.CaveExit[2], WorldLayout.CaveExit[1], "I'm not going in there. Not yet.");

            // Road A: a little way up from the boat landing, across the ramp (which climbs as the angle drops).
            var mc = WorldLayout.MountainCenter;
            const float roadAngle = 186f;
            float a = roadAngle * Mathf.Deg2Rad;
            float rr = Island01Builder.RampRadius(0, roadAngle);
            var onRamp = new Vector3(mc.x + Mathf.Cos(a) * rr, 0f, mc.z + Mathf.Sin(a) * rr);
            if (RopeFloor(new Vector3(onRamp.x, 200f, onRamp.z), out var rampFloor))
            {
                Gate(root, "ActGate_Mountain_RoadA", rampFloor, new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a)), 11f, 5f, 4, 0,
                    "Not yet. I've no reason to climb up there.");
                made.Add("ActGate_Mountain_RoadA");
            }
            else report.Add("act gate: no ground on road A");

            // Bridge: just onto the deck from island 1, wider than the rails (the sides are open sky).
            var bridge = Find("Bridge_OrganizerAsset_PLACEHOLDER");
            var deck = bridge != null ? bridge.Find("Deck") : null;
            if (deck != null)
            {
                float len = deck.localScale.z;
                var start = bridge.TransformPoint(new Vector3(0f, 0f, -len * 0.5f + 4f));
                Gate(root, "ActGate_Bridge_Island2", start, bridge.forward, deck.localScale.x + 2f, 5f, 7, 0,
                    "That bridge can wait. There's still too much to do on this side.");
                made.Add("ActGate_Bridge_Island2");
            }
            else report.Add("act gate: no bridge deck");

            report.Add("act gates: " + string.Join(", ", made));
        }

        /// <summary>
        /// A gate standing on floor, facing forward (into the gated place): a solid wall width x height
        /// (from 1 m under the floor) and a trigger zone 3.5 m either side of it for the line.
        /// </summary>
        // ------------------------------------------------------------------ lighthouse gate (TODO P9)

        /// <summary>Set when the lighthouse gate is pried open; the gate starts open in later sessions.</summary>
        public const string LighthouseGateFlag = "act7_lighthouse_gate_open";

        /// <summary>
        /// The lighthouse compound's gate (Act VII): a double gate across the whole gap in the fence ring that opens
        /// with the crowbar (hold E), then a low barricade just inside to vault (W + Space). Inside, the gallery rope
        /// (grappling hook) climbs to the top. Step 3's gate box was 4 m in a 7 m gap, so it never closed the ring;
        /// it is kept hidden as the objective's target.
        /// </summary>
        static void AddLighthouseGate(List<string> report)
        {
            var gate = Find("Gate_Locked_CrowbarT1");
            var compound = gate != null ? gate.parent : null;
            if (compound == null) { report.Add("lighthouse gate: missing (run step 3)"); return; }
            foreach (var n in new[] { "Gate_Hinge_L", "Gate_Hinge_R", "Gate_Barricade_Vault" })
            {
                var old = compound.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            var gateRenderer = gate.GetComponent<Renderer>();
            var metal = gateRenderer != null ? gateRenderer.sharedMaterial : WorldAssets.Get("M_MetalDark", new Color(0.18f, 0.18f, 0.19f), 0.35f, 0.6f);
            if (gateRenderer != null) gateRenderer.enabled = false;
            if (gate.GetComponent<Collider>() is Collider gc) gc.enabled = false;

            float ground = gate.position.y - gate.lossyScale.y * 0.5f;
            Vector3 radial = gate.position - compound.position; radial.y = 0f;
            radial = radial.sqrMagnitude > 1e-4f ? radial.normalized : Vector3.forward;   // outward, toward the port
            Vector3 tangent = Vector3.Cross(Vector3.up, radial);

            // The fence pieces either side of the gap: the ends nearest the gate are the gate posts.
            Vector3 left = gate.position + tangent * 2f, right = gate.position - tangent * 2f;
            float bestL = float.MaxValue, bestR = float.MaxValue;
            foreach (Transform f in compound)
            {
                if (!f.name.StartsWith("Fence_")) continue;
                Vector3 half = f.forward * f.lossyScale.z * 0.5f;
                foreach (var end in new[] { f.position + half, f.position - half })
                {
                    Vector3 d = end - gate.position; d.y = 0f;
                    float side = Vector3.Dot(d, tangent), dist = d.magnitude;
                    if (side > 0f && dist < bestL) { bestL = dist; left = end; }
                    if (side < 0f && dist < bestR) { bestR = dist; right = end; }
                }
            }
            left.y = right.y = ground;
            Vector3 mid = (left + right) * 0.5f;
            float gap = Vector3.Distance(left, right);

            var crowbar = Item("Crowbar");
            var leaves = new List<Openable>();
            foreach (var (name, post) in new[] { ("Gate_Hinge_L", left), ("Gate_Hinge_R", right) })
            {
                Vector3 along = mid - post; along.y = 0f;
                float len = along.magnitude;
                along /= Mathf.Max(1e-4f, len);
                var hinge = new GameObject(name).transform;
                hinge.SetParent(compound, true);
                hinge.SetPositionAndRotation(post, Quaternion.LookRotation(along, Vector3.up));
                // A few cm past the middle, so the two closed leaves overlap rather than leave a slit (set 4 cm apart sideways,
                // each to its own side, so the overlap doesn't flicker).
                WorldAssets.Box(hinge, "Leaf", new Vector3(0.04f, 1.3f, len * 0.5f + 0.03f), new Vector3(0.12f, 2.6f, len + 0.06f), metal, true);
                for (int k = 1; k <= 3; k++)   // bars, so it reads as a gate rather than a wall
                    WorldAssets.Box(hinge, "Bar_" + k, new Vector3(0f, 1.3f, len * k / 4f), new Vector3(0.18f, 2.7f, 0.08f), metal, false);

                // Swings out toward the player, away from the barricade.
                float sign = Vector3.Dot(Quaternion.AngleAxis(90f, Vector3.up) * along, radial) > 0f ? 1f : -1f;
                var open = hinge.gameObject.AddComponent<Openable>();
                var so = new SerializedObject(open);
                so.FindProperty("movingPart").objectReferenceValue = hinge;
                so.FindProperty("motion").enumValueIndex = 0;
                so.FindProperty("swingAngle").floatValue = 95f * sign;
                so.FindProperty("swingAxis").vector3Value = Vector3.up;
                so.FindProperty("openSeconds").floatValue = 1.4f;
                so.FindProperty("canClose").boolValue = false;
                so.FindProperty("openPrompt").stringValue = "Pry the gate open";
                so.FindProperty("holdDuration").floatValue = 1.5f;
                so.FindProperty("storyFlag").stringValue = LighthouseGateFlag;
                var req = so.FindProperty("requiresToOpen");
                var items = req.FindPropertyRelative("items");
                items.arraySize = crowbar != null ? 1 : 0;
                if (crowbar != null)
                {
                    items.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = crowbar;
                    items.GetArrayElementAtIndex(0).FindPropertyRelative("amount").intValue = 1;
                }
                req.FindPropertyRelative("consume").boolValue = false;
                req.FindPropertyRelative("missingPrompt").stringValue = "Chained shut. A crowbar would pry it open";
                so.ApplyModifiedPropertiesWithoutUndo();
                leaves.Add(open);
            }
            // Prying either leaf opens both.
            UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(leaves[0].OnOpened, leaves[1].Open);
            UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(leaves[1].OnOpened, leaves[0].Open);
            foreach (var l in leaves) EditorUtility.SetDirty(l);

            // Fallen fence panels just inside, across the whole gap: low enough to vault (TODO P9 / GDD: pry, vault, grapple).
            var wood = WorldAssets.Get("M_WoodOld", new Color(0.36f, 0.27f, 0.19f));
            var barricade = WorldAssets.Box(compound, "Gate_Barricade_Vault", Vector3.zero, new Vector3(0.45f, 1.1f, gap + 0.9f), wood, true);
            barricade.transform.SetPositionAndRotation(mid - radial * 0.6f + Vector3.up * 0.55f, Quaternion.LookRotation(tangent, Vector3.up));

            report.Add($"lighthouse gate: two leaves across the {gap:0.0} m gap (crowbar, hold E), barricade to vault inside");
        }

        static Subject22.Story.ActGate Gate(Transform parent, string name, Vector3 floor, Vector3 forward, float width, float height,
            int opensAtAct, int closesAfterAct, string line)
        {
            forward.y = 0f; forward.Normalize();
            const int ignoreRaycast = 2;
            var go = new GameObject(name) { layer = ignoreRaycast };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(floor, Quaternion.LookRotation(forward, Vector3.up));
            var zone = go.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0f, height * 0.5f - 1f, 0f);
            zone.size = new Vector3(width, height, 7f);

            var wallGo = new GameObject("Wall") { layer = ignoreRaycast };
            wallGo.transform.SetParent(go.transform, false);
            var wall = wallGo.AddComponent<BoxCollider>();
            wall.center = new Vector3(0f, height * 0.5f - 1f, 0f);
            wall.size = new Vector3(width, height, 0.6f);

            var gate = go.AddComponent<Subject22.Story.ActGate>();
            gate.Configure(opensAtAct, closesAfterAct, line, wall);
            return gate;
        }

        static bool RopeFloor(Vector3 top, out Vector3 floor)
        {
            floor = top;
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(top + Vector3.down * 0.2f, Vector3.down, 400f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                if (h.distance < best) { best = h.distance; floor = h.point; }
            }
            return best < float.MaxValue;
        }

        /// <summary>The nearest dry, walkable ground to a point in the water, for a swimmer who tires.</summary>
        static Vector3 NearestShore(Vector3 from, float waterY)
        {
            for (float r = 2f; r <= 120f; r += 2f)
            {
                int steps = Mathf.Max(12, Mathf.RoundToInt(r * 1.5f));
                for (int i = 0; i < steps; i++)
                {
                    float a = i * Mathf.PI * 2f / steps;
                    var p = from + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    foreach (var t in Terrain.activeTerrains)
                    {
                        var o = t.transform.position;
                        var s = t.terrainData.size;
                        if (p.x < o.x || p.z < o.z || p.x > o.x + s.x || p.z > o.z + s.z) continue;
                        float y = t.SampleHeight(p) + o.y;
                        var normal = t.terrainData.GetInterpolatedNormal((p.x - o.x) / s.x, (p.z - o.z) / s.z);
                        if (y > waterY + 0.3f && normal.y > 0.8f) return new Vector3(p.x, y + 0.05f, p.z);
                    }
                }
            }
            return from;
        }

        // ------------------------------------------------------------------ combat (F1-F3, A1, A2)

        /// <summary>GDD 3.3 weapon damage table: item, light, heavy, reach (m), stand-in blade length (m).</summary>
        public static readonly (string item, float light, float heavy, float reach, float blade)[] WeaponTable =
        {
            ("RustyKnife", 20f, 35f, 2.0f, 0.22f),
            ("MacheteKnife", 30f, 45f, 2.2f, 0.42f),
            ("RustySword", 40f, 60f, 2.6f, 0.75f),
            ("SwordBowHybrid", 40f, 60f, 2.6f, 0.75f),
        };

        /// <summary>
        /// I4 crafting recipes (GDD 3.3): id, name, what it says, inputs, output and how many, lowest level, and
        /// "carry one of these". Bandages aren't in the GDD's table; they aren't loot, so 2 Tape makes one.
        /// </summary>
        public static readonly (string id, string label, string description, (string item, int n)[] inputs, string output, int count, int level, string[] needsAny)[] RecipeTable =
        {
            ("arrows", "Arrows", "Five arrows from scrap tips and straight branches. Needs a bow to be worth making.",
             new[] { ("Wood", 2), ("ScrapMetal", 1) }, "Arrow", 5, 0, new[] { "MakeshiftBow", "SwordBowHybrid" }),
            // Play-test: the dock boat has no oars; the player makes one here (one only: the paddle is a key item).
            ("paddle", "Paddle", "Two planks lashed into an oar. The boat at the dock has none.",
             new[] { ("Wood", 2), ("Tape", 1) }, "Paddle", 1, 0, new string[0]),
            ("bandage", "Bandage", "Tape wound into a dressing. Heals with H.",
             new[] { ("Tape", 2) }, "Bandage", 1, 0, new string[0]),
            // Play-test: the sword-bow hybrid is gone ("it makes things too complicated").
        };

        public const string CraftingRoot = "World_Crafting";

        /// <summary>
        /// I4: a crafting toolbox next to every campsite (the fast-travel points): on flat floor 1-2.5 m from where you
        /// arrive, clear of walls and furniture. A stand-in box built from cubes, with a collider for E.
        /// </summary>
        static void AddCraftingStations(List<string> report)
        {
            var old = Find(CraftingRoot);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(CraftingRoot).transform;
            var wood = WorldAssets.Get("M_Toolbox_Wood", new Color(0.4f, 0.27f, 0.15f), 0.15f);
            var metal = WorldAssets.Get("M_Toolbox_Metal", new Color(0.32f, 0.3f, 0.28f), 0.45f, 0.6f);
            var made = new List<string>();
            Physics.SyncTransforms();
            foreach (var camp in Object.FindObjectsByType<FastTravelPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var at = camp.Arrival;
                Vector3? spot = null;
                float yaw = 0f;
                int usedPass = 0;
                // Pass 0: roomy and in plain sight. Pass 1: closer or further, a smaller box (narrow places like the
                // lighthouse gallery). Pass 2: any flat floor near the camp, so every camp gets a toolbox.
                for (int pass = 0; pass < 3 && !spot.HasValue; pass++)
                {
                    float r0 = pass == 0 ? 1.2f : 0.7f, r1 = pass == 0 ? 2.6f : 3.6f;
                    int dirs = pass == 0 ? 12 : 16;
                    var half = pass == 0 ? new Vector3(0.4f, 0.25f, 0.3f) : new Vector3(0.3f, 0.17f, 0.18f);
                    for (float r = r0; r <= r1 && !spot.HasValue; r += 0.3f)
                        for (int i = 0; i < dirs && !spot.HasValue; i++)
                        {
                            float a = i * Mathf.PI * 2f / dirs;
                            var from = at + new Vector3(Mathf.Cos(a) * r, 1.2f, Mathf.Sin(a) * r);
                            if (!Physics.Raycast(from, Vector3.down, out var hit, 2.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                            if (hit.normal.y < (pass == 2 ? 0.8f : 0.9f) || Mathf.Abs(hit.point.y - at.y) > 0.6f || hit.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                            if (pass < 2)
                            {
                                // Room for the box and a clear line back to the camp spot (not through a wall).
                                if (Physics.CheckBox(hit.point + Vector3.up * (half.y + 0.06f), half, Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                                var eye = at + Vector3.up * (pass == 0 ? 1.2f : 0.9f);
                                var top = hit.point + Vector3.up * 0.5f;
                                if (Physics.Linecast(eye, top, out var block, ~(1 << 2), QueryTriggerInteraction.Ignore) && block.collider.GetComponentInParent<FirstPersonController>() == null) continue;
                            }
                            spot = hit.point;
                            var face = at - hit.point; face.y = 0f;
                            yaw = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face).eulerAngles.y : 0f;
                            usedPass = pass;
                        }
                }
                if (!spot.HasValue) { made.Add(camp.Label + " (NO FLOOR NEAR IT)"); continue; }
                var go = new GameObject("Crafting_" + camp.Id);
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(spot.Value, Quaternion.Euler(0f, yaw, 0f));
                WorldAssets.Box(go.transform, "Toolbox", new Vector3(0f, 0.17f, 0f), new Vector3(0.62f, 0.34f, 0.34f), wood);
                WorldAssets.Box(go.transform, "Toolbox_Lid", new Vector3(0f, 0.355f, 0f), new Vector3(0.64f, 0.03f, 0.36f), metal, false);
                WorldAssets.Box(go.transform, "Toolbox_Handle", new Vector3(0f, 0.41f, 0f), new Vector3(0.3f, 0.025f, 0.03f), metal, false);
                WorldAssets.Box(go.transform, "Hammer_Head", new Vector3(0.12f, 0.385f, 0.08f), new Vector3(0.1f, 0.03f, 0.03f), metal, false);
                WorldAssets.Box(go.transform, "Hammer_Handle", new Vector3(0.12f, 0.385f, 0.0f), new Vector3(0.025f, 0.02f, 0.16f), wood, false);
                go.AddComponent<CraftingStation>().Configure(camp.Label);
                made.Add(usedPass > 0 ? $"{camp.Label} (looser pass {usedPass})" : camp.Label);
            }
            report.Add($"I4 crafting stations: {string.Join(", ", made)}");
        }

        /// <summary>GDD 3.3 bows: item, full-draw body damage, headshot multiplier (makeshift bow: 100 body, 200 head).</summary>
        public static readonly (string item, float damage, float head)[] BowTable =
        {
            ("MakeshiftBow", 100f, 2f),
            ("SwordBowHybrid", 100f, 2f),
        };

        /// <summary>One creature's fight settings (GDD Part 4 health; movesets from TODO A2).</summary>
        public struct CreatureStats
        {
            public string name;
            public float health;
            public bool boss;
            public int act;
            public string flag;
            public float walk, run, notice;
            public Subject22.Combat.CreatureMove[] moves;
            public (string item, int n)[] loot;
        }

        static Subject22.Combat.CreatureMove M(string name, Subject22.Combat.Telegraph t, float damage, float range, float windup, float lunge,
                                               float recovery, float cooldown, float weight = 1f, float minRange = 0f, int repeats = 0) =>
            Subject22.Combat.CreatureMove.Make(name, t, damage, range, windup, lunge, recovery, cooldown, weight, minRange, repeats);

        static CreatureStats Dog(int act, string flag) => new CreatureStats
        {
            name = "Mutated dog", health = 120f, act = act, flag = flag, walk = 1.5f, run = 6.5f, notice = 18f,
            moves = new[] { M("Bite", Subject22.Combat.Telegraph.Red, 12f, 1.3f, 0.55f, 1.0f, 0.6f, 1.4f) },
            loot = new[] { ("CanOfFood", 1) },
        };

        static CreatureStats Wolf(int act, string flag, (string, int)[] loot) => new CreatureStats
        {
            name = "Mutated white wolf", health = 200f, act = act, flag = flag, walk = 1.6f, run = 7.5f, notice = 22f,
            moves = new[]
            {
                M("Bite", Subject22.Combat.Telegraph.Red, 14f, 1.4f, 0.5f, 1.0f, 0.5f, 1.2f),
                M("Lunge", Subject22.Combat.Telegraph.Yellow, 20f, 5.5f, 0.7f, 4.5f, 0.8f, 3.5f, 1.2f, minRange: 2.5f),
            },
            loot = loot,
        };

        /// <summary>Every fighting creature, by the name step 6 gives it.</summary>
        public static readonly Dictionary<string, CreatureStats> CreatureTable = new Dictionary<string, CreatureStats>
        {
            { "Creature_MutatedDog", Dog(1, "act1_dog_defeated") },
            { "Creature_MutatedDog_A", Dog(7, "act7_housing_dog_a_defeated") },
            { "Creature_MutatedDog_B", Dog(7, "act7_housing_dog_b_defeated") },
            { "Creature_WhiteWolf", Wolf(2, "act2_white_wolf_defeated", new[] { ("CanOfFood", 1) }) },   // the sword is in the camp bag (GDD)
            { "Creature_Wolf_A", Wolf(7, "act7_pack_wolf_a_defeated", new[] { ("CanOfFood", 1) }) },
            { "Creature_Wolf_B", Wolf(7, "act7_pack_wolf_b_defeated", new[] { ("CanOfFood", 1) }) },
            { "Creature_Wolf_C", Wolf(7, "act7_pack_wolf_c_defeated", new[] { ("CanOfFood", 1) }) },
            { "Creature_AlphaWolf", new CreatureStats
            {
                name = "Mutated alpha wolf", health = 1000f, boss = true, act = 7, flag = "act7_alpha_wolf_defeated", walk = 1.6f, run = 7.5f, notice = 24f,
                moves = new[]
                {
                    M("Bite", Subject22.Combat.Telegraph.Red, 25f, 1.8f, 0.5f, 1.0f, 0.6f, 1.4f),
                    M("Lunge", Subject22.Combat.Telegraph.Yellow, 30f, 6.5f, 0.7f, 5.5f, 0.9f, 3.5f, 1.2f, minRange: 3f),
                },
                loot = new[] { ("CanOfFood", 2) },
            } },
            { "Creature_BearBoss", new CreatureStats
            {
                name = "Mutated white bear", health = 1000f, boss = true, act = 3, flag = "act3_bear_defeated", walk = 1.4f, run = 5.2f, notice = 13f,
                moves = new[]
                {
                    // A swipe combo: two paw strikes, each its own yellow wind-up.
                    M("Paw strike", Subject22.Combat.Telegraph.Yellow, 30f, 2.2f, 0.75f, 1.2f, 0.9f, 2.2f, 1.4f, repeats: 1),
                    M("Charge", Subject22.Combat.Telegraph.Red, 40f, 10f, 1.0f, 8f, 1.4f, 7f, 0.8f, minRange: 4f),
                    M("Bite", Subject22.Combat.Telegraph.Red, 35f, 1.8f, 0.65f, 0.8f, 1.0f, 3.5f, 0.8f),
                },
                loot = new[] { ("CanOfFood", 2) },
            } },
        };

        /// <summary>A1: makes each Creature_* model fight: a body collider and the Creature brain with its stats.</summary>
        // ------------------------------------------------------------------ eagles (A4)

        const string EagleModel = "Assets/Characters/Eagle/Eagle.obj";
        const string EagleTexture = "Assets/Characters/Eagle/Textures/Eagle_BaseColor.jpg";
        /// <summary>Wingspan in metres: a golden eagle is about 2.1 m, and these are mutated.</summary>
        public const float EagleWingspan = 2.6f;
        /// <summary>How high over its marker an eagle soars (Eagle.soarHeight); step 8 places it there.</summary>
        public const float EagleSoarHeight = 12f;
        const string EaglesRoot = "World_Eagles";

        /// <summary>GDD: 100 HP. Where each one hunts (marker), its act and the flag its death sets.</summary>
        public static readonly (string marker, string name, int act, string flag)[] EagleTable =
        {
            // Playtest: an eagle on the way up, halfway along mountain road B (Act IV ascent), not on a ledge.
            ("Spawn_Eagle_MountainRoad", "Creature_Eagle_MountainRoad", 4, "act4_road_eagle_defeated"),
            ("Spawn_Eagle_Descent", "Creature_Eagle_Descent", 6, "act6_descent_eagle_defeated"),
            ("Spawn_BridgeEagle_ActVI", "Creature_Eagle_Bridge", 6, "act6_eagle_defeated"),
            ("Spawn_Eagle_And_2Dogs_ActVII", "Creature_Eagle_Housing", 7, "act7_housing_eagle_defeated"),
        };

        /// <summary>
        /// A4: a mutated eagle over each eagle marker. Root (Eagle, body box, sound) → "Pose" (tilted and rolled to fly) →
        /// the model, centred on the pose so it turns about its body. The model's mesh must be Read/Write enabled
        /// (its wings are bent in code to flap).
        /// </summary>
        static void AddEagles(List<string> report)
        {
            var importer = AssetImporter.GetAtPath(EagleModel) as ModelImporter;
            if (importer == null) { report.Add("eagles: " + EagleModel + " missing"); return; }
            // Read/Write is on in its .meta file (the wings are bent in code); not re-imported here, see BentLegModels.
            if (!importer.isReadable) report.Add("eagles: " + EagleModel + " isn't Read/Write enabled, so the wings won't flap"); 
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(EagleModel);
            var mat = WorldAssets.Get("M_Eagle", new Color(0.95f, 0.93f, 0.9f), 0.2f);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(EagleTexture);
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", new Color(0.95f, 0.93f, 0.9f));
            mat.SetFloat("_Cull", 0f);   // thin wing sheets: show both sides
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(mat);

            var made = new List<string>();
            var oldGroup = Find(EaglesRoot);
            if (oldGroup != null) Object.DestroyImmediate(oldGroup.gameObject);
            var group = new GameObject(EaglesRoot).transform;
            AddMountainRoadEagleMarker(group);
            foreach (var (markerName, name, act, flag) in EagleTable)
            {
                var marker = Find(markerName);
                if (marker == null) { made.Add(markerName + " missing"); continue; }
                foreach (var old in Object.FindObjectsByType<Subject22.Combat.Eagle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (old.name == name) Object.DestroyImmediate(old.gameObject);

                // Under its own unscaled group, built facing +Z (so the wingspan is measured along x), then turned.
                // It hangs in the air where it soars, so its body box is never in a ground check.
                var root = new GameObject(name);
                root.transform.SetParent(group, false);
                root.transform.SetPositionAndRotation(marker.position + Vector3.up * EagleSoarHeight, Quaternion.identity);
                var pose = new GameObject("Pose").transform;
                pose.SetParent(root.transform, false);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, pose);
                inst.name = "Model";
                foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
                var b = PrefabDressing.MeshBounds(inst);
                float scale = b.size.x > 0.001f ? EagleWingspan / b.size.x : 1f;
                inst.transform.localScale = Vector3.one * scale;
                b = PrefabDressing.MeshBounds(inst);
                inst.transform.position -= b.center - pose.position;   // turn about the middle of the body

                var box = root.AddComponent<BoxCollider>();
                box.center = Vector3.zero;
                box.size = new Vector3(EagleWingspan * 0.3f, EagleWingspan * 0.35f, EagleWingspan * 0.45f);
                box.enabled = false;   // the Eagle turns it on in play, so it never gets in the way of the editor's checks
                root.transform.rotation = Quaternion.Euler(0f, marker.eulerAngles.y, 0f);
                var eagle = root.AddComponent<Subject22.Combat.Eagle>();
                eagle.Configure("Mutated eagle", 100f, act, flag, pose);
                EditorUtility.SetDirty(eagle);
                made.Add($"{name} (act {act})");
            }
            report.Add("eagles: " + string.Join(", ", made));
        }

        /// <summary>
        /// The mid-ascent eagle's marker: halfway along road B (the middle switchback of the Act IV climb), pushed 10 m
        /// out over the open side of the road so it circles in the air beside the path and dives at the walkers.
        /// </summary>
        static void AddMountainRoadEagleMarker(Transform group)
        {
            var old = Find("Spawn_Eagle_MountainRoad");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var r = WorldLayout.MountainRamps[1];
            float ang = (r.y + r.w) * 0.5f, a = ang * Mathf.Deg2Rad;
            var c = WorldLayout.MountainCenter;
            float rr = Island01Builder.RampRadius(1, ang) + 10f;
            var at = new Vector3(c.x + Mathf.Cos(a) * rr, 0f, c.z + Mathf.Sin(a) * rr);
            float roadY = Mathf.Lerp(r.z, WorldLayout.MountainRampEndY[1], 0.5f);
            var m = new GameObject("Spawn_Eagle_MountainRoad").transform;
            m.SetParent(group, false);
            m.position = new Vector3(at.x, roadY, at.z);
            m.rotation = Quaternion.Euler(0f, ang + 90f, 0f);
        }

        /// <summary>
        /// Static animal meshes whose legs LegMotion bends: Read/Write is on in their .meta files. (Not switched on
        /// here: re-importing a model while step 6's copies of it are in the scene lost the wolves.)
        /// </summary>
        public static readonly string[] BentLegModels = { "Assets/Characters/Wolf/Wolf.fbx", "Assets/Characters/MutatedDog/MutatedDog.obj" };

        static void AddCreatureCombat(List<string> report)
        {
            foreach (var path in BentLegModels)
                if (AssetImporter.GetAtPath(path) is ModelImporter mi && !mi.isReadable)
                    report.Add($"legs: {path} isn't Read/Write enabled (tick it in its import settings), so its legs won't move");
            var made = new List<string>();
            foreach (var kv in CreatureTable)
            {
                var t = Find(kv.Key);
                if (t == null) { made.Add(kv.Key + " missing (run step 6)"); continue; }
                var go = t.gameObject;
                var s = kv.Value;

                // Step 6 rotates the model by its own fix (the wolf is exported lying down) times the yaw: recover the fix.
                var modelRot = kv.Key.Contains("Wolf") ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;

                // The body: a box round the mesh, in the model's own space.
                foreach (var old in go.GetComponents<BoxCollider>()) Object.DestroyImmediate(old);
                var lb = LocalMeshBounds(go);
                var box = go.AddComponent<BoxCollider>();
                box.center = lb.center;
                // The size is in the model's own units: the wolf model imports 100x small and step 6 scales it up
                // ~150x, so a "0.1" floor here once made the wolves 15 m boxes. Keep the floor at 5 cm in the world.
                var ls = go.transform.lossyScale;
                box.size = Vector3.Max(lb.size, new Vector3(0.05f / Mathf.Abs(ls.x), 0.05f / Mathf.Abs(ls.y), 0.05f / Mathf.Abs(ls.z)));
                Physics.SyncTransforms();
                // The bear's marker is on the rock above the cave exit, where it can never reach the player (it won't
                // jump down). Put it on the path below instead, past the rock shelter towards the dock, facing the
                // shelter: leaving the cave, you meet it (GDD Act III: the bear at the cave exit).
                if (kv.Key == "Creature_BearBoss" && BearSpot(out var bearAt, out float bearYaw))
                {
                    go.transform.rotation = Quaternion.Euler(0f, bearYaw, 0f) * modelRot;
                    Physics.SyncTransforms();
                    var bb = box.bounds;
                    go.transform.position += new Vector3(bearAt.x - bb.center.x, bearAt.y - bb.min.y, bearAt.z - bb.center.z);
                    Physics.SyncTransforms();
                    made.Add($"bear moved down to the path at {bearAt:F0}");
                }
                if (kv.Key == "Creature_BearBoss")
                {
                    // GDD: a surprise - hidden and silent until it leaps down in front of the player.
                    GetOrAdd<Subject22.Combat.BearAmbush>(go);
                }
                // Step 6 stands each model on the highest thing under its marker, which can be a tent, a table or a
                // container roof: from up there it can't go anywhere. Move it to the nearest open ground.
                if (OpenSides(box.bounds, box) < 5 && FindOpenGround(box, 16f, out var delta))
                {
                    go.transform.position += delta;
                    Physics.SyncTransforms();
                    made.Add($"{kv.Key} moved {delta.magnitude:0.0} m to open ground");
                }

                var loot = new List<Subject22.Combat.Creature.Loot>();
                foreach (var (item, n) in s.loot)
                {
                    var def = Item(item);
                    if (def != null) loot.Add(new Subject22.Combat.Creature.Loot { item = def, amount = n });
                }
                var c = GetOrAdd<Subject22.Combat.Creature>(go);
                c.Configure(s.name, s.health, s.boss, new List<Subject22.Combat.CreatureMove>(s.moves), s.walk, s.run, s.notice,
                            s.act, s.flag, loot, modelRot);
                EditorUtility.SetDirty(c);
                // A3: legs that walk, trot and brace (bones on a rigged model, a bent mesh on a static one).
                GetOrAdd<Subject22.Combat.LegMotion>(go);
                made.Add($"{kv.Key} ({s.health:0} HP, {s.moves.Length} moves, legs: {Subject22.Combat.LegMotion.Describe(go, modelRot)})");
            }
            report.Add("creatures: " + string.Join(", ", made));
        }

        /// <summary>
        /// Where the bear waits: on the ground 14 m down the path from the rock shelter towards the dock, facing the
        /// shelter (the first open spot found near there).
        /// </summary>
        static bool BearSpot(out Vector3 at, out float yaw)
        {
            at = Vector3.zero;
            yaw = 0f;
            var shelter = WorldLayout.RockShelter;
            var dock = new Vector3(5f, 0f, 104f);   // the path's dock end (WorldLayout.Paths: cave exit -> shelter -> dock)
            var dir = dock - shelter; dir.y = 0f; dir.Normalize();
            for (float along = 14f; along <= 22f; along += 2f)
            foreach (float side in new[] { 0f, 3f, -3f, 6f, -6f })
            {
                var p = shelter + dir * along + Vector3.Cross(Vector3.up, dir) * side;
                if (!GroundNear(new Vector3(p.x, 60f, p.z), 0f, 80f, null, out var g)) continue;
                if (WaterVolume.TryGetSurface(g + Vector3.up * 0.4f, out _)) continue;
                var body = new Bounds(g + Vector3.up * 1.4f, new Vector3(2.4f, 2.6f, 2.4f));
                if (OpenSides(body) < 6) continue;
                at = g;
                var face = shelter - g; face.y = 0f;
                yaw = Quaternion.LookRotation(face).eulerAngles.y;
                return true;
            }
            return false;
        }

        /// <summary>
        /// How many of 8 directions round a body (its world box) have walkable ground at its feet' level just past
        /// it: flat enough, within 0.8 m up or down, not deep water. Shared with the verifier.
        /// </summary>
        public static int OpenSides(Bounds b, Collider self = null) => OpenSides(b, self, null);

        /// <summary>As above; `why` collects, per direction, what was found there (for the verifier's message).</summary>
        public static int OpenSides(Bounds b, Collider self, List<string> why)
        {
            int open = 0;
            float reach = Mathf.Max(b.extents.x, b.extents.z) + 1.5f;
            for (int i = 0; i < 8; i++)
            {
                var dir = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                var at = new Vector3(b.center.x, b.min.y, b.center.z) + dir * reach;
                if (!GroundNear(at, 1.5f, 3.5f, self, out var g)) { why?.Add($"{i * 45}°: no ground"); continue; }
                if (Mathf.Abs(g.y - b.min.y) >= 0.8f) { why?.Add($"{i * 45}°: ground {g.y - b.min.y:+0.0;-0.0} m"); continue; }
                if (WaterVolume.TryGetSurface(g + Vector3.up * 0.4f, out _)) { why?.Add($"{i * 45}°: water"); continue; }
                open++;
            }
            return open;
        }

        /// <summary>The highest walkable surface (normal up) under a point, skipping the given collider.</summary>
        static bool GroundNear(Vector3 at, float above, float depth, Collider self, out Vector3 ground)
        {
            ground = at;
            bool found = false;
            foreach (var h in Physics.RaycastAll(at + Vector3.up * above, Vector3.down, above + depth, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider == self || h.normal.y < 0.6f || h.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                if (h.collider.GetComponentInParent<Subject22.Combat.Creature>() != null) continue;
                if (!found || h.point.y > ground.y) { ground = h.point; found = true; }
            }
            return found;
        }

        /// <summary>The nearest spot (up to `radius` away) where the body fits on the ground with open ground all round.</summary>
        static bool FindOpenGround(BoxCollider body, float radius, out Vector3 delta)
        {
            delta = Vector3.zero;
            var b = body.bounds;
            for (float r = 1f; r <= radius; r += 1f)
            {
                int steps = Mathf.Max(12, Mathf.RoundToInt(r * 4f));
                for (int i = 0; i < steps; i++)
                {
                    float a = i * Mathf.PI * 2f / steps;
                    var probe = new Vector3(b.center.x + Mathf.Cos(a) * r, b.min.y, b.center.z + Mathf.Sin(a) * r);
                    // Ground at most 3 m above or 6 m below where it stands now: the same yard, not a roof or a cliff.
                    if (!GroundNear(probe, 3f, 9f, body, out var g)) continue;
                    if (WaterVolume.TryGetSurface(g + Vector3.up * 0.4f, out _)) continue;
                    var moved = new Bounds(new Vector3(g.x, g.y + b.extents.y + 0.05f, g.z), b.size);
                    bool blocked = false;
                    foreach (var c in Physics.OverlapBox(moved.center, b.extents * 0.95f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                        if (c != body && !(c is TerrainCollider)) { blocked = true; break; }
                    if (blocked || OpenSides(moved, body) < 6) continue;
                    delta = new Vector3(g.x - b.center.x, g.y - b.min.y, g.z - b.center.z);
                    return true;
                }
            }
            return false;
        }

        /// <summary>The meshes' bounds in the root's own space (skinned renderers' bounds are loose; see MeshBounds).</summary>
        static Bounds LocalMeshBounds(GameObject root)
        {
            bool any = false;
            var b = new Bounds();
            var toRoot = root.transform.worldToLocalMatrix;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh
                          : r is MeshRenderer && r.GetComponent<MeshFilter>() is MeshFilter mf ? mf.sharedMesh : null;
                if (mesh == null) continue;
                var m = toRoot * r.transform.localToWorldMatrix;
                var mb = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) >> 1) - 1));
                    var p = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        // ------------------------------------------------------------------ areas, fast travel and the map

        public const string AmbientRoot = "World_Ambient";

        /// <summary>Bird flocks (A7): where, loop radius, height above the ground, birds, gulls (pale) or crows.</summary>
        public static readonly (string id, Vector3 at, float radius, float height, int birds, bool gulls)[] FlockTable =
        {
            ("Woods", WorldLayout.WoodsCenter, 26f, 26f, 8, false),
            ("Town", WorldLayout.TownCenter, 22f, 30f, 6, false),
            ("Lake", WorldLayout.GreatLakeCenter, 30f, 18f, 7, true),
            ("Housing", WorldLayout.HousingAreaCenter, 20f, 24f, 6, false),
            ("Summit", WorldLayout.ChurchCenter, 18f, 22f, 5, false),
            ("Port", WorldLayout.PortCenter, 24f, 20f, 8, true),
        };

        /// <summary>
        /// A7: the small animals. Bird flocks over the woods, town, lake, houses, summit and port; fish schools in
        /// the Great Lake and the lower lake; the Act I rat scare on the clock building's ground floor.
        /// All are stand-in models built at runtime (Critters), so nothing here is a mesh asset.
        /// </summary>
        static void AddAmbientLife(List<string> report)
        {
            var old = Find(AmbientRoot);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(AmbientRoot).transform;

            int flocks = 0;
            foreach (var (id, at, radius, height, birds, gulls) in FlockTable)
            {
                var ground = Ground(new Vector3(at.x, 400f, at.z), 0f, 600f);
                if (ground.y > 399f) ground.y = at.y;
                var go = new GameObject("Birds_" + id);
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(at.x, Mathf.Max(ground.y, WorldLayout.GreatLakeWaterY), at.z);
                var colour = gulls ? new Color(0.82f, 0.82f, 0.8f) : new Color(0.1f, 0.09f, 0.09f);
                go.AddComponent<BirdFlock>().Configure(birds, radius, height, gulls ? 7f : 8.5f, colour, gulls ? 1.3f : 1f);
                flocks++;
            }

            // Fish: spots at least 1.5 m deep near the lake's middle and in the lower lake.
            int schools = 0;
            var spots = new List<Vector3>();
            var lakeSpots = new[]
            {
                WorldLayout.GreatLakeCenter + new Vector3(-18f, 0f, -10f), WorldLayout.GreatLakeCenter + new Vector3(14f, 0f, 12f),
                WorldLayout.GreatLakeCenter + new Vector3(-6f, 0f, 22f), WorldLayout.GreatLakeCenter + new Vector3(24f, 0f, -14f),
                WorldLayout.LowerLakeCenter, WorldLayout.LowerLakeCenter + new Vector3(-8f, 0f, 6f),
            };
            float surface = WorldLayout.GreatLakeWaterY;
            foreach (var p in lakeSpots)
            {
                var bottom = Ground(new Vector3(p.x, surface - 0.05f, p.z), 0f, 40f);
                if (surface - bottom.y < 1.5f) continue;
                var go = new GameObject("Fish_" + schools);
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(p.x, surface, p.z);
                go.AddComponent<FishSchool>().Configure(8, 8f, schools % 2 == 0 ? new Color(0.45f, 0.5f, 0.44f) : new Color(0.55f, 0.52f, 0.42f));
                schools++;
            }

            // Rats: on the Act I trigger marker (moved onto the clock building's floor by step 6).
            string rats = "no Trigger_Rats_GroundFloor marker (run step 6)";
            var marker = Find("Trigger_Rats_GroundFloor");
            if (marker != null)
            {
                var go = new GameObject("Rats_ClockBuilding");
                go.transform.SetParent(root, false);
                go.transform.position = Ground(marker.position, 0.5f, 3f) + Vector3.up * 0.05f;
                go.AddComponent<RatScare>();
                rats = $"rat scare at {go.transform.position:F1}";
            }
            report.Add($"A7: {flocks} bird flocks, {schools} fish schools, {rats}");
        }

        public const string AreasRoot = "World_Areas";
        public const string FastTravelRoot = "World_FastTravel";

        /// <summary>
        /// U2: the named areas. Each takes its place and radius from its Zone0x_* marker when there is one.
        /// Underground areas count only with terrain overhead, surface ones only without, so the cave and the
        /// woods above it don't mix.
        /// </summary>
        static void AddAreas(List<string> report)
        {
            var old = Find(AreasRoot);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(AreasRoot).transform;
            int made = 0;

            void Area(string id, string title, string subtitle, string marker, Vector3 fallback, float fallbackRadius,
                      bool underground = false, float minY = -1000f, float maxY = 1000f)
            {
                var pos = fallback;
                float radius = fallbackRadius;
                var m = marker != null ? Find(marker) : null;
                if (m != null)
                {
                    pos = m.position;
                    var zm = m.GetComponent<ZoneMarker>();
                    if (zm != null) radius = zm.radius;
                }
                var go = new GameObject("Area_" + id);
                go.transform.SetParent(root, false);
                go.transform.position = pos;
                go.AddComponent<WorldArea>().Configure(id, title, subtitle, radius, underground, minY, maxY);
                made++;
            }

            // Island 1
            Area("bunker", "Bunker 22", "Where you woke up", null, WorldLayout.BunkerCenter, 14f, underground: true);
            Area("cliff_rim", "The Cloud Rim", "Nothing below but white", "Zone_CliffEdge_ActI_Reveal", WorldLayout.CliffEdge, Subject22.UI.AreaDiscovery.CliffLookoutRadius);
            Area("town", "The Abandoned Town", "Its clocks stopped long ago", "Zone02_AbandonedTown", WorldLayout.TownCenter, 55f);
            Area("woods", "The Hollow Woods", "Something still hunts here", "Zone03_Woods_Camp_RadPond", WorldLayout.WoodsCenter, 70f);
            Area("camp", "The Survivors' Camp", "Someone tried to last here", "Camp_ActII", WorldLayout.CampCenter, 14f);
            Area("rad_pond", "The Glowing Pond", "Don't drink the water", null, WorldLayout.RadPondCenter, 12f);
            Area("cave", "Cavern of Echoes", "Every step answers back", null, new Vector3(-30f, 12f, 100f), 55f, underground: true);
            Area("lake", "The Great Lake", "Deep, dark and not empty", "Zone05_GreatLake_RockShelter", WorldLayout.GreatLakeCenter, 58f);
            Area("rock_shelter", "The Rock Shelter", "A dry place to rest", "RockShelter_Campsite2", WorldLayout.RockShelter, 10f);
            Area("mountain", "The Massive Mountain", "The only way is up", "Zone06_MassiveMountain_Church_Waterfall", WorldLayout.SummitCenter, 78f);
            Area("summit_church", "The Summit Church", "Bells no one rings", null, WorldLayout.ChurchCenter, 30f, minY: 100f);
            Area("church_bunker", "The Church Bunker", "Another door they sealed", null, WorldLayout.ChurchBunkerHatch, 14f, underground: true, minY: 95f);
            Area("lower_falls", "The Lower Falls", "A hundred metres of falling water", "Waterfall_Lower_Lake_Trinket", WorldLayout.LowerLakeCenter, 22f, maxY: 40f);
            Area("housing", "The Forgotten Houses", "Doors left open", "Zone07_UnexploredHousing", WorldLayout.HousingAreaCenter, 45f);
            Area("crossing", "The Long Crossing", "Between two islands", null,
                 (WorldLayout.BridgeAnchor + WorldLayout.Island2BridgeEnd) * 0.5f, 24f);
            // Island 2
            Area("island2", "The Lighthouse Isle", "A light no one keeps", null, WorldLayout.Island2Center, WorldLayout.Island2Radius);
            Area("port", "The Abandoned Port", "No ship is coming", "Zone08_AbandonedPort", WorldLayout.PortCenter, 30f);
            Area("lighthouse", "The Lighthouse", "The way home, maybe", null, WorldLayout.LighthouseCenter, 15f);

            report.Add($"{made} map areas");
        }

        /// <summary>M2: the campsites the map can fast travel to. The church bunker turns fast travel on (MAP_LAYOUT).</summary>
        static void AddFastTravel(GameObject player, List<string> report)
        {
            var old = Find(FastTravelRoot);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(FastTravelRoot).transform;
            var made = new List<string>();

            void Camp(string id, string label, Vector3? at, float yaw, int opens, int closes, bool unlocks)
            {
                if (!at.HasValue) { made.Add(label + " (marker missing, or no floor with headroom near it)"); return; }
                var go = new GameObject("FastTravel_" + id);
                go.transform.SetParent(root, false);
                go.transform.position = at.Value;
                go.AddComponent<FastTravelPoint>().Configure(id, label, at.Value, yaw, opens, closes, unlocks);
                made.Add(label);
            }
            // The nearest spot round a marker with flat floor under it and room to stand (the pack lighthouse's top
            // floor doesn't reach out to where the gallery marker is, so the marker itself can be over nothing).
            Vector3? OnGround(string marker, float above, float depth)
            {
                var t = Find(marker);
                if (t == null) return null;
                Physics.SyncTransforms();   // furniture rebuilt earlier in this step must be in the physics scene
                for (float r = 0f; r <= 6f; r += 0.75f)
                {
                    int steps = r == 0f ? 1 : Mathf.Max(8, Mathf.RoundToInt(r * 6f));
                    for (int i = 0; i < steps; i++)
                    {
                        float a = i * Mathf.PI * 2f / steps;
                        var from = t.position + new Vector3(Mathf.Cos(a) * r, above, Mathf.Sin(a) * r);
                        if (!Physics.Raycast(from, Vector3.down, out var hit, above + depth, ~0, QueryTriggerInteraction.Ignore)) continue;
                        if (hit.normal.y < 0.8f || hit.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                        bool clear = true;
                        foreach (var c in Physics.OverlapCapsule(hit.point + Vector3.up * 0.45f, hit.point + Vector3.up * 1.45f, 0.3f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                            if (!(c is CharacterController)) { clear = false; break; }
                        if (clear) return hit.point;
                    }
                }
                return null;
            }

            // Campsite 1 is closed once Act VI is reached (the starting bunker collapses in Act V).
            Camp("bunker", "Starting bunker", player.transform.position, player.transform.eulerAngles.y, 1, 6, false);
            Camp("rock_shelter", "Rock shelter", OnGround("FastTravel_Campsite2", 3f, 8f), 0f, 3, 0, false);
            Camp("church_bunker", "Church bunker", OnGround("FastTravel_Campsite3", 1.2f, 4f), 0f, 4, 0, true);   // from below the room ceiling: from 3 m up it landed on the ceiling slab, inside the mountain (B47)
            Camp("lighthouse", "Lighthouse gallery", OnGround("Campsite4_Bedroll", 1f, 1.6f), 0f, 7, 0, false);
            report.Add("fast travel: " + string.Join(", ", made));
        }

        /// <summary>M1: capture the top-down map picture and give it to the player's WorldMap.</summary>
        static void AddWorldMap(GameObject player, List<string> report)
        {
            var map = player.GetComponent<Subject22.UI.WorldMap>();
            if (map == null) { report.Add("map: player has no WorldMap"); return; }
            var tex = WorldMapCapture.Capture(out var min, out var size, report);
            map.Configure(tex, min, size);
            EditorUtility.SetDirty(map);
        }

        // ------------------------------------------------------------------ teleports

        static void AddTeleports(GameObject player, List<string> report)
        {
            var tools = player.GetComponent<PlayerDevTools>();
            var list = new List<PlayerDevTools.Destination>();
            void Add(string label, Vector3? at, float yaw = 0f)
            {
                if (at.HasValue) list.Add(new PlayerDevTools.Destination { label = label, position = AwayFromCreatures(at.Value, ref yaw), yaw = yaw });
            }
            Vector3? Marker(string name, float from = 60f)
            {
                var t = Find(name);
                return t == null ? (Vector3?)null : Ground(t.position, from, from + 80f);
            }

            Add("Starting bunker", player.transform.position, player.transform.eulerAngles.y);
            Add("Cliff edge (Act I reveal)", Marker("Zone_CliffEdge_ActI_Reveal"), 270f);
            Add("Abandoned town", Marker("Zone02_AbandonedTown"));
            Add("Woods camp", Marker("Camp_ActII"));
            // B11: the Zone04_CavernSystem marker is deep in the tunnel, under the terrain cover, so the old
            // teleport felt like being inside the ground. Stand just outside the entrance mouth instead
            // (the mouth opens to the south, towards the radioactive pond), facing in.
            Add("Cave", Ground(WorldLayout.CaveEntranceMouth + new Vector3(0f, 0f, -4f), 3f, 8f), 0f);
            Add("Rock shelter and dock", Marker("FastTravel_Campsite2", 3f));
            var landing = Find("BoatLanding_MountainShore");
            if (landing != null)
            {
                var toPeak = new Vector3(175f - landing.position.x, 0f, 95f - landing.position.z);
                Add("Mountain boat landing", Ground(landing.position, 3f, 10f), Quaternion.LookRotation(toPeak).eulerAngles.y);
            }
            Add("Climb wall (front face)", ClimbWallFoot("ClimbWall_West_1", out float wallYaw), wallYaw);
            // Playtest: casting down from 3 m over the campsite marker hit the bunker's ceiling slab, so this teleport left the
            // player standing on top of the underground room. Use the church bunker's fast-travel spot (found from below
            // the ceiling, AddFastTravel runs first), inside the room; the church itself gets its own teleport.
            var bunkerCamp = Find(FastTravelRoot)?.Find("FastTravel_church_bunker");
            Add("Summit: inside the church bunker", bunkerCamp != null ? bunkerCamp.position : (Vector3?)null);
            Add("Summit: church door", Ground(WorldLayout.ChurchCenter + new Vector3(-12f, 0f, 0f), 200f, 300f), 90f);
            Add("Housing area", Marker("Zone07_UnexploredHousing"));
            var port = Find("Zone08_AbandonedPort");
            Add("Island 2: port", port != null ? Ground(port.position, 60f, 140f) : Marker("Spawn_AlphaWolf_Pack"));
            // Shift + F2 onwards (PlayerDevTools): the waterfall descent and the lighthouse rope.
            foreach (var (label, platform) in new[] { ("Descent: eagle platform (y 95)", "Descent_Platform_EagleFight"),
                                                      ("Descent: grappling hook platform (y 65)", "Descent_Platform_GrapplingHook") })
            {
                var t = Find(platform);
                if (t != null) Add(label, Ground(t.position + t.forward * -1f, 1f, 3f), Quaternion.LookRotation(t.forward).eulerAngles.y);
            }
            var lhRope = Find("Grapple_Anchor_Top")?.GetComponent<GrappleRope>();
            if (lhRope != null)
                Add("Island 2: lighthouse rope", lhRope.Bottom + lhRope.Outward * 1.5f, Quaternion.LookRotation(-lhRope.Outward).eulerAngles.y);
            // Act V: chamber B, facing the shortcut (K floods it).
            var sc = WorldLayout.CaveShortcut;
            var toShortcut = sc[sc.Length - 2].p - sc[sc.Length - 1].p; toShortcut.y = 0f;
            Add("Cave chamber B: Act V flooded shortcut (K floods)", Ground(sc[sc.Length - 1].p, 1f, 3f), Quaternion.LookRotation(toShortcut).eulerAngles.y);
            // Fights: 12 m from each, facing it (press O first to wake animals from later acts).
            foreach (var (label, creature) in new[] { ("Fight: eagle (waterfall descent ledge)", "Creature_Eagle_Descent"),
                                                      ("Fight: bear boss (past the rock shelter)", "Creature_BearBoss"),
                                                      ("Fight: wolf pack (island 2 port)", "Creature_AlphaWolf"),
                                                      ("Fight: 2 dogs (housing area)", "Creature_MutatedDog_A") })
            {
                var c = Find(creature);
                if (c == null) continue;
                // An eagle hunts in the air over its marker: arrive on the marker's ground.
                if (c.GetComponent<Subject22.Combat.Eagle>() != null) { Add(label, Ground(c.position - Vector3.up * EagleSoarHeight, 2f, 6f), c.eulerAngles.y); continue; }
                float fy = 0f;
                var at = AwayFromCreatures(c.position, ref fy);
                if ((at - c.position).sqrMagnitude > 25f) Add(label, at, fy);
            }

            var so = new SerializedObject(tools);
            var prop = so.FindProperty("destinations");
            prop.arraySize = list.Count;
            for (int i = 0; i < list.Count; i++)
            {
                var e = prop.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("label").stringValue = list[i].label;
                e.FindPropertyRelative("position").vector3Value = list[i].position;
                e.FindPropertyRelative("yaw").floatValue = list[i].yaw;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            report.Add($"{list.Count} teleports");
        }

        /// <summary>
        /// A teleport that lands next to a creature drops you into its jaws before you can see it. Move such a spot
        /// 12 m away from the creature (on ground, out of water), facing it, so the fight starts in view.
        /// </summary>
        static Vector3 AwayFromCreatures(Vector3 spot, ref float yaw)
        {
            foreach (var c in Object.FindObjectsByType<Subject22.Combat.Creature>(FindObjectsSortMode.None))
            {
                var away = spot - c.transform.position; away.y = 0f;
                if (away.magnitude >= 10f || Mathf.Abs(spot.y - c.transform.position.y) > 8f) continue;
                var dir = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right;
                // Try straight away from it first, then round it.
                foreach (float turn in new[] { 0f, 40f, -40f, 80f, -80f, 120f, -120f, 180f })
                {
                    var d = Quaternion.Euler(0f, turn, 0f) * dir;
                    var probe = c.transform.position + d * 12f;   // inside every animal's notice range, so it comes for you
                    if (!GroundNear(new Vector3(probe.x, spot.y, probe.z), 12f, 24f, null, out var g)) continue;
                    if (Mathf.Abs(g.y - spot.y) > 6f || WaterVolume.TryGetSurface(g + Vector3.up * 0.4f, out _)) continue;
                    if (Physics.CheckCapsule(g + Vector3.up * 0.45f, g + Vector3.up * 1.45f, 0.3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                    yaw = Quaternion.LookRotation(-d).eulerAngles.y;
                    return g;
                }
            }
            return spot;
        }

        /// <summary>Ground at the foot of a climb wall, facing its first ledge.</summary>
        static Vector3? ClimbWallFoot(string wallName, out float yaw)
        {
            yaw = 0f;
            var wall = Find(wallName);
            var ledges = wall != null ? FindUnder(wall, "Ledges") : null;
            if (ledges == null || ledges.childCount == 0) return null;
            var first = ledges.GetChild(0);
            var f = first.forward; f.y = 0f; f.Normalize();
            yaw = Quaternion.LookRotation(-f).eulerAngles.y;
            return Ground(first.position + f * 1.3f, 0.5f, 6f);
        }

        // ------------------------------------------------------------------ helpers

        enum Placeholder { Tool, Box }

        static GameObject ColliderTarget(Transform marker, Placeholder kind)
        {
            if (marker.GetComponentInChildren<Collider>() is Collider existing && existing != null && !existing.isTrigger)
                return marker.gameObject;

            var r = marker.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                // The marker holds a model (the bow): give it a collider around the model.
                var b = r.bounds;
                var holder = new GameObject("PickupCollider");
                holder.transform.SetParent(marker, false);
                holder.transform.position = b.center;
                var bc = holder.AddComponent<BoxCollider>();
                bc.size = Vector3.Max(b.size, Vector3.one * 0.25f);
                return marker.gameObject;
            }

            // No model yet: a grey-box stand-in on the ground so it can be seen and picked up.
            var old = marker.Find("Placeholder");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Placeholder";
            go.transform.SetParent(marker, false);
            Vector3 size = kind == Placeholder.Tool ? new Vector3(0.9f, 0.08f, 0.15f) : new Vector3(0.5f, 0.35f, 0.4f);
            go.transform.localScale = size;
            go.transform.rotation = Quaternion.Euler(0f, marker.name.Length * 37f % 180f, 0f);
            Vector3 ground = Ground(marker.position, 1.0f, 4f);
            go.transform.position = ground + Vector3.up * (size.y * 0.5f);
            go.GetComponent<Renderer>().sharedMaterial = kind == Placeholder.Tool
                ? WorldAssets.Get("M_Placeholder_Tool", new Color(0.55f, 0.5f, 0.42f), 0.35f, 0.6f)
                : WorldAssets.Get("M_Placeholder_Box", new Color(0.42f, 0.36f, 0.26f), 0.1f);
            return marker.gameObject;
        }

        internal static Vector3 Ground(Vector3 p, float above, float depth)
            => GroundProbe.Floor(p, above, depth, null, out var hit) ? hit.point : p;

        static Bounds Bounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // Unity's fake-null components don't work with ??, so look up and add explicitly.
        internal static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        internal static ItemDefinition Item(string name) => AssetDatabase.LoadAssetAtPath<ItemDefinition>(ItemFolder + name + ".asset");

        internal static Transform Find(string name)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                if (t.name == name) return t;
            return null;
        }

        internal static Transform FindUnder(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
