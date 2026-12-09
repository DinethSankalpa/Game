using System.Collections.Generic;
using Subject22.Player;
using Subject22.World;
using UnityEngine;
using UnityEngine.InputSystem;
using Subject22.Settings;

namespace Subject22.UI
{
    /// <summary>
    /// The world map screen (TODO M1) and fast travel (M2). M opens and closes it (Esc closes too).
    /// Shows the top-down picture of the islands captured by step 8, covered by fog except where the player has
    /// been: discovered areas (AreaDiscovery) and a trail round where they walked. Discovered areas are named,
    /// found campsites are marked, plus the player arrow and the objective marker (SetObjective, for S4).
    /// Click a campsite to select it, then click it again or press Enter to fast travel there.
    /// Mouse wheel zooms, dragging pans. Sits on the Player (Subject 22 > Build Steps > 8).
    /// </summary>
    public class WorldMap : MonoBehaviour
    {
        [SerializeField] Texture2D mapTexture;
        [Tooltip("World X/Z of the map picture's bottom-left corner (north is up).")]
        [SerializeField] Vector2 worldMin = new Vector2(-400f, -400f);
        [Tooltip("World metres across the (square) map picture.")]
        [SerializeField] float worldSize = 800f;
        [Tooltip("Fog clears this far round every spot the player has walked.")]
        [SerializeField] float revealAroundPlayer = 40f;

        const int FogRes = 160;

        static Vector3? _objective;
        static string _objectiveLabel;
        static float _objectiveRadius;

        /// <summary>True while the map is open (other UI can stay out of the way).</summary>
        public static bool IsOpen { get; private set; }

        /// <summary>Mark the current objective on the map (the objective system, S4, calls this).</summary>
        /// <param name="searchRadius">Above 0: draw a search circle of this radius (metres) round the position.</param>
        public static void SetObjective(Vector3 position, string label, float searchRadius = 0f)
        {
            _objective = position;
            _objectiveLabel = label;
            _objectiveRadius = searchRadius;
        }

        public static void ClearObjective() { _objective = null; _objectiveLabel = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode()
        {
            _objective = null;
            _objectiveLabel = null;
            IsOpen = false;
        }

        public Texture2D MapTexture => mapTexture;
        public Vector2 WorldMin => worldMin;
        public float WorldSize => worldSize;

        public void Configure(Texture2D texture, Vector2 min, float size)
        {
            mapTexture = texture;
            worldMin = min;
            worldSize = size;
        }

        FirstPersonController _fpc;
        bool _open;
        float _zoom = 1f;
        Vector2 _pan;
        bool _dragged;
        FastTravelPoint _selected;
        string _message;
        float _messageUntil;
        Texture2D _fog, _arrow, _dot;
        readonly List<Vector3> _trail = new List<Vector3>();
        GUIStyle _big, _small, _label, _header;
        int _styleHeight;

        void Awake() => _fpc = GetComponent<FirstPersonController>();

        void Update()
        {
            // The trail of places walked, for the fog (every 12 m).
            var p = transform.position;
            if (_trail.Count == 0 || (_trail[_trail.Count - 1] - p).sqrMagnitude > 144f)
            {
                if (_trail.Count < 4000) _trail.Add(p);
            }

            var kb = Keyboard.current;
            if (kb == null) return;
            if (GameSettings.Pressed(GameAction.Map))
            {
                if (_open) Close();
                else if (_fpc == null || _fpc.InputEnabled) Open();
            }
            else if (_open && kb[Key.Escape].wasPressedThisFrame) Close();
            else if (_open && (kb[Key.Enter].wasPressedThisFrame || kb[Key.NumpadEnter].wasPressedThisFrame) && _selected != null)
                TryTravel(_selected);
        }

        void OnDisable() { if (_open) Close(); }

        void Open()
        {
            _open = IsOpen = true;
            _selected = null;
            _message = null;
            _zoom = 1f;
            _pan = Vector2.zero;
            if (_fpc != null) _fpc.InputEnabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            BuildFog();
        }

        void Close()
        {
            _open = IsOpen = false;
            if (_fpc != null) _fpc.InputEnabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void TryTravel(FastTravelPoint camp)
        {
            string why = camp.BlockReason() ?? FastTravelPoint.BlockReasonNow(_fpc);
            if (why != null) { Say(why); return; }
            Close();
            camp.TravelHere(_fpc);
            ScreenUI.Hint(camp.Label, 3f);
        }

        void Say(string text)
        {
            _message = text;
            _messageUntil = Time.unscaledTime + 3.5f;
        }

        // ------------------------------------------------------------------ fog

        void BuildFog()
        {
            if (_fog == null)
            {
                _fog = new Texture2D(FogRes, FogRes, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            }
            var revealed = new float[FogRes * FogRes];
            float cell = worldSize / FogRes;
            void Reveal(Vector3 at, float radius, float feather)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((at.x - radius - feather - worldMin.x) / cell));
                int x1 = Mathf.Min(FogRes - 1, Mathf.CeilToInt((at.x + radius + feather - worldMin.x) / cell));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((at.z - radius - feather - worldMin.y) / cell));
                int z1 = Mathf.Min(FogRes - 1, Mathf.CeilToInt((at.z + radius + feather - worldMin.y) / cell));
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float wx = worldMin.x + (x + 0.5f) * cell - at.x, wz = worldMin.y + (z + 0.5f) * cell - at.z;
                    float d = Mathf.Sqrt(wx * wx + wz * wz);
                    float r = Mathf.Clamp01((radius + feather - d) / feather);
                    int i = z * FogRes + x;
                    if (r > revealed[i]) revealed[i] = r;
                }
            }
            foreach (var a in WorldArea.All)
                if (a != null && a.Discovered) Reveal(a.transform.position, a.Radius, 14f);
            foreach (var t in _trail) Reveal(t, revealAroundPlayer, 18f);
            Reveal(transform.position, revealAroundPlayer, 18f);

            var px = new Color32[FogRes * FogRes];
            for (int i = 0; i < px.Length; i++)
                px[i] = new Color32(14, 16, 20, (byte)(235f * (1f - revealed[i])));
            _fog.SetPixels32(px);
            _fog.Apply(false);
        }

        // ------------------------------------------------------------------ drawing

        void OnGUI()
        {
            if (!_open) return;
            GUI.depth = -80;
            EnsureStyles();
            var e = Event.current;

            // Backdrop.
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.04f, 0.05f, 0.06f, 0.96f));

            float side = Mathf.Min(Screen.width, Screen.height - 120f) * _zoom;
            var map = new Rect(Screen.width * 0.5f - side * 0.5f + _pan.x, Screen.height * 0.5f - side * 0.5f + _pan.y, side, side);

            HandleMouse(e, ref map, side);

            if (mapTexture != null) GUI.DrawTexture(map, mapTexture, ScaleMode.StretchToFill);
            else Fill(map, new Color(0.12f, 0.16f, 0.2f));
            if (_fog != null) GUI.DrawTexture(map, _fog, ScaleMode.StretchToFill);
            Outline(map, new Color(0.85f, 0.75f, 0.55f, 0.6f));

            // Area names: big areas larger.
            foreach (var a in WorldArea.All)
            {
                if (a == null || !a.Discovered) continue;
                var c = ToScreen(map, a.transform.position);
                var style = a.Radius >= 40f ? _big : _small;
                var size = style.CalcSize(new GUIContent(a.Title));
                Shadow(new Rect(c.x - size.x * 0.5f, c.y - size.y * 0.5f, size.x, size.y), a.Title, style,
                       a.Underground ? new Color(0.8f, 0.75f, 1f) : new Color(1f, 0.94f, 0.8f));
            }

            // Campsites.
            FastTravelPoint hover = null;
            foreach (var camp in FastTravelPoint.All)
            {
                if (camp == null || !camp.Found) continue;
                var c = ToScreen(map, camp.Arrival);
                bool can = camp.BlockReason() == null;
                bool sel = camp == _selected;
                float r = sel ? 11f : 8f;
                var icon = new Rect(c.x - r, c.y - r, r * 2f, r * 2f);
                if (icon.Contains(e.mousePosition)) hover = camp;
                GUI.color = new Color(0f, 0f, 0f, 0.8f);
                GUI.DrawTexture(new Rect(icon.x - 2f, icon.y - 2f, icon.width + 4f, icon.height + 4f), _dot);
                GUI.color = can ? (sel ? new Color(1f, 0.85f, 0.3f) : new Color(0.45f, 1f, 0.55f)) : new Color(0.55f, 0.55f, 0.55f);
                GUI.DrawTexture(icon, _dot);
                GUI.color = Color.white;
                var size = _label.CalcSize(new GUIContent(camp.Label));
                Shadow(new Rect(c.x - size.x * 0.5f, c.y + r + 2f, size.x, size.y), camp.Label, _label, Color.white);
            }

            // Objective.
            if (_objective.HasValue)
            {
                var c = ToScreen(map, _objective.Value);
                if (_objectiveRadius > 0f)
                {
                    // The GDD's search circle: a ring of dots.
                    float rr = Mathf.Abs(ToScreen(map, _objective.Value + Vector3.right * _objectiveRadius).x - c.x);
                    GUI.color = new Color(1f, 0.8f, 0.2f, 0.85f);
                    int dots = Mathf.Clamp(Mathf.RoundToInt(rr * 0.6f), 16, 90);
                    for (int i = 0; i < dots; i++)
                    {
                        float a = i * Mathf.PI * 2f / dots;
                        GUI.DrawTexture(new Rect(c.x + Mathf.Cos(a) * rr - 1.5f, c.y + Mathf.Sin(a) * rr - 1.5f, 3f, 3f), Texture2D.whiteTexture);
                    }
                    GUI.color = Color.white;
                }
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, c);
                GUI.color = new Color(0f, 0f, 0f, 0.8f);
                GUI.DrawTexture(new Rect(c.x - 9f, c.y - 9f, 18f, 18f), Texture2D.whiteTexture);
                GUI.color = new Color(1f, 0.8f, 0.2f);
                GUI.DrawTexture(new Rect(c.x - 7f, c.y - 7f, 14f, 14f), Texture2D.whiteTexture);
                GUI.matrix = m;
                GUI.color = Color.white;
                if (!string.IsNullOrEmpty(_objectiveLabel))
                {
                    var size = _label.CalcSize(new GUIContent(_objectiveLabel));
                    Shadow(new Rect(c.x - size.x * 0.5f, c.y + 12f, size.x, size.y), _objectiveLabel, _label, new Color(1f, 0.85f, 0.35f));
                }
            }

            // Player arrow (north is up, so the yaw is the screen rotation).
            {
                var c = ToScreen(map, transform.position);
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(transform.eulerAngles.y, c);
                GUI.color = new Color(0f, 0f, 0f, 0.85f);
                GUI.DrawTexture(new Rect(c.x - 13f, c.y - 13f, 26f, 26f), _arrow);
                GUI.color = new Color(0.35f, 0.85f, 1f);
                GUI.DrawTexture(new Rect(c.x - 10f, c.y - 10f, 20f, 20f), _arrow);
                GUI.matrix = m;
                GUI.color = Color.white;
            }

            // Header, hover info and footer.
            Fill(new Rect(0, 0, Screen.width, 48f), new Color(0f, 0f, 0f, 0.7f));
            var here = AreaDiscovery.Current;
            Shadow(new Rect(20f, 8f, 600f, 34f), "WORLD MAP" + (here != null ? "   ·   " + here.Title : ""), _header, new Color(1f, 0.92f, 0.75f));

            string info = null;
            var focus = hover ?? _selected;
            if (focus != null)
            {
                string why = focus.BlockReason() ?? FastTravelPoint.BlockReasonNow(_fpc);
                info = why == null
                    ? (focus == _selected ? $"Fast travel to {focus.Label}: click it again or press Enter" : $"{focus.Label}: click to fast travel")
                    : $"{focus.Label}: {why}";
            }
            if (_message != null && Time.unscaledTime < _messageUntil) info = _message;
            Fill(new Rect(0, Screen.height - 64f, Screen.width, 64f), new Color(0f, 0f, 0f, 0.7f));
            if (info != null) Shadow(new Rect(20f, Screen.height - 62f, Screen.width - 40f, 30f), info, _label, new Color(1f, 0.9f, 0.6f));
            Shadow(new Rect(20f, Screen.height - 32f, Screen.width - 40f, 26f),
                   "M / Esc close    Mouse wheel zoom    Drag to move    Click a green camp to fast travel" +
                   (FastTravelPoint.SystemOpen ? "" : "    (fast travel opens at the church bunker)"), _small, new Color(0.8f, 0.8f, 0.8f));
        }

        void HandleMouse(Event e, ref Rect map, float side)
        {
            switch (e.type)
            {
                case EventType.ScrollWheel:
                {
                    float old = _zoom;
                    _zoom = Mathf.Clamp(_zoom * (e.delta.y > 0f ? 1f / 1.2f : 1.2f), 1f, 5f);
                    if (!Mathf.Approximately(old, _zoom))
                    {
                        // Keep the point under the mouse where it is.
                        var uv = new Vector2((e.mousePosition.x - map.x) / map.width, (e.mousePosition.y - map.y) / map.height);
                        float newSide = side / old * _zoom;
                        var centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                        var newOrigin = e.mousePosition - uv * newSide;
                        _pan = newOrigin + new Vector2(newSide, newSide) * 0.5f - centre;
                        ClampPan(newSide);
                        map = new Rect(centre.x - newSide * 0.5f + _pan.x, centre.y - newSide * 0.5f + _pan.y, newSide, newSide);
                    }
                    e.Use();
                    break;
                }
                case EventType.MouseDown:
                    _dragged = false;
                    e.Use();
                    break;
                case EventType.MouseDrag:
                    if (e.delta.sqrMagnitude > 0.5f) _dragged = true;
                    _pan += e.delta;
                    ClampPan(side);
                    map = new Rect(Screen.width * 0.5f - side * 0.5f + _pan.x, Screen.height * 0.5f - side * 0.5f + _pan.y, side, side);
                    e.Use();
                    break;
                case EventType.MouseUp:
                    if (!_dragged && e.button == 0) Click(map, e.mousePosition);
                    _dragged = false;
                    e.Use();
                    break;
            }
        }

        void Click(Rect map, Vector2 at)
        {
            FastTravelPoint hit = null;
            foreach (var camp in FastTravelPoint.All)
            {
                if (camp == null || !camp.Found) continue;
                if ((ToScreen(map, camp.Arrival) - at).sqrMagnitude < 16f * 16f) { hit = camp; break; }
            }
            if (hit == null) { _selected = null; return; }
            if (hit == _selected) TryTravel(hit);
            else
            {
                _selected = hit;
                string why = hit.BlockReason() ?? FastTravelPoint.BlockReasonNow(_fpc);
                if (why != null) Say($"{hit.Label}: {why}");
            }
        }

        void ClampPan(float side)
        {
            float limit = Mathf.Max(0f, side * 0.5f);
            _pan.x = Mathf.Clamp(_pan.x, -limit, limit);
            _pan.y = Mathf.Clamp(_pan.y, -limit, limit);
        }

        Vector2 ToScreen(Rect map, Vector3 world)
        {
            float u = (world.x - worldMin.x) / worldSize;
            float v = (world.z - worldMin.y) / worldSize;
            return new Vector2(map.x + u * map.width, map.y + (1f - v) * map.height);
        }

        void EnsureStyles()
        {
            if (_arrow == null) _arrow = MakeArrow();
            if (_dot == null) _dot = MakeDot();
            if (_big != null && _styleHeight == Screen.height) return;
            _styleHeight = Screen.height;
            _big = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height / 42f * Subject22.UI.HudStyle.Boost), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            _small = new GUIStyle(_big) { fontSize = Mathf.RoundToInt(Screen.height / 62f * Subject22.UI.HudStyle.Boost), fontStyle = FontStyle.Normal };
            _label = new GUIStyle(_small) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
            _header = new GUIStyle(_big) { alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(Screen.height / 40f * Subject22.UI.HudStyle.Boost) };
        }

        static Texture2D MakeArrow()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            // A dart pointing up (texture rows run bottom to top; GUI draws them top-down, so the tip goes at the top row).
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float fx = (x + 0.5f) / n - 0.5f, fy = (y + 0.5f) / n;   // fy 0 = bottom, 1 = top
                float halfWidth = (1f - fy) * 0.42f;
                bool notch = fy < 0.35f && Mathf.Abs(fx) < (0.35f - fy) * 0.9f;
                bool inside = fy > 0.02f && fy < 0.98f && Mathf.Abs(fx) < halfWidth && !notch;
                px[y * n + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        static Texture2D MakeDot()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude / (n * 0.5f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01((1f - d) * 8f)));
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Outline(Rect r, Color c)
        {
            Fill(new Rect(r.x, r.y, r.width, 2f), c);
            Fill(new Rect(r.x, r.yMax - 2f, r.width, 2f), c);
            Fill(new Rect(r.x, r.y, 2f, r.height), c);
            Fill(new Rect(r.xMax - 2f, r.y, 2f, r.height), c);
        }

        static void Shadow(Rect r, string text, GUIStyle style, Color colour)
        {
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style);
            GUI.color = colour;
            GUI.Label(r, text, style);
            GUI.color = old;
        }
    }
}
