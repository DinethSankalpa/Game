using System.Collections.Generic;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Shared parts for the small ambient animals (TODO A7: <see cref="BirdFlock"/>, <see cref="FishSchool"/>,
    /// <see cref="RatScare"/>): stand-in models built from primitives at runtime (no colliders, no shadows for the
    /// tiny parts), their materials, and their calls generated in code. Swap in real models when they arrive
    /// (Docs/ASSETS_NEEDED.md lists the rats).
    /// </summary>
    public static class Critters
    {
        static readonly Dictionary<Color, Material> Mats = new Dictionary<Color, Material>();
        static AudioClip _squeak, _chirp;
        static Transform _player;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode()
        {
            Mats.Clear();
            _squeak = _chirp = null;
            _player = null;
        }

        /// <summary>The player, found once.</summary>
        public static Transform Player
        {
            get
            {
                if (_player == null)
                {
                    var fpc = Object.FindAnyObjectByType<Player.FirstPersonController>();
                    if (fpc != null) _player = fpc.transform;
                }
                return _player;
            }
        }

        public static Material Mat(Color c, float smooth = 0.25f)
        {
            if (Mats.TryGetValue(c, out var m) && m != null) return m;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(shader) { color = c, name = "Critter_" + ColorUtility.ToHtmlStringRGB(c) };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            Mats[c] = m;
            return m;
        }

        /// <summary>A primitive part under <paramref name="parent"/>, with no collider.</summary>
        public static Transform Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 size, Material mat, bool shadows = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = shadows;
            return go.transform;
        }

        /// <summary>An empty pivot under <paramref name="parent"/>.</summary>
        public static Transform Pivot(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        public static AudioSource Source(GameObject on, float minDistance, float maxDistance)
        {
            var a = on.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = minDistance;
            a.maxDistance = maxDistance;
            return a;
        }

        /// <summary>A rat's squeak: quick high chirps.</summary>
        public static AudioClip Squeak => _squeak ??= Make("Squeak", 0.45f, t =>
        {
            float s = 0f;
            for (int i = 0; i < 3; i++)
            {
                float u = t - i * 0.13f;
                if (u < 0f || u > 0.09f) continue;
                float hz = 3600f + 1400f * Mathf.Sin(u / 0.09f * Mathf.PI) - i * 250f;
                s += Mathf.Sin(u * 2f * Mathf.PI * hz) * Mathf.Sin(u / 0.09f * Mathf.PI);
            }
            return s * 0.35f;
        });

        /// <summary>A small bird's two-note call.</summary>
        public static AudioClip Chirp => _chirp ??= Make("Chirp", 0.5f, t =>
        {
            float s = 0f;
            for (int i = 0; i < 2; i++)
            {
                float u = t - i * 0.2f;
                if (u < 0f || u > 0.14f) continue;
                float hz = (i == 0 ? 2900f : 2400f) + 900f * (u / 0.14f);
                s += Mathf.Sin(u * 2f * Mathf.PI * hz) * Mathf.Sin(u / 0.14f * Mathf.PI) * (1f + 0.3f * Mathf.Sin(u * 2f * Mathf.PI * 40f));
            }
            return s * 0.25f;
        });

        static AudioClip Make(string name, float seconds, System.Func<float, float> wave)
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)rate), -1f, 1f);
            var clip = AudioClip.Create("Critter_" + name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>The ground or floor under a point (colliders only, triggers ignored).</summary>
        public static bool Floor(Vector3 above, float maxDrop, out float y)
        {
            if (Physics.Raycast(above, Vector3.down, out var hit, maxDrop, ~0, QueryTriggerInteraction.Ignore))
            {
                y = hit.point.y;
                return true;
            }
            y = above.y - maxDrop;
            return false;
        }
    }
}
