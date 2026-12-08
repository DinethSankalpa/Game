using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Refits the Great Lake / moat water surface to the terrain as it is now. The water mesh was made from
    /// the generated terrain, so after hand sculpting (e.g. lowering the banks of the plunge pool under the
    /// waterfall) some low ground ended up below the water level with no water over it: a dry, stair-stepped
    /// "gap" in the lake. This keeps the original water cells and spreads into every connected 2 m cell
    /// whose ground is below the surface. The mesh asset is rewritten in place (same file, same references),
    /// so the scene and WaterVolume (swimming) pick it up. Runs in step 6 and from the menu; safe to repeat.
    /// </summary>
    public static class WaterRefit
    {
        [MenuItem("Subject 22/Refit Lake Water To Terrain", false, 160)]
        public static void MenuRefit()
        {
            Debug.Log(Refit());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        public static string Refit()
        {
            var water = GameObject.Find("Water_GreatLake");
            var terrainGo = GameObject.Find("Terrain_Island01");
            if (water == null || terrainGo == null) return "WaterRefit: lake or terrain missing";
            var mf = water.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null || !AssetDatabase.Contains(mesh)) return "WaterRefit: lake mesh isn't an asset";
            var t = terrainGo.GetComponent<Terrain>();

            const float step = 2f;
            const float x0 = -5f, x1 = 280f, z0 = -40f, z1 = 225f;
            int nx = Mathf.CeilToInt((x1 - x0) / step), nz = Mathf.CeilToInt((z1 - z0) / step);
            float localY = mesh.vertexCount > 0 ? mesh.vertices[0].y : WorldLayout.GreatLakeWaterY;
            float surface = water.transform.TransformPoint(new Vector3(0f, localY, 0f)).y;   // the visible water height
            var c = WorldLayout.MountainCenter;

            float G(float x, float z) => t.SampleHeight(new Vector3(x, 0f, z)) + t.transform.position.y;
            bool InsideRock(float cx, float cz)
            {
                float md = Vector2.Distance(new Vector2(cx, cz), new Vector2(c.x, c.z));
                return md < Island01Builder.MountainShoreRadius(Mathf.Atan2(cz - c.z, cx - c.x) * Mathf.Rad2Deg) - 8f;
            }
            bool Low(int ix, int iz)
            {
                float ax = x0 + ix * step, az = z0 + iz * step;
                float lo = Mathf.Min(Mathf.Min(G(ax, az), G(ax + step, az)), Mathf.Min(G(ax, az + step), G(ax + step, az + step)));
                lo = Mathf.Min(lo, G(ax + step * 0.5f, az + step * 0.5f));
                return lo < surface - 0.02f;
            }

            // Seed: the cells the generator chose (same rule as Island01Builder.BuildLakeAndMoatWater).
            var on = new bool[nx, nz];
            var queue = new Queue<Vector2Int>();
            int seeded = 0, added = 0;
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    float cx = x0 + (ix + 0.5f) * step, cz = z0 + (iz + 0.5f) * step;
                    if (Island01Builder.WaterMask(cx, cz) < 0.02f) continue;
                    if (WorldLayout.IslandEdgeDistance(cx, cz) < 4f || InsideRock(cx, cz)) continue;
                    on[ix, iz] = true; seeded++;
                    queue.Enqueue(new Vector2Int(ix, iz));
                }
            // Spread into connected ground that is below the water surface.
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var d in dirs)
                {
                    int ix = p.x + d.x, iz = p.y + d.y;
                    if (ix < 0 || iz < 0 || ix >= nx || iz >= nz || on[ix, iz]) continue;
                    float cx = x0 + (ix + 0.5f) * step, cz = z0 + (iz + 0.5f) * step;
                    if (WorldLayout.IslandEdgeDistance(cx, cz) < 2f || InsideRock(cx, cz) || !Low(ix, iz)) continue;
                    on[ix, iz] = true; added++;
                    queue.Enqueue(new Vector2Int(ix, iz));
                }
            }

            var verts = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            var index = new Dictionary<int, int>();
            int V(int ix, int iz)
            {
                int key = iz * (nx + 1) + ix;
                if (!index.TryGetValue(key, out int v))
                {
                    v = verts.Count;
                    var w = new Vector3(x0 + ix * step, localY, z0 + iz * step);
                    verts.Add(w);
                    uv.Add(new Vector2(w.x / 20f, w.z / 20f));
                    index[key] = v;
                }
                return v;
            }
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    if (!on[ix, iz]) continue;
                    int a = V(ix, iz), b = V(ix + 1, iz), d = V(ix, iz + 1), e = V(ix + 1, iz + 1);
                    tris.Add(a); tris.Add(d); tris.Add(b);
                    tris.Add(b); tris.Add(d); tris.Add(e);
                }

            // Rewrite the existing asset so every reference (scene, WaterVolume) stays valid.
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssets();
            // WaterVolume reads its footprint when enabled: refresh it.
            var wv = water.GetComponent<WaterVolume>();
            if (wv != null) { wv.enabled = false; wv.enabled = true; }
            return $"WaterRefit: {seeded} generated cells + {added} cells of lowered ground now under water (surface {surface:0.00} m)";
        }
    }
}
