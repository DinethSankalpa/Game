using Subject22.Interaction;
using Subject22.Player;
using Subject22.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Subject22.Story
{
    /// <summary>
    /// Act I beats around the starting bunker's hatch, in the play-test order (Docs/VOICE_LINES.md):
    /// the hatch stays shut until the radio has been tried; the first opening plays the "opening_the_hatch" video
    /// (Openable) and then "What the hell happened out here?"; once the player is outside the hatch closes behind
    /// them (they open it again to go in); after the cliff-edge video ("at_the_edge", AreaDiscovery) he decides to
    /// look for batteries. Installs itself when the scene has the starting bunker.
    /// </summary>
    public sealed class Act1Flow : MonoBehaviour
    {
        const string SaidOutside = "act1_said_outside", SaidClosed = "act1_said_hatch_closed", SaidEdge = "act1_said_edge";

        Openable _hatch;
        Transform _player;
        float _awayFor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<Act1Flow>() != null || GameObject.Find("Zone01_StartingBunker") == null) return;
            new GameObject("Act1Flow").AddComponent<Act1Flow>();
            MacheteBox.Install();
        }

        void Start()
        {
            var bunker = GameObject.Find("Zone01_StartingBunker");
            if (bunker != null)
                foreach (var o in bunker.GetComponentsInChildren<Openable>(true))
                    if (o.transform.parent != null && o.transform.parent.name == "Bunker_LadderShaft") { _hatch = o; break; }
            var fpc = FindAnyObjectByType<FirstPersonController>();
            if (fpc != null) _player = fpc.transform;
        }

        void Update()
        {
            if (CutsceneVideo.Active || StartMenu.Active) return;

            // 1. The radio comes first.
            if (_hatch != null)
            {
                bool wait = !StoryState.Has(Act1Bunker.FlagRadioTested) && !StoryState.Has("act1_complete");
                if (wait != _hatch.IsLocked) _hatch.SetLocked(wait, "Check the radio first");
            }

            // 2. After the first-sunlight video.
            if (StoryState.Has(Act1Bunker.FlagHatchOpened) && !StoryState.Has(SaidOutside))
            {
                StoryState.Set(SaidOutside);
                ScreenUI.Say("What the hell happened out here?", 3f);
            }

            // 3. The hatch shuts behind him once he is out and away from it.
            if (_hatch != null && _player != null && _hatch.IsOpen)
            {
                Vector3 d = _player.position - _hatch.transform.position;
                bool outside = d.y > -0.6f && new Vector2(d.x, d.z).magnitude > 3.5f;
                _awayFor = outside ? _awayFor + Time.deltaTime : 0f;
                if (_awayFor > 1.5f)
                {
                    _awayFor = 0f;
                    _hatch.Close();
                    if (!StoryState.Has(SaidClosed)) { StoryState.Set(SaidClosed); ScreenUI.Say("...Guess I'm knocking next time.", 2.5f); }
                }
            }
            else _awayFor = 0f;

            // 4. After the cliff-edge video: the reason to go on.
            if (StoryState.Has("area_cliff_rim") && !StoryState.Has(SaidEdge))
            {
                StoryState.Set(SaidEdge);
                ScreenUI.Say("Okay. Think. The radio needs power. There were houses down that way... maybe something's left.", 5f);
            }
        }
    }
}
