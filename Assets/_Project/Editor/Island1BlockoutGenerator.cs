using System.Collections.Generic;
using Subject22.Blockout;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Subject22.EditorTools
{
    /// <summary>
    /// Subject 22 > Build Island 1 Blockout: places labelled grey-box placeholders for every Island 1
    /// zone in MAP_LAYOUT.md and the GDD (Part 2.2), snapped onto the Island 1 terrain. The layout is a
    /// starting point: drag the placeholders where they fit the terrain, then swap them for real assets.
    /// </summary>
    static class Island1BlockoutGenerator
    {
        const string RootName = "Island1_Blockout";
        const string MaterialFolder = "Assets/_Project/Blockout/Materials";

        internal enum Kind { Story, Landmark, Building, Area, Hazard, Loot, Camp, Enemy }

        /// <summary>
        /// One placeholder. x/z are in island radii: +x points toward Island 2 (the bridge side),
        /// +z is 90° to its left. needsFlat zones search nearby for the flattest ground.
        /// </summary>
        struct Zone
        {
            public string Name; public float X, Z; public Vector3 Size; public Kind Kind; public bool NeedsFlat;
            public Zone(string name, float x, float z, Vector3 size, Kind kind, bool needsFlat = false)
            { Name = name; X = x; Z = z; Size = size; Kind = kind; NeedsFlat = needsFlat; }
        }

        static readonly Zone[] Zones =
        {
            // Home: bunker, tower and town courtyard (Acts I, V, VII)
            new Zone("Bunker Hatch (Campsite 1)",        0.05f, -0.55f, new Vector3(2f, 0.4f, 2f),    Kind.Camp, true),
            new Zone("Watchtower (Campsite 4, Morse rail)", 0.17f, -0.62f, new Vector3(4f, 14f, 4f), Kind.Landmark),
            new Zone("Cliff Edge Lookout (Act I)",       0.00f, -0.92f, new Vector3(3f, 0.2f, 3f),    Kind.Story),
            new Zone("Town Courtyard",                   0.00f, -0.25f, new Vector3(22f, 0.2f, 22f),  Kind.Area, true),
            new Zone("Act I Supply Box",                 0.12f, -0.18f, new Vector3(1.2f, 0.8f, 0.8f), Kind.Loot),
            new Zone("Playground",                      -0.28f, -0.32f, new Vector3(12f, 0.3f, 12f),  Kind.Area, true),
            new Zone("Silent Building (2 floors, clock)", 0.28f, -0.32f, new Vector3(10f, 8f, 8f),   Kind.Building, true),
            new Zone("Workshop (Act VII, spare lens)",   0.42f, -0.10f, new Vector3(9f, 6f, 8f),      Kind.Building, true),
            new Zone("Cave Bypass Exit (Act V)",        -0.12f, -0.60f, new Vector3(2f, 1.5f, 2f),    Kind.Story),

            // Middle lane: gate and rock shelter at the bridge head (Acts III–V)
            new Zone("Middle Gate (courtyard <> shelter)", 0.02f, 0.08f, new Vector3(6f, 4f, 0.6f),   Kind.Story),
            new Zone("Rock Shelter (Campsite 2)",        0.12f,  0.38f, new Vector3(10f, 4f, 8f),     Kind.Camp, true),
            new Zone("Bear Arena / Cave Exit",          -0.10f,  0.45f, new Vector3(14f, 0.3f, 14f),  Kind.Area, true),
            new Zone("Bridge Head (to Island 2)",        0.62f,  0.35f, new Vector3(4f, 1f, 6f),      Kind.Story),
            new Zone("Boards Cache (under bridge stairs)", 0.55f, 0.27f, new Vector3(2f, 1f, 1.5f),   Kind.Loot),

            // West lane: woods, camp, hollow and cave (Acts II–III)
            new Zone("Woods (dead conifers)",           -0.50f, -0.05f, new Vector3(18f, 0.2f, 18f),  Kind.Area),
            new Zone("Abandoned Camp",                  -0.56f,  0.16f, new Vector3(12f, 0.3f, 12f),  Kind.Area, true),
            new Zone("Generator (wire + Rusty Sword)",  -0.62f,  0.23f, new Vector3(2f, 1.5f, 1.2f),  Kind.Loot),
            new Zone("Irradiated Hollow (green dust)",  -0.45f,  0.40f, new Vector3(24f, 0.2f, 10f),  Kind.Hazard),
            new Zone("Cave Mouth (Act III)",            -0.30f,  0.60f, new Vector3(6f, 5f, 3f),      Kind.Story),

            // East-south: freight yard (Act VII)
            new Zone("Freight Yard (Act VII)",           0.50f, -0.50f, new Vector3(24f, 0.2f, 20f),  Kind.Area, true),
            new Zone("Steel Box (gasoline, Crowbar T2)", 0.53f, -0.53f, new Vector3(2.4f, 1.6f, 1.4f), Kind.Loot),

            // Enemy spawn markers
            new Zone("ENEMY Mutated Dog (Act I)",       -0.05f, -0.32f, new Vector3(1f, 1f, 1f),      Kind.Enemy),
            new Zone("ENEMY White Wolf (Act II)",       -0.50f,  0.20f, new Vector3(1f, 1.2f, 1f),    Kind.Enemy),
            new Zone("ENEMY White Bear BOSS (Act III)", -0.10f,  0.48f, new Vector3(2f, 3f, 2f),      Kind.Enemy),
            new Zone("ENEMY Alpha Wolf + 3 Wolves (Act VII)", 0.47f, -0.45f, new Vector3(1.5f, 1.5f, 1.5f), Kind.Enemy),
        };

        [MenuItem("Subject 22/Build Island 1 Blockout", priority = 20)]
        static void Build()
        {
            if (!FindIslands(out Terrain island1, out Terrain island2))
            {
                EditorUtility.DisplayDialog("No terrain found", "Open the scene with the Island 1 terrain first.", "OK");
                return;
            }

            var old = GameObject.Find(RootName);
            if (old != null)
            {
                if (!EditorUtility.DisplayDialog("Replace blockout?",
                        $"'{RootName}' already exists. Replacing it throws away any placeholders you moved.", "Replace", "Cancel"))
                    return;
                Undo.DestroyObjectImmediate(old);
            }

            var land = LandInfo.Measure(island1);
            Vector3 right = Vector3.right;
            if (island2 != null)
            {
                Vector3 toOther = TerrainCentre(island2) - land.Centre;
                toOther.y = 0f;
                if (toOther.sqrMagnitude > 1f) right = toOther.normalized;
            }
            Vector3 forward = Vector3.Cross(right, Vector3.up);
            Quaternion facing = Quaternion.LookRotation(forward, Vector3.up);

            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Island 1 Blockout");

            var warnings = new List<string>();
            foreach (var zone in Zones)
            {
                Vector3 target = land.Centre + (right * zone.X + forward * zone.Z) * land.Radius;
                Vector3 pos = FindGround(island1, land, target, zone.NeedsFlat ? land.Radius * 0.12f : land.Radius * 0.06f,
                                         zone.NeedsFlat, out float steepness, out bool onLand);
                if (!onLand) warnings.Add($"'{zone.Name}' landed off the island. Move it by hand.");
                else if (zone.NeedsFlat && steepness > 12f) warnings.Add($"'{zone.Name}' needs flat ground (slope {steepness:0}°). Flatten the terrain there.");
                CreatePlaceholder(root.transform, zone, pos, facing);
            }

            CreateHollowPillars(root.transform, island1, land, right, forward, facing);

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            SceneView.lastActiveSceneView?.FrameSelected();

            Debug.Log($"Subject 22: built {Zones.Length} Island 1 placeholders on '{island1.name}' " +
                      $"(island radius about {land.Radius:0} m; +X points toward {(island2 != null ? $"'{island2.name}'" : "world +X")}).");
            foreach (var w in warnings) Debug.LogWarning("Subject 22 blockout: " + w);
        }

        [MenuItem("Subject 22/Snap Selected To Ground", priority = 21)]
        static void SnapSelected()
        {
            foreach (var t in Selection.transforms)
            {
                // Bottom of the object's visible shapes (labels excluded), relative to its pivot.
                Bounds? bounds = null;
                foreach (var r in t.GetComponentsInChildren<Renderer>())
                {
                    if (r.GetComponent<TextMesh>() != null) continue;
                    if (bounds == null) bounds = r.bounds; else { var b = bounds.Value; b.Encapsulate(r.bounds); bounds = b; }
                }
                float pivotAboveBottom = bounds.HasValue ? t.position.y - bounds.Value.min.y : 0f;

                // Ignore the object's own colliders while raycasting.
                var cols = t.GetComponentsInChildren<Collider>();
                var wasEnabled = new bool[cols.Length];
                for (int i = 0; i < cols.Length; i++) { wasEnabled[i] = cols[i].enabled; cols[i].enabled = false; }
                if (Physics.Raycast(t.position + Vector3.up * 200f, Vector3.down, out var hit, 1000f, ~0, QueryTriggerInteraction.Ignore))
                {
                    Undo.RecordObject(t, "Snap To Ground");
                    t.position = new Vector3(t.position.x, hit.point.y + pivotAboveBottom, t.position.z);
                }
                for (int i = 0; i < cols.Length; i++) cols[i].enabled = wasEnabled[i];
            }
        }

        [MenuItem("Subject 22/Snap Selected To Ground", true)]
        static bool SnapSelectedValidate() => Selection.transforms.Length > 0;

        // ---------------------------------------------------------------------------------------

        /// <summary>Island 1 is the terrain with the largest area; Island 2 is the next largest, if any.</summary>
        static bool FindIslands(out Terrain island1, out Terrain island2)
        {
            island1 = island2 = null;
            var terrains = new List<Terrain>(Terrain.activeTerrains);
            // Island 3 is a big scenery terrain far away; it must never be mistaken for Island 1.
            terrains.RemoveAll(t => t == null || t.terrainData == null || t.transform.root.name == "Island3_Lighthouse");
            if (terrains.Count == 0) return false;
            terrains.Sort((a, b) => Area(b).CompareTo(Area(a)));
            island1 = terrains[0];
            if (terrains.Count > 1) island2 = terrains[1];
            return true;

            static float Area(Terrain t) => t.terrainData.size.x * t.terrainData.size.z * t.transform.lossyScale.x * t.transform.lossyScale.z;
        }

        static Vector3 TerrainCentre(Terrain t) => t.transform.position + Vector3.Scale(t.terrainData.size * 0.5f, new Vector3(1f, 0f, 1f));

        /// <summary>Where the island's raised land is: its centre and an inner radius that keeps zones off the cliffs.</summary>
        internal struct LandInfo
        {
            public Vector3 Centre; public float Radius; public float LandHeightThreshold;

            public static LandInfo Measure(Terrain terrain)
            {
                var data = terrain.terrainData;
                const int n = 96;
                float min = float.MaxValue, max = float.MinValue;
                var heights = new float[n, n];
                for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    float h = data.GetInterpolatedHeight((i + 0.5f) / n, (j + 0.5f) / n);
                    heights[i, j] = h;
                    min = Mathf.Min(min, h); max = Mathf.Max(max, h);
                }

                // Land = anything noticeably above the lowest point that isn't a terrain hole.
                float threshold = min + Mathf.Max(0.5f, (max - min) * 0.02f);
                Vector2 sum = Vector2.zero; int count = 0;
                for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    float u = (i + 0.5f) / n, v = (j + 0.5f) / n;
                    if (heights[i, j] <= threshold || IsHole(data, u, v)) continue;
                    sum += new Vector2(u, v); count++;
                }
                if (count == 0) { sum = new Vector2(0.5f, 0.5f) * 1; count = 1; threshold = float.MinValue; }

                Vector2 c = sum / count;
                float cellArea = (data.size.x / n) * (data.size.z / n);
                float landArea = cellArea * count;
                // Radius of a circle with the same area, pulled in 15% to keep zones away from the edge.
                float radius = Mathf.Sqrt(landArea / Mathf.PI) * 0.85f;
                Vector3 centre = terrain.transform.position + new Vector3(c.x * data.size.x, 0f, c.y * data.size.z);
                return new LandInfo { Centre = centre, Radius = radius, LandHeightThreshold = threshold };
            }
        }

        internal static bool IsHole(TerrainData data, float u, float v)
        {
            int res = data.holesResolution;
            int x = Mathf.Clamp(Mathf.FloorToInt(u * res), 0, res - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt(v * res), 0, res - 1);
            return !data.GetHoles(x, y, 1, 1)[0, 0]; // GetHoles returns true where the surface is solid
        }

        /// <summary>
        /// Ground point at or near <paramref name="target"/>. Searches a small grid for land and, if
        /// <paramref name="preferFlat"/>, the flattest land point. Returns the world position on the surface.
        /// </summary>
        static Vector3 FindGround(Terrain terrain, LandInfo land, Vector3 target, float searchRadius, bool preferFlat,
                                  out float steepness, out bool onLand)
        {
            var data = terrain.terrainData;
            Vector3 origin = terrain.transform.position;
            Vector3 best = target; float bestScore = float.MaxValue; steepness = 90f; onLand = false;

            const int steps = 4; // (2*4+1)^2 = 81 candidates
            for (int i = -steps; i <= steps; i++)
            for (int j = -steps; j <= steps; j++)
            {
                Vector3 p = target + new Vector3(i, 0f, j) * (searchRadius / steps);
                float u = (p.x - origin.x) / data.size.x, v = (p.z - origin.z) / data.size.z;
                if (u < 0f || u > 1f || v < 0f || v > 1f) continue;
                if (IsHole(data, u, v) || data.GetInterpolatedHeight(u, v) <= land.LandHeightThreshold) continue;

                float slope = data.GetSteepness(u, v);
                float distance = (p - target).magnitude / Mathf.Max(searchRadius, 0.01f);
                // Flat zones mostly care about slope; others mostly about staying where they were put.
                float score = preferFlat ? slope + distance * 4f : distance * 40f + slope * 0.2f;
                if (score < bestScore) { bestScore = score; best = p; steepness = slope; onLand = true; }
            }

            best.y = terrain.SampleHeight(best) + origin.y;
            return best;
        }

        static void CreatePlaceholder(Transform parent, Zone zone, Vector3 groundPos, Quaternion facing) =>
            CreatePlaceholder(parent, zone.Name, groundPos, zone.Size, zone.Kind, facing);

        /// <summary>A labelled grey-box placeholder standing on <paramref name="groundPos"/>. Shared with the other island builders.</summary>
        internal static GameObject CreatePlaceholder(Transform parent, string zoneName, Vector3 groundPos, Vector3 size, Kind kind, Quaternion facing)
        {
            var zone = new Zone(zoneName, 0f, 0f, size, kind);
            // Unscaled parent at ground level, so moving it moves the shape and its label together
            // and the label isn't distorted by the shape's scale.
            var holder = new GameObject("BO_" + zone.Name);
            holder.transform.SetParent(parent, false);
            holder.transform.SetPositionAndRotation(groundPos, facing);

            bool isEnemy = zone.Kind == Kind.Enemy;
            var shape = GameObject.CreatePrimitive(isEnemy ? PrimitiveType.Capsule : PrimitiveType.Cube);
            shape.name = "Shape";
            shape.transform.SetParent(holder.transform, false);
            shape.transform.localPosition = Vector3.up * (zone.Size.y * 0.5f);
            // A capsule primitive is 2 units tall, so halve its Y scale to match the requested height.
            shape.transform.localScale = isEnemy ? new Vector3(zone.Size.x, zone.Size.y * 0.5f, zone.Size.z) : zone.Size;
            shape.GetComponent<Renderer>().sharedMaterial = MaterialFor(zone.Kind);
            if (isEnemy || zone.Kind == Kind.Hazard)
                Object.DestroyImmediate(shape.GetComponent<Collider>()); // markers shouldn't block movement

            AddLabel(holder.transform, zone.Name, zone.Size.y + 1.5f);
            OrganizerCrates.Place(holder.transform);
            return holder;
        }

        static void CreateHollowPillars(Transform parent, Terrain terrain, LandInfo land, Vector3 right, Vector3 forward, Quaternion facing)
        {
            // Stepping stones across the irradiated hollow, from the camp side toward the cave mouth.
            Vector3 start = land.Centre + (right * -0.56f + forward * 0.36f) * land.Radius;
            Vector3 end = land.Centre + (right * -0.33f + forward * 0.52f) * land.Radius;
            const int count = 6;
            var holder = new GameObject("BO_Hollow Stone Pillars");
            holder.transform.SetParent(parent, false);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = Vector3.Lerp(start, end, i / (count - 1f));
                p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.name = $"Pillar {i + 1}";
                pillar.transform.SetParent(holder.transform, false);
                pillar.transform.SetPositionAndRotation(p + Vector3.up * 1.25f, facing);
                pillar.transform.localScale = new Vector3(1.8f, 2.5f, 1.8f);
                pillar.GetComponent<Renderer>().sharedMaterial = MaterialFor(Kind.Building);
            }
            var labelAnchor = new GameObject("Label Anchor");
            labelAnchor.transform.SetParent(holder.transform, false);
            labelAnchor.transform.position = holder.transform.GetChild(0).position;
            AddLabel(labelAnchor.transform, "Hollow Stone Pillars", 2.5f);
        }

        /// <param name="target">An unscaled transform to hang the label from.</param>
        /// <param name="heightAboveTarget">How far above the target the label floats, in metres.</param>
        internal static void AddLabel(Transform target, string text, float heightAboveTarget)
        {
            var label = new GameObject("Label");
            label.transform.SetParent(target, false);
            label.transform.localPosition = Vector3.up * heightAboveTarget;

            var tm = label.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 48;
            tm.characterSize = 0.08f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
            {
                tm.font = font;
                label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
            label.AddComponent<BlockoutLabel>();
        }

        static readonly Dictionary<Kind, Material> MaterialCache = new Dictionary<Kind, Material>();

        internal static Material MaterialFor(Kind kind)
        {
            if (MaterialCache.TryGetValue(kind, out var cached) && cached != null) return cached;

            string path = $"{MaterialFolder}/Blockout_{kind}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                EnsureFolder(MaterialFolder);
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                Color c = ColourFor(kind);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
                AssetDatabase.CreateAsset(mat, path);
            }
            MaterialCache[kind] = mat;
            return mat;
        }

        static Color ColourFor(Kind kind) => kind switch
        {
            Kind.Story    => new Color(0.95f, 0.55f, 0.15f), // orange: story beats and interactables
            Kind.Landmark => new Color(0.25f, 0.45f, 0.9f),  // blue: watchtower
            Kind.Building => new Color(0.55f, 0.55f, 0.55f), // grey: buildings and pillars
            Kind.Area     => new Color(0.35f, 0.55f, 0.3f),  // green: open areas to clear and flatten
            Kind.Hazard   => new Color(0.5f, 1f, 0.2f),      // bright green: radiation
            Kind.Loot     => new Color(1f, 0.85f, 0.2f),     // yellow: pickups and boxes
            Kind.Camp     => new Color(0.2f, 0.8f, 0.85f),   // cyan: campsites
            Kind.Enemy    => new Color(0.85f, 0.15f, 0.15f), // red: enemy spawns
            _ => Color.white,
        };

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
