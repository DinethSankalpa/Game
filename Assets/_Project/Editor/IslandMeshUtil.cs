using UnityEditor;
using UnityEngine;

namespace Subject22.EditorTools
{
    /// <summary>Generated meshes and materials for the floating islands (rocky undersides, flat tops).</summary>
    static class IslandMeshUtil
    {
        internal const string MeshFolder = "Assets/_Project/Islands/Meshes";
        internal const string MaterialFolder = "Assets/_Project/Islands/Materials";

        const float TaperPower = 0.75f, DepthCurve = 1.15f;

        /// <summary>
        /// Upside-down rocky cone: a ring of <paramref name="topRadius"/> at y = 0 narrowing to a point
        /// <paramref name="depth"/> below. With <paramref name="withTopCap"/> it also gets a flat top.
        /// <paramref name="radiusAt"/> (angle in radians, measured from +X toward +Z) overrides the top
        /// radius per direction so the rock follows an uneven coastline exactly.
        /// </summary>
        internal static Mesh RockUnderside(string name, float topRadius, float depth, int seed, bool withTopCap,
                                           System.Func<float, float> radiusAt = null)
        {
            const int segments = 56, rings = 9;
            var rng = new System.Random(seed);
            float Noise(float amount) => (float)(rng.NextDouble() * 2.0 - 1.0) * amount;

            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            const float tile = 6f; // metres per texture repeat

            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float taper = Mathf.Pow(1f - t, TaperPower);
                float y = -depth * Mathf.Pow(t, DepthCurve);
                for (int s = 0; s <= segments; s++) // one extra column so the texture seam wraps cleanly
                {
                    float a = s / (float)segments * Mathf.PI * 2f;
                    // The top ring stays close to round so it lines up with the island's edge.
                    float wobble = r == 0 ? (radiusAt != null ? 0f : Noise(0.03f)) : Noise(0.12f);
                    float rr = (radiusAt != null ? radiusAt(a) : topRadius) * taper * (1f + wobble);
                    if (s == segments) { verts.Add(verts[verts.Count - segments]); uvs.Add(new Vector2(topRadius * Mathf.PI * 2f / tile, y / tile)); continue; }
                    var vtx = new Vector3(Mathf.Cos(a) * rr, y + (r == 0 ? 0f : Noise(depth * 0.03f)), Mathf.Sin(a) * rr);
                    verts.Add(vtx);
                    uvs.Add(new Vector2(a * topRadius / tile, vtx.y / tile));
                }
            }
            int tip = verts.Count;
            verts.Add(new Vector3(Noise(topRadius * 0.1f), -depth * 1.05f, Noise(topRadius * 0.1f)));
            uvs.Add(new Vector2(0f, -depth / tile));

            const int row = segments + 1;
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int a = r * row + s, b = a + 1;
                int c = (r + 1) * row + s, d = c + 1;
                tris.AddRange(new[] { a, b, d, a, d, c });
            }
            int last = rings * row;
            for (int s = 0; s < segments; s++)
                tris.AddRange(new[] { last + s, last + s + 1, tip });

            if (withTopCap)
            {
                int centre = verts.Count;
                verts.Add(new Vector3(0f, topRadius * 0.02f, 0f));
                uvs.Add(Vector2.zero);
                for (int s = 0; s < segments; s++)
                    tris.AddRange(new[] { centre, s + 1, s });
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveMesh(mesh);
        }

        /// <summary>How far the rock face has pulled in, as a fraction of the top radius, at a depth below the top.</summary>
        internal static float RockFaceFactor(float depthBelowTop, float depth)
        {
            float t = Mathf.Pow(Mathf.Clamp01(depthBelowTop / depth), 1f / DepthCurve);
            return Mathf.Pow(1f - t, TaperPower);
        }

        static Mesh SaveMesh(Mesh mesh)
        {
            EnsureFolder(MeshFolder);
            string path = $"{MeshFolder}/{mesh.name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                // Overwrite in place so scene references stay valid.
                existing.Clear();
                existing.SetVertices(mesh.vertices);
                existing.SetTriangles(mesh.triangles, 0);
                existing.SetUVs(0, mesh.uv);
                existing.RecalculateNormals();
                existing.RecalculateBounds();
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        internal static Material Mat(string name, Color colour, bool doubleSided = false, Color? emission = null)
        {
            EnsureFolder(MaterialFolder);
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colour);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
            if (doubleSided && mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // safety net for the generated rock
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        internal static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat, Vector3 worldPos, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        internal static GameObject Box(string name, Transform parent, Vector3 worldPos, Quaternion rot, Vector3 size, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, rot);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        internal static GameObject Cylinder(string name, Transform parent, Vector3 worldPos, float radius, float height, Material mat, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos + Vector3.up * (height * 0.5f);
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f); // cylinder primitive is 2 units tall
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
