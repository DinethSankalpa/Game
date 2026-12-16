using System.Collections.Generic;
using Subject22.Items;
using UnityEngine;

namespace Subject22.Story
{
    /// <summary>
    /// Play-test: more ordinary loot in the abandoned town, so players look into the other buildings. Small wooden
    /// crates on the ground floors of the ruins, inside the GDD's Act I budget (with what's there already: 10 wood,
    /// 5 wire, 2 tape, 2 scrap metal, 4 food cans and 2 soft drinks). White sparkle: ordinary loot. Saved like any
    /// pickup (by name). Installs itself; nothing for the builders to do.
    /// </summary>
    public static class TownLoot
    {
        static readonly (string building, (string item, int n)[] loot)[] Spots =
        {
            ("Ruin_B", new[] { ("Wood", 3), ("Tape", 1) }),
            ("Ruin_C", new[] { ("Wood", 3), ("SoftDrink", 1) }),
            ("Ruin_D", new[] { ("Wood", 2), ("ScrapMetal", 1) }),
            ("Ruin_E", new[] { ("SoftDrink", 1) }),
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var town = GameObject.Find("Zone02_Town_Buildings");
            if (town == null) return;
            foreach (var (building, loot) in Spots)
            {
                string name = "Loot_Town_" + building;
                if (GameObject.Find(name) != null) continue;
                var b = town.transform.Find(building);
                if (b == null) continue;
                Transform model = null;
                foreach (Transform c in b) if (c.name.StartsWith("Model_")) model = c;
                if (model == null) continue;
                var rs = model.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var bounds = rs[0].bounds;
                foreach (var r in rs) bounds.Encapsulate(r.bounds);
                if (!FindFloor(bounds, out var at)) continue;
                Make(name, at, loot, b);
            }
        }

        /// <summary>A clear spot on the ground floor, looked for from the middle outwards.</summary>
        static bool FindFloor(Bounds b, out Vector3 at)
        {
            at = default;
            float y = b.min.y + 2.2f;   // under the first ceiling
            for (float r = 0f; r < Mathf.Min(b.extents.x, b.extents.z) - 1f; r += 0.8f)
                for (int a = 0; a < 8; a++)
                {
                    var o = Quaternion.Euler(0f, a * 45f + r * 20f, 0f) * Vector3.forward * r;
                    var from = new Vector3(b.center.x + o.x, y, b.center.z + o.z);
                    if (!Physics.Raycast(from, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.85f) continue;
                    // Indoors (a roof or floor above) and room for a crate.
                    if (!Physics.Raycast(hit.point + Vector3.up * 0.3f, Vector3.up, 8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.CheckBox(hit.point + Vector3.up * 0.4f, new Vector3(0.45f, 0.3f, 0.35f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                    at = hit.point;
                    return true;
                }
            return false;
        }

        static void Make(string name, Vector3 at, (string item, int n)[] loot, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            var wood = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.42f, 0.3f, 0.18f) };
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.name = "Crate";
            crate.transform.SetParent(go.transform, false);
            crate.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            crate.transform.localScale = new Vector3(0.7f, 0.5f, 0.5f);
            crate.GetComponent<Renderer>().sharedMaterial = wood;
            var list = new List<ItemAmount>();
            foreach (var (item, n) in loot) { var d = ItemCatalog.Find(item); if (d != null) list.Add(new ItemAmount(d, n)); }
            var pickup = crate.AddComponent<Pickup>();
            pickup.Configure(list, "Search the crate", 0f);
            var glow = MacheteBox.GoldGlow(go.transform, new Vector3(0.6f, 0.1f, 0.4f), white: true);   // white: ordinary loot
            pickup.OnPickedUp.AddListener(() => { if (glow != null) glow.gameObject.SetActive(false); });
        }
    }
}
