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

        GUIStyle _style;

        void Awake()
        {
            if (interactor == null) interactor = GetComponent<PlayerInteractor>();
        }

        void OnGUI()
        {
            var target = interactor != null ? interactor.Current : null;
            if (target == null) return;

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = Mathf.RoundToInt(Screen.height / 45f),
                    fontStyle = FontStyle.Bold,
                };
            }

            bool can = target.CanInteract(interactor);
            string prompt = target.GetPrompt(interactor);
            string text = can
                ? (target.HoldDuration > 0f ? $"[Hold {keyLabel}]  {prompt}" : $"[{keyLabel}]  {prompt}")
                : prompt;

            float w = 600f, h = _style.fontSize * 1.8f;
            var rect = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.5f + 40f, w, h);

            // Drop shadow so the prompt reads on bright skies.
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), text, _style);
            GUI.color = can ? Color.white : new Color(0.75f, 0.75f, 0.75f, 0.9f);
            GUI.Label(rect, text, _style);

            float progress = interactor.HoldProgress;
            if (can && progress > 0f)
            {
                var bar = new Rect((Screen.width - 160f) * 0.5f, rect.yMax + 4f, 160f, 6f);
                GUI.color = new Color(0f, 0f, 0f, 0.6f);
                GUI.DrawTexture(bar, Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * progress, bar.height), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }
    }
}
