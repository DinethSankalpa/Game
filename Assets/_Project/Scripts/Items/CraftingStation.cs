using Subject22.Interaction;
using UnityEngine;

namespace Subject22.Items
{
    /// <summary>
    /// A place to craft (TODO I4; GDD: "at camps players can eat, craft, sleep and fast travel"). Tap E to open the
    /// player's <see cref="Crafting"/> window. Step 8 puts one (a stand-in toolbox) next to every campsite.
    /// </summary>
    public sealed class CraftingStation : MonoBehaviour, IInteractable
    {
        [SerializeField] string label = "Campsite";

        public string Label => label;
        public void Configure(string where) => label = where;

        public float HoldDuration => 0f;
        public string GetPrompt(PlayerInteractor interactor) => "Craft";
        public bool CanInteract(PlayerInteractor interactor) => interactor != null && interactor.GetComponent<Crafting>() != null && !Crafting.IsOpen;

        public void Interact(PlayerInteractor interactor)
        {
            var crafting = interactor != null ? interactor.GetComponent<Crafting>() : null;
            if (crafting != null) crafting.Open(label);
        }
    }
}
