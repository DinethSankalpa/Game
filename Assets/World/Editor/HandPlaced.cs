using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Keeps hand edits safe from the builders. Everything under the scene root object "Hand_Placed" is never touched by
    /// Build Steps, and the builders skip generating an object when one with the same name is already in there.
    /// Use: place an object (for example Tent_0 at the camp) where you want it, select it, then run
    /// Subject 22 > Keep Selected As Hand-Placed. It moves under Hand_Placed, keeping its world position, rotation and
    /// scale, and from then on a rebuild leaves it alone. Save the scene afterwards.
    /// </summary>
    public static class HandPlaced
    {
        public const string RootName = "Hand_Placed";

        public static Transform Root(bool create)
        {
            var go = GameObject.Find(RootName);
            if (go == null && create) go = new GameObject(RootName);
            return go != null ? go.transform : null;
        }

        /// <summary>True when an object of this name was kept by hand (the builder should then skip making its own).</summary>
        public static bool Has(string name)
        {
            var r = Root(false);
            return r != null && r.Find(name) != null;
        }

        [MenuItem("Subject 22/Keep Selected As Hand-Placed", priority = 200)]
        static void KeepSelected()
        {
            var root = Root(true);
            int n = 0;
            foreach (var t in Selection.transforms)
            {
                if (t == root || t.IsChildOf(root)) continue;
                Undo.SetTransformParent(t, root, "Keep as hand-placed");
                n++;
            }
            if (n > 0) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Debug.Log($"Hand_Placed: kept {n} object(s). Save the scene (Ctrl+S) to keep them.");
        }

        [MenuItem("Subject 22/Keep Selected As Hand-Placed", true)]
        static bool KeepSelectedValid() => Selection.transforms.Length > 0;
    }
}
