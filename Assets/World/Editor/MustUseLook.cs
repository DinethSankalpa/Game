using System.IO;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Better materials for the organizer must-use props (the models themselves must stay):
    /// - the crate gets its own metalness, roughness and AO maps, packed into the URP mask URP Lit reads
    ///   (only its colour and normal maps were used, so it looked flat and evenly shiny);
    /// - the war radio, headphones and battery ship with no textures (the radio's image is missing from the pack),
    ///   so they get generated ones: worn, chipped olive paint over metal with grime and scratches, and matte
    ///   rubber for the headphones. Each has a colour map, a normal map and a mask map.
    /// Textures are written once to Assets/World/Generated/Props; delete one to make it again.
    /// </summary>
    public static class MustUseLook
    {
        const string Folder = "Assets/World/Generated/Props";
        const int Size = 512;

        // ------------------------------------------------------------------ materials

        /// <summary>Adds the crate's metalness / AO / roughness as a packed mask map.</summary>
        public static void AddCrateMask(Material crate, string textureFolder)
        {
            string path = $"{Folder}/T_MU_Crate_Mask.png";
            if (!File.Exists(path))
            {
                var metal = Load($"{textureFolder}/Crate_Metalness.png");
                var rough = Load($"{textureFolder}/Crate_Roughness.png");
                var ao = Load($"{textureFolder}/Crate_AO.png");
                if (metal == null || rough == null || ao == null) return;
                int w = metal.width, h = metal.height;
                var px = new Color[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                        px[y * w + x] = new Color(metal.GetPixelBilinear(u, v).r, ao.GetPixelBilinear(u, v).r, 0f, 1f - rough.GetPixelBilinear(u, v).r);
                    }
                Save(path, px, w, h, Kind.Linear);
                Object.DestroyImmediate(metal); Object.DestroyImmediate(rough); Object.DestroyImmediate(ao);
            }
            SetMask(crate, AssetDatabase.LoadAssetAtPath<Texture2D>(path), 1f);
            EditorUtility.SetDirty(crate);
        }

        public static Material RadioCase() => Painted("M_MU_RadioCase", new Color(0.27f, 0.30f, 0.18f), 0.55f, 0.6f, 1);
        public static Material RadioPanel() => Painted("M_MU_RadioPanel", new Color(0.15f, 0.16f, 0.13f), 0.35f, 0.5f, 2);
        public static Material Battery() => Painted("M_MU_RadioBattery", new Color(0.23f, 0.25f, 0.15f), 0.7f, 0.7f, 3);

        public static Material Headphones()
        {
            var mat = WorldAssets.Get("M_MU_Headphones", Color.white, 0.3f);
            string a = $"{Folder}/T_MU_Rubber_A.png", n = $"{Folder}/T_MU_Rubber_N.png", m = $"{Folder}/T_MU_Rubber_M.png";
            if (!File.Exists(a) || !File.Exists(n) || !File.Exists(m))
            {
                var hgt = new float[Size * Size];
                var alb = new Color[Size * Size];
                var msk = new Color[Size * Size];
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float u = x / (float)Size, v = y / (float)Size;
                        float pores = Mathf.PerlinNoise(u * 90f, v * 90f), grain = Mathf.PerlinNoise(u * 260f + 9f, v * 260f + 4f);
                        float wear = Smooth(0.55f, 0.8f, Fbm(u * 3f + 40f, v * 3f + 11f, 4));
                        float c = 0.055f + 0.025f * pores + 0.03f * wear;
                        alb[y * Size + x] = new Color(c, c * 0.97f, c * 0.95f, 1f);
                        msk[y * Size + x] = new Color(0f, 1f - 0.15f * (1f - pores), 0f, 0.26f + 0.12f * wear + 0.05f * grain);
                        hgt[y * Size + x] = pores * 0.6f + grain * 0.4f;
                    }
                Save(a, alb, Size, Size, Kind.Color);
                Save(m, msk, Size, Size, Kind.Linear);
                Save(n, NormalsFrom(hgt, 1.2f), Size, Size, Kind.Normal);
            }
            Apply(mat, a, n, m, 0.6f);
            return mat;
        }

        /// <summary>
        /// Painted metal: paint with lighter worn scratches, chips through to bare metal (rough-edged, metallic),
        /// and dark grime in blotches. chips and grime are 0-1 amounts; seed varies the pattern between props.
        /// </summary>
        static Material Painted(string name, Color paint, float chips, float grime, int seed)
        {
            var mat = WorldAssets.Get(name, Color.white, 0.3f);
            string a = $"{Folder}/T_{name.Substring(2)}_A.png", n = $"{Folder}/T_{name.Substring(2)}_N.png", m = $"{Folder}/T_{name.Substring(2)}_M.png";
            if (!File.Exists(a) || !File.Exists(n) || !File.Exists(m))
            {
                var hgt = new float[Size * Size];
                var alb = new Color[Size * Size];
                var msk = new Color[Size * Size];
                float o = seed * 37.1f;
                var bare = new Color(0.36f, 0.35f, 0.33f);
                var dirt = new Color(0.55f, 0.47f, 0.36f);
                float chipT = 0.86f - chips * 0.16f;
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float u = x / (float)Size, v = y / (float)Size;
                        float big = Fbm(u * 3f + o, v * 3f + o, 4);                          // broad paint shade
                        float edge = Fbm(u * 16f + o, v * 16f - o, 3) * (0.75f + 0.5f * big);  // where chips form
                        float chip = Smooth(chipT, chipT + 0.025f, edge);
                        float ring = Smooth(chipT - 0.05f, chipT, edge) - chip;                // lighter rim round a chip
                        // Scratches: two sets of thin streaks, in patches.
                        float s1 = Smooth(0.86f, 0.9f, Mathf.PerlinNoise(u * 2.5f + o, v * 70f + o));
                        float s2 = Smooth(0.86f, 0.9f, Mathf.PerlinNoise((u + v) * 55f + o, (u - v) * 2.5f + o));
                        float scratch = Mathf.Max(s1, s2) * Smooth(0.45f, 0.65f, Fbm(u * 4f - o, v * 4f + o, 2)) * (1f - chip);
                        float gr = Smooth(0.5f, 0.78f, Fbm(u * 2.2f + o + 50f, v * 2.2f + o, 4)) * grime;
                        float grain = Mathf.PerlinNoise(u * 220f + o, v * 220f - o);

                        var c = paint * (0.85f + 0.3f * big + 0.05f * grain);
                        c = Color.Lerp(c, paint * 1.6f + new Color(0.05f, 0.05f, 0.04f), Mathf.Max(scratch * 0.7f, ring * 0.5f));
                        c = Color.Lerp(c, bare * (0.8f + 0.35f * grain), chip);
                        c = Color.Lerp(c, new Color(c.r * dirt.r, c.g * dirt.g, c.b * dirt.b), gr);
                        c.a = 1f;
                        alb[y * Size + x] = c;

                        float metal = Mathf.Clamp01(chip * 0.85f + scratch * 0.35f);
                        float smooth = Mathf.Lerp(0.34f, 0.18f, gr) + chip * 0.22f + scratch * 0.1f + grain * 0.04f;
                        msk[y * Size + x] = new Color(metal, 1f - 0.3f * gr, 0f, Mathf.Clamp01(smooth));
                        hgt[y * Size + x] = 1f - chip * 0.6f - scratch * 0.25f + big * 0.15f + grain * 0.04f;
                    }
                Save(a, alb, Size, Size, Kind.Color);
                Save(m, msk, Size, Size, Kind.Linear);
                Save(n, NormalsFrom(hgt, 2.5f), Size, Size, Kind.Normal);
            }
            Apply(mat, a, n, m, 1f);
            return mat;
        }

        static void Apply(Material mat, string albedo, string normal, string mask, float normalScale)
        {
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedo));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
            mat.SetFloat("_BumpScale", normalScale);
            mat.EnableKeyword("_NORMALMAP");
            SetMask(mat, AssetDatabase.LoadAssetAtPath<Texture2D>(mask), 1f);
            EditorUtility.SetDirty(mat);
        }

        /// <summary>URP Lit: metallic in R and smoothness in A of _MetallicGlossMap, occlusion in G of _OcclusionMap.</summary>
        static void SetMask(Material mat, Texture2D mask, float occlusion)
        {
            if (mask == null) return;
            mat.SetTexture("_MetallicGlossMap", mask);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            mat.SetFloat("_Smoothness", 1f);
            mat.SetFloat("_Metallic", 1f);
            mat.SetTexture("_OcclusionMap", mask);
            mat.SetFloat("_OcclusionStrength", occlusion);
            mat.EnableKeyword("_OCCLUSIONMAP");
        }

        // ------------------------------------------------------------------ textures

        enum Kind { Color, Linear, Normal }

        static Texture2D Load(string path)
        {
            if (!File.Exists(path)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            return t.LoadImage(File.ReadAllBytes(path)) ? t : null;
        }

        static void Save(string path, Color[] px, int w, int h, Kind kind)
        {
            WorldAssets.EnsureFolder(Folder);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, kind != Kind.Color);
            t.SetPixels(px);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.mipmapEnabled = true;
            imp.alphaIsTransparency = false;
            if (kind == Kind.Normal) imp.textureType = TextureImporterType.NormalMap;
            else imp.sRGBTexture = kind == Kind.Color;
            imp.SaveAndReimport();
        }

        /// <summary>A tangent-space normal map from a height field (wraps at the edges).</summary>
        static Color[] NormalsFrom(float[] h, float strength)
        {
            var px = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float l = h[y * Size + (x + Size - 1) % Size], r = h[y * Size + (x + 1) % Size];
                    float d = h[((y + Size - 1) % Size) * Size + x], u = h[((y + 1) % Size) * Size + x];
                    var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                    px[y * Size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            return px;
        }

        /// <summary>Fractal noise remapped to about 0-1.</summary>
        static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amp = 1f, norm = 0f, f = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Mathf.PerlinNoise(x * f + 13.7f * i, y * f + 71.3f * i) * amp;
                norm += amp; amp *= 0.5f; f *= 2f;
            }
            return Mathf.Clamp01((sum / norm - 0.5f) * 2.2f + 0.5f);
        }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
    }
}
