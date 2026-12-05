using System;
using UnityEngine;

namespace Subject22.Items
{
    /// <summary>An item and how many, e.g. 20 Wire. Used by pickups, requirements and recipes.</summary>
    [Serializable]
    public struct ItemAmount
    {
        public ItemDefinition item;
        [Min(1)] public int amount;

        public ItemAmount(ItemDefinition item, int amount)
        {
            this.item = item;
            this.amount = amount;
        }

        public override string ToString() => item != null ? item.Describe(amount) : "(no item)";
    }
}
