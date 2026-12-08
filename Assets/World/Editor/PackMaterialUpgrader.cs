using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Asset-store packs ship Built-in pipeline materials, which render pink in
    /// URP. Pack folders are git-ignored, so the fix can't be committed: instead
    /// every build converts them in place (idempotent; already-URP materials are
    /// skipped). Also on the menu: Subject 22 > Build Steps > Convert pack materials to URP.
    /// </summary>
    public static class PackMaterialUpgrader
    {
        public static readonly string[] PackFolders = { "Assets/Flooded_Grounds", "Assets/kawetofe_Assets", "Assets/LowpolyStreetPack", "Assets/Coconut Palm Tree Pack" };

        [MenuItem("Subject 22/Build Steps/Convert pack materials to URP", false, 20)]
        public static void ConvertFromMenu()
        {
            int n = ConvertAll();
            EditorUtility.DisplayDialog("Subject 22", $"Converted {n} pack materials to URP Lit.", "OK");
        }

        public static int ConvertAll()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return 0;
            int count = 0;
            foreach (var folder in PackFolders)
            {
                if (!AssetDatabase.IsValidFolder(folder)) continue;
                foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { folder }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                    if (m == null || m.shader == null) continue;
                    if (Convert(m, lit)) count++;
                }
            }
            if (count > 0) AssetDatabase.SaveAssets();
            return count;
        }

        private static bool Convert(Material m, Shader lit)
        {
            string s = m.shader.name;
            if (s.StartsWith("Universal Render Pipeline")) return false;
            bool leaves = s.Contains("Leaves") || s.Contains("Cutout");
            bool supported = s == "Standard" || s == "Standard (Specular setup)" || s.Contains("PBR_TopBlend") ||
                             s.Contains("Triplanar") || s.StartsWith("Legacy Shaders/") ||
                             s.Contains("Tree Creator") || s.StartsWith("Nature/");
            if (!supported) return false;   // particles, skybox, water, debug: leave alone

            // Read everything before switching the shader.
            Texture main = Tex(m, "_MainTex") ?? Tex(m, "_Side") ?? Tex(m, "_DiffuseMap");
            Vector2 tiling = m.HasProperty("_MainTex") ? m.GetTextureScale("_MainTex") : Vector2.one;
            Vector2 offset = m.HasProperty("_MainTex") ? m.GetTextureOffset("_MainTex") : Vector2.zero;
            Color color = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            Texture bump = Tex(m, "_BumpMap") ?? Tex(m, "_BumpMap1") ?? Tex(m, "_SideN") ?? Tex(m, "_BumpSpecMap");
            float bumpScale = m.HasProperty("_BumpScale") ? m.GetFloat("_BumpScale") : 1f;
            Texture metal = Tex(m, "_MetallicGlossMap");
            float metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
            float gloss = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : (m.HasProperty("_Shininess") ? m.GetFloat("_Shininess") : 0.3f);
            float glossScale = m.HasProperty("_GlossMapScale") ? m.GetFloat("_GlossMapScale") : 1f;
            Texture occ = Tex(m, "_OcclusionMap") ?? Tex(m, "_AO");
            Texture emis = Tex(m, "_EmissionMap");
            Color emisColor = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            bool cutout = leaves || (m.HasProperty("_Mode") && Mathf.RoundToInt(m.GetFloat("_Mode")) == 1) || m.IsKeywordEnabled("_ALPHATEST_ON");
            float cutoff = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f;
            bool transparent = (m.HasProperty("_Mode") && Mathf.RoundToInt(m.GetFloat("_Mode")) >= 2) || (s.Contains("Transparent/") && !s.Contains("Cutout"));

            m.shader = lit;
            if (main != null) { m.SetTexture("_BaseMap", main); m.SetTextureScale("_BaseMap", tiling); m.SetTextureOffset("_BaseMap", offset); }
            m.SetColor("_BaseColor", color);
            if (bump != null) { m.SetTexture("_BumpMap", bump); m.SetFloat("_BumpScale", bumpScale); m.EnableKeyword("_NORMALMAP"); }
            if (metal != null)
            {
                m.SetTexture("_MetallicGlossMap", metal);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", glossScale);
            }
            else
            {
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Smoothness", Mathf.Clamp01(gloss));
            }
            if (occ != null) { m.SetTexture("_OcclusionMap", occ); m.EnableKeyword("_OCCLUSIONMAP"); }
            if (emis != null || emisColor.maxColorComponent > 0.01f)
            {
                if (emis != null) m.SetTexture("_EmissionMap", emis);
                m.SetColor("_EmissionColor", emisColor);
                m.EnableKeyword("_EMISSION");
            }

            if (cutout)
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", cutoff);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                if (leaves) m.SetFloat("_Cull", 0f);   // two-sided foliage
            }
            else if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(m);
            return true;
        }

        private static Texture Tex(Material m, string prop) => m.HasProperty(prop) ? m.GetTexture(prop) : null;
    }
}
