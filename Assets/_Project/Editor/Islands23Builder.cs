using System.Collections.Generic;
using Subject22.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Kind = Subject22.EditorTools.Island1BlockoutGenerator.Kind;
using LandInfo = Subject22.EditorTools.Island1BlockoutGenerator.LandInfo;

namespace Subject22.EditorTools
{
    /// <summary>
    /// Builds Islands 2 and 3 from MAP_LAYOUT.md:
    /// Island 2 - the church islet joined to Island 1 by the organizer bridge (with the Act IV gap),
    ///            the maintenance ledge and depot under it, and church-area placeholders.
    /// Island 3 - the far, unreachable lighthouse island with ruined buildings, about 1 km away at
    ///            a 60° bearing from the watchtower. Scenery only: no colliders.
    /// </summary>
    static class Islands23Builder
    {
        const string Island2Root = "Island2_Church";
        const string Island3Root = "Island3_Lighthouse";
        const string BridgeHeadMarker = "BO_Bridge Head (to Island 2)";
        const string WatchtowerMarker = "BO_Watchtower (Campsite 4, Morse rail)";
        const string GeneratedTerrainPath = "Assets/_Project/Islands/Island2_Terrain.asset";

        const float LighthouseBearing = 60f;   // degrees clockwise from world +Z, seen from the watchtower
        const float LighthouseDistance = 1000f; // metres (GDD: about 1 km of open sky)
        const float BridgeGapLength = 5f;       // missing deck in Act IV; too wide to sprint-jump

        // =====================================================================================
        // Island 2
        // =====================================================================================

        [MenuItem("Subject 22/Build Island 2 (Church Islet + Bridge)", priority = 22)]
        static void BuildIsland2()
        {
            if (!ConfirmReplace(Island2Root)) return;
            var terrains = SortedTerrains();
            if (terrains.Count == 0) { EditorUtility.DisplayDialog("No terrain", "Open the scene with the Island 1 terrain first.", "OK"); return; }
            Terrain island1 = terrains[0];
            Terrain existing2 = terrains.Count > 1 ? terrains[1] : null;
            var land1 = LandInfo.Measure(island1);

            Vector3 bridgeHead = FindMarker(BridgeHeadMarker, out bool hasMarker);
            if (!hasMarker)
            {
                Vector3 east = existing2 != null ? Flat(TerrainCentre(existing2) - land1.Centre).normalized : Vector3.right;
                bridgeHead = land1.Centre + east * land1.Radius;
                bridgeHead.y = island1.SampleHeight(bridgeHead) + island1.transform.position.y;
            }

            Terrain island2;
            bool generated = false;
            if (existing2 != null)
            {
                int choice = EditorUtility.DisplayDialogComplex("Island 2",
                    $"There's already a second terrain ('{existing2.name}' under '{RootName(existing2)}').\n\n" +
                    "Use it as the church islet (it won't be moved or reshaped), or generate a new islet next to the bridge head and hide the old one?",
                    "Use existing terrain", "Cancel", "Generate new islet");
                if (choice == 1) return;
                if (choice == 2)
                {
                    Undo.RecordObject(existing2.transform.root.gameObject, "Hide old Island 2");
                    existing2.transform.root.gameObject.SetActive(false);
                    island2 = GenerateIslandTerrain(island1, land1, bridgeHead);
                    generated = true;
                }
                else island2 = existing2;
            }
            else
            {
                island2 = GenerateIslandTerrain(island1, land1, bridgeHead);
                generated = true;
            }

            var land2 = LandInfo.Measure(island2);
            var root = new GameObject(Island2Root);
            Undo.RegisterCreatedObjectUndo(root, "Build Island 2");
            if (generated)
            {
                Undo.SetTransformParent(island2.transform, root.transform, "Parent Island 2 terrain");
                float edge = land2.Radius / 0.85f; // LandInfo pulls its radius in by 15%
                var rock = IslandMeshUtil.RockUnderside("Island2_Underside", edge, edge * 1.3f, 2202, false);
                Vector3 top = land2.Centre;
                top.y = island2.transform.position.y + island2.terrainData.size.y * 0.5f - 0.3f;
                IslandMeshUtil.MeshObject("Underside Rock", root.transform, rock, RockMat(), top, true);
            }

            // Where the bridge lands on Island 2: the closest land to the Island 1 bridge head.
            Vector3 landing = NearestLand(island2, land2, bridgeHead);
            Vector3 dir = Flat(landing - bridgeHead).normalized;
            Vector3 side = Vector3.Cross(dir, Vector3.up); // 90° to the left of the bridge direction
            landing += dir * 3f;
            landing.y = Height(island2, landing);
            Quaternion facing = Quaternion.LookRotation(dir);

            BuildBridge(root.transform, bridgeHead, landing, dir, side);

            // ---- Church islet placeholders (GDD Zones 6 and 8, MAP_LAYOUT.md Island 2) ----
            var zones = new GameObject("Blockout");
            zones.transform.SetParent(root.transform, false);
            Vector3 c = land2.Centre; float r = land2.Radius;
            Vector3 toIsland3 = BearingDirection(LighthouseBearing);

            void Zone(string name, Vector3 pos, Vector3 size, Kind kind) =>
                Island1BlockoutGenerator.CreatePlaceholder(zones.transform, name, OnLand(island2, land2, pos), size, kind, facing);

            Zone("Church Stairs (2 short flights)", landing + dir * 6f, new Vector3(4f, 2f, 6f), Kind.Story);
            Zone("Stamina Trinket (stair service recess)", landing + dir * 6f + side * 3f, new Vector3(0.6f, 0.6f, 0.6f), Kind.Loot);
            Zone("ENEMY Mutated Eagles x2 (church stairs)", landing + dir * 11f - side * 2f, new Vector3(1f, 1f, 1f), Kind.Enemy);
            Zone("Counterweight Puzzle", landing + dir * 15f - side * 6f, new Vector3(2f, 3f, 2f), Kind.Story);
            Zone("Church", c + dir * r * 0.2f, new Vector3(12f, 12f, 20f), Kind.Building);
            Zone("Church Bunker Hatch (Campsite 3, fast travel)", c + dir * r * 0.1f + side * r * 0.4f, new Vector3(2f, 0.4f, 2f), Kind.Camp);
            Zone("Solar Generator + Cable Connector", c + dir * r * 0.18f + side * r * 0.5f, new Vector3(1.5f, 1.5f, 1f), Kind.Story);
            Zone("Graveyard", c - dir * r * 0.2f + side * r * 0.45f, new Vector3(12f, 0.2f, 10f), Kind.Area);
            Zone("Church Lookout (sees Island 3)", c + toIsland3 * r * 0.8f, new Vector3(3f, 0.3f, 3f), Kind.Story);
            Zone("Rope Anchor (Act VI rappel)", landing + side * 6f, new Vector3(0.5f, 1f, 0.5f), Kind.Story);
            Zone("Service Steps down (Act VI)", landing + side * 9f + dir * 2f, new Vector3(2f, 1f, 4f), Kind.Story);

            BuildLedgeAndDepot(root.transform, landing, dir, side, facing);

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            SceneView.lastActiveSceneView?.FrameSelected();
            Debug.Log($"Subject 22: built Island 2 on '{island2.name}'{(generated ? " (new terrain)" : "")}. " +
                      $"Bridge is {Vector3.Distance(bridgeHead, landing):0} m long with a {BridgeGapLength} m gap for Act IV.");
        }

        static void BuildBridge(Transform parent, Vector3 from, Vector3 to, Vector3 dir, Vector3 side)
        {
            var bridge = new GameObject("Bridge (organizer prop placeholder)").transform;
            bridge.SetParent(parent, false);
            var wood = IslandMeshUtil.Mat("Bridge_Wood", new Color(0.45f, 0.32f, 0.2f));
            var iron = IslandMeshUtil.Mat("Bridge_Iron", new Color(0.25f, 0.25f, 0.27f));

            Vector3 start = from + dir * 1f + Vector3.up * 0.3f;
            Vector3 end = to - dir * 1f + Vector3.up * 0.3f;
            Vector3 span = end - start;
            float length = span.magnitude;
            Quaternion along = Quaternion.LookRotation(span.normalized);
            const float width = 3f;

            int planks = Mathf.Max(2, Mathf.FloorToInt(length / 1f));
            float gapCentre = length * 0.5f;
            for (int i = 0; i < planks; i++)
            {
                float d = (i + 0.5f) * length / planks;
                if (Mathf.Abs(d - gapCentre) < BridgeGapLength * 0.5f) continue; // Act IV: missing section
                IslandMeshUtil.Box($"Plank {i + 1}", bridge, start + span.normalized * d, along, new Vector3(width, 0.15f, length / planks * 0.92f), wood);
            }

            // Side beams carry on across the gap so it reads as missing boards, not a broken bridge.
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 offset = side * (width * 0.5f + 0.1f) * s;
                IslandMeshUtil.Box(s < 0 ? "Beam Right" : "Beam Left", bridge, start + span * 0.5f + offset - Vector3.up * 0.15f, along,
                                   new Vector3(0.2f, 0.3f, length), iron, collider: false);
                IslandMeshUtil.Box(s < 0 ? "Handrail Right" : "Handrail Left", bridge, start + span * 0.5f + offset + Vector3.up * 1f, along,
                                   new Vector3(0.08f, 0.08f, length), iron);
                for (float d = 0f; d <= length; d += 3f)
                    IslandMeshUtil.Box("Post", bridge, start + span.normalized * d + offset + Vector3.up * 0.5f, along, new Vector3(0.1f, 1f, 0.1f), iron, collider: false);
                // Support pillars at each end, hanging down under the islands' edges.
                IslandMeshUtil.Box("Support", bridge, start + offset - Vector3.up * 12f, Quaternion.identity, new Vector3(0.5f, 24f, 0.5f), iron, collider: false);
                IslandMeshUtil.Box("Support", bridge, end + offset - Vector3.up * 12f, Quaternion.identity, new Vector3(0.5f, 24f, 0.5f), iron, collider: false);
            }

            var gapMarker = Island1BlockoutGenerator.CreatePlaceholder(bridge, "Missing Deck (Act IV: 6 Wood + 2 Tape)",
                start + span.normalized * gapCentre - Vector3.up * 0.1f, new Vector3(width, 0.05f, BridgeGapLength), Kind.Story, along);
            Object.DestroyImmediate(gapMarker.GetComponentInChildren<Collider>());
        }

        static void BuildLedgeAndDepot(Transform parent, Vector3 landing, Vector3 dir, Vector3 side, Quaternion facing)
        {
            var group = new GameObject("Under the Bridge (Act VI)").transform;
            group.SetParent(parent, false);
            var iron = IslandMeshUtil.Mat("Bridge_Iron", new Color(0.25f, 0.25f, 0.27f));

            // Maintenance ledge: runs back under the deck, then along Island 2's cliff to the depot.
            Vector3 ledgeY = Vector3.up * -2.8f;
            Vector3 underBridge = landing - dir * 14f + ledgeY;
            Vector3 cliffFoot = landing - dir * 2f + ledgeY;
            Vector3 depotDoor = landing - dir * 2f + side * 12f + Vector3.up * -6f;
            Segment(group, "Maintenance Ledge (under deck)", underBridge, cliffFoot, 1.2f, iron);
            Segment(group, "Maintenance Ledge (along cliff)", cliffFoot, depotDoor, 1.2f, iron);

            Island1BlockoutGenerator.CreatePlaceholder(group, "Depot (beacon, binoculars, supply crate)",
                depotDoor + side * 4.5f + Vector3.down * 0.1f, new Vector3(8f, 4f, 6f), Kind.Building, facing);
            Island1BlockoutGenerator.CreatePlaceholder(group, "Depot Gate (Crowbar)", depotDoor + side * 0.6f, new Vector3(3f, 3f, 0.3f), Kind.Story,
                Quaternion.LookRotation(side));
            Island1BlockoutGenerator.CreatePlaceholder(group, "Rad-Shield Trinket (depot alcove)", depotDoor + side * 7.5f + dir * 2f, new Vector3(0.6f, 0.6f, 0.6f), Kind.Loot, facing);
            Island1BlockoutGenerator.CreatePlaceholder(group, "Grappling Hook (mid-cliff)", landing + side * 6f + Vector3.up * -3.5f, new Vector3(0.6f, 0.4f, 0.6f), Kind.Loot, facing);
            Island1BlockoutGenerator.CreatePlaceholder(group, "ENEMY Bridge Eagle (Act VI, level 7)", underBridge + Vector3.up * 1f, new Vector3(1f, 1f, 1f), Kind.Enemy, facing);
        }

        static void Segment(Transform parent, string name, Vector3 a, Vector3 b, float width, Material mat)
        {
            Vector3 d = b - a;
            if (d.sqrMagnitude < 0.01f) return;
            IslandMeshUtil.Box(name, parent, (a + b) * 0.5f, Quaternion.LookRotation(d.normalized), new Vector3(width, 0.2f, d.magnitude), mat);
        }

        /// <summary>A round islet with a church terrace, cut out with terrain holes, beyond the bridge head.</summary>
        static Terrain GenerateIslandTerrain(Terrain island1, LandInfo land1, Vector3 bridgeHead)
        {
            const int res = 257;
            const float size = 150f, height = 40f, plateau = 0.5f;
            const float edgeR = 0.46f, gap = 30f;

            Vector3 dir = Flat(bridgeHead - land1.Centre).normalized;
            if (dir.sqrMagnitude < 0.5f) dir = Vector3.right;
            Vector3 centre = bridgeHead + dir * (gap + edgeR * size);

            var data = new TerrainData { heightmapResolution = res };
            data.size = new Vector3(size, height, size);
            var heights = new float[res, res];
            var solid = new bool[res - 1, res - 1];
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                Vector3 offset = new Vector3((x / (res - 1f) - 0.5f) * size, 0f, (z / (res - 1f) - 0.5f) * size);
                float r = offset.magnitude / size;
                float h = plateau + (Mathf.PerlinNoise(x * 0.05f, z * 0.05f) - 0.5f) * 0.02f;
                // Church terrace: one level higher on the far side from the bridge (GDD Zone 6).
                float along = Vector3.Dot(offset, dir) / size;
                h += 0.15f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f, 0.12f, along)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.36f, r)));
                // Outside the islet: drop to zero so land measuring sees a clear step (it's under holes anyway).
                heights[z, x] = r > edgeR + 0.03f ? 0f : h;
                if (x < res - 1 && z < res - 1) solid[z, x] = r < edgeR;
            }
            data.SetHeights(0, 0, heights);
            data.SetHoles(0, 0, solid);
            if (island1.terrainData.terrainLayers != null && island1.terrainData.terrainLayers.Length > 0)
                data.terrainLayers = island1.terrainData.terrainLayers;

            IslandMeshUtil.EnsureFolder("Assets/_Project/Islands");
            if (AssetDatabase.LoadAssetAtPath<TerrainData>(GeneratedTerrainPath) != null) AssetDatabase.DeleteAsset(GeneratedTerrainPath);
            AssetDatabase.CreateAsset(data, GeneratedTerrainPath);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Island 2 Terrain";
            Undo.RegisterCreatedObjectUndo(go, "Generate Island 2 terrain");
            go.transform.position = centre - new Vector3(size * 0.5f, height * plateau - 0.5f, size * 0.5f); // centre already carries the bridge head height
            var terrain = go.GetComponent<Terrain>();
            terrain.materialTemplate = island1.materialTemplate;
            return terrain;
        }

        // =====================================================================================
        // Island 3
        // =====================================================================================

        [MenuItem("Subject 22/Build Island 3 (Far Lighthouse)", priority = 23)]
        static void BuildIsland3()
        {
            if (!ConfirmReplace(Island3Root)) return;
            var terrains = SortedTerrains();
            if (terrains.Count == 0) { EditorUtility.DisplayDialog("No terrain", "Open the scene with the Island 1 terrain first.", "OK"); return; }

            Vector3 tower = FindMarker(WatchtowerMarker, out bool hasTower);
            if (!hasTower) tower = LandInfo.Measure(terrains[0]).Centre;

            Vector3 dir = BearingDirection(LighthouseBearing);
            const float radius = 120f;
            Vector3 centre = tower + dir * LighthouseDistance + Vector3.up * 15f;

            var root = new GameObject(Island3Root);
            Undo.RegisterCreatedObjectUndo(root, "Build Island 3");
            root.transform.position = centre;

            var grass = IslandMeshUtil.Mat("Island3_Grass", new Color(0.33f, 0.4f, 0.24f));
            var ruin = IslandMeshUtil.Mat("Island3_Ruins", new Color(0.36f, 0.34f, 0.32f));
            var ruinDark = IslandMeshUtil.Mat("Island3_RuinsDark", new Color(0.24f, 0.23f, 0.22f));
            var white = IslandMeshUtil.Mat("Lighthouse_White", new Color(0.85f, 0.85f, 0.82f));
            var red = IslandMeshUtil.Mat("Lighthouse_Red", new Color(0.6f, 0.12f, 0.1f));
            var glass = IslandMeshUtil.Mat("Lighthouse_Glass", new Color(1f, 0.95f, 0.75f), emission: new Color(4f, 3.6f, 2.4f));

            // Land: flat grassy top on a rocky underside. Scenery only, so no colliders.
            var rock = IslandMeshUtil.RockUnderside("Island3_Underside", radius, radius * 1.5f, 3303, false);
            IslandMeshUtil.MeshObject("Underside Rock", root.transform, rock, RockMat(), centre, false);
            IslandMeshUtil.Cylinder("Grass Top", root.transform, centre - Vector3.up * 1f, radius * 0.99f, 1.2f, grass);

            // Lighthouse near the edge that faces Island 1.
            Vector3 lhBase = centre - dir * radius * 0.72f;
            var lh = new GameObject("Signalman's Lighthouse").transform;
            lh.SetParent(root.transform, false);
            lh.position = lhBase;
            IslandMeshUtil.Cylinder("Tower", lh, lhBase, 4f, 32f, white);
            IslandMeshUtil.Cylinder("Red Band", lh, lhBase + Vector3.up * 12f, 4.08f, 4f, red);
            IslandMeshUtil.Cylinder("Red Band", lh, lhBase + Vector3.up * 24f, 4.08f, 4f, red);
            IslandMeshUtil.Cylinder("Gallery", lh, lhBase + Vector3.up * 32f, 6f, 0.6f, ruinDark);
            IslandMeshUtil.Cylinder("Gallery Rail", lh, lhBase + Vector3.up * 32.6f, 6.05f, 1.1f, ruinDark);
            IslandMeshUtil.Cylinder("Lamp Room", lh, lhBase + Vector3.up * 32.6f, 3f, 4f, glass);
            IslandMeshUtil.Cylinder("Roof", lh, lhBase + Vector3.up * 36.6f, 3.5f, 1.6f, red);

            var gallery = new GameObject("Gallery (signal point)").transform;
            gallery.SetParent(lh, false);
            gallery.position = lhBase + Vector3.up * 34.6f;
            var lightGo = new GameObject("Lamp Light");
            lightGo.transform.SetParent(gallery, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.92f, 0.7f);
            light.range = 220f;
            light.intensity = 40f;
            light.shadows = LightShadows.None;
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            glow.name = "Lamp Glow";
            glow.transform.SetParent(gallery, false);
            glow.transform.localScale = Vector3.one * 2.4f;
            glow.GetComponent<Renderer>().sharedMaterial = glass;
            Object.DestroyImmediate(glow.GetComponent<Collider>());

            var lamp = lh.gameObject.AddComponent<LighthouseLamp>();
            var so = new SerializedObject(lamp);
            so.FindProperty("lamp").objectReferenceValue = light;
            so.FindProperty("glow").objectReferenceValue = glow;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Ruined city buildings behind the lighthouse (GDD: ruined silhouettes).
            var ruins = new GameObject("Ruined Buildings").transform;
            ruins.SetParent(root.transform, false);
            var rng = new System.Random(3303);
            float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int placed = 0;
            for (int attempt = 0; attempt < 200 && placed < 16; attempt++)
            {
                Vector2 p = Random2(rng) * radius * 0.78f;
                Vector3 pos = centre + new Vector3(p.x, 0f, p.y);
                if (Vector3.Distance(Flat(pos), Flat(lhBase)) < 28f) continue; // keep the lighthouse clear
                Vector3 size = new Vector3(Rand(10f, 24f), Rand(15f, 55f), Rand(10f, 24f));
                // A lean of a few degrees makes them read as ruins rather than a skyline.
                var rot = Quaternion.Euler(Rand(-6f, 6f), Rand(0f, 360f), Rand(-6f, 6f));
                IslandMeshUtil.Box($"Ruin {placed + 1}", ruins, pos + Vector3.up * (size.y * 0.5f - 1.5f), rot, size, placed % 3 == 0 ? ruinDark : ruin, collider: false);
                placed++;
            }

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            SceneView.lastActiveSceneView?.FrameSelected();

            float bridgeAngle = BridgeBearing(terrains);
            string sightline = !float.IsNaN(bridgeAngle) && Mathf.Abs(Mathf.DeltaAngle(bridgeAngle, LighthouseBearing)) < 20f
                ? " Island 2 is in roughly the same direction, so check the church doesn't block the watchtower's view."
                : "";
            Debug.Log($"Subject 22: built Island 3 {LighthouseDistance:0} m from the watchtower at {LighthouseBearing:0}°. " +
                      "The player camera's far clip is 3000 m, so it's visible from Island 1." + sightline);
        }

        // =====================================================================================
        // Helpers
        // =====================================================================================

        static List<Terrain> SortedTerrains()
        {
            var list = new List<Terrain>(Terrain.activeTerrains);
            list.RemoveAll(t => t == null || t.terrainData == null);
            list.Sort((a, b) => Area(b).CompareTo(Area(a)));
            return list;
            static float Area(Terrain t) => t.terrainData.size.x * t.terrainData.size.z;
        }

        static string RootName(Terrain t) => t.transform.root.name;

        static bool ConfirmReplace(string rootName)
        {
            var old = GameObject.Find(rootName);
            if (old == null) return true;
            if (!EditorUtility.DisplayDialog("Replace?", $"'{rootName}' already exists. Replace it?", "Replace", "Cancel")) return false;
            // Keep a generated Island 2 terrain out of the deletion: it's rebuilt anyway, but an existing one must survive.
            foreach (var t in old.GetComponentsInChildren<Terrain>(true))
                if (AssetDatabase.GetAssetPath(t.terrainData) != GeneratedTerrainPath)
                    Undo.SetTransformParent(t.transform, null, "Keep terrain");
            Undo.DestroyObjectImmediate(old);
            return true;
        }

        static Vector3 FindMarker(string name, out bool found)
        {
            var go = GameObject.Find(name);
            found = go != null;
            return found ? go.transform.position : Vector3.zero;
        }

        static Vector3 TerrainCentre(Terrain t) => t.transform.position + new Vector3(t.terrainData.size.x * 0.5f, 0f, t.terrainData.size.z * 0.5f);

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static Vector3 BearingDirection(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
        }

        static float BridgeBearing(List<Terrain> terrains)
        {
            var head = GameObject.Find(BridgeHeadMarker);
            if (head == null || terrains.Count == 0) return float.NaN;
            Vector3 d = Flat(head.transform.position - LandInfo.Measure(terrains[0]).Centre);
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        static Vector2 Random2(System.Random rng)
        {
            double a = rng.NextDouble() * System.Math.PI * 2.0, r = System.Math.Sqrt(rng.NextDouble());
            return new Vector2((float)(System.Math.Cos(a) * r), (float)(System.Math.Sin(a) * r));
        }

        static float Height(Terrain t, Vector3 p) => t.SampleHeight(p) + t.transform.position.y;

        static bool IsLand(Terrain t, LandInfo land, Vector3 p)
        {
            var data = t.terrainData;
            float u = (p.x - t.transform.position.x) / data.size.x, v = (p.z - t.transform.position.z) / data.size.z;
            if (u < 0f || u > 1f || v < 0f || v > 1f) return false;
            return !Island1BlockoutGenerator.IsHole(data, u, v) && data.GetInterpolatedHeight(u, v) > land.LandHeightThreshold;
        }

        /// <summary>The land point on the terrain closest to <paramref name="target"/> (sampled on a grid).</summary>
        static Vector3 NearestLand(Terrain t, LandInfo land, Vector3 target)
        {
            var data = t.terrainData;
            const int n = 128;
            Vector3 best = land.Centre; float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                var p = t.transform.position + new Vector3((i + 0.5f) / n * data.size.x, 0f, (j + 0.5f) / n * data.size.z);
                if (!IsLand(t, land, p)) continue;
                float d = (Flat(p) - Flat(target)).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = p; }
            }
            best.y = Height(t, best);
            return best;
        }

        /// <summary>Ground point at <paramref name="p"/>, pulled toward the island centre until it's on land.</summary>
        static Vector3 OnLand(Terrain t, LandInfo land, Vector3 p)
        {
            for (int i = 0; i < 20 && !IsLand(t, land, p); i++) p = Vector3.Lerp(p, land.Centre, 0.15f);
            p.y = Height(t, p);
            return p;
        }

        static Material RockMat() => IslandMeshUtil.Mat("Island_Rock", new Color(0.33f, 0.29f, 0.25f), doubleSided: true);
    }
}
