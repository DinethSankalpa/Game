using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Subject22.World
{
    /// <summary>
    /// Rebuilds the main island: terrain, floating rock underside, water, zone
    /// markers, the starting bunker and the two-path cavern system.
    /// Safe to run more than once - it replaces what it created last time.
    /// </summary>
    public static class WorldBootstrapper
    {
        private const string MenuPath = "Subject 22/Build Main Island World (all steps)";

        [MenuItem(MenuPath, false, 100)]
        public static void BuildFromMenu()
        {
            if (!NotPlaying()) return;
            bool ok = EditorUtility.DisplayDialog(
                "Rebuild whole world",
                "Runs steps 1-5 in one go. On a slow PC use the Build Steps menu instead\n" +
                "and run 1, 2, 3, 4, 5 one at a time (each saves the scene).",
                "Rebuild", "Cancel");
            if (!ok) return;
            BuildMainIsland();
        }

        [MenuItem("Subject 22/Build Steps/1 - Island terrain, underside, water, lighting", false, 1)]
        public static void MenuStep1()
        {
            if (!NotPlaying()) return;
            if (!EditorUtility.DisplayDialog("Step 1",
                "Rebuilds island 1 terrain + rock underside + water.\n" +
                "This clears World_Root, so run steps 2-6 afterwards.", "Run", "Cancel")) return;
            Step1_Island(); Save("Step 1 done");
        }

        [MenuItem("Subject 22/Build Steps/2 - Starting bunker + cave", false, 2)]
        // Step 4 too: it puts the Act II antenna (and other landmarks) inside the bunker and cave zones step 2 rebuilds.
        public static void MenuStep2() { if (!NotPlaying()) return; Step2_BunkerCave(); Step4_Landmarks(); Step5_Props(); Step6_Populate(); Save("Step 2 done (buildings + props + population re-placed)"); }

        [MenuItem("Subject 22/Build Steps/3 - Island 2, bridge, island 3", false, 3)]
        public static void MenuStep3() { if (!NotPlaying()) return; Step3_OuterIslands(); Step4_Landmarks(); Step5_Props(); Step6_Populate(); Save("Step 3 done (buildings + props + population re-placed)"); }

        [MenuItem("Subject 22/Build Steps/4 - Buildings (grey-box landmarks)", false, 4)]
        public static void MenuStep4() { if (!NotPlaying()) return; Step4_Landmarks(); Step5_Props(); Step6_Populate(); Save("Step 4 done (props + population re-placed)"); }

        [MenuItem("Subject 22/Build Steps/5 - Must-use props", false, 5)]
        public static void MenuStep5() { if (!NotPlaying()) return; Step5_Props(); Save("Step 5 done"); }

        [MenuItem("Subject 22/Build Steps/6 - Interiors, street clutter, creatures, bow", false, 6)]
        public static void MenuStep6() { if (!NotPlaying()) return; Step6_Populate(); Save("Step 6 done"); WorldVerifier.VerifyFromMenu(); }

        /// <summary>
        /// False (with a message) in Play mode: a build step run then changes only the play-mode copy of the scene,
        /// can't save, and everything it made disappears when Play mode ends.
        /// </summary>
        public static bool NotPlaying()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) return true;
            EditorUtility.DisplayDialog("Subject 22", "Stop Play mode first.\n\nA build step run during Play only changes the play-mode copy of the scene, and everything it makes is thrown away when Play ends.", "OK");
            return false;
        }

        public static void BuildMainIsland()
        {
            Step1_Island();
            Step2_BunkerCave();
            Step3_OuterIslands();
            Step4_Landmarks();
            Step5_Props();
            Step6_Populate();
            Save("Main island rebuilt");
            WorldVerifier.Run(out _);
        }

        private static void Save(string msg)
        {
            AssetDatabase.SaveAssets();   // terrain data too, so the paint auto-saver doesn't take a rebuild for hand painting
            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[World] " + msg + " - scene saved.");
        }

        private static Transform Island1 => GameObject.Find("World_Root/ISLAND_01_MAIN")?.transform;
        private static Transform Zones => GameObject.Find("World_Root/ISLAND_01_MAIN/Zones")?.transform;
        private static Terrain Terrain1 => GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();

        private static bool Require(Object o, string what)
        {
            if (o != null) return true;
            EditorUtility.DisplayDialog("Subject 22", what + " not found - run step 1 first.", "OK");
            return false;
        }

        // ---- step 1 -------------------------------------------------------
        public static void Step1_Island()
        {
            var oldIsland = GameObject.Find("Cube (1)");
            if (oldIsland != null) Object.DestroyImmediate(oldIsland);

            // Keep the user's island 2 rock cone and the lighting out of the wipe.
            DetachUserCone();
            foreach (var keep in new[] { "Directional Light", "DirectionalLight_Sun", "Global Volume" })
            {
                var k = GameObject.Find(keep);
                if (k != null) k.transform.SetParent(null, true);
            }

            // Dineth's hand painting (trees, fences, grass, flowers, ground paint) is put back on the new terrain.
            var painted1 = TerrainPaintKeeper.Take(Terrain1);

            var oldRoot = GameObject.Find("World_Root");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);

            var worldRoot = new GameObject("World_Root");
            var atmosphere = Child(worldRoot.transform, "LIGHTING_AND_ATMOSPHERE");
            var island1 = Child(worldRoot.transform, "ISLAND_01_MAIN");
            Child(worldRoot.transform, "ISLAND_02_LIGHTHOUSE");
            Child(worldRoot.transform, "ISLAND_03_DISTANT");
            Child(worldRoot.transform, "GLOBAL_TRIGGERS_AND_HAZARDS");

            Adopt(atmosphere, "Directional Light");
            Adopt(atmosphere, "DirectionalLight_Sun");
            Adopt(atmosphere, "Global Volume");

            var zones = Child(island1, "Zones");
            var t1 = Island01Builder.Build(island1);
            if (painted1 != null) UnityEngine.Debug.Log("[World] Island 1: " + TerrainPaintKeeper.Restore(t1, painted1));
            Island01Builder.BuildWater(island1);
            BuildZoneMarkers(zones);
            PlacePlayerCapsule();
            ApplyNoonLighting();
            SkyBuilder.Build(atmosphere);   // skybox, haze, cloud sea, clouds, distant peaks
            // Write the terrain data to disk now: an asset refresh would otherwise reload the
            // empty heightmap the asset was created with.
            AssetDatabase.SaveAssets();
        }

        // ---- step 2 -------------------------------------------------------
        public static void Step2_BunkerCave()
        {
            var zones = Zones;
            if (!Require(zones, "World_Root/ISLAND_01_MAIN/Zones")) return;
            foreach (var n in new[] { "Zone01_StartingBunker", "Zone04_CavernSystem" })
            {
                var old = zones.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            BunkerBuilder.Build(zones);
            CaveBuilder.Build(zones);
        }

        // ---- step 3 -------------------------------------------------------
        public static void Step3_OuterIslands()
        {
            var island2 = GameObject.Find("World_Root/ISLAND_02_LIGHTHOUSE")?.transform;
            var island3 = GameObject.Find("World_Root/ISLAND_03_DISTANT")?.transform;
            var t1 = Terrain1;
            if (!Require(island2, "ISLAND_02_LIGHTHOUSE") || !Require(t1, "Terrain_Island01")) return;

            // Island 2's hand painting (if it is marked hand-painted) is put back on the rebuilt terrain.
            var old2 = island2.Find("Terrain_Island02");
            var painted2 = Island2Vegetation.Locked && old2 != null ? TerrainPaintKeeper.Take(old2.GetComponent<Terrain>()) : null;

            DetachUserCone();
            ClearChildren(island2);
            bool keep3 = OuterIslandsBuilder.Island3Locked;   // hand-edited: Subject 22 > Island 3 > Lock
            if (!keep3) ClearChildren(island3);

            OuterIslandsBuilder.BuildIsland2(island2);
            if (painted2 != null)
                UnityEngine.Debug.Log("[World] Island 2: " + TerrainPaintKeeper.Restore(island2.Find("Terrain_Island02").GetComponent<Terrain>(), painted2));
            OuterIslandsBuilder.BuildBridge(island2, t1, island2.Find("Terrain_Island02").GetComponent<Terrain>());
            if (keep3) UnityEngine.Debug.Log("[World] Island 3 is locked (hand-edited): left as it is");
            else OuterIslandsBuilder.BuildIsland3(island3);
        }

        // ---- step 4 -------------------------------------------------------
        public static void Step4_Landmarks()
        {
            var zones = Zones;
            var t1 = Terrain1;
            if (!Require(zones, "Zones") || !Require(t1, "Terrain_Island01")) return;
            var old = zones.Find("Landmarks_Greybox");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            LandmarksBuilder.Build(zones, t1);
        }

        // ---- step 5 -------------------------------------------------------
        public static void Step5_Props()
        {
            MustUsePropsPlacer.PlaceAll();
        }

        // ---- step 6 -------------------------------------------------------
        public static void Step6_Populate()
        {
            PopulateBuilder.Build();
            WaterRefit.Refit();         // lake water follows hand-sculpted banks (no dry gaps)
            UnityEngine.Debug.Log(CampfireBuilder.Build());     // real campfires (rock shelter lit, woods camp put out)
            UnityEngine.Debug.Log(BunkerDressing.Build());      // Flooded Grounds furniture, bulbs and glowsticks in both bunkers
            UnityEngine.Debug.Log(WaterfallDressing.Build());   // real waterfall texture and plunge-pool boulders
            RadPondBuilder.Build();    // radioactive pond FX, extra radioactive pools, radiation zones
            UnityEngine.Debug.Log(LandmarksBuilder.FitClockBuilding());  // the Act I clock on the upper floor (not the roof)
            UnityEngine.Debug.Log(LighthouseBuilder.Gallery());  // lighthouse markers onto the real gallery deck (before the rope and camp)
            PlayableBuilder.Build();   // step 8: player, ladders, hatches, water, pickups
            UnityEngine.Debug.Log(Island2Vegetation.Build());  // island 1's painted trees, fences, grass and flowers copied onto island 2
            UnityEngine.Debug.Log(BodiesBuilder.Build());       // the dead (GDD) and the generator models
            UnityEngine.Debug.Log(LighthouseBuilder.Build());   // Act VII: fence panels, padlock on the gate, fire pit, wood and scrap, the helicopter
            UnityEngine.Debug.Log(PropsBuilder.Build());        // real models for cans, binoculars, hook, torch, bags; rats; paddles; sleeping bags
            UnityEngine.Debug.Log(LootPlacement.Build());       // loot in the abandoned buildings: out of walls, off roofs, on the floor
            UnityEngine.Debug.Log(AudioBuilder.Build());       // recorded sounds: bank, ambience, player sounds
        }

        // ---- helpers ------------------------------------------------------
        private static void DetachUserCone()
        {
            var cone = GameObject.Find("Underside_FloatingRockMesh_02");
            if (cone == null) cone = GameObject.Find("Cube (2)");
            if (cone != null) cone.transform.SetParent(null, true);
        }

        private static void ClearChildren(Transform t)
        {
            if (t == null) return;
            for (int i = t.childCount - 1; i >= 0; i--) Object.DestroyImmediate(t.GetChild(i).gameObject);
        }

        private static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void ApplyNoonLighting()
        {
            var sun = GameObject.Find("Directional Light");
            if (sun != null)
            {
                sun.name = "DirectionalLight_Sun";
                sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
                var l = sun.GetComponent<Light>();
                if (l != null) { l.color = new Color(1f, 0.96f, 0.86f); l.intensity = 2.2f; l.shadows = LightShadows.Soft; }
            }
            // Fog / sky: see SkyBuilder.
        }

        private static void Adopt(Transform parent, string objectName)
        {
            var go = GameObject.Find(objectName);
            if (go != null) go.transform.SetParent(parent, false);
        }

        private static void BuildZoneMarkers(Transform zonesRoot)
        {
            AddZone(zonesRoot, "Zone_CliffEdge_ActI_Reveal", WorldLayout.CliffEdge, Subject22.UI.AreaDiscovery.CliffLookoutRadius, "Act I",
                "West rim. First look into the cloud sea.");
            AddZone(zonesRoot, "Zone02_AbandonedTown", WorldLayout.TownCenter, 55f, "Act I",
                "Ruined street block, playground, clock building.");
            AddZone(zonesRoot, "Zone03_Woods_Camp_RadPond", WorldLayout.WoodsCenter, 70f, "Acts II-III",
                "Dense woods, abandoned camp at (-105,25), radioactive pond at (-70,92).");
            AddZone(zonesRoot, "Zone05_GreatLake_RockShelter", WorldLayout.GreatLakeCenter, 58f, "Acts IV-V",
                "Lake crossing (~110 m), crocodile kill zone, rock shelter campsite.");
            AddZone(zonesRoot, "Zone06_MassiveMountain_Church_Waterfall", WorldLayout.SummitCenter, 78f, "Acts IV-VI",
                "Summit 120 m: church, church bunker (campsite 3), ledge pond, 115 m waterfall.");
            AddZone(zonesRoot, "Zone07_UnexploredHousing", WorldLayout.HousingAreaCenter, 45f, "Act VII",
                "Collapsed houses on the south-east shelf. Glass Box prop.");
            AddZone(zonesRoot, "Zone_Bridge_Anchor_ActVI", WorldLayout.BridgeAnchor, 18f, "Act VI-VII",
                "East rim - organizer bridge spans from here to island 2.");

            AddSubMarker(zonesRoot, "Camp_ActII", WorldLayout.CampCenter, 14f, "Act II",
                "Abandoned survivor camp / white wolf.");
            AddSubMarker(zonesRoot, "RockShelter_Campsite2", WorldLayout.RockShelter, 10f, "Acts IV-V",
                "Dry overhang outside the cave exit - campsite #2.");
            AddSubMarker(zonesRoot, "Waterfall_Lower_Lake_Trinket", WorldLayout.LowerLakeCenter, 16f, "Act IV",
                "Stamina Trinket at the lake bed (Y = 2).");
        }

        private static void AddZone(Transform parent, string name, Vector3 pos, float radius, string act, string notes)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var marker = go.AddComponent<ZoneMarker>();
            marker.act = act;
            marker.radius = radius;
            marker.notes = notes;
            marker.color = new Color(1f, 0.62f, 0.2f, 0.9f);
        }

        private static void AddSubMarker(Transform parent, string name, Vector3 pos, float radius, string act, string notes)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var marker = go.AddComponent<ZoneMarker>();
            marker.act = act;
            marker.radius = radius;
            marker.notes = notes;
            marker.color = new Color(0.35f, 0.85f, 1f, 0.9f);
        }

        private static void PlacePlayerCapsule()
        {
            var human = GameObject.Find("human");
            if (human == null) return;
            human.transform.position = new Vector3(-183.5f, WorldLayout.BunkerFloorY, -183.5f);
            human.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        }
    }
}
