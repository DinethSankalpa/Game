using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Subject22.Items
{
    /// <summary>
    /// Items needed before something can be used, e.g. the Crowbar for the depot gate or
    /// 20 Wire + 5 Scrap Metal for the antenna. Optionally uses them up.
    /// </summary>
    [Serializable]
    public class ItemRequirement
    {
        [SerializeField] List<ItemAmount> items = new List<ItemAmount>();
        [Tooltip("Remove the items when used (materials for a repair). Off for tools like the Crowbar.")]
        [SerializeField] bool consume;
        [Tooltip("Optional text when the player is short, e.g. \"The gate won't budge\". Leave empty for \"Needs Crowbar\".")]
        [SerializeField] string missingPrompt = "";

        public bool IsEmpty => items == null || items.Count == 0;

        public bool IsMet(Inventory inventory)
        {
            if (IsEmpty || !Subject22.Story.ActGate.Enforced) return true;   // developer mode: no item needs
            return inventory != null && inventory.HasAll(items);
        }

        /// <summary>"Needs Crowbar" or "Needs 20 Wire (have 5), 5 Scrap Metal (have 0)".</summary>
        public string MissingText(Inventory inventory)
        {
            if (!string.IsNullOrEmpty(missingPrompt)) return missingPrompt;
            var sb = new StringBuilder("Needs ");
            bool first = true;
            foreach (var need in items)
            {
                if (need.item == null) continue;
                int have = inventory != null ? inventory.Count(need.item) : 0;
                if (have >= need.amount) continue;
                if (!first) sb.Append(", ");
                first = false;
                sb.Append(need.item.Describe(need.amount));
                if (!need.item.IsUnique) sb.Append($" (have {have})");
            }
            return sb.ToString();
        }

        /// <summary>Removes the items if this requirement consumes them. Call after a successful use.</summary>
        public void ConsumeFrom(Inventory inventory)
        {
            if (consume && !IsEmpty && inventory != null && inventory.HasAll(items)) inventory.RemoveAll(items);
        }
    }
}
