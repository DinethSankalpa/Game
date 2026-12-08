using System.Collections.Generic;
using Subject22.Combat;
using Subject22.Interaction;
using Subject22.Items;
using Subject22.Player;
using Subject22.Story;
using Subject22.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.UI
{
    /// <summary>
    /// Field-guide cards, like Far Cry Primal's (see references/): the first time a mechanic comes up, the game pauses,
    /// a translucent black layer fades in, and a card shows a title and up to three example pictures, each with a
    /// short caption where the keys and key words are gold. E, Space, Enter or Esc closes it and the game resumes.
    /// Each card is shown once ("tut_{id}" story flag, so saves remember it).
    ///
    /// Pictures: Resources/Tutorials/*.png, rendered from the real world by Subject 22 > Capture Tutorial Images.
    /// A missing picture shows as a dark panel with the card's icon.
    /// Sits on the Player (step 6). Cards can be shown from anywhere with <see cref="Show"/>.
    /// </summary>
    public sealed class TutorialCards : MonoBehaviour
    {
        public struct Panel { public string image, text; public Panel(string image, string text) { this.image = image; this.text = text; } }
        public struct Card { public string id, title; public Panel[] panels; }

        static Card C(string id, string title, params Panel[] panels) => new Card { id = id, title = title, panels = panels };
        static Panel P(string image, string text) => new Panel(image, text);

        /// <summary>Every card. Keys are the defaults in FirstPersonController, PlayerTraversal, PlayerCombat and Boat.</summary>
        public static readonly Card[] Cards =
        {
            C("moving", "MOVING QUIETLY",
                P("tut_woods", "Press *C* to *crouch* and *Z* to go *prone*. Low and slow, animals notice you later."),
                P("tut_vault", "Hold *W* and press *Space* in front of a wall, rock or crate to *vault* or *climb* onto it."),
                P("tut_cliff", "*Shift* sprints, but it costs *stamina*. When the bar runs out you have to stop and breathe.")),
            C("mutated", "MUTATED ANIMALS",
                P("tut_dog", "The radiation changed the animals. A ring over their heads fills as they *notice* you."),
                P("tut_wolf", "*White* means unaware, *yellow* means it has noticed you, *red* means it is *hunting*."),
                P("tut_bear", "Bosses are far stronger. Watch their *health bar* at the top, and don't fight them tired.")),
            C("fighting", "FIGHTING",
                P("tut_wolf", "*Left click* for a light attack. Hold *Shift* and *left click* for a heavy one. Each swing costs stamina."),
                P("tut_dog", "A *yellow* glow before an attack means you can *parry* it: press *Q* just before it lands."),
                P("tut_bear", "A *red* glow can't be parried: *dodge* with *Left Ctrl*. A perfect parry or dodge slows time.")),
            C("radiation", "RADIATION",
                P("tut_radpond", "Glowing green water is *radioactive*. Standing or swimming in it drains your *health*."),
                P("tut_radpool", "Smaller pools are scattered around the island. Stay on the *stepping stones* and get out fast."),
                P("tut_cave", "Radiation is why the animals are *mutated*. Their glow means the same danger.")),
            C("swimming", "SWIMMING",
                P("tut_lake", "*W* swims where you look, *Shift* swims faster. Swimming too long tires you out."),
                P("tut_lake2", "*C* dives under. Watch the *breath* bar, and press *Space* to rise before it runs out."),
                P("tut_dock", "Swim up to a low bank or a dock and press *Space* to *climb out*.")),
            C("rowing", "ROWING",
                P("tut_boat", "*W* and *S* row forwards and back, *A* and *D* steer. Paddling costs stamina."),
                P("tut_lake", "Deep water hides things. If the boat breaks, swim for the nearest shore."),
                P("tut_dock", "Press *E* to get out at a dock or shore.")),
            C("looting", "LOOTING",
                P("tut_crate", "Sparkling things can be searched. Look at one and tap *E* to *loot* it. Things the story needs take a *long press*: hold *E* until the ring fills."),
                P("tut_can", "Food cans restore *stamina*, which is also your hunger. Hold *Tab* to open the *wheel* and eat."),
                P("tut_bag", "Some loot is locked behind the story or a better tool, like the *Tier 2 crowbar*.")),
            C("healing", "HEALING AND REST",
                P("tut_can", "You're hurt. *Eat* from the wheel (*Tab*) to recover, and keep away from radiation."),
                P("tut_bed", "Hold *E* on a bed or bedroll to *sleep*: time moves on and your stamina refills."),
                P("tut_campfire", "Campsites are safe places. Open the map with *M* to *fast travel* between the ones you've found.")),
            C("crafting", "MATERIALS",
                P("tut_crate", "*Scrap*, *wire*, *tape* and *wood* are materials. They're listed on the right of the *wheel* (*Tab*)."),
                P("tut_antenna", "The story needs them: *20 wires* and *5 scrap* repair the antenna above the bunker."),
                P("tut_campfire", "Keep everything you find: *arrows*, *paddles* and the *boat* are made from them.")),
            C("squeeze", "A TIGHT GAP",
                P("tut_cave", "The way on is a *low gap* under the rock, too tight to walk or crouch through."),
                P("tut_cave", "Press *Z* to go *prone* and crawl through with *W*. Press *Z* again to get up on the other side.")),
            C("lights", "LIGHT",
                P("tut_cave", "Press *F* to switch between the lights you carry: the *electric torch*, a *lantern* or a *firetorch*."),
                P("tut_bed", "A firetorch needs a *lighter*. It burns out in time, so don't waste it."),
                P("tut_woods", "Nights are dark. The clock runs on, and sleeping skips to morning.")),
        };

        readonly Queue<Card> _queue = new Queue<Card>();
        Card? _showing;
        float _shownAt;
        float _oldScale = 1f;
        bool _oldInput = true;
        CursorLockMode _oldLock;
        readonly Dictionary<string, Texture2D> _images = new Dictionary<string, Texture2D>();

        FirstPersonController _fpc;
        PlayerTraversal _trav;
        PlayerInteractor _interactor;
        Survivor _survivor;
        Inventory _bag;
        float _nextCheck, _outsideSince = -1f;
        Creature[] _creatures;
        float _nextCreatureScan;

        public static TutorialCards Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance._showing.HasValue;
        /// <summary>True on the frame a card was closed (so Esc doesn't also open the pause menu).</summary>
        public static bool ClosedThisFrame => Instance != null && Instance._closedFrame == Time.frameCount;
        int _closedFrame = -1;

        void Awake()
        {
            Instance = this;
            _fpc = GetComponent<FirstPersonController>();
            _trav = GetComponent<PlayerTraversal>();
            _interactor = GetComponent<PlayerInteractor>();
            _survivor = GetComponent<Survivor>();
            _bag = GetComponent<Inventory>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_showing.HasValue) Time.timeScale = 1f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        /// <summary>Queue a card by id (once per save). Force shows it again.</summary>
        public static void Show(string id, bool force = false)
        {
            var me = Instance;
            if (me == null) return;
            if (!force && StoryState.Has("tut_" + id)) return;
            foreach (var c in Cards)
                if (c.id == id)
                {
                    foreach (var q in me._queue) if (q.id == id) return;
                    if (me._showing.HasValue && me._showing.Value.id == id) return;
                    StoryState.Set("tut_" + id);
                    me._queue.Enqueue(c);
                    return;
                }
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (_showing.HasValue)
            {
                if (Time.unscaledTime - _shownAt > 0.6f && kb != null &&
                    (kb[Key.E].wasPressedThisFrame || kb[Key.Space].wasPressedThisFrame || kb[Key.Enter].wasPressedThisFrame || kb[Key.Escape].wasPressedThisFrame))
                    Close();
                return;
            }
            if (_queue.Count > 0 && CanOpen()) { Open(_queue.Dequeue()); return; }
            if (Time.unscaledTime >= _nextCheck) { _nextCheck = Time.unscaledTime + 0.25f; Triggers(); }
        }

        bool CanOpen() =>
            !PauseMenu.IsOpen && !InventoryWheel.AnyOpen && !WorldMap.IsOpen && Time.timeScale > 0.5f &&
            (_survivor == null || !_survivor.Recovering) && (_fpc == null || _fpc.InputEnabled) && Time.timeSinceLevelLoad > 3f;

        void Open(Card c)
        {
            _showing = c;
            _shownAt = Time.unscaledTime;
            _oldScale = Time.timeScale;
            Time.timeScale = 0f;
            if (_fpc != null) { _oldInput = _fpc.InputEnabled; _fpc.InputEnabled = false; }
            _oldLock = Cursor.lockState;
            AudioListener.pause = true;
        }

        void Close()
        {
            _showing = null;
            _closedFrame = Time.frameCount;
            Time.timeScale = _oldScale <= 0f ? 1f : _oldScale;
            if (_fpc != null) _fpc.InputEnabled = _oldInput;
            Cursor.lockState = _oldLock;
            AudioListener.pause = false;
        }

        // ------------------------------------------------------------------ when each card comes up

        void Triggers()
        {
            // Out of the bunker for a few seconds: how to move.
            bool outside = StoryState.Has("obj_a1_out") || StoryState.Has("act1_complete");
            if (outside && _outsideSince < 0f) _outsideSince = Time.time;
            if (outside && Time.time - _outsideSince > 4f) Show("moving");

            if (Time.time - RadiationZone.LastExposure < 1f) Show("radiation");
            if (_trav != null && _trav.Swimming) Show("swimming");
            foreach (var boat in Object.FindObjectsByType<Boat>(FindObjectsSortMode.None)) if (boat.Aboard) Show("rowing");

            if (_interactor != null && _interactor.Current is Pickup) Show("looting");
            if (_interactor != null && _interactor.Current is Subject22.Story.SleepSpot) Show("healing");
            if (_survivor != null && _survivor.Health < _survivor.Max * 0.5f && !_survivor.Recovering) Show("healing");
            if (_bag != null)
                foreach (var kv in _bag.Items)
                {
                    if (kv.Value <= 0) continue;
                    if (kv.Key.Category == ItemCategory.Material) Show("crafting");
                    string n = kv.Key.name;
                    if (n == "ElectricTorch" || n == "Lantern" || n == "Firetorch") Show("lights");
                }

            // A mutated animal close by and awake: first what they are, then how to fight.
            if (Time.time >= _nextCreatureScan)
            {
                _nextCreatureScan = Time.time + 1.5f;
                _creatures = Object.FindObjectsByType<Creature>(FindObjectsSortMode.None);
            }
            if (_creatures != null)
                foreach (var c in _creatures)
                {
                    if (c == null || !c.enabled || !c.Alive) continue;
                    if ((c.transform.position - transform.position).sqrMagnitude > 24f * 24f) continue;
                    if (!ActGate.Enforced || c.AwakeNow) { Show("mutated"); Show("fighting"); break; }
                }
        }

        // ------------------------------------------------------------------ drawing

        Texture2D Image(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!_images.TryGetValue(name, out var t)) { t = Resources.Load<Texture2D>("Tutorials/" + name); _images[name] = t; }
            return t;
        }

        void OnGUI()
        {
            if (!_showing.HasValue) return;
            GUI.depth = -200;
            var c = _showing.Value;
            float S = HudStyle.S;
            float a = Mathf.Clamp01((Time.unscaledTime - _shownAt) / 0.35f);
            var full = new Rect(0, 0, Screen.width, Screen.height);
            HudStyle.Fill(full, new Color(0f, 0f, 0f, 0.62f * a));
            HudStyle.Draw(full, HudStyle.Vignette, new Color(0f, 0f, 0f, 0.6f * a));

            var title = HudStyle.Style(HudStyle.Title, 46f, TextAnchor.MiddleCenter, false);
            var body = HudStyle.Style(HudStyle.Body, 20f, TextAnchor.UpperLeft);
            int n = Mathf.Max(1, c.panels.Length);
            float gap = 22f * S;
            float pw = Mathf.Min(420f * S, (Screen.width - 160f * S - gap * (n - 1)) / n);
            float ph = pw * 0.62f;
            float totalW = pw * n + gap * (n - 1);
            float x0 = (Screen.width - totalW) * 0.5f;
            float textH = 0f;
            foreach (var p in c.panels) textH = Mathf.Max(textH, HudStyle.Height(p.text, body, pw));
            float blockH = 70f * S + ph + 14f * S + textH;
            float y0 = (Screen.height - blockH) * 0.5f;
            float rise = (1f - a) * 20f * S;

            HudStyle.Text(new Rect(0, y0 + rise, Screen.width, 56f * S), c.title, title, HudStyle.Cream, a);
            HudStyle.Fill(new Rect(Screen.width * 0.5f - 40f * S, y0 + 58f * S + rise, 80f * S, 2f), new Color(HudStyle.Gold.r, HudStyle.Gold.g, HudStyle.Gold.b, a));
            float py = y0 + 70f * S + rise;
            for (int i = 0; i < c.panels.Length; i++)
            {
                var p = c.panels[i];
                var r = new Rect(x0 + i * (pw + gap), py, pw, ph);
                HudStyle.Fill(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), new Color(0f, 0f, 0f, 0.7f * a));
                var img = Image(p.image);
                if (img != null)
                {
                    var old = GUI.color; GUI.color = new Color(1f, 1f, 1f, a);
                    GUI.DrawTexture(r, img, ScaleMode.ScaleAndCrop);
                    GUI.color = old;
                }
                else
                {
                    HudStyle.Fill(r, new Color(0.1f, 0.1f, 0.11f, a));
                    HudStyle.Draw(new Rect(r.center.x - 28f * S, r.center.y - 28f * S, 56f * S, 56f * S), HudStyle.Alert, new Color(1f, 1f, 1f, 0.4f * a));
                }
                HudStyle.Text(new Rect(r.x, r.yMax + 14f * S, pw, textH + 4f), p.text, body, HudStyle.Cream, a);
            }

            // Close prompt, bottom right like the reference.
            var close = HudStyle.Style(HudStyle.BodyBold, 20f, TextAnchor.MiddleLeft, false);
            float cx = Screen.width - 170f * S, cy = Screen.height - 60f * S;
            HudStyle.KeyCap(new Vector2(cx, cy), "E", 32f * S, 0f, a);
            HudStyle.Text(new Rect(cx + 24f * S, cy - 14f * S, 120f * S, 28f * S), "Close", close, HudStyle.Cream, a);
        }
    }
}
