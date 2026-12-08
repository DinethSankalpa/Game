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

        private static void SaveIfPainted(string name, bool island2)
        {
            var go = GameObject.Find(name);
            if (go == null || !go.TryGetComponent<Terrain>(out var t) || t.terrainData == null) return;
            var data = t.terrainData;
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
            return $"kept {s.Trees.Length} painted trees/fences, {s.DetailLayers.Length} grass/flower layers" + (sameLayers ? " and the ground paint" : "");
        }
    }
}
