using Subject22.Interaction;
using Subject22.Items;
using Subject22.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Subject22.EditorTools
{
    /// <summary>
    /// Subject 22 > Add Interaction Test Objects: a door (tap E), a one-way gate (lifts, front side
    /// only) and a crate (hold E for 1.5 s), placed in front of the player for trying the system.
    /// </summary>
    static class InteractionTestMenu
    {
        [MenuItem("Subject 22/Add Interaction Test Objects", priority = 2)]
        static void AddTestObjects()
        {
            var player = Object.FindAnyObjectByType<FirstPersonController>();
            if (player == null)
            {
                EditorUtility.DisplayDialog("No player", "Run Subject 22 > Add Player To Scene first.", "OK");
                return;
            }

            Transform p = player.transform;
            var root = new GameObject("Interaction Test Objects");
            Undo.RegisterCreatedObjectUndo(root, "Add Interaction Test Objects");
            root.transform.SetPositionAndRotation(p.position + p.forward * 4f, Quaternion.LookRotation(-p.forward));

            // 1. Door: hinge pivot on the left edge, panel offset so it swings around the hinge.
            var hinge = new GameObject("Test Door (tap E)");
            hinge.transform.SetParent(root.transform, false);
            hinge.transform.localPosition = new Vector3(-2.5f, 0f, 0f);
            Box("Panel", hinge.transform, new Vector3(0.5f, 1.1f, 0f), new Vector3(1f, 2.2f, 0.1f), new Color(0.45f, 0.3f, 0.2f));
            // Openable sits on the hinge and rotates it. The collider is on the panel; PlayerInteractor
            // finds the Openable by searching the panel's parents.
            var door = hinge.AddComponent<Openable>();
            Configure(door, ("swingAngle", 100f));

            // 2. One-way gate that lifts. The front (blue Z arrow) faces the player, so it opens from here.
            var gate = Box("Test Gate (front side only, lifts)", root.transform, new Vector3(0.5f, 1.25f, 0f), new Vector3(2f, 2.5f, 0.2f), new Color(0.35f, 0.35f, 0.4f));
            var gateOpenable = gate.AddComponent<Openable>();
            Configure(gateOpenable, ("motion", 1), ("openableFrom", 1), ("openPrompt", "Lift Gate"), ("canClose", false));

            // 3. Crate that needs the Crowbar and a 1.5 s hold, like prying a supply box.
            var crate = Box("Test Crate (needs Crowbar, hold E)", root.transform, new Vector3(3f, 0.4f, 0f), new Vector3(1.2f, 0.8f, 0.8f), new Color(0.6f, 0.5f, 0.2f));
            var interactable = crate.AddComponent<Interactable>();
            Configure(interactable, ("prompt", "Pry Open"), ("holdDuration", 1.5f), ("debugMessage", "Crate pried open."));
            SetRequirement(interactable, "requires", Item("Crowbar"), 1);

            // 4. Pickups: 5 Wood, a Can of Food eaten on the spot, and the Crowbar for the crate.
            AddPickup(root.transform, "Test Pickup: 5 Wood", new Vector3(-1f, 0.15f, 1.5f), Item("Wood"), 5, false, new Color(0.5f, 0.35f, 0.2f));
            AddPickup(root.transform, "Test Pickup: Can of Food (eat)", new Vector3(0.5f, 0.15f, 1.5f), Item("CanOfFood"), 1, true, new Color(0.7f, 0.7f, 0.75f));
            AddPickup(root.transform, "Test Pickup: Crowbar", new Vector3(2f, 0.15f, 1.5f), Item("Crowbar"), 1, false, new Color(0.6f, 0.1f, 0.1f));

            foreach (Transform child in root.transform) SnapToGround(child);

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        static ItemDefinition Item(string file) =>
            AssetDatabase.LoadAssetAtPath<ItemDefinition>($"Assets/_Project/Data/Items/{file}.asset");

        static void AddPickup(Transform parent, string name, Vector3 localPos, ItemDefinition item, int amount, bool eat, Color colour)
        {
            var go = Box(name, parent, localPos, new Vector3(0.4f, 0.3f, 0.4f), colour);
            var pickup = go.AddComponent<Pickup>();
            Configure(pickup, ("consumeImmediately", eat));
            var so = new SerializedObject(pickup);
            var list = so.FindProperty("items");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = item;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("amount").intValue = amount;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetRequirement(Object target, string field, ItemDefinition item, int amount)
        {
            var so = new SerializedObject(target);
            var list = so.FindProperty(field).FindPropertyRelative("items");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = item;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("amount").intValue = amount;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Color colour)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = name + " (test)" };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colour);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>Set private [SerializeField] values the same way the Inspector does.</summary>
        static void Configure(Object target, params (string field, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in values)
            {
                var prop = so.FindProperty(field);
                if (prop == null) { Debug.LogWarning($"No field '{field}' on {target.GetType().Name}"); continue; }
                switch (value)
                {
                    case float f: prop.floatValue = f; break;
                    case bool b: prop.boolValue = b; break;
                    case int i when prop.propertyType == SerializedPropertyType.Enum: prop.enumValueIndex = i; break;
                    case int i: prop.intValue = i; break;
                    case string s: prop.stringValue = s; break;
                    case Object o: prop.objectReferenceValue = o; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SnapToGround(Transform t)
        {
            Vector3 probe = t.position + Vector3.up * 50f;
            var hits = Physics.RaycastAll(probe, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.transform.IsChildOf(t.root)) continue; // skip the test objects themselves
                if (hit.collider.GetComponentInParent<FirstPersonController>() != null) continue; // and the player
                t.position = new Vector3(t.position.x, hit.point.y + (t.position.y - t.root.position.y), t.position.z);
                return;
            }
        }
    }
}
