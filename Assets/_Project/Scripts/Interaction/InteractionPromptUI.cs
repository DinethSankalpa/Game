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
        [SerializeField] string keyLabel = "E";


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
    }
}
