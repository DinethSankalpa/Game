using Subject22.Player;
using Subject22.World;
using UnityEngine;

namespace Subject22.Audio
{
    /// <summary>
    /// The 2D ambience beds round the player, mixed by time of day and where the player is:
    /// - day bed (birds/nature) by day, night bed (crickets) by night, both only outdoors
    /// - wind outdoors, stronger with height (loud on the mountain top), none in bunkers and caves
    /// - underwater ambience while diving
    /// "Indoors" = there's a roof over the player's head (bunker ceiling, cave rock, a building).
    /// Lives on the Player (step 6, AudioBuilder). Clips come from the SoundBank ("Amb.*").
    /// </summary>
    public sealed class AmbienceDirector : MonoBehaviour
    {
        AudioSource _day, _night, _wind, _under;
        PlayerTraversal _trav;
        float _indoor, _nextRoofCheck;

        void Start()
        {
            _trav = GetComponent<PlayerTraversal>();
            _day = Bed("Amb.Day");
            _night = Bed("Amb.Night");
            _wind = Bed("Amb.Wind");
            _under = Bed("Amb.Underwater");
        }

        AudioSource Bed(string key)
        {
            var clip = SoundBank.Pick(key);
            if (clip == null) return null;
            var go = new GameObject("Ambience_" + key);
            go.transform.SetParent(transform, false);
            var a = go.AddComponent<AudioSource>();
            a.clip = clip; a.loop = true; a.spatialBlend = 0f; a.volume = 0f; a.playOnAwake = false;
            Subject22.Settings.SoundMixer.Scripted(a);   // faded here; scaled by the Music volume below
            a.time = Random.Range(0f, Mathf.Max(0f, clip.length - 1f));
            a.Play();
            return a;
        }

        void Update()
        {
            if (Time.unscaledTime >= _nextRoofCheck)
            {
                _nextRoofCheck = Time.unscaledTime + 0.25f;
                var head = transform.position + Vector3.up * 1.7f;
                bool roof = Physics.Raycast(head, Vector3.up, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore) && !(hit.collider is TerrainCollider);
                _indoorTarget = roof ? 1f : 0f;
            }
            _indoor = Mathf.MoveTowards(_indoor, _indoorTarget, Time.unscaledDeltaTime * 1.5f);
            float outside = 1f - _indoor;
            float night = DayNightCycle.Instance != null ? DayNightCycle.Instance.Night : 0f;
            bool under = _trav != null && _trav.Underwater;
            float above = under ? 0.15f : 1f;

            float height = Mathf.Clamp01((transform.position.y - 20f) / 90f);
            Set(_day, 0.22f * (1f - night) * outside * above);
            Set(_night, 0.35f * night * outside * above);
            Set(_wind, (0.12f + 0.6f * height) * outside * above);
            Set(_under, under ? 0.7f : 0f);
        }

        float _indoorTarget;

        static void Set(AudioSource a, float target)
        {
            if (a == null) return;
            a.volume = Mathf.MoveTowards(a.volume, target * Subject22.Settings.GameSettings.Music, Time.unscaledDeltaTime * 0.5f);
        }
    }
}
