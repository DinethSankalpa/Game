using UnityEngine;

namespace Subject22.Interaction
{
    /// <summary>
    /// Shows "[E] Open Hatch" (or "[Hold E] Pry Open" with a progress bar) under the crosshair.
    /// Uses IMGUI for now; swap for the real HUD later without touching PlayerInteractor.
    /// </summary>
    public class InteractionPromptUI : MonoBehaviour
    {
        [SerializeField] PlayerInteractor interactor;
        string keyLabel => Subject22.Settings.GameSettings.KeyName(Subject22.Settings.GameSettings.KeyOf(Subject22.Settings.GameAction.Interact));   // follows Options > Controls


        void Awake()
        {
            if (interactor == null) interactor = GetComponent<PlayerInteractor>();
        }

        void OnGUI()
        {
            var target = interactor != null ? interactor.Current : null;
            if (target == null || Subject22.UI.InventoryWheel.AnyOpen) return;
            float S = Subject22.UI.HudStyle.S;

            bool can = target.CanInteract(interactor);
            string prompt = target.GetPrompt(interactor);
            if (string.IsNullOrEmpty(prompt)) return;

            // Loot: the E key in a ring with "Loot" beside it; the ring's edge fills while E is held (story loot is
            // a long press, ordinary loot a tap). What it is goes small underneath.
            if (can && PlayerInteractor.IsLoot(target))
            {
                DrawLoot(target, prompt, S);
                return;
            }

            // A key glyph in a ring (it fills gold while holding), then the action. Greyed with no key when it
            // can't be done (locked, already have it...).
            var st = Subject22.UI.HudStyle.Style(Subject22.UI.HudStyle.BodyBold, 21f, TextAnchor.MiddleLeft, false);
            float key = 34f * S;
            var size = st.CalcSize(new GUIContent(prompt));
            float total = (can ? key + 12f * S : 0f) + size.x;
            float x = Screen.width * 0.5f - total * 0.5f, y = Screen.height * 0.5f + 64f * S;
            if (can)
            {
                Subject22.UI.HudStyle.KeyCap(new Vector2(x + key * 0.5f, y), keyLabel, key, interactor.HoldProgress);
                x += key + 12f * S;
            }
            Subject22.UI.HudStyle.Text(new Rect(x, y - size.y * 0.5f, size.x + 4f, size.y), prompt, st,
                can ? Subject22.UI.HudStyle.Cream : new Color(0.7f, 0.7f, 0.68f), can ? 1f : 0.85f);
            if (can && target.HoldDuration > 0f && interactor.HoldProgress <= 0f)
            {
                var small = Subject22.UI.HudStyle.Style(Subject22.UI.HudStyle.Label, 13f, TextAnchor.UpperCenter, false);
                Subject22.UI.HudStyle.Text(new Rect(Screen.width * 0.5f - 100f, y + 20f * S, 200f, 16f * S), "HOLD", small, Subject22.UI.HudStyle.Dim, 0.9f);
            }
        }

        void DrawLoot(IInteractable target, string what, float S)
        {
            bool hold = target.HoldDuration > 0f;
            var st = Subject22.UI.HudStyle.Style(Subject22.UI.HudStyle.BodyBold, 22f, TextAnchor.MiddleLeft, false);
            string label = "Loot";
            float key = 38f * S;
            var size = st.CalcSize(new GUIContent(label));
            float total = key + 12f * S + size.x;
            float x = Screen.width * 0.5f - total * 0.5f, y = Screen.height * 0.5f + 64f * S;
            Subject22.UI.HudStyle.KeyCap(new Vector2(x + key * 0.5f, y), keyLabel, key, interactor.HoldProgress);
            Subject22.UI.HudStyle.Text(new Rect(x + key + 12f * S, y - size.y * 0.5f, size.x + 4f, size.y), label, st, Subject22.UI.HudStyle.Cream, 1f);

            var small = Subject22.UI.HudStyle.Style(Subject22.UI.HudStyle.Label, 13f, TextAnchor.UpperCenter, false);
            string under = hold ? what + "   ·   HOLD" : what;
            Subject22.UI.HudStyle.Text(new Rect(Screen.width * 0.5f - 200f * S, y + key * 0.5f + 6f * S, 400f * S, 18f * S), under, small,
                Subject22.UI.HudStyle.Dim, 0.95f);
        }
    }
}
