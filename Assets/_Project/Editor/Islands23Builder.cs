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
        const float BridgeSpan = 30f;           // open air between Island 1's bridge head and Island 2's coast
        const float Island2AreaFraction = 0.10f;// Island 2's land area relative to Island 1's
        const string Island3TerrainPath = "Assets/_Project/Islands/Island3_Terrain.asset";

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

            // The marker sits inside Island 1's zone circle, short of the real coast. Walk outward to the
            // actual edge so the bridge starts there and Island 2 is joined only by the bridge.
            Vector3 outward = Flat(bridgeHead - land1.Centre).normalized;
            if (outward.sqrMagnitude < 0.5f) outward = Vector3.right;
            bridgeHead = FindCoast(island1, land1, bridgeHead, outward);
            var marker = GameObject.Find(BridgeHeadMarker);
            if (marker != null && Vector3.Distance(marker.transform.position, bridgeHead) > 0.5f)
            {
                Undo.RecordObject(marker.transform, "Move bridge head marker to the coast");
                marker.transform.position = bridgeHead;
            }

            bool generated = true;
            if (existing2 != null)
            {
                int choice = EditorUtility.DisplayDialogComplex("Island 2",
                    $"There's already a second terrain ('{existing2.name}' under '{RootName(existing2)}').\n\n" +
                    $"Generate a new hilly islet ({Island2AreaFraction:P0} of Island 1's area) next to the bridge head and hide the old one, " +
                    "or use the existing terrain as it is?",
                    "Generate new islet", "Cancel", "Use existing terrain");
                if (choice == 1) return;
                generated = choice == 0;
                if (generated)
                {
                    Undo.RecordObject(existing2.transform.root.gameObject, "Hide old Island 2");
                    existing2.transform.root.gameObject.SetActive(false);
                }
            }

            Terrain island2 = existing2;
            float r2, plainsY;
            Vector3 centre;
            System.Func<float, float> coastRadius;
            Vector3 f = outward, sideDir = Vector3.Cross(outward, Vector3.up); // layout frame: f points away from Island 1
            if (generated)
            {
                // Same land area ratio as asked: Island 2 = 10% of Island 1, so radius scales by sqrt(0.1).
                float r1 = land1.Radius / 0.85f; // LandInfo pulls its radius in by 15%
                r2 = r1 * Mathf.Sqrt(Island2AreaFraction);
                // At least BridgeSpan of open air, and further out if Island 1's coast bulges toward it.
                float distance = BridgeSpan + r2 * IslandTerrainGen.UndersideRadiusFactor;
                while (distance < 400f && LandWithin(island1, land1, bridgeHead + outward * distance, r2 * IslandTerrainGen.UndersideRadiusFactor + 4f))
                    distance += 2f;
                centre = bridgeHead + outward * distance;
                plainsY = bridgeHead.y + 0.2f;
                var gen = new IslandTerrainGen.Settings
                {
                    Name = "Island 2 Terrain", AssetPath = GeneratedTerrainPath,
                    Centre = centre, PlainsWorldY = plainsY,
                    LandRadius = r2, Resolution = 129, MaxHeight = 40f, PlainsHeight = 10f,
                    // Tall, sharp, ridged hills like Island 1's, packed into the gaps between the spots.
                    HillHeight = Mathf.Clamp(r2 * 0.55f, 6f, 18f), HillScale = Mathf.Max(7f, r2 * 0.32f),
                    Seed = 2202, Source = island1, Ridged = true,
                };
                // Level ground for every spot, a path from the bridge up to the church, and the pond basin.
                foreach (var spot in Island2Spots)
                    if (spot.FlatRadius > 0f)
                        gen.Flats.Add(new IslandTerrainGen.Flat(LayoutOffset(spot.A, spot.B, f, sideDir, r2), spot.FlatRadius, spot.FlatHeight));
                gen.Flats.Add(new IslandTerrainGen.Flat(LayoutOffset(-0.9f, 0f, f, sideDir, r2), Mathf.Max(5f, r2 * 0.18f), 0f)); // bridge landing
                gen.Flats.Add(new IslandTerrainGen.Flat(LayoutOffset(-0.6f, 0f, f, sideDir, r2), 4f, 0.4f));
                gen.Flats.Add(new IslandTerrainGen.Flat(LayoutOffset(-0.32f, 0f, f, sideDir, r2), 4f, 1f));
                foreach (var pool in Island2Pools) // pits for the water pools, like Island 1's
                    gen.Flats.Add(new IslandTerrainGen.Flat(LayoutOffset(pool.x, pool.y, f, sideDir, r2), pool.z, PoolFloor));
                island2 = IslandTerrainGen.Generate(gen);
                coastRadius = a => IslandTerrainGen.CoastRadius(gen, a);
            }
            else
            {
                var existingLand = LandInfo.Measure(island2);
                centre = existingLand.Centre;
                r2 = existingLand.Radius / 0.85f;
                float fixedRadius = r2;
                coastRadius = _ => fixedRadius;
                f = Flat(centre - bridgeHead).normalized;
                sideDir = Vector3.Cross(f, Vector3.up);
                plainsY = Height(island2, centre);
            }

            var root = new GameObject(Island2Root);
            Undo.RegisterCreatedObjectUndo(root, "Build Island 2");
            float rockDepth = r2 * 1.5f;
            float rockTopBelowPlains = IslandTerrainGen.CoastDrop + 0.3f;
            if (generated)
            {
                Undo.SetTransformParent(island2.transform, root.transform, "Parent Island 2 terrain");
                // The rock follows the coastline exactly, so nothing sticks out past the edge.
                var rock = IslandMeshUtil.RockUnderside("Island2_Underside", r2, rockDepth, 2202, false, a => coastRadius(a) * 0.99f);
                IslandMeshUtil.MeshObject("Underside Rock", root.transform, rock, RockMat(),
                                          new Vector3(centre.x, plainsY - rockTopBelowPlains, centre.z), true);
            }

            // Bridge lands on Island 2's coast facing Island 1, 3 m inland.
            float landingAngle = AngleOf(-f);
            Vector3 landing = centre + DirAt(landingAngle) * (coastRadius(landingAngle) - 3f);
            landing.y = Height(island2, landing);
            Vector3 dir = Flat(landing - bridgeHead).normalized;
            Vector3 side = Vector3.Cross(dir, Vector3.up);
            Quaternion facing = Quaternion.LookRotation(f);

            BuildBridge(root.transform, bridgeHead, landing, dir, side);

            // ---- Church islet placeholders (GDD Zones 6 and 8, MAP_LAYOUT.md Island 2) ----
            var zones = new GameObject("Blockout");
            zones.transform.SetParent(root.transform, false);
            foreach (var spot in Island2Spots)
            {
                Vector3 pos = centre + LayoutOffset(spot.A, spot.B, f, sideDir, r2);
                pos.y = Height(island2, pos);
                Island1BlockoutGenerator.CreatePlaceholder(zones.transform, spot.Name, pos, spot.Size, spot.Kind, facing);
            }
            // The lookout sits on whatever hill is toward Island 3, near the coast.
            Vector3 toIsland3 = BearingDirection(LighthouseBearing);
            Vector3 lookout = centre + toIsland3 * coastRadius(AngleOf(toIsland3)) * 0.78f;
            lookout.y = Height(island2, lookout);
            Island1BlockoutGenerator.CreatePlaceholder(zones.transform, "Church Lookout (sees Island 3)", lookout, new Vector3(3f, 0.3f, 3f), Kind.Story,
                                                       Quaternion.LookRotation(toIsland3));

            // Water pools in the pits, with Island 1's water material.
            if (generated)
            {
                var water = IslandTerrainGen.WaterMaterialFrom(island1);
                int n = 0;
                foreach (var pool in Island2Pools)
                {
                    Vector3 p = centre + LayoutOffset(pool.x, pool.y, f, sideDir, r2);
                    p.y = plainsY + PoolWaterLevel;
                    IslandMeshUtil.Cylinder($"Pool {++n} Water", zones.transform, p, pool.z + 1f, 0.05f, water);
                }
            }

            BuildLedgeAndDepot(root.transform, centre, plainsY, landingAngle, coastRadius, rockTopBelowPlains, rockDepth);

            // Trees and grass like Island 1's, kept off the paths, placeholders and bridge landing.
            int trees = 0;
            if (generated)
            {
                var clearings = new List<Vector3>();
                IslandTerrainGen.AddClearings(clearings, zones.transform, 2f);
                IslandTerrainGen.AddClearings(clearings, root.transform.Find("Bridge (Provided)"), 1f);
                IslandTerrainGen.AddClearing(clearings, landing, 6f);
                for (float a = -0.75f; a <= 0.1f; a += 0.15f) // path from the bridge up to the church
                    IslandTerrainGen.AddClearing(clearings, centre + LayoutOffset(a, 0f, f, sideDir, r2), 3.5f);
                trees = IslandTerrainGen.ScatterTrees(island2, island1, r2, clearings, 1f, 2202);
                IslandTerrainGen.PaintGrass(island2, island1, clearings, 2202);
            }

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            SceneView.lastActiveSceneView?.FrameSelected();
            Debug.Log($"Subject 22: built Island 2 on '{island2.name}'" +
                      (generated ? $" (new terrain, radius {r2:0} m = {Island2AreaFraction:P0} of Island 1's area, {trees} trees)" : "") +
                      $". Bridge is {Vector3.Distance(bridgeHead, landing):0} m long with a {BridgeGapLength} m gap for Act IV.");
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
            ProvidedBridge.Apply(bridge);
        }

        /// <summary>
        /// Act VI route under Island 2: a maintenance ledge from under the bridge deck, around the cliff face
        /// and down to the depot, which is cut into the rock below the island.
        /// </summary>
        static void BuildLedgeAndDepot(Transform parent, Vector3 centre, float plainsY, float landingAngle,
                                       System.Func<float, float> coastRadius, float rockTopBelowPlains, float rockDepth)
        {
            var group = new GameObject("Under the Bridge (Act VI)").transform;
            group.SetParent(parent, false);
            var iron = IslandMeshUtil.Mat("Bridge_Iron", new Color(0.25f, 0.25f, 0.27f));

            // A point on the rock face at an angle and depth below the plains, pushed out by `out` metres.
            Vector3 FacePoint(float angle, float depth, float outward)
            {
                float face = coastRadius(angle) * IslandMeshUtil.RockFaceFactor(Mathf.Max(0f, depth - rockTopBelowPlains), rockDepth);
                Vector3 p = centre + DirAt(angle) * (face + outward);
                p.y = plainsY - depth;
                return p;
            }

            const float ledgeDepth = 2.8f, depotDepth = 7f;
            float depotAngle = landingAngle - 60f * Mathf.Deg2Rad; // round to the right of the bridge, same side as the rope anchor

            Vector3 underBridge = centre + DirAt(landingAngle) * (coastRadius(landingAngle) + 10f);
            underBridge.y = plainsY - ledgeDepth;
            Vector3 previous = FacePoint(landingAngle, ledgeDepth, 1f);
            Segment(group, "Maintenance Ledge (under deck)", underBridge, previous, 1.2f, iron);

            const int steps = 6;
            for (int k = 1; k <= steps; k++)
            {
                float t = k / (float)steps;
                Vector3 next = FacePoint(Mathf.Lerp(landingAngle, depotAngle, t), Mathf.Lerp(ledgeDepth, depotDepth, t), 1f);
                Segment(group, $"Maintenance Ledge {k} (along cliff)", previous, next, 1.2f, iron);
                previous = next;
            }

            Vector3 door = FacePoint(depotAngle, depotDepth, 0f);
            Vector3 outDir = DirAt(depotAngle);
            Vector3 tangent = Vector3.Cross(Vector3.up, outDir);
            var faceOut = Quaternion.LookRotation(outDir);
            Island1BlockoutGenerator.CreatePlaceholder(group, "Depot (beacon, binoculars, supply crate)",
                door - outDir * 4f + Vector3.down * 0.1f, new Vector3(8f, 4f, 6f), Kind.Building, faceOut);
            Island1BlockoutGenerator.CreatePlaceholder(group, "Depot Gate (Crowbar)", door + outDir * 0.3f, new Vector3(3f, 3f, 0.3f), Kind.Story, faceOut);
            Island1BlockoutGenerator.CreatePlaceholder(group, "Rad-Shield Trinket (depot alcove)", door - outDir * 5.5f + tangent * 2.5f, new Vector3(0.6f, 0.6f, 0.6f), Kind.Loot, faceOut);

            Vector3 midCliff = FacePoint(Mathf.Lerp(landingAngle, depotAngle, 0.5f), Mathf.Lerp(ledgeDepth, depotDepth, 0.5f), 1f);
            Island1BlockoutGenerator.CreatePlaceholder(group, "Grappling Hook (mid-cliff ledge)", midCliff + Vector3.up * 0.1f, new Vector3(0.6f, 0.4f, 0.6f), Kind.Loot, faceOut);
            Island1BlockoutGenerator.CreatePlaceholder(group, "ENEMY Bridge Eagle (Act VI, level 7)", underBridge + Vector3.up * 1f, new Vector3(1f, 1f, 1f), Kind.Enemy, faceOut);
        }

        // ---- Island 2 layout -------------------------------------------------------------------
        // A = along the bridge direction (toward the far side), B = to the right of it, both in islet radii.
        // FlatRadius > 0 levels the ground there, FlatHeight metres above the islet's plains.

        struct Spot
        {
            public string Name; public float A, B; public Vector3 Size; public Kind Kind; public float FlatRadius, FlatHeight;
            public Spot(string name, float a, float b, Vector3 size, Kind kind, float flatRadius = 0f, float flatHeight = 0f)
            { Name = name; A = a; B = b; Size = size; Kind = kind; FlatRadius = flatRadius; FlatHeight = flatHeight; }
        }

        static readonly Spot[] Island2Spots =
        {
            new Spot("Church", 0.3f, 0f, new Vector3(9f, 10f, 15f), Kind.Building, 9f, 2.5f),
            new Spot("Church Stairs (2 short flights)", 0.0f, 0f, new Vector3(4f, 2f, 5f), Kind.Story, 3f, 1.6f),
            new Spot("Stamina Trinket (stair service recess)", 0.0f, 0.14f, new Vector3(0.6f, 0.6f, 0.6f), Kind.Loot),
            new Spot("ENEMY Mutated Eagles x2 (church stairs)", -0.15f, -0.12f, new Vector3(1f, 1f, 1f), Kind.Enemy),
            new Spot("Graveyard", -0.08f, 0.5f, new Vector3(8f, 0.2f, 7f), Kind.Area, 6f, 0.5f),
            new Spot("Church Bunker Hatch (Campsite 3, fast travel)", 0.45f, 0.42f, new Vector3(2f, 0.4f, 2f), Kind.Camp, 3f, 1.5f),
            new Spot("Solar Generator + Cable Connector", 0.38f, -0.36f, new Vector3(1.5f, 1.5f, 1f), Kind.Story, 3f, 2.5f),
            new Spot("Counterweight Puzzle", -0.42f, -0.3f, new Vector3(2f, 3f, 2f), Kind.Story, 3f, 0.3f),
            new Spot("Rope Anchor (Act VI rappel)", -0.8f, 0.28f, new Vector3(0.5f, 1f, 0.5f), Kind.Story, 3f, 0f),
            new Spot("Service Steps down (Act VI)", -0.72f, 0.42f, new Vector3(2f, 1f, 4f), Kind.Story, 3f, 0f),
        };

        /// <summary>Water pools: x = A, y = B (layout units), z = pit floor radius in metres.</summary>
        static readonly Vector3[] Island2Pools =
        {
            new Vector3(-0.05f, -0.5f, 4f),  // the main pond, beside the path
            new Vector3(0.75f, -0.25f, 2.5f),
            new Vector3(-0.4f, 0.66f, 2.5f),
            new Vector3(0.12f, -0.72f, 2.2f),
        };
        const float PoolFloor = -2.2f, PoolWaterLevel = -1f; // metres relative to the islet's plains

        static Vector3 LayoutOffset(float a, float b, Vector3 forward, Vector3 right, float radius) => (forward * a + right * b) * radius;

        /// <summary>Angle in radians from +X toward +Z, matching the terrain generator's coastline.</summary>
        static float AngleOf(Vector3 v) => Mathf.Atan2(v.z, v.x);

        static Vector3 DirAt(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

        static void Segment(Transform parent, string name, Vector3 a, Vector3 b, float width, Material mat)
        {
            Vector3 d = b - a;
            if (d.sqrMagnitude < 0.01f) return;
            IslandMeshUtil.Box(name, parent, (a + b) * 0.5f, Quaternion.LookRotation(d.normalized), new Vector3(width, 0.2f, d.magnitude), mat);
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

            Terrain island1 = terrains[0];
            Vector3 dir = BearingDirection(LighthouseBearing);
            const float radius = 120f;
            Vector3 centre = tower + dir * LighthouseDistance;
            centre.y = tower.y + 15f;

            var root = new GameObject(Island3Root);
            Undo.RegisterCreatedObjectUndo(root, "Build Island 3");
            root.transform.position = centre;

            var ruin = IslandMeshUtil.Mat("Island3_Ruins", new Color(0.36f, 0.34f, 0.32f));
            var ruinDark = IslandMeshUtil.Mat("Island3_RuinsDark", new Color(0.24f, 0.23f, 0.22f));
            var white = IslandMeshUtil.Mat("Lighthouse_White", new Color(0.85f, 0.85f, 0.82f));
            var red = IslandMeshUtil.Mat("Lighthouse_Red", new Color(0.6f, 0.12f, 0.1f));
            var glass = IslandMeshUtil.Mat("Lighthouse_Glass", new Color(1f, 0.95f, 0.75f), emission: new Color(4f, 3.6f, 2.4f));

            // Land: a hilly terrain dressed like Island 1, on a rocky underside.
            Vector3 lhOffset = -dir * radius * 0.72f;  // lighthouse on a headland facing Island 1
            Vector3 cityOffset = dir * radius * 0.15f; // ruined city on the level ground behind it
            var gen = new IslandTerrainGen.Settings
            {
                Name = "Island 3 Terrain", AssetPath = Island3TerrainPath,
                Centre = centre, PlainsWorldY = centre.y, LandRadius = radius,
                Resolution = 257, MaxHeight = 90f, PlainsHeight = 15f, HillHeight = 28f, HillScale = 55f,
                Seed = 3303, Source = island1, Ridged = true,
            };
            gen.Flats.Add(new IslandTerrainGen.Flat(lhOffset, 12f, 8f));
            gen.Flats.Add(new IslandTerrainGen.Flat(cityOffset, radius * 0.4f, 2f));
            var terrain = IslandTerrainGen.Generate(gen);
            Undo.SetTransformParent(terrain.transform, root.transform, "Parent Island 3 terrain");
            // Scenery only: nobody can reach it, so no collision. Trees must still draw from Island 1.
            var terrainCollider = terrain.GetComponent<TerrainCollider>();
            if (terrainCollider != null) terrainCollider.enabled = false;
            terrain.treeDistance = Mathf.Max(terrain.treeDistance, LighthouseDistance + radius * 2f);

            float undersideTop = centre.y - IslandTerrainGen.CoastDrop - 0.3f;
            var rock = IslandMeshUtil.RockUnderside("Island3_Underside", radius, radius * 1.5f, 3303, false,
                                                    angle => IslandTerrainGen.CoastRadius(gen, angle) * 0.99f);
            IslandMeshUtil.MeshObject("Underside Rock", root.transform, rock, RockMat(), new Vector3(centre.x, undersideTop, centre.z), false);

            float Ground(Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;

            Vector3 lhBase = centre + lhOffset;
            lhBase.y = Ground(lhBase);
            var lh = new GameObject("Signalman's Lighthouse").transform;
            lh.SetParent(root.transform, false);
            lh.position = lhBase;
            IslandMeshUtil.Cylinder("Tower", lh, lhBase - Vector3.up * 1f, 4f, 33f, white);
            IslandMeshUtil.Cylinder("Red Band", lh, lhBase + Vector3.up * 12f, 4.08f, 4f, red);
            IslandMeshUtil.Cylinder("Red Band", lh, lhBase + Vector3.up * 24f, 4.08f, 4f, red);
            IslandMeshUtil.Cylinder("Gallery", lh, lhBase + Vector3.up * 32f, 6f, 0.6f, ruinDark);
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

            // Ruined city on the level ground behind the lighthouse (GDD: ruined silhouettes).
            var ruins = new GameObject("Ruined Buildings").transform;
            ruins.SetParent(root.transform, false);
            var rng = new System.Random(3303);
            float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int placed = 0;
            for (int attempt = 0; attempt < 300 && placed < 16; attempt++)
            {
                Vector2 p = Random2(rng) * radius * 0.42f;
                Vector3 pos = centre + cityOffset + new Vector3(p.x, 0f, p.y);
                if (Vector3.Distance(Flat(pos), Flat(lhBase)) < 28f) continue; // keep the lighthouse clear
                pos.y = Ground(pos);
                Vector3 size = new Vector3(Rand(10f, 22f), Rand(15f, 50f), Rand(10f, 22f));
                // A lean of a few degrees makes them read as ruins rather than a skyline.
                var rot = Quaternion.Euler(Rand(-6f, 6f), Rand(0f, 360f), Rand(-6f, 6f));
                IslandMeshUtil.Box($"Ruin {placed + 1}", ruins, pos + Vector3.up * (size.y * 0.5f - 2f), rot, size, placed % 3 == 0 ? ruinDark : ruin, collider: false);
                placed++;
            }

            // Trees like Island 1's on the hills, kept out of the city and off the lighthouse headland.
            // No grass: it would never draw at this distance.
            var clearings = new List<Vector3>();
            IslandTerrainGen.AddClearings(clearings, lh, 4f);
            IslandTerrainGen.AddClearings(clearings, ruins, 4f);
            IslandTerrainGen.AddClearing(clearings, centre + cityOffset, radius * 0.3f);
            int trees = IslandTerrainGen.ScatterTrees(terrain, island1, radius, clearings, 0.8f, 3303);
            Debug.Log($"Subject 22: Island 3 has {trees} trees.");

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
            list.RemoveAll(t => t == null || t.terrainData == null || t.transform.root.name == Island3Root); // Island 3 is scenery, never Island 1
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
            // Generated terrains are rebuilt anyway, but a terrain someone made by hand must survive the replace.
            foreach (var t in old.GetComponentsInChildren<Terrain>(true))
                if (AssetDatabase.GetAssetPath(t.terrainData) is var path && path != GeneratedTerrainPath && path != Island3TerrainPath)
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

        /// <summary>
        /// Walks from <paramref name="from"/> along <paramref name="outward"/> to the last land before open air
        /// (15 m with no land ends the walk), and returns a ground point just inside that edge.
        /// </summary>
        static Vector3 FindCoast(Terrain t, LandInfo land, Vector3 from, Vector3 outward)
        {
            const float step = 0.5f;
            float lastLand = 0f;
            for (float d = 0f; d < 400f && d - lastLand < 15f; d += step)
                if (IsLand(t, land, from + outward * d)) lastLand = d;
            Vector3 p = from + outward * Mathf.Max(0f, lastLand - 1.5f);
            p.y = Height(t, p);
            return p;
        }

        /// <summary>True if any of the terrain's land lies within <paramref name="radius"/> of <paramref name="centre"/>.</summary>
        static bool LandWithin(Terrain t, LandInfo land, Vector3 centre, float radius)
        {
            for (float x = -radius; x <= radius; x += 2f)
            for (float z = -radius; z <= radius; z += 2f)
                if (x * x + z * z <= radius * radius && IsLand(t, land, centre + new Vector3(x, 0f, z))) return true;
            return false;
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
