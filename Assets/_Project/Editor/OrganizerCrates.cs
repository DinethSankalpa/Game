using UnityEngine;
using UnityEditor;

namespace Subject22.EditorTools
{
    // Adapted from world-cave-bunkers-props MustUsePropsPlacer for the agreed map.
    internal static class OrganizerCrates
    {
        const string Folder = "Assets/Provided assets/wooden-crate-low-poly-pbr/source/Crate/";
        internal static void Place(Transform slot)
        {
            if (slot.name != "BO_Act I Supply Box" && slot.name != "BO_Boards Cache (under bridge stairs)") return;
            if (slot.Find("Organizer crate")) return;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Crate.fbx");
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "textures/Crate_Albedo.png");
            var normalPath = Folder + "textures/Crate_Normal.png";
            var importer = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if (!model || !albedo || !importer) {
                Debug.LogWarning("Organizer crate assets unavailable. Keeping the blockout.");
                return;
            }
            if (importer.textureType != TextureImporterType.NormalMap) {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
            var mat = WorldAssets.Get("Organizer_Crate",Color.white,0.25f);
            mat.SetTexture("_BaseMap",albedo);
            mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            mat.EnableKeyword("_NORMALMAP");
            var shape = slot.Find("Shape");
            var pivot = new GameObject("Organizer crate").transform;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model,pivot);
            var parts = instance.GetComponentsInChildren<MeshRenderer>();
            if (parts.Length == 0) { Object.DestroyImmediate(pivot.gameObject); return; }
            var bounds = parts[0].bounds;
            foreach (var part in parts) {
                bounds.Encapsulate(part.bounds);
                part.sharedMaterial = mat;
            }
            instance.transform.position -= bounds.center;
            pivot.SetParent(slot,false);
            pivot.localPosition = shape.localPosition;
            var size = shape.localScale;
            pivot.localScale = new Vector3(size.x/bounds.size.x,size.y/bounds.size.y,size.z/bounds.size.z);
            shape.GetComponent<MeshRenderer>().enabled = false;
        }
    }
}
