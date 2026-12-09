using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Subject22.Cinematics
{
    /// <summary>
    /// Records camera moves through the running game to numbered JPG frames, for the menu and trailer videos
    /// (Tools/make_videos.py turns them into MP4s). Added in Play mode by the editor tool
    /// Subject 22 > Record Menu Videos (World/Editor/MenuVideos.cs), which also holds the list of clips; it does
    /// nothing on its own and nothing in the game adds it.
    /// Game time is locked to the frame rate (Time.captureFramerate), so animals, wind, water and particles move at
    /// real speed in the video however slow the render is. Each frame is rendered as tiles x tiles pieces (an
    /// off-centre frustum each) to keep single renders small; the vignette is off while recording so the tiles
    /// don't each get one (the grade adds one later).
    /// </summary>
    public sealed class CinematicRecorder : MonoBehaviour
    {
        [Serializable]
        public class Clip
        {
            public string name;
            public float seconds = 2.5f;
            /// <summary>Camera path: eye and look-at point at the start (A) and the end (B). y is above the ground if <see cref="relative"/>.</summary>
            public Vector3 eyeA, eyeB, lookA, lookB;
            public bool relative = true;
            /// <summary>Orbit instead of a path: round <see cref="centre"/> at radius / height, from angle A to B (degrees).</summary>
            public bool orbit; public Vector3 centre; public float radius, height, angA, angB;
            /// <summary>Orbit round this object as it moves (an awake animal); centre.y is then the look height above it.</summary>
            public string follow;
            /// <summary>Hour of day at the start and the end (a time-lapse when they differ); -1 leaves the clock alone.</summary>
            public float hourA = -1f, hourB = -1f;
            public float fov = 50f, fovB = -1f;
            /// <summary>A light on the camera (caves, interiors).</summary>
            public bool lamp;
            /// <summary>Seconds of game time to let run, unrecorded, before the clip (animals settle, streaming).</summary>
            public float settle = 0.6f;
        }

        public List<Clip> clips = new List<Clip>();
        public string outDir;
        public int width = 1920, height = 1080, fps = 30, tiles = 2;
        public int jpgQuality = 94;

        public static bool Done { get; private set; }
        public static string Status { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Done = false; Status = ""; }

        Camera _cam;
        Transform _follow;
        bool _runInBackground;
        Light _lamp;
        RenderTexture _rt;
        Texture2D _tex;
        readonly List<Vignette> _vignettes = new List<Vignette>();
        readonly List<Camera> _disabled = new List<Camera>();

        IEnumerator Start()
        {
            Done = false;
            Time.captureFramerate = fps;
            // Keep recording when the editor is not the focused window (Play mode otherwise stops updating).
            _runInBackground = Application.runInBackground;
            Application.runInBackground = true;
            foreach (var v in FindObjectsByType<Volume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (v.sharedProfile != null && v.sharedProfile.TryGet(out Vignette vig) && vig.active) { _vignettes.Add(vig); vig.active = false; }
            // The game's own cameras still render to the screen: switch them off while recording (faster).
            foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (c.enabled && c.targetTexture == null) { c.enabled = false; _disabled.Add(c); }

            var go = new GameObject("__RecorderCam");
            go.transform.SetParent(transform, false);
            _cam = go.AddComponent<Camera>();
            _cam.enabled = false;
            _cam.nearClipPlane = 0.1f; _cam.farClipPlane = 4000f;
            var data = _cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            _lamp = go.AddComponent<Light>();
            _lamp.type = LightType.Point; _lamp.range = 22f; _lamp.intensity = 5f; _lamp.color = new Color(1f, 0.86f, 0.7f);
            _lamp.shadows = LightShadows.None; _lamp.enabled = false;
            _rt = new RenderTexture(width / tiles, height / tiles, 24) { antiAliasing = 4 };
            _tex = new Texture2D(width, height, TextureFormat.RGB24, false);

            for (int c = 0; c < clips.Count; c++)
            {
                var clip = clips[c];
                var dir = Path.Combine(outDir, clip.name);
                Directory.CreateDirectory(dir);
                foreach (var f in Directory.GetFiles(dir, "*.jpg")) File.Delete(f);
                _lamp.enabled = clip.lamp;
                _follow = string.IsNullOrEmpty(clip.follow) ? null : GameObject.Find(clip.follow)?.transform;
                // A followed animal may be hidden until its story beat (the cave bear until the ambush): show it.
                if (_follow != null) foreach (var r in _follow.GetComponentsInChildren<Renderer>(true)) r.enabled = true;

                int frames = Mathf.Max(2, Mathf.RoundToInt(clip.seconds * fps));
                int settle = Mathf.RoundToInt(clip.settle * fps);
                for (int i = -settle; i < frames; i++)
                {
                    float t = Mathf.Clamp01(i / (float)(frames - 1));
                    Pose(clip, t);
                    Keep();
                    yield return new WaitForEndOfFrame();
                    if (i < 0) continue;
                    Grab(Path.Combine(dir, $"{i:0000}.jpg"));
                    Status = $"{clip.name} ({c + 1}/{clips.Count}) frame {i + 1}/{frames}";
                }
            }
            Finish();
        }

        void Keep()
        {
            // Tutorial cards and the pause menu stop the clock: keep it running.
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        void Pose(Clip c, float t)
        {
            float e = t * t * (3f - 2f * t);            // smooth start and stop
            float m = Mathf.Lerp(t, e, 0.6f);          // ...but keep some drive through the middle
            Vector3 eye, look;
            if (c.orbit && _follow != null)
            {
                float a = Mathf.Lerp(c.angA, c.angB, m) * Mathf.Deg2Rad;
                var p = _follow.position;
                eye = Ground(new Vector3(p.x + Mathf.Cos(a) * c.radius, c.centre.y + c.height, p.z + Mathf.Sin(a) * c.radius));
                look = p + Vector3.up * c.centre.y;
            }
            else if (c.orbit)
            {
                float a = Mathf.Lerp(c.angA, c.angB, m) * Mathf.Deg2Rad;
                eye = c.centre + new Vector3(Mathf.Cos(a) * c.radius, c.height, Mathf.Sin(a) * c.radius);
                look = c.centre;
                if (c.relative) { eye = Ground(eye); look = Ground(look); }
            }
            else
            {
                eye = Vector3.Lerp(c.eyeA, c.eyeB, m);
                look = Vector3.Lerp(c.lookA, c.lookB, m);
                if (c.relative) { eye = Ground(eye); look = Ground(look); }
            }
            _cam.transform.position = eye;
            _cam.transform.rotation = Quaternion.LookRotation(look - eye, Vector3.up);
            _cam.fieldOfView = c.fovB > 0f ? Mathf.Lerp(c.fov, c.fovB, m) : c.fov;
            if (c.hourA >= 0f && Subject22.World.DayNightCycle.Instance != null)
            {
                float h = c.hourB >= 0f ? Mathf.Lerp(c.hourA, c.hourB, t) : c.hourA;
                Subject22.World.DayNightCycle.Instance.SkipTo(h);
            }
        }

        /// <summary>y of p is metres above the terrain under it.</summary>
        static Vector3 Ground(Vector3 p)
        {
            float best = float.MinValue;
            foreach (var terr in Terrain.activeTerrains)
            {
                var tp = terr.transform.position; var ts = terr.terrainData.size;
                if (p.x < tp.x || p.z < tp.z || p.x > tp.x + ts.x || p.z > tp.z + ts.z) continue;
                best = Mathf.Max(best, terr.SampleHeight(p) + tp.y);
            }
            return new Vector3(p.x, (best == float.MinValue ? 0f : best) + p.y, p.z);
        }

        void Grab(string path)
        {
            _cam.targetTexture = _rt;
            float n = _cam.nearClipPlane, top = n * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad), right = top * width / height;
            for (int ty = 0; ty < tiles; ty++)
                for (int tx = 0; tx < tiles; tx++)
                {
                    float l = -right + 2f * right * tx / tiles, b = -top + 2f * top * ty / tiles;
                    _cam.projectionMatrix = Matrix4x4.Frustum(l, l + 2f * right / tiles, b, b + 2f * top / tiles, n, _cam.farClipPlane);
                    _cam.Render();
                    RenderTexture.active = _rt;
                    _tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), tx * _rt.width, ty * _rt.height);
                    RenderTexture.active = null;
                }
            _cam.ResetProjectionMatrix();
            _cam.targetTexture = null;
            _tex.Apply(false);
            File.WriteAllBytes(path, _tex.EncodeToJPG(jpgQuality));
        }

        void Finish()
        {
            Time.captureFramerate = 0;
            Application.runInBackground = _runInBackground;
            foreach (var v in _vignettes) v.active = true;
            _vignettes.Clear();
            foreach (var c in _disabled) if (c != null) c.enabled = true;
            _disabled.Clear();
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            if (_tex != null) Destroy(_tex);
            Status = "done";
            Done = true;
        }

        void OnDestroy()
        {
            // Stopped early (Play mode ended): the vignette lives on the shared profile asset, so put it back.
            if (!Done) foreach (var v in _vignettes) if (v != null) v.active = true;
            Time.captureFramerate = 0;
        }
    }
}
