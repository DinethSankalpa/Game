using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Builds ISLAND_01_MAIN: a 600 x 600 m Unity Terrain, the inverted rock mass
    /// that makes it a floating chunk, and the water bodies that define the zones.
    /// </summary>
    public static class Island01Builder
    {
        public const int HeightRes = 1025;
        public const int AlphaRes = 1024;

        private const string TerrainFolder = "Assets/World/Terrain";
        private const string TerrainDataPath = TerrainFolder + "/TerrainData_Island01.asset";

        // Cover samples: dense points along every cave tunnel, used to keep the
        // terrain roof above the tunnels.
        private struct CoverSample { public float x, z, floor, ceiling, rx, weight; }
        private static CoverSample[] _cover;
        private static bool _coverBoxValid;
        private static float _coverMinX, _coverMaxX, _coverMinZ, _coverMaxZ;

        public static Terrain Build(Transform islandRoot)
        {
            WorldAssets.EnsureFolder(TerrainFolder);

            if (AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath) != null)
                AssetDatabase.DeleteAsset(TerrainDataPath);

            var td = new TerrainData { name = "TerrainData_Island01" };
            td.heightmapResolution = HeightRes;
            td.size = new Vector3(WorldLayout.IslandSize, WorldLayout.IslandMaxHeight, WorldLayout.IslandSize);
            AssetDatabase.CreateAsset(td, TerrainDataPath);

            BuildCoverSamples();

            // ---- heightmap -------------------------------------------------
            float cell = WorldLayout.IslandSize / (HeightRes - 1);
            var heights = new float[HeightRes, HeightRes];
            var metres = new float[HeightRes, HeightRes];

            for (int z = 0; z < HeightRes; z++)
            {
                float wz = -WorldLayout.IslandCornerOffset + z * cell;
                for (int x = 0; x < HeightRes; x++)
                {
                    float wx = -WorldLayout.IslandCornerOffset + x * cell;
                    float h = Mathf.Clamp(EvalHeight(wx, wz), 0f, WorldLayout.IslandMaxHeight);
                    metres[z, x] = h;
                    heights[z, x] = h / WorldLayout.IslandMaxHeight;
                }
            }

            td.SetHeights(0, 0, heights);

            // ---- terrain layers / splatmap ---------------------------------
            td.terrainLayers = LoadTerrainLayers();
            td.alphamapResolution = AlphaRes;
            td.SetAlphamaps(0, 0, BuildAlphamaps(metres, cell));

            // ---- hatch hole ------------------------------------------------
            CutHatchHole(td, metres, cell);

            var go = Terrain.CreateTerrainGameObject(td);
            go.name = "Terrain_Island01";
            go.transform.SetParent(islandRoot, false);
            go.transform.position = new Vector3(-WorldLayout.IslandCornerOffset, 0f, -WorldLayout.IslandCornerOffset);

            var terrain = go.GetComponent<Terrain>();
            terrain.materialTemplate = BuildTerrainMaterial();
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = 4f;

            var collider = go.GetComponent<TerrainCollider>();
            if (collider != null) collider.terrainData = td;

            BuildUnderside(islandRoot);
            return terrain;
        }

        // ------------------------------------------------------------------
        // Height function
        // ------------------------------------------------------------------

        public static float EvalHeight(float x, float z)
        {
            // Rolling base ground.
            float h = 12f;
            h += (Fbm(x * 0.008f, z * 0.008f, 4) - 0.5f) * 12f;
            h += (Fbm(x * 0.031f, z * 0.031f, 2) - 0.5f) * 2.6f;

            // Upland woods.
            h += 6f * WorldLayout.EllipseMask(x, z, -70f, 40f, 120f, 95f, 0.55f);

            // Flat shelves the acts are built on.
            h = Mathf.Lerp(h, 12f, WorldLayout.RectMask(x, z, -140f, -80f, 110f, 90f, 28f));   // town
            h = Mathf.Lerp(h, 12f, WorldLayout.CircleMask(x, z, -180f, -180f, 18f, 26f));     // bunker
            h = Mathf.Lerp(h, 16f, WorldLayout.RectMask(x, z, 160f, -90f, 85f, 70f, 25f));    // housing

            // Cave mouths sit on level terraces.
            h = Mathf.Lerp(h, 11.0f, WorldLayout.CircleMask(x, z, -55f, 70f, 9f, 16f));
            h = Mathf.Lerp(h, 10.8f, WorldLayout.CircleMask(x, z, -5f, 127f, 9f, 16f));
            h = Mathf.Lerp(h, 11.0f, WorldLayout.CircleMask(x, z, WorldLayout.RockShelter.x, WorldLayout.RockShelter.z, 5f, 6f)); // rock shelter

            // Mountain.
            h = Mathf.Max(h, MountainHeight(x, z));

            // Ledge pond on the summit's east lip + lower lake under the waterfall.
            var lp = WorldLayout.LedgePondCenter;
            h = Mathf.Lerp(h, WorldLayout.LedgePondWaterY - 1.4f, WorldLayout.CircleMask(x, z, lp.x, lp.z, 5.5f, 4f));
            var ll = WorldLayout.LowerLakeCenter;
            h = Mathf.Lerp(h, 1.5f, WorldLayout.CircleMask(x, z, ll.x, ll.z, 12f, 14f));

            // Great Lake basin (water 8 m, bed ~0.6 m).
            float lake = WorldLayout.EllipseMask(x, z, 50f, 108f, 50f, 46f, 0.62f);
            h = Mathf.Lerp(h, 0.6f, lake);

            // Radioactive pond.
            var rp = WorldLayout.RadPondCenter;
            // Rocky gully: walls east and west of the pond funnel the player
            // across the stepping stones to the cave mouth behind it.
            h = Mathf.Max(h, 25f * WorldLayout.RectMask(x, z, rp.x - 22f, rp.z + 4f, 9f, 36f, 7f));
            h = Mathf.Max(h, 25f * WorldLayout.RectMask(x, z, rp.x + 21f, rp.z + 4f, 9f, 36f, 7f));
            h = Mathf.Lerp(h, 7.5f, WorldLayout.CircleMask(x, z, rp.x, rp.z, 11f, 6f));

            // Keep solid rock above every cave tunnel.
            h = ApplyCaveCover(x, z, h, lake);

            // Cut a notch in front of each cave mouth so the tunnel opens out of
            // a rock face (the hill stays behind the mouth plane).
            h = MouthCut(x, z, h, WorldLayout.CaveEntry[1].p, WorldLayout.CaveEntry[0].p, 18f);
            h = MouthCut(x, z, h, WorldLayout.CaveExit[1].p, WorldLayout.CaveExit[2].p, 26f);

            // Island rim: the ground crumbles down a few metres over the last
            // stretch, then the terrain is cut (holes) and the rock underside
            // takes over. See CutRimHoles / BuildUnderside.
            float edge = WorldLayout.IslandEdgeDistance(x, z);
            float lip = 1f - WorldLayout.Smooth(0f, 10f, edge);
            h -= lip * (3f + 3f * Fbm(x * 0.09f, z * 0.09f, 2));

            return Mathf.Max(h, 0.5f);
        }

        /// <summary>
        /// Lop-sided mountain: long, terraced west/north/south flanks for the
        /// zig-zag climb, a sheer east face for the waterfall, a flat summit
        /// plateau at Y = 120 and a rock spire that hides island 2 from the west.
        /// </summary>
        public static float MountainHeight(float x, float z)
        {
            var c = WorldLayout.MountainCenter;
            float dx = x - c.x, dz = z - c.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d > 140f) return 0f;

            float ang = Mathf.Atan2(dz, dx);              // 0 = east
            float east = Mathf.Max(0f, Mathf.Cos(ang));     // 1 facing east
            // Footprint radius: 50 m on the cliff (east) side, 82 m west, 95 m north/south.
            float foot = Mathf.Lerp(95f, 82f, Mathf.Max(0f, -Mathf.Cos(ang)));
            foot = Mathf.Lerp(foot, 50f, Mathf.Pow(east, 0.7f));
            foot += (Mathf.PerlinNoise(Mathf.Cos(ang) * 2.2f + 5f, Mathf.Sin(ang) * 2.2f + 5f) - 0.5f) * 16f;

            float plateau = WorldLayout.SummitPlateauRadius;
            float t = Mathf.Clamp01((d - plateau) / Mathf.Max(1f, foot - plateau));

            // Steeper exponent on the cliff side.
            float k = Mathf.Lerp(1.35f, 0.55f, east);
            float m = WorldLayout.SummitY * Mathf.Pow(1f - t, k);

            // Terraces on the climbable flanks (ledges every ~14 m of height).
            float terr = m / 14f;
            float stepped = (Mathf.Floor(terr) + WorldLayout.Smooth(0.55f, 1f, terr - Mathf.Floor(terr))) * 14f;
            m = Mathf.Lerp(m, stepped, 0.55f * (1f - east) * WorldLayout.Smooth(0.05f, 0.25f, t));

            // Craggy noise, strongest mid-slope.
            float crag = (Fbm(x * 0.045f, z * 0.045f, 3) - 0.5f) * 18f * Mathf.Sin(t * Mathf.PI);
            m += crag;

            // Flat summit plateau.
            m = Mathf.Lerp(m, WorldLayout.SummitY, 1f - WorldLayout.Smooth(plateau - 4f, plateau + 2f, d));

            // North-west spire: the visual occluder between the west zones and island 2.
            var sp = WorldLayout.MountainCrag;
            float sd = Vector2.Distance(new Vector2(x, z), new Vector2(sp.x, sp.z));
            float spire = sp.y * Mathf.Pow(1f - WorldLayout.Smooth(0f, 16f, sd), 0.8f);
            m = Mathf.Max(m, spire);

            // Fade the whole thing into the surrounding ground.
            if (t >= 1f) m = 0f;
            return m;
        }

        public static float Fbm(float x, float z, int octaves)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Mathf.PerlinNoise(x * (1f + i) + 127.3f, z * (1f + i) + 311.7f) * amp;
                norm += amp;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        private static void BuildCoverSamples()
        {
            var list = new List<CoverSample>();
            AddTunnelSamples(list, WorldLayout.CaveEntry, true, false);
            AddTunnelSamples(list, WorldLayout.CaveMainPath, false, false);
            AddTunnelSamples(list, WorldLayout.CaveShortcut, false, false);
            AddTunnelSamples(list, WorldLayout.CaveExit, false, true);
            _cover = list.ToArray();

            _coverMinX = _coverMaxX = _coverMinZ = _coverMaxZ = 0f;
            if (_cover.Length == 0) { _coverBoxValid = false; return; }
            _coverMinX = _coverMaxX = _cover[0].x;
            _coverMinZ = _coverMaxZ = _cover[0].z;
            foreach (var s in _cover)
            {
                _coverMinX = Mathf.Min(_coverMinX, s.x); _coverMaxX = Mathf.Max(_coverMaxX, s.x);
                _coverMinZ = Mathf.Min(_coverMinZ, s.z); _coverMaxZ = Mathf.Max(_coverMaxZ, s.z);
            }
            _coverMinX -= 30f; _coverMaxX += 30f;
            _coverMinZ -= 30f; _coverMaxZ += 30f;
            _coverBoxValid = true;
        }

        private static void AddTunnelSamples(List<CoverSample> list, CaveNode[] nodes, bool fadeStart, bool fadeEnd)
        {
            // Total length, used for the mouth fades.
            float total = 0f;
            for (int i = 0; i < nodes.Length - 1; i++) total += Vector3.Distance(nodes[i].p, nodes[i + 1].p);
            if (total <= 0.01f) return;

            float walked = 0f;
            for (int i = 0; i < nodes.Length - 1; i++)
            {
                Vector3 a = nodes[i].p, b = nodes[i + 1].p;
                float seg = Vector3.Distance(a, b);
                float ceilA = nodes[i].CeilingY, ceilB = nodes[i + 1].CeilingY;
                int steps = Mathf.Max(1, Mathf.CeilToInt(seg));
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    float along = (walked + seg * t) / total;
                    float w = 1f;
                    if (fadeStart) w *= Mathf.Clamp01(WorldLayout.Smooth(0.02f, 0.14f, along));
                    if (fadeEnd) w *= 1f - Mathf.Clamp01(WorldLayout.Smooth(0.86f, 0.98f, along));
                    list.Add(new CoverSample
                    {
                        x = Mathf.Lerp(a.x, b.x, t),
                        z = Mathf.Lerp(a.z, b.z, t),
                        ceiling = Mathf.Lerp(ceilA, ceilB, t),
                        floor = Mathf.Lerp(a.y, b.y, t),
                        rx = Mathf.Lerp(nodes[i].rx, nodes[i + 1].rx, t),
                        weight = w
                    });
                }
                walked += seg;
            }
        }

        /// <summary>Lowers the ground to the mouth floor in a 10 m wide notch running `reach` metres out of the mouth.</summary>
        private static float MouthCut(float x, float z, float h, Vector3 inner, Vector3 mouth, float reach)
        {
            Vector2 outward = new Vector2(mouth.x - inner.x, mouth.z - inner.z).normalized;
            Vector2 d = new Vector2(x - mouth.x, z - mouth.z);
            float f = Vector2.Dot(d, outward);
            float lateral = Mathf.Abs(d.x * outward.y - d.y * outward.x);
            if (f < -3f || f > reach + 12f) return h;
            float w = (1f - WorldLayout.Smooth(4.5f, 10f, lateral))
                      * WorldLayout.Smooth(-2.5f, -0.5f, f)
                      * (1f - WorldLayout.Smooth(reach, reach + 12f, f));
            float target = mouth.y - 0.05f + Mathf.Max(0f, f) * 0.03f;
            return Mathf.Lerp(h, Mathf.Min(h, target), w);
        }

        private static bool InFrontOfMouth(float x, float z, Vector3 inner, Vector3 mouth)
        {
            Vector2 outward = new Vector2(mouth.x - inner.x, mouth.z - inner.z).normalized;
            Vector2 d = new Vector2(x - mouth.x, z - mouth.z);
            float f = Vector2.Dot(d, outward);
            float lateral = Mathf.Abs(d.x * outward.y - d.y * outward.x);
            return f > -0.4f && lateral < 10f;
        }

        private static float ApplyCaveCover(float x, float z, float h, float lakeMask)
        {
            if (!_coverBoxValid) return h;
            if (x < _coverMinX || x > _coverMaxX || z < _coverMinZ || z > _coverMaxZ) return h;

            float bestInfluence = 0f;
            float bestCeiling = 0f;
            for (int i = 0; i < _cover.Length; i++)
            {
                var s = _cover[i];
                if (s.weight <= 0.001f) continue;
                float dx = x - s.x, dz = z - s.z;
                float d2 = dx * dx + dz * dz;
                const float range = 32f;
                if (d2 > range * range) continue;
                float influence = (1f - WorldLayout.Smooth(12f, range, Mathf.Sqrt(d2))) * s.weight;
                if (influence > bestInfluence) { bestInfluence = influence; bestCeiling = s.ceiling; }
            }

            if (bestInfluence <= 0.001f) return h;
            float roof = bestCeiling + 9f + 4f * Fbm(x * 0.06f, z * 0.06f, 2);
            return Mathf.Lerp(h, Mathf.Max(h, roof), bestInfluence * (1f - lakeMask));
        }

        // ------------------------------------------------------------------
        // Splatmap
        // ------------------------------------------------------------------

        public static TerrainLayer[] LoadTerrainLayers()
        {
            string[] sources =
            {
                "Assets/TerrainSampleAssets/TerrainLayers/Grass_Dry_TerrainLayer.terrainlayer",
                "Assets/TerrainSampleAssets/TerrainLayers/Muddy_TerrainLayer.terrainlayer",
                "Assets/TerrainSampleAssets/TerrainLayers/Rock_TerrainLayer.terrainlayer",
                "Assets/_TerrainAutoUpgrade/layer_GR_Asphalt1_ASGR_Asphalt1_Nd261c09ae55ba1e3.terrainlayer",
                "Assets/TerrainSampleAssets/TerrainLayers/Tidal_Pools_TerrainLayer.terrainlayer",
            };
            float[] tiles = { 9f, 9f, 14f, 7f, 10f };

            WorldAssets.EnsureFolder(TerrainFolder + "/Layers");
            var layers = new TerrainLayer[sources.Length];
            for (int i = 0; i < sources.Length; i++)
            {
                var src = AssetDatabase.LoadAssetAtPath<TerrainLayer>(sources[i]);
                if (src == null)
                {
                    Debug.LogWarning($"[World] Missing terrain layer {sources[i]}");
                    continue;
                }
                string path = $"{TerrainFolder}/Layers/{src.name}_Island01.terrainlayer";
                var copy = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
                if (copy == null)
                {
                    copy = Object.Instantiate(src);
                    copy.name = src.name + "_Island01";
                    AssetDatabase.CreateAsset(copy, path);
                }
                copy.tileSize = new Vector2(tiles[i], tiles[i]);
                EditorUtility.SetDirty(copy);
                layers[i] = copy;
            }
            return layers;
        }

        private static float[,,] BuildAlphamaps(float[,] metres, float cell)
        {
            int res = AlphaRes;
            var map = new float[res, res, 5];
            float step = WorldLayout.IslandSize / res;

            for (int z = 0; z < res; z++)
            {
                float wz = -WorldLayout.IslandCornerOffset + (z + 0.5f) * step;
                int hz = Mathf.Clamp(Mathf.RoundToInt((wz + WorldLayout.IslandCornerOffset) / cell), 1, HeightRes - 2);
                int z0 = Mathf.Clamp(hz - 1, 0, HeightRes - 1);
                int z1 = Mathf.Clamp(hz + 1, 0, HeightRes - 1);

                for (int x = 0; x < res; x++)
                {
                    float wx = -WorldLayout.IslandCornerOffset + (x + 0.5f) * step;
                    int hx = Mathf.Clamp(Mathf.RoundToInt((wx + WorldLayout.IslandCornerOffset) / cell), 1, HeightRes - 2);
                    int x0 = Mathf.Clamp(hx - 1, 0, HeightRes - 1);
                    int x1 = Mathf.Clamp(hx + 1, 0, HeightRes - 1);

                    float dhx = (metres[hz, x1] - metres[hz, x0]) / (2f * cell);
                    float dhz = (metres[z1, hx] - metres[z0, hx]) / (2f * cell);
                    float slope = Mathf.Atan(Mathf.Sqrt(dhx * dhx + dhz * dhz)) * Mathf.Rad2Deg;
                    float height = metres[hz, hx];

                    float rock = WorldLayout.Smooth(30f, 46f, slope);
                    float lake = WorldLayout.EllipseMask(wx, wz, 50f, 108f, 50f, 46f, 0.62f);
                    float pond = WorldLayout.CircleMask(wx, wz, WorldLayout.RadPondCenter.x, WorldLayout.RadPondCenter.z, 11f, 6f);
                    float lowerLake = WorldLayout.CircleMask(wx, wz, WorldLayout.LowerLakeCenter.x, WorldLayout.LowerLakeCenter.z, 12f, 14f);
                    float silt = Mathf.Clamp01(Mathf.Max(Mathf.Max(lake, pond), lowerLake) * 1.4f);
                    if (height > 10.5f) silt *= Mathf.Clamp01(1f - (height - 10.5f) * 0.35f);

                    float town = WorldLayout.RectMask(wx, wz, -140f, -80f, 110f, 90f, 20f);
                    float housing = WorldLayout.RectMask(wx, wz, 160f, -90f, 85f, 70f, 18f);
                    float asphalt = Mathf.Clamp01(Mathf.Max(town, housing));
                    if (height > 30f) asphalt = 0f;

                    float woods = WorldLayout.EllipseMask(wx, wz, -70f, 40f, 120f, 95f, 0.55f);
                    float mud = Mathf.Clamp01(woods * 0.85f);

                    float wRock = rock;
                    float wAsphalt = asphalt * (1f - wRock) * 0.95f;
                    float wSilt = silt * (1f - wRock - wAsphalt);
                    float wMud = mud * Mathf.Clamp01(1f - wRock - wAsphalt - wSilt);
                    float wGrass = Mathf.Clamp01(1f - wRock - wAsphalt - wSilt - wMud);

                    float sum = wRock + wAsphalt + wSilt + wMud + wGrass;
                    if (sum < 0.0001f) { wGrass = 1f; sum = 1f; }

                    map[z, x, 0] = wGrass / sum;
                    map[z, x, 1] = wMud / sum;
                    map[z, x, 2] = wRock / sum;
                    map[z, x, 3] = wAsphalt / sum;
                    map[z, x, 4] = wSilt / sum;
                }
            }
            return map;
        }

        private static void CutHatchHole(TerrainData td, float[,] metres, float cell)
        {
            int res = td.holesResolution;
            if (res <= 0) return;

            // Unity convention: true = solid surface, false = hole.
            // Everything past the broken rim is cut away so the island has an
            // irregular outline instead of a square tile edge.
            var holes = new bool[res, res];
            float step = WorldLayout.IslandSize / res;
            for (int hz = 0; hz < res; hz++)
            {
                float wz = -WorldLayout.IslandCornerOffset + (hz + 0.5f) * step;
                for (int hx = 0; hx < res; hx++)
                {
                    float wx = -WorldLayout.IslandCornerOffset + (hx + 0.5f) * step;
                    holes[hz, hx] = WorldLayout.IslandEdgeDistance(wx, wz) > 0f;
                }
            }

            // Cave mouths: open the terrain wherever it cuts through a tunnel
            // (ground lower than the tunnel ceiling over the tunnel footprint).
            int hm = metres.GetLength(0);
            for (int hz = 0; hz < res; hz++)
            {
                float wz = -WorldLayout.IslandCornerOffset + (hz + 0.5f) * step;
                if (wz < _coverMinZ || wz > _coverMaxZ) continue;
                for (int hx = 0; hx < res; hx++)
                {
                    float wx = -WorldLayout.IslandCornerOffset + (hx + 0.5f) * step;
                    if (wx < _coverMinX || wx > _coverMaxX) continue;
                    // Hole cell (hx, hz) is the terrain quad between height samples hx..hx+1, hz..hz+1.
                    int ix = Mathf.Clamp(hx, 0, hm - 2);
                    int iz = Mathf.Clamp(hz, 0, hm - 2);
                    // Use the whole terrain quad: any quad that dips into the tunnel is cut,
                    // so no sloped sliver is left across a doorway.
                    int ix1 = Mathf.Min(ix + 1, hm - 1), iz1 = Mathf.Min(iz + 1, hm - 1);
                    float gMax = Mathf.Max(Mathf.Max(metres[iz, ix], metres[iz, ix1]), Mathf.Max(metres[iz1, ix], metres[iz1, ix1]));
                    float gMin = Mathf.Min(Mathf.Min(metres[iz, ix], metres[iz, ix1]), Mathf.Min(metres[iz1, ix], metres[iz1, ix1]));
                    // Keep the ground solid in front of each mouth plane so the
                    // walk-in floor has no gap where the tunnel mesh begins.
                    if (InFrontOfMouth(wx, wz, WorldLayout.CaveEntry[1].p, WorldLayout.CaveEntry[0].p) ||
                        InFrontOfMouth(wx, wz, WorldLayout.CaveExit[1].p, WorldLayout.CaveExit[2].p)) continue;
                    for (int i = 0; i < _cover.Length; i++)
                    {
                        var c = _cover[i];
                        float dx = wx - c.x, dz = wz - c.z;
                        float lim = c.rx * 0.92f;
                        if (dx * dx + dz * dz > lim * lim) continue;
                        if (gMax > c.floor + 0.25f && gMin < c.ceiling + 0.6f) { holes[hz, hx] = false; break; }
                    }
                }
            }

            foreach (var hatch in new[] { WorldLayout.BunkerHatchWorld, WorldLayout.ChurchBunkerHatch })
            {
            float half = WorldLayout.BunkerShaftSize * 0.5f + 0.25f;

            float minX = hatch.x - half, maxX = hatch.x + half;
            float minZ = hatch.z - half, maxZ = hatch.z + half;

            int x0 = Mathf.Clamp(Mathf.FloorToInt((minX + WorldLayout.IslandCornerOffset) / WorldLayout.IslandSize * res), 0, res - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((maxX + WorldLayout.IslandCornerOffset) / WorldLayout.IslandSize * res), 0, res - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((minZ + WorldLayout.IslandCornerOffset) / WorldLayout.IslandSize * res), 0, res - 1);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((maxZ + WorldLayout.IslandCornerOffset) / WorldLayout.IslandSize * res), 0, res - 1);

            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    holes[z, x] = false;
            }

            td.SetHoles(0, 0, holes);
        }

        private static Material BuildTerrainMaterial()
        {
            string path = WorldAssets.MaterialFolder + "/M_Terrain_Island01.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                if (shader == null) shader = Shader.Find("Nature/Terrain/Standard");
                mat = new Material(shader) { name = "M_Terrain_Island01" };
                WorldAssets.EnsureFolder(WorldAssets.MaterialFolder);
                AssetDatabase.CreateAsset(mat, path);
            }
            return mat;
        }

        // ------------------------------------------------------------------
        // Floating island underside
        // ------------------------------------------------------------------

        /// <summary>World-space point on island 1's broken rim for a direction (radians).</summary>
        public static Vector2 IslandEdgePoint(float angle, float extra = 0f)
        {
            float cx = Mathf.Cos(angle), sz = Mathf.Sin(angle);
            float unit = WorldLayout.IslandRadius(cx, sz); // squircle radius is 1-homogeneous
            float r = (WorldLayout.IslandEdgeRadius(angle) + extra) / Mathf.Max(0.0001f, unit);
            return new Vector2(cx * r, sz * r);
        }

        private static void BuildUnderside(Transform islandRoot)
        {
            var mesh = BuildRockChunk(
                "Island01_Underside",
                ang => IslandEdgePoint(ang),
                (x, z) => EvalHeight(x, z),
                new Vector2(10f, 0f),
                depth: 150f,
                seed: 11f);

            string meshPath = TerrainFolder + "/Island01_Underside.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var go = new GameObject("Underside_FloatingRockMesh_01");
            go.transform.SetParent(islandRoot, false);
            go.transform.position = Vector3.zero;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = RockMaterial();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>Rock material using the terrain rock layer's textures, for undersides and cliffs.</summary>
        public static Material RockMaterial()
        {
            var mat = WorldAssets.Get("M_IslandRock", new Color(0.62f, 0.56f, 0.50f), 0.08f);
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(TerrainFolder + "/Layers/Rock_TerrainLayer_Island01.terrainlayer");
            if (layer != null)
            {
                if (layer.diffuseTexture != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", layer.diffuseTexture);
                if (layer.normalMapTexture != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", layer.normalMapTexture);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Builds an inverted, craggy rock mass hanging under an island outline.
        /// ring 0 sits just under the terrain (hidden), ring 1 is a lip just past
        /// the rim, then the wall bulges and tapers down to a tip `depth` below.
        /// </summary>
        public static Mesh BuildRockChunk(string name, System.Func<float, Vector2> edgeAt,
            System.Func<float, float, float> topHeight, Vector2 tipOffset, float depth, float seed,
            int ring = 240, int bands = 18)
        {

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            var edge = new Vector2[ring];
            var topY = new float[ring];
            Vector2 centre = Vector2.zero;
            for (int i = 0; i < ring; i++)
            {
                float ang = i / (float)ring * Mathf.PI * 2f;
                edge[i] = edgeAt(ang);
                centre += edge[i];
            }
            centre /= ring;
            for (int i = 0; i < ring; i++)
            {
                Vector2 inner = Vector2.Lerp(edge[i], centre, 3f / Mathf.Max(1f, (edge[i] - centre).magnitude));
                topY[i] = topHeight(inner.x, inner.y);
            }

            float circumference = 0f;
            for (int i = 0; i < ring; i++) circumference += (edge[(i + 1) % ring] - edge[i]).magnitude;

            float bottomY = 0f;
            for (int b = 0; b <= bands + 1; b++)
            {
                for (int i = 0; i < ring; i++)
                {
                    float ang = i / (float)ring * Mathf.PI * 2f;
                    float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                    Vector2 dir = edge[i] - centre;
                    Vector3 p;

                    if (b == 0)
                    {
                        // Hidden under the terrain, 2.5 m inside the rim.
                        Vector2 q = edge[i] - dir.normalized * 2.5f;
                        p = new Vector3(q.x, topY[i] - 0.6f, q.y);
                    }
                    else if (b == 1)
                    {
                        // Lip just past the rim.
                        Vector2 q = edge[i] + dir.normalized * 1.2f;
                        p = new Vector3(q.x, topY[i] - 1.8f, q.y);
                    }
                    else
                    {
                        float f = (b - 1) / (float)bands;                 // 0..1 down the wall
                        float n = Mathf.PerlinNoise(ca * 3f + seed, sa * 3f + f * 2.5f + seed);
                        float n2 = Mathf.PerlinNoise(ca * 9f + seed * 2f, sa * 9f + f * 6f);
                        // Bulge out a little below the lip, then taper hard.
                        float shape = (1f + 0.10f * Mathf.Sin(Mathf.Min(1f, f * 3f) * Mathf.PI)) * Mathf.Pow(1f - f, 1.25f);
                        shape *= 1f + (n - 0.5f) * 0.38f * f + (n2 - 0.5f) * 0.12f;
                        Vector2 tip = centre + tipOffset;
                        Vector2 q = Vector2.Lerp(tip, centre + dir * 1.02f, shape);
                        float localDepth = depth * (0.75f + 0.5f * Mathf.PerlinNoise(ca * 1.4f + seed, sa * 1.4f));
                        float y = Mathf.Lerp(topY[i] - 1.8f, -localDepth, Mathf.Pow(f, 0.85f));
                        y += (n2 - 0.5f) * 6f * f;
                        p = new Vector3(q.x, y, q.y);
                        bottomY = Mathf.Min(bottomY, y);
                    }

                    verts.Add(p);
                    uvs.Add(new Vector2(i / (float)ring * circumference / 14f, p.y / 14f));
                }
            }

            int rows = bands + 2;
            for (int b = 0; b < rows - 1; b++)
            {
                int rowA = b * ring, rowB = (b + 1) * ring;
                for (int i = 0; i < ring; i++)
                {
                    int i2 = (i + 1) % ring;
                    int a = rowA + i, bb = rowA + i2, c = rowB + i, d = rowB + i2;
                    tris.Add(a); tris.Add(bb); tris.Add(c);
                    tris.Add(bb); tris.Add(d); tris.Add(c);
                }
            }

            int tipIndex = verts.Count;
            Vector2 t2 = centre + tipOffset;
            verts.Add(new Vector3(t2.x, bottomY - 25f, t2.y));
            uvs.Add(new Vector2(0f, (bottomY - 25f) / 14f));
            int last = (rows - 1) * ring;
            for (int i = 0; i < ring; i++)
            {
                int i2 = (i + 1) % ring;
                tris.Add(last + i); tris.Add(last + i2); tris.Add(tipIndex);
            }

            // Make sure the wall faces outwards (test a wall triangle).
            int probe = 2 * ring * 6; // first triangle of band 2
            Vector3 v0 = verts[tris[probe]], v1 = verts[tris[probe + 1]], v2 = verts[tris[probe + 2]];
            Vector3 nrm = Vector3.Cross(v1 - v0, v2 - v0);
            Vector3 outward = new Vector3(v0.x - centre.x, 0f, v0.z - centre.y);
            if (Vector3.Dot(nrm, outward) < 0f)
                for (int i = 0; i < tris.Count; i += 3) { int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp; }

            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------
        // Water
        // ------------------------------------------------------------------

        public static void BuildWater(Transform islandRoot)
        {
            var waterRoot = new GameObject("Water_Bodies");
            waterRoot.transform.SetParent(islandRoot, false);

            AddWater(waterRoot.transform, "Water_GreatLake", WorldLayout.GreatLakeCenter,
                new Vector3(104f, 0.6f, 94f), WorldLayout.GreatLakeWaterY,
                new Color(0.16f, 0.26f, 0.22f, 0.82f));

            AddWater(waterRoot.transform, "Water_RadioactivePond", WorldLayout.RadPondCenter,
                new Vector3(26f, 0.4f, 26f), WorldLayout.RadPondWaterY,
                new Color(0.32f, 0.85f, 0.18f, 0.85f));

            AddWater(waterRoot.transform, "Water_LedgePond", WorldLayout.LedgePondCenter,
                new Vector3(11f, 0.4f, 11f), WorldLayout.LedgePondWaterY,
                new Color(0.35f, 0.55f, 0.55f, 0.75f));

            AddWater(waterRoot.transform, "Water_LowerLake", WorldLayout.LowerLakeCenter,
                new Vector3(26f, 0.4f, 26f), WorldLayout.LowerLakeWaterY,
                new Color(0.2f, 0.35f, 0.36f, 0.8f));

            // Act V flood plane for the cave shortcut - disabled until the storm.
            var flood = AddWater(waterRoot.transform, "FloodWater_Cave_ActV", WorldLayout.CaveFloodCenter,
                new Vector3(WorldLayout.CaveFloodSize.x, 0.4f, WorldLayout.CaveFloodSize.z), WorldLayout.CaveFloodY,
                new Color(0.2f, 0.3f, 0.3f, 0.75f));
            flood.SetActive(false);
        }

        private static GameObject AddWater(Transform parent, string name, Vector3 center, Vector3 size, float surfaceY, Color color)
        {
            var mat = WorldAssets.GetTransparent($"M_{name}", color);
            var go = WorldAssets.Box(parent, name, Vector3.zero, size, mat, false);
            go.transform.position = new Vector3(center.x, surfaceY - size.y * 0.5f, center.z);
            return go;
        }
    }
}
