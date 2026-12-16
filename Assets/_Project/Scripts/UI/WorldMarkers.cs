using System.Collections.Generic;
using Subject22.Combat;
using Subject22.Interaction;
using Subject22.Items;
using Subject22.Story;
using UnityEngine;

namespace Subject22.UI
{
    /// <summary>
    /// In-world HUD markers (in the style of Far Cry):
    /// - the current objective: a gold diamond in a ring over the place, with the distance; it sticks to the
    ///   screen edge, pointing the right way, when the place is off screen
    /// - loot: a small diamond over every lootable thing within 14 m that the player can see (crates, bags,
    ///   unsearched bodies); the one E would take now is ringed (the E key and "Loot" show under the crosshair)
    /// Lives on the Player (PlayableBuilder, step 8). Hidden while the map or the inventory wheel is open.
    /// </summary>
    public sealed class WorldMarkers : MonoBehaviour
    {
        [SerializeField] float lootRange = 14f;

        PlayerInteractor _interactor;
        readonly List<(Transform t, Vector3 offset)> _loot = new List<(Transform, Vector3)>();
        float _nextScan;
        readonly List<Transform> _craft = new List<Transform>();
        Texture2D _diamond, _ring;
        GUIStyle _dist;

        void Awake() => _interactor = GetComponent<PlayerInteractor>();

        void Update()
        {
            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + 0.3f;
            _loot.Clear();
            var me = transform.position;
            foreach (var p in FindObjectsByType<Pickup>(FindObjectsSortMode.None))
            {
                if (!p.isActiveAndEnabled || (p.transform.position - me).sqrMagnitude > lootRange * lootRange) continue;
                if (_interactor != null && !p.CanInteract(_interactor)) continue;
                var col = p.GetComponentInChildren<Collider>();
                float top = col != null ? col.bounds.max.y - p.transform.position.y : 0.5f;
                _loot.Add((p.transform, Vector3.up * (top + 0.35f)));
            }
            // Play-test: the camp toolboxes were easy to miss. A "CRAFT" marker over each within 30 m.
            _craft.Clear();
            foreach (var cs in FindObjectsByType<Subject22.Items.CraftingStation>(FindObjectsSortMode.None))
                if ((cs.transform.position - me).sqrMagnitude < 30f * 30f) _craft.Add(cs.transform);
            foreach (var c in Creature.All)
            {
                if (c == null || c.Alive || (c.transform.position - me).sqrMagnitude > lootRange * lootRange) continue;
                if (!c.CanInteract(_interactor)) continue;
                _loot.Add((c.transform, Vector3.up * 1.2f));
            }
        }

        void Styles()
        {
            if (_dist != null) return;
            _diamond = Make(32, (u, v) => Mathf.Abs(u - 0.5f) + Mathf.Abs(v - 0.5f) < 0.42f ? 1f : 0f);
            _ring = Make(64, (u, v) => { float d = new Vector2(u - 0.5f, v - 0.5f).magnitude; return d < 0.48f && d > 0.4f ? 1f : 0f; });
            _dist = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 12, fontStyle = FontStyle.Bold };
            _dist.normal.textColor = new Color(0.98f, 0.9f, 0.7f);
        }

        void OnGUI()
        {
            if (WorldMap.IsOpen || InventoryWheel.AnyOpen) return;
            var cam = Camera.main;
            if (cam == null) return;
            Styles();

            // Loot diamonds (only what can be seen).
            var eye = cam.transform.position;
            foreach (var (t, lift) in _loot)
            {
                if (t == null) continue;
                var w = t.position + lift;
                var sp = cam.WorldToScreenPoint(w);
                if (sp.z <= 0f) continue;
                if (Physics.Linecast(eye, w, out var hit, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(t) && !t.IsChildOf(hit.transform)
                    && (hit.point - w).sqrMagnitude > 1f) continue;
                float dist = sp.z;
                float s = Mathf.Lerp(16f, 9f, Mathf.InverseLerp(2f, lootRange, dist));
                var r = new Rect(sp.x - s * 0.5f, Screen.height - sp.y - s * 0.5f, s, s);
                // The one E would take now is brighter and ringed; the E key itself is shown by the prompt under the
                // crosshair (InteractionPromptUI), so a marker never shows an E that pressing wouldn't act on.
                bool focused = _interactor != null && _interactor.Current is Component fc && fc != null && (fc.transform == t || fc.transform.IsChildOf(t));
                if (focused)
                {
                    var rr = new Rect(r.center.x - s * 0.95f, r.center.y - s * 0.95f, s * 1.9f, s * 1.9f);
                    Draw(rr, _ring, new Color(1f, 0.9f, 0.6f, 0.95f));
                }
                Draw(r, _diamond, new Color(1f, 0.85f, 0.45f, focused ? 1f : 0.75f));
            }

            foreach (var t in _craft)
            {
                if (t == null) continue;
                var w = t.position + Vector3.up * 1.1f;
                var sp = cam.WorldToScreenPoint(w);
                if (sp.z <= 0f) continue;
                if (Physics.Linecast(eye, w, out var hit, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(t) && (hit.point - w).sqrMagnitude > 1f) continue;
                float s = Mathf.Lerp(20f, 12f, Mathf.InverseLerp(2f, 30f, sp.z));
                var r = new Rect(sp.x - s * 0.5f, Screen.height - sp.y - s * 0.5f, s, s);
                Draw(r, _diamond, new Color(0.45f, 0.85f, 1f, 0.9f));
                GUI.Label(new Rect(r.center.x - 40f, r.yMax + 1f, 80f, 18f), "CRAFT", _dist);
            }

            // The objective marker is drawn by Progress/Objectives.
        }

        static void Draw(Rect r, Texture t, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, t);
            GUI.color = old;
        }

        static Texture2D Make(int size, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha((x + 0.5f) / size, (y + 0.5f) / size)));
            tex.Apply();
            return tex;
        }
    }
}
