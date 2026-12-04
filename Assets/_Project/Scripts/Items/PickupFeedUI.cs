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
        GUIStyle _style;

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

        void OnChanged(ItemDefinition item, int newCount, int delta)
        {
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
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fontSize = Mathf.RoundToInt(Screen.height / 50f), fontStyle = FontStyle.Bold };

            float lineHeight = _style.fontSize * 1.6f;
            float y = Screen.height * 0.6f;
            var old = GUI.color;
            foreach (var line in _lines)
            {
                float age = Time.time - line.Time;
                float alpha = Mathf.Clamp01((showSeconds - age) / 0.5f); // fade out over the last half second
                var rect = new Rect(Screen.width - 420f, y, 400f, lineHeight);
                GUI.color = new Color(0f, 0f, 0f, 0.7f * alpha);
                GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), line.Text, _style);
                GUI.color = line.Gain ? new Color(1f, 0.92f, 0.6f, alpha) : new Color(1f, 0.6f, 0.5f, alpha);
                GUI.Label(rect, line.Text, _style);
                y += lineHeight;
            }
            GUI.color = old;
        }
    }
}
