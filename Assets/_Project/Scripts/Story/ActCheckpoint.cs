using System;
using System.Collections.Generic;
using System.Linq;
using Subject22.Interaction;
using Subject22.Items;
using Subject22.Player;
using Subject22.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Subject22.Story
{
    // Checkpoints resume at the bunk so saved positions cannot strand the player.
    public sealed class ActCheckpoint : MonoBehaviour
    {
        const string Key = "Subject22.ActI.v1";
        [Serializable] class Data
        {
            public string[] flags, items, taken;
            public int[] counts;
            public int level;
            public float health;
            public int xp;
        }

        Inventory bag;
        Survivor survivor;
        ActJourney journey;
        GameObject hound;
        Interactable radio;
        Dictionary<string, ItemDefinition> catalog;
        Dictionary<string, Pickup> pickups;

        static string PathOf(Transform node) =>
            node.parent ? PathOf(node.parent) + "/" + node.name + "#" + node.GetSiblingIndex() : node.name;

        public void Init(ActJourney act, GameObject dog, Interactable receiver)
        {
            journey = act;
            hound = dog;
            radio = receiver;
            bag = GetComponent<Inventory>();
            survivor = GetComponent<Survivor>();
            pickups = FindObjectsByType<Pickup>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .ToDictionary(p => PathOf(p.transform));
            catalog = pickups.Values.SelectMany(p => p.Items).Select(i => i.item)
                .Concat(bag.Items.Keys).Where(i => i).Distinct().ToDictionary(i => i.Id);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || survivor.Recovering || !GetComponent<FirstPersonController>().InputEnabled) return;
            if (kb.f5Key.wasPressedThisFrame)
            {
                PlayerPrefs.SetString(Key, Capture());
                PlayerPrefs.Save();
                ScreenUI.Hint("Checkpoint saved. F9 resumes at your bunk.");
            }
            else if (kb.f9Key.wasPressedThisFrame)
                ScreenUI.Hint(Restore(PlayerPrefs.GetString(Key)) ? "Checkpoint restored." : "No compatible checkpoint.");
        }

        public string Capture()
        {
            var items = bag.Items.ToArray();
            return JsonUtility.ToJson(new Data {
                flags = StoryState.All.ToArray(),
                items = items.Select(i => i.Key.Id).ToArray(),
                counts = items.Select(i => i.Value).ToArray(),
                taken = pickups.Where(p => p.Value.Taken).Select(p => p.Key).ToArray(),
                level = survivor.Level, health = survivor.Health,
                xp = Progress.Experience.Instance != null ? Progress.Experience.Instance.Total : 0
            });
        }

        public bool Restore(string json)
        {
            Data data;
            try { data = JsonUtility.FromJson<Data>(json); }
            catch (ArgumentException) { return false; }
            if (data == null || data.flags == null || data.items == null || data.counts == null ||
                data.taken == null || data.items.Length != data.counts.Length ||
                data.items.Any(id => string.IsNullOrEmpty(id) || !catalog.ContainsKey(id)) ||
                data.taken.Any(id => string.IsNullOrEmpty(id) || !pickups.ContainsKey(id)) ||
                data.level < 1 || data.level > Progress.Experience.MaxLevel || !(data.health > 0)) return false;

            // Setting the saved flags and items again mustn't give XP for them a second time.
            Progress.Experience.Muted = true;
            bool wasMuted = PickupFeedUI.Muted;
            PickupFeedUI.Muted = true;
            try { RestoreState(data); }
            finally { Progress.Experience.Muted = false; PickupFeedUI.Muted = wasMuted; }
            if (Progress.Experience.Instance != null) Progress.Experience.Instance.Restore(data.xp);
            survivor.SetLevel(data.level, data.health);
            var bed = survivor.Respawn;
            GetComponent<FirstPersonController>().Teleport(bed.position, bed.eulerAngles.y);
            journey.Inside = true;
            return true;
        }

        void RestoreState(Data data)
        {
            foreach (var flag in StoryState.All.ToArray()) StoryState.Clear(flag);
            foreach (var flag in data.flags) StoryState.Set(flag);
            foreach (var item in bag.Items.ToArray()) bag.Remove(item.Key, item.Value);
            for (int i = 0; i < data.items.Length; i++) bag.Add(catalog[data.items[i]], data.counts[i]);
            foreach (var entry in pickups) entry.Value.RestoreTaken(data.taken.Contains(entry.Key));
            foreach (var trigger in FindObjectsByType<StoryTrigger>(FindObjectsSortMode.None)) trigger.RestoreFlag();
            radio.enabled = true;   // the war radio stays usable through the acts (Story/WarRadio)
            hound.SetActive(!StoryState.Has("act1_hound_safe"));
            GetComponent<PlayerDebugHUD>().ShowVitals = StoryState.Has(Act1Bunker.FlagAteFood);
        }
    }
}
