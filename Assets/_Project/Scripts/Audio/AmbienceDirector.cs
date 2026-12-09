using Subject22.Player;
using Subject22.World;
using UnityEngine;

namespace Subject22.Audio
{
    /// <summary>
    /// The 2D ambience beds round the player, mixed by time of day and where the player is:
    /// - day bed (birds/nature) by day, night bed (crickets) by night
    /// - wind, stronger with height (loud on the mountain top)
    /// - underwater ambience while diving
    /// Under a roof (a building) the beds keep playing, quieter and muffled (play-test: they stopped dead in a house).
    /// Underground (bunkers and caves, under the terrain) they fade out.
    /// Lives on the Player (step 6, AudioBuilder). Clips come from the SoundBank ("Amb.*").
    /// </summary>
    public sealed class AmbienceDirector : MonoBehaviour
    {
        /// <summary>How loud the outdoor beds are under a roof, and their muffled top end (Hz).</summary>
        const float IndoorLevel = 0.35f, IndoorCutoff = 900f;

        AudioSource _day, _night, _wind, _under;
        PlayerTraversal _trav;
        float _indoor, _underground, _nextRoofCheck;
        float _indoorTarget, _undergroundTarget;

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
            if (key != "Amb.Underwater") go.AddComponent<AudioLowPassFilter>().cutoffFrequency = 22000f;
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
                _undergroundTarget = Underground(head) ? 1f : 0f;
            }
            _indoor = Mathf.MoveTowards(_indoor, _indoorTarget, Time.unscaledDeltaTime * 1.5f);
            _underground = Mathf.MoveTowards(_underground, _undergroundTarget, Time.unscaledDeltaTime * 1.0f);
            float outside = Mathf.Lerp(1f, IndoorLevel, _indoor) * (1f - _underground);
            float cutoff = Mathf.Lerp(22000f, IndoorCutoff, _indoor * _indoor);
            Muffle(_day, cutoff); Muffle(_night, cutoff); Muffle(_wind, cutoff);
            float night = DayNightCycle.Instance != null ? DayNightCycle.Instance.Night : 0f;
            bool under = _trav != null && _trav.Underwater;
            float above = under ? 0.15f : 1f;

            float height = Mathf.Clamp01((transform.position.y - 20f) / 90f);
            Set(_day, 0.22f * (1f - night) * outside * above);
            Set(_night, 0.35f * night * outside * above);
            Set(_wind, (0.12f + 0.6f * height) * outside * above);
            Set(_under, under ? 0.7f : 0f);
        }

        /// <summary>Under the terrain (a cave or a bunker): the head is well below the ground above it.</summary>
        static bool Underground(Vector3 head)
        {
            foreach (var t in Terrain.activeTerrains)
            {
                var d = t.terrainData;
                var o = t.transform.position;
                if (head.x < o.x || head.z < o.z || head.x > o.x + d.size.x || head.z > o.z + d.size.z) continue;
                return t.SampleHeight(head) + o.y > head.y + 1.5f;
            }
            return false;
        }

        static void Muffle(AudioSource a, float cutoff)
        {
            if (a == null) return;
            var f = a.GetComponent<AudioLowPassFilter>();
            if (f != null) f.cutoffFrequency = cutoff;
        }

        static void Set(AudioSource a, float target)
        {
            if (a == null) return;
            a.volume = Mathf.MoveTowards(a.volume, target * Subject22.Settings.GameSettings.Music, Time.unscaledDeltaTime * 0.5f);
        }
    }
}
