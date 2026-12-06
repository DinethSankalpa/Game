using Subject22.Interaction;
using Subject22.Items;
using Subject22.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Subject22.EditorTools
{
    /// <summary>
    /// Subject 22 > Build Act I Bunker: a grey-box underground bunker under the Island 1 bunker hatch
    /// (GDD Zone 1), with the Act I opening wired up, plus the cliff-edge story trigger.
    /// Swap the grey boxes for Safehouse Towers props later; keep the components and points.
    /// </summary>
    static class Act1BunkerBuilder
    {
        const string RootName = "Act1_Bunker";
        const string HatchMarker = "BO_Bunker Hatch (Campsite 1)";
        const string CliffMarker = "BO_Cliff Edge Lookout (Act I)";
        const string MaterialFolder = "Assets/_Project/Blockout/Materials";
        const float Depth = 14f; // bunker floor below the surface hatch

        static readonly string[] RadioLines = { "Shit... damn it, why isn't this working?", "...Probably the batteries died." };
        static readonly string[] CliffLines =
        {
            "What the hell happened? Am I floating?",
            "I can't see anything beyond the clouds... am I on top of a mountain?",
        };

        [MenuItem("Subject 22/Build Act I Bunker", priority = 40)]
        static void Build()
        {
            if (!FindSurfacePoint(out Vector3 surface, out string from))
            {
                EditorUtility.DisplayDialog("Nowhere to build",
                    "Run Subject 22 > Build Island 1 Blockout first, or point the Scene view at where the bunker hatch should be.", "OK");
                return;
            }

            var old = GameObject.Find(RootName);
            if (old != null)
            {
                if (!EditorUtility.DisplayDialog("Replace bunker?", $"'{RootName}' already exists. Replace it?", "Replace", "Cancel")) return;
                Undo.DestroyObjectImmediate(old);
            }

            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Act I Bunker");
            root.transform.position = surface;

            var concrete = Mat("Bunker_Concrete", new Color(0.42f, 0.42f, 0.4f));
            var metal = Mat("Bunker_Metal", new Color(0.3f, 0.33f, 0.32f));
            var wood = Mat("Bunker_Wood", new Color(0.4f, 0.28f, 0.18f));
            var fabric = Mat("Bunker_Fabric", new Color(0.3f, 0.36f, 0.28f));
            var green = Mat("Bunker_LampGreen", new Color(0.25f, 0.8f, 0.35f));
            var tin = Mat("Bunker_Tin", new Color(0.75f, 0.75f, 0.78f));

            // ---- Room (8 x 6 m, 3 m high), floor centre = Depth below the hatch ----
            var room = Child(root.transform, "Room", Vector3.down * Depth);
            Box(room, "Floor", new Vector3(0, -0.1f, 0), new Vector3(8, 0.2f, 6), concrete);
            Box(room, "Ceiling", new Vector3(0, 3.1f, 0), new Vector3(8, 0.2f, 6), concrete);
            Box(room, "Wall West", new Vector3(-4.1f, 1.5f, 0), new Vector3(0.2f, 3.4f, 6.4f), concrete);
            Box(room, "Wall East", new Vector3(4.1f, 1.5f, 0), new Vector3(0.2f, 3.4f, 6.4f), concrete);
            Box(room, "Wall South", new Vector3(0, 1.5f, -3.1f), new Vector3(8.4f, 3.4f, 0.2f), concrete);
            Box(room, "Wall North", new Vector3(0, 1.5f, 3.1f), new Vector3(8.4f, 3.4f, 0.2f), concrete);

            Box(room, "Bunk Bed", new Vector3(-3.3f, 0.3f, -1.6f), new Vector3(1f, 0.6f, 2.1f), fabric);
            Box(room, "Bedside Table", new Vector3(-3.4f, 0.3f, 0.0f), new Vector3(0.5f, 0.6f, 0.5f), wood);
            var lamp = Box(room, "Green Lamp", new Vector3(-3.4f, 0.75f, 0.0f), new Vector3(0.18f, 0.3f, 0.18f), green);
            Light(lamp.transform, "Green Lamp Light", new Vector3(0, 0.3f, 0), new Color(0.35f, 1f, 0.45f), 2.5f, 6f);
            Light(room, "Ceiling Bulb", new Vector3(0, 2.8f, 0), new Color(1f, 0.85f, 0.6f), 1.2f, 9f);

            Box(room, "Mirror (wipe the steam)", new Vector3(-3.98f, 1.5f, 1.6f), new Vector3(0.04f, 0.8f, 0.6f), tin);
            Box(room, "Supply Counter", new Vector3(1.2f, 0.5f, -2.6f), new Vector3(2.6f, 1f, 0.6f), wood);
            Box(room, "Radio Table", new Vector3(3.3f, 0.4f, 0.4f), new Vector3(0.8f, 0.8f, 1.6f), wood);
            Box(room, "Antenna Junction Panel", new Vector3(3.98f, 1.5f, -1.0f), new Vector3(0.05f, 0.6f, 0.4f), metal);

            // Can of Food: eaten on the spot.
            var can = Shape(room, PrimitiveType.Cylinder, "Can of Food", new Vector3(0.6f, 1.07f, -2.6f), new Vector3(0.12f, 0.07f, 0.12f), tin);
            var food = can.AddComponent<Pickup>();
            Set(food, "consumeImmediately", true);
            SetItems(food, "items", Item("CanOfFood"), 1);

            // War Radio: dead.
            var radioGo = Box(room, "War Radio", new Vector3(3.3f, 0.95f, 0.4f), new Vector3(0.45f, 0.3f, 0.7f), metal);
            var radio = radioGo.AddComponent<Interactable>();
            Set(radio, "prompt", "Operate Radio");
            Set(radio, "setsFlag", Act1Bunker.FlagRadioTested);
            SetStrings(radio, "sayLines", RadioLines);

            // Ladder up to the shaft.
            var ladderGo = Box(room, "Ladder", new Vector3(0, 1.5f, 2.93f), new Vector3(0.6f, 3f, 0.12f), metal);
            var ladder = ladderGo.AddComponent<Interactable>();
            Set(ladder, "prompt", "Climb Ladder");
            Set(ladder, "oneShot", false);

            var bedSpawn = Point(room, "Spawn: Bed", new Vector3(-2.3f, 0.05f, -1.6f), 90f);
            var ladderBottom = Point(room, "Point: Ladder Bottom", new Vector3(0f, 0.05f, 2.1f), 180f);

            // ---- Shaft above the ceiling, hatch at the top ----
            var shaft = Child(room, "Hatch Shaft", new Vector3(0, 3.2f, 2.2f));
            Box(shaft, "Shaft Wall W", new Vector3(-0.85f, 1.4f, 0), new Vector3(0.1f, 2.8f, 1.8f), concrete);
            Box(shaft, "Shaft Wall E", new Vector3(0.85f, 1.4f, 0), new Vector3(0.1f, 2.8f, 1.8f), concrete);
            Box(shaft, "Shaft Wall S", new Vector3(0, 1.4f, -0.85f), new Vector3(1.6f, 2.8f, 0.1f), concrete);
            Box(shaft, "Shaft Wall N", new Vector3(0, 1.4f, 0.85f), new Vector3(1.6f, 2.8f, 0.1f), concrete);
            Box(shaft, "Shaft Ladder", new Vector3(0, 1.4f, 0.75f), new Vector3(0.6f, 2.8f, 0.08f), metal);
            var hatchGo = Box(shaft, "Hatch (inside)", new Vector3(0, 2.85f, 0), new Vector3(1.4f, 0.12f, 1.4f), metal);
            var hatch = hatchGo.AddComponent<Interactable>();
            Set(hatch, "prompt", "Open Hatch");
            Set(hatch, "oneShot", false);
            Light(shaft, "Shaft Light", new Vector3(0, 2.3f, 0), new Color(1f, 0.85f, 0.6f), 0.8f, 4f);
            var ladderTop = Point(shaft, "Point: Ladder Top", new Vector3(0f, 0.05f, 0f), 0f);

            // ---- Surface: exterior hatch and exit point ----
            var outside = Child(root.transform, "Surface", Vector3.zero);
            var extHatchGo = Box(outside, "Hatch (outside)", new Vector3(0, 0.08f, 0), new Vector3(1.4f, 0.16f, 1.4f), metal);
            var extHatch = extHatchGo.AddComponent<Interactable>();
            Set(extHatch, "prompt", "Enter Bunker");
            Set(extHatch, "oneShot", false);
            var exitPos = surface + Vector3.right * 1.6f;
            exitPos.y = GroundY(exitPos, root.transform) + 0.05f;
            var surfaceExit = Point(outside, "Point: Surface Exit", outside.InverseTransformPoint(exitPos), 0f);
            FaceCliff(surfaceExit);

            // ---- Sequence controller ----
            var seq = root.AddComponent<Act1Bunker>();
            Set(seq, "bedSpawn", bedSpawn);
            Set(seq, "ladderBottom", ladderBottom);
            Set(seq, "ladderTop", ladderTop);
            Set(seq, "surfaceExit", surfaceExit);
            Set(seq, "food", food);
            Set(seq, "ladder", ladder);
            Set(seq, "hatch", hatch);
            Set(seq, "exteriorHatch", extHatch);

            bool cliffBuilt = BuildCliffTrigger(root.transform);

            // The real hatch replaces the blockout placeholder's box; keep its label.
            var marker = GameObject.Find(HatchMarker);
            var markerShape = marker != null ? marker.transform.Find("Shape") : null;
            if (markerShape != null)
            {
                Undo.RecordObject(markerShape.gameObject, "Hide hatch placeholder");
                markerShape.gameObject.SetActive(false);
            }

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"Subject 22: built the Act I bunker {Depth} m under {from}." +
                      (cliffBuilt ? " Added the cliff-edge trigger." : " No cliff marker found, so no cliff trigger: add a StoryTrigger at the island edge."));
        }

        static bool BuildCliffTrigger(Transform root)
        {
            var marker = GameObject.Find(CliffMarker);
            if (marker == null) return false;
            var go = new GameObject("Story: Cliff Edge (Act I)");
            go.transform.SetParent(root, true);
            go.transform.position = marker.transform.position + Vector3.up * 1.5f;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(10f, 4f, 10f);
            var trigger = go.AddComponent<StoryTrigger>();
            Set(trigger, "requiresFlag", Act1Bunker.FlagHatchOpened);
            Set(trigger, "setsFlag", "act1_cliff_seen");
            Set(trigger, "hint", "Search the abandoned town for supplies.");
            SetStrings(trigger, "sayLines", CliffLines);
            return true;
        }

        // ------------------------------------------------------------------------------------

        static bool FindSurfacePoint(out Vector3 point, out string from)
        {
            var marker = GameObject.Find(HatchMarker);
            if (marker != null)
            {
                point = marker.transform.position;
                from = $"'{HatchMarker}'";
                return true;
            }
            var view = SceneView.lastActiveSceneView;
            if (view != null && Physics.Raycast(view.pivot + Vector3.up * 500f, Vector3.down, out var hit, 2000f, ~0, QueryTriggerInteraction.Ignore))
            {
                point = hit.point;
                from = "the Scene view's centre";
                return true;
            }
            point = default; from = null;
            return false;
        }

        static float GroundY(Vector3 p, Transform ignore)
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 50f, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
                if (!hit.collider.transform.IsChildOf(ignore) && !hit.collider.name.StartsWith("Shape")) return hit.point.y;
            return p.y;
        }

        static void FaceCliff(Transform point)
        {
            var cliff = GameObject.Find(CliffMarker);
            if (cliff == null) return;
            Vector3 dir = cliff.transform.position - point.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f) point.rotation = Quaternion.LookRotation(dir);
        }

        static Transform Child(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        static Transform Point(Transform parent, string name, Vector3 localPos, float yaw)
        {
            var t = Child(parent, name, localPos);
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat) =>
            Shape(parent, PrimitiveType.Cube, name, localPos, size, mat);

        static GameObject Shape(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static void Light(Transform parent, string name, Vector3 localPos, Color colour, float intensity, float range)
        {
            var t = Child(parent, name, localPos);
            // Keep the light unscaled when its parent is a scaled prop.
            var s = parent.lossyScale;
            t.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            var light = t.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = colour;
            light.intensity = intensity;
            light.range = range;
            light.shadows = name == "Ceiling Bulb" ? LightShadows.Soft : LightShadows.None;
        }

        static Material Mat(string name, Color colour)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Blockout")) AssetDatabase.CreateFolder("Assets/_Project", "Blockout");
                AssetDatabase.CreateFolder("Assets/_Project/Blockout", "Materials");
            }
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colour);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static ItemDefinition Item(string file) =>
            AssetDatabase.LoadAssetAtPath<ItemDefinition>($"Assets/_Project/Data/Items/{file}.asset");

        static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"No field '{field}' on {target.GetType().Name}"); return; }
            switch (value)
            {
                case bool b: p.boolValue = b; break;
                case float f: p.floatValue = f; break;
                case string s: p.stringValue = s; break;
                case Object o: p.objectReferenceValue = o; break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetStrings(Object target, string field, string[] values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).stringValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetItems(Object target, string field, ItemDefinition item, int amount)
        {
            var so = new SerializedObject(target);
            var list = so.FindProperty(field);
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = item;
            list.GetArrayElementAtIndex(0).FindPropertyRelative("amount").intValue = amount;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
