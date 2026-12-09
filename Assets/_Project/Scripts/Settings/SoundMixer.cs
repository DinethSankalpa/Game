using System.Collections.Generic;
using UnityEngine;

namespace Subject22.Settings
{
    /// <summary>
    /// Applies the Options volumes without an AudioMixer: Master is the listener volume; Effects scales every
    /// AudioSource it finds (it remembers each source's own volume the first time it sees it). Sources whose
    /// volume a script fades itself (ambience beds, the heartbeat, floor creaks, the act drum) are registered with
    /// <see cref="Scripted"/> and their scripts multiply by GameSettings.Music or Effects instead.
    /// Created automatically when a scene loads; nothing has to be placed in the scene.
    /// </summary>
    public sealed class SoundMixer : MonoBehaviour
    {
        static readonly HashSet<AudioSource> _scripted = new HashSet<AudioSource>();
        readonly Dictionary<AudioSource, float> _base = new Dictionary<AudioSource, float>();
        float _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => _scripted.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindFirstObjectByType<SoundMixer>() != null) return;
            var go = new GameObject("__SoundMixer");
            DontDestroyOnLoad(go);
            go.AddComponent<SoundMixer>();
        }

        /// <summary>This source's volume is set by its own script (which applies the volume settings itself).</summary>
        public static void Scripted(AudioSource s) { if (s != null) _scripted.Add(s); }

        void OnEnable() => GameSettings.Changed += Apply;
        void OnDisable() => GameSettings.Changed -= Apply;

        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            Apply();
        }

        void Apply()
        {
            AudioListener.volume = GameSettings.Master;
            float fx = GameSettings.Effects;
            foreach (var s in FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (_scripted.Contains(s)) continue;
                if (!_base.TryGetValue(s, out var v)) { v = s.volume; _base[s] = v; }
                s.volume = v * fx;
            }
            // Forget destroyed sources.
            if (_base.Count > 512)
            {
                var dead = new List<AudioSource>();
                foreach (var k in _base.Keys) if (k == null) dead.Add(k);
                foreach (var k in dead) _base.Remove(k);
            }
        }
    }
}
