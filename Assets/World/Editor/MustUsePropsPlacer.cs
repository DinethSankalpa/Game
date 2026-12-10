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
            MustUseLook.AddCrateMask(crateMat, Root + "/Crate/Textures");

            PlaceBridge(bridgeMat, bucketMat);
            PlaceCrates(crateMat);
            PlaceCable(cableMat);
            PlaceRadio();
        }

        /// <summary>Replaces each of inst's imported material slots with pick(slot name).</summary>
        private static void Skin(GameObject inst, System.Func<string, Material> pick)
        {
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = pick(mats[i] != null ? mats[i].name : "");
                r.sharedMaterials = mats;
            }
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
            // Line the model's planks up with the walkable deck's top (slot y 0). The fixed 0.9 m lift left them about
            // a metre above where the player walks, so walking the bridge looked like wading through it.
            if (chain.transform.childCount > 0)
            {
                float planks = PlankHeight(chain.transform.GetChild(0).gameObject, slot.transform);
                if (!float.IsNaN(planks))
                    foreach (Transform s in chain.transform) s.localPosition += Vector3.up * -planks;
            }

            // Keep the grey-box deck as the walkable collider, hide its look.
            foreach (var n in new[] { "Deck", "Rail_L", "Rail_R" })
            {
                var t = slot.transform.Find(n);
                if (t != null) t.GetComponent<MeshRenderer>().enabled = false;
            }
        }

        /// <summary>
        /// Height of a bridge segment's walkable planks in the bridge's own frame (median of rays down its middle,
        /// against the model's meshes only). NaN if no plank was found.
        /// </summary>
        public static float PlankHeight(GameObject segment, Transform frame)
        {
            var temp = new System.Collections.Generic.List<MeshCollider>();
            foreach (var mf in segment.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                temp.Add(mc);
            }
            Physics.SyncTransforms();
            var heights = new System.Collections.Generic.List<float>();
            try
            {
                var local = frame.InverseTransformPoint(segment.transform.position);
                for (int i = -8; i <= 8; i++)
                    foreach (float x in new[] { -0.6f, 0f, 0.6f })
                    {
                        var origin = frame.TransformPoint(new Vector3(x, local.y + 8f, local.z + i * 0.6f));
                        var ray = new Ray(origin, -frame.up);
                        float best = float.MaxValue; Vector3 point = Vector3.zero;
                        foreach (var c in temp)
                            if (c.Raycast(ray, out var hit, 30f) && hit.distance < best) { best = hit.distance; point = hit.point; }
                        if (best < float.MaxValue) heights.Add(frame.InverseTransformPoint(point).y);
                    }
            }
            finally { foreach (var c in temp) Object.DestroyImmediate(c); }
            if (heights.Count == 0) return float.NaN;
            heights.Sort();
            return heights[heights.Count / 2];
        }

        // Sizes for the organizer models. They import at file scale 0.01 (B1, B2), so a fixed multiplier
        // left them a few cm across: each one is now scaled from its measured bounds.
        public const float CrateLength = 0.9f;        // the stand-in loot box is 0.9 x 0.6 x 0.6 m
        public const float RadioWidth = 0.45f;        // field radio, widest side across the table
        public const float HeadphonesSize = 0.2f;
        public const float BatterySize = 0.24f;

        /// <summary>
        /// Scales inst uniformly so its largest side (or largest horizontal side) is size metres, then
        /// puts the middle of its base at foot. Measured with the instance unrotated, then turned to rotation.
        /// </summary>
        public static void FitTo(GameObject inst, float size, bool horizontalOnly, Vector3 foot, Quaternion rotation)
        {
            var t = inst.transform;
            t.rotation = Quaternion.identity;
            t.localScale = Vector3.one;
            var b = PrefabDressing.Bounds(inst);
            float measured = horizontalOnly ? Mathf.Max(b.size.x, b.size.z) : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (measured < 1e-5f) { Debug.LogWarning($"MustUsePropsPlacer: {inst.name} has no visible size"); return; }
            float s = size / measured;
            t.localScale = Vector3.one * s;
            t.rotation = rotation;
            b = PrefabDressing.Bounds(inst);
            t.position += foot - new Vector3(b.center.x, b.min.y, b.center.z);
        }

        // Organizer loot box -> the crate model, the size of the 0.9 m stand-in box.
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
                // A crate moved by hand (Hand_Placed/LootCrate_XX) stays; its box already sits under it.
                if (HandPlaced.Has(box.name.Replace("OrganizerLootBox", "LootCrate")))
                {
                    box.GetComponent<MeshRenderer>().enabled = false;
                    continue;
                }
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, box.parent);
                inst.name = box.name.Replace("OrganizerLootBox", "LootCrate");
                inst.transform.position = box.position;
                foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.sharedMaterial = crateMat;
                // The stand-in is a unit cube scaled to its size, so its base is half its height below its middle.
                var foot = box.TransformPoint(new Vector3(0f, -0.5f, 0f));
                FitTo(inst, CrateLength, false, foot, box.rotation);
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
        private static void PlaceRadio()
        {
            var body = GameObject.Find("WarRadio_Body");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/WarRadio/SM_Radio.fbx");
            if (body == null || prefab == null) return;
            var table = body.transform.parent;   // Prop_WarRadio
            foreach (var n in new[] { "MilitaryRadio_Model", "RadioHeadphones_Model", "RadioBattery_Model" })
            {
                var old = table.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            var top = table.Find("Radio_Table");
            float topY = (top != null ? top : body.transform).TransformPoint(new Vector3(0f, top != null ? 0.5f : -0.5f, 0f)).y;
            var facing = table.rotation * Quaternion.Euler(0f, 180f, 0f);
            Vector3 OnTable(float x, float z) { var p = table.TransformPoint(new Vector3(x, 0f, z)); p.y = topY; return p; }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, table);
            inst.name = "MilitaryRadio_Model";
            // The model has two slots: Corpus_high (the case) and Radio_2 (front panel and fittings).
            Material radioCase = MustUseLook.RadioCase(), radioPanel = MustUseLook.RadioPanel();
            Skin(inst, slot => slot.StartsWith("Corpus") ? radioCase : radioPanel);
            FitTo(inst, RadioWidth, true, OnTable(body.transform.localPosition.x, body.transform.localPosition.z), facing);

            // The grey-box radio stays as the collider the player uses; hide all of its look.
            foreach (Transform c in table)
                if (c.name.StartsWith("WarRadio_") && c.GetComponent<Renderer>() is Renderer gr) gr.enabled = false;

            // Headphones and the spare battery beside it on the table.
            var phones = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/WarRadio/SM_Headphones.fbx");
            if (phones != null)
            {
                var h = (GameObject)PrefabUtility.InstantiatePrefab(phones, table);
                h.name = "RadioHeadphones_Model";
                var rubber = MustUseLook.Headphones();
                Skin(h, _ => rubber);
                FitTo(h, HeadphonesSize, false, OnTable(0.3f, 0.12f), table.rotation * Quaternion.Euler(0f, 200f, 0f));
            }
            var battery = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/WarRadio/SM_RadioBattery.fbx");
            if (battery != null)
            {
                var bt = (GameObject)PrefabUtility.InstantiatePrefab(battery, table);
                bt.name = "RadioBattery_Model";
                var batteryMat = MustUseLook.Battery();
                Skin(bt, _ => batteryMat);
                FitTo(bt, BatterySize, false, OnTable(0.62f, -0.12f), table.rotation * Quaternion.Euler(0f, 165f, 0f));
            }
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
