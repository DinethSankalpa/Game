using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Dresses island 2 like island 1. Island 1's trees, bushes, plants, fences (all painted as terrain "trees")
    /// and its grass and flowers (detail layers) are painted by hand, so this copies whatever is painted there:
    ///  - the same tree prototypes, scattered in groves at island 1's density, on slopes island 1 has them on
    ///  - fences in broken runs along the roads (bridge to port, port to the lighthouse gate) and round the port yard
    ///  - the same grass and flower layers at island 1's average density, in natural patches
    /// Nothing grows on the roads, the port yard, the lighthouse compound or on/near anything built there.
    /// Runs at the end of step 6, after everything on island 2 has been placed. Repaint island 1, then re-run step 6.
    /// </summary>
    public static class Island2Vegetation
    {
        private const int Seed = 2202;
        private const float RoadHalfWidth = 5f;
        private const float FenceOffset = 6.5f;

        private struct Circle { public float x, z, r; public Circle(float x, float z, float r) { this.x = x; this.z = z; this.r = r; } }

        /// <summary>
        /// While an object of this name is under Hand_Placed, island 2's painting is the team's own and step 6 leaves it alone.
        /// The Subject 22 > Island 2 menus add and remove it.
        /// </summary>
        public const string LockName = "Island2Vegetation_HandPainted";
        public static bool Locked => HandPlaced.Has(LockName);

        private static Terrain Island(string name)
        {
            var go = GameObject.Find(name);
            return go != null && go.TryGetComponent<Terrain>(out var t) ? t : null;
        }

        public static string Build()
        {
            if (Locked) return $"Island2Vegetation: skipped, island 2 is hand-painted (Hand_Placed/{LockName})";
            var t1 = Island("Terrain_Island01");
            var t2 = Island("Terrain_Island02");
            if (t1 == null || t2 == null) return "Island2Vegetation: skipped (island 1 or 2 terrain missing)";

            CopyTerrainSettings(t2, t1);
            var clear = Clearings(t2);
            var roads = Roads();
            var rng = new System.Random(Seed);

            int fences = 0, trees = 0;
            var instances = new List<TreeInstance>();
            var src = t1.terrainData;
            var data = t2.terrainData;
            data.treePrototypes = src.treePrototypes;
            data.RefreshPrototypes();
            if (src.treeInstances.Length > 0)
            {
                fences = PlaceFences(t1, t2, roads, clear, rng, instances);
                trees = ScatterTrees(t1, t2, roads, clear, rng, instances);
            }
            data.SetTreeInstances(instances.ToArray(), true);
            // Island 1 may list trees from a pack this PC doesn't have; an empty tree type breaks the terrain's collision.
            int missing = TerrainPaintKeeper.RemoveMissingTrees(data);

            int layers = PaintDetails(t1, t2, roads, clear);

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            TerrainPaintKeeper.RefreshColliders();
            return $"Island2Vegetation: {trees} trees/bushes, {fences} fence pieces, {layers} grass/flower layers copied from island 1" +
                   (missing > 0 ? $" ({missing} of island 1's tree types skipped: their prefab is missing on this PC)" : "");
        }

        // ------------------------------------------------------------------
        // Menus: clear it to paint by hand, keep hand painting, or copy island 1 again
        // ------------------------------------------------------------------

        [MenuItem("Subject 22/Island 2/Clear Trees, Fences, Grass And Flowers", false, 210)]
        static void ClearMenu()
        {
            var t1 = Island("Terrain_Island01");
            var t2 = Island("Terrain_Island02");
            if (t2 == null) { EditorUtility.DisplayDialog("Subject 22", "Terrain_Island02 not found. Run Build Steps > 3 first.", "OK"); return; }
            if (!EditorUtility.DisplayDialog("Subject 22", "Remove every tree, bush, fence, grass and flower from island 2? " +
                    "Island 2 is then marked hand-painted, so step 6 won't fill it again. Ctrl+Z undoes this.", "Clear", "Cancel")) return;

            var data = t2.terrainData;
            Undo.RegisterCompleteObjectUndo(data, "Clear island 2 vegetation");
            // Keep island 1's list of trees and grass so they are ready to paint with.
            if (t1 != null && data.treePrototypes.Length == 0) { data.treePrototypes = t1.terrainData.treePrototypes; data.RefreshPrototypes(); }
            if (t1 != null && data.detailPrototypes.Length == 0) data.detailPrototypes = t1.terrainData.detailPrototypes;
            data.SetTreeInstances(new TreeInstance[0], true);
            TerrainPaintKeeper.RemoveMissingTrees(data);
            var empty = new int[data.detailResolution, data.detailResolution];
            for (int l = 0; l < data.detailPrototypes.Length; l++) data.SetDetailLayer(0, 0, l, empty);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            SetLock(true);
            TerrainPaintKeeper.RefreshColliders();
            Debug.Log("Island 2: cleared. Paint it with the Terrain's Paint Trees / Paint Details tools, then save the scene (Ctrl+S).");
        }

        [MenuItem("Subject 22/Island 2/Keep My Hand Painting (Step 6 Won't Repaint)", false, 211)]
        static void LockMenu() { SetLock(true); Debug.Log("Island 2: step 6 will leave its trees, fences, grass and flowers alone. Save the scene (Ctrl+S)."); }

        [MenuItem("Subject 22/Island 2/Copy From Island 1 Again (Replaces Hand Painting)", false, 212)]
        static void RebuildMenu()
        {
            if (Locked && !EditorUtility.DisplayDialog("Subject 22", "Replace island 2's hand painting with a fresh copy of island 1's?", "Replace", "Cancel")) return;
            SetLock(false);
            Debug.Log(Build());
        }

        public static void SetLock(bool on)
        {
            var root = HandPlaced.Root(on);
            var existing = root != null ? root.Find(LockName) : null;
            if (on && existing == null)
            {
                var go = new GameObject(LockName);
                Undo.RegisterCreatedObjectUndo(go, "Lock island 2 painting");
                go.transform.SetParent(root, false);
            }
            else if (!on && existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
            UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();
        }

        // ------------------------------------------------------------------
        // Where nothing grows
        // ------------------------------------------------------------------

        private static List<(Vector2 a, Vector2 b)> Roads()
        {
            var bridge = Flat(WorldLayout.Island2BridgeEnd);
            var port = Flat(WorldLayout.PortCenter);
            var lh = Flat(WorldLayout.LighthouseCenter);
            var gate = lh + (port - lh).normalized * 17f;   // the compound's gate faces the port (fence ring 16 m)
            return new List<(Vector2, Vector2)> { (bridge, port), (port, gate) };
        }

        private static List<Circle> Clearings(Terrain t2)
        {
            var list = new List<Circle>
            {
                new Circle(WorldLayout.Island2BridgeEnd.x, WorldLayout.Island2BridgeEnd.z, 14f),
                new Circle(WorldLayout.PortCenter.x, WorldLayout.PortCenter.z, 30f),
                new Circle(WorldLayout.LighthouseCenter.x, WorldLayout.LighthouseCenter.z, 21f),
            };
            var tp = t2.transform.position;
            var size = t2.terrainData.size;
            bool OnIsland(Vector3 p) => p.x > tp.x && p.x < tp.x + size.x && p.z > tp.z && p.z < tp.z + size.z && p.y > 3f;

            // Everything built or placed on the island (whatever its parent), apart from the island itself.
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                var b = r.bounds;
                if (!OnIsland(b.center) || b.extents.x > 25f || b.extents.z > 25f) continue;
                if (r.name.StartsWith("Underside")) continue;
                list.Add(new Circle(b.center.x, b.center.z, Mathf.Max(b.extents.x, b.extents.z) + 2.5f));
            }
            // Spawn points, markers and fast travel spots have no renderer.
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                var n = t.name;
                if (!(n.StartsWith("Spawn_") || n.StartsWith("Marker_") || n.StartsWith("FastTravel_") || n.StartsWith("Campsite")
                      || n.StartsWith("Viewpoint_") || n.StartsWith("Pickup_") || n.StartsWith("Crate_"))) continue;
                if (OnIsland(t.position)) list.Add(new Circle(t.position.x, t.position.z, 5f));
            }
            return list;
        }

        private static bool Blocked(Vector2 p, List<Circle> clear)
        {
            foreach (var c in clear)
                if ((p.x - c.x) * (p.x - c.x) + (p.y - c.z) * (p.y - c.z) < c.r * c.r) return true;
            return false;
        }

        private static float RoadDistance(Vector2 p, List<(Vector2 a, Vector2 b)> roads)
        {
            float best = float.MaxValue;
            foreach (var (a, b) in roads)
            {
                var ab = b - a;
                float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * k));
            }
            return best;
        }

        /// <summary>Terrain u, v of a world point, if it is solid ground on the island.</summary>
        private static bool Land(Terrain t, bool[,] solid, Vector2 p, out float u, out float v)
        {
            var d = t.terrainData;
            u = (p.x - t.transform.position.x) / d.size.x;
            v = (p.y - t.transform.position.z) / d.size.z;
            if (u < 0.01f || u > 0.99f || v < 0.01f || v > 0.99f) return false;
            int hr = solid.GetLength(0);
            if (!solid[Mathf.Clamp((int)(v * hr), 0, hr - 1), Mathf.Clamp((int)(u * hr), 0, hr - 1)]) return false;
            // Keep a few metres back from the crumbling edge (the holes are per cell).
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                float uu = u + Mathf.Cos(a) * 4f / d.size.x, vv = v + Mathf.Sin(a) * 4f / d.size.z;
                if (!solid[Mathf.Clamp((int)(vv * hr), 0, hr - 1), Mathf.Clamp((int)(uu * hr), 0, hr - 1)]) return false;
            }
            return d.GetInterpolatedHeight(u, v) > 2f;
        }

        private static bool[,] Solid(TerrainData d) => d.GetHoles(0, 0, d.holesResolution, d.holesResolution);

        // ------------------------------------------------------------------
        // Trees, bushes and plants
        // ------------------------------------------------------------------

        private static bool IsFence(TreePrototype p) => p.prefab != null && p.prefab.name.ToLowerInvariant().Contains("fence");

        private static int ScatterTrees(Terrain t1, Terrain t2, List<(Vector2 a, Vector2 b)> roads, List<Circle> clear,
                                        System.Random rng, List<TreeInstance> output)
        {
            var src = t1.terrainData;
            var protos = src.treePrototypes;
            var templates = new List<TreeInstance>();
            foreach (var ti in src.treeInstances)
                if (ti.prototypeIndex < protos.Length && protos[ti.prototypeIndex].prefab != null && !IsFence(protos[ti.prototypeIndex])) templates.Add(ti);
            if (templates.Count == 0) return 0;

            // Island 1's density over its land, and the steepest ground it has trees on (95th percentile).
            float density = templates.Count / Mathf.Max(1f, LandArea(t1));
            var slopes = new List<float>();
            for (int i = 0; i < templates.Count; i += Mathf.Max(1, templates.Count / 2000))
                slopes.Add(src.GetSteepness(templates[i].position.x, templates[i].position.z));
            slopes.Sort();
            float maxSlope = Mathf.Clamp(slopes[Mathf.Min(slopes.Count - 1, (int)(slopes.Count * 0.95f))], 15f, 45f);

            var data = t2.terrainData;
            var solid = Solid(data);
            int target = Mathf.Min(4000, Mathf.RoundToInt(density * LandArea(t2)));
            var tp = t2.transform.position;
            int placed = 0;
            for (int attempt = 0; attempt < target * 12 && placed < target; attempt++)
            {
                var p = new Vector2(tp.x + (float)rng.NextDouble() * data.size.x, tp.z + (float)rng.NextDouble() * data.size.z);
                // Groves and glades, not an even sprinkle.
                float grove = Mathf.PerlinNoise(p.x * 0.025f + 31.7f, p.y * 0.025f + 11.3f);
                if (rng.NextDouble() > Mathf.SmoothStep(0.05f, 1f, Mathf.InverseLerp(0.3f, 0.75f, grove))) continue;
                if (!Land(t2, solid, p, out float u, out float v)) continue;
                if (data.GetSteepness(u, v) > maxSlope) continue;
                if (RoadDistance(p, roads) < RoadHalfWidth + 1.5f || Blocked(p, clear)) continue;

                var ti = templates[rng.Next(templates.Count)];
                ti.position = new Vector3(u, data.GetInterpolatedHeight(u, v) / data.size.y, v);
                ti.rotation = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                output.Add(ti);
                placed++;
            }
            return placed;
        }

        /// <summary>Square metres of walkable land (solid, above sea level) on a terrain.</summary>
        private static float LandArea(Terrain t)
        {
            var d = t.terrainData;
            var solid = Solid(d);
            int hr = solid.GetLength(0);
            const int n = 200;
            int land = 0;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    float u = (i + 0.5f) / n, v = (j + 0.5f) / n;
                    if (solid[(int)(v * hr), (int)(u * hr)] && d.GetInterpolatedHeight(u, v) > 2f) land++;
                }
            return land / (float)(n * n) * d.size.x * d.size.z;
        }

        // ------------------------------------------------------------------
        // Fences: broken runs beside the roads and round the port yard
        // ------------------------------------------------------------------

        private static int PlaceFences(Terrain t1, Terrain t2, List<(Vector2 a, Vector2 b)> roads, List<Circle> clear,
                                       System.Random rng, List<TreeInstance> output)
        {
            var protos = t1.terrainData.treePrototypes;
            var kinds = new List<(int index, float length, bool alongX, Vector2 pivotOffset, List<TreeInstance> templates)>();
            for (int i = 0; i < protos.Length; i++)
            {
                if (!IsFence(protos[i])) continue;
                var templates = new List<TreeInstance>();
                foreach (var ti in t1.terrainData.treeInstances) if (ti.prototypeIndex == i) templates.Add(ti);
                if (templates.Count == 0) continue;
                if (!MeasurePiece(protos[i].prefab, out float len, out bool alongX, out Vector2 off)) continue;
                kinds.Add((i, len, alongX, off, templates));
            }
            if (kinds.Count == 0) return 0;

            // Lines to fence: both sides of each road, and an arc round the inland side of the port yard.
            var lines = new List<(Vector2 a, Vector2 b)>();
            foreach (var (a, b) in roads)
            {
                var dir = (b - a).normalized;
                var side = new Vector2(-dir.y, dir.x);
                lines.Add((a + dir * 16f + side * FenceOffset, b - dir * 20f + side * FenceOffset));
                lines.Add((a + dir * 16f - side * FenceOffset, b - dir * 20f - side * FenceOffset));
            }
            var port = Flat(WorldLayout.PortCenter);
            var inland = (Flat(WorldLayout.Island2Center) - port).normalized;
            float mid = Mathf.Atan2(inland.y, inland.x);
            const int arcPieces = 10;
            for (int k = 0; k < arcPieces; k++)
            {
                float a0 = mid - 1.3f + 2.6f * k / arcPieces, a1 = mid - 1.3f + 2.6f * (k + 1) / arcPieces;
                lines.Add((port + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * 33f, port + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * 33f));
            }

            var data = t2.terrainData;
            var solid = Solid(data);
            int placed = 0;
            foreach (var (a, b) in lines)
            {
                var kind = kinds[rng.Next(kinds.Count)];
                var tmpl = kind.templates[rng.Next(kind.templates.Count)];
                float piece = kind.length * tmpl.widthScale;
                if (piece < 0.5f) continue;
                var dir = (b - a).normalized;
                float total = Vector2.Distance(a, b);
                int count = Mathf.FloorToInt(total / piece);
                float phi = Mathf.Atan2(dir.y, dir.x);
                float rot = kind.alongX ? -phi : Mathf.PI * 0.5f - phi;
                float cos = Mathf.Cos(rot), sin = Mathf.Sin(rot);
                for (int k = 0; k < count; k++)
                {
                    if (rng.NextDouble() < 0.25) continue;                 // fallen sections: it's abandoned
                    var centre = a + dir * (piece * (k + 0.5f));
                    var end0 = centre - dir * piece * 0.5f;
                    var end1 = centre + dir * piece * 0.5f;
                    if (!Land(t2, solid, end0, out float u0, out float v0) || !Land(t2, solid, end1, out float u1, out float v1)) continue;
                    if (Blocked(centre, clear) || RoadDistance(centre, roads) < RoadHalfWidth) continue;
                    if (Mathf.Abs(data.GetInterpolatedHeight(u0, v0) - data.GetInterpolatedHeight(u1, v1)) > piece * 0.35f) continue;

                    // The piece's middle goes on the line; its pivot may not be at the middle.
                    var off = kind.pivotOffset * tmpl.widthScale;
                    var pivot = centre - new Vector2(off.x * cos + off.y * sin, -off.x * sin + off.y * cos);
                    if (!Land(t2, solid, pivot, out float u, out float v)) continue;

                    var ti = tmpl;
                    float lean = (float)(rng.NextDouble() - 0.5) * 0.08f;  // a little uneven
                    ti.rotation = rot + lean;
                    float h = Mathf.Min(data.GetInterpolatedHeight(u0, v0), data.GetInterpolatedHeight(u1, v1), data.GetInterpolatedHeight(u, v));
                    ti.position = new Vector3(u, Mathf.Max(0f, h - 0.05f) / data.size.y, v);
                    output.Add(ti);
                    placed++;
                }
            }
            return placed;
        }

        /// <summary>Length of one fence piece, which local axis it runs along, and its middle relative to its pivot.</summary>
        private static bool MeasurePiece(GameObject prefab, out float length, out bool alongX, out Vector2 centreOffset)
        {
            length = 0f; alongX = true; centreOffset = Vector2.zero;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (go == null) go = Object.Instantiate(prefab);
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one;
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) return false;
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                alongX = b.size.x >= b.size.z;
                length = alongX ? b.size.x : b.size.z;
                centreOffset = new Vector2(b.center.x, b.center.z);
                return length > 0.1f;
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------------------------
        // Grass and flowers
        // ------------------------------------------------------------------

        private static int PaintDetails(Terrain t1, Terrain t2, List<(Vector2 a, Vector2 b)> roads, List<Circle> clear)
        {
            var src = t1.terrainData;
            var data = t2.terrainData;
            if (src.detailPrototypes.Length == 0) return 0;
            data.detailPrototypes = src.detailPrototypes;
            data.SetDetailScatterMode(src.detailScatterMode);
            data.wavingGrassAmount = src.wavingGrassAmount;
            data.wavingGrassSpeed = src.wavingGrassSpeed;
            data.wavingGrassStrength = src.wavingGrassStrength;
            data.wavingGrassTint = src.wavingGrassTint;

            // Same detail cells per metre as island 1.
            int perPatch = Mathf.Max(8, src.detailResolutionPerPatch);
            float perMetre = src.detailResolution / src.size.x;
            int res = Mathf.Clamp(Mathf.RoundToInt(perMetre * data.size.x / perPatch) * perPatch, perPatch, 2048);
            data.SetDetailResolution(res, perPatch);

            // Average density of each layer over island 1's land.
            var srcSolid = Solid(src);
            int shr = srcSolid.GetLength(0);
            int sr = src.detailResolution;
            var means = new float[src.detailPrototypes.Length];
            for (int l = 0; l < means.Length; l++)
            {
                var layer = src.GetDetailLayer(0, 0, sr, sr, l);
                const int n = 160; float sum = 0f; int count = 0;
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                    {
                        float u = (i + 0.5f) / n, v = (j + 0.5f) / n;
                        if (!srcSolid[(int)(v * shr), (int)(u * shr)] || src.GetInterpolatedHeight(u, v) < 2f || src.GetSteepness(u, v) > 30f) continue;
                        sum += layer[Mathf.Min((int)(v * sr), sr - 1), Mathf.Min((int)(u * sr), sr - 1)];
                        count++;
                    }
                means[l] = count > 0 ? sum / count : 0f;
            }

            var solid = Solid(data);
            var tp = t2.transform.position;
            var grow = new bool[res, res];
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    float u = (x + 0.5f) / res, v = (y + 0.5f) / res;
                    var p = new Vector2(tp.x + u * data.size.x, tp.z + v * data.size.z);
                    grow[y, x] = Land(t2, solid, p, out _, out _) && data.GetSteepness(u, v) <= 30f
                                 && RoadDistance(p, roads) > RoadHalfWidth - 1.5f && !BlockedForGrass(p, clear);
                }

            var rng = new System.Random(Seed + 1);
            int painted = 0;
            for (int l = 0; l < means.Length; l++)
            {
                var layer = new int[res, res];
                if (means[l] > 0f)
                {
                    painted++;
                    for (int y = 0; y < res; y++)
                        for (int x = 0; x < res; x++)
                        {
                            if (!grow[y, x]) continue;
                            float u = (x + 0.5f) / res, v = (y + 0.5f) / res;
                            float patch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f,
                                Mathf.PerlinNoise(u * 12f + l * 7.7f + Seed, v * 12f + l * 3.3f)));
                            layer[y, x] = Mathf.Clamp(Mathf.FloorToInt(means[l] * patch * 2f + (float)rng.NextDouble()), 0, 255);
                        }
                }
                data.SetDetailLayer(0, 0, l, layer);
            }
            return painted;
        }

        /// <summary>Grass may grow right up to small props; only the big cleared areas (yard, compound, landing) stay bare.</summary>
        private static bool BlockedForGrass(Vector2 p, List<Circle> clear)
        {
            for (int i = 0; i < 3 && i < clear.Count; i++)
            {
                var c = clear[i];
                float r = c.r * 0.8f;
                if ((p.x - c.x) * (p.x - c.x) + (p.y - c.z) * (p.y - c.z) < r * r) return true;
            }
            return false;
        }

        private static void CopyTerrainSettings(Terrain dst, Terrain src)
        {
            dst.detailObjectDistance = src.detailObjectDistance;
            dst.detailObjectDensity = src.detailObjectDensity;
            dst.treeDistance = src.treeDistance;
            dst.treeBillboardDistance = src.treeBillboardDistance;
            dst.treeCrossFadeLength = src.treeCrossFadeLength;
            dst.treeMaximumFullLODCount = src.treeMaximumFullLODCount;
        }

        private static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
    }
}
