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
        private const string MenuPath = "Subject 22/Build Main Island World";

        [MenuItem(MenuPath)]
        public static void BuildFromMenu()
        {
            bool ok = EditorUtility.DisplayDialog(
                "Rebuild Main Island",
                "This replaces the current main-island terrain (Cube (1) and its children),\n" +
                "the World_Root hierarchy, the bunker and the cave system.\n\n" +
                "Island 2 and any assets outside those objects are left alone.",
                "Rebuild", "Cancel");
            if (!ok) return;
            BuildMainIsland();
        }

        public static void BuildMainIsland()
        {
            var scene = SceneManager.GetActiveScene();

            // ---- remove the previous island ------------------------------
            var oldIsland = GameObject.Find("Cube (1)");
            if (oldIsland != null) Object.DestroyImmediate(oldIsland);

            // Keep the user's hand-made island 2 rock chunk out of the rebuild.
            var userCone = GameObject.Find("Underside_FloatingRockMesh_02");
            if (userCone == null) userCone = GameObject.Find("Cube (2)");
            if (userCone != null) userCone.transform.SetParent(null, true);
            foreach (var keep in new[] { "Directional Light", "DirectionalLight_Sun", "Global Volume" })
            {
                var k = GameObject.Find(keep);
                if (k != null) k.transform.SetParent(null, true);
            }

            var oldRoot = GameObject.Find("World_Root");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);

            // ---- hierarchy ------------------------------------------------
            var worldRoot = new GameObject("World_Root");

            var atmosphere = new GameObject("LIGHTING_AND_ATMOSPHERE").transform;
            atmosphere.SetParent(worldRoot.transform, false);

            var island1 = new GameObject("ISLAND_01_MAIN").transform;
            island1.SetParent(worldRoot.transform, false);

            var island2 = new GameObject("ISLAND_02_LIGHTHOUSE").transform;
            island2.SetParent(worldRoot.transform, false);

            var island3 = new GameObject("ISLAND_03_DISTANT").transform;
            island3.SetParent(worldRoot.transform, false);

            var triggers = new GameObject("GLOBAL_TRIGGERS_AND_HAZARDS").transform;
            triggers.SetParent(worldRoot.transform, false);

            // Adopt the lighting objects that already exist in the scene.
            Adopt(atmosphere, "Directional Light");
            Adopt(atmosphere, "DirectionalLight_Sun");
            Adopt(atmosphere, "Global Volume");

            // Island 2 is not rebuilt here; park the existing one under its root so
            // the hierarchy stays readable.

            // ---- build ----------------------------------------------------
            var zones = new GameObject("Zones").transform;
            zones.SetParent(island1, false);

            Island01Builder.Build(island1);
            Island01Builder.BuildWater(island1);
            BunkerBuilder.Build(zones);
            CaveBuilder.Build(zones);

            BuildZoneMarkers(zones);

            BuildCloudSea(atmosphere);
            PlacePlayerCapsule();

            OuterIslandsBuilder.BuildIsland2(island2);
            OuterIslandsBuilder.BuildBridge(island2,
                island1.Find("Terrain_Island01").GetComponent<Terrain>(),
                island2.Find("Terrain_Island02").GetComponent<Terrain>());
            OuterIslandsBuilder.BuildIsland3(island3);
            LandmarksBuilder.Build(zones, island1.Find("Terrain_Island01").GetComponent<Terrain>());
            MustUsePropsPlacer.PlaceAll();
            ApplyNoonLighting();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[World] Main island rebuilt. Terrain 600x600 m, bunker at (-180,12,-180), cave at (-30,14,110).");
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
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0022f;
            RenderSettings.fogColor = new Color(0.78f, 0.82f, 0.83f);
        }

        private static void Adopt(Transform parent, string objectName)
        {
            var go = GameObject.Find(objectName);
            if (go != null) go.transform.SetParent(parent, false);
        }

        private static void BuildZoneMarkers(Transform zonesRoot)
        {
            AddZone(zonesRoot, "Zone_CliffEdge_ActI_Reveal", WorldLayout.CliffEdge, 30f, "Act I",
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

        private static void BuildCloudSea(Transform parent)
        {
            var existing = GameObject.Find("CloudSea_Plane");
            if (existing != null) Object.DestroyImmediate(existing);

            var mat = WorldAssets.GetTransparent("M_CloudSea", new Color(0.86f, 0.89f, 0.92f, 0.55f), 0.2f);
            var go = WorldAssets.Box(parent, "CloudSea_Plane",
                new Vector3(300f, WorldLayout.CloudSeaY, 100f),
                new Vector3(4000f, 1f, 4000f), mat, false);
            go.transform.position = new Vector3(300f, WorldLayout.CloudSeaY, 100f);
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
