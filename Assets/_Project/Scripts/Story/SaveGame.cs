using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Subject22.Items;
using Subject22.Player;
using Subject22.Progress;
using Subject22.World;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// The save file behind Continue: one slot, a JSON file in Application.persistentDataPath (in a build that is
    /// %USERPROFILE%/AppData/LocalLow/&lt;company&gt;/&lt;product&gt;/save_2042.json).
    /// It holds the story flags (objectives, acts, kills, tutorial cards seen), the bag, which pickups are gone,
    /// level, health and XP (the same as the Act I ActCheckpoint, which it uses instead when the old Act I bunker
    /// scenes are in the scene), plus where the player stood, which way they faced, the time of day and whether
    /// they were inside the bunker. The position is the last safe spot: on the ground, not swimming, climbing or in the boat.
    /// Autosaves a few seconds after each new story flag (objectives, acts, sleeping, kills), every 3 minutes,
    /// and when the player quits. Lives on the player (added by StartMenu when a game starts).
    /// </summary>
    public sealed class SaveGame : MonoBehaviour
    {
        public const int Version = 1;
        const float Interval = 180f, AfterFlag = 3f;

        [Serializable]
        class Data
        {
            public int version;
            public string savedAt;      // local time, for the Continue line
            public string objective;    // the current objective text, for the Continue line
            public int act;
            public string checkpoint;   // ActCheckpoint.Capture(), when the Act I journey is in the scene
            public string[] flags, items, taken;
            public int[] counts;
            public int level, xp;
            public float health;
            public bool hasPos;
            public Vector3 pos;
            public float yaw, hour;
            public bool inside;
        }

        /// <summary>What the start menu shows under Continue.</summary>
        public struct Summary { public string objective, savedAt; public int act; }

        public static string FilePath => Path.Combine(Application.persistentDataPath, "save_2042.json");
        public static bool Exists => File.Exists(FilePath);
        /// <summary>Set for a moment after each save, for the corner indicator.</summary>
        public static float LastSavedAt { get; private set; } = -100f;
        public static SaveGame Instance { get; private set; }
        /// <summary>True while a save is being put back (the story flags it sets again aren't news).</summary>
        public static bool Restoring { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlayMode() { Instance = null; LastSavedAt = -100f; Restoring = false; }

        FirstPersonController _fpc;
        PlayerTraversal _trav;
        Survivor _survivor;
        bool _hasSafe;
        Vector3 _safePos;
        float _safeYaw, _nextSave, _flagSaveAt = -1f, _nextSafeCheck;

        void Awake()
        {
            Instance = this;
            _fpc = GetComponent<FirstPersonController>();
            _trav = GetComponent<PlayerTraversal>();
            _survivor = GetComponent<Survivor>();
            _nextSave = Time.time + Interval;
            StoryState.FlagSet += OnFlag;
        }

        void OnDestroy()
        {
            StoryState.FlagSet -= OnFlag;
            if (Instance == this) Instance = null;
        }

        void OnFlag(string flag)
        {
            if (Restoring || flag.StartsWith("tut_")) return;   // a tutorial card seen isn't progress worth a save
            _flagSaveAt = Time.time + AfterFlag;
        }

        void Update()
        {
            if (Time.time >= _nextSafeCheck)
            {
                _nextSafeCheck = Time.time + 0.5f;
                if (IsSafe()) { _hasSafe = true; _safePos = transform.position; _safeYaw = transform.eulerAngles.y; }
            }
            bool due = Time.time >= _nextSave || (_flagSaveAt > 0f && Time.time >= _flagSaveAt);
            if (due && CanSave()) Save();
        }

        void OnApplicationQuit() { if (CanSave()) Save(); }

        bool IsSafe()
        {
            if (_fpc == null || !_fpc.InputEnabled) return false;
            // CharacterController.isGrounded flickers while standing still: solid ground just below counts too.
            if (!_fpc.IsGrounded)
            {
                var cc = GetComponent<CharacterController>();
                float reach = cc != null ? cc.height * 0.5f + 0.35f : 1.3f;
                var from = cc != null ? transform.TransformPoint(cc.center) : transform.position;
                if (!Physics.Raycast(from, Vector3.down, reach, ~0, QueryTriggerInteraction.Ignore)) return false;
            }
            if (_trav != null && _trav.IsBusy) return false;
            if (_survivor != null && (_survivor.Dead || _survivor.Recovering)) return false;
            var boat = FindFirstObjectByType<Boat>();
            return boat == null || !boat.Aboard;
        }

        bool CanSave() => _survivor == null || (!_survivor.Dead && !_survivor.Recovering);

        /// <summary>Writes the save file now. Returns false if there is nothing to save yet.</summary>
        public bool Save()
        {
            _nextSave = Time.time + Interval;
            _flagSaveAt = -1f;
            var cp = GetComponent<ActCheckpoint>();
            var obj = Objectives.Current;
            var d = new Data
            {
                version = Version,
                savedAt = DateTime.Now.ToString("d MMM, HH:mm"),
                objective = obj.HasValue ? obj.Value.text : "",
                act = obj.HasValue ? obj.Value.act : 1,
                checkpoint = cp != null ? cp.Capture() : null,
                hasPos = _hasSafe, pos = _safePos, yaw = _safeYaw,
                hour = DayNightCycle.Instance != null ? DayNightCycle.Instance.Hour : -1f,
                inside = GetComponent<ActJourney>() is ActJourney j && j.Inside,
            };
            if (cp == null) CaptureState(d);
            try
            {
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(d));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("SaveGame: could not write " + FilePath + ": " + e.Message);
                return false;
            }
            LastSavedAt = Time.unscaledTime;
            return true;
        }

        /// <summary>Loads the save file into the running game. Returns false if it is missing or doesn't fit.</summary>
        public bool Load()
        {
            var d = Read();
            if (d == null) return false;
            Restoring = true;
            try { return Apply(d); }
            finally { Restoring = false; }
        }

        bool Apply(Data d)
        {
            var cp = GetComponent<ActCheckpoint>();
            if (!string.IsNullOrEmpty(d.checkpoint))
            {
                if (cp == null || !cp.Restore(d.checkpoint)) return false;   // Restore puts the player at the bunk
            }
            else if (!RestoreState(d)) return false;
            if (d.hasPos && _fpc != null) _fpc.Teleport(d.pos, d.yaw);
            if (GetComponent<ActJourney>() is ActJourney j) j.Inside = d.inside;
            if (d.hour >= 0f && DayNightCycle.Instance != null) DayNightCycle.Instance.SkipTo(d.hour);
            foreach (var c in FindObjectsByType<Combat.Creature>(FindObjectsSortMode.None)) c.RestoreFromSave();
            _hasSafe = d.hasPos; _safePos = d.pos; _safeYaw = d.yaw;
            _nextSave = Time.time + Interval;
            return true;
        }

        // "SAVING" with a turning ring, bottom right, for a moment after each save.
        void OnGUI()
        {
            float t = Time.unscaledTime - LastSavedAt;
            if (t > 2f || UI.StartMenu.Active) return;
            float a = Mathf.Clamp01(t / 0.2f) * Mathf.Clamp01((2f - t) / 0.5f);
            float S = UI.HudStyle.S, x = Screen.width - 60f * S, y = Screen.height - 60f * S, r = 14f * S;
            var old = GUI.matrix;
            GUIUtility.RotateAroundPivot(Time.unscaledTime * 360f, new Vector2(x, y));
            UI.HudStyle.Draw(new Rect(x - r, y - r, r * 2f, r * 2f), UI.HudStyle.Ring(0.16f), new Color(1f, 1f, 1f, 0.3f * a));
            UI.HudStyle.Fill(new Rect(x - 1.5f * S, y - r, 3f * S, r * 0.6f), new Color(UI.HudStyle.Gold.r, UI.HudStyle.Gold.g, UI.HudStyle.Gold.b, a));
            GUI.matrix = old;
            var st = UI.HudStyle.Style(UI.HudStyle.Label, 20f, TextAnchor.MiddleRight, false);
            UI.HudStyle.Text(new Rect(x - 240f * S, y - 14f * S, 210f * S, 28f * S), "SAVING", st, UI.HudStyle.Cream, a);
        }

        static Data Read()
        {
            try
            {
                if (!Exists) return null;
                var d = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath));
                return d != null && d.version == Version && (!string.IsNullOrEmpty(d.checkpoint) || d.flags != null) ? d : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("SaveGame: could not read " + FilePath + ": " + e.Message);
                return null;
            }
        }

        // ---------------------------------------------------------------- state (without the Act I checkpoint)

        static string PathOf(Transform t) => t.parent ? PathOf(t.parent) + "/" + t.name + "#" + t.GetSiblingIndex() : t.name;

        static Dictionary<string, Pickup> Pickups() =>
            FindObjectsByType<Pickup>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .GroupBy(p => PathOf(p.transform)).ToDictionary(g => g.Key, g => g.First());

        void CaptureState(Data d)
        {
            var bag = GetComponent<Inventory>();
            var items = bag != null ? bag.Items.Where(i => i.Key != null).ToArray() : new KeyValuePair<ItemDefinition, int>[0];
            d.flags = StoryState.All.ToArray();
            d.items = items.Select(i => i.Key.Id).ToArray();
            d.counts = items.Select(i => i.Value).ToArray();
            d.taken = Pickups().Where(p => p.Value.Taken).Select(p => p.Key).ToArray();
            d.level = _survivor != null ? _survivor.Level : 1;
            d.health = _survivor != null ? _survivor.Health : 100f;
            d.xp = Experience.Instance != null ? Experience.Instance.Total : 0;
        }

        bool RestoreState(Data d)
        {
            if (d.flags == null || d.items == null || d.counts == null || d.items.Length != d.counts.Length) return false;
            var bag = GetComponent<Inventory>();
            // Every item definition the game has loaded (the scene's pickups, loot, recipes and the bag reference them).
            var catalog = new Dictionary<string, ItemDefinition>();
            foreach (var def in Resources.FindObjectsOfTypeAll<ItemDefinition>())
                if (def != null && !string.IsNullOrEmpty(def.Id) && !catalog.ContainsKey(def.Id)) catalog[def.Id] = def;
            var pickups = Pickups();
            var taken = new HashSet<string>(d.taken ?? new string[0]);

            // Setting the saved flags and items again mustn't give XP for them a second time.
            Experience.Muted = true;
            PickupFeedUI.Muted = true;
            try
            {
                foreach (var flag in StoryState.All.ToArray()) StoryState.Clear(flag);
                foreach (var flag in d.flags) StoryState.Set(flag);
                if (bag != null)
                {
                    foreach (var item in bag.Items.ToArray()) bag.Remove(item.Key, item.Value);
                    for (int i = 0; i < d.items.Length; i++)
                        if (catalog.TryGetValue(d.items[i], out var def)) bag.Add(def, d.counts[i]);
                        else Debug.LogWarning("SaveGame: unknown item " + d.items[i] + " left out");
                }
                foreach (var p in pickups) p.Value.RestoreTaken(taken.Contains(p.Key));
                foreach (var trigger in FindObjectsByType<StoryTrigger>(FindObjectsSortMode.None)) trigger.RestoreFlag();
            }
            finally { Experience.Muted = false; PickupFeedUI.Muted = false; }
            if (Experience.Instance != null) Experience.Instance.Restore(d.xp);
            if (_survivor != null && d.level >= 1) _survivor.SetLevel(d.level, d.health > 0f ? d.health : float.PositiveInfinity);
            return true;
        }

        public static Summary? Peek()
        {
            var d = Read();
            if (d == null) return null;
            return new Summary { objective = d.objective, savedAt = d.savedAt, act = d.act };
        }

        public static void Delete()
        {
            try { if (Exists) File.Delete(FilePath); }
            catch (Exception e) { Debug.LogWarning("SaveGame: could not delete the save: " + e.Message); }
        }
    }
}
