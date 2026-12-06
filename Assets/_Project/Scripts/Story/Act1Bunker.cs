using Subject22.Interaction;
using Subject22.Items;
using Subject22.Player;
using Subject22.UI;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// Act I opening in the bunker (GDD Part 4, Act I gameplay flow):
    /// wake by the bed (vitals hidden) → [E] Eat Can of Food (vitals + tutorial) → [E] Operate Radio
    /// (dead) → [E] Climb Ladder → [E] Open Hatch (blinding noon light) → outside. The cliff-edge line
    /// is a separate StoryTrigger. Built by Subject 22 > Build Act I Bunker.
    /// </summary>
    public class Act1Bunker : MonoBehaviour
    {
        public const string FlagStarted = "act1_started";
        public const string FlagAteFood = "act1_ate_food";
        public const string FlagRadioTested = "act1_radio_tested";
        public const string FlagHatchOpened = "act1_hatch_opened";

        [Tooltip("Start the game in the bunker. Turn off to test other areas from wherever the Player is placed.")]
        [SerializeField] bool startPlayerInBunker = true;

        [Header("Points")]
        [SerializeField] Transform bedSpawn;
        [SerializeField] Transform ladderBottom;
        [SerializeField] Transform ladderTop;
        [SerializeField] Transform surfaceExit;

        [Header("Interactables")]
        [SerializeField] Pickup food;
        [SerializeField] Interactable ladder;
        [SerializeField] Interactable hatch;
        [SerializeField] Interactable exteriorHatch;

        [Header("Text")]
        [SerializeField] string controlsHint = "WASD to move, mouse to look. Press E to use things.";
        [SerializeField] string vitalsHint = "Health and stamina are top-left. Food restores both. Sprinting, jumping and long trips use stamina.";
        [SerializeField] string needFoodPrompt = "I should eat something first.";
        [SerializeField] string needRadioPrompt = "Check the radio first.";
        [SerializeField] string outsideHint = "Look around.";

        FirstPersonController _player;
        PlayerDebugHUD _hud;

        void Start()
        {
            _player = FindAnyObjectByType<FirstPersonController>();
            if (_player == null) { Debug.LogWarning("Act I: no Player in the scene.", this); enabled = false; return; }
            _hud = _player.GetComponent<PlayerDebugHUD>();
            if (!_player.TryGetComponent<Survivor>(out var survivor)) survivor = _player.gameObject.AddComponent<Survivor>();
            survivor.Respawn = bedSpawn;
            if (startPlayerInBunker && food && ladder && hatch && exteriorHatch)
                _player.gameObject.AddComponent<ActJourney>().Init(food, ladder.transform, hatch.transform, exteriorHatch.transform);

            if (food != null) food.OnPickedUp.AddListener(OnAteFood);
            if (ladder != null) ladder.OnInteract.AddListener(ClimbLadder);
            if (hatch != null) hatch.OnInteract.AddListener(OpenHatch);
            if (exteriorHatch != null) exteriorHatch.OnInteract.AddListener(EnterBunker);

            if (startPlayerInBunker && !StoryState.Has(FlagStarted))
            {
                StoryState.Set(FlagStarted);
                if (bedSpawn != null) _player.Teleport(bedSpawn.position, bedSpawn.eulerAngles.y);
                if (_hud != null) _hud.ShowVitals = false;
                ScreenUI.FadeThrough(Color.black, 0f, null, 1f, 2f); // open on black, like waking up
                Invoke(nameof(ShowControlsHint), 2.5f);
            }
        }

        void Update()
        {
            // The ladder waits until the player has eaten and tried the radio (GDD order).
            if (ladder == null) return;
            bool ate = StoryState.Has(FlagAteFood) || !startPlayerInBunker;
            bool radioDone = StoryState.Has(FlagRadioTested) || !startPlayerInBunker;
            ladder.SetBlocked(!(ate && radioDone), !ate ? needFoodPrompt : needRadioPrompt);
        }

        void ShowControlsHint() => ScreenUI.Hint(controlsHint, 6f);

        void OnAteFood()
        {
            StoryState.Set(FlagAteFood);
            if (_hud != null) _hud.ShowVitals = true;
            ScreenUI.Hint(vitalsHint, 7f);
        }

        void ClimbLadder() => Move(ladderTop, Color.black, 0.35f, 0.15f, 0.4f);

        void OpenHatch()
        {
            if (StoryState.Has(FlagHatchOpened))
            {
                Move(surfaceExit, Color.black, 0.3f, 0.1f, 0.4f);
                return;
            }
            // First Sunlight: blinding noon glare after ten years underground.
            StoryState.Set(FlagHatchOpened);
            Move(surfaceExit, Color.white, 0.15f, 0.6f, 3f);
            Invoke(nameof(ShowOutsideHint), 3.5f);
        }

        void ShowOutsideHint() => ScreenUI.Hint(outsideHint, 4f);

        void EnterBunker() => Move(ladderBottom, Color.black, 0.35f, 0.15f, 0.4f);

        void Move(Transform target, Color colour, float outSeconds, float hold, float inSeconds)
        {
            if (target == null || _player == null) return;
            _player.InputEnabled = false;
            ScreenUI.FadeThrough(colour, outSeconds, () =>
            {
                _player.Teleport(target.position, target.eulerAngles.y);
                if (_player.TryGetComponent<ActJourney>(out var journey)) journey.Inside = target != surfaceExit;
                _player.InputEnabled = true;
            }, hold, inSeconds);
        }
    }
}
