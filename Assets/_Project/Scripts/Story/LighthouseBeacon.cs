using Subject22.Audio;
using Subject22.Interaction;
using Subject22.Items;
using Subject22.UI;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// Act VII on the lighthouse gallery (GDD Act VII, TODO P9): four beats on one spot, in order.
    /// 1. Smash the cracked old lamp glass (glass shards, a crash).
    /// 2. Fit the spare lens from the forgotten houses into the empty ring (uses the Spare Lens).
    /// 3. Light the signal fire in the drum behind it: 20 Wood and half the gasoline can per attempt
    ///    (the first attempt leaves half the can, the second uses it up). The fire burns and the lens throws a beam.
    /// 4. Signal with the cardboard shutter: it covers and uncovers the beam in S-O-S, then "No answer."
    /// Each beat sets a story flag, so a loaded save shows the right state and the objectives follow it.
    /// The second midnight attempt, the Morse reply, the helicopter and the slow lens carry are story/cutscene work.
    /// Placed by Subject 22 > Build Steps > 8 (PlayableBuilder) on SignalFire_GlassLens_Point.
    /// </summary>
    public sealed class LighthouseBeacon : MonoBehaviour, IInteractable
    {
        public const string SmashedFlag = "act7_lamp_smashed";
        public const string LensFlag = "act7_lens_fitted";
        public const string LitFlag = "act7_beacon_lit";
        public const string SignalledFlag = "act7_signalled";
        /// <summary>Set by the first lighting: half the gasoline can is left. The second lighting uses the can up.</summary>
        public const string GasolineHalfFlag = "act7_gasoline_half_used";
        public const int WoodPerAttempt = 20;

        [SerializeField] ItemDefinition spareLens;
        [SerializeField] ItemDefinition wood;
        [SerializeField] ItemDefinition gasoline;
        [SerializeField] ItemDefinition cardboard;
        [Tooltip("The cracked old lamp glass, hidden once smashed.")]
        [SerializeField] GameObject crackedGlass;
        [Tooltip("A burst of glass shards played when the lamp is smashed.")]
        [SerializeField] ParticleSystem shards;
        [Tooltip("The spare lens in the ring, shown once fitted.")]
        [SerializeField] GameObject lens;
        [Tooltip("Flames, embers, logs and the fire light, shown once lit.")]
        [SerializeField] GameObject fire;
        [Tooltip("The beam out to sea through the lens, on while the fire burns.")]
        [SerializeField] Light beam;
        [Tooltip("The cardboard sheet held over the lens while signalling.")]
        [SerializeField] GameObject shutter;

        public enum Stage { Smash, FitLens, LightFire, Signal, Done }

        // S-O-S: short, short, short, long, long, long, short, short, short.
        const string Pattern = "...---...";
        const float Short = 0.35f, Long = 1.0f, Gap = 0.35f, LetterGap = 0.9f;

        bool _signalling;
        float _signalT;
        float _beamIntensity = 1f;

        public ItemDefinition SpareLens => spareLens;
        public ItemDefinition Wood => wood;
        public ItemDefinition Gasoline => gasoline;
        public ItemDefinition Cardboard => cardboard;
        public GameObject CrackedGlass => crackedGlass;
        public GameObject Lens => lens;
        public GameObject Fire => fire;
        public Light Beam => beam;
        public GameObject Shutter => shutter;

        public void Configure(ItemDefinition lensItem, ItemDefinition woodItem, ItemDefinition gasItem, ItemDefinition cardboardItem,
                              GameObject glass, ParticleSystem shardBurst, GameObject lensObject, GameObject fireObject, Light beamLight, GameObject shutterObject)
        {
            spareLens = lensItem; wood = woodItem; gasoline = gasItem; cardboard = cardboardItem;
            crackedGlass = glass; shards = shardBurst; lens = lensObject; fire = fireObject; beam = beamLight; shutter = shutterObject;
        }

        public static Stage Current
        {
            get
            {
                if (!StoryState.Has(SmashedFlag)) return Stage.Smash;
                if (!StoryState.Has(LensFlag)) return Stage.FitLens;
                if (!StoryState.Has(LitFlag)) return Stage.LightFire;
                if (!StoryState.Has(SignalledFlag)) return Stage.Signal;
                return Stage.Done;
            }
        }

        void Awake()
        {
            if (beam != null) _beamIntensity = beam.intensity;
        }

        void OnEnable()
        {
            StoryState.FlagSet += OnFlag;
            Refresh();
        }

        void OnDisable()
        {
            StoryState.FlagSet -= OnFlag;
            _signalling = false;
        }

        void OnFlag(string flag)
        {
            if (flag.StartsWith("act7_")) Refresh();
        }

        /// <summary>Show the pieces that match the flags (also after a save is loaded).</summary>
        void Refresh()
        {
            if (crackedGlass != null) crackedGlass.SetActive(!StoryState.Has(SmashedFlag));
            if (lens != null) lens.SetActive(StoryState.Has(LensFlag));
            bool lit = StoryState.Has(LitFlag);
            if (fire != null) fire.SetActive(lit);
            if (beam != null) { beam.enabled = lit && StoryState.Has(LensFlag); beam.intensity = _beamIntensity; }
            if (shutter != null && !_signalling) shutter.SetActive(false);
        }

        // ------------------------------------------------------------------ IInteractable

        public float HoldDuration
        {
            get
            {
                switch (Current)
                {
                    case Stage.Smash: return 1f;
                    case Stage.FitLens: return 1.5f;
                    case Stage.LightFire: return 2f;
                    default: return 0f;
                }
            }
        }

        public string GetPrompt(PlayerInteractor interactor)
        {
            var inv = interactor != null ? interactor.Inventory : null;
            if (_signalling) return "Signalling...";
            switch (Current)
            {
                case Stage.Smash:
                    return "Smash the cracked lamp";
                case Stage.FitLens:
                    return Has(inv, spareLens) ? "Fit the spare lens" : "The lamp ring is empty. It needs a lens";
                case Stage.LightFire:
                {
                    int w = inv != null && wood != null ? inv.Count(wood) : 0;
                    bool gas = Has(inv, gasoline);
                    if (w >= WoodPerAttempt && gas) return $"Light the signal fire ({WoodPerAttempt} wood, gasoline)";
                    if (w < WoodPerAttempt && !gas) return $"Needs {WoodPerAttempt} wood ({w}) and gasoline";
                    return w < WoodPerAttempt ? $"Needs {WoodPerAttempt} wood ({w})" : "Needs gasoline to light it";
                }
                case Stage.Signal:
                    return Has(inv, cardboard) ? "Signal with the cardboard shutter" : "Needs cardboard to make a shutter";
                default:
                    return Has(inv, cardboard) ? "Signal again" : "The beacon burns";
            }
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            if (_signalling || interactor == null) return false;
            var inv = interactor.Inventory;
            switch (Current)
            {
                case Stage.Smash: return true;
                case Stage.FitLens: return Has(inv, spareLens);
                case Stage.LightFire: return inv != null && wood != null && inv.Count(wood) >= WoodPerAttempt && Has(inv, gasoline);
                default: return Has(inv, cardboard);
            }
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (!CanInteract(interactor)) return;
            var inv = interactor.Inventory;
            switch (Current)
            {
                case Stage.Smash:
                    if (shards != null) shards.Play(true);
                    PlaySound("World.GlassBreak", "Combat.Clang");
                    StoryState.Set(SmashedFlag);
                    ScreenUI.Say("Cracked right through. It'd never have focused anything.");
                    break;
                case Stage.FitLens:
                    inv.Remove(spareLens);
                    StoryState.Set(LensFlag);
                    ScreenUI.Say("Same ring. It fits.");
                    break;
                case Stage.LightFire:
                    inv.Remove(wood, WoodPerAttempt);
                    if (StoryState.Has(GasolineHalfFlag)) { inv.Remove(gasoline); StoryState.Clear(GasolineHalfFlag); ScreenUI.Hint("Used the last of the gasoline.", 3f); }
                    else { StoryState.Set(GasolineHalfFlag); ScreenUI.Hint("Used half the gasoline can. Half is left for another try.", 4f); }
                    PlaySound("World.FireIgnite", "Combat.Swing");
                    StoryState.Set(LitFlag);
                    ScreenUI.Say("Through the lens it's bright enough. Now someone has to see it.");
                    break;
                default:
                    _signalling = true;
                    _signalT = 0f;
                    ScreenUI.Hint("Covering and uncovering the beam: S-O-S.", 4f);
                    break;
            }
        }

        static bool Has(Inventory inv, ItemDefinition item) => inv != null && item != null && inv.Has(item);

        void PlaySound(string key, string fallback)
        {
            var clip = SoundBank.Pick(key);
            if (clip == null) clip = SoundBank.Pick(fallback);
            if (clip != null) AudioSource.PlayClipAtPoint(clip, transform.position, 1f);
        }

        // ------------------------------------------------------------------ the shutter

        /// <summary>Total length of the S-O-S pattern in seconds.</summary>
        public static float PatternSeconds
        {
            get
            {
                float t = 0f;
                for (int i = 0; i < Pattern.Length; i++)
                {
                    t += (Pattern[i] == '.' ? Short : Long) + Gap;
                    if (i % 3 == 2) t += LetterGap;
                }
                return t;
            }
        }

        /// <summary>Is the beam uncovered at this time into the pattern?</summary>
        static bool OpenAt(float t)
        {
            for (int i = 0; i < Pattern.Length; i++)
            {
                float on = Pattern[i] == '.' ? Short : Long;
                if (t < on) return true;
                t -= on;
                float off = Gap + (i % 3 == 2 ? LetterGap : 0f);
                if (t < off) return false;
                t -= off;
            }
            return false;
        }

        void Update()
        {
            if (!_signalling) return;
            // Starts covered for a moment, then the pattern.
            _signalT += Time.deltaTime;
            float t = _signalT - 0.8f;
            bool open = t >= 0f && OpenAt(t);
            if (shutter != null) shutter.SetActive(!open);
            if (beam != null) beam.intensity = open ? _beamIntensity : _beamIntensity * 0.05f;
            if (t < PatternSeconds + 0.6f) return;
            _signalling = false;
            StoryState.Set(SignalledFlag);
            Refresh();
            ScreenUI.Say("Nothing. No answer.");
        }
    }
}
