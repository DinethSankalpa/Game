using System;
using System.Collections.Generic;
using Subject22.Player;
using Subject22.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.Items
{
    /// <summary>
    /// Crafting at campsites (TODO I4, GDD 3.3). The recipes:
    /// - Arrows: 2 Wood + 1 Scrap Metal = 5 Arrows (needs a bow; arrows aren't loot).
    /// - Bandage: 2 Tape = 1 Bandage (not in the GDD's table: bandages aren't loot either, so this is the way to get them).
    /// - Sword-Bow Hybrid: Rusty Sword + Makeshift Bow + 4 Tape + 2 Scrap Metal, from level 7.
    /// The table is <c>PlayableBuilder.RecipeTable</c> (step 8). A <see cref="CraftingStation"/> at each camp opens
    /// the window (E); W/S or the mouse picks a recipe, Enter, Space or a click crafts it, Esc or E closes.
    /// Crafting gives no XP (the items aren't finds).
    /// Sits on the Player (Subject 22 > Build Steps > 8).
    /// </summary>
    [RequireComponent(typeof(Inventory))]
    public sealed class Crafting : MonoBehaviour
    {
        [Serializable]
        public struct Recipe
        {
            public string id;
            public string label;
            [TextArea] public string description;
            public List<ItemAmount> inputs;
            public ItemDefinition output;
            [Min(1)] public int outputCount;
            [Tooltip("Lowest level it can be made at (0 = any).")]
            public int minLevel;
            [Tooltip("At least one of these must be carried (not used up), e.g. a bow for arrows.")]
            public List<ItemDefinition> needsAny;
        }

        [SerializeField] List<Recipe> recipes = new List<Recipe>();

        public static bool IsOpen { get; private set; }
        /// <summary>True on the frame the window closed (so Esc doesn't also open the pause menu).</summary>
        public static bool ClosedThisFrame => Time.frameCount == _closedFrame;
        static int _closedFrame = -1;

        public IReadOnlyList<Recipe> Recipes => recipes;
        public static event Action<Recipe> Crafted;

        Inventory _bag;
        Survivor _survivor;
        FirstPersonController _fpc;
        AudioSource _audio;
        bool _open;
        int _selected;
        int _openedFrame;
        string _where = "Campsite";
        string _flash;
        float _flashUntil;
        GUIStyle _title, _name, _body, _small;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() { IsOpen = false; _closedFrame = -1; Crafted = null; }

        public void Configure(List<Recipe> list) => recipes = list;

        void Awake()
        {
            _bag = GetComponent<Inventory>();
            _survivor = GetComponent<Survivor>();
            _fpc = GetComponent<FirstPersonController>();
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
        }

        void OnDisable() { if (_open) Close(); }

        // ------------------------------------------------------------------ the rules

        /// <summary>Why the recipe can't be made now, or null if it can.</summary>
        public string BlockReason(Recipe r)
        {
            if (r.output == null) return "Missing item";
            if (r.minLevel > 0 && (_survivor == null || _survivor.Level < r.minLevel)) return $"Needs level {r.minLevel}";
            if (r.needsAny != null && r.needsAny.Count > 0)
            {
                bool any = false;
                foreach (var t in r.needsAny) if (t != null && _bag.Has(t)) { any = true; break; }
                if (!any) return "Needs " + Names(r.needsAny);
            }
            if (r.output.IsUnique && _bag.Has(r.output)) return "Already made";
            if (r.inputs != null && !_bag.HasAll(r.inputs)) return "Not enough materials";
            return null;
        }

        /// <summary>Uses up the inputs and adds the output. False (and nothing changes) if it can't be made.</summary>
        public bool Craft(Recipe r)
        {
            if (BlockReason(r) != null) return false;
            if (r.inputs != null && !_bag.RemoveAll(r.inputs)) return false;
            // Making something isn't finding it: no XP.
            Progress.Experience.Muted = true;
            try { _bag.Add(r.output, Mathf.Max(1, r.outputCount)); }
            finally { Progress.Experience.Muted = false; }
            Crafted?.Invoke(r);
            return true;
        }

        static string Names(List<ItemDefinition> items)
        {
            var names = new List<string>();
            foreach (var i in items) if (i != null) names.Add(i.DisplayName);
            return names.Count == 0 ? "a tool" : string.Join(" or ", names);
        }

        // ------------------------------------------------------------------ the window

        /// <summary>Opens the crafting window (from a <see cref="CraftingStation"/>).</summary>
        public void Open(string where)
        {
            if (_open || PauseMenu.IsOpen || WorldMap.IsOpen || InventoryWheel.AnyOpen) return;
            _open = IsOpen = true;
            _where = string.IsNullOrEmpty(where) ? "Campsite" : where;
            _openedFrame = Time.frameCount;
            _selected = Mathf.Clamp(_selected, 0, Mathf.Max(0, recipes.Count - 1));
            if (_fpc != null) _fpc.InputEnabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Close()
        {
            if (!_open) return;
            _open = IsOpen = false;
            _closedFrame = Time.frameCount;
            if (_fpc != null) _fpc.InputEnabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Update()
        {
            if (!_open) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (Time.frameCount == _openedFrame) return;   // the E that opened it mustn't close it
            if (kb.escapeKey.wasPressedThisFrame || Subject22.Settings.GameSettings.Pressed(Subject22.Settings.GameAction.Interact)) { Close(); return; }
            if (recipes.Count == 0) return;
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) _selected = (_selected + recipes.Count - 1) % recipes.Count;
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) _selected = (_selected + 1) % recipes.Count;
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) TryCraft(_selected);
        }

        void TryCraft(int index)
        {
            if (index < 0 || index >= recipes.Count) return;
            var r = recipes[index];
            string why = BlockReason(r);
            if (why == null && Craft(r))
            {
                Flash($"Made {r.output.Describe(Mathf.Max(1, r.outputCount))}");
                Play(Combat.CombatSounds.BowDraw, 1.3f, 0.5f);
            }
            else Flash(why ?? "Can't make that");
        }

        void Flash(string text)
        {
            _flash = text;
            _flashUntil = Time.unscaledTime + 2f;
        }

        void Play(AudioClip clip, float pitch, float volume)
        {
            if (clip == null || _audio == null) return;
            _audio.pitch = pitch;
            _audio.PlayOneShot(clip, volume);
        }

        void Styles()
        {
            _title = HudStyle.Style(HudStyle.Title, 34f, TextAnchor.MiddleLeft, false);
            _name = HudStyle.Style(HudStyle.Label, 21f, TextAnchor.MiddleLeft, false);
            _body = HudStyle.Style(HudStyle.Body, 15f, TextAnchor.UpperLeft, true);
            _small = HudStyle.Style(HudStyle.Label, 15f, TextAnchor.MiddleLeft, false);
        }

        void OnGUI()
        {
            if (!_open) return;
            GUI.depth = -75;
            Styles();
            float S = HudStyle.S;
            float w = Mathf.Min(Screen.width - 40f, 760f * S), h = Mathf.Min(Screen.height - 40f, 560f * S);
            var panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            HudStyle.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.45f));
            HudStyle.Fill(panel, new Color(0.06f, 0.06f, 0.07f, 0.92f));
            HudStyle.Fill(new Rect(panel.x, panel.y, panel.width, 3f * S), HudStyle.Gold);

            float pad = 22f * S;
            HudStyle.Text(new Rect(panel.x + pad, panel.y + pad, w - pad * 2f, 40f * S), "CRAFTING", _title, HudStyle.Cream);
            HudStyle.Text(new Rect(panel.x + pad, panel.y + pad + 38f * S, w - pad * 2f, 22f * S), _where.ToUpperInvariant(), _small, HudStyle.Gold);

            // Left: the recipes. Right: the selected one's inputs and the craft button.
            float top = panel.y + pad + 72f * S;
            float listW = w * 0.42f;
            float rowH = 46f * S;
            var mouse = Event.current.mousePosition;
            for (int i = 0; i < recipes.Count; i++)
            {
                var r = recipes[i];
                var row = new Rect(panel.x + pad, top + i * (rowH + 6f * S), listW, rowH);
                bool can = BlockReason(r) == null;
                bool sel = i == _selected;
                if (row.Contains(mouse) && Event.current.type == EventType.MouseDown) { _selected = i; Event.current.Use(); }
                HudStyle.Fill(row, sel ? new Color(0.96f, 0.8f, 0.42f, 0.22f) : new Color(1f, 1f, 1f, 0.04f));
                if (sel) HudStyle.Fill(new Rect(row.x, row.y, 3f * S, row.height), HudStyle.Gold);
                string count = r.output != null && r.outputCount > 1 ? $"  ×{r.outputCount}" : "";
                HudStyle.Text(new Rect(row.x + 14f * S, row.y, row.width - 20f * S, row.height), r.label + count, _name,
                              can ? HudStyle.Cream : HudStyle.Dim, can ? 1f : 0.6f);
            }
            if (recipes.Count == 0)
                HudStyle.Text(new Rect(panel.x + pad, top, listW, 30f * S), "Nothing to make.", _name, HudStyle.Dim);

            if (recipes.Count > 0)
            {
                var r = recipes[Mathf.Clamp(_selected, 0, recipes.Count - 1)];
                float x = panel.x + pad + listW + 26f * S, dw = panel.xMax - pad - x;
                float y = top;
                HudStyle.Text(new Rect(x, y, dw, 30f * S), r.label, _name, HudStyle.Gold);
                y += 34f * S;
                if (!string.IsNullOrEmpty(r.description))
                {
                    float dh = HudStyle.Height(r.description, _body, dw);
                    HudStyle.Text(new Rect(x, y, dw, dh), r.description, _body, HudStyle.Dim);
                    y += dh + 14f * S;
                }
                HudStyle.Text(new Rect(x, y, dw, 22f * S), "NEEDS", _small, HudStyle.Dim);
                y += 26f * S;
                if (r.inputs != null)
                    foreach (var need in r.inputs)
                    {
                        if (need.item == null) continue;
                        int have = _bag.Count(need.item);
                        bool ok = have >= need.amount;
                        HudStyle.Text(new Rect(x, y, dw * 0.7f, 24f * S), need.item.DisplayName, _name, ok ? HudStyle.Cream : HudStyle.Dim);
                        var right = HudStyle.Style(HudStyle.Label, 19f, TextAnchor.MiddleRight, false);
                        HudStyle.Text(new Rect(x, y, dw, 24f * S), $"{have} / {need.amount}", right, ok ? HudStyle.Cream : HudStyle.Danger);
                        y += 28f * S;
                    }
                if (r.needsAny != null && r.needsAny.Count > 0)
                {
                    bool any = false;
                    foreach (var t in r.needsAny) if (t != null && _bag.Has(t)) any = true;
                    HudStyle.Text(new Rect(x, y, dw, 24f * S), "Carrying " + Names(r.needsAny), _name, any ? HudStyle.Cream : HudStyle.Danger);
                    y += 28f * S;
                }
                if (r.minLevel > 0)
                {
                    bool ok = _survivor != null && _survivor.Level >= r.minLevel;
                    HudStyle.Text(new Rect(x, y, dw, 24f * S), $"Level {r.minLevel}", _name, ok ? HudStyle.Cream : HudStyle.Danger);
                    y += 28f * S;
                }

                string why = BlockReason(r);
                var button = new Rect(x, panel.yMax - pad - 50f * S, dw, 44f * S);
                bool hover = button.Contains(mouse);
                HudStyle.Fill(button, why == null ? new Color(0.96f, 0.8f, 0.42f, hover ? 0.95f : 0.8f) : new Color(1f, 1f, 1f, 0.08f));
                var centre = HudStyle.Style(HudStyle.Label, 20f, TextAnchor.MiddleCenter, false);
                HudStyle.Text(button, why == null ? "CRAFT  (Enter)" : why.ToUpperInvariant(), centre, why == null ? new Color(0.08f, 0.07f, 0.06f) : HudStyle.Dim);
                if (hover && Event.current.type == EventType.MouseDown) { TryCraft(_selected); Event.current.Use(); }
            }

            if (_flash != null && Time.unscaledTime < _flashUntil)
                HudStyle.Text(new Rect(panel.x + pad, panel.yMax - pad - 50f * S, listW, 44f * S), _flash, _name, HudStyle.Gold,
                              Mathf.Clamp01((_flashUntil - Time.unscaledTime) / 0.5f));
            HudStyle.Text(new Rect(panel.x + pad, panel.yMax + 8f * S, w, 22f * S), "W / S  choose     Enter  craft     E / Esc  close", _small, HudStyle.Dim, 0.85f);
        }
    }
}
