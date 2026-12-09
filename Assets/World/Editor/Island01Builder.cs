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
        const string KeepHeightsPref = "2042.KeepIsland1Heights";
        /// <summary>Step 1 keeps the island's current heights (hand sculpting) instead of generating them. Default on.</summary>
        public static bool KeepHeights => EditorPrefs.GetBool(KeepHeightsPref, true);

        [MenuItem("Subject 22/Keep Island 1 Hand-Sculpted Heights", priority = 201)]
        static void ToggleKeepHeights() => EditorPrefs.SetBool(KeepHeightsPref, !KeepHeights);

        [MenuItem("Subject 22/Keep Island 1 Hand-Sculpted Heights", true)]
        static bool ToggleKeepHeightsCheck() { Menu.SetChecked("Subject 22/Keep Island 1 Hand-Sculpted Heights", KeepHeights); return true; }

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

            // Hand sculpting (9 Dec: the ground raised by the bunker) lives only in the heightmap: keep it unless the
            // team asks for fresh heights (Subject 22 > Keep Island 1 Hand-Sculpted Heights).
            float[,] kept = null;
            var oldTd = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath);
            if (oldTd != null && KeepHeights && oldTd.heightmapResolution == HeightRes)
                kept = oldTd.GetHeights(0, 0, HeightRes, HeightRes);
            if (oldTd != null)
                AssetDatabase.DeleteAsset(TerrainDataPath);

            var td = new TerrainData { name = "TerrainData_Island01" };
            td.heightmapResolution = HeightRes;
            // A grass/detail map (~0.6 m cells over 600 m). Without it (resolution 0) Paint Details did nothing.
            if (td.detailResolution < 1024) td.SetDetailResolution(1024, 32);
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

            SmoothHeights(metres, heights, cell);
            if (kept != null)
            {
                heights = kept;
                for (int z = 0; z < HeightRes; z++)
                    for (int x = 0; x < HeightRes; x++) metres[z, x] = kept[z, x] * WorldLayout.IslandMaxHeight;
                Debug.Log("Island01Builder: kept the current (hand-sculpted) heights");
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

            // Hills, and mountain ranges along the rim, away from the play areas.
            h += Relief(x, z) * (1f - PlayAreaMask(x, z));

            // Upland woods.
            h += 6f * WorldLayout.EllipseMask(x, z, -70f, 40f, 120f, 95f, 0.55f);

            // Level ground the acts are built on (organic outlines, no straight edges).
            h = Mathf.Lerp(h, 12f, OrganicRect(x, z, -140f, -80f, 110f, 90f, 32f, 1f));   // town
            h = Mathf.Lerp(h, 12f, WorldLayout.CircleMask(x, z, -180f, -180f, 18f, 26f));  // bunker
            h = Mathf.Lerp(h, 16f, OrganicRect(x, z, 160f, -90f, 85f, 70f, 30f, 2f));     // housing

            // Cave mouths sit on level terraces.
            h = Mathf.Lerp(h, 11.0f, WorldLayout.CircleMask(x, z, -55f, 70f, 9f, 16f));
            h = Mathf.Lerp(h, 10.8f, WorldLayout.CircleMask(x, z, -5f, 127f, 9f, 16f));
            h = Mathf.Lerp(h, 11.0f, WorldLayout.CircleMask(x, z, WorldLayout.RockShelter.x, WorldLayout.RockShelter.z, 5f, 6f)); // rock shelter

            // Great Lake basin (water 8 m, bed ~0.6 m). It joins the mountain moat in the east.
            float lake = WorldLayout.EllipseMask(x, z, 50f, 108f, 50f, 46f, 0.62f);
            h = Mathf.Lerp(h, 0.6f, lake);

            // Radioactive pond in a rocky gully: ragged rock walls east and west
            // funnel the player across the stepping stones to the cave mouth.
            var rp = WorldLayout.RadPondCenter;
            float wallH = 19f + 9f * Fbm(x * 0.07f, z * 0.07f, 3);
            h = Mathf.Max(h, wallH * OrganicRect(x, z, rp.x - 22f, rp.z + 4f, 9f, 36f, 8f, 3f));
            h = Mathf.Max(h, wallH * OrganicRect(x, z, rp.x + 21f, rp.z + 4f, 9f, 36f, 8f, 4f));
            h = Mathf.Lerp(h, 7.5f, WorldLayout.CircleMask(x, z, rp.x, rp.z, 11f, 6f));

            // Keep solid rock above every cave tunnel.
            h = ApplyCaveCover(x, z, h, lake);

            // Cut a notch in front of each cave mouth so the tunnel opens out of
            // a rock face (the hill stays behind the mouth plane).
            h = MouthCut(x, z, h, WorldLayout.CaveEntry[1].p, WorldLayout.CaveEntry[0].p, 18f);
            h = MouthCut(x, z, h, WorldLayout.CaveExit[1].p, WorldLayout.CaveExit[2].p, 26f);

            // The mountain massif standing in its moat, with the west-face routes.
            h = MountainAndMoat(x, z, h);

            // Island rim: the ground crumbles down a few metres over the last
            // stretch, then the terrain is cut (holes) and the rock underside
            // takes over. See CutRimHoles / BuildUnderside.
            float edge = WorldLayout.IslandEdgeDistance(x, z);
            float lip = 1f - WorldLayout.Smooth(0f, 10f, edge);
            h -= lip * (3f + 3f * Fbm(x * 0.09f, z * 0.09f, 2));

            return Mathf.Max(h, 0.5f);
        }

        /// <summary>1 over the places the story plays out (kept walkable and level-ish), 0 in the wild.</summary>
        public static float PlayAreaMask(float x, float z)
        {
            float m = 0f;
            m = Mathf.Max(m, WorldLayout.CircleMask(x, z, -180f, -180f, 40f, 40f));   // bunker
            m = Mathf.Max(m, WorldLayout.CircleMask(x, z, -235f, -190f, 30f, 30f));   // cliff edge, first view of the clouds
            m = Mathf.Max(m, WorldLayout.CircleMask(x, z, -160f, -130f, 40f, 40f));   // bunker -> town walk
            m = Mathf.Max(m, WorldLayout.CircleMask(x, z, -140f, -80f, 80f, 45f));    // town
            m = Mathf.Max(m, WorldLayout.CircleMask(x, z, -85f, 40f, 80f, 40f));      // camp, woods, pond, cave entrance
            m = Mathf.Max(m, WorldLayout.CircleMask(x, z, -20f, 110f, 50f, 35f));     // cave exit, rock shelter
            m = Mathf.Max(m, WorldLayout.CircleMask(x, z, 50f, 108f, 75f, 30f));      // Great Lake
            m = Mathf.Max(m, WorldLayout.CircleMask(x, z, 175f, 95f, 140f, 30f));     // mountain + moat
            m = Mathf.Max(m, WorldLayout.CircleMask(x, z, 160f, -90f, 70f, 40f));     // housing
            m = Mathf.Max(m, WorldLayout.CircleMask(x, z, 270f, 200f, 45f, 30f));     // bridge headland
            m = Mathf.Max(m, WorldLayout.CircleMask(x, z, 20f, -40f, 60f, 50f));      // open ground between town and housing
            return m;
        }

        /// <summary>Rolling hills plus ridged mountain ranges in a band just inside the rim.</summary>
        private static float Relief(float x, float z)
        {
            float hills = (Fbm(x * 0.0055f + 3f, z * 0.0055f + 9f, 4) - 0.45f) * 26f;

            float edge = WorldLayout.IslandEdgeDistance(x, z);
            float band = WorldLayout.Smooth(10f, 42f, edge) * (1f - WorldLayout.Smooth(80f, 125f, edge));
            if (band <= 0f) return hills;
            float ang = Mathf.Atan2(z, x);
            float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
            // Ranges with passes between them.
            float arc = WorldLayout.Smooth(0.32f, 0.52f, Mathf.PerlinNoise(ca * 1.5f + 20f, sa * 1.5f + 20f));
            float r1 = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.011f + 50f, z * 0.011f + 50f) * 2f - 1f);
            float r2 = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.029f + 10f, z * 0.029f + 70f) * 2f - 1f);
            float r3 = Mathf.PerlinNoise(x * 0.08f + 3f, z * 0.08f + 1f);
            float ridge = r1 * r1 * 0.72f + r2 * r2 * 0.22f + r3 * 0.06f;
            return hills + 64f * band * arc * ridge;
        }

        /// <summary>Rounded, noise-warped rectangle mask (1 inside, 0 outside after `feather` m).</summary>
        public static float OrganicRect(float x, float z, float cx, float cz, float width, float height, float feather, float seed)
        {
            float warp = feather * 0.9f;
            float wx = x + (Mathf.PerlinNoise(x * 0.025f + seed * 13.1f, z * 0.025f + 4.2f) - 0.5f) * warp;
            float wz = z + (Mathf.PerlinNoise(x * 0.025f + 7.7f, z * 0.025f + seed * 9.3f) - 0.5f) * warp;
            float r = Mathf.Min(width, height) * 0.3f;
            float qx = Mathf.Abs(wx - cx) - width * 0.5f + r;
            float qz = Mathf.Abs(wz - cz) - height * 0.5f + r;
            float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qz, 0f) * Mathf.Max(qz, 0f))
                            + Mathf.Min(Mathf.Max(qx, qz), 0f) - r;
            return 1f - WorldLayout.Smooth(0f, feather, outside);
        }

        // ------------------------------------------------------------------
        // Mountain massif + moat
        // ------------------------------------------------------------------

        private static float RouteSector(float angDeg, float d = 60f)
        {
            float off = Mathf.Abs(Mathf.DeltaAngle(angDeg, WorldLayout.RouteSectorDeg));
            // Ragged side edges: the stepped face ends in broken buttresses, not a clean slice.
            off += (Mathf.PerlinNoise(d * 0.06f + 3.3f, angDeg * 0.02f + 8.1f) - 0.5f) * 9f;
            return 1f - WorldLayout.Smooth(WorldLayout.RouteSectorHalfDeg, WorldLayout.RouteSectorHalfDeg + 7f, off);
        }

        /// <summary>Radius of west-face riser i at this angle: all risers wander together (+-5 m), plus a little each.</summary>
        public static float RiserRadius(int i, float angDeg)
        {
            float a = angDeg * Mathf.Deg2Rad;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            float shared = (Mathf.PerlinNoise(ca * 3.1f + 61f, sa * 3.1f + 12f) - 0.5f) * 10f;
            float own = (Mathf.PerlinNoise(ca * 7.3f + i * 17.7f, sa * 7.3f + i * 5.1f) - 0.5f) * 3f;
            float r = WorldLayout.MountainBenches[i].x + shared + own;
            if (i == WorldLayout.MountainBenches.Length - 1) r = Mathf.Max(r, WorldLayout.SummitPlateauRadius + 1f);
            return r;
        }

        /// <summary>Shore radius of the massif for a direction (degrees): where its cliffs meet the moat.</summary>
        public static float MountainShoreRadius(float angDeg)
        {
            float a = angDeg * Mathf.Deg2Rad;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            float east = Mathf.Max(0f, ca);
            float side = Mathf.Lerp(WorldLayout.MountainSideShore, WorldLayout.MountainEastShore, Mathf.Pow(east, 0.8f));
            // Lobes and bays: the massif is not round.
            side += (Mathf.PerlinNoise(ca * 1.6f + 5f, sa * 1.6f + 5f) - 0.5f) * 22f + (Mathf.PerlinNoise(ca * 5f + 1f, sa * 5f + 3f) - 0.5f) * 9f;
            return Mathf.Lerp(side, RiserRadius(0, angDeg) + 1.3f, RouteSector(angDeg));
        }

        /// <summary>Outer radius of the moat for a direction (degrees).</summary>
        public static float MoatOuterRadius(float angDeg)
        {
            float east = Mathf.Max(0f, Mathf.Cos(angDeg * Mathf.Deg2Rad));
            return MountainShoreRadius(angDeg) + Mathf.Lerp(26f, 18f, east);
        }

        /// <summary>1 on the moat water (including the lower lake), 0 on dry land.</summary>
        public static float MoatMask(float x, float z)
        {
            var c = WorldLayout.MountainCenter;
            float dx = x - c.x, dz = z - c.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            float outer = MoatOuterRadius(Mathf.Atan2(dz, dx) * Mathf.Rad2Deg);
            return 1f - WorldLayout.Smooth(outer - 10f, outer + 3f, d);
        }

        /// <summary>1 on the Great Lake or the moat.</summary>
        public static float WaterMask(float x, float z)
        {
            return Mathf.Max(WorldLayout.EllipseMask(x, z, 50f, 108f, 50f, 46f, 0.62f), MoatMask(x, z));
        }

        private static float MountainAndMoat(float x, float z, float g)
        {
            var c = WorldLayout.MountainCenter;
            float dx = x - c.x, dz = z - c.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d > 175f) return g;
            float angDeg = Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
            float a = angDeg * Mathf.Deg2Rad;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            float sector = RouteSector(angDeg, d);
            float east = Mathf.Max(0f, ca);
            float outer = MoatOuterRadius(angDeg);

            // Banks: dry ground of at least 9.5 m round the moat so the water never spills.
            // (not inside the Great Lake, which the moat opens into on the west).
            float lakeHere = WorldLayout.EllipseMask(x, z, 50f, 108f, 50f, 46f, 0.62f);
            g = Mathf.Max(g, Mathf.Lerp(g, 9.5f, (1f - WorldLayout.Smooth(outer + 6f, outer + 22f, d)) * (1f - WorldLayout.Smooth(0f, 0.15f, lakeHere))));
            // Moat basin.
            float moat = 1f - WorldLayout.Smooth(outer - 10f, outer + 3f, d);
            float bed = WorldLayout.MoatBedY + (Fbm(x * 0.05f, z * 0.05f, 2) - 0.5f) * 1.5f;
            g = Mathf.Lerp(g, bed, moat);
            // Lower lake: a deep pool under the waterfall (stamina trinket on the bottom).
            var ll = WorldLayout.LowerLakeCenter;
            g = Mathf.Lerp(g, 0.5f, WorldLayout.CircleMask(x, z, ll.x, ll.z, 9f, 9f));

            // Vertical gullies in the cliffs (not on the stepped route face).
            // Gullies and buttresses that twist with distance (so with height too).
            float gully = (Mathf.PerlinNoise(ca * 9f + 31f, sa * 9f + 17f + d * 0.035f) - 0.5f) * 11f
                        + (Mathf.PerlinNoise(ca * 23f + 3f, sa * 23f + 41f + d * 0.08f) - 0.5f) * 4f;
            float dd = d + gully * WorldLayout.Smooth(28f, 36f, d) * (1f - sector);

            float sideR = MountainShoreRadius(angDeg);
            float cliff = CliffProfile(dd, Mathf.Lerp(sideR, WorldLayout.MountainSideShore, sector), x, z);
            float bench = BenchProfile(d, angDeg, x, z);
            float m = Mathf.Lerp(cliff, bench, sector);

            // North-west spire: the visual occluder between the west zones and island 2.
            var sp = WorldLayout.MountainCrag;
            float sd = Vector2.Distance(new Vector2(x, z), new Vector2(sp.x, sp.z));
            m = Mathf.Max(m, sp.y * Mathf.Pow(1f - WorldLayout.Smooth(0f, 16f, sd), 0.8f));

            float h = Mathf.Max(g, m);
            // Dead-flat summit plateau (church, graveyard, bunker hatch).
            if (d < WorldLayout.SummitPlateauRadius) h = Mathf.Lerp(h, WorldLayout.SummitY, 1f - WorldLayout.Smooth(WorldLayout.SummitPlateauRadius - 4f, WorldLayout.SummitPlateauRadius - 1f, d));

            // Ledge pond in a hollow on the east lip, and the stream that spills from it over the falls.
            var lp = WorldLayout.LedgePondCenter;
            h = Mathf.Lerp(h, WorldLayout.LedgePondWaterY - 1.4f, WorldLayout.CircleMask(x, z, lp.x, lp.z, 5.5f, 3f));
            var wt = WorldLayout.WaterfallTop;
            Vector2 sa0 = new Vector2(lp.x, lp.z), sb0 = new Vector2(wt.x, wt.z) + (new Vector2(wt.x, wt.z) - new Vector2(lp.x, lp.z)).normalized * 4f;
            Vector2 sq = new Vector2(x, z);
            float st = Mathf.Clamp01(Vector2.Dot(sq - sa0, sb0 - sa0) / (sb0 - sa0).sqrMagnitude);
            float streamDist = Vector2.Distance(sq, sa0 + (sb0 - sa0) * st);
            h = Mathf.Lerp(h, Mathf.Min(h, WorldLayout.LedgePondWaterY - 0.7f), 1f - WorldLayout.Smooth(1.3f, 2.6f, streamDist));

            h = ApplyRoutes(x, z, d, angDeg, h);
            return h;
        }

        /// <summary>Sheer cliff from the summit plateau down into the moat (never walkable).</summary>
        private static float CliffProfile(float d, float shoreR, float x, float z)
        {
            float plateau = WorldLayout.SummitPlateauRadius;
            if (d <= plateau) return WorldLayout.SummitY;
            float t = (d - plateau) / Mathf.Max(1f, shoreR - plateau);
            if (t >= 1f) return 3f - (t - 1f) * shoreR * 3f;
            // Near-linear (steep cone, ~70 deg everywhere) with a slightly rounded shoulder,
            // rock bands every ~12 m and lumpy noise.
            float h = 3f + (WorldLayout.SummitY - 3f) * Mathf.Pow(1f - t, 0.78f);
            float band = h / 12f;
            h += (WorldLayout.Smooth(0.6f, 1f, band - Mathf.Floor(band)) - 0.5f) * 2.5f;
            h += (Fbm(x * 0.06f, z * 0.06f, 3) - 0.5f) * 14f * Mathf.Sin(t * Mathf.PI);
            return h;
        }

        /// <summary>Stepped west face: flat benches separated by sheer risers.</summary>
        private static float BenchProfile(float d, float angDeg, float x, float z)
        {
            var benches = WorldLayout.MountainBenches;
            float shore = RiserRadius(0, angDeg);
            float h = 3f - Mathf.Max(0f, d - shore - 1.3f) * 3f;
            float lower = 3f;
            for (int i = 0; i < benches.Length; i++)
            {
                float r = RiserRadius(i, angDeg);
                h += (benches[i].y - lower) * (1f - WorldLayout.Smooth(r - 1.3f, r + 1.3f, d));
                // Bench floors tilt gently outward and are rough.
                if (d < r && (i == benches.Length - 1 || d > RiserRadius(i + 1, angDeg))) h -= Mathf.Clamp01((d - (i == benches.Length - 1 ? 0f : RiserRadius(i + 1, angDeg))) / 15f) * 1.2f * (i < benches.Length - 1 ? 1f : 0f);
                lower = benches[i].y;
            }
            if (d < shore) h += (Fbm(x * 0.08f, z * 0.08f, 2) - 0.5f) * 1.4f;   // uneven bench floors
            return h;
        }

        /// <summary>Riser index each road ramp is cut into, and how far inside the riser it runs.</summary>
        private static readonly int[] RampRiser = { 0, 2, 4 };
        private static readonly float[] RampInset = { 1.8f, 1.0f, 0.6f };
        public static float RampRadius(int ramp, float angDeg) => RiserRadius(RampRiser[ramp], angDeg) - RampInset[ramp];

        /// <summary>Road ramps cut into the west-face risers, and the boat landing.</summary>
        private static float ApplyRoutes(float x, float z, float d, float angDeg, float h)
        {
            if (d > WorldLayout.MountainWestShore + 12f) return h;
            var c = WorldLayout.MountainCenter;
            for (int i = 0; i < WorldLayout.MountainRamps.Length; i++)
            {
                var r = WorldLayout.MountainRamps[i];
                float span = r.w - r.y;                                  // signed degrees
                float u = Mathf.DeltaAngle(r.y, angDeg) / span;
                float dist, y;
                if (u >= 0f && u <= 1f)
                {
                    dist = Mathf.Abs(d - RampRadius(i, angDeg));
                    y = Mathf.Lerp(r.z, WorldLayout.MountainRampEndY[i], u);
                }
                else
                {
                    float eDeg = u < 0f ? r.y : r.w;
                    float ea = eDeg * Mathf.Deg2Rad;
                    float er = RampRadius(i, eDeg);
                    var e = new Vector2(c.x + Mathf.Cos(ea) * er, c.z + Mathf.Sin(ea) * er);
                    dist = Vector2.Distance(new Vector2(x, z), e);
                    y = u < 0f ? r.z : WorldLayout.MountainRampEndY[i];
                }
                float w = 1f - WorldLayout.Smooth(2.3f, 3.9f, dist);
                if (w > 0f) h = Mathf.Lerp(h, y + (Fbm(x * 0.3f, z * 0.3f, 1) - 0.5f) * 0.2f, w);
            }
            // Boat landing: a small shingle beach at the foot of road A.
            var lp = BoatLandingPoint();
            h = Mathf.Lerp(h, 9.2f, WorldLayout.CircleMask(x, z, lp.x, lp.z, 4f, 2.5f));
            return h;
        }

        /// <summary>World XZ (y = ground) of the boat landing on the mountain's west shore.</summary>
        public static Vector3 BoatLandingPoint()
        {
            var c = WorldLayout.MountainCenter;
            float a = WorldLayout.BoatLandingDeg * Mathf.Deg2Rad;
            float r = RiserRadius(0, WorldLayout.BoatLandingDeg) + 1.5f;
            return new Vector3(c.x + Mathf.Cos(a) * r, 9.2f, c.z + Mathf.Sin(a) * r);
        }

        /// <summary>1 on a footpath (WorldLayout.Paths), with a slightly wobbly, worn edge.</summary>
        public static float PathMask(float x, float z)
        {
            float best = 0f;
            var q = new Vector2(x, z);
            foreach (var path in WorldLayout.Paths)
                for (int i = 0; i < path.Length - 1; i++)
                {
                    Vector2 a = new Vector2(path[i].x, path[i].y), b = new Vector2(path[i + 1].x, path[i + 1].y);
                    var ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                    float d = Vector2.Distance(q, a + ab * t);
                    float half = Mathf.Lerp(path[i].z, path[i + 1].z, t);
                    if (d > half + 3f) continue;
                    float wob = (Mathf.PerlinNoise(x * 0.15f, z * 0.15f) - 0.5f) * 1.2f;
                    best = Mathf.Max(best, 1f - WorldLayout.Smooth(half * 0.6f + wob * 0.5f, half + 1f + wob, d));
                }
            return best;
        }

        /// <summary>1 on a mountain road ramp (for the splatmap).</summary>
        public static float RouteMask(float x, float z)
        {
            var c = WorldLayout.MountainCenter;
            float dx = x - c.x, dz = z - c.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d > WorldLayout.MountainWestShore + 12f) return 0f;
            float angDeg = Mathf.Atan2(dz, dx) * Mathf.Rad2Deg;
            float m = 0f;
            for (int i = 0; i < WorldLayout.MountainRamps.Length; i++)
            {
                var r = WorldLayout.MountainRamps[i];
                float u = Mathf.DeltaAngle(r.y, angDeg) / (r.w - r.y);
                if (u < -0.03f || u > 1.03f) continue;
                m = Mathf.Max(m, 1f - WorldLayout.Smooth(1.8f, 2.8f, Mathf.Abs(d - RampRadius(i, angDeg))));
            }
            var lp = BoatLandingPoint();
            return Mathf.Max(m, WorldLayout.CircleMask(x, z, lp.x, lp.z, 3.5f, 2f));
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

        /// <summary>
        /// Softens hard creases (two light blur passes) everywhere except where
        /// exact heights matter: the cave mouths, the bunker hatches and the
        /// mountain routes.
        /// </summary>
        private static void SmoothHeights(float[,] metres, float[,] heights, float cell)
        {
            int n = metres.GetLength(0);
            var keep = new float[n, n];
            var mouths = new[] { WorldLayout.CaveEntry[0].p, WorldLayout.CaveExit[2].p, WorldLayout.BunkerHatchWorld, WorldLayout.ChurchBunkerHatch };
            for (int z = 0; z < n; z++)
            {
                float wz = -WorldLayout.IslandCornerOffset + z * cell;
                for (int x = 0; x < n; x++)
                {
                    float wx = -WorldLayout.IslandCornerOffset + x * cell;
                    float k = RouteMask(wx, wz);
                    foreach (var m in mouths) k = Mathf.Max(k, WorldLayout.CircleMask(wx, wz, m.x, m.z, 22f, 10f));
                    keep[z, x] = k;
                }
            }
            var tmp = new float[n, n];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int z = 0; z < n; z++)
                    for (int x = 0; x < n; x++)
                    {
                        if (z == 0 || x == 0 || z == n - 1 || x == n - 1 || keep[z, x] >= 0.999f) { tmp[z, x] = metres[z, x]; continue; }
                        float avg = (metres[z, x] * 4f + metres[z - 1, x] + metres[z + 1, x] + metres[z, x - 1] + metres[z, x + 1]) / 8f;
                        tmp[z, x] = Mathf.Lerp(avg, metres[z, x], keep[z, x]);
                    }
                System.Array.Copy(tmp, metres, tmp.Length);
            }
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                    heights[z, x] = metres[z, x] / WorldLayout.IslandMaxHeight;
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
                "Assets/_TerrainAutoUpgrade/layer_GR_Dirt1_ASGR_Dirt1_N3d1cca0d6d0e9938.terrainlayer",   // footpaths
            };
            float[] tiles = { 9f, 9f, 14f, 7f, 10f, 5f };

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
            var map = new float[res, res, 6];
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
                    float lake = WaterMask(wx, wz);
                    float pond = WorldLayout.CircleMask(wx, wz, WorldLayout.RadPondCenter.x, WorldLayout.RadPondCenter.z, 11f, 6f);
                    float silt = Mathf.Clamp01(Mathf.Max(lake, pond) * 1.4f);
                    if (height > 10.5f) silt *= Mathf.Clamp01(1f - (height - 10.5f) * 0.35f);

                    float town = OrganicRect(wx, wz, -140f, -80f, 104f, 84f, 18f, 1f);
                    float housing = OrganicRect(wx, wz, 160f, -90f, 80f, 64f, 16f, 2f);
                    float asphalt = Mathf.Clamp01(Mathf.Max(town, housing));
                    if (height > 30f) asphalt = 0f;

                    float woods = WorldLayout.EllipseMask(wx, wz, -70f, 40f, 120f, 95f, 0.55f);
                    float mud = Mathf.Clamp01(woods * 0.85f);
                    float route = RouteMask(wx, wz);   // mountain road ramps: packed dirt

                    float wRock = rock * (1f - route);
                    mud = Mathf.Max(mud, route);
                    float wAsphalt = asphalt * (1f - wRock) * 0.95f;
                    float wSilt = silt * (1f - wRock - wAsphalt);
                    float wMud = mud * Mathf.Clamp01(1f - wRock - wAsphalt - wSilt);
                    float wGrass = Mathf.Clamp01(1f - wRock - wAsphalt - wSilt - wMud);
                    // Footpaths over everything but cliffs, water and asphalt.
                    float wPath = PathMask(wx, wz) * (1f - rock) * (1f - silt) * (1f - asphalt);
                    wGrass *= 1f - wPath; wMud *= 1f - wPath;

                    float sum = wRock + wAsphalt + wSilt + wMud + wGrass + wPath;
                    if (sum < 0.0001f) { wGrass = 1f; sum = 1f; }

                    map[z, x, 0] = wGrass / sum;
                    map[z, x, 1] = wMud / sum;
                    map[z, x, 2] = wRock / sum;
                    map[z, x, 3] = wAsphalt / sum;
                    map[z, x, 4] = wSilt / sum;
                    map[z, x, 5] = wPath / sum;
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

            BuildLakeAndMoatWater(waterRoot.transform);

            AddWater(waterRoot.transform, "Water_RadioactivePond", WorldLayout.RadPondCenter,
                new Vector3(26f, 0.4f, 26f), WorldLayout.RadPondWaterY,
                new Color(0.32f, 0.85f, 0.18f, 0.85f));

            var ledgePond = AddWater(waterRoot.transform, "Water_LedgePond", WorldLayout.LedgePondCenter,
                new Vector3(10.5f, 0.2f, 10.5f), WorldLayout.LedgePondWaterY,
                new Color(0.35f, 0.55f, 0.55f, 0.75f));
            // Round, to match the hollow (a box shows its corners). Cylinder mesh is 2 m tall: halve the Y scale.
            ledgePond.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            ledgePond.transform.localScale = new Vector3(10.5f, 0.1f, 10.5f);

            // Act V flood plane for the cave shortcut - disabled until the storm.
            var flood = AddWater(waterRoot.transform, "FloodWater_Cave_ActV", WorldLayout.CaveFloodCenter,
                new Vector3(WorldLayout.CaveFloodSize.x, 0.4f, WorldLayout.CaveFloodSize.z), WorldLayout.CaveFloodY,
                new Color(0.2f, 0.3f, 0.3f, 0.75f));
            flood.SetActive(false);
        }

        /// <summary>
        /// One water surface for the Great Lake, the moat round the mountain and
        /// the lower lake under the waterfall. A mesh that follows the shores, so it
        /// never hangs past the island rim.
        /// </summary>
        private static void BuildLakeAndMoatWater(Transform parent)
        {
            const float step = 2f;
            float x0 = -5f, x1 = 280f, z0 = -40f, z1 = 225f;
            int nx = Mathf.CeilToInt((x1 - x0) / step), nz = Mathf.CeilToInt((z1 - z0) / step);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var index = new Dictionary<int, int>();
            float y = WorldLayout.GreatLakeWaterY;
            var c = WorldLayout.MountainCenter;
            int V(int ix, int iz)
            {
                int key = iz * (nx + 1) + ix;
                if (!index.TryGetValue(key, out int v))
                {
                    v = verts.Count;
                    verts.Add(new Vector3(x0 + ix * step, y, z0 + iz * step));
                    index[key] = v;
                }
                return v;
            }
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    float cx = x0 + (ix + 0.5f) * step, cz = z0 + (iz + 0.5f) * step;
                    if (WaterMask(cx, cz) < 0.02f) continue;
                    if (WorldLayout.IslandEdgeDistance(cx, cz) < 4f) continue;
                    float md = Vector2.Distance(new Vector2(cx, cz), new Vector2(c.x, c.z));
                    if (md < MountainShoreRadius(Mathf.Atan2(cz - c.z, cx - c.x) * Mathf.Rad2Deg) - 8f) continue;   // inside the rock
                    int a = V(ix, iz), b = V(ix + 1, iz), d = V(ix, iz + 1), e = V(ix + 1, iz + 1);
                    tris.Add(a); tris.Add(d); tris.Add(b);
                    tris.Add(b); tris.Add(d); tris.Add(e);
                }
            var mesh = new Mesh { name = "Water_GreatLake_Moat", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            var uv = new List<Vector2>();
            foreach (var v in verts) uv.Add(new Vector2(v.x / 20f, v.z / 20f));
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            string meshPath = TerrainFolder + "/Water_GreatLake_Moat.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var go = new GameObject("Water_GreatLake");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = WorldAssets.GetTransparent("M_Water_GreatLake", new Color(0.16f, 0.26f, 0.22f, 0.82f));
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
