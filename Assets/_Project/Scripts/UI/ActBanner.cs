using System.Text.RegularExpressions;
using Subject22.Audio;
using Subject22.Progress;
using Subject22.Story;
using UnityEngine;

namespace Subject22.UI
{
    /// <summary>
    /// The end-of-act title card, Far Cry Primal style (see references/): the screen darkens at the edges, "ACT II"
    /// in small gold capitals, the act's name large between two gold brush streaks, and "COMPLETED" under it,
    /// with a drum hit. Shown when "act{N}_complete" is set during play (not when a save is loaded).
    /// Sits on the Player (step 6).
    /// </summary>
    public sealed class ActBanner : MonoBehaviour
    {
        [SerializeField] float seconds = 5f;
        static readonly Regex ActDone = new Regex(@"^act(\d)_complete$");

        int _act;
        float _shownAt = -99f;

        void OnEnable() => StoryState.FlagSet += OnFlag;
        void OnDisable() => StoryState.FlagSet -= OnFlag;

        void OnFlag(string flag)
        {
            var m = ActDone.Match(flag);
            if (!m.Success || Time.timeSinceLevelLoad < 2f || PauseMenu.DevSwitching || Subject22.Story.SaveGame.Restoring) return;   // developer act jumps stay quiet
            Show(int.Parse(m.Groups[1].Value));
        }

        /// <summary>Show the card for an act (also for testing).</summary>
        public void Show(int act)
        {
            _act = act;
            _shownAt = Time.unscaledTime;
            var clip = SoundBank.Pick("Music.Drum");
            if (clip != null)
            {
                var go = new GameObject("Sfx_ActBanner");
                var a = go.AddComponent<AudioSource>();
                a.clip = clip; a.spatialBlend = 0f; a.volume = 0.8f * Subject22.Settings.GameSettings.Music; a.ignoreListenerPause = true;
                Subject22.Settings.SoundMixer.Scripted(a);
                a.Play();
                Destroy(go, clip.length + 0.2f);
            }
        }

        static string Roman(int n) => n >= 1 && n <= 7 ? new[] { "", "I", "II", "III", "IV", "V", "VI", "VII" }[n] : n.ToString();

        void OnGUI()
        {
            float t = Time.unscaledTime - _shownAt;
            if (t > seconds || _act <= 0) return;
            GUI.depth = -50;
            float a = Mathf.Clamp01(t / 0.6f) * Mathf.Clamp01((seconds - t) / 0.8f);
            float S = HudStyle.S;
            var full = new Rect(0, 0, Screen.width, Screen.height);
            HudStyle.Draw(full, HudStyle.Vignette, new Color(0f, 0f, 0f, 0.75f * a));
            HudStyle.Fill(full, new Color(0f, 0f, 0f, 0.18f * a));

            string name = _act < ObjectiveTable.ActTitles.Length ? ObjectiveTable.ActTitles[_act] : "";
            int dot = name.IndexOf('·');
            if (dot >= 0) name = name.Substring(dot + 1).Trim();
            name = name.ToUpperInvariant();

            float cy = Screen.height * 0.47f;
            var title = HudStyle.Style(HudStyle.Title, 66f, TextAnchor.MiddleCenter, false);
            var small = HudStyle.Style(HudStyle.Label, 22f, TextAnchor.MiddleCenter, false);
            var sub = HudStyle.Style(HudStyle.BodyBold, 24f, TextAnchor.MiddleCenter, false);
            float tw = Mathf.Max(380f * S, title.CalcSize(new GUIContent(name)).x + 140f * S);
            // The streaks slide in from the sides.
            float slide = (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.7f))) * 80f * S;
            var gold = new Color(HudStyle.Gold.r, HudStyle.Gold.g, HudStyle.Gold.b, 0.95f * a);
            HudStyle.Draw(new Rect(Screen.width * 0.5f - tw * 0.5f - slide, cy - 52f * S, tw, 9f * S), HudStyle.Brush, gold);
            HudStyle.Draw(new Rect(Screen.width * 0.5f - tw * 0.4f + slide, cy - 40f * S, tw * 0.8f, 5f * S), HudStyle.Brush, gold * new Color(1f, 1f, 1f, 0.7f));
            HudStyle.Draw(new Rect(Screen.width * 0.5f - tw * 0.4f - slide, cy + 36f * S, tw * 0.8f, 5f * S), HudStyle.Brush, gold * new Color(1f, 1f, 1f, 0.7f));
            HudStyle.Draw(new Rect(Screen.width * 0.5f - tw * 0.5f + slide, cy + 44f * S, tw, 9f * S), HudStyle.Brush, gold);

            HudStyle.Text(new Rect(0, cy - 92f * S, Screen.width, 30f * S), $"A C T   {Roman(_act)}", small, HudStyle.Gold, a);
            HudStyle.Text(new Rect(0, cy - 36f * S, Screen.width, 72f * S), name, title, HudStyle.Gold, a);
            HudStyle.Text(new Rect(0, cy + 66f * S, Screen.width, 34f * S), "COMPLETED", sub, HudStyle.Cream, a);
        }
    }
}
