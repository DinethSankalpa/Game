using Subject22.Player;
using Subject22.Story;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.UI
{
    /// <summary>
    /// Esc pauses the game (time stops, the mouse is freed): Resume, a developer switch to play without acts
    /// (every ActGate open and every animal awake, for testing the environment), and Quit.
    /// Save/load, settings and key bindings are still to come (TODO U5, S6, U8). Lives on the Player (step 6).
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        FirstPersonController _fpc;
        bool _open;
        float _oldScale = 1f;
        GUIStyle _title, _button, _small;

        public static bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => IsOpen = false;

        void Awake() => _fpc = GetComponent<FirstPersonController>();

        void Update()
        {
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
            if (_fpc != null) _fpc.InputEnabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Close()
        {
            _open = IsOpen = false;
            Time.timeScale = _oldScale <= 0f ? 1f : _oldScale;
            if (_fpc != null) _fpc.InputEnabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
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
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;

            float w = 340f, x = (Screen.width - w) * 0.5f, y = Screen.height * 0.25f;
            GUI.Label(new Rect(x, y, w, 50), "PAUSED", _title);
            y += 70f;
            if (GUI.Button(new Rect(x, y, w, 40), "Resume", _button)) Close();
            y += 52f;
            bool free = !ActGate.Enforced;
            if (GUI.Button(new Rect(x, y, w, 40), free ? "Developer: free roam ON (acts off)" : "Developer: free roam OFF (acts on)", _button))
                ActGate.Enforced = !ActGate.Enforced;
            y += 44f;
            GUI.Label(new Rect(x, y, w, 40), "Free roam opens every area and wakes every animal, to test the environment without playing the acts.", _small);
            y += 50f;
            if (GUI.Button(new Rect(x, y, w, 40), "Quit", _button))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            y += 56f;
            GUI.Label(new Rect(x, y, w, 40), "Save, load, settings and key bindings are coming (TODO U5, S6, U8).", _small);
        }
    }
}
