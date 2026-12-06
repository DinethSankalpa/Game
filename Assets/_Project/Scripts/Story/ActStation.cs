using System;
using Subject22.Interaction;
using UnityEngine;

namespace Subject22.Story
{
    public sealed class ActStation : MonoBehaviour, IInteractable
    {
        public float HoldDuration { get; private set; }
        string prompt;
        Func<bool> available;
        Action perform;

        public void Configure(string text, float seconds, Func<bool> ready, Action use)
        {
            prompt = text;
            HoldDuration = seconds;
            available = ready;
            perform = use;
        }

        public bool CanInteract(PlayerInteractor user) => enabled && available();
        public string GetPrompt(PlayerInteractor user) => CanInteract(user) ? prompt : "Follow your current objective";
        public void Interact(PlayerInteractor user)
        {
            if (CanInteract(user)) perform();
        }
    }
}
