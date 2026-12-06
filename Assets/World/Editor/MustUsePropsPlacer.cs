using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Puts the four organizer must-use props (Assets/MustUse) into the grey-box
    /// slots: bridge, loot box (crate), connector cable and military radio.
    /// Runs at the end of every world rebuild.
    /// </summary>
    public static class MustUsePropsPlacer
    {
        private const string Root = "Assets/MustUse";

        public static void PlaceAll()
        {
            var bridgeMat = Mat("M_MU_Bridge", Root + "/Bridge/Textures/Bridge_BaseColor.jpg", Root + "/Bridge/Textures/Bridge_Normal.jpg", null);
            var bucketMat = Mat("M_MU_Bucket", Root + "/Bridge/Textures/Bucket_BaseColor.jpg", Root + "/Bridge/Textures/Bucket_Normal.jpg", null);
            var crateMat = Mat("M_MU_Crate", Root + "/Crate/Textures/Crate_Albedo.png", Root + "/Crate/Textures/Crate_Normal.png", null);
            var cableMat = Mat("M_MU_PowerCable", Root + "/PowerCable/Textures/PowerCable_BaseColor.jpg", Root + "/PowerCable/Textures/PowerCable_Normal.jpg", null);
            var radioMat = WorldAssets.Get("M_MU_RadioOlive", new Color(0.24f, 0.27f, 0.18f), 0.25f, 0.3f);

            PlaceBridge(bridgeMat, bucketMat);
            PlaceCrates(crateMat);
            PlaceCable(cableMat);
            PlaceRadio(radioMat);
        }

        // Organizer bridge: an ~11 m segment, chained along the span.
        private static void PlaceBridge(Material bridgeMat, Material bucketMat)
        {
            var slot = GameObject.Find("Bridge_OrganizerAsset_PLACEHOLDER");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Bridge/Bridge.fbx");
            if (slot == null || prefab == null) return;

            var oldChain = slot.transform.Find("OrganizerBridge_Model");
            if (oldChain != null) Object.DestroyImmediate(oldChain.gameObject);
            var deck = slot.transform.Find("Deck");
            float len = deck != null ? deck.localScale.z : 55f;
            const float seg = 10.8f;
            int count = Mathf.CeilToInt(len / seg);
            var chain = new GameObject("OrganizerBridge_Model");
            chain.transform.SetParent(slot.transform, false);
            for (int i = 0; i < count; i++)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, chain.transform);
                inst.name = "BridgeSegment_" + i;
                inst.transform.localPosition = new Vector3(0f, 0.9f, -len * 0.5f + seg * (i + 0.5f));
                inst.transform.localRotation = Quaternion.identity;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    string m = r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : "";
                    if (m.Contains("earth") || m.Contains("water")) { r.gameObject.SetActive(false); continue; }
                    r.sharedMaterial = m.Contains("bucket") ? bucketMat : bridgeMat;
                }
            }
            // Keep the grey-box deck as the walkable collider, hide its look.
            foreach (var n in new[] { "Deck", "Rail_L", "Rail_R" })
            {
                var t = slot.transform.Find(n);
                if (t != null) t.GetComponent<MeshRenderer>().enabled = false;
            }
        }

        // Organizer loot box -> the crate model, scaled from 0.24 m to ~0.72 m.
        private static void PlaceCrates(Material crateMat)
        {
            var slots = GameObject.Find("OrganizerLootBoxes_CrowbarT2");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Crate/Crate.fbx");
            if (slots == null || prefab == null) return;
            // Snapshot the slots first: the crates are added under the same parent,
            // so iterating the live child list would never end.
            for (int i = slots.transform.childCount - 1; i >= 0; i--)
                if (slots.transform.GetChild(i).name.StartsWith("LootCrate")) Object.DestroyImmediate(slots.transform.GetChild(i).gameObject);
            var boxes = new System.Collections.Generic.List<Transform>();
            foreach (Transform child in slots.transform) boxes.Add(child);
            foreach (var box in boxes)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, box.parent);
                inst.name = box.name.Replace("OrganizerLootBox", "LootCrate");
                inst.transform.position = box.position - Vector3.up * 0.3f;
                inst.transform.rotation = box.rotation;
                inst.transform.localScale = Vector3.one * 3f;
                foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.sharedMaterial = crateMat;
                box.GetComponent<MeshRenderer>().enabled = false;   // stand-in stays as collider
            }
        }

        // Connector cable at the church-bunker solar generator.
        private static void PlaceCable(Material cableMat)
        {
            var slot = GameObject.Find("Interact_CableConnector");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/PowerCable/PowerCable.fbx");
            if (slot == null || prefab == null) return;
            var oldCable = slot.transform.Find("ConnectorCable_Model");
            if (oldCable != null) Object.DestroyImmediate(oldCable.gameObject);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, slot.transform);
            inst.name = "ConnectorCable_Model";
            inst.transform.localPosition = new Vector3(0f, -0.55f, 0f);
            inst.transform.localScale = Vector3.one * 1.5f;
            foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.sharedMaterial = cableMat;
        }

        // Military radio on the starting-bunker radio table.
        private static void PlaceRadio(Material radioMat)
        {
            var body = GameObject.Find("WarRadio_Body");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/WarRadio/SM_Radio.fbx");
            if (body == null || prefab == null) return;
            var oldRadio = body.transform.parent.Find("MilitaryRadio_Model");
            if (oldRadio != null) Object.DestroyImmediate(oldRadio.gameObject);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, body.transform.parent);
            inst.name = "MilitaryRadio_Model";
            inst.transform.localPosition = body.transform.localPosition - new Vector3(0f, body.transform.localScale.y * 0.5f, 0f);
            inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            inst.transform.localScale = Vector3.one * 1.6f;   // 0.35 m -> 0.56 m field radio
            foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.sharedMaterial = radioMat;
            body.GetComponent<MeshRenderer>().enabled = false;
        }

        private static Material Mat(string name, string albedo, string normal, string mask)
        {
            var mat = WorldAssets.Get(name, Color.white, 0.2f);
            var a = AssetDatabase.LoadAssetAtPath<Texture2D>(albedo);
            if (a != null) mat.SetTexture("_BaseMap", a);
            if (normal != null)
            {
                var imp = AssetImporter.GetAtPath(normal) as TextureImporter;
                // Normal-map import type is stored in the .meta (set once); never reimport here.
                _ = imp;
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>(normal);
                if (n != null) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); }
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
