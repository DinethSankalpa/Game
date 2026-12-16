using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.Player
{
    /// <summary>
    /// Play-testing helpers, all off until Developer mode is turned on in the pause menu (Settings/DevMode), each
    /// behind its own toggle there: F1 shows the controls, F2-F12 jump to the main areas of the map (Quick travel),
    /// V toggles fly mode (WASD, Space up, C down, Shift fast), which still bumps into walls and the ground,
    /// so it can't take the player out of the cave or into the terrain. While flying the body is prone-sized,
    /// so it fits through the same low gaps as crawling; landing gets up as far as there is room. G toggles ghost fly, which goes
    /// through everything, for getting around while testing. Remove from the Player for release builds.
    /// The teleport list is filled in by the world build (Subject 22 > Build Steps > 8).
    /// </summary>
    public class PlayerDevTools : MonoBehaviour
    {
        [Serializable]
        public struct Destination
        {
            public string label;
            public Vector3 position;
            public float yaw;
        }

        [SerializeField] List<Destination> destinations = new List<Destination>();
        [SerializeField] float flySpeed = 12f;
        [SerializeField] float flyFastSpeed = 45f;
        [SerializeField] float showHelpForSeconds = 15f;

        static readonly Key[] TeleportKeys = { Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8, Key.F9, Key.F10, Key.F11, Key.F12 };

        FirstPersonController _fpc;
        PlayerTraversal _traversal;
        CharacterController _cc;
        bool _help;
        float _helpUntil;
        bool _flying;
        bool _ghost;   // flying straight through walls and terrain

        public List<Destination> Destinations => destinations;

        void Awake()
        {
            _fpc = GetComponent<FirstPersonController>();
            _traversal = GetComponent<PlayerTraversal>();
            _cc = GetComponent<CharacterController>();
            _helpUntil = 0f;   // no help sheet at the start: F1 shows it in developer mode
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            // Fly turned off in the menu (or developer mode left) while flying: land.
            if (_flying && !Settings.DevMode.Fly) SetFlying(false, false);
            if (!Settings.DevMode.Keys) _help = false;
            if (!_fpc.InputEnabled) return;

            if (Settings.DevMode.Keys && kb[Key.F1].wasPressedThisFrame) { _help = !_help; _helpUntil = 0f; }
            if (Settings.DevMode.Fly && kb[Key.V].wasPressedThisFrame) SetFlying(!(_flying && !_ghost), false);
            if (Settings.DevMode.Fly && kb[Key.G].wasPressedThisFrame) SetFlying(!(_flying && _ghost), true);
            if (Settings.DevMode.Keys && kb[Key.O].wasPressedThisFrame)
            {
                Settings.DevMode.FreeRoam = !Settings.DevMode.FreeRoam;
                UI.ScreenUI.Hint(Story.ActGate.Enforced ? "Act gates on" : "Act gates off: every place is open", 2.5f);
            }
            if (Settings.DevMode.Keys && kb[Key.L].wasPressedThisFrame)
            {
                // The Tier 2 crowbar now, without reaching level 7: opens the organizer loot boxes and the port steel box.
                if (Story.StoryState.Has(Progress.Experience.CrowbarTier2Flag)) UI.ScreenUI.Hint("You already have the Tier 2 crowbar", 2.5f);
                else
                {
                    Story.StoryState.Set(Progress.Experience.CrowbarTier2Flag);
                    UI.ScreenUI.Hint("Developer: crowbar upgraded to Tier 2 (loot boxes and steel boxes open)", 3f);
                }
            }
            if (Settings.DevMode.Keys && kb[Key.N].wasPressedThisFrame) Story.LighthouseEnding.DevSkipToFinale();
            if (Settings.DevMode.Keys && kb[Key.K].wasPressedThisFrame)
            {
                World.CaveFlood.DevFlood = !World.CaveFlood.DevFlood;
                UI.ScreenUI.Hint(World.CaveFlood.DevFlood ? "Cave flooded (Act V)" : "Cave flood off (back to its act)", 2.5f);
            }

            // F2-F12 for the first 11 destinations, Shift + F2-F12 for the next 11.
            if (Settings.DevMode.QuickTravel)
            {
                int page = kb[Key.LeftShift].isPressed || kb[Key.RightShift].isPressed ? TeleportKeys.Length : 0;
                for (int i = 0; i < TeleportKeys.Length && page + i < destinations.Count; i++)
                    if (kb[TeleportKeys[i]].wasPressedThisFrame) GoTo(destinations[page + i]);
            }

            if (_flying) Fly(kb);
        }

        public void GoTo(Destination d)
        {
            Vector3 destination = d.position + Vector3.up * 0.1f;
            if (TryGetComponent<Story.LocationRestrictions>(out var restrictions) && !restrictions.CanTeleport(destination)) return;
            if (_flying) SetFlying(false, false);
            if (_traversal != null) _traversal.Cancel();
            _fpc.Teleport(destination, d.yaw);
            UI.ScreenUI.Hint(d.label, 2.5f);
        }

        /// <summary>Stop flying (fly mode switches climbing off): a rope or ladder used while flying lands first.</summary>
        public void Land()
        {
            if (_flying) SetFlying(false, false);
        }

        void SetFlying(bool on, bool ghost)
        {
            _flying = on;
            _ghost = on && ghost;
            if (_traversal != null) { _traversal.Cancel(); _traversal.enabled = !on; }
            _cc.enabled = !_ghost;   // normal fly keeps the capsule, so walls and ground still stop it
            if (on && !_ghost) _fpc.LieDownNow();   // flying position: fits through the low cave gaps
            else if (!on) _fpc.GetUpIfRoom();
            _fpc.MovementSuspended = on;
            _fpc.ClearVelocity();
            UI.ScreenUI.Hint(!on ? "Fly mode off"
                           : _ghost ? "Ghost fly on: through walls (G to land)"
                           : "Fly mode on (V to land)", 2f);
        }

        void Fly(Keyboard kb)
        {
            var cam = Camera.main != null ? Camera.main.transform : transform;
            Vector3 dir = cam.forward * ((kb[Key.W].isPressed ? 1f : 0f) - (kb[Key.S].isPressed ? 1f : 0f))
                        + cam.right * ((kb[Key.D].isPressed ? 1f : 0f) - (kb[Key.A].isPressed ? 1f : 0f))
                        + Vector3.up * ((kb[Key.Space].isPressed ? 1f : 0f) - (kb[Key.C].isPressed ? 1f : 0f));
            float speed = kb[Key.LeftShift].isPressed ? flyFastSpeed : flySpeed;
            Vector3 step = Vector3.ClampMagnitude(dir, 1f) * speed * Time.deltaTime;
            if (_ghost) transform.position += step;
            else _cc.Move(step);   // slides along walls instead of passing through them
        }

        void OnGUI()
        {
            if (!Settings.DevMode.On || UI.StartMenu.Active) return;
            if (!_help && Time.time > _helpUntil)
            {
                if (Settings.DevMode.Keys) GUI.Label(new Rect(20f, Screen.height - 30f, 400f, 22f), "Developer mode    F1: developer keys and teleports");
                return;
            }

            var lines = new List<string>
            {
                "CONTROLS",
                "WASD move    Mouse look    Shift sprint    Space jump    C crouch    Z lie down / crawl",
                "E interact (hold E for some things)    Esc free the mouse, click to look again",
                "LMB attack    Shift + LMB heavy attack    Q parry (yellow attacks)    Left Ctrl dodge (red attacks)    R eat    H bandage",
                "M world map: found places, camps (click a camp twice to fast travel; opens at the church bunker)",
                "W + Space at a crate, car or low wall: vault over or climb onto it",
                "Jump at a stone ledge on the mountain to grab it, then Space to climb ledge to ledge",
                "Walk into a ladder holding W    Deep water: you swim (30 s before you tire), C dives, Space rises (25 s of breath)",
                "Hold E at a rope anchor (needs the grappling hook): S rope down, W climb, C let go",
                "V fly mode (Space up, C down, Shift fast)    G ghost fly: through walls, for testing",
                "O opens / closes every act gate (the invisible walls that keep you out of later acts' places; also lets you take the Act IV boat early)",
                "K floods the cave shortcut now (Act V)    J completes the current objective (XP and act end included)",
                "L gives the Tier 2 crowbar now (opens the organizer loot boxes and the port steel box)",
                "N skips to the ending: midnight on the lighthouse gallery with the lighter and 20 wood (hold E at the fire pit)",
                "",
                "TELEPORTS"
            };
            for (int i = 0; i < destinations.Count && i < TeleportKeys.Length * 2; i++)
                lines.Add($"{(i >= TeleportKeys.Length ? "Shift+" : "")}{TeleportKeys[i % TeleportKeys.Length]}  {destinations[i].label}");

            float h = 20f * lines.Count + 16f;
            var box = new Rect(Screen.width - 560f, 20f, 540f, h);
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = old;
            for (int i = 0; i < lines.Count; i++)
                GUI.Label(new Rect(box.x + 12f, box.y + 8f + i * 20f, box.width - 20f, 20f), lines[i]);
        }
    }
}
