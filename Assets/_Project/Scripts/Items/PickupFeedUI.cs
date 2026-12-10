using System.Collections.Generic;
using Subject22.Story;
using Subject22.UI;
using UnityEngine;

namespace Subject22.Items
{
    /// <summary>
    /// First discoveries get an icon card. Other inventory changes use the compact pickup feed.
    /// </summary>
    public class PickupFeedUI : MonoBehaviour
    {
        [SerializeField] Inventory inventory;
        [SerializeField] float showSeconds = 3f;
        [SerializeField] int maxLines = 5;

        struct Line { public ItemDefinition Item; public string Text; public float Time; public bool Gain; public bool Discovery; }

        readonly List<Line> _lines = new List<Line>();
        readonly HashSet<string> _startingItems = new HashSet<string>();

        void Awake()
        {
            if (inventory == null) inventory = GetComponent<Inventory>();
        }

        void Start()
        {
            if (inventory == null) return;
            foreach (var item in inventory.Items.Keys)
                _startingItems.Add(item.Id);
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
            string flag = "item_discovered_" + item.Id;
            if (Muted || SaveGame.Restoring)
            {
                _lines.Clear();
                if (delta > 0 && item.IsUnique) StoryState.Set(flag);
                return;
            }
            if (delta > 0 && item.IsUnique && !_startingItems.Contains(item.Id) && !StoryState.Has(flag))
            {
                StoryState.Set(flag);
                Push(item, item.DisplayName, true, discovery: true);
                return;
            }
            string text = delta > 0 ? "+" + item.Describe(delta) : "-" + item.Describe(-delta);
            if (!item.IsUnique) text += $"   ({newCount})";
            Push(item, text, delta > 0);
        }

        void OnConsumed(ItemDefinition item) => Push(item, "Ate " + item.DisplayName, true);

        void Push(ItemDefinition item, string text, bool gain, bool discovery = false)
        {
            _lines.Add(new Line { Item = item, Text = text, Time = Time.time, Gain = gain, Discovery = discovery });
            if (_lines.Count > maxLines)
            {
                int oldChange = _lines.FindIndex(line => !line.Discovery);
                _lines.RemoveAt(oldChange >= 0 ? oldChange : 0);
            }
        }

        void OnGUI()
        {
            _lines.RemoveAll(l => Time.time - l.Time > showSeconds);
            if (_lines.Count == 0 || InventoryWheel.AnyOpen || TutorialCards.IsOpen) return;
            float S = Subject22.UI.HudStyle.S;
            var st = Subject22.UI.HudStyle.Style(Subject22.UI.HudStyle.BodyBold, 19f, TextAnchor.MiddleRight, false);
            float lineHeight = 30f * S;
            float y = Screen.height * 0.58f;
            float discoveryY = Screen.height * 0.51f;
            float right = Screen.width - 30f * S;
            foreach (var line in _lines)
            {
                float age = Time.time - line.Time;
                float alpha = Mathf.Clamp01((showSeconds - age) / 0.5f) * Mathf.Clamp01(age / 0.15f);
                float slide = (1f - Mathf.Clamp01(age / 0.2f)) * 30f * S;
                if (line.Discovery)
                {
                    discoveryY += DrawDiscovery(line, discoveryY + slide * 0.35f, S, alpha) + 4f * S;
                    continue;
                }
                var size = st.CalcSize(new GUIContent(line.Text));
                var band = new Rect(right - size.x - 60f * S + slide, y, size.x + 70f * S, lineHeight);
                Subject22.UI.HudStyle.Draw(band, Subject22.UI.HudStyle.Band, new Color(0f, 0f, 0f, 0.45f * alpha));
                var icon = new Rect(right - size.x - 28f * S + slide, y + (lineHeight - 18f * S) * 0.5f, 18f * S, 18f * S);
                if (!HudStyle.DrawItemIcon(icon, line.Item, alpha: alpha))
                {
                    float d = 10f * S;
                    HudStyle.Draw(new Rect(icon.center.x - d * 0.5f, icon.center.y - d * 0.5f, d, d), HudStyle.Diamond,
                        line.Gain ? new Color(1f, 0.78f, 0.1f, alpha) : new Color(0.92f, 0.3f, 0.2f, alpha));
                }
                Subject22.UI.HudStyle.Text(new Rect(right - size.x - 4f + slide, y, size.x + 4f, lineHeight), line.Text, st,
                    line.Gain ? Subject22.UI.HudStyle.Cream : new Color(1f, 0.65f, 0.55f), alpha);
                y += lineHeight + 4f * S;
            }
        }

        static float DrawDiscovery(Line line, float y, float scale, float alpha)
        {
            var label = HudStyle.Style(HudStyle.BodyBold, 20f, TextAnchor.MiddleLeft);
            float width = Mathf.Clamp(label.CalcSize(new GUIContent(line.Text)).x + 76f * scale, 195f * scale, 305f * scale);
            float height = Mathf.Max(44f * scale, HudStyle.Height(line.Text, label, width - 71f * scale) + 12f * scale);
            var card = new Rect((Screen.width - width) * 0.5f, y, width, height);
            HudStyle.Fill(card, new Color(0.065f, 0.06f, 0.055f, 0.94f * alpha));
            HudStyle.Fill(new Rect(card.x, card.y, 2f * scale, height), new Color(HudStyle.Gold.r, HudStyle.Gold.g, HudStyle.Gold.b, alpha));
            var artwork = new Rect(card.x + 12f * scale, card.center.y - 15f * scale, 30f * scale, 30f * scale);
            if (!HudStyle.DrawItemIcon(artwork, line.Item, alpha: alpha))
                HudStyle.Draw(new Rect(artwork.center.x - 5f * scale, artwork.center.y - 5f * scale, 10f * scale, 10f * scale),
                    HudStyle.Diamond, new Color(1f, 1f, 1f, alpha));
            HudStyle.Text(new Rect(card.x + 53f * scale, card.y, width - 66f * scale, height), line.Text, label, HudStyle.Cream, alpha);
            return height;
        }
    }
}
