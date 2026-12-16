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
    /// Stackable loot without a slot is listed beside the wheel. Releasing with nothing selected just closes it.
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
        readonly List<KeyValuePair<ItemDefinition, int>> _loot = new List<KeyValuePair<ItemDefinition, int>>();
        Vector2 _lootScroll;
        Texture2D _ring, _disc;
        GUIStyle _name, _body, _small, _slotText, _equippedTag, _lootTitle, _lootLabel, _lootCount;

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
            // The cursor is locked at the centre, so scrolling must work away from the panel itself.
            _lootScroll.y = Mathf.Max(0f, _lootScroll.y - mouse.scroll.ReadValue().y * 0.4f);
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
            _lootScroll = Vector2.zero;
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
            if (_combat != null && _combat.WeaponInHand && _combat.CurrentWeapon.Value.item == item) return true;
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
            var bow = Combat.PlayerBow.Instance;
            if (bow != null && bow.IsBow(item))
            {
                if (_light != null) _light.Stow();
                bow.Equip(true);
                ScreenUI.Hint(item.DisplayName + " in hand. Hold RMB to draw, LMB to shoot.", 2.5f);
                return;
            }
            if (_combat != null && _combat.IsWeapon(item))
            {
                if (_light != null) _light.Stow();
                if (bow != null) bow.Equip(false);
                _combat.Preferred = item;
                ScreenUI.Hint(item.DisplayName + " in hand", 1.5f);
                return;
            }
            if (item.IsConsumable)
            {
                if (_bag.TryConsume(item)) ScreenUI.Hint((item.Category == ItemCategory.Food ? "Ate " : "Used ") + item.DisplayName, 1.5f);
                return;
            }
            if (_light != null && _light.IsLight(item)) { _light.Equip(item); return; }
            ScreenUI.Hint(item.DisplayName + (string.IsNullOrEmpty(item.Description) ? "" : ": " + item.Description), 3f);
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
            _equippedTag = new GUIStyle(_small) { fontSize = 9, wordWrap = false };
            _lootTitle = new GUIStyle(_small) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
            _lootTitle.normal.textColor = new Color(0.96f, 0.8f, 0.42f);
            _lootLabel = new GUIStyle(_body) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            _lootCount = new GUIStyle(_lootLabel) { alignment = TextAnchor.MiddleRight };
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
            _loot.Clear();
            foreach (var entry in _bag.Items)
                if (entry.Value > 0 && !entry.Key.IsUnique && !_slots.Contains(entry.Key)) _loot.Add(entry);
            _loot.Sort((a, b) => string.Compare(a.Key.DisplayName, b.Key.DisplayName, System.StringComparison.OrdinalIgnoreCase));
            float panelWidth = Mathf.Clamp(Screen.width * 0.24f, 138f, 210f);
            float panelX = Screen.width - panelWidth - 20f;
            float wheelRight = _loot.Count > 0 ? panelX - 12f : Screen.width;
            float outer = radius + 80f;
            float scale = Mathf.Min(1f, wheelRight / (outer * 2f + 30f), Screen.height / (outer * 2f + 82f));
            var c = new Vector2(Mathf.Min(Screen.width * 0.5f, wheelRight - (outer + 12f) * scale), Screen.height * 0.5f);
            Tint(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.3f), Texture2D.whiteTexture);

            var matrix = GUI.matrix;
            GUIUtility.ScaleAroundPivot(Vector2.one * scale, c);
            DrawWheel(c, outer);
            GUI.matrix = matrix;

            if (_loot.Count > 0) DrawLoot(panelX, Mathf.Max(54f, c.y - 110f), panelWidth);
        }

        void DrawWheel(Vector2 c, float outer)
        {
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
                bool owned = Owned(item);
                bool hasArtwork = HudStyle.DrawItemIcon(new Rect(p.x - 20, p.y - 27, 40, 40), item, sel, available: owned);
                if (!owned)
                {
                    if (!hasArtwork)
                    {
                        var lk = new GUIStyle(_slotText) { fontSize = 20 };
                        lk.normal.textColor = new Color(1f, 1f, 1f, 0.22f);
                        GUI.Label(r, "—", lk);
                    }
                    continue;   // play-test: no "empty" label, the dimmed slot says it
                }
                if (!hasArtwork)
                {
                    var st = new GUIStyle(_slotText) { fontSize = 12 };
                    st.normal.textColor = sel ? new Color(0.12f, 0.09f, 0.05f) : new Color(0.95f, 0.92f, 0.85f);
                    GUI.Label(r, Short(item.DisplayName), st);
                }
                var cnt = new GUIStyle(_small) { fontStyle = FontStyle.Bold };
                cnt.normal.textColor = sel ? new Color(0.15f, 0.1f, 0.05f) : new Color(0.85f, 0.82f, 0.75f);
                bool isWeapon = _combat != null && _combat.IsWeapon(item);
                bool equipped = Equipped(item);
                bool equippedWeapon = equipped && isWeapon;
                string tag = equipped ? (isWeapon ? "Equipped" : "ON") : isWeapon ? "equip" : "×" + _bag.Count(item);
                if (equippedWeapon) _equippedTag.normal.textColor = cnt.normal.textColor;
                GUI.Label(new Rect(p.x - 46, p.y + 14, 92, 16), tag, equippedWeapon ? _equippedTag : cnt);
            }

            // Centre: what's selected.
            const float R = 95f;   // the centre disc; every line is kept inside it (play-test: text ran past the circle)
            Tint(new Rect(c.x - R, c.y - R, R * 2f, R * 2f), new Color(0.03f, 0.03f, 0.04f, 0.82f), _disc);
            if (_selected >= 0 && _selected < _slots.Count && !Owned(_slots[_selected])) { }   // not found yet: no text (play-test)
            else if (_selected >= 0 && _selected < _slots.Count)
            {
                var it = _slots[_selected];
                InCircle(c, R, -66f, 40f, it.DisplayName.ToUpperInvariant(), _name, 10);
                Tint(new Rect(c.x - 50, c.y - 20, 100, 1), new Color(1f, 1f, 1f, 0.4f), Texture2D.whiteTexture);
                InCircle(c, R, -14f, 52f, string.IsNullOrEmpty(it.Description) ? CategoryText(it) : it.Description, _body, 8);
                InCircle(c, R, 42f, 22f, $"Release {GameSettings.KeyName(key)} to {Verb(it)}", _small, 8);
            }
            else InCircle(c, R, -26f, 52f, "Move the mouse\nto choose", _body, 9);
        }

        void DrawLoot(float x, float y, float width)
        {
            GUI.Label(new Rect(x, y, width, 18f), "LOOT", _lootTitle);
            const float rowHeight = 25f;
            float contentHeight = _loot.Count * rowHeight;
            float viewHeight = Mathf.Min(contentHeight, Screen.height - y - 42f);
            bool overflow = contentHeight > viewHeight;
            float rowWidth = overflow ? width - 18f : width;
            _lootScroll = GUI.BeginScrollView(new Rect(x, y + 22f, width, viewHeight), _lootScroll,
                new Rect(0f, 0f, rowWidth, contentHeight), false, overflow);
            for (int i = 0; i < _loot.Count; i++)
            {
                var entry = _loot[i];
                float rowY = i * rowHeight;
                Tint(new Rect(0f, rowY, rowWidth, 22f), new Color(0f, 0f, 0f, 0.45f), Texture2D.whiteTexture);
                bool hasIcon = HudStyle.DrawItemIcon(new Rect(6f, rowY + 3f, 16f, 16f), entry.Key);
                float nameX = hasIcon ? 27f : 6f;
                GUI.Label(new Rect(nameX, rowY, rowWidth - nameX - 42f, 22f), entry.Key.DisplayName, _lootLabel);
                GUI.Label(new Rect(rowWidth - 42f, rowY, 36f, 22f), "×" + entry.Value, _lootCount);
            }
            GUI.EndScrollView();
        }

        string Verb(ItemDefinition it) =>
            _combat != null && _combat.IsWeapon(it) ? "hold it" :
            it.Category == ItemCategory.Food ? "eat" :
            it.Category == ItemCategory.Medical ? "use" :
            _light != null && _light.IsLight(it) ? "switch the light" : "look at it";

        static string CategoryText(ItemDefinition it) => it.Category switch
        {
            ItemCategory.Weapon => "Weapon",
            ItemCategory.Food => "Food: restores stamina",
            ItemCategory.Medical => "Medical: restores health",
            ItemCategory.KeyItem => "Key item",
            ItemCategory.Trinket => "Trinket",
            _ => it.Category.ToString()
        };

        /// <summary>
        /// A label centred in the disc of radius <paramref name="r"/> round <paramref name="c"/>, from
        /// <paramref name="top"/> (relative to the centre) down <paramref name="height"/>: as wide as the circle is at
        /// its narrowest there, with the font shrunk (down to <paramref name="minSize"/>) until the text fits.
        /// </summary>
        static void InCircle(Vector2 c, float r, float top, float height, string text, GUIStyle style, int minSize)
        {
            float edge = Mathf.Max(Mathf.Abs(top), Mathf.Abs(top + height));
            float w = 2f * Mathf.Sqrt(Mathf.Max(0f, r * r - edge * edge)) - 12f;
            var st = new GUIStyle(style) { wordWrap = true, clipping = TextClipping.Clip };
            var content = new GUIContent(text);
            for (int size = style.fontSize; size >= minSize; size--)
            {
                st.fontSize = size;
                if (st.CalcHeight(content, w) <= height + 1f) break;
            }
            GUI.Label(new Rect(c.x - w * 0.5f, c.y + top, w, height), content, st);
        }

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
