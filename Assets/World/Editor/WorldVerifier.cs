using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Checks that a world build actually works, not just that objects exist:
    /// ground is solid, cave tunnels are walkable with open mouths, bunker
    /// hatches are open, the bridge reaches both islands, props are placed.
    /// Runs after the full build and after step 5; also Subject 22 > Verify World.
    /// </summary>
    public static class WorldVerifier
    {
        private class Report
        {
            public readonly List<string> Fails = new List<string>();
            public readonly List<string> Warns = new List<string>();
            public int Passed;
            public void Check(bool ok, string what) { if (ok) Passed++; else Fails.Add(what); }
            public void Warn(bool ok, string what) { if (ok) Passed++; else Warns.Add(what); }
        }

        [MenuItem("Subject 22/Verify World", false, 200)]
        public static void VerifyFromMenu()
        {
            var text = Run(out bool ok);
            EditorUtility.DisplayDialog(ok ? "World OK" : "World has problems", text.Length > 1500 ? text.Substring(0, 1500) + "\n... (full report in Console)" : text, "OK");
        }

        /// <summary>Runs every check, logs the report, returns it. ok = no failures.</summary>
        public static string Run(out bool ok)
        {
            Physics.SyncTransforms();
            var r = new Report();

            CheckTerrain(r);
            CheckCave(r);
            CheckBunkers(r);
            CheckIsland2AndBridge(r);
            CheckLandmarks(r);
            CheckProps(r);
            CheckDressing(r);

            var sb = new StringBuilder();
            sb.AppendLine($"Passed {r.Passed}, failed {r.Fails.Count}, warnings {r.Warns.Count}");
            foreach (var f in r.Fails) sb.AppendLine("FAIL: " + f);
            foreach (var w in r.Warns) sb.AppendLine("warn: " + w);
            ok = r.Fails.Count == 0;
            if (ok) Debug.Log("[World verify] " + sb); else Debug.LogError("[World verify] " + sb);
            return sb.ToString();
        }

        // ------------------------------------------------------------------

        private static bool Exists(string name) => GameObject.Find(name) != null;

        private static bool RayDown(Vector3 xz, float fromY, out RaycastHit hit, float dist = 400f)
            => Physics.Raycast(new Vector3(xz.x, fromY, xz.z), Vector3.down, out hit, dist, ~0, QueryTriggerInteraction.Ignore);

        private static void CheckTerrain(Report r)
        {
            var t1go = GameObject.Find("Terrain_Island01");
            r.Check(t1go != null, "Terrain_Island01 missing (run step 1)");
            if (t1go == null) return;
            var td = t1go.GetComponent<Terrain>().terrainData;

            int res = td.holesResolution;
            var holes = td.GetHoles(0, 0, res, res);
            int solid = 0; foreach (var h in holes) if (h) solid++;
            float ratio = solid / (float)(res * res);
            r.Check(ratio > 0.6f && ratio < 0.99f, $"terrain solid ratio {ratio:P0} (expected ~75%: island minus rim cut)");

            foreach (var p in new[] { WorldLayout.TownCenter + new Vector3(0f, 0f, 4f), WorldLayout.WoodsCenter, WorldLayout.HousingAreaCenter, WorldLayout.SummitCenter + new Vector3(0f, 0f, -20f) })
            {
                bool hit = RayDown(p, 300f, out var h);
                r.Check(hit && h.collider.gameObject == t1go, $"ground not solid at {p} (hit {(hit ? h.collider.name : "nothing")})");
            }
            r.Check(Exists("Underside_FloatingRockMesh_01"), "island 1 rock underside missing");
            r.Check(Exists("Water_GreatLake") && Exists("Water_RadioactivePond"), "lake / pond water missing");
        }

        private static void CheckCave(Report r)
        {
            r.Check(Exists("Zone04_CavernSystem"), "cave missing (run step 2)");
            if (!Exists("Zone04_CavernSystem")) return;

            // Every tunnel node: floor underfoot and a rock ceiling overhead, both cave mesh.
            void Tunnel(string label, CaveNode[] nodes)
            {
                for (int i = 0; i < nodes.Length; i++)
                {
                    var n = nodes[i];
                    var eye = new Vector3(n.p.x, n.p.y + Mathf.Min(0.9f, n.CeilingY - n.p.y - 0.2f), n.p.z);
                    bool floor = Physics.Raycast(eye, Vector3.down, out var fh, 3f, ~0, QueryTriggerInteraction.Ignore);
                    r.Check(floor && Mathf.Abs(fh.point.y - n.p.y) < 1.2f, $"{label}[{i}] no floor under {n.p}");
                    bool mouth = (label == "entry" && i == 0) || (label == "exit" && i == nodes.Length - 1);
                    if (mouth) continue;
                    bool roof = Physics.Raycast(eye, Vector3.up, out var ch, 12f, ~0, QueryTriggerInteraction.Ignore);
                    r.Check(roof && ch.collider.name.StartsWith("Cave_"), $"{label}[{i}] ceiling is not cave rock at {n.p} (hit {(roof ? ch.collider.name : "sky")})");
                    r.Check(!roof || ch.point.y - n.p.y > 0.95f, $"{label}[{i}] head room only {(roof ? ch.point.y - n.p.y : 0f):F2} m at {n.p}");
                }
            }
            Tunnel("entry", WorldLayout.CaveEntry);
            Tunnel("main", WorldLayout.CaveMainPath);
            Tunnel("shortcut", WorldLayout.CaveShortcut);
            Tunnel("exit", WorldLayout.CaveExit);

            // Mouths: dropping in from above lands near the tunnel floor, not on a buried hill.
            foreach (var (name, inner, m) in new[] {
                ("entrance", WorldLayout.CaveEntry[1].p, WorldLayout.CaveEntry[0].p),
                ("exit", WorldLayout.CaveExit[1].p, WorldLayout.CaveExit[2].p) })
            {
                Vector3 outward = m - inner; outward.y = 0f; outward.Normalize();
                // 3 m outside the mouth: open ground at floor level, not a buried hill.
                var outside = m + outward * 3f;
                bool hit = RayDown(outside, m.y + 4f, out var h, 10f);
                r.Check(hit && Mathf.Abs(h.point.y - m.y) < 1.5f, $"cave {name}: ground outside the mouth at {(hit ? h.point.y : -999f):F1}, floor {m.y:F1}");
                // Just inside the mouth: walkable floor (no gap between terrain and tunnel).
                var inside = m - outward * 1.0f;
                bool f = Physics.Raycast(inside + Vector3.up * 1.2f, Vector3.down, out var fh, 3f, ~0, QueryTriggerInteraction.Ignore);
                r.Check(f && Mathf.Abs(fh.point.y - m.y) < 1f, $"cave {name}: gap in the floor just inside the mouth");
                // Headroom at the opening (nothing blocking the doorway).
                bool block = Physics.Raycast(outside + Vector3.up * 1.6f, -outward, out var bh, 5f, ~0, QueryTriggerInteraction.Ignore);
                r.Check(!block || bh.collider.name.StartsWith("Cave_"), $"cave {name}: doorway blocked by {(block ? bh.collider.name : "")}");
            }

            // Routes stay apart: no main-route node within 6 m of a shortcut node (except the shared chambers).
            var M = WorldLayout.CaveMainPath; var S = WorldLayout.CaveShortcut;
            float minSep = float.MaxValue;
            for (int i = 1; i < M.Length - 1; i++)
                for (int j = 1; j < S.Length - 1; j++)
                    minSep = Mathf.Min(minSep, Vector2.Distance(new Vector2(M[i].p.x, M[i].p.z), new Vector2(S[j].p.x, S[j].p.z)));
            r.Check(minSep > 8f, $"main route and shortcut only {minSep:F1} m apart (tunnels overlap)");

            var blocker = GameObject.Find("Shortcut_RubbleBlocker_ActIII");
            r.Check(blocker != null && blocker.activeSelf, "Act III shortcut rubble blocker missing/disabled");
            var flood = GameObject.Find("Water_Bodies")?.transform.Find("FloodWater_Cave_ActV");
            r.Check(flood != null && !flood.gameObject.activeSelf, "Act V cave flood plane missing or already enabled");
            var stones = GameObject.Find("RadPond_SteppingStones");
            r.Check(stones != null && stones.transform.childCount >= 6, "radioactive pond stepping stones missing");
        }

        private static void CheckBunkers(Report r)
        {
            r.Check(Exists("Zone01_StartingBunker"), "starting bunker missing (run step 2)");
            r.Check(Exists("Prop_WarRadio"), "starting bunker war radio slot missing");
            var t = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            if (t == null) return;
            var td = t.terrainData;
            foreach (var (name, hatch) in new[] { ("starting bunker", WorldLayout.BunkerHatchWorld), ("church bunker", WorldLayout.ChurchBunkerHatch) })
            {
                int res = td.holesResolution;
                int hx = Mathf.FloorToInt((hatch.x - t.transform.position.x) / td.size.x * res);
                int hz = Mathf.FloorToInt((hatch.z - t.transform.position.z) / td.size.z * res);
                bool open = hx >= 0 && hz >= 0 && hx < res && hz < res && !td.GetHoles(hx, hz, 1, 1)[0, 0];
                r.Check(open, $"{name} hatch is not cut through the terrain");
            }
            r.Check(Exists("Zone06_ChurchBunker_Campsite3"), "church bunker missing (run step 4)");
            r.Check(Exists("Corridor_Lights_PoweredByCable"), "church bunker corridor lights missing");
        }

        private static void CheckIsland2AndBridge(Report r)
        {
            var t2 = GameObject.Find("Terrain_Island02");
            r.Check(t2 != null, "Terrain_Island02 missing (run step 3)");
            r.Check(Exists("Underside_FloatingRockMesh_02"), "your island 2 rock cone is missing (restore it from git)");
            r.Check(Exists("Zone09_LighthouseCompound") && Exists("Zone08_AbandonedPort"), "lighthouse / port missing");
            r.Check(Exists("Distant_Lighthouse_Beacon"), "island 3 beacon missing");
            if (t2 != null)
            {
                bool hit = RayDown(WorldLayout.Island2Center, 300f, out var h);
                r.Check(hit, "island 2 ground not solid at its centre");
            }

            var br = GameObject.Find("Bridge_OrganizerAsset_PLACEHOLDER");
            r.Check(br != null, "bridge missing (run step 3)");
            if (br == null) return;
            var deck = br.transform.Find("Deck");
            float len = deck.localScale.z;
            r.Check(len > 8f && len < 40f, $"bridge deck is {len:F1} m (expected ~15-30 m: island 2 rim to island 1 rim)");
            float pitch = Mathf.Abs(Mathf.DeltaAngle(0f, br.transform.eulerAngles.x));
            r.Check(pitch < 12f, $"bridge slope {pitch:F1} deg is too steep");
            // Both ends must land on ground: look for island terrain within 2 m below the deck end.
            foreach (var sgn in new[] { -1f, 1f })
            {
                var end = br.transform.TransformPoint(new Vector3(0f, 0f, sgn * (len * 0.5f - 1.5f)));
                bool onGround = false;
                foreach (var h in Physics.RaycastAll(end + Vector3.up * 2f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
                    if (h.collider.GetComponent<TerrainCollider>() != null) onGround = true;
                r.Check(onGround, $"bridge end at {end} does not rest on an island");
            }
        }

        private static void CheckLandmarks(Report r)
        {
            string[] groups = {
                "Zone02_Town_Buildings", "ClockBuilding_2Storey", "Zone03_AbandonedCamp", "Campsite2_RockShelter",
                "Dock_Boat_Lantern", "Zone06_Church", "Church_Graveyard", "Waterfall_And_Descent", "Zone07_Housing_Buildings",
                "OrganizerLootBoxes_CrowbarT2"
            };
            foreach (var g in groups) r.Check(Exists(g), $"{g} missing (run step 4)");

            // Buildings sit on the ground (no floating, no buried doors).
            foreach (var n in new[] { "ClockBuilding_2Storey", "Zone06_Church", "House_Large_GlassBox" })
            {
                var go = GameObject.Find(n);
                if (go == null) continue;
                bool hit = RayDown(go.transform.position, go.transform.position.y + 0.5f, out var h, 3f);
                r.Warn(hit, $"{n} is not standing on anything");
            }
        }

        private static void CheckDressing(Report r)
        {
            if (!PrefabDressing.PackPresent) { r.Warn(false, "Flooded Grounds not imported - buildings stay grey-box"); return; }
            string[] slots = { "ClockBuilding_2Storey", "Ruin_A", "Ruin_B", "Ruin_C", "Ruin_D", "Ruin_E",
                               "House_Large_GlassBox", "House_B", "House_C", "House_D", "Zone06_Church", "Zone09_LighthouseCompound" };
            foreach (var n in slots)
            {
                var slot = GameObject.Find(n);
                if (slot == null) continue;
                Transform model = null;
                foreach (Transform c in slot.transform) if (c.name.StartsWith("Model_")) model = c;
                r.Check(model != null, $"{n} was not dressed with an asset-pack building");
                if (model == null) continue;
                var b = PrefabDressing.Bounds(model.gameObject);
                // Not floating: something solid just under each footprint corner.
                int grounded = 0;
                foreach (var dx in new[] { -0.4f, 0.4f })
                    foreach (var dz in new[] { -0.4f, 0.4f })
                    {
                        var p = new Vector3(b.center.x + b.size.x * dx, b.min.y + 1.5f, b.center.z + b.size.z * dz);
                        if (Physics.Raycast(p, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore)) grounded++;
                    }
                r.Check(grounded >= 3, $"{n}: building looks like it is floating or hanging off a slope ({grounded}/4 corners grounded)");
            }
            // Buildings don't overlap each other, and nothing sits on the town street.
            var boxes = new List<(string, Bounds)>();
            foreach (var n in slots)
            {
                var slot = GameObject.Find(n);
                if (slot == null) continue;
                foreach (Transform c in slot.transform) if (c.name.StartsWith("Model_")) boxes.Add((n, PrefabDressing.Bounds(c.gameObject)));
            }
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    var a = boxes[i].Item2; var b2 = boxes[j].Item2;
                    bool overlap = a.min.x < b2.max.x - 0.5f && b2.min.x < a.max.x - 0.5f && a.min.z < b2.max.z - 0.5f && b2.min.z < a.max.z - 0.5f;
                    r.Check(!overlap, $"buildings overlap: {boxes[i].Item1} and {boxes[j].Item1}");
                }
            var tcz = WorldLayout.TownCenter.z;
            foreach (var (n, bb) in boxes)
                if (n.StartsWith("Ruin_") || n.StartsWith("Clock"))
                    r.Check(bb.min.z > tcz + 4.5f || bb.max.z < tcz - 4.5f, $"{n} sits on the town street");

            // Act I clock + metal box ended up on an upper floor inside the clock building.
            var clock = GameObject.Find("ClockBuilding_2Storey");
            var clockMarker = GameObject.Find("Prop_WallClock_2Batteries");
            if (clock != null && clockMarker != null)
            {
                float up = clockMarker.transform.position.y - clock.transform.position.y;
                r.Check(up > 2f, $"wall clock is {up:F1} m above the street (should be on the upper floor)");
                bool roof = Physics.Raycast(clockMarker.transform.position + Vector3.up * 0.5f, Vector3.up, 20f);
                r.Warn(roof, "wall clock spot has no roof/ceiling above it");
            }
            // No pink: every material on a dressed model uses a URP shader.
            int bad = 0; string example = "";
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                foreach (var mat in mr.sharedMaterials)
                    if (mat != null && mat.shader != null && !mat.shader.name.StartsWith("Universal Render Pipeline") && !mat.shader.name.StartsWith("Shader Graphs") && !mat.shader.name.Contains("Terrain"))
                    { bad++; if (example == "") example = $"{mr.name} ({mat.name}: {mat.shader.name})"; }
            }
            r.Check(bad == 0, $"{bad} visible renderers use non-URP materials (pink), e.g. {example}");
            r.Check(GameObject.Find("Antenna_ActII_Repair") != null, "Act II antenna missing next to the starting bunker");
        }

        private static void CheckProps(Report r)
        {
            var chain = GameObject.Find("OrganizerBridge_Model");
            r.Check(chain != null, "organizer bridge model not placed (run step 5)");
            if (chain != null) r.Check(chain.transform.childCount >= 1 && chain.transform.childCount <= 4, $"bridge uses {chain.transform.childCount} segments (expected 2-3)");

            var slots = GameObject.Find("OrganizerLootBoxes_CrowbarT2");
            if (slots != null)
            {
                int boxes = 0, crates = 0;
                foreach (Transform c in slots.transform) { if (c.name.StartsWith("LootCrate")) crates++; else boxes++; }
                r.Check(crates == boxes && boxes >= 12, $"loot crates {crates} for {boxes} slots (expected one each, 12-15 slots)");
            }
            r.Check(Exists("MilitaryRadio_Model"), "military radio model not placed (run step 5)");
            r.Check(Exists("ConnectorCable_Model"), "connector cable model not placed (run step 5)");
        }
    }
}
