using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Subject22.World
{
    /// <summary>
    /// Swaps grey-box landmarks for real buildings and props from the asset packs
    /// (Flooded Grounds for now). If a pack is missing, the grey-box stays, so
    /// the world still builds on a machine without it.
    ///
    /// Flooded Grounds ships its buildings pre-assembled in a demo scene; those
    /// are saved once as our own prefabs under Assets/World/Prefabs/FloodedGrounds
    /// (menu: Subject 22 > Build Steps > 0 - Extract asset-pack buildings).
    /// </summary>
    public static class PrefabDressing
    {
        public const string FgRoot = "Assets/Flooded_Grounds";
        public const string FgScene = FgRoot + "/Scenes/PreAsembeld_Buildings.unity";
        public const string OutFolder = "Assets/World/Prefabs/FloodedGrounds";

        // Pre-assembled buildings worth keeping (sizes are real-world metres).
        private static readonly string[] Assembled = {
            "Pref_Church1_A", "Pref_BrickHouse_A", "Pref_BrickHouse_B", "Pref_BrickHouse_C",
            "Pref_IndBuilding1_A", "Pref_IndBuilding1_B", "Pref_IndBuilding2_A", "Pref_IndBuilding2_B",
            "Pref_Cabin1_A", "Pref_Cabin1_B", "Pref_Cabin2_A", "Pref_Cabin2_B", "LightHouse_A", "GuardHouse_A",
        };

        public static string Prefab(string name) => $"{OutFolder}/{name}.prefab";
        public static string FgProp(string name) => $"{FgRoot}/Prefabs/Props/{name}.prefab";
        public static bool PackPresent => AssetDatabase.IsValidFolder(FgRoot);

        [MenuItem("Subject 22/Build Steps/0 - Extract asset-pack buildings (once)", false, 0)]
        public static void ExtractFromMenu()
        {
            int n = ExtractAssembled();
            EditorUtility.DisplayDialog("Subject 22", n > 0 ? $"Saved {n} building prefabs to {OutFolder}." : "Flooded Grounds not found - import it first (see REQUIREMENTS.txt).", "OK");
        }

        /// <summary>Saves the pre-assembled demo buildings as prefabs. Returns how many.</summary>
        public static int ExtractAssembled()
        {
            if (!PackPresent || AssetDatabase.LoadAssetAtPath<SceneAsset>(FgScene) == null) return 0;
            WorldAssets.EnsureFolder(OutFolder);
            var active = SceneManager.GetActiveScene();
            var sc = EditorSceneManager.OpenScene(FgScene, OpenSceneMode.Additive);
            int count = 0;
            try
            {
                foreach (var root in sc.GetRootGameObjects())
                {
                    if (System.Array.IndexOf(Assembled, root.name) < 0) continue;
                    var copy = Object.Instantiate(root);
                    copy.name = root.name;
                    SceneManager.MoveGameObjectToScene(copy, active);
                    copy.transform.position = Vector3.zero;
                    PrefabUtility.SaveAsPrefabAsset(copy, Prefab(root.name));
                    Object.DestroyImmediate(copy);
                    count++;
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(sc, true);
            }
            AssetDatabase.SaveAssets();
            return count;
        }

        /// <summary>
        /// Puts the prefab on the slot: centred on the slot in XZ, base sunk
        /// `sink` m into the lowest ground under its footprint, long side along
        /// `alongYaw`. Hides the slot's grey-box meshes (markers stay). Returns
        /// the instance or null if the prefab is missing.
        /// </summary>
        public static GameObject Dress(Transform slot, string prefabPath, float alongYaw, Terrain ground, float sink = 0.15f, System.Func<string, bool> hide = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null || slot == null) return null;

            // Re-runnable: replace whatever this slot was dressed with last time.
            for (int i = slot.childCount - 1; i >= 0; i--)
                if (slot.GetChild(i).name.StartsWith("Model_")) Object.DestroyImmediate(slot.GetChild(i).gameObject);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = "Model_" + prefab.name;
            inst.transform.SetParent(slot, true);
            inst.transform.rotation = Quaternion.identity;
            inst.transform.position = Vector3.zero;

            var b = Bounds(inst);
            // Long side along the requested yaw.
            float yaw = alongYaw + (b.size.z > b.size.x ? 90f : 0f);
            inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            b = Bounds(inst);

            Vector3 target = slot.position;
            float baseY = target.y;
            float centreY = target.y;
            if (ground != null) centreY = ground.SampleHeight(new Vector3(target.x, 0f, target.z)) + ground.transform.position.y;
            if (ground != null)
            {
                baseY = float.MaxValue;
                foreach (var dx in new[] { -0.45f, 0f, 0.45f })
                    foreach (var dz in new[] { -0.45f, 0f, 0.45f })
                    {
                        var p = new Vector3(target.x + b.size.x * dx, 0f, target.z + b.size.z * dz);
                        baseY = Mathf.Min(baseY, ground.SampleHeight(p) + ground.transform.position.y);
                    }
            }
            // Lowest ground under the footprint, but never more than 0.8 m below the centre: a
            // building whose corner overhangs a slope or cliff edge must not sink into the ground.
            baseY = Mathf.Max(baseY, centreY - 0.8f);
            inst.transform.position += new Vector3(target.x - b.center.x, baseY - sink - b.min.y, target.z - b.center.z);

            HideGreybox(slot, inst.transform, hide);
            return inst;
        }

        /// <summary>Drops a single prop (no grey-box involved) on the ground.</summary>
        public static GameObject Place(Transform parent, string prefabPath, Vector3 worldXZ, float yaw, Terrain ground, float scale = 1f, string uniqueName = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return null;
            if (uniqueName != null && parent != null)
            {
                // Re-runnable: drop the copy placed last time.
                for (int i = parent.childCount - 1; i >= 0; i--)
                    if (parent.GetChild(i).name == uniqueName) Object.DestroyImmediate(parent.GetChild(i).gameObject);
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            inst.transform.localScale = Vector3.one * scale;
            float y = ground != null ? ground.SampleHeight(worldXZ) + ground.transform.position.y : worldXZ.y;
            inst.transform.position = new Vector3(worldXZ.x, y, worldXZ.z);
            var b = Bounds(inst);
            inst.transform.position += Vector3.up * (y - b.min.y - 0.02f);
            if (uniqueName != null) inst.name = uniqueName;
            return inst;
        }

        /// <summary>Hides grey-box meshes/colliders under a slot; keeps markers and the dressed model.</summary>
        public static void HideGreybox(Transform slot, Transform keep, System.Func<string, bool> hide = null)
        {
            var toHide = new List<GameObject>();
            foreach (Transform c in slot)
            {
                if (c == keep) continue;
                if (c.name.StartsWith("Keep_") || c.name.StartsWith("GlassBox")) continue;
                if (hide != null && !hide(c.name)) continue;
                if (c.GetComponent<ZoneMarker>() != null) continue;
                if (c.GetComponentInChildren<ZoneMarker>(true) != null && c.GetComponent<Renderer>() == null) continue;
                if (c.GetComponent<Renderer>() != null || c.GetComponent<Collider>() != null) toHide.Add(c.gameObject);
            }
            foreach (var go in toHide)
            {
                // Keep any marker children alive by re-parenting them first.
                foreach (var m in go.GetComponentsInChildren<ZoneMarker>(true))
                    m.transform.SetParent(slot, true);
                go.SetActive(false);
            }
        }

        /// <summary>
        /// World bounds from each mesh's own bounds (the rest pose for a skinned mesh), turned by its transform.
        /// Renderer.bounds of a skinned mesh is a loose box (the crocodile's reached ~0.85 m above its real back).
        /// Doesn't read vertices, so it works on meshes imported without Read/Write. Particles are left out.
        /// </summary>
        public static Bounds MeshBounds(GameObject go, System.Func<Renderer, bool> include = null)
        {
            bool any = false;
            var b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (include != null && !include(r)) continue;
                Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh
                          : r is MeshRenderer && r.GetComponent<MeshFilter>() is MeshFilter mf ? mf.sharedMesh : null;
                if (mesh == null) continue;
                var mb = mesh.bounds;
                var m = r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) >> 1) - 1));
                    var w = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
                }
            }
            return b;
        }

        public static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>
        /// Finds walkable floor heights inside a dressed building at a point
        /// (top-down ray, every upward-facing hit). Lowest first.
        /// </summary>
        public static List<float> FloorsAt(Vector3 xz, GameObject building)
        {
            var b = Bounds(building);
            var ys = new List<float>();
            foreach (var h in Physics.RaycastAll(new Vector3(xz.x, b.max.y + 1f, xz.z), Vector3.down, b.size.y + 3f, ~0, QueryTriggerInteraction.Ignore))
                if (h.normal.y > 0.7f && h.collider.transform.IsChildOf(building.transform)) ys.Add(h.point.y);
            ys.Sort();
            // Merge hits closer than 1 m (slab top + bottom etc.).
            var merged = new List<float>();
            foreach (var y in ys) if (merged.Count == 0 || y - merged[merged.Count - 1] > 1f) merged.Add(y);
            return merged;
        }
    }
}
