using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.Player
{
    /// <summary>
    /// Play-testing helpers: F1 shows the controls, F2-F12 jump to the main areas of the map,
    /// V toggles a free-fly camera (WASD, Space up, C down, Shift fast). Remove from the Player for release builds.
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

        public List<Destination> Destinations => destinations;

        void Awake()
        {
            _fpc = GetComponent<FirstPersonController>();
            _traversal = GetComponent<PlayerTraversal>();
            _cc = GetComponent<CharacterController>();
            _helpUntil = Time.time + showHelpForSeconds;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb[Key.F1].wasPressedThisFrame) { _help = !_help; _helpUntil = 0f; }
            if (kb[Key.V].wasPressedThisFrame) SetFlying(!_flying);

            for (int i = 0; i < TeleportKeys.Length && i < destinations.Count; i++)
                if (kb[TeleportKeys[i]].wasPressedThisFrame) GoTo(destinations[i]);

            if (_flying) Fly(kb);
        }

        public void GoTo(Destination d)
        {
            if (_flying) SetFlying(false);
            if (_traversal != null) _traversal.Cancel();
            _fpc.Teleport(d.position + Vector3.up * 0.1f, d.yaw);
            UI.ScreenUI.Hint(d.label, 2.5f);
        }

        void SetFlying(bool on)
        {
            _flying = on;
            if (_traversal != null) { _traversal.Cancel(); _traversal.enabled = !on; }
            _cc.enabled = !on;
            _fpc.MovementSuspended = on;
            _fpc.ClearVelocity();
            UI.ScreenUI.Hint(on ? "Fly mode on (V to land)" : "Fly mode off", 2f);
        }

        void Fly(Keyboard kb)
        {
            var cam = Camera.main != null ? Camera.main.transform : transform;
            Vector3 dir = cam.forward * ((kb[Key.W].isPressed ? 1f : 0f) - (kb[Key.S].isPressed ? 1f : 0f))
                        + cam.right * ((kb[Key.D].isPressed ? 1f : 0f) - (kb[Key.A].isPressed ? 1f : 0f))
                        + Vector3.up * ((kb[Key.Space].isPressed ? 1f : 0f) - (kb[Key.C].isPressed ? 1f : 0f));
            float speed = kb[Key.LeftShift].isPressed ? flyFastSpeed : flySpeed;
            transform.position += Vector3.ClampMagnitude(dir, 1f) * speed * Time.deltaTime;
        }

        void OnGUI()
        {
            if (!_help && Time.time > _helpUntil)
            {
                GUI.Label(new Rect(20f, Screen.height - 30f, 300f, 22f), "F1: controls and teleports");
                return;
            }

            var lines = new List<string>
            {
                "CONTROLS",
                "WASD move    Mouse look    Shift sprint    Space jump    C crouch    Z lie down / crawl",
                "E interact (hold E for some things)    Esc free the mouse, click to look again",
                "W + Space at a crate, car or low wall: vault over or climb onto it",
                "Jump at a stone ledge on the mountain to grab it, then Space to climb ledge to ledge",
                "Walk into a ladder holding W    Deep water: you swim (30 s before you tire)",
                "V fly mode (Space up, C down, Shift fast)",
                "",
                "TELEPORTS"
            };
            for (int i = 0; i < TeleportKeys.Length && i < destinations.Count; i++)
                lines.Add($"{TeleportKeys[i]}  {destinations[i].label}");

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
