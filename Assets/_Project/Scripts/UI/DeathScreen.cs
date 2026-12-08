using Subject22.Player;
using Subject22.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.UI
{
    /// <summary>
    /// The death screen (TODO F5). At 0 health the view drops (<see cref="Combat.PlayerHitReaction"/>), the screen
    /// darkens and says where you'll wake: the last campsite you found, or the bunk in the starting bunker.
    /// Space, Enter or a click wakes you there with full health; your inventory is kept and the animals go
    /// back to their places (<see cref="Survivor.Recovered"/>). Until S6 (saves for every act) "the last checkpoint"
    /// is that camp.
    /// Sits on the Player (Subject 22 > Build Steps > 8) and sets <see cref="Survivor.HoldOnDeath"/>.
    /// </summary>
    [RequireComponent(typeof(Survivor))]
    public class DeathScreen : MonoBehaviour
    {
        [SerializeField] float showAfter = 1.1f;
        [SerializeField] float wakeAfter = 2.2f;
        [Tooltip("Wakes the player by itself after this long, in case no key is pressed.")]
        [SerializeField] float autoWake = 30f;

        Survivor _survivor;
        float _diedAt = -1f;
        bool _asked;
        int _deaths;
        GUIStyle _title, _sub, _prompt;

        public static bool Showing { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => Showing = false;

        void Awake() => _survivor = GetComponent<Survivor>();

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
            _deaths++;
            Showing = true;
        }

        void OnRecovered()
        {
            _diedAt = -1f;
            Showing = false;
        }

        float Since => _diedAt < 0f ? 0f : Time.time - _diedAt;

        void Update()
        {
            if (!_survivor.Dead || _asked || _diedAt < 0f) return;
            bool press = false;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (Since >= wakeAfter)
                press = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                        || (mouse != null && mouse.leftButton.wasPressedThisFrame);
            if (press || Since >= autoWake)
            {
                _asked = true;
                _survivor.Revive(WakeMessage());
            }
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

        void OnGUI()
        {
            if (!_survivor.Dead || _diedAt < 0f) return;
            float t = Since - showAfter;
            if (t <= 0f) return;
            GUI.depth = -70;   // over the HUD, under the area titles, the map and the fades
            float w = Screen.width, h = Screen.height;
            float a = Mathf.Clamp01(t / 1.2f);

            var old = GUI.color;
            GUI.color = new Color(0.04f, 0.01f, 0.01f, 0.82f * a);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);

            _title ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _sub ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            _prompt ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _title.fontSize = Mathf.RoundToInt(h / 11f);
            _sub.fontSize = Mathf.RoundToInt(h / 42f);
            _prompt.fontSize = Mathf.RoundToInt(h / 46f);

            GUI.color = new Color(0.78f, 0.12f, 0.08f, a);
            GUI.Label(new Rect(0f, h * 0.30f, w, h * 0.14f), "YOU COLLAPSED", _title);
            GUI.color = new Color(0.9f, 0.85f, 0.8f, 0.9f * a);
            string sub = _deaths > 1 ? $"Subject 22 has fallen {_deaths} times." : "Subject 22 lies still.";
            GUI.Label(new Rect(0f, h * 0.45f, w, h * 0.05f), sub, _sub);
            GUI.Label(new Rect(0f, h * 0.50f, w, h * 0.05f), $"You will wake at {Place()}, with everything you carried.", _sub);
            if (Since >= wakeAfter && !_asked)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 3f);
                GUI.color = new Color(1f, 1f, 1f, pulse * a);
                GUI.Label(new Rect(0f, h * 0.62f, w, h * 0.05f), "Press SPACE to get up", _prompt);
            }
            GUI.color = old;
        }
    }
}
