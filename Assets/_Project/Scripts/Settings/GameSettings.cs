using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.Settings
{
    /// <summary>Everything the player can rebind (Options > Controls).</summary>
    public enum GameAction
    {
        Forward, Back, Left, Right, Jump, Sprint, Crouch, Prone,
        Interact, Light, Inventory, Map, Dodge, Parry, Heal, Eat,
    }

    /// <summary>
    /// Player settings: key bindings, volumes and mouse sensitivity, kept in PlayerPrefs (they survive a new game
    /// and are shared by every save). Gameplay reads keys through <see cref="Held"/> / <see cref="Pressed"/> instead
    /// of fixed keys, so Options > Controls can change them. The mouse buttons (attack, block, aim) stay fixed.
    /// </summary>
    public static class GameSettings
    {
        const string Prefix = "2042.";

        public static readonly (GameAction action, string label, Key key)[] Defaults =
        {
            (GameAction.Forward, "Move forward", Key.W), (GameAction.Back, "Move back", Key.S),
            (GameAction.Left, "Move left", Key.A), (GameAction.Right, "Move right", Key.D),
            (GameAction.Jump, "Jump / climb", Key.Space), (GameAction.Sprint, "Sprint", Key.LeftShift),
            (GameAction.Crouch, "Crouch / let go", Key.C), (GameAction.Prone, "Prone", Key.Z),
            (GameAction.Interact, "Interact / pick up", Key.E), (GameAction.Light, "Torch / lighter", Key.F),
            (GameAction.Inventory, "Inventory wheel", Key.Tab), (GameAction.Map, "Map", Key.M),
            (GameAction.Dodge, "Dodge", Key.LeftCtrl), (GameAction.Parry, "Parry", Key.Q),
            (GameAction.Heal, "Use medicine", Key.H), (GameAction.Eat, "Eat", Key.R),
        };

        static readonly Dictionary<GameAction, Key> _keys = new Dictionary<GameAction, Key>();
        static bool _loaded;
        static float _master = 1f, _music = 0.8f, _effects = 1f, _sensitivity = 1f;

        /// <summary>Raised when any setting changes (volumes are applied by SoundMixer).</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() { _loaded = false; Changed = null; }

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _keys.Clear();
            foreach (var d in Defaults)
            {
                var k = (Key)PlayerPrefs.GetInt(Prefix + "key." + d.action, (int)d.key);
                _keys[d.action] = Enum.IsDefined(typeof(Key), k) && k != Key.None ? k : d.key;
            }
            _master = PlayerPrefs.GetFloat(Prefix + "vol.master", 1f);
            _music = PlayerPrefs.GetFloat(Prefix + "vol.music", 0.8f);
            _effects = PlayerPrefs.GetFloat(Prefix + "vol.effects", 1f);
            _sensitivity = PlayerPrefs.GetFloat(Prefix + "mouse", 1f);
        }

        // ---------------------------------------------------------------- keys

        public static Key KeyOf(GameAction a) { Load(); return _keys.TryGetValue(a, out var k) ? k : Key.None; }

        public static bool Held(GameAction a)
        {
            var kb = Keyboard.current; var k = KeyOf(a);
            return kb != null && k != Key.None && kb[k].isPressed;
        }

        public static bool Pressed(GameAction a)
        {
            var kb = Keyboard.current; var k = KeyOf(a);
            return kb != null && k != Key.None && kb[k].wasPressedThisFrame;
        }

        public static bool Released(GameAction a)
        {
            var kb = Keyboard.current; var k = KeyOf(a);
            return kb != null && k != Key.None && kb[k].wasReleasedThisFrame;
        }

        /// <summary>WASD (or the rebound keys) as x = right, y = forward, each -1..1.</summary>
        public static Vector2 Move() => new Vector2(
            (Held(GameAction.Right) ? 1f : 0f) - (Held(GameAction.Left) ? 1f : 0f),
            (Held(GameAction.Forward) ? 1f : 0f) - (Held(GameAction.Back) ? 1f : 0f));

        /// <summary>Binds a key; an action already on that key swaps to this action's old key.</summary>
        public static void Bind(GameAction a, Key key)
        {
            Load();
            var old = KeyOf(a);
            foreach (var other in new List<GameAction>(_keys.Keys))
                if (other != a && _keys[other] == key) { _keys[other] = old; PlayerPrefs.SetInt(Prefix + "key." + other, (int)old); }
            _keys[a] = key;
            PlayerPrefs.SetInt(Prefix + "key." + a, (int)key);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void ResetKeys()
        {
            Load();
            foreach (var d in Defaults) { _keys[d.action] = d.key; PlayerPrefs.DeleteKey(Prefix + "key." + d.action); }
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>Short name for a key cap ("SPACE", "L-SHIFT", "E").</summary>
        public static string KeyName(Key k)
        {
            switch (k)
            {
                case Key.LeftShift: return "L-SHIFT";
                case Key.RightShift: return "R-SHIFT";
                case Key.LeftCtrl: return "L-CTRL";
                case Key.RightCtrl: return "R-CTRL";
                case Key.LeftAlt: return "L-ALT";
                case Key.RightAlt: return "R-ALT";
                case Key.Space: return "SPACE";
                case Key.Tab: return "TAB";
                case Key.Enter: return "ENTER";
                case Key.Backquote: return "`";
                case Key.None: return "-";
            }
            var s = k.ToString();
            if (s.StartsWith("Digit")) return s.Substring(5);
            if (s.StartsWith("Numpad")) return "NUM " + s.Substring(6);
            return s.ToUpperInvariant();
        }

        // ---------------------------------------------------------------- audio and mouse

        public static float Master { get { Load(); return _master; } set { Load(); _master = Mathf.Clamp01(value); Save("vol.master", _master); } }
        /// <summary>Ambience beds and music stingers.</summary>
        public static float Music { get { Load(); return _music; } set { Load(); _music = Mathf.Clamp01(value); Save("vol.music", _music); } }
        /// <summary>Everything else: footsteps, combat, animals, the world, the UI.</summary>
        public static float Effects { get { Load(); return _effects; } set { Load(); _effects = Mathf.Clamp01(value); Save("vol.effects", _effects); } }
        /// <summary>Multiplier on the mouse look speed, 0.2 - 3.</summary>
        public static float Sensitivity { get { Load(); return _sensitivity; } set { Load(); _sensitivity = Mathf.Clamp(value, 0.2f, 3f); Save("mouse", _sensitivity); } }

        static void Save(string key, float v)
        {
            PlayerPrefs.SetFloat(Prefix + key, v);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
