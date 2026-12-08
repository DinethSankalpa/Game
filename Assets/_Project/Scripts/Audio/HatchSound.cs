using Subject22.Interaction;
using UnityEngine;

namespace Subject22.Audio
{
    /// <summary>Plays the metal door sound when the Openable on this object opens or closes (bunker hatches).</summary>
    [RequireComponent(typeof(Openable))]
    public sealed class HatchSound : MonoBehaviour
    {
        AudioSource _src;

        void Awake()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.spatialBlend = 1f;
            _src.minDistance = 2f;
            _src.maxDistance = 25f;
            var o = GetComponent<Openable>();
            o.OnOpened.AddListener(() => Play(1f));
            o.OnClosed.AddListener(() => Play(0.8f));
        }

        void Play(float volume)
        {
            var clip = SoundBank.Pick("World.MetalDoor");
            if (clip != null) _src.PlayOneShot(clip, volume);
        }
    }
}
