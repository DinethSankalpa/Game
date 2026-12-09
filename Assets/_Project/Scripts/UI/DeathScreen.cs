using Subject22.Player;
using Subject22.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.UI
{
    /// <summary>
    /// The death screen (TODO F5, play-test 9 Dec). At 0 health the view drops (<see cref="Combat.PlayerHitReaction"/>),
    /// the screen darkens and reads "YOU DIED", with the reason (<see cref="Survivor.LastCause"/>, "because the hound
    /// mauled you"). Two buttons: <b>Restart from the last checkpoint</b> wakes you at the last campsite you found (or
    /// the bunk in the starting bunker) with full health and your inventory; <b>Go to main menu</b> does the same and
    /// then opens the start menu (the game is saved there, so Continue picks it up). Space or Enter restarts.
    /// Sits on the Player (Subject 22 > Build Steps > 8) and sets <see cref="Survivor.HoldOnDeath"/>.
    /// </summary>
    [RequireComponent(typeof(Survivor))]
    public class DeathScreen : MonoBehaviour
    {
        [SerializeField] float showAfter = 1.1f;
        [Tooltip("Seconds after dying before the buttons work, so a held key or click doesn't skip the screen.")]
        [SerializeField] float wakeAfter = 1.8f;

        Survivor _survivor;
        float _diedAt = -1f;
        bool _asked, _toMenu;
        int _hovered = -1, _hoverThisFrame = -1;
        AudioSource _ui;
        GUIStyle _button;

        public static bool Showing { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => Showing = false;

        void Awake()
        {
            _survivor = GetComponent<Survivor>();
            var go = new GameObject("Sfx_DeathScreen");
            go.transform.SetParent(transform, false);
            _ui = go.AddComponent<AudioSource>();
            _ui.playOnAwake = false;
            _ui.spatialBlend = 0f;
            _ui.ignoreListenerPause = true;
        }

        void OnEnable()
        {
            _survivor.HoldOnDeath = true;
            _survivor.Died += OnDied;
            _survivor.Recovered += OnRecovered;
        }

        void OnDisable()
        {
            _survivor.HoldOnDeath = false;
            _survivor.Died -= OnDied;
            _survivor.Recovered -= OnRecovered;
            Showing = false;
        }

        void OnDied()
        {
            _diedAt = Time.time;
            _asked = false;
            _toMenu = false;
            Showing = true;
        }

        void OnRecovered()
        {
            _diedAt = -1f;
            Showing = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (_toMenu) { _toMenu = false; StartMenu.ShowFromGame(); }
        }

        float Since => _diedAt < 0f ? 0f : Time.time - _diedAt;
        bool Ready => Since >= wakeAfter && !_asked;

        void Update()
        {
            if (!_survivor.Dead || _diedAt < 0f) return;
            if (Since >= showAfter && !_asked) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            var kb = Keyboard.current;
            if (Ready && kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                Choose(false);
        }

        void Choose(bool toMenu)
        {
            _asked = true;
            _toMenu = toMenu;
            _ui.PlayOneShot(Combat.CombatSounds.UiClick, 0.6f);
            _survivor.Revive(toMenu ? "" : WakeMessage());
        }

        /// <summary>Where the player will wake: a found campsite's name, else the bunker.</summary>
        string Place()
        {
            var at = _survivor.Respawn;
            if (at == null) return "where you fell";
            var camp = at.GetComponentInParent<FastTravelPoint>();
            return camp != null ? camp.Label : "the starting bunker";
        }

        string WakeMessage() => $"You came round at {Place()}. Your supplies are safe.";

        string Because()
        {
            string c = _survivor.LastCause;
            if (string.IsNullOrEmpty(c)) return "Your wounds were too much.";
            return "Because " + c + ".";
        }

        bool Button(Rect r, string label, int id)
        {
            if (r.Contains(Event.current.mousePosition)) _hoverThisFrame = id;
            return GUI.Button(r, label, _button);
        }

        void OnGUI()
        {
            if (!_survivor.Dead || _diedAt < 0f) return;
            float t = Since - showAfter;
            if (t <= 0f) return;
            GUI.depth = -600;   // over the HUD and the pause menu (-500), under the start menu (-1000)
            float w = Screen.width, h = Screen.height;
            float a = Mathf.Clamp01(t / 1.2f);
            if (Event.current.type == EventType.Repaint) _hoverThisFrame = -1;

            var old = GUI.color;
            GUI.color = new Color(0.04f, 0.01f, 0.01f, 0.85f * a);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);

            if (_button == null)
            {
                _button = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter, font = HudStyle.BodyBold };
                _button.normal.textColor = new Color(0.95f, 0.92f, 0.86f);
                _button.hover.textColor = new Color(1f, 0.82f, 0.45f);
            }
            // HudStyle sizes are at 1080p and scale with the screen.
            var title = HudStyle.Style(HudStyle.Title, 120f, TextAnchor.MiddleCenter, false);
            var sub = HudStyle.Style(HudStyle.Body, 34f, TextAnchor.MiddleCenter);
            var small = HudStyle.Style(HudStyle.Body, 24f, TextAnchor.MiddleCenter);
            _button.fontSize = Mathf.RoundToInt(h / 38f * Subject22.UI.HudStyle.Boost);

            GUI.color = Color.white;
            HudStyle.Text(new Rect(0f, h * 0.20f, w, h * 0.18f), "YOU DIED", title, HudStyle.Danger, a);
            HudStyle.Text(new Rect(w * 0.15f, h * 0.38f, w * 0.7f, h * 0.08f), Because(), sub, HudStyle.Cream, 0.95f * a);

            if (Since >= wakeAfter)
            {
                GUI.color = new Color(1f, 1f, 1f, a);
                float bw = Mathf.Min(w * 0.42f, 560f), bh = h * 0.07f, x = (w - bw) * 0.5f, y = h * 0.52f;
                GUI.enabled = !_asked;
                if (Button(new Rect(x, y, bw, bh), "Restart from the last checkpoint", 0) && Ready) Choose(false);
                if (Button(new Rect(x, y + bh * 1.25f, bw, bh), "Go to main menu", 1) && Ready) Choose(true);
                GUI.enabled = true;
                HudStyle.Text(new Rect(0f, y + bh * 2.6f, w, h * 0.05f), $"Checkpoint: {Place()}, with everything you carried.", small, HudStyle.Dim, 0.9f * a);
            }
            GUI.color = old;

            if (Event.current.type == EventType.Repaint)
            {
                if (_hoverThisFrame != _hovered && _hoverThisFrame >= 0) _ui.PlayOneShot(Combat.CombatSounds.UiHover, 0.5f);
                _hovered = _hoverThisFrame;
            }
        }
    }
}
