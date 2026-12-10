using Subject22.Interaction;
using Subject22.Items;
using Subject22.Story;
using Subject22.UI;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// The church bunker's fuse box (play-test order, VOICE_LINES A4_20-A4_23):
    /// 1. with the connector cables from the church, hold E to wire them to the box (<see cref="WiredFlag"/>);
    /// 2. up top, the generator is started (BunkerPower.GeneratorFlag);
    /// 3. back here, hold E to switch on the fuse: the lights come on (BunkerPower.PowerFlag).
    /// The O dev key (act gates off) skips the cables and the generator. Placed by Subject 22 > Build Steps > 8.
    /// </summary>
    public sealed class FuseBox : MonoBehaviour, IInteractable
    {
        public const string WiredFlag = "church_fuse_wired";

        [SerializeField] ItemDefinition cables;
        bool _seen;

        public void Configure(ItemDefinition cables) => this.cables = cables;
        public ItemDefinition Cables => cables;

        public float HoldDuration => 1.2f;

        bool Wired => StoryState.Has(WiredFlag);
        static bool GeneratorOn => StoryState.Has(BunkerPower.GeneratorFlag) || !ActGate.Enforced;
        static bool Powered => StoryState.Has(BunkerPower.PowerFlag);
        bool HasCables(PlayerInteractor i) => !ActGate.Enforced || (cables != null && i != null && i.Inventory != null && i.Inventory.Has(cables));

        public string GetPrompt(PlayerInteractor interactor)
        {
            if (Powered) return "";
            if (!_seen)
            {
                _seen = true;
                ScreenUI.SayVoice("A4_20", "Fuse box. Wire it up, start the generator, and this place has light.");
            }
            if (!Wired) return HasCables(interactor) ? "Wire the cables to the fuse box" : "Fuse box: the wires are gone. I need cable for it.";
            return GeneratorOn ? "Switch on the fuse" : "Wired. Now the generator up top.";
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            if (Powered) return false;
            return Wired ? GeneratorOn : HasCables(interactor);
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (!CanInteract(interactor)) return;
            if (!Wired)
            {
                if (cables != null && interactor != null && interactor.Inventory != null && interactor.Inventory.Has(cables))
                    interactor.Inventory.Remove(cables, 1);
                StoryState.Set(WiredFlag);
                ScreenUI.SayVoice("A4_21", "That's this end. Now the generator.");
                return;
            }
            StoryState.Set(BunkerPower.PowerFlag);
            ScreenUI.SayVoice("A4_23", "Lights. Finally.");
        }
    }
}
