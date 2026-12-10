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

        // Play-test: the toolbox at a camp was easy to miss. A small warm work light over it, and the first time the
        // player comes near one, a hint says what it's for.
        static bool _hinted;
        Transform _player;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => _hinted = false;

        void Start()
        {
            var go = new GameObject("WorkLight");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 0.9f;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.82f, 0.5f); l.range = 2.6f; l.intensity = 1.4f; l.shadows = LightShadows.None;
        }

        void Update()
        {
            if (_hinted || Time.frameCount % 20 != 0) return;
            if (_player == null) { var p = FindAnyObjectByType<Subject22.Player.FirstPersonController>(); if (p == null) return; _player = p.transform; }
            if ((_player.position - transform.position).sqrMagnitude > 16f) return;
            _hinted = true;
            Subject22.UI.ScreenUI.Hint("A *toolbox*: press *E* at it to *craft* (bandages, arrows, paddles) from what you've found.", 6f);
        }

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
