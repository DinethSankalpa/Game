using UnityEngine;

namespace Subject22.Player
{
    /// <summary>
    /// The player HUD (until the uGUI restyle, TODO U1): the current objective at the top left,
    /// health and stamina at the top right, and the aiming dot.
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

        void OnGUI()
        {
            if (stamina == null) return;
            Styles();
            // Small centre dot so the player can aim at things.
            DrawRect(new Rect(Screen.width * 0.5f - 2, Screen.height * 0.5f - 2, 4, 4), new Color(1f, 1f, 1f, 0.8f));
            if (!ShowVitals) return;
            if (!survivor) survivor = GetComponent<Survivor>();

            // ---- Top left: the current objective.
            var flow = Subject22.Story.StoryFlow.Current;
            string objective = flow != null && !string.IsNullOrEmpty(flow.Objective) ? flow.Objective : "Explore the island";
            string act = flow != null ? $"ACT {Roman(flow.Act)}" : "OBJECTIVE";
            // Measure exactly what's drawn (with the diamond) so a long objective wraps instead of being cut off.
            string line = "◆  " + objective;
            float ow = Mathf.Clamp(Screen.width * 0.32f, 300f, 420f);
            float oh = _objective.CalcHeight(new GUIContent(line), ow - 34f) + 32f;
            DrawRect(new Rect(16, 16, ow, oh), new Color(0f, 0f, 0f, 0.45f));
            DrawRect(new Rect(16, 16, 3, oh), new Color(0.95f, 0.75f, 0.3f, 0.95f));
            var head = new GUIStyle(_small) { alignment = TextAnchor.UpperLeft, fontStyle = FontStyle.Bold };
            head.normal.textColor = new Color(0.95f, 0.75f, 0.3f);
            GUI.Label(new Rect(28, 20, ow - 20, 16), act, head);
            GUI.Label(new Rect(28, 38, ow - 34, oh - 22), line, _objective);

            // ---- Top right: health and stamina.
            const float w = 230f, h = 10f;
            float x = Screen.width - w - 20f;
            float y = 22f;
            if (survivor)
            {
                Bar(x, y, w, h, survivor.Health / Mathf.Max(1f, survivor.Max), new Color(0.86f, 0.27f, 0.2f));
                GUI.Label(new Rect(x - 160, y - 4, 150, 18), "HEALTH", _small);
                GUI.Label(new Rect(x, y + h + 2, w, 18), $"{survivor.Health:0} / {survivor.Max:0}    LV {survivor.Level}", _small);
                y += 40f;
            }
            Bar(x, y, w, h, stamina.Normalized, stamina.IsExhausted ? new Color(0.85f, 0.3f, 0.2f) : new Color(0.95f, 0.78f, 0.25f));
            GUI.Label(new Rect(x - 160, y - 4, 150, 18), "STAMINA", _small);
            string stance = controller != null && controller.IsCrouching ? "crouched" : controller != null && controller.IsProne ? "prone" : "";
            GUI.Label(new Rect(x, y + h + 2, w, 18), stance + (Cursor.lockState != CursorLockMode.Locked ? "   click to look around" : "") + "    TAB  inventory", _small);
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
