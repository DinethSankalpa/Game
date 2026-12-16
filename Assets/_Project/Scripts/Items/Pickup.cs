using System.Collections.Generic;
using Subject22.Interaction;
using UnityEngine;
using UnityEngine.Events;

namespace Subject22.Items
{
    /// <summary>
    /// Something lying in the world that the player takes with E: "Take 5 Wood", "Take Crowbar",
    /// "Search Generator" (several items at once). Food can be eaten on the spot instead of stored.
    /// </summary>
    public class Pickup : MonoBehaviour, IInteractable
    {
        public enum AfterPickup { Hide, Destroy, Keep }

        [SerializeField] List<ItemAmount> items = new List<ItemAmount>();
        [Tooltip("Leave empty for an automatic prompt, e.g. \"Take 5 Wood\". Use for things like \"Search Generator\".")]
        [SerializeField] string customPrompt = "";
        [Tooltip("0 = tap E. Above 0 = hold E, e.g. searching a body.")]
        [SerializeField] float holdDuration;
        [Tooltip("Food is eaten immediately instead of stored, e.g. \"Eat Can of Food\" in the bunker (Act I).")]
        [SerializeField] bool consumeImmediately;
        [SerializeField] AfterPickup afterPickup = AfterPickup.Hide;
        [SerializeField] UnityEvent onPickedUp = new UnityEvent();
        [Tooltip("Optional: a story flag needed before this can be taken (e.g. crowbar_tier2 for the organizer loot boxes).")]
        [SerializeField] string requiresFlag = "";
        [Tooltip("Shown (greyed out) until the flag is set.")]
        [SerializeField] string lockedPrompt = "Locked";

        // Developer mode (pause menu) skips story locks: anything can be looted.
        bool Locked => Subject22.Story.ActGate.Enforced && !string.IsNullOrEmpty(requiresFlag) && !Subject22.Story.StoryState.Has(requiresFlag);

        bool _taken;
        public bool Taken => _taken;
        public void RestoreTaken(bool taken)
        {
            if (_taken == taken) return;
            _taken = taken;
            gameObject.SetActive(!taken);
        }

        public float HoldDuration => holdDuration * 0.5f;
        public UnityEvent OnPickedUp => onPickedUp;
        public IReadOnlyList<ItemAmount> Items => items;

        /// <summary>Set up from code (runtime loot spots).</summary>
        public void Configure(List<ItemAmount> list, string prompt, float hold)
        {
            items = list;
            customPrompt = prompt;
            holdDuration = hold;
        }

        public string GetPrompt(PlayerInteractor interactor)
        {
            if (Locked && !_taken) return lockedPrompt;
            if (!string.IsNullOrEmpty(customPrompt)) return customPrompt;
            if (items.Count == 0 || items[0].item == null) return "Take";
            if (consumeImmediately) return "Eat " + items[0].item.DisplayName;
            if (interactor != null && interactor.Inventory != null && !AnythingToTake(interactor.Inventory))
                return "Already have " + items[0].item.DisplayName;
            return items.Count == 1 ? "Take " + items[0] : "Take supplies";
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            if (_taken || interactor == null || interactor.Inventory == null || Locked) return false;
            return consumeImmediately || AnythingToTake(interactor.Inventory);
        }

        public void Interact(PlayerInteractor interactor)
        {
            var inventory = interactor.Inventory;
            foreach (var entry in items)
            {
                if (entry.item == null) continue;
                if (consumeImmediately && entry.item.IsConsumable)
                    for (int i = 0; i < entry.amount; i++) inventory.ApplyConsumable(entry.item);
                else
                    inventory.Add(entry.item, entry.amount);
            }

            onPickedUp.Invoke();
            switch (afterPickup)
            {
                case AfterPickup.Hide: _taken = true; gameObject.SetActive(false); break;
                case AfterPickup.Destroy: _taken = true; Destroy(gameObject); break;
                case AfterPickup.Keep: break; // e.g. a crate that refills; story scripts decide
            }
        }

        bool AnythingToTake(Inventory inventory)
        {
            foreach (var entry in items)
                if (entry.item != null && (!entry.item.IsUnique || !inventory.Has(entry.item)))
                    return true;
            return false;
        }
    }
}
