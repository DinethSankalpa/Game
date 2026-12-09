using System.Collections.Generic;
using UnityEngine;

namespace Subject22.Items
{
    /// <summary>
    /// Short "+5 Wood" / "-20 Wire" lines on the right of the screen when the inventory changes.
    /// IMGUI for now; replace with the real HUD later.
    /// </summary>
    public class PickupFeedUI : MonoBehaviour
    {
        [SerializeField] Inventory inventory;
        [SerializeField] float showSeconds = 3f;
        [SerializeField] int maxLines = 5;

        struct Line { public string Text; public float Time; public bool Gain; }

        readonly List<Line> _lines = new List<Line>();

        void Awake()
        {
            if (inventory == null) inventory = GetComponent<Inventory>();
        }

        void OnEnable()
        {
            if (inventory == null) return;
            inventory.Changed += OnChanged;
            inventory.Consumed += OnConsumed;
        }

        void OnDisable()
        {
            if (inventory == null) return;
            inventory.Changed -= OnChanged;
            inventory.Consumed -= OnConsumed;
        }

        /// <summary>True while a save is loaded: the restored bag isn't news.</summary>
        public static bool Muted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetMuted() => Muted = false;

        void OnChanged(ItemDefinition item, int newCount, int delta)
        {
            if (Muted) return;
            string text = delta > 0 ? "+" + item.Describe(delta) : "-" + item.Describe(-delta);
            if (!item.IsUnique) text += $"   ({newCount})";
            Push(text, delta > 0);
        }

        void OnConsumed(ItemDefinition item) => Push("Ate " + item.DisplayName, true);

        void Push(string text, bool gain)
        {
            _lines.Add(new Line { Text = text, Time = Time.time, Gain = gain });
            if (_lines.Count > maxLines) _lines.RemoveAt(0);
        }

        void OnGUI()
        {
            _lines.RemoveAll(l => Time.time - l.Time > showSeconds);
            if (_lines.Count == 0) return;
            float S = Subject22.UI.HudStyle.S;
            var st = Subject22.UI.HudStyle.Style(Subject22.UI.HudStyle.BodyBold, 19f, TextAnchor.MiddleRight, false);
            float lineHeight = 30f * S;
            float y = Screen.height * 0.58f;
            float right = Screen.width - 30f * S;
            foreach (var line in _lines)
            {
                float age = Time.time - line.Time;
                float alpha = Mathf.Clamp01((showSeconds - age) / 0.5f) * Mathf.Clamp01(age / 0.15f);
                float slide = (1f - Mathf.Clamp01(age / 0.2f)) * 30f * S;
                var size = st.CalcSize(new GUIContent(line.Text));
                var band = new Rect(right - size.x - 60f * S + slide, y, size.x + 70f * S, lineHeight);
                Subject22.UI.HudStyle.Draw(band, Subject22.UI.HudStyle.Band, new Color(0f, 0f, 0f, 0.45f * alpha));
                // A small gold (gain) or red (loss) diamond before the text.
                float d = 10f * S;
                Subject22.UI.HudStyle.Draw(new Rect(right - size.x - 22f * S + slide, y + lineHeight * 0.5f - d * 0.5f, d, d), Subject22.UI.HudStyle.Diamond,
                    line.Gain ? new Color(1f, 0.78f, 0.1f, alpha) : new Color(0.92f, 0.3f, 0.2f, alpha));
                Subject22.UI.HudStyle.Text(new Rect(right - size.x - 4f + slide, y, size.x + 4f, lineHeight), line.Text, st,
                    line.Gain ? Subject22.UI.HudStyle.Cream : new Color(1f, 0.65f, 0.55f), alpha);
                y += lineHeight + 4f * S;
            }
        }
    }
}
