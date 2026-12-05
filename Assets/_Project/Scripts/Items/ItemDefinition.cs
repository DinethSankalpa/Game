using UnityEngine;

namespace Subject22.Items
{
    public enum ItemCategory { Material, Food, Medical, KeyItem, Weapon, Ammo, Trinket }

    /// <summary>
    /// One kind of item (GDD 3.3 loot table): Wood, Wire, Battery, Crowbar, Rusty Sword...
    /// Create with Assets > Create > Subject 22 > Item. The game's items live in Assets/_Project/Data/Items.
    /// </summary>
    [CreateAssetMenu(menuName = "Subject 22/Item", fileName = "New Item")]
    public class ItemDefinition : ScriptableObject
    {
        [Tooltip("Stable lower_snake_case id for saves and code, e.g. scrap_metal.")]
        [SerializeField] string id = "";
        [SerializeField] string displayName = "";
        [SerializeField] ItemCategory category;
        [TextArea] [SerializeField] string description = "";
        [SerializeField] Sprite icon;

        [Header("Food and medical")]
        [Tooltip("Stamina restored when eaten (GDD 3.2: food restores stamina and health).")]
        [SerializeField] float staminaRestore;
        [Tooltip("Health restored when eaten or used. Applied once the health system exists.")]
        [SerializeField] float healthRestore;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public ItemCategory Category => category;
        public string Description => description;
        public Sprite Icon => icon;
        public float StaminaRestore => staminaRestore;
        public float HealthRestore => healthRestore;

        /// <summary>Key items, weapons and trinkets are unique: you hold one or none.</summary>
        public bool IsUnique => category == ItemCategory.KeyItem || category == ItemCategory.Weapon || category == ItemCategory.Trinket;
        public bool IsConsumable => category == ItemCategory.Food || category == ItemCategory.Medical;

        /// <summary>"5 Wood", "Crowbar".</summary>
        public string Describe(int amount) => IsUnique || amount == 1 ? DisplayName : $"{amount} {DisplayName}";
    }
}
