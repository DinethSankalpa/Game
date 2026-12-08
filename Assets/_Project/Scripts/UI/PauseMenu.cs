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
        float _oldScale = 1f;
        GUIStyle _title, _button, _small;
        AudioSource _ui;
        int _hovered = -1, _hoverThisFrame = -1;
        float _nextAreaCheck;

        public static bool IsOpen { get; private set; }
        /// <summary>True for the frame(s) when developer mode moves the story on, so the act cards stay quiet.</summary>
        public static bool DevSwitching { get; private set; }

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
        }

        void OnDisable() { if (_open) Close(); }

        void Update()
        {
            DevAct();
            var kb = Keyboard.current;
            if (kb == null || !kb[Key.Escape].wasPressedThisFrame || TutorialCards.IsOpen || TutorialCards.ClosedThisFrame) return;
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
            if (_fpc != null) _fpc.InputEnabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Close()
        {
            _open = IsOpen = false;
            Time.timeScale = _oldScale <= 0f ? 1f : _oldScale;
            AudioListener.pause = false;
            if (_fpc != null) _fpc.InputEnabled = true;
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

        bool Button(Rect r, string label, int id)
        {
            if (r.Contains(Event.current.mousePosition)) _hoverThisFrame = id;
            bool pressed = GUI.Button(r, label, _button);
            if (pressed) _ui.PlayOneShot(Subject22.Combat.CombatSounds.UiClick, 0.6f);
            return pressed;
        }

        void OnGUI()
        {
            if (!_open) return;
            if (_title == null)
            {
                _title = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _title.normal.textColor = new Color(0.96f, 0.93f, 0.86f);
                _button = new GUIStyle(GUI.skin.button) { fontSize = 16, fixedHeight = 40 };
                _small = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.UpperCenter, wordWrap = true };
                _small.normal.textColor = new Color(0.8f, 0.78f, 0.72f);
            }
            if (Event.current.type == EventType.Layout) _hoverThisFrame = -1;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;

            float w = 340f, x = (Screen.width - w) * 0.5f, y = Screen.height * 0.25f;
            GUI.Label(new Rect(x, y, w, 50), "PAUSED", _title);
            y += 70f;
            if (Button(new Rect(x, y, w, 40), "Resume", 0)) Close();
            y += 52f;
            bool free = !ActGate.Enforced;
            if (Button(new Rect(x, y, w, 40), free ? "Developer mode ON (no act limits)" : "Developer mode OFF (acts on)", 1))
                ActGate.Enforced = !ActGate.Enforced;
            y += 44f;
            GUI.Label(new Rect(x, y, w, 52), "Developer mode opens every area, wakes every animal, lets you loot anything, and moves the story to the act of the place you walk into.", _small);
            y += 62f;
            if (Button(new Rect(x, y, w, 40), "Quit", 2))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            y += 56f;
            GUI.Label(new Rect(x, y, w, 40), "Save, load, settings and key bindings are coming (TODO U5, S6, U8).", _small);

            // A tick each time the mouse moves onto a different button (checked once per repaint).
            if (Event.current.type == EventType.Repaint)
            {
                if (_hoverThisFrame != _hovered && _hoverThisFrame >= 0) _ui.PlayOneShot(Subject22.Combat.CombatSounds.UiHover, 0.5f);
                _hovered = _hoverThisFrame;
            }
        }
    }
}
