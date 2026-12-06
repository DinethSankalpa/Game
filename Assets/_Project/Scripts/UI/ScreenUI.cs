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
        struct Subtitle { public string Text; public float Seconds; }

        static ScreenUI _instance;

        readonly Queue<Subtitle> _queue = new Queue<Subtitle>();
        string _subtitle;
        float _subtitleUntil;

        string _hint;
        float _hintUntil;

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

        /// <summary>Show a monologue line at the bottom. Lines queue up and play one after another.</summary>
        /// <param name="seconds">How long to show it. Leave out to base it on the line's length.</param>
        public static void Say(string text, float seconds = 0f)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            if (seconds <= 0f) seconds = Mathf.Clamp(1.5f + text.Length * 0.06f, 2.5f, 7f);
            Instance._queue.Enqueue(new Subtitle { Text = text, Seconds = seconds });
        }

        /// <summary>Say several lines in order.</summary>
        public static void Say(IEnumerable<string> lines)
        {
            if (lines == null) return;
            foreach (var line in lines) Say(line);
        }

        /// <summary>Show a hint or tutorial popup at the top-centre, replacing any current hint.</summary>
        public static void Hint(string text, float seconds = 5f)
        {
            var ui = Instance;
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
                if (_queue.Count > 0)
                {
                    var next = _queue.Dequeue();
                    _subtitle = next.Text;
                    _subtitleUntil = Time.time + next.Seconds;
                }
            }
            if (_hint != null && Time.time >= _hintUntil) _hint = null;
        }

        void OnGUI()
        {
            // Draw on top of the other IMGUI overlays (HUD, prompts).
            GUI.depth = -100;
            EnsureStyles();

            if (!string.IsNullOrEmpty(_subtitle))
            {
                float w = Mathf.Min(Screen.width - 80f, 1100f);
                var rect = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.82f, w, Screen.height * 0.12f);
                ShadowLabel(rect, _subtitle, _subtitleStyle, Color.white);
            }

            if (!string.IsNullOrEmpty(_hint))
            {
                float w = Mathf.Min(Screen.width - 80f, 900f);
                var rect = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.08f, w, Screen.height * 0.1f);
                var old = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = old;
                ShadowLabel(rect, _hint, _hintStyle, new Color(1f, 0.93f, 0.7f));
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
                fontSize = Mathf.RoundToInt(Screen.height / 36f),
            };
            _hintStyle = new GUIStyle(_subtitleStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(Screen.height / 45f),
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
