using System.Collections.Generic;
using Subject22.Combat;
using Subject22.Items;
using Subject22.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using Subject22.Settings;

namespace Subject22.UI
{
    /// <summary>
    /// A Far Cry-style item wheel (TODO I1). Hold Tab: the game slows down, the camera stops turning, and a ring
    /// of the usable things carried appears (weapons, food, medicine, lights, key items). Move the mouse towards
    /// one to select it; the middle shows its name, count and description. Let go of Tab to use it:
    /// - a weapon becomes the one in hand (PlayerCombat.Preferred)
    /// - food is eaten, a bandage is used (through Inventory, so Survivor heals and stamina refills)
    /// - a light (electric torch, lantern, firetorch) switches to the next light, like F
    /// Materials (scrap, wire, tape …) are listed under the wheel. Releasing with nothing selected just closes it.
    /// </summary>
    public sealed class InventoryWheel : MonoBehaviour
    {
        Key key => GameSettings.KeyOf(GameAction.Inventory);   // Options > Controls
        [SerializeField] float slowMotion = 0.2f;
        [SerializeField] float radius = 140f;
        [Tooltip("Fixed slots, always shown in this order: greyed out until found, usable once carried, highlighted when in hand. Set by step 6.")]
        [SerializeField] List<ItemDefinition> fixedSlots = new List<ItemDefinition>();

        Inventory _bag;
        FirstPersonController _fpc;
        PlayerCombat _combat;
        HandLight _light;
        Survivor _survivor;

        bool _open;
        float _oldScale = 1f;
        bool _oldInput = true;
        Vector2 _aim;
        int _selected = -1;
        readonly List<ItemDefinition> _slots = new List<ItemDefinition>();
        Texture2D _ring, _disc;
        GUIStyle _name, _body, _small, _slotText;

        public bool IsOpen => _open;
        /// <summary>True while any wheel is open (other HUD pieces hide).</summary>
        public static bool AnyOpen { get; private set; }

        void Awake()
        {
            _bag = GetComponent<Inventory>();
            _fpc = GetComponent<FirstPersonController>();
            _combat = GetComponent<PlayerCombat>();
            _light = GetComponent<HandLight>();
            _survivor = GetComponent<Survivor>();
        }

        void OnDisable() { if (_open) Close(false); }

        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null || _bag == null) return;

            if (!_open)
            {
                bool canOpen = Cursor.lockState == CursorLockMode.Locked && (_fpc == null || _fpc.InputEnabled)
                               && (_survivor == null || !_survivor.Recovering);
                if (canOpen && !TutorialCards.IsOpen && kb[key].wasPressedThisFrame) Open();
                return;
            }

            // Selection follows the mouse direction (the cursor stays locked).
            _aim += mouse.delta.ReadValue() * new Vector2(1f, -1f);
            if (_aim.magnitude > 120f) _aim = _aim.normalized * 120f;
            _selected = -1;
            if (_slots.Count > 0 && _aim.magnitude > 30f)
            {
                float ang = Mathf.Atan2(_aim.x, -_aim.y) * Mathf.Rad2Deg;   // 0 = up, clockwise
                if (ang < 0f) ang += 360f;
                float sector = 360f / _slots.Count;
                _selected = Mathf.RoundToInt(ang / sector) % _slots.Count;
            }
            if (!kb[key].isPressed) Close(true);
        }

        void Open()
        {
            Refresh();
            _open = true;
            AnyOpen = true;
            _aim = Vector2.zero;
            _selected = -1;
            _oldScale = Time.timeScale;
            Time.timeScale = slowMotion;
            if (_fpc != null) { _oldInput = _fpc.InputEnabled; _fpc.InputEnabled = false; }
        }

        void Close(bool use)
        {
            _open = false;
            AnyOpen = false;
            Time.timeScale = _oldScale <= 0f ? 1f : _oldScale;
            if (_fpc != null) _fpc.InputEnabled = _oldInput;
            if (use && _selected >= 0 && _selected < _slots.Count && Owned(_slots[_selected])) Use(_slots[_selected]);
        }

        bool Owned(ItemDefinition item) => item != null && _bag.Count(item) > 0;

        /// <summary>True for the weapon in hand or the light that's on.</summary>
        bool Equipped(ItemDefinition item)
        {
            if (item == null) return false;
            if (_combat != null && _combat.CurrentWeapon.HasValue && _combat.CurrentWeapon.Value.item == item) return true;
            return _light != null && _light.CurrentItem == item && _light.IsOn;
        }

        /// <summary>
        /// The wheel's slots. With fixed slots (the normal case) every slot is always there, found or not, so the
        /// wheel never jumps around; anything else carried that can be used fills the free places after them.
        /// </summary>
        void Refresh()
        {
            _slots.Clear();
            foreach (var f in fixedSlots) if (f != null && !_slots.Contains(f)) _slots.Add(f);
            var order = new[] { ItemCategory.Weapon, ItemCategory.Food, ItemCategory.Medical, ItemCategory.KeyItem, ItemCategory.Trinket, ItemCategory.Ammo };
            foreach (var cat in order)
                foreach (var kv in _bag.Items)
                    if (kv.Key.Category == cat && kv.Value > 0 && !_slots.Contains(kv.Key)) _slots.Add(kv.Key);
            while (_slots.Count > 12) _slots.RemoveAt(_slots.Count - 1);
        }

        void Use(ItemDefinition item)
        {
            if (item == null) return;
            if (_combat != null && _combat.IsWeapon(item))
            {
                _combat.Preferred = item;
                ScreenUI.Hint(item.DisplayName + " in hand", 1.5f);
                return;
            }
            if (item.IsConsumable)
            {
                if (_bag.TryConsume(item)) ScreenUI.Hint((item.Category == ItemCategory.Food ? "Ate " : "Used ") + item.DisplayName, 1.5f);
                return;
            }
            if (_light != null && IsLight(item)) { _light.CycleLight(); return; }
            ScreenUI.Hint(item.DisplayName + (string.IsNullOrEmpty(item.Description) ? "" : ": " + item.Description), 3f);
        }

        static bool IsLight(ItemDefinition item)
        {
            string n = item.name.ToLowerInvariant();
            return n.Contains("torch") || n.Contains("lantern") || n.Contains("lamp");
        }

        // ------------------------------------------------------------------ drawing

        void Styles()
        {
            if (_name != null) return;
            _ring = MakeRing(256, 0.62f, 0.98f);
            _disc = MakeRing(128, 0f, 0.98f);
            _name = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _name.normal.textColor = new Color(0.97f, 0.94f, 0.86f);
            _body = new GUIStyle(_name) { fontSize = 12, fontStyle = FontStyle.Normal };
            _body.normal.textColor = new Color(0.82f, 0.8f, 0.74f);
            _small = new GUIStyle(_body) { fontSize = 11 };
            _slotText = new GUIStyle(_name) { fontSize = 11 };
        }

        Texture2D _wedge;
        int _wedgeFor = -1;

        /// <summary>One ring sector pointing up, sized for n slots (with a small gap between sectors).</summary>
        Texture2D Wedge(int n)
        {
            if (_wedge != null && _wedgeFor == n) return _wedge;
            if (_wedge != null) DestroyImmediate(_wedge);
            const int size = 512;
            _wedge = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            float half = 180f / Mathf.Max(1, n) - 1.6f;
            float h = size * 0.5f;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var v = new Vector2(x + 0.5f - h, y + 0.5f - h);
                    float d = v.magnitude / h;
                    float ang = Mathf.Abs(Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg);   // 0 = up
                    float a = Mathf.Clamp01((0.97f - d) * 120f) * Mathf.Clamp01((d - 0.46f) * 120f) * Mathf.Clamp01((half - ang) * 2f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            _wedge.SetPixels(px);
            _wedge.Apply();
            _wedgeFor = n;
            return _wedge;
        }

        void OnGUI()
        {
            if (!_open) return;
            Styles();
            var c = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float outer = radius + 80f;

            Tint(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.3f), Texture2D.whiteTexture);
            GUI.Label(new Rect(c.x - 200, c.y - outer - 34, 400, 24), "FIELD PACK" + (_survivor != null ? $"   ·   LEVEL {_survivor.Level}" : ""), _name);

            int n = Mathf.Max(1, _slots.Count);
            var wedge = Wedge(n);
            var ringRect = new Rect(c.x - outer, c.y - outer, outer * 2f, outer * 2f);
            for (int i = 0; i < n; i++)
            {
                float deg = i * 360f / n;
                bool sel = i == _selected && _slots.Count > 0;
                bool have = i < _slots.Count && Owned(_slots[i]);
                bool on = have && Equipped(_slots[i]);
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(deg, c);
                Color col = !have ? new Color(0.05f, 0.05f, 0.06f, sel ? 0.75f : 0.5f)
                          : sel ? new Color(0.96f, 0.8f, 0.42f, 0.78f)
                          : on ? new Color(0.32f, 0.5f, 0.3f, 0.8f)
                          : new Color(0.08f, 0.08f, 0.09f, 0.72f);
                Tint(ringRect, col, wedge);
                GUI.matrix = m;
            }
            if (_slots.Count == 0) GUI.Label(new Rect(c.x - 120, c.y - 20, 240, 40), "Nothing to use yet", _name);

            for (int i = 0; i < _slots.Count; i++)
            {
                float a = i * Mathf.PI * 2f / _slots.Count;
                var p = c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * (outer * 0.73f);
                bool sel = i == _selected;
                var item = _slots[i];
                var r = new Rect(p.x - 46, p.y - 26, 92, 40);
                if (!Owned(item))
                {
                    // Not found yet: an empty, unusable slot.
                    var lk = new GUIStyle(_slotText) { fontSize = 20 };
                    lk.normal.textColor = new Color(1f, 1f, 1f, 0.22f);
                    GUI.Label(r, "—", lk);
                    var ls = new GUIStyle(_small);
                    ls.normal.textColor = new Color(1f, 1f, 1f, 0.28f);
                    GUI.Label(new Rect(p.x - 46, p.y + 14, 92, 16), "empty", ls);
                    continue;
                }
                // Weapons and bandages show an icon, not their name (playtest). Real pictures go in
                // Assets/_Project/Resources/Icons/<item asset name>.png; until then generated silhouettes stand in.
                var gen = item.Icon == null ? HudStyle.ItemIcon(item.name) : null;
                if (item.Icon != null)
                {
                    var tr = item.Icon.textureRect; var tex = item.Icon.texture;
                    GUI.DrawTextureWithTexCoords(new Rect(p.x - 20, p.y - 26, 40, 40), tex,
                        new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height));
                }
                else if (gen != null)
                {
                    var ic = sel ? new Color(0.12f, 0.09f, 0.05f) : new Color(0.95f, 0.92f, 0.85f);
                    HudStyle.Draw(new Rect(p.x - 21, p.y - 29, 42, 42), gen, ic);
                }
                else
                {
                    var st = new GUIStyle(_slotText) { fontSize = 12 };
                    st.normal.textColor = sel ? new Color(0.12f, 0.09f, 0.05f) : new Color(0.95f, 0.92f, 0.85f);
                    GUI.Label(r, Short(item.DisplayName), st);
                }
                var cnt = new GUIStyle(_small) { fontStyle = FontStyle.Bold };
                cnt.normal.textColor = sel ? new Color(0.15f, 0.1f, 0.05f) : new Color(0.85f, 0.82f, 0.75f);
                bool isWeapon = _combat != null && _combat.IsWeapon(item);
                string tag = Equipped(item) ? (isWeapon ? "EQUIPPED" : "ON") : isWeapon ? "equip" : "×" + _bag.Count(item);
                GUI.Label(new Rect(p.x - 46, p.y + 14, 92, 16), tag, cnt);
            }

            // Centre: what's selected.
            Tint(new Rect(c.x - 92, c.y - 92, 184, 184), new Color(0.03f, 0.03f, 0.04f, 0.82f), _disc);
            if (_selected >= 0 && _selected < _slots.Count && !Owned(_slots[_selected]))
                GUI.Label(new Rect(c.x - 80, c.y - 30, 160, 60), "Empty slot\nnot found yet", _body);
            else if (_selected >= 0 && _selected < _slots.Count)
            {
                var it = _slots[_selected];
                GUI.Label(new Rect(c.x - 84, c.y - 64, 168, 44), it.DisplayName.ToUpperInvariant(), _name);
                Tint(new Rect(c.x - 60, c.y - 18, 120, 1), new Color(1f, 1f, 1f, 0.4f), Texture2D.whiteTexture);
                GUI.Label(new Rect(c.x - 82, c.y - 12, 164, 58), string.IsNullOrEmpty(it.Description) ? CategoryText(it) : it.Description, _body);
                GUI.Label(new Rect(c.x - 84, c.y + 52, 168, 18), "release TAB to " + Verb(it), _small);
            }
            else GUI.Label(new Rect(c.x - 80, c.y - 30, 160, 60), "Move the mouse\nto choose", _body);

            // Materials down the right side.
            float y = c.y - 110f, x = Screen.width - 230f;
            var head = new GUIStyle(_small) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
            head.normal.textColor = new Color(0.96f, 0.8f, 0.42f);
            var line = new GUIStyle(_body) { alignment = TextAnchor.MiddleLeft };
            bool any = false;
            foreach (var kv in _bag.Items)
            {
                if (kv.Key.Category != ItemCategory.Material || kv.Value <= 0) continue;
                if (!any) { GUI.Label(new Rect(x, y, 200, 18), "MATERIALS", head); y += 22f; any = true; }
                Tint(new Rect(x - 8, y, 210, 22), new Color(0f, 0f, 0f, 0.45f), Texture2D.whiteTexture);
                GUI.Label(new Rect(x, y, 140, 22), kv.Key.DisplayName, line);
                GUI.Label(new Rect(x + 140, y, 56, 22), "×" + kv.Value, line);
                y += 25f;
            }
        }

        string Verb(ItemDefinition it) =>
            _combat != null && _combat.IsWeapon(it) ? "hold it" :
            it.Category == ItemCategory.Food ? "eat" :
            it.Category == ItemCategory.Medical ? "use" :
            IsLight(it) ? "switch the light" : "look at it";

        static string CategoryText(ItemDefinition it) => it.Category switch
        {
            ItemCategory.Weapon => "Weapon",
            ItemCategory.Food => "Food: restores stamina",
            ItemCategory.Medical => "Medical: restores health",
            ItemCategory.KeyItem => "Key item",
            ItemCategory.Trinket => "Trinket",
            _ => it.Category.ToString()
        };

        static string Short(string s)
        {
            if (s.Length <= 12) return s;
            int sp = s.IndexOf(' ', 6);
            return sp > 0 ? s.Substring(0, sp) + "\n" + s.Substring(sp + 1) : s.Substring(0, 12);
        }

        static void Tint(Rect r, Color c, Texture t)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, t);
            GUI.color = old;
        }

        /// <summary>A soft-edged ring (inner/outer as fractions of the radius); inner 0 makes a disc.</summary>
        static Texture2D MakeRing(int size, float inner, float outer)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            float h = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + 0.5f - h, y + 0.5f - h).magnitude / h;
                    float a = Mathf.Clamp01((outer - d) * size * 0.25f) * (inner > 0f ? Mathf.Clamp01((d - inner) * size * 0.25f) : 1f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            return tex;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTime() { Time.timeScale = 1f; AnyOpen = false; }   // domain reload is off: never start Play mode slowed down
    }
}
