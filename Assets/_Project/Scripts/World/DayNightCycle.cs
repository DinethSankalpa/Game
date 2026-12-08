using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Dynamic day and night: turns the sun round the sky, changes its colour and strength, dims the ambient
    /// light and the haze at night (with a faint cold moonlight), and tells the ambience which bed to play.
    /// One game day = <see cref="dayMinutes"/> real minutes. Sleeping (<see cref="SkipTo"/>) jumps the clock.
    /// Lives on World_Root's Atmosphere (step 6, AudioBuilder) or anywhere in the scene; there should be one.
    /// </summary>
    public sealed class DayNightCycle : MonoBehaviour
    {
        [Tooltip("Real minutes for a full 24 h day.")]
        public float dayMinutes = 24f;
        [Tooltip("Hour of day at the start (GDD Act I: the hatch opens to noon glare).")]
        public float startHour = 11f;
        public Light sun;
        public Gradient sunColour;
        public float sunNoonIntensity = 1.6f;
        public float nightAmbient = 0.18f;

        public static DayNightCycle Instance { get; private set; }
        /// <summary>0-24.</summary>
        public float Hour { get; private set; }
        /// <summary>0 at full day, 1 at full night.</summary>
        public float Night { get; private set; }

        Light _moon;
        float _ambientDay = 1f, _reflDay = 1f;
        Color _fogDay;
        float _fogDensityDay;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
            Hour = startHour;
            if (sun == null)
            {
                var s = GameObject.Find("DirectionalLight_Sun") ?? GameObject.Find("Directional Light");
                if (s != null) sun = s.GetComponent<Light>();
            }
            if (sunColour == null || sunColour.colorKeys.Length < 2)
            {
                sunColour = new Gradient();
                sunColour.SetKeys(new[]
                {
                    new GradientColorKey(new Color(1f, 0.45f, 0.25f), 0f),     // sunrise / sunset
                    new GradientColorKey(new Color(1f, 0.85f, 0.65f), 0.25f),
                    new GradientColorKey(new Color(1f, 0.97f, 0.9f), 1f),      // noon
                }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            }
            _ambientDay = RenderSettings.ambientIntensity;
            _reflDay = RenderSettings.reflectionIntensity;
            _fogDay = RenderSettings.fogColor;
            _fogDensityDay = RenderSettings.fogDensity;
            if (sun != null) RenderSettings.sun = sun;

            var m = new GameObject("Moonlight");
            m.transform.SetParent(transform, false);
            _moon = m.AddComponent<Light>();
            _moon.type = LightType.Directional;
            _moon.color = new Color(0.55f, 0.65f, 0.9f);
            _moon.shadows = LightShadows.Soft;
            _moon.intensity = 0f;
            Apply();
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            RenderSettings.ambientIntensity = _ambientDay;
            RenderSettings.reflectionIntensity = _reflDay;
            RenderSettings.fogColor = _fogDay;
            RenderSettings.fogDensity = _fogDensityDay;
        }

        void Update()
        {
            Hour = Mathf.Repeat(Hour + 24f * Time.deltaTime / (Mathf.Max(0.1f, dayMinutes) * 60f), 24f);
            Apply();
        }

        /// <summary>Jump the clock forward to an hour (sleeping). Returns the hours skipped.</summary>
        public float SkipTo(float hour)
        {
            float skipped = Mathf.Repeat(hour - Hour, 24f);
            Hour = Mathf.Repeat(hour, 24f);
            Apply();
            return skipped;
        }

        void Apply()
        {
            // Sun angle: rises at 6, highest at 12, sets at 18.
            float t = (Hour - 6f) / 12f;                       // 0 at sunrise, 1 at sunset
            float elev = Mathf.Sin(t * Mathf.PI) * 62f;         // degrees above the horizon (negative at night)
            if (t < 0f || t > 1f) elev = -Mathf.Sin(Mathf.Repeat(t, 1f) * Mathf.PI) * 40f;
            float azim = 120f + t * 120f;
            float day = Mathf.Clamp01((elev + 4f) / 14f);       // fades over the last few degrees round the horizon
            Night = 1f - day;

            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(Mathf.Max(elev, -10f), azim, 0f);
                sun.intensity = sunNoonIntensity * day * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(elev / 40f));
                sun.color = sunColour.Evaluate(Mathf.Clamp01(elev / 45f));
                sun.enabled = day > 0.01f;
            }
            if (_moon != null)
            {
                _moon.transform.rotation = Quaternion.Euler(Mathf.Max(30f, -elev + 25f), azim + 180f, 0f);
                _moon.intensity = 0.22f * Night;
                _moon.enabled = Night > 0.01f;
            }
            RenderSettings.ambientIntensity = Mathf.Lerp(nightAmbient, _ambientDay, day);
            RenderSettings.reflectionIntensity = Mathf.Lerp(0.2f, _reflDay, day);
            RenderSettings.fogColor = Color.Lerp(new Color(0.05f, 0.06f, 0.09f), _fogDay, day);
        }
    }
}
