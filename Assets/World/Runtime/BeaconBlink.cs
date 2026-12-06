using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Rhythmic blinking light for the island 3 lighthouse (Acts VI-VII).
    /// Story scripts call SetActive(true) when the player should see it.
    /// </summary>
    public class BeaconBlink : MonoBehaviour
    {
        public Light beaconLight;
        public Renderer glow;
        public bool enabledOnStart;
        [Tooltip("On/off pattern in seconds, repeated: on, off, on, off...")]
        public float[] pattern = { 0.4f, 0.4f, 0.4f, 1.6f };
        public float peakIntensity = 40f;

        private bool _active;
        private float _t;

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

        private void Apply(bool lit)
        {
            if (beaconLight != null) beaconLight.intensity = lit ? peakIntensity : 0f;
            if (glow != null) glow.enabled = lit;
        }
    }
}
