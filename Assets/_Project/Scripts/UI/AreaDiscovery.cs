using System;
using System.Collections.Generic;
using Subject22.Player;
using Subject22.Story;
using Subject22.World;
using UnityEngine;

namespace Subject22.UI
{
    /// <summary>
    /// Area discovery titles (TODO U2): the first time the player enters a WorldArea its name fades in large in
    /// the middle of the screen, with a thin rule and a subtitle line, then fades out. Each area is shown once per
    /// save: the "area_{id}" story flag remembers it. Raises Discovered so the XP system (U3) can reward it.
    /// Sits on the Player (Subject 22 > Build Steps > 8).
    /// </summary>
    public class AreaDiscovery : MonoBehaviour
    {
        public static readonly Vector3 CliffLookout = new Vector3(-270f, 9.15f, -186f);
        public const float CliffLookoutRadius = 2.5f;
        [SerializeField] float checkEvery = 0.3f;
        [Tooltip("No titles in the first seconds of play (the intro).")]
        [SerializeField] float quietAtStart = 2.5f;
        [SerializeField] float fadeIn = 0.9f;
        [SerializeField] float hold = 3.2f;
        [SerializeField] float fadeOut = 1.4f;

        /// <summary>Raised once per area, when it is first entered.</summary>
        public static event Action<WorldArea> Discovered;

        /// <summary>The area the player is in now (the most specific one), or null.</summary>
        public static WorldArea Current { get; private set; }

        readonly Queue<WorldArea> _queue = new Queue<WorldArea>();
        readonly List<WorldArea> _here = new List<WorldArea>();
        WorldArea _showing;
        float _shownAt;
        float _nextCheck;
        float _startedAt;
        GUIStyle _titleStyle, _subStyle;
        int _styleHeight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode()
        {
            Discovered = null;
            Current = null;
        }

        void Start()
        {
            _startedAt = Time.time;
            // Move the target and its discovery zone together in scenes built before this lookout moved.
            var marker = GameObject.Find("Zone_CliffEdge_ActI_Reveal");
            if (marker == null) return;
            var point = CliffLookout;
            if (Physics.Raycast(point + Vector3.up * 3f, Vector3.down, out var ground, 6f, ~0, QueryTriggerInteraction.Ignore))
                point = ground.point;
            marker.transform.position = point;
            foreach (var area in WorldArea.All)
            {
                if (area.Id != "cliff_rim") continue;
                area.transform.position = point;
                area.Configure(area.Id, area.Title, area.Subtitle, CliffLookoutRadius, false, point.y - 1f, point.y + 2f);
                break;
            }
        }

        void Update()
        {
            if (StartMenu.Active || CutsceneVideo.Active) return;
            if (Time.time >= _nextCheck && Time.time - _startedAt >= quietAtStart)
            {
                _nextCheck = Time.time + checkEvery;
                var point = transform.position;
                TryGetComponent<LocationRestrictions>(out var restrictions);
                if (restrictions != null && restrictions.DestinationBlock(point) != null) return;
                WorldArea.AllAt(point, _here);
                if (restrictions != null)
                    for (int i = _here.Count - 1; i >= 0; i--)
                        if (!restrictions.CanDiscover(_here[i], point)) _here.RemoveAt(i);
                Current = _here.Count > 0 ? _here[_here.Count - 1] : null;
                foreach (var area in _here)
                {
                    if (area.Discovered) continue;
                    if (area.Id == "cliff_rim" && TryGetComponent<FirstPersonController>(out var player))
                    {
                        if (!player.InputEnabled || ScreenUI.IsSpeaking) continue;
                        if (!StoryState.Has("obj_a1_cliff") &&
                            CutsceneVideo.TryPlay(player, "at_the_edge", () => Discover(area),
                                (0f, "What the hell happened? Am I floating?"),
                                (3f, "I can't see anything beyond the clouds... am I on top of a mountain?"),
                                (8f, null))) return;
                    }
                    Discover(area);
                }
            }

            if (_showing != null && Time.time - _shownAt > fadeIn + hold + fadeOut) _showing = null;
            if (_showing == null && _queue.Count > 0)
            {
                _showing = _queue.Dequeue();
                _shownAt = Time.time;
            }
        }

        void Discover(WorldArea area)
        {
            StoryState.Set(area.Flag);
            _queue.Enqueue(area);
            Discovered?.Invoke(area);
        }

        void OnGUI()
        {
            if (_showing == null || InventoryWheel.AnyOpen || TutorialCards.IsOpen) return;
            GUI.depth = -90;
            EnsureStyles();

            float t = Time.time - _shownAt;
            float a = t < fadeIn ? t / fadeIn : t < fadeIn + hold ? 1f : 1f - (t - fadeIn - hold) / fadeOut;
            a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(a));
            // The rule under the title draws out from the middle as the title fades in.
            float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (fadeIn * 1.6f)));

            float w = Mathf.Min(Screen.width - 60f, 1300f);
            float cx = Screen.width * 0.5f;
            float top = Screen.height * 0.22f;
            float titleH = _titleStyle.fontSize * 1.5f;
            var titleRect = new Rect(cx - w * 0.5f, top, w, titleH);
            Shadowed(titleRect, _showing.Title.ToUpperInvariant(), _titleStyle, new Color(1f, 0.96f, 0.86f, a), a);

            float lineW = Mathf.Min(w * 0.45f, 520f) * grow;
            float lineY = top + titleH + 4f;
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f * a);
            GUI.DrawTexture(new Rect(cx - lineW * 0.5f + 1f, lineY + 1f, lineW, 2f), Texture2D.whiteTexture);
            GUI.color = new Color(0.95f, 0.78f, 0.45f, 0.9f * a);
            GUI.DrawTexture(new Rect(cx - lineW * 0.5f, lineY, lineW, 2f), Texture2D.whiteTexture);
            GUI.color = old;

            if (!string.IsNullOrEmpty(_showing.Subtitle))
                Shadowed(new Rect(cx - w * 0.5f, lineY + 10f, w, _subStyle.fontSize * 1.6f), _showing.Subtitle, _subStyle,
                         new Color(0.92f, 0.9f, 0.85f, 0.95f * a), a);
        }

        void EnsureStyles()
        {
            if (_titleStyle != null && _styleHeight == Screen.height) return;
            _styleHeight = Screen.height;
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(Screen.height / 13f * Subject22.UI.HudStyle.Boost),
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Overflow,
            };
            _subStyle = new GUIStyle(_titleStyle)
            {
                fontSize = Mathf.RoundToInt(Screen.height / 38f * Subject22.UI.HudStyle.Boost),
                fontStyle = FontStyle.Italic,
            };
        }

        static void Shadowed(Rect r, string text, GUIStyle style, Color colour, float alpha)
        {
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.75f * alpha);
            GUI.Label(new Rect(r.x + 3f, r.y + 3f, r.width, r.height), text, style);
            GUI.color = colour;
            GUI.Label(r, text, style);
            GUI.color = old;
        }
    }
}
