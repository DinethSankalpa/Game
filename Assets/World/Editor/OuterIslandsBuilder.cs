using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Island 2 (lighthouse island, the "lifted chunk of earth") and island 3
    /// (distant visual backdrop), plus the grey-box organizer bridge between
    /// islands 1 and 2.
    ///
    /// Island 2 keeps the user's hand-made inverted rock cone ("Cube (2)") as
    /// the deep core of the floating chunk; a generated rock skirt seals the
    /// terrain edge onto it.
    /// </summary>
    public static class OuterIslandsBuilder
    {
        private const string TerrainFolder = "Assets/World/Terrain";
        private const string Island2DataPath = TerrainFolder + "/TerrainData_Island02.asset";
        private const int Island2Res = 257;
        private const float Island2MaxHeight = 80f;

        // ------------------------------------------------------------------
        // Island 2
        // ------------------------------------------------------------------

        public static float Island2EdgeRadius(float angle)
        {
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            float n1 = Mathf.PerlinNoise(c * 1.8f + 210f, s * 1.8f + 210f);
            float n2 = Mathf.PerlinNoise(c * 6f + 33f, s * 6f + 71f);
            return WorldLayout.Island2Radius - 6f + (n1 - 0.5f) * 14f + (n2 - 0.5f) * 5f;
        }

        public static Vector2 Island2EdgePoint(float angle)
        {
            var c = WorldLayout.Island2Center;
            float r = Island2EdgeRadius(angle);
            return new Vector2(c.x + Mathf.Cos(angle) * r, c.z + Mathf.Sin(angle) * r);
        }

        public static float Island2EdgeDistance(float x, float z)
        {
            var c = WorldLayout.Island2Center;
            float dx = x - c.x, dz = z - c.z;
            return Island2EdgeRadius(Mathf.Atan2(dz, dx)) - Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Island 2 ground height: low port (south-west), headland with the lighthouse (north-east).</summary>
        public static float Island2Height(float x, float z)
        {
            var c = WorldLayout.Island2Center;
            float baseY = WorldLayout.Island2BaseY;

            // Gentle rise from the port side to the headland.
            Vector2 axis = new Vector2(WorldLayout.LighthouseCenter.x - WorldLayout.PortCenter.x,
                                       WorldLayout.LighthouseCenter.z - WorldLayout.PortCenter.z);
            float len = axis.magnitude;
            axis /= len;
            float along = Vector2.Dot(new Vector2(x - WorldLayout.PortCenter.x, z - WorldLayout.PortCenter.z), axis) / len;
            float rise = WorldLayout.Smooth(0.15f, 0.85f, along) * 18f;

            float h = baseY + rise;
            h += (Island01Builder.Fbm(x * 0.03f + 50f, z * 0.03f + 50f, 3) - 0.5f) * 6f;

            // Headland knoll under the lighthouse.
            var lh = WorldLayout.LighthouseCenter;
            float knoll = WorldLayout.CircleMask(x, z, lh.x, lh.z, 14f, 30f);
            h = Mathf.Lerp(h, lh.y, knoll);

            // Flat port apron.
            var pc = WorldLayout.PortCenter;
            h = Mathf.Lerp(h, baseY, WorldLayout.CircleMask(x, z, pc.x, pc.z, 24f, 18f));

            // Flat bridge landing, then a long gentle ramp up to the island (about 12 degrees). A 14 m blend made a
            // 6 m bank right in front of the bridge, with the crumbling rim cut into it: the bridge ran into a pit
            // with rock walls round it (playtest).
            // The landing's height comes from island 1's end of the bridge, so the bridge stays nearly level
            // (LandingY); past the flat pad the ground may climb at 10 degrees at most.
            var be = WorldLayout.Island2BridgeEnd;
            float landY = LandingY;
            h = Mathf.Lerp(h, landY, WorldLayout.CircleMask(x, z, be.x, be.z, 10f, 4f));
            // Only round the landing: by ~60 m the ramp has reached the island's own height (about 20 m), and the
            // cap fades out by 85 m so it never touches the lighthouse knoll or the port.
            float fromPad = Mathf.Max(0f, Vector2.Distance(new Vector2(x, z), new Vector2(be.x, be.z)) - 10f);
            float capped = Mathf.Min(h, landY + fromPad * Mathf.Tan(10f * Mathf.Deg2Rad));
            h = Mathf.Lerp(h, capped, WorldLayout.CircleMask(x, z, be.x, be.z, 60f, 25f));

            // Crumbling rim, except where the bridge lands.
            float edge = Island2EdgeDistance(x, z);
            float crumble = 1f - WorldLayout.CircleMask(x, z, be.x, be.z, 12f, 10f);
            h -= (1f - WorldLayout.Smooth(0f, 8f, edge)) * 3f * crumble;
            _ = c;
            return h;
        }

        static float _landingY = float.NaN;

        /// <summary>Height of island 2's bridge landing: set from island 1's end of the bridge while island 2 is built.</summary>
        public static float LandingY => float.IsNaN(_landingY) ? WorldLayout.Island2BridgeEnd.y : _landingY;

        /// <summary>
        /// Island 1's end of the bridge (found the same way as BuildBridge) plus a gentle 6 degree rise over the span:
        /// the landing on island 2 at this height keeps the bridge under the verifier's 12 degrees.
        /// </summary>
        static float BridgeLandingHeight()
        {
            var t1 = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            if (t1 == null) return WorldLayout.Island2BridgeEnd.y;
            Vector3 c1 = new Vector3(WorldLayout.BridgeAnchor.x - 40f, 0f, WorldLayout.BridgeAnchor.z);
            Vector3 c2 = WorldLayout.Island2Center; c2.y = 0f;
            Vector3 dir = c2 - c1; dir.y = 0f; dir.Normalize();
            Vector3 a = c1, b = c2;
            for (int i = 0; i < 400; i++) { var n = a + dir * 0.5f; if (WorldLayout.IslandEdgeDistance(n.x, n.z) < 1.5f) break; a = n; }
            for (int i = 0; i < 400; i++) { var n = b - dir * 0.5f; if (Island2EdgeDistance(n.x, n.z) < 1.5f) break; b = n; }
            float aY = t1.SampleHeight(a) + t1.transform.position.y;
            return aY + Vector3.Distance(a, b) * Mathf.Tan(6f * Mathf.Deg2Rad);
        }

        public static void BuildIsland2(Transform island2Root)
        {
            var c = WorldLayout.Island2Center;
            _landingY = BridgeLandingHeight();
            Debug.Log($"[World] Island 2 bridge landing at {_landingY:0.0} m");

            // ---- terrain -------------------------------------------------
            WorldAssets.EnsureFolder(TerrainFolder);
            if (AssetDatabase.LoadAssetAtPath<TerrainData>(Island2DataPath) != null)
                AssetDatabase.DeleteAsset(Island2DataPath);

            float size = WorldLayout.Island2Size;
            var td = new TerrainData { name = "TerrainData_Island02" };
            td.heightmapResolution = Island2Res;
            td.size = new Vector3(size, Island2MaxHeight, size);
            AssetDatabase.CreateAsset(td, Island2DataPath);

            float x0 = c.x - size * 0.5f, z0 = c.z - size * 0.5f;
            float cell = size / (Island2Res - 1);
            var heights = new float[Island2Res, Island2Res];
            var metres = new float[Island2Res, Island2Res];
            for (int z = 0; z < Island2Res; z++)
                for (int x = 0; x < Island2Res; x++)
                {
                    float h = Mathf.Clamp(Island2Height(x0 + x * cell, z0 + z * cell), 0f, Island2MaxHeight);
                    metres[z, x] = h;
                    heights[z, x] = h / Island2MaxHeight;
                }
            td.SetHeights(0, 0, heights);

            td.terrainLayers = Island01Builder.LoadTerrainLayers();
            int ares = 256;
            td.alphamapResolution = ares;
            var map = new float[ares, ares, td.terrainLayers.Length];
            float astep = size / ares;
            for (int z = 0; z < ares; z++)
                for (int x = 0; x < ares; x++)
                {
                    float wx = x0 + (x + 0.5f) * astep, wz = z0 + (z + 0.5f) * astep;
                    int hx = Mathf.Clamp(Mathf.RoundToInt((wx - x0) / cell), 1, Island2Res - 2);
                    int hz = Mathf.Clamp(Mathf.RoundToInt((wz - z0) / cell), 1, Island2Res - 2);
                    float dhx = (metres[hz, hx + 1] - metres[hz, hx - 1]) / (2f * cell);
                    float dhz = (metres[hz + 1, hx] - metres[hz - 1, hx]) / (2f * cell);
                    float slope = Mathf.Atan(Mathf.Sqrt(dhx * dhx + dhz * dhz)) * Mathf.Rad2Deg;
                    float rock = WorldLayout.Smooth(26f, 40f, slope);
                    var pc = WorldLayout.PortCenter;
                    float asphalt = WorldLayout.CircleMask(wx, wz, pc.x, pc.z, 22f, 10f) * (1f - rock);
                    float grass = Mathf.Clamp01(1f - rock - asphalt);
                    float mud = grass * 0.35f * Island01Builder.Fbm(wx * 0.05f, wz * 0.05f, 2);
                    grass -= mud;
                    map[z, x, 0] = grass;
                    map[z, x, 1] = mud;
                    map[z, x, 2] = rock;
                    map[z, x, 3] = asphalt;
                    map[z, x, 4] = 0f;
                }
            td.SetAlphamaps(0, 0, map);

            int hres = td.holesResolution;
            var holes = new bool[hres, hres];
            float hstep = size / hres;
            for (int z = 0; z < hres; z++)
                for (int x = 0; x < hres; x++)
                    holes[z, x] = Island2EdgeDistance(x0 + (x + 0.5f) * hstep, z0 + (z + 0.5f) * hstep) > 0f;
            td.SetHoles(0, 0, holes);
            EditorUtility.SetDirty(td);

            var tgo = Terrain.CreateTerrainGameObject(td);
            tgo.name = "Terrain_Island02";
            tgo.transform.SetParent(island2Root, false);
            tgo.transform.position = new Vector3(x0, 0f, z0);
            var terrain = tgo.GetComponent<Terrain>();
            var islandMat = AssetDatabase.LoadAssetAtPath<Material>(WorldAssets.MaterialFolder + "/M_Terrain_Island01.mat");
            if (islandMat != null) terrain.materialTemplate = islandMat;
            terrain.drawInstanced = true;

            // ---- rock skirt (seals the terrain edge) -------------------------
            var skirt = Island01Builder.BuildRockChunk("Island02_Skirt",
                Island2EdgePoint, Island2Height, new Vector2(4f, -3f), depth: 38f, seed: 37f, ring: 160, bands: 8);
            SaveMesh(skirt, TerrainFolder + "/Island02_Skirt.asset");
            var skirtGo = new GameObject("Underside_RockSkirt_02");
            skirtGo.transform.SetParent(island2Root, false);
            skirtGo.AddComponent<MeshFilter>().sharedMesh = skirt;
            skirtGo.AddComponent<MeshRenderer>().sharedMaterial = Island01Builder.RockMaterial();
            skirtGo.AddComponent<MeshCollider>().sharedMesh = skirt;

            // ---- the user's inverted rock cone becomes the deep core -----------
            AdoptUserCone(island2Root);

            // ---- landmarks (grey-box) ---------------------------------------
            BuildLighthouse(island2Root, terrain);
            BuildPort(island2Root, terrain);
        }

        private static void AdoptUserCone(Transform island2Root)
        {
            var cone = GameObject.Find("Underside_FloatingRockMesh_02");
            if (cone == null) cone = GameObject.Find("Cube (2)");
            if (cone == null) return;

            // The user's flat terrain child is replaced by Terrain_Island02. Keep it
            // (disabled) next to the cone rather than deleting their work.
            foreach (var t in cone.GetComponentsInChildren<Terrain>(true))
            {
                t.gameObject.name = "UserTerrain_Original_Disabled";
                t.gameObject.SetActive(false);
            }

            cone.name = "Underside_FloatingRockMesh_02";
            cone.transform.SetParent(island2Root, true);
            // Mesh: radius 114 at local y=-50, apex at local y=+50; flipped by the 180 deg Z rotation.
            cone.transform.rotation = Quaternion.Euler(0f, 60f, 180f);
            float r = 0.62f; // top radius ~ 71 m: tucked inside the skirt
            cone.transform.localScale = new Vector3(r, 1.25f, r);
            var c = WorldLayout.Island2Center;
            // Rotated 180 deg on Z, the wide end (local y = -50) faces up at +50 * scaleY.
            // Put it 22 m under the port level, inside the generated skirt.
            float wideEndY = WorldLayout.Island2BaseY - 22f;
            cone.transform.position = new Vector3(c.x, wideEndY - 50f * 1.25f, c.z);
            // Re-centre on the island using the renderer bounds (mesh pivot is a little off-centre).
            var mr = cone.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                Vector3 off = mr.bounds.center - cone.transform.position;
                cone.transform.position -= new Vector3(off.x, 0f, off.z);
                mr.sharedMaterial = Island01Builder.RockMaterial();
            }
        }

        private static void BuildLighthouse(Transform root, Terrain terrain)
        {
            var lh = WorldLayout.LighthouseCenter;
            float ground = terrain.SampleHeight(lh) + terrain.transform.position.y;
            var go = new GameObject("Zone09_LighthouseCompound");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(lh.x, ground, lh.z);

            var concrete = WorldAssets.Get("M_Concrete", new Color(0.62f, 0.6f, 0.56f));
            var metal = WorldAssets.Get("M_MetalDark", new Color(0.18f, 0.18f, 0.19f), 0.35f, 0.6f);
            var glass = WorldAssets.GetTransparent("M_LighthouseGlass", new Color(0.7f, 0.85f, 0.9f, 0.35f));

            float hgt = WorldLayout.LighthouseHeight;
            WorldAssets.Cylinder(go.transform, "Tower", new Vector3(0f, hgt * 0.5f, 0f), new Vector3(7f, hgt * 0.5f, 7f), concrete, true);
            var deck = WorldAssets.Cylinder(go.transform, "Gallery_Deck", new Vector3(0f, hgt + 0.2f, 0f), new Vector3(11f, 0.2f, 11f), metal, true);
            // A primitive cylinder brings a capsule collider; this flat it becomes a 5.5 m sphere, a dome over the
            // gallery that the lighthouse rope climbed onto. Use the deck's own disc shape instead.
            Object.DestroyImmediate(deck.GetComponent<Collider>());
            deck.AddComponent<MeshCollider>().sharedMesh = deck.GetComponent<MeshFilter>().sharedMesh;
            WorldAssets.Cylinder(go.transform, "Lamp_Housing_Smashable", new Vector3(0f, hgt + 2f, 0f), new Vector3(4f, 1.6f, 4f), glass, false);
            WorldAssets.Cylinder(go.transform, "Lamp_Roof", new Vector3(0f, hgt + 3.8f, 0f), new Vector3(5f, 0.25f, 5f), metal, false);

            // Gallery railing posts.
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                WorldAssets.Box(go.transform, "Rail_" + i, new Vector3(Mathf.Cos(a) * 5.3f, hgt + 0.9f, Mathf.Sin(a) * 5.3f),
                    new Vector3(0.12f, 1.2f, 0.12f), metal, true);
            }

            // Points of interest at the top (Acts VI-VII).
            Marker(go.transform, "Campsite4_Bedroll", new Vector3(2.5f, hgt + 0.5f, 0f), "Campsite #4 - lighthouse top.");
            Marker(go.transform, "Pickup_Binoculars", new Vector3(-2.5f, hgt + 0.5f, 1.5f), "Act VI binoculars; scan for island 3.");
            Marker(go.transform, "Crate_10_Batteries", new Vector3(0f, hgt + 0.5f, -3.5f), "Act VII supply crate.");
            Marker(go.transform, "SignalFire_GlassLens_Point", new Vector3(0f, hgt + 0.5f, 3.5f), "Act VII signal fire + water lens.");
            Marker(go.transform, "Grapple_Anchor_Top", new Vector3(5.3f, hgt + 1.2f, 0f), "Final grappling hook anchor.");

            // Fence ring with a locked gate facing the port.
            float fenceR = 16f;
            Vector3 toPort = (WorldLayout.PortCenter - lh); toPort.y = 0f; toPort.Normalize();
            float gateAng = Mathf.Atan2(toPort.z, toPort.x);
            for (int i = 0; i < 28; i++)
            {
                float a = gateAng + (i + 0.5f) / 28f * Mathf.PI * 2f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, gateAng * Mathf.Rad2Deg)) < 8f) continue;
                var p = new Vector3(Mathf.Cos(a) * fenceR, 0f, Mathf.Sin(a) * fenceR);
                float gy = terrain.SampleHeight(go.transform.position + p) + terrain.transform.position.y - ground;
                var seg = WorldAssets.Box(go.transform, "Fence_" + i, p + Vector3.up * (gy + 1.2f), new Vector3(0.1f, 2.4f, 3.6f), metal, true);
                seg.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
            }
            var gp = new Vector3(Mathf.Cos(gateAng) * fenceR, 0f, Mathf.Sin(gateAng) * fenceR);
            float ggy = terrain.SampleHeight(go.transform.position + gp) + terrain.transform.position.y - ground;
            var gate = WorldAssets.Box(go.transform, "Gate_Locked_CrowbarT1", gp + Vector3.up * (ggy + 1.3f), new Vector3(0.2f, 2.6f, 4f), metal, true);
            gate.transform.rotation = Quaternion.Euler(0f, -gateAng * Mathf.Rad2Deg, 0f);
        }

        private static void BuildPort(Transform root, Terrain terrain)
        {
            var pc = WorldLayout.PortCenter;
            float ground = terrain.SampleHeight(pc) + terrain.transform.position.y;
            var go = new GameObject("Zone08_AbandonedPort");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(pc.x, ground, pc.z);

            var wood = WorldAssets.Get("M_WoodOld", new Color(0.36f, 0.27f, 0.19f));
            var rust = WorldAssets.Get("M_Rust", new Color(0.45f, 0.22f, 0.12f), 0.2f, 0.4f);
            var rust2 = WorldAssets.Get("M_RustBlue", new Color(0.18f, 0.28f, 0.36f), 0.2f, 0.4f);
            var metal = WorldAssets.Get("M_MetalDark", new Color(0.18f, 0.18f, 0.19f), 0.35f, 0.6f);


            // Shipping containers (12 m x 2.6 m x 2.4 m).
            Vector3[] cpos = { new Vector3(-14f, 1.3f, 6f), new Vector3(-14f, 3.9f, 6f), new Vector3(-9f, 1.3f, 12f), new Vector3(10f, 1.3f, -4f), new Vector3(13f, 1.3f, 10f) };
            float[] crot = { 0f, 6f, 82f, 15f, -70f };
            for (int i = 0; i < cpos.Length; i++)
            {
                var b = WorldAssets.Box(go.transform, "ShippingContainer_" + i, cpos[i], new Vector3(2.4f, 2.6f, 12f), i % 2 == 0 ? rust : rust2, true);
                b.transform.localRotation = Quaternion.Euler(0f, crot[i], 0f);
            }

            var steel = WorldAssets.Box(go.transform, "SteelBox_Gasoline_CrowbarT2", new Vector3(2f, 0.45f, 4f), new Vector3(1.2f, 0.9f, 0.8f), metal, true);
            steel.transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
            Marker(go.transform, "Spawn_AlphaWolf_Pack", new Vector3(-2f, 0.5f, 14f), "Act VII: alpha wolf + 3 wolves.");
        }

        // ------------------------------------------------------------------
        // Bridge (grey-box until the organizer asset is dropped in)
        // ------------------------------------------------------------------

        public static void BuildBridge(Transform root, Terrain island1, Terrain island2)
        {
            // Walk out from each island's centre toward the other one; the last
            // point that is still solid ground (>= 1 m inside the rim) is that end.
            Vector3 c1 = new Vector3(WorldLayout.BridgeAnchor.x - 40f, 0f, WorldLayout.BridgeAnchor.z);
            Vector3 c2 = WorldLayout.Island2Center; c2.y = 0f;
            Vector3 dir = c2 - c1; dir.y = 0f; dir.Normalize();

            Vector3 a = c1;
            for (int i = 0; i < 400; i++)
            {
                Vector3 n = a + dir * 0.5f;
                if (WorldLayout.IslandEdgeDistance(n.x, n.z) < 1.5f) break;
                a = n;
            }
            Vector3 b = c2;
            for (int i = 0; i < 400; i++)
            {
                Vector3 n = b - dir * 0.5f;
                if (Island2EdgeDistance(n.x, n.z) < 1.5f) break;
                b = n;
            }
            a.y = island1.SampleHeight(a) + island1.transform.position.y;
            b.y = island2.SampleHeight(b) + island2.transform.position.y;

            var go = new GameObject("Bridge_OrganizerAsset_PLACEHOLDER");
            go.transform.SetParent(root, false);
            go.transform.position = (a + b) * 0.5f;
            Vector3 span = b - a;
            go.transform.rotation = Quaternion.LookRotation(span.normalized, Vector3.up);

            var wood = WorldAssets.Get("M_WoodOld", new Color(0.36f, 0.27f, 0.19f));
            var metal = WorldAssets.Get("M_MetalDark", new Color(0.18f, 0.18f, 0.19f), 0.35f, 0.6f);
            float len = span.magnitude + 3f; // overlap both rims a little
            WorldAssets.Box(go.transform, "Deck", new Vector3(0f, -0.15f, 0f), new Vector3(6f, 0.3f, len), wood, true);
            WorldAssets.Box(go.transform, "Rail_L", new Vector3(-2.9f, 0.6f, 0f), new Vector3(0.15f, 1.2f, len), metal, true);
            WorldAssets.Box(go.transform, "Rail_R", new Vector3(2.9f, 0.6f, 0f), new Vector3(0.15f, 1.2f, len), metal, true);
            Marker(go.transform, "Spawn_BridgeEagle_ActVI", new Vector3(0f, 12f, 0f), "Act VI bridge eagle (Level 7).");
            Marker(go.transform, "GlassPanel_DropPoint_ActVII", new Vector3(0f, 0.5f, -span.magnitude * 0.5f), "Act VII: glass panel dropped at the bridge threshold.");

            // Small floating rock pier under every joint between ~11 m segments.
            const float seg = 10.8f;
            int joints = Mathf.CeilToInt(len / seg) - 1;
            for (int j = 1; j <= joints; j++)
            {
                float z = -len * 0.5f + seg * j;
                Vector3 centre = go.transform.TransformPoint(new Vector3(0f, 0f, z));
                float topY = centre.y - 0.35f;
                System.Func<float, Vector2> edge = ang =>
                {
                    float r = 4.2f * (0.85f + 0.3f * Mathf.PerlinNoise(Mathf.Cos(ang) * 2f + j * 7f, Mathf.Sin(ang) * 2f));
                    return new Vector2(centre.x + Mathf.Cos(ang) * r, centre.z + Mathf.Sin(ang) * r);
                };
                var mesh = Island01Builder.BuildRockChunk("BridgePier_" + j, edge, (x, zz) => topY + 0.6f,
                    new Vector2(0.6f, -0.4f), depth: 22f - topY, seed: 90f + j, ring: 28, bands: 6);
                mesh = AddTopCap(mesh, 28, new Vector3(centre.x, topY - 0.4f, centre.z));
                SaveMesh(mesh, TerrainFolder + "/BridgePier_" + j + ".asset");
                var pier = new GameObject("BridgeSupport_FloatingRock_" + j);
                pier.transform.SetParent(go.transform.parent, false);
                pier.AddComponent<MeshFilter>().sharedMesh = mesh;
                pier.AddComponent<MeshRenderer>().sharedMaterial = Island01Builder.RockMaterial();
            }
        }

        // ------------------------------------------------------------------
        // Island 3 - visual only
        // ------------------------------------------------------------------

        public static void BuildIsland3(Transform island3Root)
        {
            island3Root.position = Vector3.zero;
            var c = WorldLayout.Island3Center;
            const float rad = 150f;

            System.Func<float, Vector2> edge = ang =>
            {
                float r = rad * (0.85f + 0.3f * Mathf.PerlinNoise(Mathf.Cos(ang) * 1.7f + 5f, Mathf.Sin(ang) * 1.7f + 9f));
                return new Vector2(c.x + Mathf.Cos(ang) * r, c.z + Mathf.Sin(ang) * r);
            };
            System.Func<float, float, float> top = (x, z) => c.y + Island01Builder.Fbm(x * 0.01f, z * 0.01f, 2) * 14f;

            var mesh = Island01Builder.BuildRockChunk("Island03_LowPoly", edge, top, new Vector2(-10f, 6f), 160f, 71f, ring: 40, bands: 6);
            // Cap the top with a fan so the chunk is solid from above.
            mesh = AddTopCap(mesh, 40, new Vector3(c.x, c.y + 8f, c.z));
            SaveMesh(mesh, TerrainFolder + "/Island03_LowPoly.asset");

            var go = new GameObject("LowPoly_Island03_Mesh");
            go.transform.SetParent(island3Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Island01Builder.RockMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

            // Ruined city silhouette: a few broken towers.
            var ruinMat = WorldAssets.Get("M_ConcreteDark", new Color(0.3f, 0.3f, 0.32f));
            var ruins = new GameObject("LowPoly_Ruins_Silhouette");
            ruins.transform.SetParent(island3Root, false);
            var rng = new System.Random(22);
            for (int i = 0; i < 14; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float d = (float)rng.NextDouble() * 90f;
                float hgt = 12f + (float)rng.NextDouble() * 45f;
                var p = new Vector3(c.x + Mathf.Cos(ang) * d, c.y + 6f + hgt * 0.5f, c.z + Mathf.Sin(ang) * d);
                var b = WorldAssets.Box(ruins.transform, "Ruin_" + i, Vector3.zero, new Vector3(8f + (float)rng.NextDouble() * 10f, hgt, 8f + (float)rng.NextDouble() * 10f), ruinMat, false);
                b.transform.position = p;
                b.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 6f, (float)rng.NextDouble() * 90f, (float)rng.NextDouble() * 6f);
                b.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Distant lighthouse + blinking beacon.
            var lh = WorldLayout.Island3Lighthouse;
            var tower = WorldAssets.Cylinder(island3Root, "LowPoly_Lighthouse", Vector3.zero, new Vector3(6f, (lh.y - c.y) * 0.5f, 6f), ruinMat, false);
            tower.transform.position = new Vector3(lh.x, (lh.y + c.y) * 0.5f, lh.z);
            tower.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var beacon = new GameObject("Distant_Lighthouse_Beacon");
            beacon.transform.SetParent(island3Root, false);
            beacon.transform.position = lh + Vector3.up * 2f;
            var light = beacon.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 120f;
            light.intensity = 0f;
            light.color = new Color(1f, 0.86f, 0.6f);
            var glow = WorldAssets.Sphere(beacon.transform, "Beacon_Glow", Vector3.zero, Vector3.one * 4f,
                WorldAssets.GetEmissive("M_BeaconGlow", new Color(1f, 0.85f, 0.55f), 6f));
            glow.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var blink = beacon.AddComponent<BeaconBlink>();
            blink.glow = glow.GetComponent<Renderer>();
            blink.beaconLight = light;
            blink.enabledOnStart = false; // turned on by the Act VI / VII story scripts
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private static Mesh AddTopCap(Mesh mesh, int ring, Vector3 centre)
        {
            var v = new System.Collections.Generic.List<Vector3>(mesh.vertices);
            var uv = new System.Collections.Generic.List<Vector2>(mesh.uv);
            var t = new System.Collections.Generic.List<int>(mesh.triangles);
            int ci = v.Count;
            v.Add(centre); uv.Add(Vector2.zero);
            // Ring 1 (the lip) is vertices ring..2*ring-1.
            for (int i = 0; i < ring; i++)
            {
                int a = ring + i, b = ring + (i + 1) % ring;
                t.Add(ci); t.Add(b); t.Add(a);
            }
            // Ensure the cap faces up.
            Vector3 n = Vector3.Cross(v[t[t.Count - 2]] - v[ci], v[t[t.Count - 1]] - v[ci]);
            if (n.y < 0f)
                for (int k = t.Count - ring * 3; k < t.Count; k += 3) { int tmp = t[k + 1]; t[k + 1] = t[k + 2]; t[k + 2] = tmp; }
            var m = new Mesh { name = mesh.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static void SaveMesh(Mesh mesh, string path)
        {
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
        }

        private static void Marker(Transform parent, string name, Vector3 localPos, string notes)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var m = go.AddComponent<ZoneMarker>();
            m.act = "";
            m.radius = 1.5f;
            m.notes = notes;
            m.color = new Color(1f, 0.3f, 0.8f, 0.9f);
        }
    }
}
