using UnityEngine;
using Subject22.Interaction;
using Subject22.Player;

namespace Subject22.World
{
    public sealed class IslandPassage : MonoBehaviour, IInteractable
    {
        public Transform landing;
        public string actionText;
        public float HoldDuration => 0.25f;
        public string GetPrompt(PlayerInteractor user) => actionText;
        public bool CanInteract(PlayerInteractor user) => landing && user && user.GetComponent<FirstPersonController>();
        public void Interact(PlayerInteractor user)
        {
            if (CanInteract(user)) user.GetComponent<FirstPersonController>().Teleport(landing.position, landing.eulerAngles.y);
        }
    }
}
