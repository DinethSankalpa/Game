using Subject22.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Subject22.EditorTools
{
    /// <summary>Subject 22 > Add Player To Scene: builds the first-person player where the Scene view is looking.</summary>
    static class PlayerSetupMenu
    {
        const string PlayerName = "Player";

        [MenuItem("Subject 22/Add Player To Scene", priority = 1)]
        static void AddPlayer()
        {
            var existing = Object.FindAnyObjectByType<FirstPersonController>();
            if (existing != null)
            {
                if (!EditorUtility.DisplayDialog("Player already exists",
                        $"'{existing.name}' is already in the scene. Move it to where the Scene view is looking?", "Move it", "Cancel"))
                    return;
                Undo.RecordObject(existing.transform, "Move Player");
                existing.transform.position = FindSpawnPoint();
                Selection.activeGameObject = existing.gameObject;
                return;
            }

            var player = new GameObject(PlayerName) { tag = "Player" };
            Undo.RegisterCreatedObjectUndo(player, "Add Player");
            player.transform.position = FindSpawnPoint();

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.4f;
            player.AddComponent<PlayerStamina>();
            player.AddComponent<FirstPersonController>();
            player.AddComponent<PlayerDebugHUD>();

            var camGo = new GameObject("PlayerCamera") { tag = "MainCamera" };
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 3000f; // the far lighthouse island is about 1 km away
            cam.fieldOfView = 70f;
            camGo.AddComponent<AudioListener>();

            // Only one camera and audio listener should be active.
            foreach (var other in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
            {
                if (other == cam || other.transform.IsChildOf(player.transform)) continue;
                Undo.RecordObject(other.gameObject, "Disable old camera");
                other.gameObject.SetActive(false);
                Debug.Log($"Subject 22: turned off '{other.name}' so the player camera is used. Turn it back on if you need it.", other);
            }

            Selection.activeGameObject = player;
            EditorSceneManager.MarkSceneDirty(player.scene);
        }

        /// <summary>Ground point under the Scene view's centre, or the origin if nothing is hit.</summary>
        internal static Vector3 FindSpawnPoint()
        {
            var view = SceneView.lastActiveSceneView;
            Vector3 probe = view != null ? view.pivot : Vector3.zero;
            if (Physics.Raycast(probe + Vector3.up * 500f, Vector3.down, out var hit, 2000f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point + Vector3.up * 0.1f;
            return probe;
        }
    }
}
