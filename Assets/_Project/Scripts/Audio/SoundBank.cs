using System;
using System.Collections.Generic;
using UnityEngine;

namespace Subject22.Audio
{
    /// <summary>
    /// The recorded sounds (Assets/Audio/Sounds), by key, e.g. "Wolf.Alert", "Combat.Swing", "Player.Splash".
    /// Code asks <see cref="Pick"/> for a key and gets one of its clips at random, or null when there is none,
    /// in which case it falls back to its generated sound (AnimalVoices, CombatSounds). The asset lives at
    /// Resources/SoundBank and is filled by the world build (step 6, AudioBuilder).
    /// </summary>
    [CreateAssetMenu(menuName = "Subject 22/Sound Bank", fileName = "SoundBank")]
    public sealed class SoundBank : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string key;
            public AudioClip[] clips;
        }

        [SerializeField] List<Entry> entries = new List<Entry>();

        static SoundBank _instance;
        Dictionary<string, AudioClip[]> _map;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() { _instance = null; }

        static SoundBank Instance => _instance != null ? _instance : (_instance = Resources.Load<SoundBank>("SoundBank"));

        public void Set(List<Entry> list) { entries = list; _map = null; }

        /// <summary>A random clip for the key, or null.</summary>
        public static AudioClip Pick(string key)
        {
            var bank = Instance;
            if (bank == null) return null;
            if (bank._map == null)
            {
                bank._map = new Dictionary<string, AudioClip[]>();
                foreach (var e in bank.entries) if (!string.IsNullOrEmpty(e.key) && e.clips != null && e.clips.Length > 0) bank._map[e.key] = e.clips;
            }
            if (!bank._map.TryGetValue(key, out var clips)) return null;
            var c = clips[UnityEngine.Random.Range(0, clips.Length)];
            return c != null ? c : null;
        }
    }
}
