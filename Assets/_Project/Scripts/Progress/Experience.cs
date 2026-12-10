using System;
using System.Collections.Generic;
using Subject22.Combat;
using Subject22.Items;
using Subject22.Player;
using Subject22.Story;
using Subject22.UI;
using Subject22.World;
using UnityEngine;

namespace Subject22.Progress
{
    /// <summary>
    /// XP and levels (TODO U3). XP comes from objectives and acts (Objectives), discovering areas (AreaDiscovery),
    /// finding campsites, killing animals (Creature.Killed) and finding items. Every amount is in the tables below.
    ///
    /// Levels follow the GDD 3.3 curve (Survivor.MaxFor: 100 HP and stamina at level 1, up to 250 at level 7).
    /// XP can level you up early, and the GDD's story milestones (the dog, the end of Act I, the bear...) always
    /// lift you to at least their level, so the curve holds however much you explore. A level-up refills health
    /// and stamina.
    ///
    /// Draws an XP bar under the vitals, "+50 XP  Discovered: The Hollow Woods" pop-ups and a level-up banner.
    /// Sits on the Player (Subject 22 > Build Steps > 8).
    /// </summary>
    [RequireComponent(typeof(Survivor))]
    public sealed class Experience : MonoBehaviour
    {
        // ------------------------------------------------------------------ the tables

        public const int MaxLevel = 7;

        /// <summary>Total XP needed for each level (index 0 = level 1).</summary>
        public static readonly int[] LevelXp = { 0, 150, 400, 800, 1400, 2100, 3000 };

        public const int AreaXp = 50;
        public const int CampXp = 75;
        public const int ObjectiveXp = 40;
        public const int ActXp = 150;
        /// <summary>A kill is worth half the animal's health: dog 60, wolf 100, bear and alpha wolf 500.</summary>
        public const float KillXpPerHealth = 0.5f;

        public static int ItemXp(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.KeyItem: return 30;
                case ItemCategory.Weapon: return 50;
                case ItemCategory.Trinket: return 75;
                default: return 5;   // materials, food, medicine, ammo
            }
        }

        /// <summary>GDD 3.3: the story moment that brings each level. Any one of the flags counts.</summary>
        public static readonly (int level, string[] flags, string why)[] Milestones =
        {
            (2, new[] { "act1_dog_defeated", "act1_hound_safe" }, "The mutated dog is dead"),
            (3, new[] { "act1_complete" }, "End of Act I"),
            (4, new[] { "act2_complete" }, "End of Act II"),
            (5, new[] { "act3_bear_defeated" }, "The bear is dead"),
            (6, new[] { "camp_church_bunker" }, "Found the church bunker"),
            (7, new[] { "act6_eagle_defeated", "act6_complete" }, "The bridge eagle is dead"),
        };

        /// <summary>GDD: the crowbar reaches Tier 2 at level 7 (the organizer loot boxes and the port steel box).</summary>
        public const string CrowbarTier2Flag = "crowbar_tier2";
        public const int CrowbarTier2Level = 7;

        public static int LevelFor(int xp)
        {
            int level = 1;
            for (int i = 1; i < LevelXp.Length; i++) if (xp >= LevelXp[i]) level = i + 1;
            return level;
        }

        // ------------------------------------------------------------------ state

        /// <summary>Raised on every gain: (amount, reason).</summary>
        public static event Action<int, string> Gained;
        /// <summary>Raised when the level goes up: the new level.</summary>
        public static event Action<int> LeveledUp;
        /// <summary>While true nothing gives XP (a save being restored sets its flags and items again).</summary>
        public static bool Muted;
        public static Experience Instance { get; private set; }

        public int Total { get; private set; }
        public int Level => LevelFor(Total);
        /// <summary>0-1 progress from this level to the next (1 at the top level).</summary>
        public float Progress
        {
            get
            {
                int l = Level;
                if (l >= MaxLevel) return 1f;
                return Mathf.InverseLerp(LevelXp[l - 1], LevelXp[l], Total);
            }
        }

        Survivor _survivor;
        Inventory _bag;
        PlayerDebugHUD _hud;

        struct Popup { public int amount; public string text; public float time; }
        readonly List<Popup> _popups = new List<Popup>();
        float _bannerAt = -99f;
        int _bannerLevel;
        string _bannerWhy;
        GUIStyle _small, _popupStyle, _bannerStyle, _bannerSub;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() { Gained = null; LeveledUp = null; Muted = false; Instance = null; }

        void Awake()
        {
            Instance = this;
            _survivor = GetComponent<Survivor>();
            _bag = GetComponent<Inventory>();
        }

        void OnEnable()
        {
            AreaDiscovery.Discovered += OnArea;
            Creature.Killed += OnKill;
            Eagle.Killed += OnEagle;
            StoryState.FlagSet += OnFlag;
            if (_bag != null) _bag.Changed += OnItem;
        }

        void OnDisable()
        {
            AreaDiscovery.Discovered -= OnArea;
            Creature.Killed -= OnKill;
            Eagle.Killed -= OnEagle;
            StoryState.FlagSet -= OnFlag;
            if (_bag != null) _bag.Changed -= OnItem;
        }

        void Start()
        {
            // Milestones already passed (a loaded save, or flags set before play): no pop-ups.
            foreach (var m in Milestones)
                foreach (var f in m.flags)
                    if (StoryState.Has(f)) Total = Mathf.Max(Total, LevelXp[m.level - 1]);
            Total = Mathf.Max(Total, LevelXp[Mathf.Clamp(_survivor.Level, 1, MaxLevel) - 1]);
            if (_survivor.Level != Level) _survivor.SetLevel(Level, _survivor.Health);
        }

        void Update()
        {
            // Something else raised the level (the Act I bunker scenes call Survivor.SetLevel): catch up.
            if (_survivor.Level > Level) Total = LevelXp[_survivor.Level - 1];
            // Level 7 upgrades the crowbar to Tier 2 (also after a loaded save or a level set by a scene).
            if (Level >= CrowbarTier2Level && !StoryState.Has(CrowbarTier2Flag))
            {
                StoryState.Set(CrowbarTier2Flag);
                if (!Muted) ScreenUI.Hint("Crowbar upgraded to Tier 2: it can pry open loot boxes and steel boxes now.", 5f);
            }
        }

        // ------------------------------------------------------------------ sources

        /// <summary>Give XP with the reason shown in the pop-up ("Objective: Kill the white wolf").</summary>
        public void Add(int amount, string reason)
        {
            if (Muted || amount <= 0) return;
            int before = Level;
            Total += amount;
            Gained?.Invoke(amount, reason);
            ShowPopup(amount, reason);
            AfterChange(before, null);
        }

        /// <summary>Set the XP from a save, without pop-ups.</summary>
        public void Restore(int total)
        {
            Total = Mathf.Max(0, total);
            _survivor.SetLevel(Level, _survivor.Health);
        }

        void OnArea(WorldArea area) => Add(AreaXp, "Discovered: " + area.Title);

        void OnKill(Creature c) => Add(Mathf.RoundToInt(c.MaxHealth * KillXpPerHealth), "Killed: " + c.DisplayName);

        void OnEagle(Eagle e) => Add(Mathf.RoundToInt(e.MaxHealth * KillXpPerHealth), "Killed: " + e.DisplayName);

        void OnItem(ItemDefinition item, int count, int change)
        {
            if (change > 0 && item != null) Add(ItemXp(item.Category), "Found: " + item.DisplayName);
        }

        void OnFlag(string flag)
        {
            if (Muted) return;
            if (flag.StartsWith("camp_"))
            {
                string label = "a campsite";
                foreach (var p in FastTravelPoint.All) if (p.Flag == flag) label = p.Label;
                Add(CampXp, "Campsite: " + label);
            }
            foreach (var m in Milestones)
            {
                if (Array.IndexOf(m.flags, flag) < 0 || Level >= m.level) continue;
                int before = Level;
                Total = LevelXp[m.level - 1];
                AfterChange(before, m.why);
            }
        }

        void AfterChange(int before, string why)
        {
            int now = Level;
            if (now <= before) return;
            _survivor.SetLevel(now);   // a new level refills health and stamina
            _bannerAt = Time.time;
            _bannerLevel = now;
            _bannerWhy = why;
            LeveledUp?.Invoke(now);
        }

        void ShowPopup(int amount, string text)
        {
            // Play-test: only the amount ("+50 XP"); the reason text got cut off by the area titles. Gains close
            // together add up into one line.
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i];
                if (Time.time - p.time < 1.5f) { p.amount += amount; p.time = Time.time; _popups[i] = p; return; }
            }
            _popups.Add(new Popup { amount = amount, text = text, time = Time.time });
            if (_popups.Count > 5) _popups.RemoveAt(0);
        }

        // ------------------------------------------------------------------ drawing

        const float PopupSeconds = 3.5f;

        void OnGUI()
        {
            if (WorldMap.IsOpen || InventoryWheel.AnyOpen || TutorialCards.IsOpen) return;
            if (_small == null)
            {
                _small = new GUIStyle(GUI.skin.label) { fontSize = 12 };
                _popupStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold };
                _bannerStyle = new GUIStyle(GUI.skin.label) { fontSize = 40, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                _bannerSub = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleCenter };
            }
            var gold = new Color(1f, 0.82f, 0.32f);

            // XP bar (playtest: make it modern): bottom centre, a level badge, a slim gold bar that glides up to the new
            // value with the just-earned part bright ahead of it, quarter ticks, and the numbers. Hidden with the vitals.
            if (_hud == null) _hud = GetComponent<PlayerDebugHUD>();
            bool vitals = _hud == null || _hud.ShowVitals;
            if (vitals) DrawXpBar();

            // Pop-ups on the right, newest at the bottom, fading out.
            float py = Screen.height * 0.45f;
            for (int i = 0; i < _popups.Count; i++)
            {
                float age = Time.time - _popups[i].time;
                if (age > PopupSeconds) continue;
                float a = Mathf.Clamp01(age / 0.15f) * Mathf.Clamp01((PopupSeconds - age) / 0.8f);
                var pop = HudStyle.Style(HudStyle.Title, 30f, TextAnchor.MiddleRight, false);
                var r = new Rect(Screen.width - 260f * HudStyle.S, py, 230f * HudStyle.S, 40f * HudStyle.S);
                HudStyle.Text(r, $"+{_popups[i].amount} XP", pop, gold, a);
                py += 42f * HudStyle.S;
            }
            _popups.RemoveAll(p => Time.time - p.time > PopupSeconds);

            // Level-up banner.
            float bt = Time.time - _bannerAt;
            if (bt < 4f)
            {
                float a = Mathf.Clamp01(bt / 0.3f) * Mathf.Clamp01((4f - bt) / 0.8f);
                float cy = Screen.height * 0.62f;
                var c = gold; c.a = a;
                Shadow(new Rect(0f, cy, Screen.width, 50f), $"LEVEL {_bannerLevel}", _bannerStyle, c, a);
                Fill(new Rect(Screen.width * 0.5f - 120f, cy + 52f, 240f, 2f), new Color(gold.r, gold.g, gold.b, a * 0.8f));
                string sub = $"Max health and stamina {Survivor.MaxFor(_bannerLevel):0}";
                if (!string.IsNullOrEmpty(_bannerWhy)) sub = _bannerWhy + "    " + sub;
                Shadow(new Rect(0f, cy + 58f, Screen.width, 26f), sub, _bannerSub, new Color(1f, 1f, 1f, a), a);
            }
        }

        float _shownProgress = -1f;
        int _shownLevel;

        void DrawXpBar()
        {
            float S = HudStyle.S;
            int lvl = Level;
            float target = lvl >= MaxLevel ? 1f : Progress;
            if (_shownProgress < 0f || lvl != _shownLevel) { _shownProgress = lvl != _shownLevel && _shownLevel > 0 ? 0f : target; _shownLevel = lvl; }
            _shownProgress = Mathf.MoveTowards(_shownProgress, target, Time.unscaledDeltaTime * 0.6f);
            bool rising = target - _shownProgress > 0.002f;

            float w = 470f * S, h = Mathf.Max(6f, 8f * S), badge = 40f * S;   // play-test: bigger
            float x = Screen.width * 0.5f - w * 0.5f + badge * 0.5f, y = Screen.height - 30f * S;
            var gold = HudStyle.Gold;

            // Soft dark band behind it all, so it reads over snow and sky.
            HudStyle.Draw(new Rect(x - badge - 50f * S, y - 30f * S, w + badge + 100f * S, 58f * S), HudStyle.Band, new Color(0f, 0f, 0f, 0.35f));

            // Level badge: a gold diamond with the level in it.
            var b = new Rect(x - badge - 10f * S, y + h * 0.5f - badge * 0.5f, badge, badge);
            HudStyle.Draw(new Rect(b.x - 2f, b.y - 2f, b.width + 4f, b.height + 4f), HudStyle.Diamond, new Color(0f, 0f, 0f, 0.6f));
            HudStyle.Draw(b, HudStyle.Diamond, new Color(gold.r, gold.g, gold.b, 0.95f));
            var num = HudStyle.Style(HudStyle.Title, 20f, TextAnchor.MiddleCenter, false);
            HudStyle.Text(new Rect(b.x, b.y + 1f, b.width, b.height), lvl.ToString(), num, new Color(0.1f, 0.08f, 0.05f));

            // The bar: dark track, the earned part (gold), the just-gained part (bright, ahead of the glide), ticks.
            var bar = new Rect(x, y, w, h);
            HudStyle.Bar(bar, _shownProgress, gold, 1f, rising ? target : -1f);
            if (rising)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f);
                HudStyle.Fill(new Rect(x + w * _shownProgress, y, w * (target - _shownProgress), h), new Color(1f, 0.95f, 0.75f, 0.45f + 0.35f * pulse));
            }

            // Labels: "LEVEL 3" over the left end, "120 / 300 XP" over the right end.
            var tag = HudStyle.Style(HudStyle.Label, 16f, TextAnchor.LowerLeft, false);
            var val = HudStyle.Style(HudStyle.Label, 16f, TextAnchor.LowerRight, false);
            HudStyle.Text(new Rect(x, y - 24f * S, w, 21f * S), lvl >= MaxLevel ? "MAX LEVEL" : "LEVEL " + lvl, tag, gold, 0.95f);
            string xp = lvl >= MaxLevel ? $"{Total} XP" : $"{Total} / {LevelXp[lvl]} XP";
            HudStyle.Text(new Rect(x, y - 24f * S, w, 21f * S), xp, val, HudStyle.Cream, 0.85f);
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Shadow(Rect r, string text, GUIStyle style, Color colour, float alpha = 1f)
        {
            var old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.75f * alpha);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, style);
            style.normal.textColor = colour;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }
    }
}
