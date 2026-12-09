using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Real-life dressing for the main waterfall, from the downloaded "Cliff-Waterfall" scene
    /// (Assets/Environment/CliffWaterfall):
    /// - the falling water uses the pack's waterfall texture (a copy of M_FX_Waterfall, so the scroll and
    ///   blending made by the waterfall builder stay; only the streak texture changes)
    /// - the pack's nine natural rocks become wet boulders round the plunge pool at the foot of the falls,
    ///   set into the shoreline, with colliders
    /// The pack's 659k-vertex cliff, banana trees and painted backdrops are not used (too heavy, wrong climate).
    /// Runs in step 6. Safe to run again.
    /// </summary>
    public static class WaterfallDressing
    {
        const string Dir = "Assets/Environment/CliffWaterfall/";

        public static string Build()
        {
            var fbx = Dir + "CliffWaterfall.fbx";
            var water = GameObject.Find("Waterfall_Water");
            var root = GameObject.Find("Waterfall_And_Descent");
            // The splash cloud came after step 4 had been run: add (or refresh) it here too.
            var fxRoot = root != null ? root.transform.Find("Waterfall_FX") : null;
            if (fxRoot != null) WaterfallFx.BuildSplashCloud(fxRoot);
            if (water == null || root == null || AssetDatabase.LoadAssetAtPath<GameObject>(fbx) == null) return "WaterfallDressing: skipped (waterfall or pack missing)";

            // 1. Water texture.
            var r = water.GetComponent<Renderer>();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Textures/Waterfall.png");
            if (r != null && tex != null)
            {
                var src = r.sharedMaterial;
                const string path = "Assets/World/FX/M_FX_WaterfallReal.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(src != null && src.name != "M_FX_WaterfallReal" ? src : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
                    AssetDatabase.CreateAsset(mat, path);
                }
                else if (src != null && src != mat) mat.CopyPropertiesFromMaterial(src);
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", new Color(0.92f, 0.96f, 1f, 0.92f));
                EditorUtility.SetDirty(mat);
                r.sharedMaterial = mat;
            }

            // 2. Boulders round the plunge pool.
            var old = root.transform.Find("Waterfall_Boulders");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var group = new GameObject("Waterfall_Boulders").transform;
            group.SetParent(root.transform, true);

            var meshes = new List<Mesh>();
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(fbx))
                if (a is Mesh m && m.name.StartsWith("Rock")) meshes.Add(m);
            if (meshes.Count == 0) return "WaterfallDressing: water textured; no rock meshes in the pack";
            var rock = Mat("M_WaterfallRock", Dir + "Textures/Rocks.jpg", new Color(0.75f, 0.73f, 0.7f), 0.25f);
            var wet = Mat("M_WaterfallRockWet", Dir + "Textures/Water Ground.jpg", new Color(0.62f, 0.62f, 0.6f), 0.55f);

            var terrain = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            var wb = water.GetComponent<Renderer>().bounds;
            float surface = WorldLayout.LowerLakeWaterY - 1f;
            var lakeObj = GameObject.Find("Water_GreatLake");
            if (lakeObj != null) surface = lakeObj.GetComponent<Renderer>().bounds.max.y;
            var foot = new Vector3(wb.max.x, surface, wb.center.z);   // the falls hit the pool on the side away from the cliff
            var placed = new List<Vector3>();
            var rng = new System.Random(17);
            int n = 0;
            for (int ring = 0; ring < 3 && n < 16; ring++)
                for (int k = 0; k < 28 && n < 16; k++)
                {
                    float ang = k / 28f * Mathf.PI * 2f + ring * 0.4f;
                    float rad = 6f + ring * 4f + (float)rng.NextDouble() * 2f;
                    var p = foot + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rad;
                    if (terrain == null) break;
                    float g = terrain.SampleHeight(p) + terrain.transform.position.y;
                    if (g < surface - 1.2f || g > surface + 1.5f) continue;          // only the shoreline
                    bool tooClose = false;
                    foreach (var q in placed) if ((q - p).sqrMagnitude < 9f) { tooClose = true; break; }
                    if (tooClose) continue;
                    var mesh = meshes[n % meshes.Count];
                    float scale = 1.6f + (float)rng.NextDouble() * 1.8f;
                    var go = new GameObject($"Boulder_{n:00}");
                    go.transform.SetParent(group, false);
                    go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    go.transform.localScale = Vector3.one * scale;
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = g < surface + 0.4f ? wet : rock;
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                    // Sit it into the ground: bottom a third of its height under the surface it stands on.
                    float h = mesh.bounds.size.y * scale;
                    float below = mesh.bounds.min.y * scale;
                    go.transform.position = new Vector3(p.x, Mathf.Max(g, surface - 0.4f) - below - h * 0.33f, p.z);
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                    placed.Add(p);
                    n++;
                }
            return $"WaterfallDressing: real water texture, {n} boulders round the plunge pool";
        }

        static Material Mat(string name, string texPath, Color tint, float smooth)
        {
            var m = WorldAssets.Get(name, tint, smooth);
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (t != null) m.SetTexture("_BaseMap", t);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
