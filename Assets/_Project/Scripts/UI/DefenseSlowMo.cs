using Subject22.Combat;
using UnityEngine;

namespace Subject22.UI
{
    /// <summary>
    /// After a parry or dodge that beat a real attack: a short slow-motion moment with the screen corners
    /// darkened and blurred inwards (like a perfect parry in AC Shadows), and a small hint. The attacker staggers on a
    /// parry (Creature). Lives on the Player (step 6).
    /// </summary>
    public sealed class DefenseSlowMo : MonoBehaviour
    {
        [SerializeField] float slowScale = 0.3f;
        [SerializeField] float seconds = 0.7f;

        float _until, _start;
        Texture2D _vignette;
        string _label;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTime() => Time.timeScale = 1f;

        void OnEnable() => PlayerCombat.PerfectDefense += OnDefense;
        void OnDisable() { PlayerCombat.PerfectDefense -= OnDefense; if (Time.unscaledTime < _until) Time.timeScale = 1f; }

        void OnDefense(AttackOutcome outcome)
        {
            if (InventoryWheel.AnyOpen) return;
            _start = Time.unscaledTime;
            _until = _start + seconds;
            _label = outcome == AttackOutcome.Parried ? "PARRY" : "DODGE";
            Time.timeScale = slowScale;
        }

        void Update()
        {
            if (_until <= 0f) return;
            if (Time.unscaledTime >= _until)
            {
                _until = 0f;
                if (!InventoryWheel.AnyOpen) Time.timeScale = 1f;
                return;
            }
            // Ease back to full speed over the last third.
            float t = (Time.unscaledTime - _start) / seconds;
            Time.timeScale = Mathf.Lerp(slowScale, 1f, Mathf.Clamp01((t - 0.66f) / 0.34f));
        }

        void OnGUI()
        {
            if (_until <= 0f) return;
            if (_vignette == null) _vignette = MakeVignette();
            float t = (Time.unscaledTime - _start) / seconds;
            float a = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _vignette);
            var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22, fontStyle = FontStyle.Bold };
            st.normal.textColor = new Color(0.98f, 0.85f, 0.45f, a);
            GUI.Label(new Rect(0, Screen.height * 0.62f, Screen.width, 30), _label, st);
            GUI.color = old;
        }

        static Texture2D MakeVignette()
        {
            const int w = 128, h = 72;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    float a = Mathf.SmoothStep(0.35f, 1f, d) * 0.85f;
                    tex.SetPixel(x, y, new Color(0.02f, 0.02f, 0.03f, a));
                }
            tex.Apply();
            return tex;
        }
    }
}
