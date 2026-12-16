using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Subject22.UI
{
    /// <summary>
    /// Screen-space story UI: bottom subtitles for the protagonist's monologue (GDD Part 4 tone rule),
    /// top-centre hints and tutorial popups, and full-screen fades. Created automatically on first use.
    /// IMGUI for now; the art pass can restyle it without changing callers.
    /// </summary>
    public class ScreenUI : MonoBehaviour
    {
        struct Subtitle { public string Text; public float Seconds; public AudioClip Voice; public Action Complete; }

        static ScreenUI _instance;

        readonly Queue<Subtitle> _queue = new Queue<Subtitle>();
        string _subtitle;
        float _subtitleUntil;
        AudioSource _voice;

        string _hint;
        float _hintUntil, _hintShownAt;

        Color _fadeColour = Color.clear;
        Coroutine _fadeRoutine;

        GUIStyle _subtitleStyle, _hintStyle;

        static ScreenUI Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<ScreenUI>();
                    if (_instance == null) _instance = new GameObject("Screen UI").AddComponent<ScreenUI>();
                }
                return _instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() => _instance = null;

        /// <summary>Show a monologue line at the bottom. Lines queue up and play one after another. If the line is one
        /// of the hero's recorded lines (VoiceLines), its clip plays and the subtitle stays up until the clip ends.</summary>
        /// <param name="seconds">How long to show it. Leave out to base it on the line's length.</param>
        public static void Say(string text, float seconds = 0f)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            if (seconds <= 0f) seconds = Mathf.Clamp(1.5f + text.Length * 0.06f, 2.5f, 7f);
            AudioClip voice = null;
            if (FindVoice(text, out var id, out bool start, out float part, out var show))
            {
                var clip = LoadVoice(id);
                if (clip != null)
                {
                    if (start) voice = clip;
                    if (show != null) text = show;
                    // A whole line stays up at least as long as its clip, plus a short pause. A line split over several
                    // subtitles gives each part its share of the clip, so the next part shows as it is spoken.
                    seconds = part >= 1f ? Mathf.Max(seconds, clip.length + 0.4f) : clip.length * part + (start ? 0f : 0.4f);
                }
            }
            Instance._queue.Enqueue(new Subtitle { Text = text, Seconds = seconds, Voice = voice });
        }

        /// <summary>Say several lines in order.</summary>
        public static void Say(IEnumerable<string> lines)
        {
            if (lines == null) return;
            foreach (var line in lines) Say(line);
        }

        /// <summary>Say a line by its voice ID (Docs/VOICE_LINES.md). Without a clip it is just a subtitle.</summary>
        public static void SayVoice(string id, string text)
        {
            var clip = LoadVoice(id);
            if (clip == null) { Say(text); return; }
            Instance._queue.Enqueue(new Subtitle { Text = text, Seconds = clip.length, Voice = clip });
        }

        // Recorded lines by their words (lower case, letters and digits only), and the clips loaded so far.
        static Dictionary<string, (string id, bool start, float part, string show)> _voiceByText;
        static readonly Dictionary<string, AudioClip> _voiceClips = new Dictionary<string, AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetVoices() => _voiceClips.Clear();

        static string VoiceKey(string text)
        {
            var sb = new System.Text.StringBuilder(text.Length);
            foreach (char c in text) if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        static bool FindVoice(string text, out string id, out bool start, out float part, out string show)
        {
            if (_voiceByText == null)
            {
                _voiceByText = new Dictionary<string, (string, bool, float, string)>();
                foreach (var l in VoiceLines.Lines) _voiceByText[VoiceKey(l.text)] = (l.id, true, 1f, null);
                foreach (var a in VoiceLines.Aliases) _voiceByText[VoiceKey(a.text)] = (a.id, a.start, a.part, a.show);
            }
            bool found = _voiceByText.TryGetValue(VoiceKey(text), out var v);
            (id, start, part, show) = v;
            return found;
        }

        static AudioClip LoadVoice(string id)
        {
            if (!_voiceClips.TryGetValue(id, out var clip))
                _voiceClips[id] = clip = Resources.Load<AudioClip>("Voice/" + id);
            return clip;
        }

        public static void SayThen(IEnumerable<string> lines, Action complete)
        {
            Say(lines);
            Instance._queue.Enqueue(new Subtitle { Complete = complete });
        }

        /// <summary>Show a hint or tutorial popup at the top-centre, replacing any current hint.</summary>
        public static void Hint(string text, float seconds = 5f)
        {
            var ui = Instance;
            if (ui._hint != text) ui._hintShownAt = Time.time;
            ui._hint = text;
            ui._hintUntil = Time.time + seconds;
        }

        /// <summary>True while a subtitle is showing or waiting.</summary>
        public static bool IsSpeaking => _instance != null && (_instance._queue.Count > 0 || Time.time < _instance._subtitleUntil);

        /// <summary>Fade to a colour, run an action (e.g. teleport), then fade back in.</summary>
        public static void FadeThrough(Color colour, float outSeconds, Action atPeak, float holdSeconds, float inSeconds)
        {
            var ui = Instance;
            if (ui._fadeRoutine != null) ui.StopCoroutine(ui._fadeRoutine);
            ui._fadeRoutine = ui.StartCoroutine(ui.FadeRoutine(colour, outSeconds, atPeak, holdSeconds, inSeconds));
        }

        /// <summary>Jump straight to a colour and fade out of it, e.g. the blinding sunlight at the hatch.</summary>
        public static void Flash(Color colour, float holdSeconds, float fadeSeconds) =>
            FadeThrough(colour, 0f, null, holdSeconds, fadeSeconds);

        IEnumerator FadeRoutine(Color colour, float outSeconds, Action atPeak, float hold, float inSeconds)
        {
            var clear = new Color(colour.r, colour.g, colour.b, 0f);
            var solid = new Color(colour.r, colour.g, colour.b, 1f);
            for (float t = 0f; t < outSeconds; t += Time.deltaTime)
            {
                _fadeColour = Color.Lerp(clear, solid, t / outSeconds);
                yield return null;
            }
            _fadeColour = solid;
            atPeak?.Invoke();
            if (hold > 0f) yield return new WaitForSeconds(hold);
            for (float t = 0f; t < inSeconds; t += Time.deltaTime)
            {
                _fadeColour = Color.Lerp(solid, clear, t / inSeconds);
                yield return null;
            }
            _fadeColour = Color.clear;
            _fadeRoutine = null;
        }

        void Update()
        {
            if (Time.time >= _subtitleUntil)
            {
                _subtitle = null;
                while (_queue.Count > 0)
                {
                    var next = _queue.Dequeue();
                    if (next.Complete != null) { next.Complete(); continue; }
                    _subtitle = next.Text;
                    _subtitleUntil = Time.time + next.Seconds;
                    if (next.Voice != null)
                    {
                        if (_voice == null)
                        {
                            _voice = gameObject.AddComponent<AudioSource>();
                            _voice.playOnAwake = false;
                            Subject22.Settings.SoundMixer.Scripted(_voice);
                        }
                        _voice.volume = Subject22.Settings.GameSettings.Effects;
                        _voice.Stop();
                        _voice.PlayOneShot(next.Voice);
                    }
                    break;
                }
            }
            if (_hint != null && Time.time >= _hintUntil) _hint = null;
        }

        void OnGUI()
        {
            // Draw on top of the other IMGUI overlays (HUD, prompts).
            GUI.depth = -100;
            EnsureStyles();

            float S = HudStyle.S;
            if (!string.IsNullOrEmpty(_subtitle))
            {
                // Subtitles: Barlow on a soft dark band that fades at its ends.
                var st = HudStyle.Style(HudStyle.Body, 27f, TextAnchor.MiddleCenter);
                float w = Mathf.Min(Screen.width - 120f * S, 1150f * S);
                float th = HudStyle.Height(_subtitle, st, w);
                var rect = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.86f - th * 0.5f, w, th);
                HudStyle.Draw(new Rect(rect.x - 140f * S, rect.y - 12f * S, rect.width + 280f * S, rect.height + 24f * S), HudStyle.Band, new Color(0f, 0f, 0f, 0.5f));
                HudStyle.Text(rect, _subtitle, st, HudStyle.Cream);
            }

            if (!string.IsNullOrEmpty(_hint))
            {
                // Hints: top left under the objective, an "!" in a circle, gold *keywords*, fading in and out.
                float left = Mathf.Clamp01((_hintUntil - Time.time) / 0.4f);
                float a = Mathf.Min(left, Mathf.Clamp01((Time.time - _hintShownAt) / 0.25f));
                var st = HudStyle.Style(HudStyle.Body, 20f, TextAnchor.UpperLeft);
                float w = Mathf.Min(Screen.width * 0.42f, 620f * S);
                float x = 30f * S + 34f * S, y = 160f * S;
                float th = HudStyle.Height(_hint, st, w);
                HudStyle.Draw(new Rect(x - 52f * S, y - 12f * S, w + 90f * S, th + 24f * S), HudStyle.Band, new Color(0f, 0f, 0f, 0.38f * a));
                HudStyle.Draw(new Rect(x - 34f * S, y + 1f * S, 24f * S, 24f * S), HudStyle.Alert, new Color(1f, 1f, 1f, a));
                HudStyle.Text(new Rect(x, y, w, th), _hint, st, HudStyle.Cream, a);
            }

            if (_fadeColour.a > 0.001f)
            {
                var old = GUI.color;
                GUI.color = _fadeColour;
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = old;
            }
        }

        void EnsureStyles()
        {
            if (_subtitleStyle != null) return;
            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.UpperCenter,
                wordWrap = true,
                fontSize = Mathf.RoundToInt(Screen.height / 36f * Subject22.UI.HudStyle.Boost),
            };
            _hintStyle = new GUIStyle(_subtitleStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(Screen.height / 45f * Subject22.UI.HudStyle.Boost),
            };
        }

        static void ShadowLabel(Rect rect, string text, GUIStyle style, Color colour)
        {
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), text, style);
            GUI.color = colour;
            GUI.Label(rect, text, style);
            GUI.color = old;
        }
    }
}
