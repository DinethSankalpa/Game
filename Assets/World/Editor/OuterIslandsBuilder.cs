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
        private const string Island3DataPath = TerrainFolder + "/TerrainData_Island03.asset";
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

        /// <summary>
        /// While an object of this name is under Hand_Placed, island 3 holds the team's hand edits and step 3 leaves it
        /// alone. The Subject 22 > Island 3 menus add and remove it.
        /// </summary>
        public const string Island3LockName = "Island3_HandEdited";
        public static bool Island3Locked => HandPlaced.Has(Island3LockName);

        [MenuItem("Subject 22/Island 3/Lock (Keep Hand Edits)", false, 220)]
        static void LockIsland3Menu()
        {
            SetIsland3Lock(true);
            Debug.Log("[World] Island 3 locked: step 3 now leaves it alone. Save the scene (Ctrl+S).");
        }

        [MenuItem("Subject 22/Island 3/Lock (Keep Hand Edits)", true)]
        static bool LockIsland3Valid() => !Island3Locked;

        [MenuItem("Subject 22/Island 3/Rebuild (Replaces Hand Edits)", false, 221)]
        static void RebuildIsland3Menu()
        {
            if (Island3Locked && !EditorUtility.DisplayDialog("Subject 22", "Replace island 3's hand edits with a fresh build?", "Replace", "Cancel")) return;
            SetIsland3Lock(false);
            var root = GameObject.Find("World_Root/ISLAND_03_DISTANT")?.transform;
            if (root == null) { Debug.LogWarning("[World] No World_Root/ISLAND_03_DISTANT"); return; }
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
            BuildIsland3(root);
            UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();
        }

        public static void SetIsland3Lock(bool on)
        {
            var root = HandPlaced.Root(on);
            var existing = root != null ? root.Find(Island3LockName) : null;
            if (on && existing == null)
            {
                var go = new GameObject(Island3LockName);
                Undo.RegisterCreatedObjectUndo(go, "Lock island 3");
                go.transform.SetParent(root, false);
            }
            else if (!on && existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
            UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();
        }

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
            mesh = AddTopCap(mesh, 40, new Vector3(c.x, c.y - 4f, c.z));   // under the terrain top
            SaveMesh(mesh, TerrainFolder + "/Island03_LowPoly.asset");

            var go = new GameObject("LowPoly_Island03_Mesh");
            go.transform.SetParent(island3Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Island01Builder.RockMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

            // A grassy terrain top like islands 1 and 2 (same layers and material), cut to the rock's outline.
            bool Inside(float x, float z, float margin)
            {
                float ang = Mathf.Atan2(z - c.z, x - c.x);
                if (ang < 0f) ang += Mathf.PI * 2f;
                return Vector2.Distance(new Vector2(x, z), new Vector2(c.x, c.z)) < Vector2.Distance(edge(ang), new Vector2(c.x, c.z)) - margin;
            }
            const float tSize = 360f, tBase = -20f, tHeight = 60f;
            const int tRes = 257;
            if (AssetDatabase.LoadAssetAtPath<TerrainData>(Island3DataPath) != null) AssetDatabase.DeleteAsset(Island3DataPath);
            var td = new TerrainData { name = "TerrainData_Island03" };
            td.heightmapResolution = tRes;
            td.size = new Vector3(tSize, tHeight, tSize);
            AssetDatabase.CreateAsset(td, Island3DataPath);
            float tx0 = c.x - tSize * 0.5f, tz0 = c.z - tSize * 0.5f, ty0 = c.y + tBase;
            float tCell = tSize / (tRes - 1);
            var th = new float[tRes, tRes];
            for (int z = 0; z < tRes; z++)
                for (int x = 0; x < tRes; x++)
                    th[z, x] = Mathf.Clamp01((top(tx0 + x * tCell, tz0 + z * tCell) - ty0) / tHeight);
            td.SetHeights(0, 0, th);
            int thr = td.holesResolution;
            var tholes = new bool[thr, thr];
            for (int z = 0; z < thr; z++)
                for (int x = 0; x < thr; x++)
                    tholes[z, x] = Inside(tx0 + (x + 0.5f) * tSize / thr, tz0 + (z + 0.5f) * tSize / thr, 0f);
            td.SetHoles(0, 0, tholes);
            td.terrainLayers = Island01Builder.LoadTerrainLayers();
            var tgo = Terrain.CreateTerrainGameObject(td);
            tgo.name = "Terrain_Island03";
            tgo.transform.SetParent(island3Root, false);
            tgo.transform.position = new Vector3(tx0, ty0, tz0);
            var terrain = tgo.GetComponent<Terrain>();
            Object.DestroyImmediate(tgo.GetComponent<TerrainCollider>());   // out of reach: nothing to stand on
            var islandMat = AssetDatabase.LoadAssetAtPath<Material>(WorldAssets.MaterialFolder + "/M_Terrain_Island01.mat");
            if (islandMat != null) terrain.materialTemplate = islandMat;
            terrain.drawInstanced = true;
            terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            terrain.treeDistance = 2500f;          // seen from ~800 m
            terrain.treeBillboardDistance = 250f;
            terrain.basemapDistance = 1500f;
            terrain.heightmapPixelError = 8f;
            float GroundY(float x, float z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + ty0;

            var ruinMat = WorldAssets.Get("M_ConcreteDark", new Color(0.3f, 0.3f, 0.32f));
            var lh = WorldLayout.Island3Lighthouse;
            var ruins = new GameObject("LowPoly_Ruins_Silhouette");
            ruins.transform.SetParent(island3Root, false);
            var rng = new System.Random(22);
            float R() => (float)rng.NextDouble();

            // The ruined city: the Flooded Grounds buildings at their real size (next to the 32 m lighthouse; scaled
            // up they looked like giants), leaning a little and sunk in as if half fallen, kept apart from each other.
            // Four broken high-rise stumps behind them give the skyline some height.
            string[] cityPrefabs = { "Pref_BrickHouse_A", "Pref_BrickHouse_B", "Pref_BrickHouse_C", "Pref_IndBuilding1_A",
                                     "Pref_IndBuilding1_B", "Pref_IndBuilding2_A", "Pref_IndBuilding2_B", "Pref_Cabin1_A",
                                     "Pref_Cabin2_A", "Pref_Church1_A" };
            var taken = new System.Collections.Generic.List<Bounds> { new Bounds(new Vector3(lh.x, c.y, lh.z), new Vector3(30f, 400f, 30f)) };
            int placed = 0;
            for (int i = 0; i < 200 && placed < 30; i++)
            {
                float ang = R() * Mathf.PI * 2f, dist = 10f + R() * 100f;
                float x = c.x + Mathf.Cos(ang) * dist, z = c.z + Mathf.Sin(ang) * dist;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDressing.Prefab(cityPrefabs[placed % cityPrefabs.Length]));
                if (prefab == null) break;
                var b0 = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ruins.transform);
                b0.transform.localScale = Vector3.one * (0.9f + R() * 0.3f);
                b0.transform.rotation = Quaternion.Euler(R() * 4f - 2f, R() * 360f, R() * 4f - 2f);
                b0.transform.position = new Vector3(x, 0f, z);
                var bb = PrefabDressing.Bounds(b0);
                var flat = new Bounds(new Vector3(bb.center.x, c.y, bb.center.z), new Vector3(bb.size.x + 4f, 400f, bb.size.z + 4f));
                bool clash = false;
                foreach (var t in taken) if (t.Intersects(flat)) { clash = true; break; }
                if (clash) { Object.DestroyImmediate(b0); continue; }
                taken.Add(flat);
                b0.name = "Ruin_" + placed;
                b0.transform.position += Vector3.up * (GroundY(x, z) - bb.min.y - 0.5f - R() * 1f);
                placed++;
            }
            int towers = placed > 0 ? 4 : 14;   // without the pack: the old grey-box city
            for (int i = 0; i < towers; i++)
            {
                float ang = R() * Mathf.PI * 2f, dist = 30f + R() * 70f;
                float x = c.x + Mathf.Cos(ang) * dist, z = c.z + Mathf.Sin(ang) * dist;
                float hgt = placed > 0 ? 14f + R() * 10f : 12f + R() * 45f;
                var t = WorldAssets.Box(ruins.transform, "Tower_" + i, Vector3.zero, new Vector3(7f + R() * 4f, hgt, 7f + R() * 4f), ruinMat, false);
                t.transform.position = new Vector3(x, GroundY(x, z) + hgt * 0.5f - 1f, z);
                t.transform.rotation = Quaternion.Euler(R() * 6f, R() * 90f, R() * 6f);
            }

            // The signalman's lighthouse: the same model as island 2's, 32 m tall.
            float lhGround = GroundY(lh.x, lh.z);
            Vector3 lampAt = lh;
            var lhPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDressing.Prefab("LightHouse_A"));
            if (lhPrefab != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(lhPrefab, island3Root);
                model.name = "Island03_Lighthouse";
                model.transform.position = new Vector3(lh.x, lhGround, lh.z);
                var mb = PrefabDressing.Bounds(model);
                model.transform.localScale = Vector3.one * (32f / Mathf.Max(1f, mb.size.y));
                mb = PrefabDressing.Bounds(model);
                model.transform.position += Vector3.up * (lhGround - mb.min.y - 0.5f);
                mb = PrefabDressing.Bounds(model);
                // Centred where Dineth's lighthouse stood (WorldLayout.Island3Lighthouse); the model's pivot is off-centre.
                model.transform.position += new Vector3(lh.x - mb.center.x, 0f, lh.z - mb.center.z);
                mb = PrefabDressing.Bounds(model);
                lampAt = new Vector3(mb.center.x, mb.max.y - mb.size.y * 0.12f, mb.center.z);   // the lamp room under the roof
            }
            else
            {
                var tower = WorldAssets.Cylinder(island3Root, "LowPoly_Lighthouse", Vector3.zero, new Vector3(6f, (lh.y - lhGround) * 0.5f, 6f), ruinMat, false);
                tower.transform.position = new Vector3(lh.x, (lh.y + lhGround) * 0.5f, lh.z);
                lampAt = lh + Vector3.up * 2f;
            }

            // Ground: grass with mud patches, rock on the steep bits, dirt round the buildings and the lighthouse.
            taken.Add(new Bounds(new Vector3(lh.x, c.y, lh.z), new Vector3(22f, 400f, 22f)));
            foreach (Transform t in ruins.transform)
            {
                var tb = PrefabDressing.Bounds(t.gameObject);
                taken.Add(new Bounds(new Vector3(tb.center.x, c.y, tb.center.z), new Vector3(tb.size.x + 2f, 400f, tb.size.z + 2f)));
            }
            int ares = 256;
            td.alphamapResolution = ares;
            var amap = new float[ares, ares, td.terrainLayers.Length];
            float astep = tSize / ares;
            for (int z = 0; z < ares; z++)
                for (int x = 0; x < ares; x++)
                {
                    float wx = tx0 + (x + 0.5f) * astep, wz = tz0 + (z + 0.5f) * astep;
                    float slope = td.GetSteepness((x + 0.5f) / ares, (z + 0.5f) / ares);
                    float rock = WorldLayout.Smooth(24f, 38f, slope);
                    var pt = new Vector3(wx, c.y, wz);
                    float dirt = 0f;
                    foreach (var b in taken) if (b.Contains(pt)) { dirt = 0.85f; break; }
                    dirt *= 1f - rock;
                    float grass = Mathf.Clamp01(1f - rock - dirt);
                    float mud = grass * 0.4f * Island01Builder.Fbm(wx * 0.05f, wz * 0.05f, 2);
                    grass -= mud;
                    amap[z, x, 0] = grass;
                    amap[z, x, 1] = mud;
                    amap[z, x, 2] = rock;
                    if (amap.GetLength(2) > 5) amap[z, x, 5] = dirt; else amap[z, x, 1] += dirt;
                }
            td.SetAlphamaps(0, 0, amap);

            // Trees: island 1's trees (not its fences), in groves round the town and thinning into it.
            var t1 = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            int trees = 0;
            if (t1 != null && t1.terrainData.treeInstances.Length > 0)
            {
                var src = t1.terrainData;
                td.treePrototypes = src.treePrototypes;
                td.RefreshPrototypes();
                var templates = new System.Collections.Generic.List<TreeInstance>();
                foreach (var ti in src.treeInstances)
                {
                    var pr = src.treePrototypes[ti.prototypeIndex].prefab;
                    if (pr != null && !pr.name.ToLowerInvariant().Contains("fence")) templates.Add(ti);
                }
                var inst = new System.Collections.Generic.List<TreeInstance>();
                for (int i = 0; i < 6000 && trees < 700 && templates.Count > 0; i++)
                {
                    float x = tx0 + R() * tSize, z = tz0 + R() * tSize;
                    if (!Inside(x, z, 5f)) continue;
                    float grove = Mathf.PerlinNoise(x * 0.03f + 7.1f, z * 0.03f + 3.9f);
                    float fromTown = Vector2.Distance(new Vector2(x, z), new Vector2(c.x, c.z));
                    if (R() > Mathf.InverseLerp(0.3f, 0.7f, grove) * Mathf.InverseLerp(40f, 110f, fromTown) + 0.05f) continue;
                    float u = (x - tx0) / tSize, v = (z - tz0) / tSize;
                    if (td.GetSteepness(u, v) > 32f) continue;
                    var at = new Vector3(x, c.y, z);
                    bool hit = false;
                    foreach (var b in taken) if (b.Contains(at)) { hit = true; break; }
                    if (hit) continue;
                    var tree = templates[(int)(R() * templates.Count) % templates.Count];
                    tree.position = new Vector3(u, td.GetInterpolatedHeight(u, v) / tHeight, v);
                    tree.rotation = R() * Mathf.PI * 2f;
                    inst.Add(tree);
                    trees++;
                }
                td.SetTreeInstances(inst.ToArray(), true);
            }
            EditorUtility.SetDirty(td);
            Debug.Log($"[World] Island 3: {placed} buildings, {trees} trees");

            // A band of cloud under the island, like the haze the other islands float in.
            var clouds = CreatureLook.NewSystem(island3Root, "Island03_CloudBand", Vector3.zero);
            clouds.transform.position = new Vector3(c.x, c.y - 45f, c.z);
            var cm = clouds.main;
            cm.loop = true; cm.prewarm = true; cm.playOnAwake = true; cm.duration = 40f;
            cm.startLifetime = new ParticleSystem.MinMaxCurve(50f, 80f);
            cm.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            cm.startSize = new ParticleSystem.MinMaxCurve(60f, 110f);
            cm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            cm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.94f, 0.97f, 0.42f), new Color(0.8f, 0.83f, 0.88f, 0.3f));
            cm.maxParticles = 90; cm.simulationSpace = ParticleSystemSimulationSpace.World;
            var ce = clouds.emission; ce.rateOverTime = 1.4f;
            var cs = clouds.shape; cs.shapeType = ParticleSystemShapeType.Donut; cs.radius = 150f; cs.donutRadius = 45f; cs.rotation = new Vector3(90f, 0f, 0f);
            var cc = clouds.colorOverLifetime; cc.enabled = true; cc.color = CreatureLook.Fade(0.15f, 0.8f);
            var cr = clouds.GetComponent<ParticleSystemRenderer>();
            cr.sharedMaterial = CreatureLook.ParticleMaterial("M_FX_CloudPuff", CreatureLook.DotTexture(), false);
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cr.receiveShadows = false;
            cr.maxParticleSize = 5f;
            clouds.gameObject.AddComponent<NightDimmer>();

            // Scenery only: no shadows, no colliders anywhere on the island.
            foreach (var col in island3Root.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (var rend in island3Root.GetComponentsInChildren<Renderer>(true))
            {
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }

            // The blinking beacon in the lamp room: dim by day, bright with a big halo at night (BeaconBlink).
            var beacon = new GameObject("Distant_Lighthouse_Beacon");
            beacon.transform.SetParent(island3Root, false);
            beacon.transform.position = lampAt;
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
            blink.enabledOnStart = false; // turned on by the Act VII story (LighthouseEnding: the binoculars)

            // Its light is turned on island 2: a beam from the lamp room to the island 2 lighthouse gallery, blinking
            // with the beacon at night. Head-on (from the gallery) it reads as a bright flash; from the side, a beam.
            var gallery = GameObject.Find("SignalFire_GlassLens_Point");
            Vector3 target = gallery != null ? gallery.transform.position : WorldLayout.LighthouseCenter + Vector3.up * 38f;
            var beamMesh = BeamCone(180f, 0.8f, 14f, 24);
            SaveMesh(beamMesh, TerrainFolder + "/Island03_BeaconBeam.asset");
            var beam = new GameObject("Beacon_Beam");
            beam.transform.SetParent(beacon.transform, false);
            beam.transform.rotation = Quaternion.LookRotation(target - lampAt);
            beam.AddComponent<MeshFilter>().sharedMesh = beamMesh;
            var beamR = beam.AddComponent<MeshRenderer>();
            var fade = CreatureLook.MakeTexture("T_FX_BeamFade", 64, (u, v) => new Color(1f, 1f, 1f, Mathf.Pow(1f - v, 1.6f)));
            var beamMat = CreatureLook.ParticleMaterial("M_FX_BeaconBeam", fade, true);
            beamMat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.55f, 0.55f));
            beamMat.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(beamMat);
            beamR.sharedMaterial = beamMat;
            beamR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beamR.receiveShadows = false;
            beamR.enabled = false;
            blink.beam = beamR;
            light.type = LightType.Spot;   // and the light itself shines that way
            light.transform.rotation = Quaternion.LookRotation(target - lampAt);
            beam.transform.localRotation = Quaternion.identity;   // turned with the beacon
            light.spotAngle = 30f;
            light.range = 200f;
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        /// <summary>An open cone along +Z: radius r0 at the apex end, r1 at `length`; v runs 0 → 1 along it.</summary>
        private static Mesh BeamCone(float length, float r0, float r1, int sides)
        {
            var v = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>();
            var t = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                v.Add(dir * r0); uv.Add(new Vector2(i / (float)sides, 0f));
                v.Add(dir * r1 + Vector3.forward * length); uv.Add(new Vector2(i / (float)sides, 1f));
            }
            for (int i = 0; i < sides; i++)
            {
                int k = i * 2;
                t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
            }
            var m = new Mesh { name = "Island03_BeaconBeam" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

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
