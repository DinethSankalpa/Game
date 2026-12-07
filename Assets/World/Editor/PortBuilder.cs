using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// The abandoned port on island 2 (Act VII): warehouses from Flooded Grounds round the edge of the
    /// apron, and a container yard of generated 40 ft shipping containers (corrugated sides, door end
    /// with locking bars, corner posts), some stacked two high. Replaces the grey-box containers.
    /// Spots are searched, not hard-coded: each must be flat solid ground on the island, clear of the
    /// office, the steel box and the wolf-fight circle, and not overlap anything already placed.
    /// When the "Shipping Container PBR" pack is downloaded and imported, swap <see cref="ContainerMesh"/> for it.
    /// Called from LandmarksBuilder (step 4). Safe to run again.
    /// </summary>
    public static class PortBuilder
    {
        const float L40 = 12.19f, L20 = 6.06f, W = 2.44f, H = 2.59f;   // ISO 40 ft and 20 ft containers
        static readonly string[] Warehouses = { "Pref_IndBuilding1_A", "Pref_IndBuilding2_B", "Pref_IndBuilding2_A", "Pref_Cabin1_A" };
        static readonly Color[] Paint =
        {
            new Color(0.62f, 0.2f, 0.14f), new Color(0.16f, 0.3f, 0.45f), new Color(0.2f, 0.38f, 0.25f),
            new Color(0.78f, 0.42f, 0.12f), new Color(0.45f, 0.45f, 0.44f), new Color(0.55f, 0.5f, 0.2f),
        };

        public static void Build(Transform port, Terrain t)
        {
            if (port == null || t == null) return;
            for (int i = port.childCount - 1; i >= 0; i--)
            {
                var c = port.GetChild(i);
                if (c.name.StartsWith("ShippingContainer_") || c.name.StartsWith("Model_PortWarehouse_") || c.name == "Port_Containers")
                    Object.DestroyImmediate(c.gameObject);
            }
            float baseY = port.position.y;
            var blocked = new List<Bounds>();
            foreach (var n in new[] { "Model_PortOffice", "SteelBox_Gasoline_CrowbarT2" })
            {
                var o = port.Find(n);
                if (o != null) blocked.Add(Grow(PrefabDressing.Bounds(o.gameObject), 2f));
            }
            var wolves = port.Find("Spawn_AlphaWolf_Pack");
            if (wolves != null) blocked.Add(new Bounds(wolves.position, new Vector3(10f, 10f, 10f)));   // room for the wolf fight

            // Warehouses round the edge, facing the middle.
            int built = 0;
            foreach (var name in Warehouses)
            {
                var path = PrefabDressing.Prefab(name);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
                bool ok = false;
                for (float r = 30f; r >= 15f && !ok; r -= 3f)
                    for (int a = 0; a < 24 && !ok; a++)
                    {
                        float ang = (a * 15f + built * 37f) * Mathf.Deg2Rad;
                        var pos = port.position + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
                        float yaw = Mathf.Atan2(-Mathf.Cos(ang), -Mathf.Sin(ang)) * Mathf.Rad2Deg;   // door side towards the yard
                        var go = PrefabDressing.Place(port, path, pos, yaw, t, 1f, $"Model_PortWarehouse_{built}");
                        if (go == null) break;
                        var b = PrefabDressing.Bounds(go);
                        if (Fits(t, b, baseY, blocked)) { blocked.Add(Grow(b, 0.8f)); ok = true; built++; }
                        else Object.DestroyImmediate(go);
                    }
            }

            // Container yard.
            var mesh40 = ContainerMesh(L40);
            var mesh20 = ContainerMesh(L20);
            var yard = new GameObject("Port_Containers").transform;
            yard.SetParent(port, false);
            var rng = new System.Random(19);
            int placed = 0;
            for (int attempt = 0; attempt < 1500 && placed < 16; attempt++)
            {
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                float r = 5f + (float)rng.NextDouble() * 22f;
                var pos = port.position + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
                float yaw = (rng.Next(2) * 90f) + (float)(rng.NextDouble() * 16.0 - 8.0);
                var rot = Quaternion.Euler(0f, yaw, 0f);
                float len = rng.NextDouble() < 0.45 ? L20 : L40;   // a mix of 20 ft and 40 ft boxes
                var fb = FootprintBounds(pos, rot, len);
                fb.center = new Vector3(fb.center.x, baseY + H * 0.5f, fb.center.z);
                if (!Fits(t, fb, baseY, blocked)) continue;
                int stack = rng.NextDouble() < 0.35 ? 2 : 1;
                for (int s = 0; s < stack; s++)
                {
                    var c = new GameObject($"ShippingContainer_{placed}" + (s > 0 ? "_Top" : ""));
                    c.transform.SetParent(yard, false);
                    float g = Ground(t, pos);
                    // The top one is a little out of line, like it was dropped in a hurry.
                    c.transform.position = new Vector3(pos.x, g + s * H, pos.z) + (s > 0 ? rot * new Vector3(0.15f, 0f, 0.4f) : Vector3.zero);
                    c.transform.rotation = s > 0 ? rot * Quaternion.Euler(0f, 3f, 0f) : rot;
                    c.AddComponent<MeshFilter>().sharedMesh = len < 10f ? mesh20 : mesh40;
                    c.AddComponent<MeshRenderer>().sharedMaterial = ContainerMaterial(rng.Next(Paint.Length));
                    var bc = c.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, H * 0.5f, 0f);
                    bc.size = new Vector3(W, H, len);
                    GameObjectUtility.SetStaticEditorFlags(c, StaticEditorFlags.BatchingStatic);
                }
                blocked.Add(Grow(fb, 0.6f));
                placed++;
            }
            Debug.Log($"PortBuilder: {built} warehouses, {placed} container spots.");
        }

        static bool Fits(Terrain t, Bounds b, float baseY, List<Bounds> blocked)
        {
            foreach (var o in blocked) if (o.Intersects(b)) return false;
            // Flat, solid island ground under the whole footprint (no rim, no hole).
            for (int ix = 0; ix <= 4; ix++)
                for (int iz = 0; iz <= 4; iz++)
                {
                    var q = new Vector3(Mathf.Lerp(b.min.x, b.max.x, ix / 4f), 0f, Mathf.Lerp(b.min.z, b.max.z, iz / 4f));
                    // Island ground under it (not a hole or the sky); props in the way don't matter here.
                    bool ground = false;
                    foreach (var h in Physics.RaycastAll(new Vector3(q.x, baseY + 30f, q.z), Vector3.down, 60f))
                        if (h.collider is TerrainCollider) { ground = true; break; }
                    if (!ground) return false;
                    float g = Ground(t, q);
                    if (g < baseY - 0.7f || g > baseY + 1.2f) return false;
                }
            return true;
        }

        static float Ground(Terrain t, Vector3 p) => t.SampleHeight(p) + t.transform.position.y;

        static Bounds FootprintBounds(Vector3 pos, Quaternion rot, float L)
        {
            var b = new Bounds(pos, Vector3.zero);
            for (int i = 0; i < 4; i++)
                b.Encapsulate(pos + rot * new Vector3((i & 1) == 0 ? -W * 0.5f : W * 0.5f, 0f, (i & 2) == 0 ? -L * 0.5f : L * 0.5f));
            b.size = new Vector3(b.size.x, H, b.size.z);
            return b;
        }

        static Bounds Grow(Bounds b, float m) { b.Expand(new Vector3(m * 2f, 0f, m * 2f)); return b; }

        static Material ContainerMaterial(int i)
        {
            var mat = WorldAssets.Get("M_Container_" + i, Paint[i], 0.25f, 0.5f);
            var a = AssetDatabase.LoadAssetAtPath<Texture2D>(PrefabDressing.FgRoot + "/Content/Textures/DET_Rust1_AS.tif");
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(PrefabDressing.FgRoot + "/Content/Textures/DET_Rust1_N.tif");
            if (a != null) { mat.SetTexture("_BaseMap", a); mat.SetTextureScale("_BaseMap", new Vector2(1f, 1f)); }
            if (n != null) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); }
            // The rust texture is dark brown; lift the paint so the colour still reads.
            mat.SetColor("_BaseColor", Paint[i] * 1.9f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A 20 or 40 ft container: corrugated sides and roof edge, flat door end with four locking bars, corner posts. Pivot at the bottom centre; length along Z.</summary>
        public static Mesh ContainerMesh(float L)
        {
            string tag = L < 10f ? "20ft" : "40ft";
            string path = $"Assets/World/Generated/Container{tag}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);

            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float uScale = 0.5f)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                float w = Vector3.Distance(a, b) * uScale, h = Vector3.Distance(a, d) * uScale;
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(w, 0)); uv.Add(new Vector2(w, h)); uv.Add(new Vector2(0, h));
                tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i); tri.Add(i + 2); tri.Add(i + 3);   // clockwise = front face in Unity
            }
            void Box(Vector3 c, Vector3 s)
            {
                var e = s * 0.5f;
                Vector3 P(float x, float y, float z) => c + new Vector3(x * e.x, y * e.y, z * e.z);
                Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));
                Quad(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1));
                Quad(P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1));
                Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1));
                Quad(P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1));
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1));
            }

            const float pitch = 0.28f, depth = 0.035f, post = 0.16f;
            float hl = L * 0.5f - post, hw = W * 0.5f;
            // Corrugated sides: a trapezoid profile along the length.
            int ribs = Mathf.RoundToInt((hl * 2f) / pitch);
            for (int side = -1; side <= 1; side += 2)
                for (int r = 0; r < ribs; r++)
                {
                    float z0 = -hl + r * pitch;
                    float[] zs = { z0, z0 + pitch * 0.2f, z0 + pitch * 0.5f, z0 + pitch * 0.7f, z0 + pitch };
                    float[] xs = { 0f, depth, depth, 0f, 0f };
                    for (int k = 0; k < 4; k++)
                    {
                        float xa = side * (hw - depth + xs[k]), xb = side * (hw - depth + xs[k + 1]);
                        var a = new Vector3(xa, 0.1f, zs[k]); var b = new Vector3(xb, 0.1f, zs[k + 1]);
                        var c2 = new Vector3(xb, H - 0.1f, zs[k + 1]); var d = new Vector3(xa, H - 0.1f, zs[k]);
                        if (side > 0) Quad(b, a, d, c2); else Quad(a, b, c2, d);
                    }
                }
            // Roof, floor, ends.
            Box(new Vector3(0f, H - 0.05f, 0f), new Vector3(W, 0.1f, L - 0.02f));
            Box(new Vector3(0f, 0.05f, 0f), new Vector3(W, 0.1f, L - 0.02f));
            Box(new Vector3(0f, H * 0.5f, -L * 0.5f + 0.06f), new Vector3(W - 0.02f, H - 0.2f, 0.06f));   // back wall
            Box(new Vector3(0f, H * 0.5f, L * 0.5f - 0.06f), new Vector3(W - 0.02f, H - 0.2f, 0.06f));    // doors
            Box(new Vector3(0f, H * 0.5f, L * 0.5f - 0.02f), new Vector3(0.03f, H - 0.3f, 0.03f));       // door gap seam
            for (int i = 0; i < 4; i++)                                                                   // locking bars
                Box(new Vector3(-W * 0.375f + i * W * 0.25f, H * 0.5f, L * 0.5f + 0.02f), new Vector3(0.045f, H - 0.35f, 0.045f));
            // Corner posts and top/bottom rails.
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Box(new Vector3(sx * (hw - post * 0.5f), H * 0.5f, sz * (L * 0.5f - post * 0.5f)), new Vector3(post, H, post));
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Box(new Vector3(sx * (hw - 0.06f), H - 0.08f, 0f), new Vector3(0.12f, 0.16f, L));
                Box(new Vector3(sx * (hw - 0.06f), 0.08f, 0f), new Vector3(0.12f, 0.16f, L));
            }

            var mesh = new Mesh { name = "Container" + tag };
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            WorldAssets.EnsureFolder("Assets/World/Generated");
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
