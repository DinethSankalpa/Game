using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Keeps hand moves of generated props that a builder deletes and makes again (the town's street clutter and
    /// street lights). Subject 22 > Remember Moved Town Props saves where each one is now (world position, rotation,
    /// scale) to Assets/World/HandMoved/&lt;key&gt;.json; the builder puts them back there after it regenerates them.
    /// Props are matched by name and their order among same-named siblings ("RoadCone_B#1"), so the builder must
    /// make them in the same order (it uses fixed random seeds). Objects that can live elsewhere go under
    /// Hand_Placed instead (<see cref="HandPlaced"/>).
    /// </summary>
    public static class HandMoved
    {
        const string Folder = "Assets/World/HandMoved";
        public const string StreetKey = "Town_Street", LightsKey = "Town_StreetLights";

        [Serializable] class Entry { public string id; public Vector3 pos; public Quaternion rot; public Vector3 scale; }
        [Serializable] class Data { public List<Entry> items = new List<Entry>(); }

        static IEnumerable<(string id, Transform t)> Children(Transform parent, Func<Transform, bool> pick)
        {
            var seen = new Dictionary<string, int>();
            foreach (Transform t in parent)
            {
                if (pick != null && !pick(t)) continue;
                seen.TryGetValue(t.name, out int k);
                seen[t.name] = k + 1;
                yield return (t.name + "#" + k, t);
            }
        }

        public static int Remember(Transform parent, string key, Func<Transform, bool> pick = null)
        {
            if (parent == null) return 0;
            var d = new Data();
            foreach (var (id, t) in Children(parent, pick))
                d.items.Add(new Entry { id = id, pos = t.position, rot = t.rotation, scale = t.localScale });
            Directory.CreateDirectory(Folder);
            File.WriteAllText($"{Folder}/{key}.json", JsonUtility.ToJson(d, true));
            AssetDatabase.ImportAsset($"{Folder}/{key}.json");
            return d.items.Count;
        }

        /// <summary>Puts remembered props back after a rebuild. Returns how many were moved.</summary>
        public static int Apply(Transform parent, string key, Func<Transform, bool> pick = null)
        {
            string path = $"{Folder}/{key}.json";
            if (parent == null || !File.Exists(path)) return 0;
            var d = JsonUtility.FromJson<Data>(File.ReadAllText(path));
            var map = new Dictionary<string, Entry>();
            foreach (var e in d.items) map[e.id] = e;
            int n = 0;
            foreach (var (id, t) in Children(parent, pick))
            {
                if (!map.TryGetValue(id, out var e)) continue;
                t.SetPositionAndRotation(e.pos, e.rot);
                t.localScale = e.scale;
                n++;
            }
            return n;
        }

        public static bool IsStreetLight(Transform t) => t.name.StartsWith("Model_StreetLight_");

        [MenuItem("Subject 22/Remember Moved Town Props", priority = 201)]
        static void RememberTown()
        {
            var town = GameObject.Find("Zone02_Town_Buildings");
            if (town == null) { Debug.LogWarning("No Zone02_Town_Buildings in the scene."); return; }
            int a = Remember(town.transform.Find("Populate_Street"), StreetKey);
            int b = Remember(town.transform, LightsKey, IsStreetLight);
            Debug.Log($"Remembered {a} street props and {b} street lights. Rebuilds (step 6) put them back here.");
        }
    }
}
