using System.Collections.Generic;
using Subject22.Combat;
using Subject22.Items;
using Subject22.Player;
using Subject22.Story;
using Subject22.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.Progress
{
    /// <summary>
    /// The objective HUD (TODO S4): the current act and objective at the top left, and an on-screen marker.
    /// Steps come from ObjectiveTable, in order; the current one is the first not done. A step is remembered
    /// with its "obj_{id}" story flag, gives XP (Experience) and, as the last of its act, sets "act{N}_complete".
    ///
    /// GDD 3.2 two-stage marker: an objective with a search circle first points at the middle of that circle (also
    /// drawn on the map, M); once the target is in sight within 15 m (or 6 m in any case) the marker snaps onto it.
    /// Inside the circle with the target not yet seen, the marker hides and the panel says to search the area.
    ///
    /// Testing: J completes the current objective (only with PlayerDevTools on the player).
    /// Sits on the Player (Subject 22 > Build Steps > 8).
    /// </summary>
    public sealed class Objectives : MonoBehaviour
    {
        const float SnapRange = 15f, SnapAlways = 6f;

        /// <summary>The current step, or null when every objective is done.</summary>
        public static ObjectiveStep? Current { get; private set; }
        /// <summary>Raised when the current objective changes (null: all done).</summary>
        public static event System.Action<ObjectiveStep?> Changed;

        Inventory _bag;
        Camera _cam;
        bool _dev;
        int _index = -2;
        float _nextCheck, _changedAt = -99f;
        Transform _target;
        float _nextFind;
        bool _snapped, _inside;
        Vector3 _searchCentre;
        readonly Dictionary<string, bool> _hasCreature = new Dictionary<string, bool>();
        GUIStyle _act, _text, _dist, _tag;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() { Current = null; Changed = null; }

        public static string FlagOf(ObjectiveStep s) => "obj_" + s.id;

        void Awake()
        {
            _bag = GetComponent<Inventory>();
            _dev = GetComponent<PlayerDevTools>() != null;
        }

        void Update()
        {
            if (CutsceneVideo.Active) return;
            if (_dev && Subject22.Settings.DevMode.Keys && Keyboard.current != null && Keyboard.current[Key.J].wasPressedThisFrame && Current.HasValue)
            {
                Complete(Current.Value, true);
                _nextCheck = 0f;
            }
            // Play-test: the next objective shows after the voice line or cutscene, not over it.
            if (Time.time >= _nextCheck && !ScreenUI.IsSpeaking)
            {
                _nextCheck = Time.time + 0.25f;
                Advance();
            }
            UpdateMarker();
        }

        // ------------------------------------------------------------------ progress

        /// <summary>Completes every step that is done (in order) and moves on to the first that isn't.</summary>
        void Advance()
        {
            var steps = ObjectiveTable.Steps;
            int i = 0;
            for (; i < steps.Length; i++)
            {
                var s = steps[i];
                if (Remembered(s)) continue;
                if (IsMet(s, i == _index)) { Complete(s, false); continue; }
                break;
            }
            if (i == _index) return;
            _index = i;
            _target = null;
            _nextFind = 0f;
            _snapped = false;
            _changedAt = Time.time;
            Current = i < steps.Length ? steps[i] : (ObjectiveStep?)null;
            if (Current.HasValue) _searchCentre = SearchCentre(Current.Value);
            else WorldMap.ClearObjective();
            Changed?.Invoke(Current);
        }

        static bool Remembered(ObjectiveStep s) => StoryState.Has(FlagOf(s)) || StoryState.Has($"act{s.act}_complete");

        bool IsMet(ObjectiveStep s, bool isCurrent)
        {
            switch (s.kind)
            {
                case ObjectiveKind.Flag: return AllSet(s.flags);
                case ObjectiveKind.Item: return HasItem(s.item) || AnySet(s.flags);
                case ObjectiveKind.Kill:
                    if (CreatureExists(s.flags)) return AllSet(s.flags);
                    return isCurrent && Near(s, Mathf.Max(6f, s.radius));   // no such animal in the scene yet
                default: return isCurrent && Near(s, s.radius);
            }
        }

        void Complete(ObjectiveStep s, bool skipped)
        {
            StoryState.Set(FlagOf(s));
            var xp = Experience.Instance;
            if (xp != null) xp.Add(Experience.ObjectiveXp, (skipped ? "Skipped: " : "Objective: ") + s.text);
            // The last step of its act ends the act (opens the next act's gates and brings its level).
            var steps = ObjectiveTable.Steps;
            bool last = true;
            foreach (var o in steps) if (o.act == s.act && !StoryState.Has(FlagOf(o))) last = false;
            if (last && !StoryState.Has($"act{s.act}_complete"))
            {
                StoryState.Set($"act{s.act}_complete");
                if (xp != null) xp.Add(Experience.ActXp, $"Act {Roman(s.act)} complete");
                if (s.act < 7) { /* ActBanner shows "ACT N ... COMPLETED" on act{N}_complete */ }
                else ScreenUI.Hint("Every objective is done. (The ending comes with the story work, S2 and C4.)", 6f);
            }
        }

        static bool AnySet(string[] flags)
        {
            if (flags == null) return false;
            foreach (var f in flags) if (StoryState.Has(f)) return true;
            return false;
        }

        static bool AllSet(string[] flags)
        {
            if (flags == null) return true;
            foreach (var f in flags) if (!StoryState.Has(f)) return false;
            return true;
        }

        bool HasItem(string id)
        {
            if (_bag == null || string.IsNullOrEmpty(id)) return false;
            string want = Norm(id);
            foreach (var pair in _bag.Items)
                if (pair.Value > 0 && pair.Key != null && (Norm(pair.Key.Id) == want || Norm(pair.Key.name) == want)) return true;
            return false;
        }

        static string Norm(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("_", "").Replace(" ", "").ToLowerInvariant();

        bool CreatureExists(string[] flags)
        {
            if (flags == null || flags.Length == 0) return false;
            if (_hasCreature.TryGetValue(flags[0], out bool known)) return known;
            bool found = false;
            foreach (var c in FindObjectsByType<Creature>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.KilledFlag == flags[0]) { found = true; break; }
            foreach (var e in FindObjectsByType<Eagle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (e.KilledFlag == flags[0]) { found = true; break; }
            _hasCreature[flags[0]] = found;
            return found;
        }

        bool Near(ObjectiveStep s, float radius)
        {
            var t = Target(s);
            if (t == null) return false;
            var d = t.position - transform.position;
            return Mathf.Abs(d.y) < 6f && new Vector2(d.x, d.z).magnitude <= Mathf.Max(1.5f, radius);
        }

        Transform Target(ObjectiveStep s)
        {
            if (_target != null && Current.HasValue && Current.Value.id == s.id) return _target;
            if (Time.time < _nextFind && Current.HasValue && Current.Value.id == s.id) return null;
            _nextFind = Time.time + 1f;
            var go = string.IsNullOrEmpty(s.target) ? null : GameObject.Find(s.target);
            // A kill step follows a live animal still to kill rather than the spawn marker.
            if (s.kind == ObjectiveKind.Kill && s.flags != null)
            {
                GameObject live = null;
                foreach (var f in s.flags)
                {
                    if (StoryState.Has(f)) continue;
                    foreach (var c in Creature.All) if (c.KilledFlag == f && c.Alive) { live = c.gameObject; break; }
                    if (live == null) foreach (var e in Eagle.All) if (e.KilledFlag == f && e.Alive) { live = e.gameObject; break; }
                    if (live != null) break;
                }
                if (live != null) go = live;
            }
            var t = go != null ? go.transform : null;
            if (Current.HasValue && Current.Value.id == s.id) _target = t;
            return t;
        }

        /// <summary>The middle of the search circle: off the target by up to half the radius, the same every time.</summary>
        Vector3 SearchCentre(ObjectiveStep s)
        {
            var t = Target(s);
            if (t == null) return transform.position;
            if (s.zone)
            {
                // The middle of the building's footprint (its slot isn't always at the middle of the model).
                var rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) return t.position;
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                return new Vector3(b.center.x, b.min.y, b.center.z);
            }
            if (s.radius <= 0f) return t.position;
            float a = (s.id.GetHashCode() & 0xffff) / 65535f * Mathf.PI * 2f;
            return t.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * s.radius * 0.45f;
        }

        // ------------------------------------------------------------------ the marker

        void UpdateMarker()
        {
            if (!Current.HasValue) return;
            var s = Current.Value;
            var t = Target(s);
            if (t == null) { WorldMap.ClearObjective(); return; }
            if (s.radius > 0f && !s.zone && (_searchCentre - t.position).sqrMagnitude > s.radius * s.radius) _searchCentre = SearchCentre(s);

            float dist = Vector3.Distance(transform.position, t.position);
            if (s.zone) _snapped = false;   // a search zone: the marker stays on the building, never on what's inside
            else if (!_snapped) _snapped = s.radius <= 0f || dist < SnapAlways || (dist < SnapRange && InSight(t));
            else if (s.radius > 0f && dist > SnapRange * 2f) _snapped = false;
            var flatToCentre = _searchCentre - transform.position; flatToCentre.y = 0f;
            _inside = !_snapped && flatToCentre.magnitude < s.radius;

            if (_snapped) WorldMap.SetObjective(t.position, s.text);
            else WorldMap.SetObjective(_searchCentre, s.text, s.radius);
        }

        bool InSight(Transform t)
        {
            if (_cam == null) _cam = Camera.main;
            Vector3 eye = _cam != null ? _cam.transform.position : transform.position + Vector3.up * 1.6f;
            Vector3 aim = t.position + Vector3.up * 0.5f;
            if (!Physics.Linecast(eye, aim, out var hit, ~0, QueryTriggerInteraction.Ignore)) return true;
            return hit.transform == t || hit.transform.IsChildOf(t) || t.IsChildOf(hit.transform) || (hit.point - aim).sqrMagnitude < 1f;
        }

        // ------------------------------------------------------------------ drawing

        void OnGUI()
        {
            if (WorldMap.IsOpen) return;
            // The Act I bunker scenes (ActJourney) draw their own Act I objective.
            var journey = GetComponent<ActJourney>();
            if (journey != null && journey.enabled && !StoryState.Has("act1_complete")) return;
            if (_act == null)
            {
                // HudStyle fonts (U1): condensed bold for the act and tags, Barlow for the objective.
                _act = new GUIStyle(GUI.skin.label) { font = HudStyle.Title, fontSize = Mathf.RoundToInt(15 * HudStyle.S), alignment = TextAnchor.UpperLeft };
                _text = new GUIStyle(GUI.skin.label) { font = HudStyle.Body, fontSize = Mathf.RoundToInt(20 * HudStyle.S), alignment = TextAnchor.UpperLeft, wordWrap = true };
                _dist = new GUIStyle(GUI.skin.label) { font = HudStyle.Label, fontSize = Mathf.RoundToInt(15 * HudStyle.S), alignment = TextAnchor.UpperCenter };
                _tag = new GUIStyle(GUI.skin.label) { font = HudStyle.Label, fontSize = Mathf.RoundToInt(14 * HudStyle.S), alignment = TextAnchor.UpperLeft };
            }
            var gold = new Color(1f, 0.82f, 0.32f);
            float left = 24f;   // top left (the vitals are top right)

            if (!Current.HasValue)
            {
                Shadow(new Rect(left, 22f * HudStyle.S, 420f * HudStyle.S, 22f * HudStyle.S), "ALL OBJECTIVES DONE", _act, gold);
                return;
            }
            var s = Current.Value;
            float fresh = Time.time - _changedAt;

            // Panel: act title, a gold rule, the objective, and how far.
            string title = (s.act > 0 && s.act < ObjectiveTable.ActTitles.Length ? ObjectiveTable.ActTitles[s.act] : "").ToUpperInvariant();
            float k = HudStyle.S, tw = 420f * k;
            float th = _text.CalcHeight(new GUIContent(s.text), tw);
            HudStyle.Draw(new Rect(left - 40f * k, 8f * k, tw + 120f * k, th + 78f * k), HudStyle.Band, new Color(0f, 0f, 0f, 0.32f));
            Shadow(new Rect(left, 22f * k, tw, 22f * k), title, _act, gold);
            float pulse = fresh < 2.5f ? 0.5f + 0.5f * Mathf.Cos(fresh * 6f) : 0f;
            Fill(new Rect(left, 46f * k, 180f * k, 2f), Color.Lerp(new Color(gold.r, gold.g, gold.b, 0.7f), Color.white, pulse));
            Shadow(new Rect(left, 52f * k, tw, th + 4f), s.text, _text, Color.Lerp(HudStyle.Cream, gold, pulse));
            string sub = fresh < 2.5f ? "NEW OBJECTIVE" : "";
            var t = _target;
            if (t != null && fresh >= 2.5f)
            {
                float d = Vector3.Distance(transform.position, _snapped ? t.position : _searchCentre);
                sub = _inside ? (s.zone ? "Inside the search zone" : "Search the area") : $"{d:0} m";
                if (s.kind == ObjectiveKind.Kill && !CreatureExists(s.flags)) sub += "   (no model for it yet: reaching the spot counts)";
            }
            Shadow(new Rect(left, 56f * k + th, tw, 18f * k), sub.ToUpperInvariant(), _tag, new Color(1f, 1f, 1f, 0.75f));

            // On-screen marker.
            if (t == null || _inside) return;
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;
            Vector3 world = _snapped ? t.position + Vector3.up * 1.2f : _searchCentre + Vector3.up * 2f;
            Vector3 sp = _cam.WorldToScreenPoint(world);
            bool behind = sp.z < 0f;
            var p = new Vector2(sp.x, Screen.height - sp.y);
            if (behind) p = new Vector2(Screen.width - p.x, Screen.height - p.y);
            const float edge = 40f;
            bool off = behind || p.x < edge || p.x > Screen.width - edge || p.y < edge + 90f || p.y > Screen.height - edge;
            if (off)
            {
                // Pin it to the screen edge in the target's direction.
                var c = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                var dir = p - c;
                if (behind && dir.sqrMagnitude < 1f) dir = Vector2.down;
                float sx = (Screen.width * 0.5f - edge) / Mathf.Max(0.001f, Mathf.Abs(dir.x));
                float sy = (Screen.height * 0.5f - edge - 45f) / Mathf.Max(0.001f, Mathf.Abs(dir.y));
                p = c + dir * Mathf.Min(sx, sy);
            }
            float size = _snapped ? 14f : 11f;
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, p);
            Fill(new Rect(p.x - size * 0.5f - 2f, p.y - size * 0.5f - 2f, size + 4f, size + 4f), new Color(0f, 0f, 0f, 0.7f));
            Fill(new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size), _snapped ? gold : new Color(gold.r, gold.g, gold.b, 0.55f));
            GUI.matrix = m;
            float dm = Vector3.Distance(transform.position, _snapped ? t.position : _searchCentre);
            Shadow(new Rect(p.x - 60f, p.y + 12f, 120f, 20f), _snapped ? $"{dm:0} m" : $"{dm:0} m  (search)", _dist, Color.white);
        }

        static string Roman(int n) => n >= 1 && n <= 7 ? new[] { "", "I", "II", "III", "IV", "V", "VI", "VII" }[n] : n.ToString();

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Shadow(Rect r, string text, GUIStyle style, Color colour)
        {
            var old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, style);
            style.normal.textColor = colour;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }
    }
}
