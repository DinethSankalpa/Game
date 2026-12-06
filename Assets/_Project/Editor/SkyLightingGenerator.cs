using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Subject22.EditorTools
{
    /// <summary>
    /// Generates only the sky (environment) lighting for the open scene: the ambient light that fills
    /// shadows, and the default reflections. No lightmaps are baked, so it takes seconds.
    ///
    /// Why: the scenes take their ambient light from the skybox, and Unity keeps that in a generated
    /// LightingData.asset next to the scene. Without that file the ambient light is zero, so every
    /// surface in shadow renders pure black (for example the west climb wall at the F9 teleport,
    /// which the sun never reaches).
    ///
    /// Run it again after changing the skybox (Build Steps 7, or Rebuild Atmosphere), then commit the
    /// scene and the files in the scene's lighting folder (e.g. Assets/Scenes/SampleScene/).
    /// </summary>
    public static class SkyLightingGenerator
    {
        const string SettingsFolder = "Assets/_Project/Lighting";
        const string SettingsPath = SettingsFolder + "/SkyOnly.lighting";

        [MenuItem("Subject 22/Generate Sky Lighting (fixes black shadows)")]
        static void Generate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Generate Sky Lighting", "Stop Play mode first.", "OK");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("Generate Sky Lighting", "Save the scene first.", "OK");
                return;
            }

            Lightmapping.lightingSettings = SkyOnlySettings();
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;

            if (!Lightmapping.Bake())
            {
                Debug.LogError("Generate Sky Lighting: Unity's lighting bake failed. See the Console for details.");
                return;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"Generate Sky Lighting: done for {scene.name}. Commit {scene.path} and the files in " +
                      $"{Path.ChangeExtension(scene.path, null)}/ (LightingData.asset and the reflection probe).");
        }

        /// <summary>A shared lighting settings asset with baked and real-time GI off, so only the sky is generated.</summary>
        static LightingSettings SkyOnlySettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(SettingsPath);
            if (settings == null)
            {
                if (!AssetDatabase.IsValidFolder(SettingsFolder))
                    AssetDatabase.CreateFolder("Assets/_Project", "Lighting");
                settings = new LightingSettings { name = "SkyOnly" };
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            settings.bakedGI = false;
            settings.realtimeGI = false;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            return settings;
        }
    }
}
