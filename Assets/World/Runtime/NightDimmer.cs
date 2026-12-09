using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Darkens an unlit renderer (the cloud band under island 3) at night, so it doesn't glow white in the dark.
    /// Follows DayNightCycle.Night through a property block on _BaseColor.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class NightDimmer : MonoBehaviour
    {
        [Tooltip("Brightness at full night (1 = as by day).")]
        public float nightBrightness = 0.12f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        Renderer _r;
        MaterialPropertyBlock _block;
        Color _day = Color.white;
        float _last = -1f;

        void Awake()
        {
            _r = GetComponent<Renderer>();
            _block = new MaterialPropertyBlock();
            var m = _r.sharedMaterial;
            if (m != null && m.HasProperty(BaseColor)) _day = m.GetColor(BaseColor);
        }

        void Update()
        {
            float night = BeaconBlink.NightAmount;
            if (Mathf.Abs(night - _last) < 0.01f) return;
            _last = night;
            var c = Color.Lerp(_day, _day * nightBrightness, night);
            c.a = _day.a;
            _r.GetPropertyBlock(_block);
            _block.SetColor(BaseColor, c);
            _r.SetPropertyBlock(_block);
        }
    }
}
