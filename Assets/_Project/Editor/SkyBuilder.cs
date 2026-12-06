using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

using Subject22.World;
namespace Subject22.EditorTools
{
    /// <summary>
    /// Sky, clouds and the far view:
    ///  - procedural skybox whose "ground" is cloud-white, so there is no brown band under the horizon
    ///  - light exponential haze, so far things fade instead of vanishing
    ///  - the cloud sea: a textured floor at y -90 plus billowing cloud banks round the islands
    ///  - drifting cumulus at 350-650 m
    ///  - a ring of snow-capped peaks rising out of the cloud sea 2-4.5 km away (no colliders)
    /// Everything is generated (no extra packs). The sky packs in My Assets (FastSky, True Clouds,
    /// TENKOKU) can replace this later: delete SKY_AND_CLOUDS and skip this step.
    /// </summary>
    public static class SkyBuilder
    {
        private const string Folder = "Assets/_Project/Islands/Sky";
        public static readonly Color CloudWhite = new Color(0.86f, 0.88f, 0.91f);
        public static readonly Color Haze = new Color(0.74f, 0.79f, 0.85f);

        [MenuItem("Subject 22/Rebuild Atmosphere")]
        public static void BuildFromMenu()
        {
            var root = GameObject.Find("Island1_Blockout");
            if (!root) throw new System.InvalidOperationException("Open Team_Blockout first.");
            var atmosphere = GameObject.Find("Atmosphere") ?? new GameObject("Atmosphere");
            Build(atmosphere.transform);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        }
        public static void Build(Transform atmosphere)
        {
            WorldAssets.EnsureFolder(Folder);
            var old = atmosphere.Find("SKY_AND_CLOUDS");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var root = new GameObject("SKY_AND_CLOUDS").transform;
            root.SetParent(atmosphere, false);

            Skybox();
            CloudSeaFloor(root);
            CloudBanks(root);
            Cumulus(root);
            DistantMountains(root);
        }

        // ------------------------------------------------------------------

        private static void Skybox()
        {
            string path = Folder + "/M_Sky_Subject22.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Skybox/Procedural")) { name = "M_Sky_Subject22" };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_SunDisk", 2f);
            mat.SetFloat("_SunSize", 0.035f);
            mat.SetFloat("_SunSizeConvergence", 6f);
            mat.SetFloat("_AtmosphereThickness", 0.85f);
            mat.SetColor("_SkyTint", new Color(0.46f, 0.55f, 0.68f));
            mat.SetColor("_GroundColor", CloudWhite);   // below the horizon = more cloud
            mat.SetFloat("_Exposure", 1.15f);
            EditorUtility.SetDirty(mat);
            RenderSettings.skybox = mat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.00045f;     // ~50 % at 1.5 km: far peaks read as hazy, not gone
            RenderSettings.fogColor = Haze;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
            DynamicGI.UpdateEnvironment();
        }

        private static void CloudSeaFloor(Transform root)
        {
            var tex = CloudTexture("T_CloudSea", 512, tileable: true, contrast: 0.55f, soft: false);
            var mat = WorldAssets.Get("M_CloudSeaFloor", Color.white, 0f);
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", new Vector2(60f, 60f));
            mat.SetColor("_BaseColor", CloudWhite);
            mat.SetColor("_EmissionColor", CloudWhite * 0.35f);
            mat.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat);

            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);   // 10 x 10 m
            go.name = "CloudSea_Floor";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, (-90f), 150f);
            go.transform.localScale = new Vector3(2400f, 1f, 2400f);     // 24 km: past the far clip haze
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<CloudScroll>().speed = new Vector2(0.0006f, 0.00025f);
        }

        /// <summary>Big soft puffs hugging the cloud sea round and under the islands (gives it volume).</summary>
        private static void CloudBanks(Transform root)
        {
            var ps = NewSystem(root, "CloudSea_Banks", new Vector3(0f, (-90f) + 18f, 150f));
            var m = ps.main;
            m.loop = true; m.prewarm = true;
            m.duration = 700f;   // prewarm = one full cycle: start the game with the banks already there
            m.startLifetime = new ParticleSystem.MinMaxCurve(400f, 700f);
            m.startSpeed = 0f;
            m.startSize3D = true;
            m.startSizeX = new ParticleSystem.MinMaxCurve(140f, 340f);
            m.startSizeY = new ParticleSystem.MinMaxCurve(60f, 140f);
            m.startSizeZ = 1f;
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);   // keep flat bottoms level
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.75f), new Color(0.9f, 0.92f, 0.95f, 0.55f));
            m.maxParticles = 420;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 420f / 550f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(2600f, 40f, 2200f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.6f, 1.4f); vel.y = new ParticleSystem.MinMaxCurve(0f,0f); vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(0.12f, 0.85f);
            
            Renderer(ps, CloudMaterial());
        }

        private static void Cumulus(Transform root)
        {
            var ps = NewSystem(root, "Sky_Cumulus", new Vector3(0f, 500f, 150f));
            var m = ps.main;
            m.loop = true; m.prewarm = true;
            m.duration = 1400f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(900f, 1400f);
            m.startSpeed = 0f;
            // Wide, flat-bottomed cumulus rather than round balls.
            m.startSize3D = true;
            m.startSizeX = new ParticleSystem.MinMaxCurve(260f, 620f);
            m.startSizeY = new ParticleSystem.MinMaxCurve(110f, 240f);
            m.startSizeZ = 1f;
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);   // keep flat bottoms level
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.85f), new Color(0.88f, 0.9f, 0.94f, 0.6f));
            m.maxParticles = 180;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 180f / 1150f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(7000f, 260f, 7000f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(2f, 3.5f); vel.y = new ParticleSystem.MinMaxCurve(0f,0f); vel.z = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(0.1f, 0.88f);
            Renderer(ps, CloudMaterial());
        }

        private static void Cirrus(Transform root)
        {
            var tex = CloudTexture("T_Cirrus", 512, tileable: true, contrast: 0.9f, soft: true, stretch: 3.5f);
            var mat = ParticleMaterial("M_Cirrus", tex, false);
            mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.4f));
            mat.SetTextureScale("_BaseMap", new Vector2(30f, 30f));
            mat.DisableKeyword("_SOFTPARTICLES_ON"); mat.SetFloat("_SoftParticlesEnabled", 0f);
            mat.DisableKeyword("_FADING_ON"); mat.SetFloat("_CameraFadingEnabled", 0f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = "Sky_Cirrus";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 1400f, 150f);
            go.transform.rotation = Quaternion.Euler(180f, 0f, 0f);   // face down
            go.transform.localScale = new Vector3(8000f, 1f, 8000f);   // 80 km: the edge sits in the horizon haze
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<CloudScroll>().speed = new Vector2(0.0012f, 0.0004f);
        }

        // ------------------------------------------------------------------
        // Distant peaks
        // ------------------------------------------------------------------

        private static void DistantMountains(Transform root)
        {
            var group = new GameObject("Distant_Mountains").transform;
            group.SetParent(root, false);
            var rock = WorldAssets.Get("M_DistantRock", new Color(0.46f, 0.44f, 0.43f), 0.05f);
            var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Islands/Materials/Island_Rock.mat");
            if (src && src.HasProperty("_BaseMap")) rock.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));
            if (src && src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap") != null) { rock.SetTexture("_BumpMap", src.GetTexture("_BumpMap")); rock.EnableKeyword("_NORMALMAP"); }
            var snow = WorldAssets.Get("M_DistantSnow", new Color(0.93f, 0.95f, 0.98f), 0.35f);
            EditorUtility.SetDirty(rock);

            var rng = new System.Random(808);
            var centre = Vector3.zero;
            int count = 16;
            for (int i = 0; i < count; i++)
            {
                float az = (i + (float)rng.NextDouble() * 0.6f) / count * Mathf.PI * 2f;
                float dist = 2100f + (float)rng.NextDouble() * 2400f;
                float radius = 650f + (float)rng.NextDouble() * 900f;
                float peak = 180f + (float)rng.NextDouble() * 520f;      // world Y of the summit
                var mesh = PeakMesh(i, radius, peak - (-90f) + 160f, i * 13.7f);
                var go = new GameObject($"Peak_{i:00}");
                go.transform.SetParent(group, false);
                go.transform.position = new Vector3(centre.x + Mathf.Cos(az) * dist, (-90f) - 160f, centre.z + Mathf.Sin(az) * dist);
                go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = new[] { rock, snow };
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        /// <summary>Ridged peak, base hidden in the cloud sea. Submesh 0 rock, 1 snow above a ragged snowline.</summary>
        private static Mesh PeakMesh(int id, float radius, float height, float seed)
        {
            string path = $"{Folder}/Peak_{id:00}.asset";
            const int rings = 48, segs = 120;
            var v = new List<Vector3>(); var uv = new List<Vector2>();
            v.Add(Vector3.zero); uv.Add(Vector2.zero);
            float[,] hs = new float[rings + 1, segs];
            // Off-centre summit and a main ridge, so peaks aren't cones.
            float sx = ((Mathf.PerlinNoise(seed, 1f) - 0.5f) * 0.5f), sz = ((Mathf.PerlinNoise(1f, seed) - 0.5f) * 0.5f);
            for (int r = 0; r <= rings; r++)
                for (int s = 0; s < segs; s++)
                {
                    float a = s / (float)segs * Mathf.PI * 2f;
                    float rr = r / (float)rings;
                    float x = Mathf.Cos(a) * rr, z = Mathf.Sin(a) * rr;
                    float d = Mathf.Sqrt((x - sx) * (x - sx) + (z - sz) * (z - sz));
                    float baseH = Mathf.Pow(Mathf.Clamp01(1f - d / 1.2f), 1.6f);
                    float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 3f + seed, z * 3f + seed * 0.5f) * 2f - 1f);
                    float ridge2 = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 7f + seed * 2f, z * 7f) * 2f - 1f);
                    // Radial ridges (spurs running down from the summit) and gullies between them.
                    float spur = 1f - Mathf.Abs(Mathf.PerlinNoise(Mathf.Cos(a) * 4f + seed, Mathf.Sin(a) * 4f + rr * 1.5f) * 2f - 1f);
                    float h = height * (baseH * (0.5f + 0.3f * ridge + 0.2f * spur) + 0.09f * ridge2 * Mathf.Sqrt(baseH));
                    if (r == rings) h = 0f;
                    hs[r, s] = h;
                }
            v.Clear(); uv.Clear();
            v.Add(new Vector3(0f, hs[0, 0], 0f)); uv.Add(new Vector2(0f, 0f));
            for (int r = 1; r <= rings; r++)
                for (int s = 0; s < segs; s++)
                {
                    float a = s / (float)segs * Mathf.PI * 2f;
                    float rr = r / (float)rings * radius;
                    var p = new Vector3(Mathf.Cos(a) * rr, hs[r, s], Mathf.Sin(a) * rr);
                    v.Add(p); uv.Add(new Vector2((p.x + p.y * 0.3f) / 60f, (p.z + p.y * 0.3f) / 60f));
                }
            var rockTris = new List<int>(); var snowTris = new List<int>();
            float snowLine = height * 0.68f;
            void Tri(int a, int b, int c)
            {
                float y = (v[a].y + v[b].y + v[c].y) / 3f;
                Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]).normalized;
                float jitter = (Mathf.PerlinNoise(v[a].x * 0.01f + seed, v[a].z * 0.01f) - 0.5f) * height * 0.18f;
                // Snow above the line, and only where it isn't too steep to hold.
                var list = (y > snowLine + jitter && Mathf.Abs(n.y) > 0.45f) ? snowTris : rockTris;
                list.Add(a); list.Add(b); list.Add(c);
            }
            for (int s = 0; s < segs; s++) Tri(0, 1 + (s + 1) % segs, 1 + s);
            for (int r = 1; r < rings; r++)
            {
                int a0 = 1 + (r - 1) * segs, b0 = 1 + r * segs;
                for (int s = 0; s < segs; s++)
                {
                    int s1 = (s + 1) % segs;
                    Tri(a0 + s, a0 + s1, b0 + s);
                    Tri(a0 + s1, b0 + s1, b0 + s);
                }
            }
            var mesh = new Mesh { name = $"Peak_{id:00}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(rockTris, 0); mesh.SetTriangles(snowTris, 1);
            mesh.RecalculateNormals();
            // Upward-facing check (flip winding if the summit normal points down).
            if (mesh.normals[0].y < 0f)
            {
                for (int i = 0; i < rockTris.Count; i += 3) (rockTris[i + 1], rockTris[i + 2]) = (rockTris[i + 2], rockTris[i + 1]);
                for (int i = 0; i < snowTris.Count; i += 3) (snowTris[i + 1], snowTris[i + 2]) = (snowTris[i + 2], snowTris[i + 1]);
                mesh.SetTriangles(rockTris, 0); mesh.SetTriangles(snowTris, 1);
                mesh.RecalculateNormals();
            }
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private static ParticleSystem NewSystem(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        private static void Renderer(ParticleSystem ps, Material mat)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.maxParticleSize = 50f;             // allow screen-filling puffs
            r.sortMode = ParticleSystemSortMode.Distance;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        private static ParticleSystem.MinMaxGradient Fade(float inT, float outT)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inT), new GradientAlphaKey(1f, outT), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        private static Material CloudMaterial()
        {
            var mat = ParticleMaterial("M_CloudPuff", CloudTexture("T_CloudPuff", 256, tileable: false, contrast: 0.7f, soft: true), false);
            // Fade puffs near the camera (flying through a cloud bank) and where they cut the terrain.
            mat.SetFloat("_CameraNearFadeDistance", 8f);
            mat.SetFloat("_CameraFarFadeDistance", 60f);
            mat.SetVector("_CameraFadeParams", new Vector4(8f, 1f / 52f, 0f, 0f));
            mat.SetFloat("_SoftParticlesFarFadeDistance", 25f);
            mat.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / 25f, 0f, 0f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Generated cloud texture: fbm billows. Tileable for planes, radial puff otherwise.</summary>
        private static Texture2D CloudTexture(string name, int size, bool tileable, float contrast, bool soft, float stretch = 1f)
        {
            string path = $"{Folder}/{name}.png";
            if (!File.Exists(path))
            {
                var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = x / (float)size, v = y / (float)size;
                        float n = tileable ? TileFbm(u, v, stretch) : Fbm(u * 5f, v * 5f, 5);
                        float a;
                        if (tileable)
                        {
                            a = Mathf.Clamp01((n - (1f - contrast) * 0.5f) / contrast);
                            if (!soft) a = 1f;   // opaque floor: brightness only
                        }
                        else
                        {
                            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                            float edge = Mathf.Clamp01(1f - d);
                            a = Mathf.Clamp01(Mathf.Pow(edge, 0.9f) * (0.55f + n * 0.9f) - 0.12f);
                            a = Mathf.Pow(a, 1.2f);
                        }
                        float shade = soft ? 0.82f + 0.18f * n : 0.7f + 0.3f * n;
                        t.SetPixel(x, y, new Color(shade, shade, Mathf.Min(1f, shade * 1.02f), a));
                    }
                t.Apply();
                File.WriteAllBytes(path, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.alphaIsTransparency = true;
                imp.wrapMode = tileable ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Seamless fbm: blend of four shifted copies.</summary>
        private static float TileFbm(float u, float v, float stretch)
        {
            const float f = 6f;
            float N(float x, float y) => Fbm(x * f, y * f / stretch, 5);
            return N(u, v) * (1 - u) * (1 - v) + N(u - 1, v) * u * (1 - v) + N(u, v - 1) * (1 - u) * v + N(u - 1, v - 1) * u * v;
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

        public static Material ParticleMaterial(string name, Texture2D tex, bool additive)
        {
            WorldAssets.EnsureFolder(Folder);
            string path = $"{Folder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            mat.SetInt("_ZWrite", 0);
            // Soft particles: fade where the fog cards meet the ground (needs the depth texture, harmless without).
            mat.SetFloat("_SoftParticlesEnabled", 1f);
            mat.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / 0.6f, 0f, 0f));
            mat.SetFloat("_SoftParticlesNearFadeDistance", 0f);
            mat.SetFloat("_SoftParticlesFarFadeDistance", 0.6f);
            mat.EnableKeyword("_SOFTPARTICLES_ON");
            // Fade cards out as the camera gets close, so walking into the fog never shows a hard edge.
            mat.SetFloat("_CameraFadingEnabled", 1f);
            mat.SetFloat("_CameraNearFadeDistance", 0.4f);
            mat.SetFloat("_CameraFarFadeDistance", 2.2f);
            mat.SetVector("_CameraFadeParams", new Vector4(0.4f, 1f / (2.2f - 0.4f), 0f, 0f));
            mat.EnableKeyword("_FADING_ON");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

    }
}
