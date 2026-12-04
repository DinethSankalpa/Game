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

        public virtual string GetPrompt(PlayerInteractor interactor) => blocked && !string.IsNullOrEmpty(blockedPrompt) ? blockedPrompt : prompt;
        public virtual bool CanInteract(PlayerInteractor interactor) => !blocked;

        public virtual void Interact(PlayerInteractor interactor)
        {
            Used = true;
            if (!string.IsNullOrEmpty(debugMessage)) Debug.Log($"[{name}] {debugMessage}", this);
            onInteract.Invoke();
            if (oneShot) enabled = false;
        }
    }
}
