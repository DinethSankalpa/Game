using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Subject22.World
{
    /// <summary>
    /// Renders the full-HD location shots used for the start-menu backgrounds and the game posters, into
    /// Assets/_Project/Art/Menu/Shots/*.png (1920 x 1080). Each shot has a fixed eye, a look-at point and an hour
    /// of day: the sun (and the ambient light) is placed as DayNightCycle would place it at that hour, then put back.
    /// The picture is rendered as 2 x 2 tiles of 960 x 540 (an off-centre frustum per tile), because single big
    /// off-screen renders have crashed the editor's D3D12 device; the vignette is switched off while rendering so the
    /// tiles don't each get one. Tools/make_posters.py then grades the shots and lays out the posters.
    /// Run after step 6: Subject 22 > Capture Menu Shots. Safe to run again (overwrites).
    /// </summary>
    public static class MenuShots
    {
        public const string Dir = "Assets/_Project/Art/Menu/Shots/";
        const int W = 1920, H = 1080, Tiles = 2;

        public struct Shot
        {
            /// <summary>eye.y and look.y are metres above the terrain under them, unless <see cref="absolute"/>.</summary>
            public string file; public Vector3 eye, look; public float hour, fov; public bool absolute;
            /// <summary>If set, the exact camera rotation (Euler degrees) instead of looking at <see cref="look"/>.</summary>
            public Vector3? euler;
            /// <summary>If set, this object is moved here (on the ground, facing <see cref="stageYaw"/>) for the picture only.</summary>
            public string stage; public Vector3 stageAt; public float stageYaw;
            public Shot(string file, Vector3 eye, Vector3 look, float hour, float fov = 50f, bool absolute = false)
            {
                this.file = file; this.eye = eye; this.look = look; this.hour = hour; this.fov = fov; this.absolute = absolute;
                euler = null; stage = null; stageAt = default; stageYaw = 0f;
            }
        }

        // x / z are world positions (see WorldLayout for the landmarks); y is height above the ground.
        public static readonly Shot[] Shots =
        {
            new Shot("shot_island",    new Vector3(-420f, 150f, -330f), new Vector3(20f, 10f, 40f),  17.0f, 45f, true),
            new Shot("shot_lake",      new Vector3(18f, 14f, 114f),     new Vector3(175f, 60f, 95f), 17.4f, 50f, true),
            // The exact Scene-view framing picked in the editor (9 Dec), side-on to the fall with its splash at the foot.
            new Shot("shot_waterfall", new Vector3(268.181f, 24.857f, 121.076f), default, 9.0f, 60f, true) { euler = new Vector3(357.125f, 224.900f, 359.025f) },
            // The exact Scene-view framing picked in the editor (9 Dec).
            new Shot("shot_church",    new Vector3(119.979f, 147.343f, 80.112f), default, 18.2f, 60f, true) { euler = new Vector3(15.170f, 50.913f, 358.991f) },
            new Shot("shot_cliff",     new Vector3(-264f, 5f, -189f),   new Vector3(-360f, -8f, -205f), 6.9f),
            new Shot("shot_town",      new Vector3(-200f, 2.0f, -88f),  new Vector3(-150f, 4f, -70f), 16.5f),
            // The radioactive pond with the cave bear at its edge.
            new Shot("shot_pond",      new Vector3(-56f, 1.7f, 31f),    new Vector3(-54.5f, 3.2f, 63f), 18.6f, 26f)
                { stage = "Creature_BearBoss", stageAt = new Vector3(-54f, 0f, 63f), stageYaw = 190f },
            // From the bunker hatch down the road to the cliff edge, along the roadside plants.
            new Shot("shot_bunker",    new Vector3(-180f, 1.7f, -180f), new Vector3(-250f, 0.5f, -187f), 10.5f),
            new Shot("shot_lighthouse", new Vector3(372f, 30f, 205f),   new Vector3(427f, 70f, 255f), 17.6f, 50f, true),
        };

        static float Ground(Vector3 p)
        {
            float best = float.MinValue;
            foreach (var terr in Terrain.activeTerrains)
            {
                var tp = terr.transform.position; var ts = terr.terrainData.size;
                if (p.x < tp.x || p.z < tp.z || p.x > tp.x + ts.x || p.z > tp.z + ts.z) continue;
                best = Mathf.Max(best, terr.SampleHeight(p) + tp.y);
            }
            return best == float.MinValue ? 0f : best;
        }

        static Vector3 OnGround(Vector3 p) => new Vector3(p.x, Ground(p) + p.y, p.z);

        [MenuItem("Subject 22/Capture Menu Shots", priority = 211)]
        public static void CaptureMenu() => Debug.Log(Capture());

        public static string Capture(string only = null)
        {
            Directory.CreateDirectory(Dir);
            var made = new List<string>();
            foreach (var s in Shots)
            {
                if (only != null && s.file != only) continue;
                Render(s, Dir + s.file + ".png", W, H, Tiles);
                made.Add(s.file);
            }
            AssetDatabase.Refresh();
            foreach (var f in made)
            {
                if (AssetImporter.GetAtPath(Dir + f + ".png") is not TextureImporter imp) continue;
                imp.mipmapEnabled = false;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            return "MenuShots: " + string.Join(", ", made);
        }

        /// <summary>Renders one shot to a PNG at <paramref name="path"/> (any size; tiles x tiles pieces).</summary>
        public static void Render(Shot s, string path, int w, int h, int tiles)
        {
            var sun = RenderSettings.sun;
            Quaternion sunRot = default; float sunInt = 0f; Color sunCol = default; bool sunOn = false;
            if (sun != null) { sunRot = sun.transform.rotation; sunInt = sun.intensity; sunCol = sun.color; sunOn = sun.enabled; }
            float amb = RenderSettings.ambientIntensity;
            var vignettes = new List<Vignette>();
            foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (v.sharedProfile != null && v.sharedProfile.TryGet(out Vignette vig) && vig.active) { vignettes.Add(vig); vig.active = false; }

            var go = new GameObject("__menucam");
            var rt = new RenderTexture(w / tiles, h / tiles, 24) { antiAliasing = 4 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            Transform staged = null; Vector3 stagedPos = default; Quaternion stagedRot = default;
            var fx = new List<ParticleSystem>();
            bool animMode = false;
            try
            {
                PlaceSun(sun, s.hour);
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = s.fov; cam.nearClipPlane = 0.1f; cam.farClipPlane = 4000f;
                cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                cam.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                go.transform.position = s.absolute ? s.eye : OnGround(s.eye);
                if (s.euler.HasValue) go.transform.rotation = Quaternion.Euler(s.euler.Value);
                else go.transform.LookAt(s.absolute ? s.look : OnGround(s.look));
                cam.targetTexture = rt;

                if (!string.IsNullOrEmpty(s.stage) && GameObject.Find(s.stage) is GameObject sg)
                {
                    staged = sg.transform; stagedPos = staged.position; stagedRot = staged.rotation;
                    var at = OnGround(s.stageAt);
                    Physics.SyncTransforms();
                    if (Physics.Raycast(at + Vector3.up * 40f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
                    staged.SetPositionAndRotation(at, Quaternion.Euler(0f, s.stageYaw, 0f));
                }
                animMode = PoseCreatures(go.transform.position, 120f);
                // Particles don't run in edit mode: run the ones near the camera for a few seconds.
                foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (ps.transform.parent == null || ps.transform.parent.GetComponentInParent<ParticleSystem>() == null)
                        if ((ps.transform.position - go.transform.position).sqrMagnitude < 250f * 250f)
                        { ps.Simulate(6f, true, true, true); fx.Add(ps); }

                float n = cam.nearClipPlane, top = n * Mathf.Tan(s.fov * 0.5f * Mathf.Deg2Rad), right = top * w / h;
                for (int ty = 0; ty < tiles; ty++)
                    for (int tx = 0; tx < tiles; tx++)
                    {
                        float l = -right + 2f * right * tx / tiles, b = -top + 2f * top * ty / tiles;
                        cam.projectionMatrix = Matrix4x4.Frustum(l, l + 2f * right / tiles, b, b + 2f * top / tiles, n, cam.farClipPlane);
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), tx * rt.width, ty * rt.height);
                        RenderTexture.active = null;
                    }
                tex.Apply();
                cam.targetTexture = null;
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                foreach (var ps in fx) if (ps != null) ps.Clear(true);
                if (animMode) AnimationMode.StopAnimationMode();
                if (staged != null) staged.SetPositionAndRotation(stagedPos, stagedRot);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(tex);
                rt.Release(); Object.DestroyImmediate(rt);
                foreach (var v in vignettes) v.active = true;
                if (sun != null) { sun.transform.rotation = sunRot; sun.intensity = sunInt; sun.color = sunCol; sun.enabled = sunOn; }
                RenderSettings.ambientIntensity = amb;
            }
        }

        /// <summary>
        /// Puts animals near the camera into a pose from their idle clip (else their first clip) instead of the bind
        /// pose. Uses AnimationMode, so stopping it puts every bone back and nothing is saved into the scene.
        /// </summary>
        static bool PoseCreatures(Vector3 eye, float range)
        {
            bool started = false;
            foreach (var an in Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (an.runtimeAnimatorController == null || (an.transform.position - eye).sqrMagnitude > range * range) continue;
                var clips = an.runtimeAnimatorController.animationClips;
                if (clips == null || clips.Length == 0) continue;
                var clip = System.Array.Find(clips, c => c != null && c.name.ToLowerInvariant().Contains("idle")) ?? clips[0];
                if (!started) { AnimationMode.StartAnimationMode(); started = true; }
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(an.gameObject, clip, clip.length * 0.35f);
                AnimationMode.EndSampling();
            }
            return started;
        }

        // The same sun path as DayNightCycle.Apply: rises at 6, highest (62 deg) at 12, sets at 18.
        static void PlaceSun(Light sun, float hour)
        {
            if (sun == null) return;
            float t = (hour - 6f) / 12f;
            float elev = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 62f;
            if (t > 1f) elev = -Mathf.Sin(Mathf.Repeat(t, 1f) * Mathf.PI) * 40f;
            float azim = 120f + t * 120f;
            float day = Mathf.Clamp01((elev + 4f) / 14f);
            sun.transform.rotation = Quaternion.Euler(Mathf.Max(elev, 2f), azim, 0f);
            sun.intensity = 1.6f * Mathf.Max(day, 0.35f) * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(elev / 40f));
            var low = new Color(1f, 0.45f, 0.25f); var mid = new Color(1f, 0.85f, 0.65f); var noon = new Color(1f, 0.97f, 0.9f);
            float k = Mathf.Clamp01(elev / 45f);
            sun.color = k < 0.25f ? Color.Lerp(low, mid, k / 0.25f) : Color.Lerp(mid, noon, (k - 0.25f) / 0.75f);
            sun.enabled = true;
            RenderSettings.ambientIntensity *= Mathf.Lerp(0.45f, 1f, day);
        }
    }
}
