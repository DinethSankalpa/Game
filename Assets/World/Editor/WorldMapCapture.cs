using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Subject22.World
{
    /// <summary>
    /// The world map picture (TODO M1): a one-time top-down orthographic render of islands 1 and 2, saved as
    /// Assets/World/Map/WorldMap.png. North (+Z) is up. Particles (clouds, FX) and fog are turned off while it renders.
    /// Run by step 8; also on its own from Subject 22 > Tools > Capture World Map.
    /// </summary>
    public static class WorldMapCapture
    {
        public const string TexturePath = "Assets/World/Map/WorldMap.png";
        const int Resolution = 2048;

        [MenuItem("Subject 22/Tools/Capture World Map", false, 40)]
        static void MenuCapture()
        {
            if (!WorldBootstrapper.NotPlaying()) return;
            var report = new List<string>();
            var tex = Capture(out var min, out var size, report);
            var map = Object.FindAnyObjectByType<Subject22.UI.WorldMap>();
            if (tex != null && map != null)
            {
                map.Configure(tex, min, size);
                EditorUtility.SetDirty(map);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(map.gameObject.scene);
            }
            Debug.Log(string.Join("\n", report));
        }

        /// <summary>The square of the world the map covers: islands 1 and 2, with a margin.</summary>
        public static bool MapBounds(out Vector2 min, out float size, out float topY)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var name in new[] { "Terrain_Island01", "Terrain_Island02" })
            {
                var go = GameObject.Find(name);
                var t = go != null ? go.GetComponent<Terrain>() : null;
                if (t == null) continue;
                var tb = new Bounds(t.transform.position + t.terrainData.size * 0.5f, t.terrainData.size);
                if (!any) { b = tb; any = true; } else b.Encapsulate(tb);
            }
            if (!any)
            {
                b = new Bounds(new Vector3(100f, 60f, 0f), new Vector3(820f, 140f, 820f));
            }
            size = Mathf.Max(b.size.x, b.size.z) * 1.04f;
            min = new Vector2(b.center.x - size * 0.5f, b.center.z - size * 0.5f);
            topY = b.max.y;
            return any;
        }

        public static Texture2D Capture(out Vector2 min, out float size, List<string> report)
        {
            if (!MapBounds(out min, out size, out float topY)) report.Add("map: island terrains not found, used the default square");

            var particles = new List<ParticleSystemRenderer>();
            foreach (var r in Object.FindObjectsByType<ParticleSystemRenderer>(FindObjectsInactive.Exclude))
                if (r.enabled) { particles.Add(r); r.enabled = false; }
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            // From this far up everything is tiny on screen: LOD groups would cull the trees and props, and the
            // terrain would draw its blurry distant base map. Ask for full detail while the picture is taken.
            float lodBias = QualitySettings.lodBias;
            int maxLod = QualitySettings.maximumLODLevel;
            QualitySettings.lodBias = 1000f;
            QualitySettings.maximumLODLevel = 0;
            var terrainSettings = new List<(Terrain t, float basemap, float trees, float billboard, float error)>();
            foreach (var t in Terrain.activeTerrains)
            {
                terrainSettings.Add((t, t.basemapDistance, t.treeDistance, t.treeBillboardDistance, t.heightmapPixelError));
                t.basemapDistance = 20000f;
                t.treeDistance = 20000f;
                t.treeBillboardDistance = 20000f;
                t.heightmapPixelError = 1f;
            }

            var camGo = new GameObject("WorldMap_CaptureCamera") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(Resolution, Resolution, 24, RenderTextureFormat.ARGB32);
            Texture2D shot = null;
            try
            {
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = size * 0.5f;
                cam.aspect = 1f;
                cam.transform.position = new Vector3(min.x + size * 0.5f, topY + 150f, min.y + size * 0.5f);
                cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // looking down, +Z at the top of the picture
                cam.nearClipPlane = 1f;
                cam.farClipPlane = topY + 600f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.62f, 0.68f, 0.74f);   // the cloud sea round the islands
                cam.allowHDR = false;
                cam.allowMSAA = false;
                cam.targetTexture = rt;

                var request = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                else cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                shot = new Texture2D(Resolution, Resolution, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(0, 0, Resolution, Resolution), 0, 0);
                shot.Apply(false);
                RenderTexture.active = prev;
                cam.targetTexture = null;
            }
            finally
            {
                Object.DestroyImmediate(camGo);
                rt.Release();
                Object.DestroyImmediate(rt);
                RenderSettings.fog = fog;
                QualitySettings.lodBias = lodBias;
                QualitySettings.maximumLODLevel = maxLod;
                foreach (var s in terrainSettings)
                {
                    if (s.t == null) continue;
                    s.t.basemapDistance = s.basemap;
                    s.t.treeDistance = s.trees;
                    s.t.treeBillboardDistance = s.billboard;
                    s.t.heightmapPixelError = s.error;
                }
                foreach (var r in particles) if (r != null) r.enabled = true;
            }

            // A blank picture means the render didn't happen (wrong pipeline state): say so rather than save it.
            var px = shot.GetPixels32();
            long sum = 0, sumSq = 0;
            for (int i = 0; i < px.Length; i += 97) { int l = (px[i].r + px[i].g + px[i].b) / 3; sum += l; sumSq += l * l; }
            int n = (px.Length + 96) / 97;
            float mean = sum / (float)n, spread = Mathf.Sqrt(Mathf.Max(0f, sumSq / (float)n - mean * mean));

            Directory.CreateDirectory(Path.GetDirectoryName(TexturePath));
            File.WriteAllBytes(TexturePath, shot.EncodeToPNG());
            Object.DestroyImmediate(shot);
            AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter imp)
            {
                imp.textureType = TextureImporterType.Default;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.maxTextureSize = Resolution;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            report.Add($"map: {size:0} m square from ({min.x:0}, {min.y:0}), saved {TexturePath}" +
                       (spread < 4f ? $" - WARNING: the picture is one flat colour (brightness {mean:0}); the render may have failed" : ""));
            return tex;
        }
    }
}
