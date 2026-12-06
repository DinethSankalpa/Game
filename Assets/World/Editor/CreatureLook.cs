using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// The "mutated" look shared by every creature:
    ///  - a desaturated copy of its colour texture with blood painted round the mouth
    ///    (found from the mesh: the front-bottom of the head, painted in UV space)
    ///  - a thin pink ground fog that hangs round its legs
    ///  - faint glowing pink motes drifting up off it, and a weak pink light
    /// Generated textures are saved next to the source as *_Mutated.png and
    /// reused; delete one to regenerate it.
    /// </summary>
    public static class CreatureLook
    {
        public const string FxFolder = "Assets/World/FX";
        private static readonly Color MutationPink = new Color(1f, 0.42f, 0.72f);

        // ------------------------------------------------------------------
        // Texture: desaturate + blood
        // ------------------------------------------------------------------

        /// <summary>
        /// Returns the mutated texture for `srcPath`, painting blood round the mouth of
        /// `upright` (an instance facing +Z, standing on +Y, at any scale).
        /// </summary>
        public static Texture2D MutatedTexture(string srcPath, GameObject upright, System.Func<Renderer, bool> usesTexture,
            float desaturate, float lift, int seed, bool force = false)
        {
            string outPath = Path.ChangeExtension(srcPath, null) + "_Mutated.png";
            if (!force && File.Exists(outPath)) return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
            if (!File.Exists(srcPath)) return null;

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(srcPath));
            int w = tex.width, h = tex.height;
            var px = tex.GetPixels32();

            // Desaturate and lift toward pale (a sickly, washed-out animal).
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                Color g = new Color(l, l, l, c.a);
                c = Color.Lerp(c, g, desaturate);
                c = Color.Lerp(c, new Color(0.93f, 0.92f, 0.9f, c.a), lift * (0.35f + 0.65f * l));
                c.a = px[i].a / 255f;
                px[i] = c;
            }

            if (upright != null) PaintMouthBlood(px, w, h, upright, usesTexture, seed);

            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        private struct V { public Vector3 p; public Vector2 uv; }

        private static void PaintMouthBlood(Color32[] px, int w, int h, GameObject upright, System.Func<Renderer, bool> usesTexture, int seed)
        {
            // Gather every triangle (world space + uv) of the renderers that use this texture.
            var tris = new List<(V a, V b, V c)>();
            var all = new List<Vector3>();
            foreach (var r in upright.GetComponentsInChildren<Renderer>())
            {
                if (!usesTexture(r)) continue;
                Mesh mesh; Matrix4x4 m;
                if (r is SkinnedMeshRenderer sk)
                {
                    mesh = new Mesh();
                    sk.BakeMesh(mesh, true);
                    m = sk.transform.localToWorldMatrix;
                }
                else
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    mesh = mf.sharedMesh; m = r.transform.localToWorldMatrix;
                }
                var vs = mesh.vertices; var uv = mesh.uv; var ti = mesh.triangles;
                if (uv == null || uv.Length != vs.Length) continue;
                var wp = new Vector3[vs.Length];
                for (int i = 0; i < vs.Length; i++) { wp[i] = m.MultiplyPoint3x4(vs[i]); all.Add(wp[i]); }
                for (int i = 0; i < ti.Length; i += 3)
                    tris.Add((new V { p = wp[ti[i]], uv = uv[ti[i]] }, new V { p = wp[ti[i + 1]], uv = uv[ti[i + 1]] }, new V { p = wp[ti[i + 2]], uv = uv[ti[i + 2]] }));
            }
            if (all.Count == 0) return;

            var b = new Bounds(all[0], Vector3.zero);
            foreach (var p in all) b.Encapsulate(p);
            float len = b.size.z, zMax = b.max.z;
            // Height range of the head (the front 12 % of the body).
            float hy0 = float.MaxValue, hy1 = float.MinValue;
            foreach (var p in all) if (p.z > zMax - 0.12f * len) { hy0 = Mathf.Min(hy0, p.y); hy1 = Mathf.Max(hy1, p.y); }
            float hh = Mathf.Max(0.001f, hy1 - hy0);

            float Weight(Vector3 p)
            {
                // Muzzle and jaw: the front of the head, lower 70 %; plus drips down the chin and throat.
                float front = WorldLayout.Smooth(zMax - 0.10f * len, zMax - 0.035f * len, p.z);
                float low = 1f - WorldLayout.Smooth(hy0 + 0.35f * hh, hy0 + 0.65f * hh, p.y);
                float throat = WorldLayout.Smooth(zMax - 0.22f * len, zMax - 0.10f * len, p.z) * (1f - WorldLayout.Smooth(hy0 + 0.05f * hh, hy0 + 0.3f * hh, p.y)) * 0.45f;
                return Mathf.Max(front * low, throat);
            }

            var blood = new Color(0.32f, 0.02f, 0.03f);
            var fresh = new Color(0.55f, 0.04f, 0.05f);
            foreach (var t in tris)
            {
                float wa = Weight(t.a.p), wb = Weight(t.b.p), wc = Weight(t.c.p);
                if (wa + wb + wc < 0.06f) continue;
                Raster(t.a.uv, t.b.uv, t.c.uv, w, h, (x, y, l0, l1, l2) =>
                {
                    float wgt = wa * l0 + wb * l1 + wc * l2;
                    float u = x / (float)w, v = y / (float)h;
                    // Splatter: patchy noise, darker where dried.
                    float n = Mathf.PerlinNoise(u * 55f + seed, v * 55f + seed * 0.37f) * 0.7f + Mathf.PerlinNoise(u * 180f + seed, v * 180f) * 0.3f;
                    // Splatter and streaks, not a solid mask: only the noise peaks get blood.
                    float streak = Mathf.PerlinNoise(u * 25f + seed, v * 140f);
                    n = n * 0.75f + streak * 0.25f;
                    float a = Mathf.Clamp01(wgt * 1.15f) * WorldLayout.Smooth(0.5f - 0.12f * wgt, 0.68f - 0.12f * wgt, n);
                    if (a <= 0.01f) return;
                    int i = y * w + x;
                    Color c = px[i];
                    var bc = Color.Lerp(blood, fresh, Mathf.PerlinNoise(u * 30f + 7f, v * 30f + seed));
                    float alpha = c.a;
                    c = Color.Lerp(c, bc * (0.6f + 0.4f * c.grayscale), a * 0.8f);
                    c.a = alpha;
                    px[i] = c;
                });
            }
        }

        private static void Raster(Vector2 a, Vector2 b, Vector2 c, int w, int h, System.Action<int, int, float, float, float> plot)
        {
            Vector2 A = new Vector2(Frac(a.x) * w, Frac(a.y) * h), B = new Vector2(Frac(b.x) * w, Frac(b.y) * h), C = new Vector2(Frac(c.x) * w, Frac(c.y) * h);
            // Skip triangles that wrapped across the UV seam.
            if ((A - B).sqrMagnitude > w * w * 0.25f || (A - C).sqrMagnitude > w * w * 0.25f) return;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(B.x, C.x))) - 1), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(A.x, Mathf.Max(B.x, C.x))) + 1);
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, Mathf.Min(B.y, C.y))) - 1), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(A.y, Mathf.Max(B.y, C.y))) + 1);
            float den = (B.y - C.y) * (A.x - C.x) + (C.x - B.x) * (A.y - C.y);
            if (Mathf.Abs(den) < 1e-6f) return;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float l0 = ((B.y - C.y) * (px - C.x) + (C.x - B.x) * (py - C.y)) / den;
                    float l1 = ((C.y - A.y) * (px - C.x) + (A.x - C.x) * (py - C.y)) / den;
                    float l2 = 1f - l0 - l1;
                    // Small margin so seams between UV islands get painted too.
                    if (l0 < -0.04f || l1 < -0.04f || l2 < -0.04f) continue;
                    plot(x, y, Mathf.Clamp01(l0), Mathf.Clamp01(l1), Mathf.Clamp01(l2));
                }
        }

        private static float Frac(float v) => v - Mathf.Floor(v);

        // ------------------------------------------------------------------
        // FX: pink ground fog, glowing motes, faint light
        // ------------------------------------------------------------------

        /// <summary>Adds (or replaces) the MutationFX child. `size` ~ the creature's body length in metres.</summary>
        public static void AttachFx(Transform creature, float size, float groundY)
        {
            var old = creature.Find("MutationFX");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var fx = new GameObject("MutationFX").transform;
            fx.SetParent(creature, false);
            // Keep the effect a world size, whatever the model's import scale.
            var ls = creature.lossyScale;
            fx.localScale = new Vector3(1f / Mathf.Max(0.0001f, ls.x), 1f / Mathf.Max(0.0001f, ls.y), 1f / Mathf.Max(0.0001f, ls.z));
            var b = PrefabDressing.Bounds(creature.gameObject);
            fx.position = new Vector3(b.center.x, groundY, b.center.z);
            fx.rotation = Quaternion.identity;

            // Low pink fog round the legs.
            var fog = NewSystem(fx, "PinkGroundFog", Vector3.up * 0.3f);
            var m = fog.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = true;
            m.duration = 10f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.15f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.45f * size, 0.9f * size);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new Color(MutationPink.r, MutationPink.g, MutationPink.b, 0.11f);
            m.maxParticles = 28;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = fog.emission; em.rateOverTime = 4f;
            var sh = fog.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.55f * size; sh.rotation = new Vector3(90f, 0f, 0f);
            var vel = fog.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0.03f); vel.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
            var col = fog.colorOverLifetime; col.enabled = true; col.color = Fade(0.25f, 0.7f);
            var sz = fog.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.15f));
            var rot = fog.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var fr = fog.GetComponent<ParticleSystemRenderer>();
            fr.sharedMaterial = ParticleMaterial("M_FX_PinkFog", FogTexture(), false);
            fr.renderMode = ParticleSystemRenderMode.Billboard;
            fr.maxParticleSize = 2f;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; fr.receiveShadows = false;

            // Glowing motes drifting up off the body.
            var motes = NewSystem(fx, "GlowMotes", Vector3.up * (b.size.y * 0.5f));
            m = motes.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = true;
            m.duration = 4.5f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.1f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(2.2f, 0.75f, 1.5f, 0.9f), new Color(1.6f, 0.4f, 1.2f, 0.6f));
            m.maxParticles = 40;
            m.gravityModifier = -0.015f;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            em = motes.emission; em.rateOverTime = 7f;
            sh = motes.shape; sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(b.size.x * 0.9f, b.size.y * 0.8f, b.size.z * 0.9f);
            var noise = motes.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.6f; noise.scrollSpeed = 0.3f;
            col = motes.colorOverLifetime; col.enabled = true; col.color = Fade(0.15f, 0.6f);
            var mr = motes.GetComponent<ParticleSystemRenderer>();
            mr.sharedMaterial = ParticleMaterial("M_FX_GlowMote", DotTexture(), true);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;

            // Very faint pink light so the fog and fur pick up the glow at night.
            var lg = new GameObject("MutationGlow");
            lg.transform.SetParent(fx, false);
            lg.transform.localPosition = Vector3.up * (b.size.y * 0.6f);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = MutationPink; l.range = 2.2f * size; l.intensity = 0.6f; l.shadows = LightShadows.None;
        }

        private static ParticleSystem NewSystem(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        private static ParticleSystem.MinMaxGradient Fade(float inT, float outT)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inT), new GradientAlphaKey(1f, outT), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        public static Material ParticleMaterial(string name, Texture2D tex, bool additive)
        {
            WorldAssets.EnsureFolder(FxFolder);
            string path = $"{FxFolder}/{name}.mat";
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

        // Generated FX textures (small, committed with the project).
        public static Texture2D DotTexture() => MakeTexture("T_FX_SoftDot", 64, (u, v) =>
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
            return new Color(1f, 1f, 1f, a);
        });

        public static Texture2D FogTexture() => MakeTexture("T_FX_FogPuff", 128, (u, v) =>
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            float n = Island01Builder.Fbm(u * 4f, v * 4f, 4);
            float a = Mathf.Clamp01(1f - d) * Mathf.Clamp01(n * 1.6f - 0.25f);
            return new Color(1f, 1f, 1f, Mathf.Pow(a, 1.3f));
        });

        public static Texture2D MakeTexture(string name, int size, System.Func<float, float, Color> f)
        {
            WorldAssets.EnsureFolder(FxFolder);
            string path = $"{FxFolder}/{name}.png";
            if (!File.Exists(path))
            {
                var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        t.SetPixel(x, y, f((x + 0.5f) / size, (y + 0.5f) / size));
                t.Apply();
                File.WriteAllBytes(path, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
