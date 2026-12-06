using UnityEngine;

namespace Subject22.Player
{
    /// <summary>
    /// Temporary top-left stamina readout and crosshair for blockout testing.
    /// Remove it once the real HUD exists.
    /// </summary>
    public class PlayerDebugHUD : MonoBehaviour
    {
        [SerializeField] PlayerStamina stamina;
        [SerializeField] FirstPersonController controller;

        Texture2D _pixel;
        Survivor survivor;

        /// <summary>Hide the vitals until the story reveals them (Act I: after eating the first ration).</summary>
        public bool ShowVitals { get; set; } = true;

        void Awake()
        {
            if (stamina == null) stamina = GetComponent<PlayerStamina>();
            if (controller == null) controller = GetComponent<FirstPersonController>();
            _pixel = Texture2D.whiteTexture;
        }

        void OnGUI()
        {
            if (stamina == null) return;
            if (!ShowVitals)
            {
                DrawRect(new Rect(Screen.width * 0.5f - 2, Screen.height * 0.5f - 2, 4, 4), new Color(1f, 1f, 1f, 0.8f));
                return;
            }
            if(!survivor)survivor=GetComponent<Survivor>();
            const float x = 20f, y = 60f, w = 202f, h = 9f;
            if(survivor){
                DrawRect(new Rect(x-2,18,w+4,h+4),new Color(0,0,0,.72f));
                DrawRect(new Rect(x,20,w*survivor.Health/survivor.Max,h),new Color(.88f,.32f,.23f));
                GUI.Label(new Rect(x,30,280,24),$"HP  {survivor.Health:0}/{survivor.Max:0}      LV {survivor.Level}      TAB  Pack");
            }
            DrawRect(new Rect(x - 2, y - 2, w + 4, h + 4), new Color(0f, 0f, 0f, 0.6f));
            DrawRect(new Rect(x, y, w * stamina.Normalized, h),
                     stamina.IsExhausted ? new Color(0.85f, 0.3f, 0.2f) : new Color(0.95f, 0.8f, 0.25f));
            GUI.Label(new Rect(x, y + h + 4, 400, 20),
                      $"Stamina {stamina.Current:0}/{stamina.Max:0}" +
                      (controller != null && controller.IsCrouching ? "   [crouched]" : controller != null && controller.IsProne ? "   [prone]" : "") +
                      (Cursor.lockState != CursorLockMode.Locked ? "   (click to look around)" : ""));

            // Small centre dot so the player can aim at things.
            DrawRect(new Rect(Screen.width * 0.5f - 2, Screen.height * 0.5f - 2, 4, 4), new Color(1f, 1f, 1f, 0.8f));
        }

        void DrawRect(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _pixel);
            GUI.color = old;
        }
    }
}
