using UnityEngine;

namespace Subject22.World
{
    /// <summary>Makes a light flicker like a fire (intensity and a little range), smoothly, with noise.</summary>
    [RequireComponent(typeof(Light))]
    public sealed class FireFlicker : MonoBehaviour
    {
        public float baseIntensity = 2.2f;
        public float flicker = 0.9f;
        public float speed = 7f;

        Light _light;
        float _range, _seed;

        void Awake()
        {
            _light = GetComponent<Light>();
            _range = _light.range;
            _seed = Random.value * 100f;
        }

        void Update()
        {
            float t = Time.time * speed + _seed;
            float n = Mathf.PerlinNoise(t, 0.37f) - 0.5f;
            _light.intensity = baseIntensity + n * flicker * 2f;
            _light.range = _range * (1f + n * 0.12f);
        }
    }
}
