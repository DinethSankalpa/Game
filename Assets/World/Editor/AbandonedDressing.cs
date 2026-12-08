using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Step 6 (part): makes the settlements look abandoned.
    ///  - (no more rubble piles: the playtest found the mound + plank + cobbles heap ugly, so it isn't built
    ///    anywhere; re-running step 6 removes the old ones. Loose broken chunks, Debris(), are used instead
    ///    where a scene needs rubble, e.g. round the Act I clock)
    ///  - dead trees, tall grass and bushes creeping round the buildings
    ///  - drifting leaves outside, dust motes inside
    /// If a rubble / debris / dead-branch pack is imported later (Destroyed Building
    /// Kit, Dry Trees, ...), its prefabs are mixed in automatically by name.
    /// Everything goes under Populate_Rubble / Populate_Abandoned groups (re-runnable).
    /// </summary>
    public static class AbandonedDressing
    {
        private const string GenFolder = "Assets/World/Prefabs/Generated";
        private const string FgRoot = PrefabDressing.FgRoot;

        public static void Build()
        {
            var terrain = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            var world = GameObject.Find("World_Root");
            if (terrain == null || world == null) return;
            Physics.SyncTransforms();

            var rng = new System.Random(4242);
            var buildings = FindBuildings(world.transform);
            var noGo = StreetRects(world.transform);
            var extra = FindPackPrefabs(new[] { "rubble", "debris", "brickpile", "brick_pile", "concrete_chunk" });
            var branches = FindPackPrefabs(new[] { "branch", "stump", "log_", "deadtree", "dead_tree", "drytree", "dry_tree", "trunk" });

            // Playtest: the rubble heap (mound + wooden plank + cobble stones) looked bad: remove it everywhere, build none.
            foreach (var t in world.GetComponentsInChildren<Transform>(true))
                if (t != null && (t.name == "Populate_Rubble" || t.name == "Populate_StreetDebris")) Object.DestroyImmediate(t.gameObject);
            Nature(world.transform, terrain, buildings, noGo, branches, rng);

            // The grey-box street slabs: the terrain under them is painted asphalt, so show that
            // (cracked, weedy) instead of a flat box. The collider stays.
            foreach (var r in world.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name == "Street_Asphalt" || r.name.StartsWith("Street_Slab")) r.enabled = false;
        }

        // ------------------------------------------------------------------
        // Rubble
        // ------------------------------------------------------------------

        private static List<Transform> FindBuildings(Transform root)
        {
            var list = new List<Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>())
            {
                if (!t.name.StartsWith("Model_")) continue;
                var b = PrefabDressing.Bounds(t.gameObject);
                // Buildings only: big footprint and tall (not cars, boats, lamps, graves, clocks).
                if (Mathf.Min(b.size.x, b.size.z) >= 4.5f && b.size.y >= 4f && !t.name.Contains("Car") && !t.name.Contains("Boat") && !t.name.Contains("Radio"))
                    list.Add(t);
            }
            return list;
        }

        private static List<Bounds> StreetRects(Transform root)
        {
            var list = new List<Bounds>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("Street") || r.name.StartsWith("Road") || r.name.Contains("Asphalt"))
                {
                    var b = r.bounds;
                    // Keep the middle of the road clear; the verges can take debris.
                    b.Expand(new Vector3(-Mathf.Min(3f, b.size.x * 0.3f), 10f, -Mathf.Min(3f, b.size.z * 0.3f)));
                    list.Add(b);
                }
            return list;
        }

        private static bool OnStreet(Vector3 p, List<Bounds> noGo)
        {
            foreach (var b in noGo) if (p.x > b.min.x && p.x < b.max.x && p.z > b.min.z && p.z < b.max.z) return true;
            return false;
        }

        private static void RubbleAround(Transform building, Terrain terrain, List<Bounds> noGo, List<GameObject> extra, System.Random rng)
        {
            var slot = building.parent;
            var old = slot.Find("Populate_Rubble");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var group = new GameObject("Populate_Rubble").transform;
            group.SetParent(slot, false);
            Physics.SyncTransforms();

            var b = PrefabDressing.Bounds(building.gameObject);
            int piles = 3 + rng.Next(2), placed = 0;
            for (int tries = 0; tries < 24 && placed < piles; tries++)
            {
                // A point just outside one of the four walls.
                int side = rng.Next(4);
                float t = (float)rng.NextDouble() * 0.8f + 0.1f;
                float off = 0.6f + (float)rng.NextDouble() * 1.4f;
                Vector3 p = side switch
                {
                    0 => new Vector3(Mathf.Lerp(b.min.x, b.max.x, t), 0f, b.min.z - off),
                    1 => new Vector3(Mathf.Lerp(b.min.x, b.max.x, t), 0f, b.max.z + off),
                    2 => new Vector3(b.min.x - off, 0f, Mathf.Lerp(b.min.z, b.max.z, t)),
                    _ => new Vector3(b.max.x + off, 0f, Mathf.Lerp(b.min.z, b.max.z, t)),
                };
                if (OnStreet(p, noGo)) continue;
                p.y = Ground(terrain, p);
                if (float.IsNaN(p.y)) continue;
                float radius = 1.1f + (float)rng.NextDouble() * 1.2f;
                // Not inside another building or a doorway's walk-in (walls are colliders; keep 0.4 m off them).
                if (Physics.CheckSphere(p + Vector3.up * (radius * 0.5f + 0.2f), radius * 0.45f, ~0, QueryTriggerInteraction.Ignore)) continue;
                Pile(group, p, radius, 0.45f + (float)rng.NextDouble() * 0.6f, extra, rng);
                placed++;
                Physics.SyncTransforms();
            }

            // One smaller heap inside, on the ground floor, if there's room.
            var floors = new List<float>();
            for (int tries = 0; tries < 14; tries++)
            {
                var q = new Vector3(Mathf.Lerp(b.min.x + 1.5f, b.max.x - 1.5f, (float)rng.NextDouble()), 0f, Mathf.Lerp(b.min.z + 1.5f, b.max.z - 1.5f, (float)rng.NextDouble()));
                floors = PrefabDressing.FloorsAt(q, building.gameObject);
                if (floors.Count == 0) continue;
                q.y = floors[0];
                if (!Physics.Raycast(q + Vector3.up * 0.3f, Vector3.up, 12f, ~0, QueryTriggerInteraction.Ignore)) continue;   // must be under a roof
                if (Physics.CheckSphere(q + Vector3.up * 0.95f, 0.7f, ~0, QueryTriggerInteraction.Ignore)) continue;
                Pile(group, q, 0.8f, 0.35f, null, rng);
                break;
            }
        }

        /// <summary>
        /// Loose broken plaster and brick on a floor: a scatter of small chunks round a point, no mound, no plank,
        /// no cobble stones. Seated on whatever is below each chunk (a floor inside a house). No colliders.
        /// </summary>
        public static Transform Debris(Transform parent, string name, Vector3 centre, float radius, int count, int seed)
        {
            var rng = new System.Random(seed);
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var g = new GameObject(name).transform;
            g.SetParent(parent, true);
            g.position = centre;
            var mat = RubbleMaterial();
            for (int i = 0; i < count; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = Mathf.Sqrt((float)rng.NextDouble()) * radius;
                var at = centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float y = centre.y;
                if (Physics.Raycast(at + Vector3.up * 0.6f, Vector3.down, out var hit, 1.5f, ~0, QueryTriggerInteraction.Ignore)) y = hit.point.y;
                var c = new GameObject("Chunk");
                c.transform.SetParent(g, true);
                float s = 0.06f + (float)rng.NextDouble() * (i < 3 ? 0.3f : 0.16f);
                c.transform.position = new Vector3(at.x, y + s * 0.2f, at.z);
                c.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 40f - 20f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 40f - 20f);
                c.transform.localScale = new Vector3(s * (1f + (float)rng.NextDouble()), s * 0.5f, s);
                c.AddComponent<MeshFilter>().sharedMesh = ChunkMesh(rng.Next(3));
                c.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            return g;
        }

        /// <summary>A heap of broken masonry: mound + chunks + a plank or two + cobbles.
        /// Not used any more (playtest: it looked bad); kept only for reference.</summary>
        public static void Pile(Transform parent, Vector3 pos, float radius, float height, List<GameObject> extra, System.Random rng)
        {
            var pile = new GameObject("RubblePile").transform;
            pile.SetParent(parent, false);
            pile.position = pos;
            pile.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            var mat = RubbleMaterial();

            var mound = new GameObject("Mound");
            mound.transform.SetParent(pile, false);
            mound.transform.localPosition = Vector3.down * 0.12f;
            mound.transform.localScale = new Vector3(radius, height, radius * (0.75f + (float)rng.NextDouble() * 0.5f));
            var mesh = MoundMesh(rng.Next(4));
            mound.AddComponent<MeshFilter>().sharedMesh = mesh;
            mound.AddComponent<MeshRenderer>().sharedMaterial = mat;
            mound.AddComponent<MeshCollider>().sharedMesh = mesh;

            int chunks = 5 + rng.Next(7);
            for (int i = 0; i < chunks; i++)
            {
                var c = new GameObject("Chunk");
                c.transform.SetParent(pile, false);
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = (float)rng.NextDouble() * radius * 1.15f;
                float surf = height * Mathf.Pow(Mathf.Clamp01(1f - (r / radius) * (r / radius)), 0.8f);
                c.transform.localPosition = new Vector3(Mathf.Cos(a) * r, surf - 0.05f, Mathf.Sin(a) * r);
                c.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f);
                float s = 0.12f + (float)rng.NextDouble() * 0.38f;
                c.transform.localScale = new Vector3(s * (1f + (float)rng.NextDouble()), s * 0.6f, s);
                c.AddComponent<MeshFilter>().sharedMesh = ChunkMesh(rng.Next(3));
                c.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }

            var plank = AssetDatabase.LoadAssetAtPath<GameObject>(FgRoot + "/Prefabs/Buildings/Structures1/Struct_WoodBoard_A.prefab");
            if (plank != null && rng.NextDouble() < 0.7)
            {
                var p = (GameObject)PrefabUtility.InstantiatePrefab(plank, pile);
                p.transform.localPosition = new Vector3(radius * 0.3f, height * 0.5f, 0f);
                p.transform.localRotation = Quaternion.Euler(18f + (float)rng.NextDouble() * 30f, (float)rng.NextDouble() * 360f, 6f);
                var pb = PrefabDressing.Bounds(p);
                float len = Mathf.Max(pb.size.x, pb.size.z);
                if (len > radius * 2.2f) p.transform.localScale *= radius * 2.2f / len;
                StripColliders(p);
            }
            for (int i = 0; i < 2; i++)
            {
                var rock = AssetDatabase.LoadAssetAtPath<GameObject>($"{FgRoot}/Prefabs/Nature/Rocks/CobbleRock_{(char)('A' + rng.Next(6))}.prefab");
                if (rock == null) break;
                var r = (GameObject)PrefabUtility.InstantiatePrefab(rock, pile);
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                r.transform.localPosition = new Vector3(Mathf.Cos(a) * radius * 1.1f, 0f, Mathf.Sin(a) * radius * 1.1f);
                r.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                r.transform.localScale *= 0.5f + (float)rng.NextDouble() * 0.5f;
                StripColliders(r);
            }
            if (extra != null && extra.Count > 0 && rng.NextDouble() < 0.6)
            {
                var e = (GameObject)PrefabUtility.InstantiatePrefab(extra[rng.Next(extra.Count)], pile);
                e.transform.localPosition = new Vector3(-radius * 0.4f, 0f, radius * 0.2f);
                var eb = PrefabDressing.Bounds(e);
                float big = Mathf.Max(eb.size.x, eb.size.z);
                if (big > radius * 2f) e.transform.localScale *= radius * 2f / big;
            }
        }

        private static void StripColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }

        private static void StreetDebris(Transform world, Terrain terrain, List<Bounds> noGo, System.Random rng)
        {
            var town = GameObject.Find("Zone02_Town_Buildings")?.transform;
            if (town == null) return;
            var old = town.Find("Populate_StreetDebris");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var group = new GameObject("Populate_StreetDebris").transform;
            group.SetParent(town, false);
            var c = WorldLayout.TownCenter;
            for (int i = 0; i < 14; i++)
            {
                // Scattered broken masonry on the verges and the edge of the road.
                var p = new Vector3(c.x - 48f + (float)rng.NextDouble() * 96f, 0f, c.z + (rng.Next(2) == 0 ? -1f : 1f) * (3.2f + (float)rng.NextDouble() * 2.5f));
                p.y = Ground(terrain, p);
                if (float.IsNaN(p.y)) continue;
                if (Physics.CheckSphere(p + Vector3.up * 0.5f, 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                Pile(group, p, 0.45f + (float)rng.NextDouble() * 0.4f, 0.18f, null, rng);
            }
        }

        // ------------------------------------------------------------------
        // Overgrowth, dead trees, leaves, dust
        // ------------------------------------------------------------------

        private static void Nature(Transform world, Terrain terrain, List<Transform> buildings, List<Bounds> noGo, List<GameObject> branches, System.Random rng)
        {
            var zones = GameObject.Find("World_Root/ISLAND_01_MAIN/Zones")?.transform ?? world;
            var old = zones.Find("Populate_Abandoned");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var group = new GameObject("Populate_Abandoned").transform;
            group.SetParent(zones, false);

            string nat = FgRoot + "/Prefabs/Nature";
            var deadTree = AssetDatabase.LoadAssetAtPath<GameObject>(nat + "/Trees/TreeCreator_Tall_C_Dead.prefab");
            var grasses = new List<GameObject>();
            foreach (var n in new[] { "Grass_Tall_A", "Grass_Tall_B", "Grass_Tall_C", "Grass_Med_A", "Grass_Med_B", "Grass_Med_C" })
            {
                var g = AssetDatabase.LoadAssetAtPath<GameObject>($"{nat}/Grass/{n}.prefab");
                if (g != null) grasses.Add(g);
            }
            var bushes = new List<GameObject>();
            foreach (var n in new string[0])   // Flooded Grounds "DecoBush" are clipped box hedges: wrong for a ruin
            {
                var g = AssetDatabase.LoadAssetAtPath<GameObject>($"{nat}/Bushes/{n}.prefab");
                if (g != null) bushes.Add(g);
            }

            // Weeds and bushes creeping up the walls.
            foreach (var bld in buildings)
            {
                var b = PrefabDressing.Bounds(bld.gameObject);
                int n = 6 + rng.Next(5);
                for (int i = 0; i < n; i++)
                {
                    var src = (rng.NextDouble() < 0.8 || bushes.Count == 0) ? (grasses.Count > 0 ? grasses[rng.Next(grasses.Count)] : null) : bushes[rng.Next(bushes.Count)];
                    if (src == null) break;
                    float t = (float)rng.NextDouble();
                    int side = rng.Next(4);
                    float off = 0.2f + (float)rng.NextDouble() * 0.8f;
                    Vector3 p = side switch
                    {
                        0 => new Vector3(Mathf.Lerp(b.min.x, b.max.x, t), 0f, b.min.z - off),
                        1 => new Vector3(Mathf.Lerp(b.min.x, b.max.x, t), 0f, b.max.z + off),
                        2 => new Vector3(b.min.x - off, 0f, Mathf.Lerp(b.min.z, b.max.z, t)),
                        _ => new Vector3(b.max.x + off, 0f, Mathf.Lerp(b.min.z, b.max.z, t)),
                    };
                    if (OnStreet(p, noGo)) continue;
                    var go = Drop(group, src, p, terrain, rng, 0.8f, 1.3f);
                    if (go != null) StripColliders(go);
                }
            }

            // Dead trees on the edges of the town, the camp and the housing area.
            var spots = new List<(Vector3 c, float r, int n)>
            {
                (WorldLayout.TownCenter, 62f, 7), (WorldLayout.CampCenter, 22f, 3), (WorldLayout.HousingAreaCenter, 52f, 5),
            };
            foreach (var (c, r, n) in spots)
            {
                for (int i = 0, tries = 0; i < n && tries < 40; tries++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float d = r * (0.75f + (float)rng.NextDouble() * 0.35f);
                    var p = new Vector3(c.x + Mathf.Cos(a) * d, 0f, c.z + Mathf.Sin(a) * d);
                    if (OnStreet(p, noGo)) continue;
                    p.y = Ground(terrain, p);
                    if (float.IsNaN(p.y)) continue;
                    if (Physics.CheckSphere(p + Vector3.up * 2f, 1.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (deadTree != null) Drop(group, deadTree, p, terrain, rng, 0.8f, 1.2f);
                    // Fallen branches round it (from a branch pack if imported).
                    if (branches.Count > 0)
                        for (int k = 0; k < 2; k++)
                        {
                            var q = p + new Vector3((float)rng.NextDouble() * 6f - 3f, 0f, (float)rng.NextDouble() * 6f - 3f);
                            var br = Drop(group, branches[rng.Next(branches.Count)], q, terrain, rng, 0.8f, 1.1f);
                            if (br != null) StripColliders(br);
                        }
                    i++;
                }
            }

            // No drifting leaves: Flooded Grounds' leaf particles use an opaque material after the URP
            // upgrade, so every leaf drew as a grey square. Dust inside a few buildings, with a proper
            // soft particle material (the pack's one has the same problem).
            var dust = AssetDatabase.LoadAssetAtPath<GameObject>(FgRoot + "/Prefabs/Atmospherics/ATM_InteriorDust.prefab");
            var dustTex = AssetDatabase.LoadAssetAtPath<Texture2D>(FgRoot + "/Content/Textures/ATM_DustPartice1_AS.tif");
            var dustMat = dustTex != null ? CreatureLook.ParticleMaterial("M_FX_InteriorDust", dustTex, false) : null;
            if (dust != null)
                for (int i = 0; i < buildings.Count; i += 2)
                {
                    var b = PrefabDressing.Bounds(buildings[i].gameObject);
                    var floors = PrefabDressing.FloorsAt(b.center, buildings[i].gameObject);
                    if (floors.Count == 0) continue;
                    var d = (GameObject)PrefabUtility.InstantiatePrefab(dust, buildings[i].parent.Find("Populate_Rubble") ?? group);
                    d.transform.position = new Vector3(b.center.x, floors[0] + 1.4f, b.center.z);
                    if (dustMat != null)
                        foreach (var pr in d.GetComponentsInChildren<ParticleSystemRenderer>()) pr.sharedMaterial = dustMat;
                }
        }

        private static GameObject Drop(Transform parent, GameObject prefab, Vector3 p, Terrain terrain, System.Random rng, float sMin, float sMax)
        {
            if (prefab == null) return null;
            float gy = Ground(terrain, p);
            if (float.IsNaN(gy)) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.position = new Vector3(p.x, gy - 0.05f, p.z);
            go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            go.transform.localScale *= sMin + (float)rng.NextDouble() * (sMax - sMin);
            return go;
        }

        /// <summary>Ground height under a point on whichever terrain is there (island 1 or 2).</summary>
        private static float Ground(Terrain t, Vector3 p)
        {
            float best = float.MinValue;
            foreach (var h in Physics.RaycastAll(new Vector3(p.x, 600f, p.z), Vector3.down, 1200f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider is TerrainCollider && h.point.y > best) best = h.point.y;
            return best > float.MinValue ? best : float.NaN;   // off the rim (terrain hole): nothing to stand on
        }

        /// <summary>Prefabs from imported asset packs (not ours) whose names contain any keyword.</summary>
        private static List<GameObject> FindPackPrefabs(string[] keywords)
        {
            var list = new List<GameObject>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith("Assets/World/") || !path.StartsWith("Assets/")) continue;
                string n = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                foreach (var k in keywords)
                    if (n.Contains(k)) { var go = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (go != null) list.Add(go); break; }
                if (list.Count > 40) break;
            }
            return list;
        }

        // ------------------------------------------------------------------
        // Generated meshes / material
        // ------------------------------------------------------------------

        public static Material RubbleMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(FgRoot + "/Content/Materials/BLD_Rubble1.mat");
            return m != null ? m : WorldAssets.Get("M_Rubble", new Color(0.45f, 0.42f, 0.38f), 0.05f);
        }

        private static Mesh MoundMesh(int variant)
        {
            string path = $"{GenFolder}/Rubble_Mound_{variant}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            WorldAssets.EnsureFolder(GenFolder);
            const int rings = 8, segs = 22;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            v.Add(new Vector3(0f, 1f, 0f)); uv.Add(new Vector2(0.5f, 0.5f));
            for (int r = 1; r <= rings; r++)
            {
                float rr = r / (float)rings;
                for (int s = 0; s < segs; s++)
                {
                    float a = s / (float)segs * Mathf.PI * 2f;
                    float n = Mathf.PerlinNoise(Mathf.Cos(a) * 1.7f + variant * 7f, Mathf.Sin(a) * 1.7f + rr * 2.3f);
                    float rad = rr * (0.8f + 0.4f * n);
                    float h = Mathf.Pow(Mathf.Clamp01(1f - rr * rr), 0.8f) * (0.75f + 0.5f * Mathf.PerlinNoise(rr * 4f + variant, a * 1.3f));
                    if (r == rings) h = 0f;
                    var p = new Vector3(Mathf.Cos(a) * rad, h, Mathf.Sin(a) * rad);
                    v.Add(p); uv.Add(new Vector2(p.x * 0.9f, p.z * 0.9f));
                }
            }
            for (int s = 0; s < segs; s++) { tri.Add(0); tri.Add(1 + (s + 1) % segs); tri.Add(1 + s); }
            for (int r = 1; r < rings; r++)
            {
                int a0 = 1 + (r - 1) * segs, b0 = 1 + r * segs;
                for (int s = 0; s < segs; s++)
                {
                    int s1 = (s + 1) % segs;
                    tri.Add(a0 + s); tri.Add(a0 + s1); tri.Add(b0 + s);
                    tri.Add(a0 + s1); tri.Add(b0 + s1); tri.Add(b0 + s);
                }
            }
            mesh = new Mesh { name = $"Rubble_Mound_{variant}" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            if (mesh.normals[0].y < 0f)
            {
                for (int i = 0; i < tri.Count; i += 3) (tri[i + 1], tri[i + 2]) = (tri[i + 2], tri[i + 1]);
                mesh.SetTriangles(tri, 0); mesh.RecalculateNormals();
            }
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Mesh ChunkMesh(int variant)
        {
            string path = $"{GenFolder}/Rubble_Chunk_{variant}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            WorldAssets.EnsureFolder(GenFolder);
            var rng = new System.Random(77 + variant);
            // A box with jittered corners, flat-shaded (each face its own vertices).
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
                corners[i] = new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f)
                             + new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.35f;
            int[][] faces = { new[] { 0, 2, 3, 1 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 6, 7, 3 }, new[] { 0, 4, 6, 2 }, new[] { 1, 3, 7, 5 } };
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            foreach (var f in faces)
            {
                int b = v.Count;
                foreach (var i in f) v.Add(corners[i]);
                float u0 = (float)rng.NextDouble(), v0 = (float)rng.NextDouble();
                uv.Add(new Vector2(u0, v0)); uv.Add(new Vector2(u0 + 0.25f, v0)); uv.Add(new Vector2(u0 + 0.25f, v0 + 0.25f)); uv.Add(new Vector2(u0, v0 + 0.25f));
                tri.Add(b); tri.Add(b + 1); tri.Add(b + 2); tri.Add(b); tri.Add(b + 2); tri.Add(b + 3);
            }
            mesh = new Mesh { name = $"Rubble_Chunk_{variant}" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            // Make sure faces point outward.
            if (Vector3.Dot(mesh.normals[0], v[0] + v[1] + v[2] + v[3]) < 0f)
            {
                for (int i = 0; i < tri.Count; i += 3) (tri[i + 1], tri[i + 2]) = (tri[i + 2], tri[i + 1]);
                mesh.SetTriangles(tri, 0); mesh.RecalculateNormals();
            }
            mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
