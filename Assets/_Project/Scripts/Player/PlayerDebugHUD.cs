using UnityEngine;

namespace Subject22.Player
{
    /// <summary>
    /// The player HUD: health, stamina and breath at the top right (icon, thin bar, value; HudStyle), a red pulsing
    /// vignette when health is critical and a short red flash on each hit, and the aiming dot. The objective is drawn
    /// by Progress/Objectives.
    /// </summary>
    public class PlayerDebugHUD : MonoBehaviour
    {
        [SerializeField] PlayerStamina stamina;
        [SerializeField] FirstPersonController controller;

        Texture2D _pixel;
        Survivor survivor;

        /// <summary>Hide the vitals until the story reveals them (Act I: after eating the first ration).</summary>
        public bool ShowVitals { get; set; } = true;

        void Awake()
        {
            if (stamina == null) stamina = GetComponent<PlayerStamina>();
            if (controller == null) controller = GetComponent<FirstPersonController>();
            _pixel = Texture2D.whiteTexture;
        }

        GUIStyle _label, _small, _objective;

        void Styles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            _label.normal.textColor = new Color(0.93f, 0.91f, 0.86f);
            _small = new GUIStyle(_label) { fontSize = 11, fontStyle = FontStyle.Normal };
            _small.normal.textColor = new Color(0.8f, 0.78f, 0.72f);
            _objective = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, alignment = TextAnchor.UpperLeft };
            _objective.normal.textColor = new Color(0.96f, 0.94f, 0.88f);
        }

        float _lastHealth = -1f, _hitAt = -99f, _ghost = 1f;
        PlayerTraversal _trav;

        void OnGUI()
        {
            if (stamina == null) return;
            Styles();
            if (!survivor) survivor = GetComponent<Survivor>();
            if (_trav == null) _trav = GetComponent<PlayerTraversal>();
            float S = Subject22.UI.HudStyle.S;

            // ---- Critical health: a red, pulsing vignette (and a short flash on every hit).
            if (survivor)
            {
                float hp = survivor.Health / Mathf.Max(1f, survivor.Max);
                if (_lastHealth >= 0f && survivor.Health < _lastHealth - 0.5f) _hitAt = Time.unscaledTime;
                _lastHealth = survivor.Health;
                _ghost = Mathf.MoveTowards(Mathf.Max(_ghost, hp), hp, Time.unscaledDeltaTime * 0.35f);
                // Only below 20% health (playtest: the red edge showed far too early). Above that, no red at all.
                bool low = hp < 0.2f;
                float crit = low ? Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(0.2f, 0.05f, hp)) : 0f;
                float beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(5f, 9f, crit));
                float flash = low ? Mathf.Clamp01(1f - (Time.unscaledTime - _hitAt) / 0.45f) : 0f;
                float a = Mathf.Max(crit * (0.55f + 0.3f * beat), flash * 0.6f);
                if (a > 0.01f && !survivor.Recovering)
                {
                    var full = new Rect(0, 0, Screen.width, Screen.height);
                    Subject22.UI.HudStyle.Draw(full, Subject22.UI.HudStyle.Vignette, new Color(0.55f, 0.02f, 0.01f, a));
                    if (crit > 0f) Subject22.UI.HudStyle.Fill(full, new Color(0.35f, 0.02f, 0f, crit * 0.12f));
                }
            }

            // Small centre dot so the player can aim at things.
            DrawRect(new Rect(Screen.width * 0.5f - 2, Screen.height * 0.5f - 2, 4, 4), new Color(1f, 1f, 1f, 0.8f));
            if (!ShowVitals || Subject22.UI.InventoryWheel.AnyOpen) return;

            // The objective is drawn by Progress/Objectives (top left).

            // ---- Top right: health, stamina and (under water) breath: an icon, a thin bar and the value.
            float w = 280f * S, h = Mathf.Max(6f, 9f * S), icon = 26f * S, gap = 42f * S;   // play-test: bigger
            float x = Screen.width - w - 32f * S, y = 36f * S;
            var num = Subject22.UI.HudStyle.Style(Subject22.UI.HudStyle.Label, 20f, TextAnchor.MiddleRight, false);
            var tag = Subject22.UI.HudStyle.Style(Subject22.UI.HudStyle.Label, 17f, TextAnchor.MiddleLeft, false);
            if (survivor)
            {
                float hp = survivor.Health / Mathf.Max(1f, survivor.Max);
                bool low = hp < 0.35f;
                float pulse = low ? 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 8f) : 1f;
                var col = low ? Subject22.UI.HudStyle.Danger : new Color(0.93f, 0.9f, 0.84f);
                Row(x, y, w, h, icon, Subject22.UI.HudStyle.Heart, new Color(col.r, col.g, col.b, pulse), hp, col, $"{survivor.Health:0}", num, _ghost);
                Subject22.UI.HudStyle.Text(new Rect(x, y - 26f * S, w, 21f * S), $"LV {survivor.Level}", tag, Subject22.UI.HudStyle.Gold);
                y += gap;
            }
            var stCol = stamina.IsExhausted ? Subject22.UI.HudStyle.Danger : Subject22.UI.HudStyle.Gold;
            Row(x, y, w, h, icon, Subject22.UI.HudStyle.Bolt, stCol, stamina.Normalized, stCol, $"{stamina.Normalized * 100f:0}", num, -1f);
            y += gap;
            if (_trav != null && _trav.Underwater)
            {
                float br = _trav.BreathLeft / 25f;
                var bc = br < 0.3f ? Subject22.UI.HudStyle.Danger : new Color(0.45f, 0.8f, 1f);
                Row(x, y, w, h, icon, Subject22.UI.HudStyle.Drop, bc, br, bc, $"{_trav.BreathLeft:0}s", num, -1f);
                y += gap;
            }
            string stance = controller != null && controller.IsCrouching ? "CROUCHED" : controller != null && controller.IsProne ? "PRONE" : "";
            if (stance.Length > 0) Subject22.UI.HudStyle.Text(new Rect(x, y - 8f * S, w, 16f * S), stance, tag, Subject22.UI.HudStyle.Dim);
        }

        static void Row(float x, float y, float w, float h, float icon, Texture2D tex, Color iconCol, float t, Color fill, string value, GUIStyle num, float ghost)
        {
            float S = Subject22.UI.HudStyle.S;
            Subject22.UI.HudStyle.Draw(new Rect(x - icon - 10f * S, y + h * 0.5f - icon * 0.5f, icon, icon), tex, iconCol);
            Subject22.UI.HudStyle.Bar(new Rect(x, y, w, h), t, fill, 1f, ghost);
            Subject22.UI.HudStyle.Text(new Rect(x - 120f * S, y + h + 2f * S, w + 120f * S, 21f * S), value, num, Subject22.UI.HudStyle.Cream, 0.85f);
        }

        void Bar(float x, float y, float w, float h, float t, Color c)
        {
            DrawRect(new Rect(x - 2, y - 2, w + 4, h + 4), new Color(0f, 0f, 0f, 0.6f));
            DrawRect(new Rect(x, y, w * Mathf.Clamp01(t), h), c);
        }

        static string Roman(int n) => n switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", 7 => "VII", _ => n.ToString() };

        void DrawRect(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _pixel);
            GUI.color = old;
        }
    }
}
