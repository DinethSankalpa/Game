using UnityEngine;

namespace Subject22.Settings
{
    /// <summary>
    /// Developer mode, for testing: off at every start, so a player plays the game normally. Turned on from the
    /// pause menu (Developer mode), which then shows a toggle for each tool:
    /// - FreeRoam: act gates off (every place open, every animal awake, no item locks, the story follows you),
    /// - Fly: V fly, G ghost fly through walls,
    /// - OneHitKill: any hit kills an animal,
    /// - QuickTravel: F2-F12 (Shift for the next page) jump to the main places,
    /// - Keys: the developer keys and help (F1 help, O act gates, K cave flood, J complete the objective).
    /// Each tool works only while the master switch is on.
    /// </summary>
    public static class DevMode
    {
        static bool _on, _freeRoam, _fly = true, _oneHitKill, _quickTravel = true, _keys = true, _bypassLocations;

        public static bool On
        {
            get => _on;
            set { _on = value; ApplyGates(); }
        }

        public static bool FreeRoam { get => _on && _freeRoam; set { _freeRoam = value; ApplyGates(); } }
        public static bool Fly { get => _on && _fly; set => _fly = value; }
        public static bool OneHitKill { get => _on && _oneHitKill; set => _oneHitKill = value; }
        public static bool QuickTravel { get => _on && _quickTravel; set => _quickTravel = value; }
        public static bool Keys { get => _on && _keys; set => _keys = value; }
        public static bool BypassLocations => _on && _bypassLocations;

        /// <summary>The toggle's own setting, whether or not the master switch is on (for the menu).</summary>
        public static bool Raw(int i) => i switch { 0 => _freeRoam, 1 => _fly, 2 => _oneHitKill, 3 => _quickTravel, 4 => _keys, _ => _bypassLocations };

        public static readonly string[] Labels =
        {
            "Free roam (no act gates, all animals awake)",
            "Fly (V) and ghost fly (G)",
            "One-hit kills",
            "Quick travel (F2-F12, Shift for more)",
            "Developer keys (F1 help, K flood, J objective)",
            "Bypass location restrictions",
        };

        public static void Set(int i, bool v)
        {
            switch (i)
            {
                case 0: FreeRoam = v; break;
                case 1: Fly = v; break;
                case 2: OneHitKill = v; break;
                case 3: QuickTravel = v; break;
                case 4: Keys = v; break;
                case 5: _bypassLocations = v; break;
            }
        }

        static void ApplyGates() => Story.ActGate.Enforced = !(_on && _freeRoam);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode()
        {
            _on = false; _freeRoam = false; _fly = true; _oneHitKill = false; _quickTravel = true; _keys = true;
            _bypassLocations = false;
        }
    }
}
