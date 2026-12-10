using Subject22.Interaction;
using Subject22.Player;
using Subject22.UI;

namespace Subject22.Story
{
    /// <summary>
    /// The war radio in the starting bunker, in the order agreed after the 9 Dec play-test (Docs/VOICE_LINES.md):
    /// <list type="number">
    /// <item>Act I, first thing: the "radio_knobs" video, then "...Probably the batteries died. Almost ten years down
    /// here. Time to see what's left outside." (<see cref="Act1Bunker.FlagRadioTested"/>; the hatch opens after it).</item>
    /// <item>Act I, back with the clock's batteries: fit them; still only static (<see cref="FlagPowered"/>).</item>
    /// <item>Act III, after the radio woke him ("radio_wakeup" video at the Act II sleep): a voice, then the Morse SOS
    /// (<see cref="MorseDecoder"/>); then the radio dies again (<see cref="FlagMorse"/>).</item>
    /// </list>
    /// Used by the radio's <see cref="Interactable"/> (the one whose flag is act1_radio_tested).
    /// </summary>
    public static class WarRadio
    {
        public const string FlagPowered = "act1_radio_powered";
        public const string FlagMorse = "radio_morse_decoded";
        const string VideoSeen = "cutscene_radio_knobs_seen";

        enum Stage { First, Batteries, Morse, Dead }

        static Stage Now()
        {
            if (!StoryState.Has(Act1Bunker.FlagRadioTested)) return Stage.First;
            if (StoryState.Has("act1_clock_batteries") && !StoryState.Has(FlagPowered)) return Stage.Batteries;
            if (StoryState.Has("act2_slept") && !StoryState.Has(FlagMorse)) return Stage.Morse;
            return Stage.Dead;
        }

        public static string Prompt() => Now() switch
        {
            Stage.First => "Try the radio",
            Stage.Batteries => "Fit the batteries in the radio",
            Stage.Morse => "Answer the radio",
            _ => "The radio is dead",
        };

        public static bool CanUse() => Now() != Stage.Dead && !ScreenUI.IsSpeaking && !CutsceneVideo.Active;

        /// <summary>Runs the current stage; calls <paramref name="done"/> when it is over.</summary>
        public static void Use(PlayerInteractor interactor, System.Action done)
        {
            if (!CanUse()) return;
            var player = interactor != null ? interactor.GetComponent<FirstPersonController>() : null;
            switch (Now())
            {
                case Stage.First:
                    void Dead()
                    {
                        StoryState.Set(VideoSeen);
                        ScreenUI.SayThen(new[]
                        {
                            "Shit... damn it, why isn't this working? ...Probably the batteries died.",
                            "Almost ten years down here. Time to see what's left outside.",
                        }, () =>
                        {
                            StoryState.Set(Act1Bunker.FlagRadioTested);
                            done?.Invoke();
                        });
                    }
                    if (!StoryState.Has(VideoSeen) && CutsceneVideo.TryPlay(player, "radio_knobs", Dead,
                            (1f, "Hello? This is... hello? Anyone copy?"))) return;
                    ScreenUI.Say("Hello? This is... hello? Anyone copy?", 3f);
                    Dead();
                    return;

                case Stage.Batteries:
                    ScreenUI.SayThen(new[]
                    {
                        "Come on, come on... ...Still nothing. Signal must be dead.",
                        "Ohh, come on... Let's see what happens in the morning.",
                    }, () =>
                    {
                        StoryState.Set(FlagPowered);
                        done?.Invoke();
                    });
                    return;

                case Stage.Morse:
                    ScreenUI.Say("I'm here! I'm here— can you hear me?", 3f);
                    MorseDecoder.Open(interactor, () =>
                    {
                        StoryState.Set(FlagMorse);
                        ScreenUI.Say(new[]
                        {
                            "S... O... S. Someone's out there. And they're in trouble.",
                            "No, no, stay on— damn it! Dead again.",
                            "That blood at the camp led into the woods. If someone's alive, that's where they went. Torch, food, sword.",
                        });
                        done?.Invoke();
                    });
                    return;

                default:
                    ScreenUI.Hint("It's dead.", 2f);
                    return;
            }
        }
    }
}
