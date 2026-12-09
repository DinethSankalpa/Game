using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Rhythmic blinking light for the island 3 lighthouse (Act VII).
    /// Story scripts call SetActive(true) when the player should see it (LighthouseEnding: the binoculars).
    /// MAP_LAYOUT: the far light is for the night. By day it is only a small, dim glint (still there for the
    /// binoculars beat, which may be played in daylight); at night the light is on and the halo is big enough
    /// to read from the gallery ~800 m away. Follows DayNightCycle.Night; full night without a cycle.
    /// </summary>
    public class BeaconBlink : MonoBehaviour
    {
        public Light beaconLight;
        public Renderer glow;
        [Tooltip("The beam turned on island 2, shown while lit at night.")]
        public Renderer beam;
        public bool enabledOnStart;
        [Tooltip("On/off pattern in seconds, repeated: on, off, on, off...")]
        public float[] pattern = { 0.4f, 0.4f, 0.4f, 1.6f };
        public float peakIntensity = 40f;
        [Tooltip("Size of the glow by day (fraction of its built size) and at night (multiple of it).")]
        public float dayGlowScale = 0.5f;
        public float nightGlowScale = 3f;

        private bool _active;
        private bool _lit;
        private float _t;
        private Vector3 _glowSize;

        public bool Active => _active;

        private void Awake()
        {
            if (glow != null) _glowSize = glow.transform.localScale;
        }

        private void Start() => SetActive(enabledOnStart);

        public void SetActive(bool on)
        {
            _active = on;
            _t = 0f;
            Apply(false);
        }

        private void Update()
        {
            if (!_active || pattern == null || pattern.Length == 0) return;
            float total = 0f;
            foreach (var p in pattern) total += p;
            _t = (_t + Time.deltaTime) % total;
            float acc = 0f;
            for (int i = 0; i < pattern.Length; i++)
            {
                acc += pattern[i];
                if (_t < acc) { Apply(i % 2 == 0); return; }
            }
        }

        /// <summary>0 by day, 1 at night.</summary>
        public static float NightAmount => DayNightCycle.Instance != null ? DayNightCycle.Instance.Night : 1f;

        private void Apply(bool lit)
        {
            _lit = lit;
            float night = NightAmount;
            if (beaconLight != null)
            {
                beaconLight.intensity = lit ? peakIntensity * night : 0f;
                beaconLight.enabled = lit && night > 0.01f;
            }
            if (glow != null)
            {
                glow.enabled = lit;
                if (_glowSize == Vector3.zero) _glowSize = glow.transform.localScale;
                glow.transform.localScale = _glowSize * Mathf.Lerp(dayGlowScale, nightGlowScale, night);
            }
            if (beam != null) beam.enabled = lit && night > 0.3f;
        }
    }
}
