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
        bool _sleeping;

        public float HoldDuration => 1f;
        public string GetPrompt(PlayerInteractor interactor) => StoryWantsSleepHere() ? label : "Not tired yet.";
        public bool CanInteract(PlayerInteractor interactor) => !_sleeping && StoryWantsSleepHere();

        /// <summary>
        /// Play-test: sleep was offered at the wrong times (the bunker before Act II, the church bunker before the
        /// burial). Beds work only when the current objective is a sleep step aimed at this bed (or with the story
        /// gates off in developer mode).
        /// </summary>
        bool StoryWantsSleepHere()
        {
            if (!ActGate.Enforced) return true;
            var cur = Subject22.Progress.Objectives.Current;
            if (!cur.HasValue) return true;   // the story is over: free to rest
            string id = cur.Value.id;
            if (!(id.EndsWith("_sleep") || id.EndsWith("_rest"))) return false;
            var target = GameObject.Find(cur.Value.target);
            return target == null || (target.transform.position - transform.position).magnitude < 25f;
        }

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
                string stepFlag = cur.HasValue ? "slept_" + cur.Value.id : null;
                void FinishSleep()
                {
                    StoryState.Set(flag);
                    if (stepFlag != null) StoryState.Set(stepFlag);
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
