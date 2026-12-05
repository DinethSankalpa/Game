using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using LandInfo = Subject22.EditorTools.Island1BlockoutGenerator.LandInfo;

namespace Subject22.EditorTools
{
    /// <summary>
    /// Generates a round floating-island terrain with hills and an uneven coast, then dresses it like
    /// Island 1: same terrain layers (painted by slope the way Island 1 is), same trees and grass at the
    /// same density. Everything is copied from Island 1 at build time, so it follows whatever is painted there.
    /// </summary>
    static class IslandTerrainGen
    {
        /// <summary>Island edge as a fraction of the terrain's size; the rest of the square is holes.</summary>
        const float EdgeFraction = 0.42f;
        const float CoastWobble = 0.1f;
        /// <summary>How far the ground dips toward the cliff edge, in metres.</summary>
        internal const float CoastDrop = 2f;
        /// <summary>Rock undersides use this radius so they cover the widest part of the uneven coast.</summary>
        internal const float UndersideRadiusFactor = 1.14f;

        /// <summary>An area levelled to a set height (bridge landing, church terrace, lighthouse headland).</summary>
        internal struct Flat
        {
            public Vector2 Offset; public float Radius, Height;
            /// <param name="offsetFromCentre">World offset from the island centre (y ignored).</param>
            /// <param name="height">Metres above the plains level (negative is fine).</param>
            public Flat(Vector3 offsetFromCentre, float radius, float height)
            { Offset = new Vector2(offsetFromCentre.x, offsetFromCentre.z); Radius = radius; Height = height; }
        }

        internal class Settings
        {
            public string Name = "Island Terrain", AssetPath;
            public Vector3 Centre;          // world x/z of the island centre
            public float PlainsWorldY;      // world height of the island's general ground level
            public float LandRadius = 30f;  // metres from centre to coast (before the wobble)
            public int Resolution = 129;    // heightmap resolution (2^n + 1)
            public float MaxHeight = 40f;   // terrain height range
            public float PlainsHeight = 10f;// plains level above the terrain's bottom
            public float HillHeight = 5f;
            public float HillScale = 25f;   // metres per hill
            public int Seed = 1;
            public readonly List<Flat> Flats = new List<Flat>();
            public Terrain Source;          // Island 1: layers, trees and grass come from here
        }

        // =====================================================================================
        // Shape
        // =====================================================================================

        internal static Terrain Generate(Settings s)
        {
            float size = s.LandRadius / EdgeFraction;
            int res = s.Resolution;
            var data = new TerrainData { heightmapResolution = res };
            data.size = new Vector3(size, s.MaxHeight, size);

            float ox = s.Seed * 17.31f % 500f, oz = s.Seed * 29.17f % 500f;
            var heights = new float[res, res];
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                var o = new Vector2((x / (res - 1f) - 0.5f) * size, (z / (res - 1f) - 0.5f) * size);
                float d = CoastDistance(o, s.LandRadius, ox, oz);
                if (d > 1.08f) { heights[z, x] = 0f; continue; } // under the holes; zero gives land measuring a clean step

                float hills = Fbm(o.x / s.HillScale + ox, o.y / s.HillScale + oz, 4);
                // Raised to a power so hills rise to peaks, like Island 1's, instead of soft domes.
                hills = Mathf.Pow(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.8f, hills)), 1.6f);
                float inland = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.95f, d));
                float h = s.PlainsHeight + s.HillHeight * hills * inland
                          + (Mathf.PerlinNoise(o.x / 5f + oz, o.y / 5f + ox) - 0.5f) * 0.6f   // small bumps
                          - CoastDrop * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 1f, d));

                foreach (var f in s.Flats)
                {
                    float fd = Vector2.Distance(o, f.Offset);
                    float blend = Mathf.Max(f.Radius * 0.8f, 4f);
                    float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(f.Radius, f.Radius + blend, fd));
                    h = Mathf.Lerp(h, s.PlainsHeight + f.Height, w);
                }
                heights[z, x] = Mathf.Clamp01(h / s.MaxHeight);
            }
            data.SetHeights(0, 0, heights);

            int hr = data.holesResolution;
            var solid = new bool[hr, hr];
            for (int z = 0; z < hr; z++)
            for (int x = 0; x < hr; x++)
            {
                var o = new Vector2(((x + 0.5f) / hr - 0.5f) * size, ((z + 0.5f) / hr - 0.5f) * size);
                solid[z, x] = CoastDistance(o, s.LandRadius, ox, oz) <= 1f;
            }
            data.SetHoles(0, 0, solid);

            if (s.Source != null) PaintLike(data, s.Source, s, size);

            IslandMeshUtil.EnsureFolder(System.IO.Path.GetDirectoryName(s.AssetPath).Replace('\\', '/'));
            if (AssetDatabase.LoadAssetAtPath<TerrainData>(s.AssetPath) != null) AssetDatabase.DeleteAsset(s.AssetPath);
            AssetDatabase.CreateAsset(data, s.AssetPath);

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = s.Name;
            Undo.RegisterCreatedObjectUndo(go, "Generate " + s.Name);
            go.transform.position = new Vector3(s.Centre.x - size * 0.5f, s.PlainsWorldY - s.PlainsHeight, s.Centre.z - size * 0.5f);
            var terrain = go.GetComponent<Terrain>();
            if (s.Source != null) CopyTerrainSettings(terrain, s.Source);
            return terrain;
        }

        /// <summary>0 at the centre, 1 on the (wobbly) coast.</summary>
        static float CoastDistance(Vector2 o, float radius, float ox, float oz) =>
            o.magnitude / (radius * Wobble(Mathf.Atan2(o.y, o.x), ox, oz));

        static float Wobble(float angle, float ox, float oz) =>
            1f + CoastWobble * (2f * Mathf.PerlinNoise(Mathf.Cos(angle) * 1.6f + ox, Mathf.Sin(angle) * 1.6f + oz) - 1f);

        /// <summary>Distance from the island centre to its coast in a direction (radians from +X toward +Z).</summary>
        internal static float CoastRadius(Settings s, float angle) =>
            s.LandRadius * Wobble(angle, s.Seed * 17.31f % 500f, s.Seed * 29.17f % 500f);

        static float Fbm(float x, float z, int octaves)
        {
            float sum = 0f, amp = 1f, norm = 0f, freq = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Mathf.PerlinNoise(x * freq, z * freq) * amp;
                norm += amp; amp *= 0.5f; freq *= 2f;
            }
            return sum / norm;
        }

        // =====================================================================================
        // Dressing copied from Island 1
        // =====================================================================================

        static readonly float[] SlopeBins = { 6f, 18f, 31f, 45f };

        static int BinOf(float steepness)
        {
            if (steepness < 12f) return 0;
            if (steepness < 25f) return 1;
            if (steepness < 38f) return 2;
            return 3;
        }

        static bool IsSourceLand(TerrainData src, LandInfo land, float u, float v) =>
            !Island1BlockoutGenerator.IsHole(src, u, v) && src.GetInterpolatedHeight(u, v) > land.LandHeightThreshold;

        /// <summary>Uses Island 1's terrain layers, mixed per slope the same way Island 1 is painted.</summary>
        static void PaintLike(TerrainData data, Terrain source, Settings s, float size)
        {
            var src = source.terrainData;
            if (src.terrainLayers == null || src.terrainLayers.Length == 0) return;
            int srcLayers = src.alphamapLayers;

            // Grass green on the gentle ground: Island 1's greenest layer, or a generated grass layer if none is green.
            var layerList = new List<TerrainLayer>(src.terrainLayers);
            int green = GreenestLayer(src.terrainLayers, out float greenness);
            if (green < 0 || greenness < 0.03f)
            {
                layerList.Add(GrassLayer());
                green = layerList.Count - 1;
            }
            data.terrainLayers = layerList.ToArray();
            int layers = layerList.Count;

            // Average layer weights on Island 1, per slope band.
            var land = LandInfo.Measure(source);
            var maps = src.GetAlphamaps(0, 0, src.alphamapWidth, src.alphamapHeight);
            var profile = new float[SlopeBins.Length, layers]; // a generated grass layer stays 0 here
            var counts = new int[SlopeBins.Length];
            const int n = 128;
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                float u = (i + 0.5f) / n, v = (j + 0.5f) / n;
                if (!IsSourceLand(src, land, u, v)) continue;
                int b = BinOf(src.GetSteepness(u, v));
                int ax = Mathf.Min((int)(u * src.alphamapWidth), src.alphamapWidth - 1);
                int ay = Mathf.Min((int)(v * src.alphamapHeight), src.alphamapHeight - 1);
                for (int l = 0; l < srcLayers; l++) profile[b, l] += maps[ay, ax, l];
                counts[b]++;
            }
            for (int b = 0; b < SlopeBins.Length; b++)
            {
                int from = b;
                if (counts[b] == 0) // borrow the closest slope band that has samples
                    for (int k = 1; k < SlopeBins.Length && counts[from] == 0; k++)
                    {
                        if (b - k >= 0 && counts[b - k] > 0) from = b - k;
                        else if (b + k < SlopeBins.Length && counts[b + k] > 0) from = b + k;
                    }
                for (int l = 0; l < srcLayers; l++)
                    profile[b, l] = counts[from] > 0 ? profile[from, l] / counts[from] : (l == 0 ? 1f : 0f);
            }

            int ar = Mathf.Clamp(Mathf.ClosestPowerOfTwo(data.heightmapResolution - 1), 16, 1024);
            data.alphamapResolution = ar;
            var outMaps = new float[ar, ar, layers];
            var w = new float[layers];
            float ox = s.Seed * 17.31f % 500f, oz = s.Seed * 29.17f % 500f;
            for (int y = 0; y < ar; y++)
            for (int x = 0; x < ar; x++)
            {
                float u = (x + 0.5f) / ar, v = (y + 0.5f) / ar;
                float st = data.GetSteepness(u, v);
                float coast = CoastDistance(new Vector2((u - 0.5f) * size, (v - 0.5f) * size), s.LandRadius, ox, oz);
                // Green on gentle slopes away from the cliff edge; steep ground and the rim keep Island 1's rock/sand mix.
                float grassy = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 34f, st)))
                             * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 0.97f, coast)));
                // Blend between the two nearest slope bands.
                int b1 = 0;
                while (b1 < SlopeBins.Length - 1 && st > SlopeBins[b1 + 1]) b1++;
                int b2 = Mathf.Min(b1 + 1, SlopeBins.Length - 1);
                float t = b1 == b2 ? 0f : Mathf.Clamp01(Mathf.InverseLerp(SlopeBins[b1], SlopeBins[b2], st));
                float sum = 0f;
                for (int l = 0; l < layers; l++)
                {
                    // Patchy variation so it doesn't look like a flat average.
                    float patch = 0.6f + 0.8f * Mathf.PerlinNoise(u * 9f + l * 31.7f, v * 9f + l * 17.3f);
                    w[l] = Mathf.Lerp(profile[b1, l], profile[b2, l], t) * patch;
                    if (l == green) w[l] += 2.5f * grassy * patch;
                    sum += w[l];
                }
                for (int l = 0; l < layers; l++) outMaps[y, x, l] = sum > 0f ? w[l] / sum : (l == 0 ? 1f : 0f);
            }
            data.SetAlphamaps(0, 0, outMaps);
        }

        static void CopyTerrainSettings(Terrain dst, Terrain src)
        {
            dst.materialTemplate = src.materialTemplate;
            dst.drawInstanced = src.drawInstanced;
            dst.heightmapPixelError = src.heightmapPixelError;
            dst.basemapDistance = src.basemapDistance;
            dst.detailObjectDistance = src.detailObjectDistance;
            dst.detailObjectDensity = src.detailObjectDensity;
            dst.treeDistance = src.treeDistance;
            dst.treeBillboardDistance = src.treeBillboardDistance;
            dst.treeCrossFadeLength = src.treeCrossFadeLength;
            dst.treeMaximumFullLODCount = src.treeMaximumFullLODCount;
            dst.shadowCastingMode = src.shadowCastingMode;
        }

        /// <summary>
        /// Scatters Island 1's trees at Island 1's density (times <paramref name="densityScale"/>), on slopes
        /// Island 1 has trees on, outside <paramref name="clearings"/> (world x, z, radius). Returns the count.
        /// </summary>
        internal static int ScatterTrees(Terrain t, Terrain source, float landRadius, List<Vector3> clearings, float densityScale, int seed)
        {
            var src = source.terrainData;
            var data = t.terrainData;
            var templates = src.treeInstances;
            if (templates.Length == 0 || src.treePrototypes.Length == 0) return 0;
            data.treePrototypes = src.treePrototypes;
            data.RefreshPrototypes();

            float srcRadius = LandInfo.Measure(source).Radius / 0.85f; // undo LandInfo's 15% inset
            float density = templates.Length / (Mathf.PI * srcRadius * srcRadius);

            // Steepest ground Island 1 has trees on (95th percentile).
            var slopes = new List<float>();
            for (int i = 0; i < templates.Length; i += Mathf.Max(1, templates.Length / 2000))
                slopes.Add(src.GetSteepness(templates[i].position.x, templates[i].position.z));
            slopes.Sort();
            float maxSlope = Mathf.Clamp(slopes[Mathf.Min(slopes.Count - 1, (int)(slopes.Count * 0.95f))], 15f, 45f);

            int target = Mathf.Min(6000, Mathf.RoundToInt(density * Mathf.PI * landRadius * landRadius * densityScale));
            var rng = new System.Random(seed);
            var trees = new List<TreeInstance>(target);
            Vector3 centre = TerrainCentre(t);
            for (int attempt = 0; attempt < target * 8 && trees.Count < target; attempt++)
            {
                double a = rng.NextDouble() * System.Math.PI * 2, r = System.Math.Sqrt(rng.NextDouble()) * landRadius * 1.05;
                var p = centre + new Vector3((float)(System.Math.Cos(a) * r), 0f, (float)(System.Math.Sin(a) * r));
                if (!CanGrow(t, p, clearings, out float u, out float v)) continue;
                if (data.GetSteepness(u, v) > maxSlope) continue;
                var ti = templates[rng.Next(templates.Length)];
                ti.position = new Vector3(u, data.GetInterpolatedHeight(u, v) / data.size.y, v);
                ti.rotation = (float)(rng.NextDouble() * Mathf.PI * 2);
                trees.Add(ti);
            }
            data.SetTreeInstances(trees.ToArray(), true);
            return trees.Count;
        }

        /// <summary>Paints Island 1's grass/detail layers at Island 1's average density, in natural patches.</summary>
        internal static void PaintGrass(Terrain t, Terrain source, List<Vector3> clearings, int seed)
        {
            var src = source.terrainData;
            var data = t.terrainData;
            if (src.detailPrototypes.Length == 0) return;
            data.detailPrototypes = src.detailPrototypes;
            data.SetDetailScatterMode(src.detailScatterMode);
            data.wavingGrassAmount = src.wavingGrassAmount;
            data.wavingGrassSpeed = src.wavingGrassSpeed;
            data.wavingGrassStrength = src.wavingGrassStrength;
            data.wavingGrassTint = src.wavingGrassTint;

            int perPatch = Mathf.Max(8, src.detailResolutionPerPatch);
            float perMetre = src.detailResolution / src.size.x;
            int res = Mathf.Clamp(Mathf.RoundToInt(perMetre * data.size.x / perPatch) * perPatch, perPatch, 2048);
            data.SetDetailResolution(res, perPatch);

            // Average density of each detail layer on Island 1's walkable land.
            var land = LandInfo.Measure(source);
            int sr = src.detailResolution;
            var means = new float[src.detailPrototypes.Length];
            for (int l = 0; l < means.Length; l++)
            {
                var layer = src.GetDetailLayer(0, 0, sr, sr, l);
                const int n = 128; float sum = 0f; int count = 0;
                for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    float u = (i + 0.5f) / n, v = (j + 0.5f) / n;
                    if (!IsSourceLand(src, land, u, v) || src.GetSteepness(u, v) > 30f) continue;
                    sum += layer[Mathf.Min((int)(v * sr), sr - 1), Mathf.Min((int)(u * sr), sr - 1)];
                    count++;
                }
                means[l] = count > 0 ? sum / count : 0f;
            }

            var rng = new System.Random(seed);
            Vector3 origin = t.transform.position;
            for (int l = 0; l < means.Length; l++)
            {
                var layer = new int[res, res];
                if (means[l] > 0f)
                    for (int y = 0; y < res; y++)
                    for (int x = 0; x < res; x++)
                    {
                        float u = (x + 0.5f) / res, v = (y + 0.5f) / res;
                        var p = origin + new Vector3(u * data.size.x, 0f, v * data.size.z);
                        if (!CanGrow(t, p, clearings, out _, out _) || data.GetSteepness(u, v) > 30f) continue;
                        float patch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, Mathf.PerlinNoise(u * 12f + l * 7.7f + seed, v * 12f + l * 3.3f)));
                        layer[y, x] = Mathf.Clamp(Mathf.FloorToInt(means[l] * patch * 2f + (float)rng.NextDouble()), 0, 255);
                    }
                data.SetDetailLayer(0, 0, l, layer);
            }
        }

        static bool CanGrow(Terrain t, Vector3 p, List<Vector3> clearings, out float u, out float v)
        {
            var data = t.terrainData;
            u = (p.x - t.transform.position.x) / data.size.x;
            v = (p.z - t.transform.position.z) / data.size.z;
            if (u < 0f || u > 1f || v < 0f || v > 1f || Island1BlockoutGenerator.IsHole(data, u, v)) return false;
            if (data.GetInterpolatedHeight(u, v) < 0.5f) return false;
            if (clearings != null)
                foreach (var c in clearings)
                    if ((p.x - c.x) * (p.x - c.x) + (p.z - c.y) * (p.z - c.y) < c.z * c.z) return false;
            return true;
        }

        // =====================================================================================
        // Helpers
        // =====================================================================================

        internal static Vector3 TerrainCentre(Terrain t) =>
            t.transform.position + new Vector3(t.terrainData.size.x * 0.5f, 0f, t.terrainData.size.z * 0.5f);

        /// <summary>Adds a round clearing (x, z, radius) around every renderer under <paramref name="root"/>, labels excepted.</summary>
        internal static void AddClearings(List<Vector3> list, Transform root, float margin)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponent<TextMesh>() != null) continue;
                var b = r.bounds;
                list.Add(new Vector3(b.center.x, b.center.z, Mathf.Max(b.extents.x, b.extents.z) + margin));
            }
        }

        internal static void AddClearing(List<Vector3> list, Vector3 worldPos, float radius) =>
            list.Add(new Vector3(worldPos.x, worldPos.z, radius));

        /// <summary>Index of the layer whose texture is the most green, and how green it is (G minus max(R, B)).</summary>
        static int GreenestLayer(TerrainLayer[] layers, out float greenness)
        {
            int best = -1; greenness = float.MinValue;
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i] == null || layers[i].diffuseTexture == null) continue;
                Color c = AverageColour(layers[i].diffuseTexture);
                float g = c.g - Mathf.Max(c.r, c.b);
                if (g > greenness) { greenness = g; best = i; }
            }
            return best;
        }

        /// <summary>Average colour of a texture, read through the GPU so it works on textures that aren't CPU-readable.</summary>
        static Color AverageColour(Texture tex)
        {
            const int n = 32;
            var rt = RenderTexture.GetTemporary(n, n, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(tex, rt);
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var read = new Texture2D(n, n, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, n, n), 0, 0);
            read.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Color sum = Color.clear;
            foreach (var p in read.GetPixels()) sum += p;
            Object.DestroyImmediate(read);
            return sum / (n * n);
        }

        const string GrassTexturePath = "Assets/_Project/Islands/Textures/Island_Grass.png";
        const string GrassLayerPath = "Assets/_Project/Islands/Textures/Island_Grass.terrainlayer";

        /// <summary>A generated green grass terrain layer, for when Island 1 has no green layer to borrow.</summary>
        static TerrainLayer GrassLayer()
        {
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(GrassLayerPath);
            if (layer != null) return layer;
            IslandMeshUtil.EnsureFolder("Assets/_Project/Islands/Textures");

            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
            var dark = new Color(0.16f, 0.3f, 0.09f);
            var light = new Color(0.36f, 0.5f, 0.18f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // Tileable noise: sample a circle in noise space for each axis.
                float ax = x / (float)n * Mathf.PI * 2f, ay = y / (float)n * Mathf.PI * 2f;
                float big = Mathf.PerlinNoise(Mathf.Cos(ax) * 1.5f + 10f + Mathf.Cos(ay) * 0.3f, Mathf.Sin(ax) * 1.5f + Mathf.Sin(ay) * 1.5f + 10f);
                float fine = Mathf.PerlinNoise(Mathf.Cos(ax) * 8f + 50f + Mathf.Sin(ay) * 2f, Mathf.Sin(ax) * 8f + Mathf.Cos(ay) * 8f + 50f);
                tex.SetPixel(x, y, Color.Lerp(dark, light, big * 0.6f + fine * 0.4f));
            }
            System.IO.File.WriteAllBytes(GrassTexturePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(GrassTexturePath);
            if (AssetImporter.GetAtPath(GrassTexturePath) is TextureImporter importer)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }

            layer = new TerrainLayer
            {
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(GrassTexturePath),
                tileSize = new Vector2(6f, 6f),
            };
            AssetDatabase.CreateAsset(layer, GrassLayerPath);
            return layer;
        }

        /// <summary>Island 1's water material (from its pools) if it has one, otherwise a plain blue-green water stand-in.</summary>
        internal static Material WaterMaterialFrom(Terrain island1)
        {
            foreach (var r in island1.transform.root.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.name.ToLowerInvariant().Contains("water")) return m;
            var mat = IslandMeshUtil.Mat("Island_Water", new Color(0.12f, 0.42f, 0.5f));
            if (mat.HasProperty("_Smoothness")) { mat.SetFloat("_Smoothness", 0.92f); EditorUtility.SetDirty(mat); }
            return mat;
        }
    }
}
