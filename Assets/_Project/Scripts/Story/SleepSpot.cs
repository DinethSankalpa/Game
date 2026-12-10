using System;
using Subject22.Interaction;
using Subject22.UI;
using Subject22.World;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// A bed or bedroll at a campsite (GDD 3.2: "Sleep to advance time/story"). Hold E to sleep: the screen fades out,
    /// the clock jumps to the next morning (or the next evening when it's already morning), stamina refills, and
    /// <see cref="Slept"/> fires and "act{N}_slept" is set for the current objective's act (the "sleep" objectives). Placed by step 6.
    /// </summary>
    public sealed class SleepSpot : MonoBehaviour, IInteractable
    {
        public static event Action<SleepSpot> Slept;

        [SerializeField] string label = "Sleep";
        [Tooltip("Story flag needed before this bed can be slept in (empty = always), e.g. the church bunker's after the burial.")]
        [SerializeField] string requiresFlag = "";
        [SerializeField] string lockedPrompt = "Not here. Not yet.";
        bool _sleeping;

        public void Lock(string flag, string prompt) { requiresFlag = flag; lockedPrompt = prompt; }
        public string RequiresFlag => requiresFlag;
        bool Locked => !string.IsNullOrEmpty(requiresFlag) && !StoryState.Has(requiresFlag) && ActGate.Enforced;

        public float HoldDuration => 1f;
        public string GetPrompt(PlayerInteractor interactor) => Locked ? lockedPrompt : label;
        public bool CanInteract(PlayerInteractor interactor) => !_sleeping && !Locked;

        public void Interact(PlayerInteractor interactor)
        {
            _sleeping = true;
            var stamina = interactor != null ? interactor.GetComponent<Subject22.Player.PlayerStamina>() : null;
            ScreenUI.FadeThrough(Color.black, 0.8f, () =>
            {
                var clock = DayNightCycle.Instance;
                if (clock != null) clock.SkipTo(clock.Hour < 12f && clock.Hour > 5f ? 19f : 7f);
                if (stamina != null) stamina.Restore(9999f);
                var cur = Subject22.Progress.Objectives.Current;
                int act = cur.HasValue ? cur.Value.act : 1;
                string flag = $"act{act}_slept";
                void FinishSleep()
                {
                    StoryState.Set(flag);
                    Slept?.Invoke(this);
                    _sleeping = false;
                }
                if (act == 2 && cur.Value.id == "a2_sleep" && !StoryState.Has(flag) && interactor != null &&
                    CutsceneVideo.TryPlay(interactor.GetComponent<Player.FirstPersonController>(), "radio_wakeup", FinishSleep)) return;
                FinishSleep();
            }, 1.2f, 1f);
        }
    }
}
