using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Subject22.World
{
    /// <summary>
    /// Keeps the team's hand painting on the island terrains (trees, fences, bushes, grass, flowers, ground textures):
    ///  - Auto-save: a few seconds after you paint on Terrain_Island01 or Terrain_Island02, the terrain data is written
    ///    to disk (painting otherwise only changes it in memory until Save Project). Painting on island 2 also marks it
    ///    hand-painted, so step 6 stops copying island 1's painting over it, and saves the scene to keep that mark.
    ///  - Rebuilds: step 1 (island 1) and step 3 (island 2, when hand-painted) take a copy of the painting before
    ///    rebuilding the terrain and put it back afterwards, with trees re-seated on the new ground.
    /// </summary>
    [InitializeOnLoad]
    public static class TerrainPaintKeeper
    {
        private const double CheckEvery = 2.0;
        private static double _nextCheck;

        static TerrainPaintKeeper()
        {
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup < _nextCheck) return;
            _nextCheck = EditorApplication.timeSinceStartup + CheckEvery;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (GUIUtility.hotControl != 0) return;   // mid brush stroke: wait until the mouse is let go

            SaveIfPainted("Terrain_Island01", false);
            SaveIfPainted("Terrain_Island02", true);
        }

        /// <summary>
        /// Removes tree types with no prefab (and the trees of those types). Unity can't build a terrain's collision
        /// while one is missing, so the player and everything on it fall through. Only used on island 2: island 1's
        /// can point at a pack that just isn't imported on this PC, and removing them would lose Dineth's painting.
        /// Returns how many tree types were removed.
        /// </summary>
        public static int RemoveMissingTrees(TerrainData d)
        {
            var protos = d.treePrototypes;
            var map = new int[protos.Length];
            var kept = new System.Collections.Generic.List<TreePrototype>();
            for (int i = 0; i < protos.Length; i++)
            {
                map[i] = protos[i].prefab != null ? kept.Count : -1;
                if (protos[i].prefab != null) kept.Add(protos[i]);
            }
            int removed = protos.Length - kept.Count;
            if (removed == 0) return 0;

            var trees = new System.Collections.Generic.List<TreeInstance>();
            foreach (var ti in d.treeInstances)
            {
                if (ti.prototypeIndex >= map.Length || map[ti.prototypeIndex] < 0) continue;
                var t = ti;
                t.prototypeIndex = map[ti.prototypeIndex];
                trees.Add(t);
            }
            d.SetTreeInstances(new TreeInstance[0], false);
            d.treePrototypes = kept.ToArray();
            d.RefreshPrototypes();
            d.SetTreeInstances(trees.ToArray(), true);
            EditorUtility.SetDirty(d);
            AssetDatabase.SaveAssetIfDirty(d);
            RefreshColliders();
            return removed;
        }

        /// <summary>Writes what Unity sees under island 2's port, lighthouse and centre to the Console (and Logs/Editor.log).</summary>
        [MenuItem("Subject 22/Island 2/Check Ground (Report)", false, 220)]
        static void ProbeMenu()
        {
            var go = GameObject.Find("Terrain_Island02");
            var sb = new System.Text.StringBuilder("[Island 2 ground check] ");
            if (go == null) { Debug.Log(sb + "Terrain_Island02 not found"); return; }
            var t = go.GetComponent<Terrain>();
            var c = go.GetComponent<TerrainCollider>();
            var d = t.terrainData;
            sb.AppendLine($"terrain at {go.transform.position}, active {go.activeInHierarchy}, layer {go.layer}, size {d.size}, heightmap {d.heightmapResolution}, holes res {d.holesResolution}");
            sb.AppendLine(c == null ? "NO TerrainCollider" :
                $"collider enabled {c.enabled}, same data {c.terrainData == d}, bounds {c.bounds.center} / {c.bounds.size}, exclude layers {c.excludeLayers.value}");
            sb.AppendLine($"tree types {d.treePrototypes.Length} (missing {MissingTreeCount(d)}), trees {d.treeInstanceCount}, detail layers {d.detailPrototypes.Length}");
            for (int i = 0; i < d.treePrototypes.Length; i++)
                sb.AppendLine($"  tree type {i}: {(d.treePrototypes[i].prefab != null ? d.treePrototypes[i].prefab.name : "MISSING")}");
            Physics.SyncTransforms();
            foreach (var (name, p) in new[] { ("port", new Vector3(372f, 0f, 150f)), ("lighthouse", new Vector3(434f, 0f, 255f)), ("centre", new Vector3(392f, 0f, 215f)) })
            {
                float u = (p.x - go.transform.position.x) / d.size.x, v = (p.z - go.transform.position.z) / d.size.z;
                int hx = Mathf.Clamp((int)(u * d.holesResolution), 0, d.holesResolution - 1), hz = Mathf.Clamp((int)(v * d.holesResolution), 0, d.holesResolution - 1);
                bool solid = d.GetHoles(hx, hz, 1, 1)[0, 0];
                sb.Append($"{name}: terrain height {t.SampleHeight(p) + go.transform.position.y:0.0}, hole map says {(solid ? "solid" : "HOLE")}, rays hit: ");
                var hits = Physics.RaycastAll(new Vector3(p.x, 300f, p.z), Vector3.down, 400f, ~0, QueryTriggerInteraction.Collide);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var h in hits) sb.Append($"{h.collider.name} (y {h.point.y:0.0}{(h.collider.isTrigger ? ", trigger" : "")}); ");
                if (c != null) sb.Append(c.Raycast(new Ray(new Vector3(p.x, 300f, p.z), Vector3.down), out var th, 400f) ? $" | terrain collider alone: y {th.point.y:0.0}" : " | terrain collider alone: NO HIT");
                sb.AppendLine();
            }
            Debug.Log(sb.ToString());
        }

        /// <summary>Number of tree types on a terrain whose prefab is missing.</summary>
        public static int MissingTreeCount(TerrainData d)
        {
            int n = 0;
            foreach (var p in d.treePrototypes) if (p.prefab == null) n++;
            return n;
        }

        private static void SaveIfPainted(string name, bool island2)
        {
            var go = GameObject.Find(name);
            if (go == null || !go.TryGetComponent<Terrain>(out var t) || t.terrainData == null) return;
            var data = t.terrainData;
            if (island2 && MissingTreeCount(data) > 0)
                Debug.Log($"[Subject 22] Removed {RemoveMissingTrees(data)} empty tree type(s) from island 2 (no prefab): they stopped its ground from being solid.");
            if (!EditorUtility.IsDirty(data) || !AssetDatabase.Contains(data)) return;

            AssetDatabase.SaveAssetIfDirty(data);
            string note = "";
            if (island2 && !Island2Vegetation.Locked)
            {
                Island2Vegetation.SetLock(true);
                var scene = go.scene;
                if (scene.IsValid() && !string.IsNullOrEmpty(scene.path)) EditorSceneManager.SaveScene(scene);
                note = " Island 2 is now marked hand-painted (step 6 won't repaint it) and the scene was saved.";
            }
            Debug.Log($"[Subject 22] Your painting on {name} was saved.{note}");
        }

        /// <summary>
        /// Re-links every terrain collider to its terrain data. Painting, Undo or a script changing terrain data in the
        /// editor can leave the collider's ground out of date (rays and the player fall through) until the scene reloads.
        /// </summary>
        public static void RefreshColliders()
        {
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
            {
                if (!t.TryGetComponent<TerrainCollider>(out var c) || t.terrainData == null) continue;
                c.terrainData = null;
                c.terrainData = t.terrainData;
            }
            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------------
        // Copy of the painting, to survive a terrain rebuild
        // ------------------------------------------------------------------

        public class Snapshot
        {
            public TreePrototype[] TreePrototypes;
            public TreeInstance[] Trees;
            public DetailPrototype[] DetailPrototypes;
            public int DetailResolution, DetailPerPatch;
            public DetailScatterMode ScatterMode;
            public int[][,] DetailLayers;
            public float WavingAmount, WavingSpeed, WavingStrength;
            public Color WavingTint;
            public TerrainLayer[] TerrainLayers;
            public int AlphamapResolution;
            public float[,,] Alphamaps;
        }

        public static Snapshot Take(Terrain t)
        {
            if (t == null || t.terrainData == null) return null;
            var d = t.terrainData;
            var s = new Snapshot
            {
                TreePrototypes = d.treePrototypes,
                Trees = d.treeInstances,
                DetailPrototypes = d.detailPrototypes,
                DetailResolution = d.detailResolution,
                DetailPerPatch = d.detailResolutionPerPatch,
                ScatterMode = d.detailScatterMode,
                WavingAmount = d.wavingGrassAmount,
                WavingSpeed = d.wavingGrassSpeed,
                WavingStrength = d.wavingGrassStrength,
                WavingTint = d.wavingGrassTint,
                TerrainLayers = d.terrainLayers,
                AlphamapResolution = d.alphamapResolution,
            };
            s.DetailLayers = new int[s.DetailPrototypes.Length][,];
            for (int l = 0; l < s.DetailLayers.Length; l++)
                s.DetailLayers[l] = d.GetDetailLayer(0, 0, s.DetailResolution, s.DetailResolution, l);
            if (s.TerrainLayers.Length > 0)
                s.Alphamaps = d.GetAlphamaps(0, 0, s.AlphamapResolution, s.AlphamapResolution);
            return s;
        }

        /// <summary>Puts the painting back on a rebuilt terrain of the same size. Returns what it restored.</summary>
        public static string Restore(Terrain t, Snapshot s)
        {
            if (t == null || s == null) return "nothing to restore";
            var d = t.terrainData;

            // Ground textures (with any layers added by hand), when the rebuilt terrain has the same paint resolution.
            bool sameLayers = s.Alphamaps != null && d.alphamapResolution == s.AlphamapResolution;
            if (sameLayers) { d.terrainLayers = s.TerrainLayers; d.SetAlphamaps(0, 0, s.Alphamaps); }

            if (s.DetailPrototypes.Length > 0)
            {
                d.detailPrototypes = s.DetailPrototypes;
                d.SetDetailScatterMode(s.ScatterMode);
                d.SetDetailResolution(s.DetailResolution, s.DetailPerPatch);
                d.wavingGrassAmount = s.WavingAmount;
                d.wavingGrassSpeed = s.WavingSpeed;
                d.wavingGrassStrength = s.WavingStrength;
                d.wavingGrassTint = s.WavingTint;
                for (int l = 0; l < s.DetailLayers.Length; l++) d.SetDetailLayer(0, 0, l, s.DetailLayers[l]);
            }

            if (s.TreePrototypes.Length > 0)
            {
                d.treePrototypes = s.TreePrototypes;
                d.RefreshPrototypes();
                var trees = (TreeInstance[])s.Trees.Clone();
                for (int i = 0; i < trees.Length; i++)
                {
                    var p = trees[i].position;   // re-seat on the rebuilt ground
                    p.y = d.GetInterpolatedHeight(p.x, p.z) / d.size.y;
                    trees[i].position = p;
                }
                d.SetTreeInstances(trees, true);
            }

            EditorUtility.SetDirty(d);
            AssetDatabase.SaveAssetIfDirty(d);
            RefreshColliders();
            return $"kept {s.Trees.Length} painted trees/fences, {s.DetailLayers.Length} grass/flower layers" + (sameLayers ? " and the ground paint" : "");
        }
    }
}
