using Subject22.Interaction;
using Subject22.Items;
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
                // Bring an older player up to date with any components added since it was created.
                bool added = AddMissingComponents(existing.gameObject);
                bool move = EditorUtility.DisplayDialog("Player already exists",
                    $"'{existing.name}' is already in the scene." + (added ? " Missing components were added to it." : "") +
                    "\n\nMove it to where the Scene view is looking?", "Move it", "Leave it");
                if (move)
                {
                    Undo.RecordObject(existing.transform, "Move Player");
                    existing.transform.position = FindSpawnPoint();
                }
                Selection.activeGameObject = existing.gameObject;
                EditorSceneManager.MarkSceneDirty(existing.gameObject.scene);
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
            var camGo = new GameObject("PlayerCamera") { tag = "MainCamera" };
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 3000f; // the far lighthouse island is about 1 km away
            cam.fieldOfView = 70f;
            camGo.AddComponent<AudioListener>();

            // Added after the camera exists so components that look for it in Awake find it.
            AddMissingComponents(player);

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

        /// <summary>Adds any player component that's missing. Returns true if something was added.</summary>
        static bool AddMissingComponents(GameObject player)
        {
            bool added = false;
            added |= Ensure<PlayerStamina>(player);
            added |= Ensure<FirstPersonController>(player);
            if (Ensure<Inventory>(player))
            {
                added = true;
                GiveStartingKnife(player.GetComponent<Inventory>());
            }
            added |= Ensure<PlayerInteractor>(player);
            added |= Ensure<InteractionPromptUI>(player);
            added |= Ensure<PickupFeedUI>(player);
            added |= Ensure<PlayerDebugHUD>(player);
            return added;
        }

        /// <summary>GDD 3.3: the Rusty Knife is held from the start.</summary>
        static void GiveStartingKnife(Inventory inventory)
        {
            var knife = AssetDatabase.LoadAssetAtPath<ItemDefinition>("Assets/_Project/Data/Items/RustyKnife.asset");
            if (knife == null) return;
            var so = new SerializedObject(inventory);
            var list = so.FindProperty("startingItems");
            list.arraySize = 1;
            var entry = list.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("item").objectReferenceValue = knife;
            entry.FindPropertyRelative("amount").intValue = 1;
            so.ApplyModifiedProperties();
        }

        static bool Ensure<T>(GameObject go) where T : Component
        {
            if (go.GetComponent<T>() != null) return false;
            Undo.AddComponent<T>(go);
            return true;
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
