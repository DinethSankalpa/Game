using Subject22.Items;
using UnityEngine;
using UnityEngine.Events;

namespace Subject22.Interaction
{
    /// <summary>
    /// General-purpose interactable: set the prompt, optionally a hold time, and wire up
    /// <see cref="onInteract"/> in the Inspector. Use it for story beats such as "Operate Radio",
    /// "Inspect Clock" or "Eat Can of Food" until they get dedicated scripts.
    /// </summary>
    public class Interactable : MonoBehaviour, IInteractable
    {
        [SerializeField] string prompt = "Use";
        [Tooltip("0 = tap E. Above 0 = hold E for this many seconds.")]
        [SerializeField] float holdDuration;
        [Tooltip("Turn off after the first use, so the prompt no longer appears.")]
        [SerializeField] bool oneShot = true;
        [Tooltip("When set, the interactable shows this text greyed out instead of the prompt.")]
        [SerializeField] bool blocked;
        [SerializeField] string blockedPrompt = "";

        [Tooltip("Items needed to use it, e.g. 20 Wire + 5 Scrap Metal for the antenna (tick Consume to use them up).")]
        [SerializeField] ItemRequirement requires = new ItemRequirement();

        [Header("Story")]
        [Tooltip("Monologue lines said when used, shown as subtitles.")]
        [TextArea] [SerializeField] string[] sayLines = new string[0];
        [Tooltip("Story flag set when used, e.g. act1_radio_tested.")]
        [SerializeField] string setsFlag = "";

        [Tooltip("Optional: printed to the Console when used. Handy for placeholders before the real behaviour exists.")]
        [SerializeField] string debugMessage = "";

        [SerializeField] UnityEvent onInteract = new UnityEvent();

        public UnityEvent OnInteract => onInteract;
        public float HoldDuration => holdDuration;
        public bool Used { get; private set; }

        public string Prompt { get => prompt; set => prompt = value; }

        /// <summary>Block or unblock it from code, e.g. until the player has found an item.</summary>
        public void SetBlocked(bool isBlocked, string reason = null)
        {
            blocked = isBlocked;
            if (reason != null) blockedPrompt = reason;
        }

        bool IsWarRadio => setsFlag == Story.Act1Bunker.FlagRadioTested;
        bool IsFuseBox => setsFlag == World.BunkerPower.PowerFlag;
        bool IsGenerator => setsFlag == World.BunkerPower.GeneratorFlag;

        public virtual string GetPrompt(PlayerInteractor interactor)
        {
            if (IsWarRadio) return Story.WarRadio.Prompt();
            if (IsFuseBox) return World.BunkerPower.BoxPrompt(interactor);
            if (IsGenerator) return World.BunkerPower.GeneratorPrompt();
            if (blocked && !string.IsNullOrEmpty(blockedPrompt)) return blockedPrompt;
            if (!requires.IsMet(interactor?.Inventory)) return requires.MissingText(interactor?.Inventory);
            return prompt;
        }

        public virtual bool CanInteract(PlayerInteractor interactor) =>
            IsWarRadio ? Story.WarRadio.CanUse() && !UI.CutsceneVideo.Active
            : IsFuseBox ? World.BunkerPower.CanUseBox(interactor) || !Story.ActGate.Enforced && !Story.StoryState.Has(World.BunkerPower.PowerFlag)
            : IsGenerator ? World.BunkerPower.CanUseGenerator() || !Story.ActGate.Enforced && !Story.StoryState.Has(World.BunkerPower.GeneratorFlag)
            : !blocked && requires.IsMet(interactor?.Inventory);

        public virtual void Interact(PlayerInteractor interactor)
        {
            // The war radio runs its own story stages (Story/WarRadio) and stays usable across the acts.
            if (IsWarRadio) { Story.WarRadio.Use(interactor, () => Used = true); return; }
            if (IsFuseBox)
            {
                // Developer mode (no act gates): straight to light.
                if (!Story.ActGate.Enforced && !World.BunkerPower.CanUseBox(interactor))
                { Story.StoryState.Set(World.BunkerPower.WiredFlag); Story.StoryState.Set(World.BunkerPower.GeneratorFlag); Story.StoryState.Set(World.BunkerPower.PowerFlag); return; }
                World.BunkerPower.UseBox(interactor); return;
            }
            if (IsGenerator)
            {
                if (!Story.ActGate.Enforced && !World.BunkerPower.CanUseGenerator()) Story.StoryState.Set(World.BunkerPower.WiredFlag);
                World.BunkerPower.UseGenerator(); return;
            }
            CompleteInteraction(interactor);
        }

        void CompleteInteraction(PlayerInteractor interactor)
        {
            Used = true;
            requires.ConsumeFrom(interactor?.Inventory);
            if (!string.IsNullOrEmpty(debugMessage)) Debug.Log($"[{name}] {debugMessage}", this);
            UI.ScreenUI.Say(sayLines);
            Story.StoryState.Set(setsFlag);
            onInteract.Invoke();
            if (oneShot) enabled = false;
        }
    }
}
