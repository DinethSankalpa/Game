using Subject22.Player;
using Subject22.Story;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.UI
{
    /// <summary>
    /// Esc pauses the game (time stops, the mouse is freed, and every world sound pauses): Resume, a developer
    /// switch to play without acts, and Quit. Moving the mouse onto another button ticks; pressing one clicks.
    ///
    /// Developer mode (free roam): every ActGate is open, every animal is awake, every lootable can be taken
    /// (story locks and item needs are skipped), and walking into a later act's place moves the story to that
    /// act (the earlier acts count as done), so its objectives and animals start there.
    /// Save/load, settings and key bindings are still to come (TODO U5, S6, U8). Lives on the Player (step 6).
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        FirstPersonController _fpc;
        bool _open;
        bool _previousInput;
        float _oldScale = 1f;
        GUIStyle _title, _button, _small;
        AudioSource _ui;
        bool _optionsOpen;
        GUIStyle _toggle;
        readonly OptionsPanel _options = new OptionsPanel();
        int _hovered = -1, _hoverThisFrame = -1;
        float _nextAreaCheck;

        public static bool IsOpen { get; private set; }
        /// <summary>True for the frame(s) when developer mode moves the story on, so the act cards stay quiet.</summary>
        public static bool DevSwitching { get; private set; }

        /// <summary>Move the story on for a developer tool, with the act cards kept quiet.</summary>
        public static void DevQuiet(System.Action change)
        {
            DevSwitching = true;
            try { change(); }
            finally { DevSwitching = false; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { IsOpen = false; DevSwitching = false; AudioListener.pause = false; }

        void Awake()
        {
            _fpc = GetComponent<FirstPersonController>();
            var go = new GameObject("Sfx_PauseMenu");
            go.transform.SetParent(transform, false);
            _ui = go.AddComponent<AudioSource>();
            _ui.playOnAwake = false;
            _ui.spatialBlend = 0f;
            _ui.ignoreListenerPause = true;   // the menu's own ticks play while the world is paused
            _options.Sound = click => _ui.PlayOneShot(click ? Subject22.Combat.CombatSounds.UiClick : Subject22.Combat.CombatSounds.UiHover, click ? 0.6f : 0.5f);
        }

        void OnDisable() { if (_open) Close(); }

        void Update()
        {
            DevAct();
            var kb = Keyboard.current;
            if (kb == null || !kb[Key.Escape].wasPressedThisFrame || TutorialCards.IsOpen || TutorialCards.ClosedThisFrame || StartMenu.Active || DeathScreen.Showing || CutsceneVideo.BlocksPause) return;
            if (_optionsOpen) return;   // the options panel handles Esc itself (back to this menu)
            if (Subject22.Items.Crafting.IsOpen || Subject22.Items.Crafting.ClosedThisFrame) return;   // Esc closes the crafting window first
            if (_open) Close(); else if (!InventoryWheel.AnyOpen && !WorldMap.IsOpen) Open();
        }

        void Open()
        {
            _open = IsOpen = true;
            _oldScale = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;   // wind, water, animals, music: all wait for the player
            _hovered = -1;
            if (_fpc != null)
            {
                _previousInput = _fpc.InputEnabled;
                _fpc.InputEnabled = false;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Close()
        {
            _open = IsOpen = false;
            _optionsOpen = false;
            Time.timeScale = _oldScale <= 0f ? 1f : _oldScale;
            AudioListener.pause = false;
            if (_fpc != null) _fpc.InputEnabled = _previousInput;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // ------------------------------------------------------------------ developer mode: act by place

        /// <summary>Which act each map area belongs to (WorldArea ids, PlayableBuilder step 8).</summary>
        static int ActOfArea(string id)
        {
            switch (id)
            {
                case "bunker": case "cliff_rim": case "town": return 1;
                case "woods": case "camp": return 2;
                case "rad_pond": case "cave": return 3;
                case "lake": case "rock_shelter": case "mountain": case "summit_church": return 4;
                case "church_bunker": return 5;
                case "lower_falls": return 6;
                case "crossing": case "island2": case "port": case "lighthouse": case "housing": return 7;
                default: return 0;
            }
        }

        static int HighestAct()
        {
            int a = 1;
            for (int n = 2; n <= 7; n++) if (ActGate.ActReached(n)) a = n;
            return a;
        }

        void DevAct()
        {
            DevSwitching = false;
            if (ActGate.Enforced || Time.unscaledTime < _nextAreaCheck) return;
            _nextAreaCheck = Time.unscaledTime + 0.5f;
            var area = AreaDiscovery.Current;
            int act = area != null ? ActOfArea(area.Id) : 0;
            if (act <= HighestAct()) return;   // only forwards: story flags can't be taken back
            DevSwitching = true;
            for (int n = 1; n < act; n++) StoryState.Set($"act{n}_complete");
            StoryState.Set($"act{act}_started");
            ScreenUI.Hint($"Developer: moved the story to Act {act} ({area.Title})", 3f);
        }

        // ------------------------------------------------------------------ drawing

        bool Button(Rect r, string label, int id, GUIStyle style = null)
        {
            if (r.Contains(Event.current.mousePosition)) _hoverThisFrame = id;
            bool pressed = GUI.Button(r, label, style ?? _button);
            if (pressed) _ui.PlayOneShot(Subject22.Combat.CombatSounds.UiClick, 0.6f);
            return pressed;
        }

        void OnGUI()
        {
            if (!_open) return;
            GUI.depth = -500;   // above the HUD, area titles and hints (the start menu is at -1000)
            if (_title == null)
            {
                _title = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _title.normal.textColor = new Color(0.96f, 0.93f, 0.86f);
                _button = new GUIStyle(GUI.skin.button) { fontSize = 16, fixedHeight = 40 };
                _toggle = new GUIStyle(GUI.skin.button) { fontSize = 13, fixedHeight = 30, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(12, 8, 4, 4) };
                _small = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.UpperCenter, wordWrap = true };
                _small.normal.textColor = new Color(0.8f, 0.78f, 0.72f);
            }
            if (Event.current.type == EventType.Layout) _hoverThisFrame = -1;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;

            if (_optionsOpen)
            {
                float S = HudStyle.S;
                var r = new Rect(Screen.width * 0.5f - 560f * S, Screen.height * 0.5f - 400f * S, 1120f * S, 800f * S);
                if (!_options.Draw(r)) _optionsOpen = false;
                return;
            }

            float w = 340f, x = (Screen.width - w) * 0.5f;
            float y = Mathf.Max(8f, (Screen.height - (Subject22.Settings.DevMode.On ? 585f : 420f)) * 0.5f);
            GUI.Label(new Rect(x, y, w, 50), "PAUSED", _title);
            y += 70f;
            if (Button(new Rect(x, y, w, 40), "Resume", 0)) Close();
            y += 52f;
            if (Button(new Rect(x, y, w, 40), "Options", 3)) { _optionsOpen = true; _options.Reset(); }
            y += 52f;
            if (Button(new Rect(x, y, w, 40), "Save and quit to main menu", 4))
            {
                _open = IsOpen = false;   // the start menu keeps the world frozen
                StartMenu.ShowFromGame();
                return;
            }
            y += 52f;
            bool dev = Subject22.Settings.DevMode.On;
            if (Button(new Rect(x, y, w, 40), dev ? "Developer mode: ON" : "Developer mode: OFF", 1))
                Subject22.Settings.DevMode.On = !dev;
            y += 46f;
            if (dev)
            {
                // One toggle per tool; all of them work only while developer mode is on.
                for (int i = 0; i < Subject22.Settings.DevMode.Labels.Length; i++)
                {
                    bool v = Subject22.Settings.DevMode.Raw(i);
                    if (Button(new Rect(x + 20f, y, w - 20f, 30f), (v ? "[ON]   " : "[off]  ") + Subject22.Settings.DevMode.Labels[i], 10 + i, _toggle))
                        Subject22.Settings.DevMode.Set(i, !v);
                    y += 34f;
                }
                y += 6f;
            }
            else
            {
                GUI.Label(new Rect(x, y, w, 40), "For testing: free roam, fly, one-hit kills, quick travel and developer keys.", _small);
                y += 46f;
            }
            if (Button(new Rect(x, y, w, 40), "Quit to desktop", 2))
            {
                if (Subject22.Story.SaveGame.Instance != null) Subject22.Story.SaveGame.Instance.Save();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            y += 50f;
            GUI.Label(new Rect(x, y, w, 40), "The game also saves by itself as you progress.", _small);

            // A tick each time the mouse moves onto a different button (checked once per repaint).
            if (Event.current.type == EventType.Repaint)
            {
                if (_hoverThisFrame != _hovered && _hoverThisFrame >= 0) _ui.PlayOneShot(Subject22.Combat.CombatSounds.UiHover, 0.5f);
                _hovered = _hoverThisFrame;
            }
        }
    }
}
