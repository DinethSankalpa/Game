using Subject22.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.UI
{
    /// <summary>
    /// The Options screen (IMGUI), shared by the start menu and the pause menu: CONTROLS (click an action, then
    /// press a key; Esc cancels; a key already in use swaps with it) and AUDIO (Master, Music and ambience,
    /// Effects, mouse sensitivity). Settings are saved at once (GameSettings / PlayerPrefs).
    /// Call <see cref="Draw"/> from OnGUI; it returns false when the player backs out.
    /// </summary>
    public sealed class OptionsPanel
    {
        int _tab;                 // 0 controls, 1 audio
        int _capture = -1;        // index into GameSettings.Defaults waiting for a key
        int _drag = -1;           // slider being dragged
        int _hover = -1, _hoverNow = -1;
        float _scroll;

        public bool Capturing => _capture >= 0;
        public System.Action<bool> Sound;   // true = click, false = hover tick

        public void Reset() { _tab = 0; _capture = -1; _drag = -1; _scroll = 0f; }

        /// <summary>Draws the panel in r. Returns false when the player leaves it (Esc or BACK).</summary>
        public bool Draw(Rect r)
        {
            float S = HudStyle.S;
            var e = Event.current;
            if (e.type == EventType.Layout) _hoverNow = -1;

            HudStyle.Fill(r, new Color(0.03f, 0.035f, 0.04f, 0.86f));
            HudStyle.Fill(new Rect(r.x, r.y, r.width, 2f * S), new Color(HudStyle.Gold.r, HudStyle.Gold.g, HudStyle.Gold.b, 0.8f));

            var head = HudStyle.Style(HudStyle.Title, 40f, TextAnchor.MiddleLeft, false);
            HudStyle.Text(new Rect(r.x + 40f * S, r.y + 18f * S, r.width, 50f * S), "OPTIONS", head, HudStyle.Cream);

            // Tabs.
            var tabStyle = HudStyle.Style(HudStyle.Label, 24f, TextAnchor.MiddleCenter, false);
            string[] tabs = { "CONTROLS", "AUDIO & MOUSE" };
            float tx = r.x + 40f * S, ty = r.y + 80f * S;
            for (int i = 0; i < tabs.Length; i++)
            {
                float w = tabStyle.CalcSize(new GUIContent(tabs[i])).x + 30f * S;
                var tr = new Rect(tx, ty, w, 40f * S);
                bool on = _tab == i;
                if (Hover(tr, 100 + i) && Click(tr)) { _tab = i; _capture = -1; Sound?.Invoke(true); }
                HudStyle.Text(tr, tabs[i], tabStyle, on ? HudStyle.Gold : (_hover == 100 + i ? HudStyle.Cream : HudStyle.Dim));
                if (on) HudStyle.Fill(new Rect(tr.x + 10f * S, tr.yMax - 3f * S, tr.width - 20f * S, 3f * S), HudStyle.Gold);
                tx += w + 10f * S;
            }
            HudStyle.Fill(new Rect(r.x + 40f * S, ty + 42f * S, r.width - 80f * S, 1f), new Color(1f, 1f, 1f, 0.15f));

            var body = new Rect(r.x + 40f * S, ty + 60f * S, r.width - 80f * S, r.height - (ty - r.y) - 130f * S);
            if (_tab == 0) Controls(body, S); else Audio(body, S);

            // Back button.
            var back = new Rect(r.x + 40f * S, r.yMax - 60f * S, 200f * S, 40f * S);
            bool backHover = Hover(back, 200);
            var bs = HudStyle.Style(HudStyle.Label, 24f, TextAnchor.MiddleLeft, false);
            HudStyle.KeyCap(new Vector2(back.x + 22f * S, back.center.y), "ESC", 30f * S);
            HudStyle.Text(new Rect(back.x + 50f * S, back.y, back.width, back.height), "BACK", bs, backHover ? HudStyle.Gold : HudStyle.Cream);

            bool stay = true;
            if (e.type == EventType.Repaint)
            {
                if (_hoverNow != _hover && _hoverNow >= 0) Sound?.Invoke(false);
                _hover = _hoverNow;
            }
            var kb = Keyboard.current;
            if (_capture >= 0)
            {
                if (kb != null && kb.escapeKey.wasPressedThisFrame) { _capture = -1; }
                else if (kb != null && e.type == EventType.Repaint)
                    foreach (var key in kb.allKeys)
                        if (key != null && key.wasPressedThisFrame && key.keyCode != Key.Escape && key.keyCode != Key.None)
                        {
                            GameSettings.Bind(GameSettings.Defaults[_capture].action, key.keyCode);
                            _capture = -1;
                            Sound?.Invoke(true);
                            break;
                        }
            }
            else if ((backHover && Click(back)) || (kb != null && kb.escapeKey.wasPressedThisFrame && e.type == EventType.Repaint))
            {
                Sound?.Invoke(true);
                stay = false;
            }
            return stay;
        }

        void Controls(Rect r, float S)
        {
            var label = HudStyle.Style(HudStyle.Body, 21f, TextAnchor.MiddleLeft, false);
            var small = HudStyle.Style(HudStyle.Body, 16f, TextAnchor.MiddleLeft, false);
            var d = GameSettings.Defaults;
            float row = 40f * S, colW = (r.width - 40f * S) * 0.5f;
            int perCol = Mathf.CeilToInt(d.Length / 2f);
            for (int i = 0; i < d.Length; i++)
            {
                int col = i / perCol, line = i % perCol;
                var rr = new Rect(r.x + col * (colW + 40f * S), r.y + line * row, colW, row - 4f * S);
                bool hov = Hover(rr, i);
                if (hov) HudStyle.Fill(rr, new Color(1f, 1f, 1f, 0.06f));
                if (hov && Click(rr)) { _capture = i; Sound?.Invoke(true); }
                HudStyle.Text(new Rect(rr.x + 10f * S, rr.y, rr.width, rr.height), d[i].label, label, hov ? HudStyle.Cream : HudStyle.Dim);
                string key = _capture == i ? "PRESS A KEY" : GameSettings.KeyName(GameSettings.KeyOf(d[i].action));
                float kw = Mathf.Max(34f * S, small.CalcSize(new GUIContent(key)).x + 18f * S);
                var kr = new Rect(rr.xMax - kw - 8f * S, rr.y + 5f * S, kw, rr.height - 10f * S);
                HudStyle.Fill(kr, _capture == i ? new Color(HudStyle.Gold.r, HudStyle.Gold.g, HudStyle.Gold.b, 0.85f) : new Color(1f, 1f, 1f, 0.12f));
                var ks = HudStyle.Style(HudStyle.BodyBold, 15f, TextAnchor.MiddleCenter, false);
                HudStyle.Text(kr, key, ks, _capture == i ? Color.black : HudStyle.Cream);
            }
            float y = r.y + perCol * row + 14f * S;
            HudStyle.Text(new Rect(r.x + 10f * S, y, r.width, 26f * S),
                "Mouse: left attack (with Sprint held: heavy attack), right block / aim. Click an action, then press its new key.", small, HudStyle.Dim);
            var reset = new Rect(r.x + 10f * S, y + 36f * S, 220f * S, 34f * S);
            bool rh = Hover(reset, 300);
            HudStyle.Fill(reset, new Color(1f, 1f, 1f, rh ? 0.14f : 0.07f));
            HudStyle.Text(reset, "RESET TO DEFAULTS", HudStyle.Style(HudStyle.Label, 20f, TextAnchor.MiddleCenter, false), rh ? HudStyle.Gold : HudStyle.Cream);
            if (rh && Click(reset)) { GameSettings.ResetKeys(); _capture = -1; Sound?.Invoke(true); }
        }

        void Audio(Rect r, float S)
        {
            float y = r.y;
            y = Slider(r, y, 0, "Master volume", GameSettings.Master, v => GameSettings.Master = v, S, true);
            y = Slider(r, y, 1, "Music and ambience", GameSettings.Music, v => GameSettings.Music = v, S, true);
            y = Slider(r, y, 2, "Effects", GameSettings.Effects, v => GameSettings.Effects = v, S, true);
            y += 20f * S;
            float t = Mathf.InverseLerp(0.2f, 3f, GameSettings.Sensitivity);
            Slider(r, y, 3, "Mouse sensitivity", t, v => GameSettings.Sensitivity = Mathf.Lerp(0.2f, 3f, v), S, false,
                   GameSettings.Sensitivity.ToString("0.0") + "x");
        }

        float Slider(Rect r, float y, int id, string name, float value, System.Action<float> set, float S, bool percent, string shown = null)
        {
            var label = HudStyle.Style(HudStyle.Body, 21f, TextAnchor.MiddleLeft, false);
            var val = HudStyle.Style(HudStyle.BodyBold, 19f, TextAnchor.MiddleRight, false);
            var row = new Rect(r.x, y, r.width, 54f * S);
            bool hov = Hover(row, 400 + id);
            HudStyle.Text(new Rect(row.x + 10f * S, row.y, 300f * S, 30f * S), name, label, hov || _drag == id ? HudStyle.Cream : HudStyle.Dim);
            HudStyle.Text(new Rect(row.xMax - 120f * S, row.y, 110f * S, 30f * S), shown ?? Mathf.RoundToInt(value * 100f) + "%", val, HudStyle.Cream);
            var bar = new Rect(row.x + 10f * S, row.y + 34f * S, row.width - 20f * S, 8f * S);
            HudStyle.Bar(bar, value, HudStyle.Gold);
            HudStyle.Draw(new Rect(bar.x + bar.width * value - 8f * S, bar.center.y - 8f * S, 16f * S, 16f * S), HudStyle.Disc, HudStyle.Cream);
            var e = Event.current;
            var hit = new Rect(bar.x - 8f * S, bar.y - 14f * S, bar.width + 16f * S, bar.height + 28f * S);
            if (e.type == EventType.MouseDown && e.button == 0 && hit.Contains(e.mousePosition)) { _drag = id; e.Use(); Sound?.Invoke(true); }
            if (_drag == id && (e.type == EventType.MouseDrag || e.type == EventType.MouseDown || e.type == EventType.Repaint) && Mouse.current != null && Mouse.current.leftButton.isPressed)
                set(Mathf.Clamp01((e.mousePosition.x - bar.x) / bar.width));
            if (_drag == id && (e.type == EventType.MouseUp || (Mouse.current != null && !Mouse.current.leftButton.isPressed))) _drag = -1;
            return y + 66f * S;
        }

        bool Hover(Rect r, int id)
        {
            bool h = r.Contains(Event.current.mousePosition);
            if (h && Event.current.type == EventType.Layout) _hoverNow = id;
            if (h && Event.current.type != EventType.Layout && _hoverNow < 0) _hoverNow = id;
            return h;
        }

        static bool Click(Rect r)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition)) { e.Use(); return true; }
            return false;
        }
    }
}
