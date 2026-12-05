using System;
using System.Collections.Generic;
using Subject22.Player;
using UnityEngine;

namespace Subject22.Items
{
    /// <summary>
    /// The player's items: counts for materials and food, and held/not held for key items, weapons
    /// and trinkets. Lives on the Player.
    /// </summary>
    public class Inventory : MonoBehaviour
    {
        [Tooltip("Items the player starts with. GDD: the Rusty Knife at game start.")]
        [SerializeField] List<ItemAmount> startingItems = new List<ItemAmount>();

        readonly Dictionary<ItemDefinition, int> _counts = new Dictionary<ItemDefinition, int>();
        PlayerStamina _stamina;

        /// <summary>Raised on every change: (item, new count, change). The change is negative when items are used.</summary>
        public event Action<ItemDefinition, int, int> Changed;
        /// <summary>Raised after food or medicine is used, so health can react once it exists.</summary>
        public event Action<ItemDefinition> Consumed;

        /// <summary>Every item held, with its count.</summary>
        public IReadOnlyDictionary<ItemDefinition, int> Items => _counts;

        void Awake()
        {
            _stamina = GetComponent<PlayerStamina>();
            foreach (var start in startingItems)
                if (start.item != null) AddSilently(start.item, start.amount);
        }

        public int Count(ItemDefinition item) => item != null && _counts.TryGetValue(item, out int n) ? n : 0;

        public bool Has(ItemDefinition item, int amount = 1) => Count(item) >= amount;

        public bool HasAll(IEnumerable<ItemAmount> items)
        {
            foreach (var need in items)
                if (need.item != null && !Has(need.item, need.amount)) return false;
            return true;
        }

        /// <summary>Adds items and returns how many were actually added (unique items cap at one).</summary>
        public int Add(ItemDefinition item, int amount = 1)
        {
            int added = AddSilently(item, amount);
            if (added > 0) Changed?.Invoke(item, Count(item), added);
            return added;
        }

        /// <summary>Removes items if there are enough. Returns false and removes nothing otherwise.</summary>
        public bool Remove(ItemDefinition item, int amount = 1)
        {
            if (item == null || amount <= 0 || !Has(item, amount)) return false;
            int left = Count(item) - amount;
            if (left == 0) _counts.Remove(item); else _counts[item] = left;
            Changed?.Invoke(item, left, -amount);
            return true;
        }

        /// <summary>Removes every listed item, or nothing if any are short (e.g. a crafting recipe).</summary>
        public bool RemoveAll(IReadOnlyList<ItemAmount> items)
        {
            if (!HasAll(items)) return false;
            foreach (var need in items)
                if (need.item != null) Remove(need.item, need.amount);
            return true;
        }

        /// <summary>Eat food or use medicine from the inventory.</summary>
        public bool TryConsume(ItemDefinition item)
        {
            if (item == null || !item.IsConsumable || !Remove(item)) return false;
            ApplyConsumable(item);
            return true;
        }

        /// <summary>Apply a consumable's effect without it being in the inventory (eating food found in the world).</summary>
        public void ApplyConsumable(ItemDefinition item)
        {
            if (item == null) return;
            if (_stamina != null && item.StaminaRestore > 0f) _stamina.Restore(item.StaminaRestore);
            Consumed?.Invoke(item);
        }

        int AddSilently(ItemDefinition item, int amount)
        {
            if (item == null || amount <= 0) return 0;
            int current = Count(item);
            int target = item.IsUnique ? 1 : current + amount;
            if (target <= current) return 0;
            _counts[item] = target;
            return target - current;
        }
    }
}
