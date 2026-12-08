using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Real campfires from the downloaded campfire pack (Assets/Environment/Campfire, from 3dmodels/Unity.zip):
    /// - the rock shelter (campsite 2) gets the burning, animated fire with a flickering warm light and embers
    /// - the abandoned camp in the woods (Act II) gets the same fire pit, put out (charred logs, no flames)
    /// The grey-box cylinders stay as named markers but are hidden. The pack's built-in-pipeline materials are
    /// converted to URP once (they rendered pink). Runs in step 6. Safe to run again.
    /// </summary>
    public static class CampfireBuilder
    {
        const string Dir = "Assets/Environment/Campfire/";

        public static string Build()
        {
            var anim = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "Campfire_anim.fbx");
            var still = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "Campfire.fbx");
            if (anim == null || still == null) return "CampfireBuilder: pack missing";
            var logs = Lit("Campfire_MAT", "Campfire_MAT_BaseColor_01.jpg");   // the glowing-embers texture for the burning fire
            var charred = Lit("Campfire_MAT_nofire", "Campfire_MAT_BaseColor_00.jpg");
            if (charred != null) { charred.SetColor("_BaseColor", new Color(0.38f, 0.36f, 0.34f)); EditorUtility.SetDirty(charred); }   // cold, charred logs
            var flames = Flames();
            int n = 0;

            var lit = GameObject.Find("Campsite2_RockShelter")?.transform.Find("Campfire");
            if (lit != null) { Place(lit, still, logs, flames, true); n++; }   // flames are particles (the pack's flame animation only runs in Play mode)
            var cold = GameObject.Find("Campfire_Extinguished");
            if (cold != null) { Place(cold.transform, still, charred, null, false); n++; }
            return $"CampfireBuilder: {n} campfires";
        }

        static void Place(Transform slot, GameObject prefab, Material wood, Material fire, bool burning)
        {
            var old = slot.parent.Find(slot.name + "_Model");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            foreach (var r in slot.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, slot.parent);
            go.name = slot.name + "_Model";
            go.transform.position = slot.position;
            go.transform.rotation = Quaternion.Euler(0f, slot.name.Length * 37f, 0f);
            go.transform.localScale = Vector3.one * 1.1f;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                bool isFire = r.name.StartsWith("fire");
                if (isFire && !burning) { r.enabled = false; continue; }
                r.sharedMaterial = isFire ? fire : wood;
                if (isFire) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Sit it on the terrain (not on a boulder next to it).
            var b = PrefabDressing.Bounds(go);
            var terrain = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            if (terrain != null)
            {
                float g = terrain.SampleHeight(slot.position) + terrain.transform.position.y;
                go.transform.position += Vector3.up * (g - b.min.y - 0.03f);
            }
            if (!burning) return;

            // Flames: billboards with the pack's flame texture, licking up out of the logs.
            var top = PrefabDressing.Bounds(go);
            var fl = CreatureLook.NewSystem(go.transform, "Flames", Vector3.zero);
            fl.transform.position = new Vector3(top.center.x, top.min.y + 0.12f, top.center.z);
            var fm = fl.main;
            fm.loop = true; fm.prewarm = true; fm.playOnAwake = true; fm.duration = 2f;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            fm.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            fm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.4f, 0.9f, 0.5f, 0.9f), new Color(1.2f, 0.55f, 0.2f, 0.8f));
            fm.maxParticles = 40; fm.simulationSpace = ParticleSystemSimulationSpace.World;
            var fe = fl.emission; fe.rateOverTime = 22f;
            var fs = fl.shape; fs.shapeType = ParticleSystemShapeType.Circle; fs.radius = 0.18f; fs.rotation = new Vector3(90f, 0f, 0f);
            var fsz = fl.sizeOverLifetime; fsz.enabled = true; fsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));
            var fc = fl.colorOverLifetime; fc.enabled = true; fc.color = CreatureLook.Fade(0.08f, 0.45f);
            var fn = fl.noise; fn.enabled = true; fn.strength = 0.25f; fn.frequency = 2f;
            var fr = fl.GetComponent<ParticleSystemRenderer>();
            fr.sharedMaterial = fire; fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var lg = new GameObject("FireLight");
            lg.transform.SetParent(go.transform, false);
            lg.transform.localPosition = Vector3.up * 0.6f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.58f, 0.25f); l.range = 9f; l.intensity = 2.2f; l.shadows = LightShadows.Soft;
            lg.AddComponent<FireFlicker>();

            var embers = CreatureLook.NewSystem(go.transform, "Embers", Vector3.up * 0.3f);
            var m = embers.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = true; m.duration = 3f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(2.4f, 1.1f, 0.3f), new Color(2f, 0.6f, 0.15f));
            m.gravityModifier = -0.08f; m.maxParticles = 60; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = embers.emission; em.rateOverTime = 14f;
            var sh = embers.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.3f; sh.rotation = new Vector3(90f, 0f, 0f);
            var noise = embers.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 1.2f;
            var col = embers.colorOverLifetime; col.enabled = true; col.color = CreatureLook.Fade(0.05f, 0.5f);
            var pr = embers.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = CreatureLook.ParticleMaterial("M_FX_Ember", CreatureLook.DotTexture(), true);
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>
        /// Flames, embers and a flickering fire light at a world point (the lighthouse signal fire, Act7Builder).
        /// Uses the campfire pack's flame texture when it's imported, else soft dots.
        /// </summary>
        public static void AddFlames(Transform parent, Vector3 at, float scale)
        {
            var flameMat = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Campfire_fire_MAT_BaseColor_Alpha.png") != null
                ? Flames() : CreatureLook.ParticleMaterial("M_FX_Ember", CreatureLook.DotTexture(), true);
            var fl = CreatureLook.NewSystem(parent, "Flames", Vector3.zero);
            fl.transform.position = at;
            var fm = fl.main;
            fm.loop = true; fm.prewarm = true; fm.playOnAwake = true; fm.duration = 2f;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f * scale, 1.0f * scale);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.35f * scale, 0.7f * scale);
            fm.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            fm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.4f, 0.9f, 0.5f, 0.9f), new Color(1.2f, 0.55f, 0.2f, 0.8f));
            fm.maxParticles = 50; fm.simulationSpace = ParticleSystemSimulationSpace.World;
            var fe = fl.emission; fe.rateOverTime = 26f;
            var fs = fl.shape; fs.shapeType = ParticleSystemShapeType.Circle; fs.radius = 0.18f * scale; fs.rotation = new Vector3(90f, 0f, 0f);
            var fsz = fl.sizeOverLifetime; fsz.enabled = true; fsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));
            var fc = fl.colorOverLifetime; fc.enabled = true; fc.color = CreatureLook.Fade(0.08f, 0.45f);
            var fn = fl.noise; fn.enabled = true; fn.strength = 0.25f; fn.frequency = 2f;
            var fr = fl.GetComponent<ParticleSystemRenderer>();
            fr.sharedMaterial = flameMat; fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var lg = new GameObject("FireLight");
            lg.transform.SetParent(parent, false);
            lg.transform.position = at + Vector3.up * 0.5f * scale;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.58f, 0.25f); l.range = 9f * scale; l.intensity = 2.2f; l.shadows = LightShadows.Soft;
            lg.AddComponent<FireFlicker>();

            var embers = CreatureLook.NewSystem(parent, "Embers", Vector3.zero);
            embers.transform.position = at + Vector3.up * 0.2f;
            var m = embers.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = true; m.duration = 3f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(2.4f, 1.1f, 0.3f), new Color(2f, 0.6f, 0.15f));
            m.gravityModifier = -0.08f; m.maxParticles = 60; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = embers.emission; em.rateOverTime = 14f;
            var sh = embers.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.3f * scale; sh.rotation = new Vector3(90f, 0f, 0f);
            var noise = embers.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 1.2f;
            var col = embers.colorOverLifetime; col.enabled = true; col.color = CreatureLook.Fade(0.05f, 0.5f);
            var pr = embers.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = CreatureLook.ParticleMaterial("M_FX_Ember", CreatureLook.DotTexture(), true);
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Material Lit(string name, string albedo)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Dir + name + ".mat");
            if (mat == null) return null;
            mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            var a = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + albedo);
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Campfire_MAT_Normal_JL.jpg");
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Campfire_MAT_AO.jpg");
            if (a != null) mat.SetTexture("_BaseMap", a);
            mat.SetColor("_BaseColor", Color.white);
            if (nrm != null)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(Dir + "Campfire_MAT_Normal_JL.jpg");
                if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
                mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP");
            }
            if (ao != null) { mat.SetTexture("_OcclusionMap", ao); mat.EnableKeyword("_OCCLUSIONMAP"); }
            mat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Flames()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Campfire_fire_MAT_BaseColor_Alpha.png");
            var mat = CreatureLook.ParticleMaterial("M_FX_CampfireFlames", tex, true);
            mat.SetColor("_BaseColor", new Color(1.6f, 1.15f, 0.8f, 1f));
            mat.SetFloat("_Cull", 0f);   // flame cards are seen from both sides
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
