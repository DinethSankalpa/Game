namespace Subject22.Interaction
{
    /// <summary>
    /// Anything the player can use with E (GDD 3.1 "Interact / Loot"). Put it on a GameObject with a
    /// non-trigger collider; the collider can also be on a child.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>Text after the key hint, e.g. "Open Hatch". Shown greyed out when <see cref="CanInteract"/> is false.</summary>
        string GetPrompt(PlayerInteractor interactor);

        /// <summary>False shows the prompt without the key hint, e.g. "Jammed" or "Locked".</summary>
        bool CanInteract(PlayerInteractor interactor);

        /// <summary>0 = tap E. Above 0 = hold E for this many seconds (prying, looting).</summary>
        float HoldDuration { get; }

        /// <summary>Called once the tap or the full hold completes.</summary>
        void Interact(PlayerInteractor interactor);
    }
}
