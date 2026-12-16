using UnityEngine;

namespace Subject22.Items
{
    /// <summary>
    /// Every item definition, in Resources/ItemCatalog, so code can find an item by name in a build (items only
    /// referenced from code, like the connector cables, wouldn't be loaded otherwise). Filled by
    /// Subject 22 > Build Steps > 8 (and by hand from the Inspector).
    /// </summary>
    public sealed class ItemCatalog : ScriptableObject
    {
        [SerializeField] ItemDefinition[] items = new ItemDefinition[0];
        public ItemDefinition[] Items { get => items; set => items = value; }

        static ItemCatalog _loaded;

        public static ItemDefinition Find(string nameOrId)
        {
            if (_loaded == null) _loaded = Resources.Load<ItemCatalog>("ItemCatalog");
            if (_loaded != null)
                foreach (var d in _loaded.items)
                    if (d != null && (d.name == nameOrId || d.Id == nameOrId)) return d;
            foreach (var d in Resources.FindObjectsOfTypeAll<ItemDefinition>())
                if (d != null && (d.name == nameOrId || d.Id == nameOrId)) return d;
            return null;
        }
    }
}
