using System;
using System.Collections.Generic;
using Subject22.Items;
using Subject22.UI;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// The act/objective chain for the generated world (SampleScene), until the full story script (TODO S1/S2)
    /// replaces it. Each step has an objective line, an optional map target, and a "done" test built on what
    /// the game already tracks (story flags, inventory, where the player is). Finishing the last step of an act
    /// sets "act{N}_complete", which opens that act's ActGates (e.g. the cave after Act II) and wakes its creatures.
    ///
    /// The current objective shows at the top left (PlayerDebugHUD) and on the world map.
    /// Lives on the Player; PlayableBuilder (step 8) adds it. Story flags are saved by ActCheckpoint.
    /// </summary>
    public sealed class StoryFlow : MonoBehaviour
    {
        public sealed class Step
        {
            public int act;
            public string objective;
            public Func<Vector3?> target;
            public Func<bool> done;
            public string onDone;          // a line said when the step is finished
            public string setsFlag;        // set when finished (besides act{N}_complete on an act's last step)
        }

        readonly List<Step> _steps = new List<Step>();
        Inventory _bag;
        int _index;

        /// <summary>The current objective text ("" when the scripted part is over).</summary>
        public string Objective => _index < _steps.Count ? _steps[_index].objective : "";
        /// <summary>Where the current objective is, for the in-world marker (null: no place).</summary>
        public Vector3? Target => _index < _steps.Count ? SafeTarget(_steps[_index]) : null;
        static Vector3? SafeTarget(Step s) { try { return s.target?.Invoke(); } catch { return null; } }
        public int Act => _index < _steps.Count ? _steps[_index].act : 3;
        public static StoryFlow Current { get; private set; }

        void Awake()
        {
            Current = this;
            _bag = GetComponent<Inventory>();
            Build();
            SleepSpot.Slept += OnSlept;
        }

        void OnDestroy() { SleepSpot.Slept -= OnSlept; if (Current == this) Current = null; }

        void OnSlept(SleepSpot spot) => StoryState.Set($"act{Act}_slept");

        static Transform Find(string name)
        {
            var go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }

        Vector3? At(string name) { var t = Find(name); return t != null ? t.position : (Vector3?)null; }
        bool Near(string name, float radius)
        {
            var t = Find(name);
            if (t == null) return false;
            var d = t.position - transform.position; d.y = 0f;
            return d.sqrMagnitude < radius * radius;
        }
        bool HasItem(string itemName)
        {
            if (_bag == null) return false;
            foreach (var kv in _bag.Items) if (kv.Key.name == itemName && kv.Value > 0) return true;
            return false;
        }

        void Build()
        {
            var bunker = Find("Zone01_StartingBunker");
            // ---- Act I: the bunker and the reveal
            _steps.Add(new Step { act = 1, objective = "Try the radio", target = () => At("Prop_WarRadio"),
                done = () => StoryState.Has("act1_radio_tested") || (bunker != null && transform.position.y > bunker.position.y - 0.5f) });
            _steps.Add(new Step { act = 1, objective = "Open the hatch and climb out of the bunker", target = () => At("Marker_Hatch_Exit"),
                done = () => bunker != null && transform.position.y > bunker.position.y - 0.5f });
            _steps.Add(new Step { act = 1, objective = "Look out from the cliff edge", target = () => At("Zone_CliffEdge_ActI_Reveal"),
                done = () => Near("Zone_CliffEdge_ActI_Reveal", 18f), onDone = "There's nothing out there but cloud... I'm on an island." });
            _steps.Add(new Step { act = 1, objective = "Find batteries for the radio in the town (listen for the ticking clock)", target = () => At("Prop_WallClock_2Batteries"),
                done = () => HasItem("Battery") });
            _steps.Add(new Step { act = 1, objective = "Put the batteries in the radio", target = () => At("Prop_WarRadio"),
                done = () => Near("Prop_WarRadio", 2.5f), onDone = "...static... and something under it. A signal? I'm too tired to make it out." });
            _steps.Add(new Step { act = 1, objective = "Sleep in the bunker", target = () => At("FG_Prop_Bed_A"),
                done = () => StoryState.Has("act1_slept") });
            // ---- Act II: the camp in the woods
            _steps.Add(new Step { act = 2, objective = "Find the camp in the woods", target = () => At("Camp_ActII"),
                done = () => Near("Camp_ActII", 22f) });
            _steps.Add(new Step { act = 2, objective = "Defeat the white wolf", target = () => At("Creature_WhiteWolf"),
                done = () => StoryState.Has("act2_white_wolf_defeated") });
            _steps.Add(new Step { act = 2, objective = "Search the bag by the camp generator", target = () => At("Loot_Bag_5Scrap_15Wires"),
                done = () => HasItem("RustySword"), onDone = "A sword... rusty, but it'll do. And wire - enough to fix that antenna." });
            _steps.Add(new Step { act = 2, objective = "Repair the antenna above the bunker", target = () => At("Interact_AntennaJunction"),
                done = () => StoryState.Has("antennajunction_done") });
            _steps.Add(new Step { act = 2, objective = "Sleep in the bunker", target = () => At("FG_Prop_Bed_A"),
                done = () => StoryState.Has("act2_slept"), onDone = "Static again... but there's a voice in it now. The cave past the pond." });
            // ---- Act III: the cave
            _steps.Add(new Step { act = 3, objective = "Cross the radioactive pond to the cave", target = () => At("Marker_CaveMouth_Entrance"),
                done = () => Near("Marker_CaveMouth_Entrance", 7f) || Near("Marker_ChamberB_Junction", 8f) });
            _steps.Add(new Step { act = 3, objective = "Go deeper into the cave", target = () => At("Marker_ChamberB_Junction"),
                done = () => Near("Marker_ChamberB_Junction", 8f) });
            _steps.Add(new Step { act = 3, objective = "Get out of the cave", target = () => At("Marker_CaveMouth_Exit_BearAmbush"),
                done = () => Near("Marker_CaveMouth_Exit_BearAmbush", 6f) });
        }

        void Start()
        {
            // Skip steps already done (loaded checkpoint, or flags set some other way).
            Advance(silent: true);
            Publish();
        }

        void Update()
        {
            if (_index >= _steps.Count) return;
            if (Advance(silent: false)) Publish();
        }

        bool Advance(bool silent)
        {
            bool moved = false;
            while (_index < _steps.Count && SafeDone(_steps[_index]))
            {
                var s = _steps[_index];
                if (!string.IsNullOrEmpty(s.setsFlag)) StoryState.Set(s.setsFlag);
                bool lastOfAct = _index + 1 >= _steps.Count || _steps[_index + 1].act != s.act;
                if (lastOfAct)
                {
                    StoryState.Set($"act{s.act}_complete");
                    StoryState.Set($"act{s.act + 1}_started");
                }
                if (!silent && !string.IsNullOrEmpty(s.onDone)) ScreenUI.Say(s.onDone);
                _index++;
                moved = true;
                if (!silent && lastOfAct && _index < _steps.Count) ScreenUI.Hint($"Act {s.act} complete", 3f);
            }
            return moved;
        }

        static bool SafeDone(Step s)
        {
            try { return s.done != null && s.done(); }
            catch { return false; }
        }

        void Publish()
        {
            if (_index >= _steps.Count) return;
            var t = _steps[_index].target?.Invoke();
            if (t.HasValue) WorldMap.SetObjective(t.Value, _steps[_index].objective);
        }
    }
}
