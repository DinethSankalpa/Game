using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Waterfall effects (TODO W3), built by step 4 after the waterfall and the descent, under Waterfall_And_Descent/Waterfall_FX:
    /// - Splash_Ring: rings spreading out on the lower lake where the water lands, and Splash_Spray droplets thrown up there;
    /// - Foam: flat patches of foam drifting out from the splash;
    /// - Spray/Spray_*: droplets blowing onto each descent step near the falls (the closer, the more);
    /// - Mist_Path/Mist_*: faint mist hanging over the descent steps, thicker near the falls;
    /// - Sound/Roar_*: a looping roar (generated, Assets/World/Generated/A_Waterfall_Roar_v2.wav) at the splash,
    ///   halfway down the face and at the lip, 3D, so it gets louder as the player comes down toward the lake.
    /// </summary>
    public static class WaterfallFx
    {
        // v2: the first roar was mostly rumble under 50 Hz, which laptop speakers and most headphones can't play.
        public const string RoarClipPath = "Assets/World/Generated/A_Waterfall_Roar_v2.wav";
        const float SprayRange = 18f, MistRange = 30f;

        public static void Build(Transform wf, List<Vector3> pts, Vector3 dir)
        {
            float waterY = WorldLayout.LowerLakeWaterY;
            var last = pts[pts.Count - 1];
            var splash = new Vector3(last.x, waterY, last.z);
            var fx = new GameObject("Waterfall_FX").transform;
            fx.SetParent(wf, false);
            fx.position = splash;

            BuildSplash(fx, splash);
            BuildSplashCloud(fx);
            BuildFoam(fx, splash);
            BuildStepFx(fx, wf, pts);
            BuildSound(fx, pts, splash, dir);
        }

        // ------------------------------------------------------------------
        // Lower lake: rings, droplets, foam
        // ------------------------------------------------------------------
        static void BuildSplash(Transform fx, Vector3 splash)
        {
            var ringTex = CreatureLook.MakeTexture("T_FX_SplashRing", 128, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.78f) / 0.16f);
                float n = Island01Builder.Fbm(u * 6f, v * 6f, 3);
                return new Color(1f, 1f, 1f, Mathf.Pow(ring, 1.5f) * Mathf.Clamp01(n * 1.8f - 0.2f));
            });

            // Rings: flat on the water, growing from 3 m to 14 m across and fading.
            var ring = CreatureLook.NewSystem(fx, "Splash_Ring", Vector3.up * 0.06f);
            var m = ring.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = true; m.duration = 3f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.2f);
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(3f, 4f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new Color(1f, 1f, 1f, 0.55f);
            m.maxParticles = 12;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ring.emission; em.rateOverTime = 2.2f;
            var sh = ring.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.2f; sh.rotation = new Vector3(90f, 0f, 0f);
            var sz = ring.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 3.5f));
            var col = ring.colorOverLifetime; col.enabled = true; col.color = CreatureLook.Fade(0.1f, 0.35f);
            Flat(ring, CreatureLook.ParticleMaterial("M_FX_SplashRing", ringTex, false));

            // Droplets thrown up and out where the water hits.
            var spray = CreatureLook.NewSystem(fx, "Splash_Spray", Vector3.up * 0.2f);
            spray.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // cone points up
            m = spray.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = true; m.duration = 2f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(5f, 10f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.3f, 1.1f);
            m.startColor = new Color(0.92f, 0.96f, 1f, 0.5f);
            m.gravityModifier = 0.9f;
            m.maxParticles = 160;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            em = spray.emission; em.rateOverTime = 55f;
            sh = spray.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 38f; sh.radius = 2.6f;
            col = spray.colorOverLifetime; col.enabled = true; col.color = CreatureLook.Fade(0.05f, 0.6f);
            sz = spray.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
            Billboard(spray, CreatureLook.ParticleMaterial("M_FX_Spray", CreatureLook.DotTexture(), false));
        }

        /// <summary>
        /// Splash_Cloud: the big white spray cloud boiling up where the water lands (soft puffs, 3-9 m, rising and
        /// drifting out), plus Splash_Burst, heavy droplets kicked up and falling back. Idempotent: replaces old ones,
        /// so step 6 (WaterfallDressing) can add it to a world whose step 4 ran before it existed.
        /// </summary>
        public static void BuildSplashCloud(Transform fx)
        {
            foreach (var n in new[] { "Splash_Cloud", "Splash_Burst" })
            {
                var old = fx.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            var cloud = CreatureLook.NewSystem(fx, "Splash_Cloud", Vector3.up * 0.3f);
            cloud.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var m = cloud.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = true; m.duration = 4f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
            m.startSize = new ParticleSystem.MinMaxCurve(3f, 6f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new Color(0.95f, 0.97f, 1f, 0.55f);
            m.gravityModifier = -0.04f;
            m.maxParticles = 140;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = cloud.emission; em.rateOverTime = 30f;
            var sh = cloud.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 55f; sh.radius = 2.2f;
            var col = cloud.colorOverLifetime; col.enabled = true; col.color = CreatureLook.Fade(0.12f, 0.45f);
            var sz = cloud.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 1.6f));
            var rot = cloud.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var vel = cloud.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f); vel.y = new ParticleSystem.MinMaxCurve(0.2f, 0.8f); vel.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            Billboard(cloud, CreatureLook.ParticleMaterial("M_FX_SplashCloud", CreatureLook.FogTexture(), false));

            var burst = CreatureLook.NewSystem(fx, "Splash_Burst", Vector3.up * 0.3f);
            burst.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            m = burst.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = true; m.duration = 1.5f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(6f, 13f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
            m.startColor = new Color(0.95f, 0.98f, 1f, 0.85f);
            m.gravityModifier = 1.3f;
            m.maxParticles = 300;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            em = burst.emission; em.rateOverTime = 160f;
            sh = burst.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 30f; sh.radius = 1.8f;
            col = burst.colorOverLifetime; col.enabled = true; col.color = CreatureLook.Fade(0.02f, 0.7f);
            var r = Billboard(burst, CreatureLook.ParticleMaterial("M_FX_Spray", CreatureLook.DotTexture(), false));
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 1.5f;
        }

        static void BuildFoam(Transform fx, Vector3 splash)
        {
            var foamTex = CreatureLook.MakeTexture("T_FX_Foam", 128, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                float n = Island01Builder.Fbm(u * 7f + 3.1f, v * 7f + 1.7f, 4);
                float bubbles = Mathf.PerlinNoise(u * 40f, v * 40f);
                float a = Mathf.Clamp01(1f - d) * Mathf.Clamp01(n * 2.2f - 0.55f) * (0.6f + 0.4f * bubbles);
                return new Color(0.95f, 0.98f, 1f, a);
            });

            // Patches spread out from the splash on the surface and break up as they go.
            var foam = CreatureLook.NewSystem(fx, "Foam", Vector3.up * 0.04f);
            var m = foam.main;
            m.loop = true; m.prewarm = true; m.playOnAwake = true; m.duration = 8f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(7f, 12f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.3f);
            m.startSize = new ParticleSystem.MinMaxCurve(2.5f, 5f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.startColor = new Color(1f, 1f, 1f, 0.6f);
            m.maxParticles = 110;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = foam.emission; em.rateOverTime = 10f;
            var sh = foam.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 3.5f; sh.rotation = new Vector3(90f, 0f, 0f);
            var col = foam.colorOverLifetime; col.enabled = true; col.color = CreatureLook.Fade(0.08f, 0.55f);
            var sz = foam.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.7f));
            var rot = foam.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            Flat(foam, CreatureLook.ParticleMaterial("M_FX_Foam", foamTex, false));
        }

        // ------------------------------------------------------------------
        // Descent: spray and mist on the steps near the falls
        // ------------------------------------------------------------------
        static void BuildStepFx(Transform fx, Transform wf, List<Vector3> pts)
        {
            Physics.SyncTransforms();
            var sprayRoot = new GameObject("Spray").transform; sprayRoot.SetParent(fx, false);
            var mistRoot = new GameObject("Mist_Path").transform; mistRoot.SetParent(fx, false);
            var sprayMat = CreatureLook.ParticleMaterial("M_FX_Spray", CreatureLook.DotTexture(), false);
            var mistMat = CreatureLook.ParticleMaterial("M_FX_Mist", CreatureLook.FogTexture(), false);

            foreach (var step in Steps(wf))
            {
                var b = step.bounds;
                var top = new Vector3(b.center.x, b.max.y, b.center.z);
                float dist = DistanceToFalls(pts, top, out var fall);
                var toward = top - fall; toward.y = 0f;
                if (toward.sqrMagnitude < 0.01f) toward = Vector3.forward;
                toward.Normalize();
                string id = (step.name == "Floor" ? step.transform.parent.name : step.name).Replace("Descent_Platform_", "");

                if (dist < SprayRange)
                {
                    // From the end of the step nearest the falls, blowing in over it.
                    var near = step.ClosestPoint(new Vector3(fall.x, top.y, fall.z));
                    var ps = CreatureLook.NewSystem(sprayRoot, "Spray_" + id, Vector3.zero);
                    ps.transform.position = new Vector3(near.x, top.y + 1.4f, near.z) - toward * 0.6f;
                    ps.transform.rotation = Quaternion.LookRotation(toward + Vector3.down * 0.15f, Vector3.up);
                    float k = 1f - dist / SprayRange;
                    var m = ps.main;
                    m.loop = true; m.prewarm = true; m.playOnAwake = true; m.duration = 2f;
                    m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
                    m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4.5f);
                    m.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
                    m.startColor = new Color(0.9f, 0.95f, 1f, 0.55f);
                    m.gravityModifier = 0.35f;
                    m.maxParticles = 120;
                    m.simulationSpace = ParticleSystemSimulationSpace.World;
                    var em = ps.emission; em.rateOverTime = Mathf.Lerp(6f, 45f, k);
                    var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 28f; sh.radius = 1.2f;
                    var noise = ps.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.8f; noise.scrollSpeed = 0.5f;
                    var col = ps.colorOverLifetime; col.enabled = true; col.color = CreatureLook.Fade(0.05f, 0.5f);
                    Billboard(ps, sprayMat);
                }

                if (dist < MistRange)
                {
                    // Faint mist hanging over the step.
                    var ps = CreatureLook.NewSystem(mistRoot, "Mist_" + id, Vector3.zero);
                    ps.transform.position = top + Vector3.up * 1.2f;
                    float k = 1f - dist / MistRange;
                    var m = ps.main;
                    m.loop = true; m.prewarm = true; m.playOnAwake = true; m.duration = 6f;
                    m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
                    m.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
                    m.startSize = new ParticleSystem.MinMaxCurve(2.5f, 5f);
                    m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                    m.startColor = new Color(1f, 1f, 1f, Mathf.Lerp(0.07f, 0.16f, k));
                    m.gravityModifier = -0.01f;
                    m.maxParticles = 24;
                    m.simulationSpace = ParticleSystemSimulationSpace.World;
                    var em = ps.emission; em.rateOverTime = Mathf.Lerp(0.8f, 2.5f, k);
                    var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box;
                    sh.scale = new Vector3(Mathf.Max(b.size.x, 2f), 1.5f, Mathf.Max(b.size.z, 2f));
                    var col = ps.colorOverLifetime; col.enabled = true; col.color = CreatureLook.Fade(0.25f, 0.65f);
                    var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                    var r = Billboard(ps, mistMat);
                    r.maxParticleSize = 2f;
                }
            }
        }

        /// <summary>Every step of the descent: the Ledge_* boxes and each platform's Floor.</summary>
        public static IEnumerable<Collider> Steps(Transform wf)
        {
            foreach (var group in new[] { "Descent_Ledges", "Descent_Platforms" })
            {
                var g = wf.Find(group);
                if (g == null) continue;
                foreach (var c in g.GetComponentsInChildren<Collider>())
                    if (c.name.StartsWith("Ledge_") || c.name == "Floor") yield return c;
            }
        }

        /// <summary>How far p is sideways from the edge of the falling water at its height; fall = the middle of the water there.</summary>
        public static float DistanceToFalls(List<Vector3> pts, Vector3 p, out Vector3 fall)
        {
            int best = 0;
            for (int i = 1; i < pts.Count; i++) if (Mathf.Abs(pts[i].y - p.y) < Mathf.Abs(pts[best].y - p.y)) best = i;
            fall = pts[best];
            float half = Mathf.Lerp(2f, 4.5f, best / (float)(pts.Count - 1));
            var d = p - fall; d.y = 0f;
            return Mathf.Max(0f, d.magnitude - half);
        }

        // ------------------------------------------------------------------
        // Sound
        // ------------------------------------------------------------------
        static void BuildSound(Transform fx, List<Vector3> pts, Vector3 splash, Vector3 dir)
        {
            var clip = RoarClip();
            var snd = new GameObject("Sound").transform; snd.SetParent(fx, false);
            var mid = pts[pts.Count / 2];
            // The splash is the loudest and carries furthest; the face and lip are quieter and closer.
            // Slightly different pitches so the three loops don't line up into one phasing sound.
            Roar(snd, "Roar_Splash", splash + Vector3.up * 3f - dir * 2f, clip, 1f, 25f, 260f, 1f);
            Roar(snd, "Roar_Face", mid + dir * 2f, clip, 0.9f, 14f, 130f, 1.06f);
            Roar(snd, "Roar_Lip", pts[0] + Vector3.up * 1f, clip, 0.7f, 8f, 80f, 0.93f);
        }

        static void Roar(Transform parent, string name, Vector3 pos, AudioClip clip, float volume, float minD, float maxD, float pitch)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var a = go.AddComponent<AudioSource>();
            a.clip = clip;
            a.loop = true; a.playOnAwake = true;
            a.volume = volume; a.pitch = pitch;
            a.spatialBlend = 1f; a.dopplerLevel = 0f; a.spread = 90f; a.priority = 64;
            a.minDistance = minD; a.maxDistance = maxD;
            // Falls off like 1/distance past minD, and fades to silence by maxD (plain log rolloff never reaches zero).
            var keys = new List<Keyframe>();
            for (int i = 0; i <= 24; i++)
            {
                float x = i / 24f, dist = x * maxD;
                float v = dist <= minD ? 1f : minD / dist;
                keys.Add(new Keyframe(x, v * (1f - x * x)));
            }
            var curve = new AnimationCurve(keys.ToArray());
            for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
            a.rolloffMode = AudioRolloffMode.Custom;
            a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, curve);
        }

        /// <summary>
        /// A seamless 8 s roar of filtered noise, written once as a WAV (no audio pack needed). Delete the file to make it again.
        /// </summary>
        public static AudioClip RoarClip()
        {
            if (!File.Exists(RoarClipPath))
            {
                WorldAssets.EnsureFolder("Assets/World/Generated");
                const int rate = 22050, len = rate * 8, fade = rate / 2;
                var rnd = new System.Random(2209);
                var raw = new float[len + fade];
                // Pink noise (Paul Kellet's filter), high-passed at ~150 Hz so it's audible on any speaker,
                // with a little extra body round 200-500 Hz and the very top softened.
                float b0 = 0f, b1 = 0f, b2 = 0f, b3 = 0f, b4 = 0f, b5 = 0f, b6 = 0f;
                float hpLow = 0f, top = 0f, bodyA = 0f, bodyB = 0f, bodyLow = 0f;
                for (int i = 0; i < raw.Length; i++)
                {
                    float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
                    b0 = 0.99886f * b0 + w * 0.0555179f; b1 = 0.99332f * b1 + w * 0.0750759f; b2 = 0.969f * b2 + w * 0.153852f;
                    b3 = 0.8665f * b3 + w * 0.3104856f; b4 = 0.55f * b4 + w * 0.5329522f; b5 = -0.7616f * b5 - w * 0.016898f;
                    float pink = (b0 + b1 + b2 + b3 + b4 + b5 + b6 + w * 0.5362f) * 0.2f;
                    b6 = w * 0.115926f;
                    hpLow += (pink - hpLow) * 0.04f;              // ~140 Hz
                    top += (pink - hpLow - top) * 0.8f;           // soften the hiss a little
                    bodyA += (w - bodyA) * 0.1f;                  // ~350 Hz
                    bodyB += (bodyA - bodyB) * 0.1f;
                    bodyLow += (bodyB - bodyLow) * 0.04f;
                    float t = i / (float)rate;
                    // Slow surges, in whole cycles per 8 s so the loop stays seamless.
                    float surge = 1f + 0.12f * Mathf.Sin(t * Mathf.PI * 2f / 8f * 3f) + 0.07f * Mathf.Sin(t * Mathf.PI * 2f / 8f * 7f + 1.3f);
                    raw[i] = (top + (bodyB - bodyLow) * 1.2f) * surge;
                }
                // Crossfade the tail into the head (equal power), so the end runs straight into the start.
                var s = new float[len];
                for (int i = 0; i < len; i++) s[i] = raw[i];
                for (int i = 0; i < fade; i++)
                {
                    float f = i / (float)fade;
                    s[i] = raw[i] * Mathf.Sqrt(f) + raw[len + i] * Mathf.Sqrt(1f - f);
                }
                // As loud as it can be without clipping: an RMS of 0.3, unless a peak would pass 0.97.
                float peak = 0f, sq = 0f;
                foreach (var v in s) { peak = Mathf.Max(peak, Mathf.Abs(v)); sq += v * v; }
                float rms = Mathf.Sqrt(sq / s.Length);
                float gain = rms > 0f ? Mathf.Min(0.3f / rms, 0.97f / peak) : 1f;
                WriteWav(RoarClipPath, s, gain, rate);
                AssetDatabase.ImportAsset(RoarClipPath);
                // Loaded with the scene, so it's ready to play the moment Play starts.
                var imp = (AudioImporter)AssetImporter.GetAtPath(RoarClipPath);
                var set = imp.defaultSampleSettings;
                set.preloadAudioData = true;
                imp.defaultSampleSettings = set;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(RoarClipPath);
        }

        static void WriteWav(string path, float[] samples, float gain, int rate)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int data = samples.Length * 2;
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
                w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(data);
                foreach (var v in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * gain * 32767f), -32768, 32767));
            }
        }

        // ------------------------------------------------------------------
        static ParticleSystemRenderer Billboard(ParticleSystem ps, Material mat)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        static void Flat(ParticleSystem ps, Material mat)
        {
            // Lying on the water: soft particles would fade them out against the water surface, so they are off.
            mat.SetFloat("_SoftParticlesEnabled", 0f);
            mat.DisableKeyword("_SOFTPARTICLES_ON");
            EditorUtility.SetDirty(mat);
            var r = Billboard(ps, mat);
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.maxParticleSize = 10f;   // flat on the water: don't shrink when the camera is close
        }
    }
}
