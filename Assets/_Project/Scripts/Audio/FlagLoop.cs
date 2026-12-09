using Subject22.Story;
using UnityEngine;

namespace Subject22.Audio
{
    /// <summary>
    /// A 3D sound loop that starts once a story flag is set and keeps running (the church generator after the
    /// player starts it). The clip comes from the sound bank by key, so the sound can be changed without
    /// touching the scene. Placed by the world build (BodiesBuilder, step 6).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class FlagLoop : MonoBehaviour
    {
        public string flag;
        public string bankKey = "World.Generator";
        [Range(0f, 1f)] public float volume = 0.7f;

        AudioSource _src;
        float _next;

        void Awake()
        {
            _src = GetComponent<AudioSource>();
            _src.loop = true;
            _src.playOnAwake = false;
            _src.spatialBlend = 1f;
            _src.rolloffMode = AudioRolloffMode.Linear;
            _src.minDistance = 2f;
            _src.maxDistance = 28f;
            _src.volume = volume;
        }

        void Update()
        {
            if (Time.time < _next) return;
            _next = Time.time + 0.5f;
            bool on = string.IsNullOrEmpty(flag) || StoryState.Has(flag);
            if (on && !_src.isPlaying)
            {
                if (_src.clip == null) _src.clip = SoundBank.Pick(bankKey);
                if (_src.clip == null) return;
                _src.time = Random.Range(0f, Mathf.Max(0f, _src.clip.length - 1f));
                _src.Play();
            }
            else if (!on && _src.isPlaying) _src.Stop();
        }
    }
}
