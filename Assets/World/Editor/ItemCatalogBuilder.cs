using System.Linq;
using Subject22.Items;
using UnityEditor;

namespace Subject22.World
{
    /// <summary>Fills Resources/ItemCatalog with every item in Assets/_Project/Data/Items (step 8).</summary>
    public static class ItemCatalogBuilder
    {
        const string Path = "Assets/_Project/Resources/ItemCatalog.asset";

        [MenuItem("Subject 22/Refresh Item Catalog", priority = 202)]
        public static void Refresh()
        {
            var cat = AssetDatabase.LoadAssetAtPath<ItemCatalog>(Path);
            if (cat == null)
            {
                cat = UnityEngine.ScriptableObject.CreateInstance<ItemCatalog>();
                AssetDatabase.CreateAsset(cat, Path);
            }
            cat.Items = AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/_Project/Data/Items" })
                .Select(g => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(d => d != null).OrderBy(d => d.name).ToArray();
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
        }
    }
}
