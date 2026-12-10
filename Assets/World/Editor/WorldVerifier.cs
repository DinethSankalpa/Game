using System.Linq;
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
            TerrainPaintKeeper.RefreshColliders();   // after terrain edits in the editor, a collider can lose its ground
            Physics.SyncTransforms();
            var r = new Report();

            CheckTerrain(r);
            CheckMountainAccess(r);
            CheckMountainFeatures(r);
            CheckCave(r);
            CheckBunkers(r);
            CheckIsland2AndBridge(r);
            CheckIsland3(r);
            CheckLandmarks(r);
            CheckProps(r);
            CheckDressing(r);
            CheckPopulation(r);
            CheckPlayable(r);
            CheckDescent(r);
            CheckActGates(r);
            CheckBoat(r);
            CheckHandLights(r);
            CheckLakeTrinkets(r);
            CheckMapAndTravel(r);
            CheckCombat(r);
            CheckProgress(r);
            CheckEagles(r);
            CheckLegs(r);
            CheckBowAndDeath(r);
            CheckCrafting(r);
            CheckPlaytestFixes(r);
            CheckAmbientLife(r);
            CheckAssetPass(r);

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

        // F1-F3, A1, A2: the player can fight with the GDD weapon table; every creature can fight back, readably, and move.
        private static void CheckCombat(Report r)
        {
            var player = Object.FindAnyObjectByType<Subject22.Combat.PlayerCombat>();
            r.Check(player != null, "the player has no PlayerCombat (run step 8)");
            if (player != null)
            {
                foreach (var (item, light, heavy, _, _) in PlayableBuilder.WeaponTable)
                {
                    bool found = false;
                    foreach (var w in player.Weapons)
                        if (w.item != null && w.item.name == item)
                        {
                            found = true;
                            r.Check(Mathf.Approximately(w.light, light) && Mathf.Approximately(w.heavy, heavy),
                                    $"{item} does {w.light}/{w.heavy}, the GDD says {light}/{heavy}");
                            r.Check(w.reach >= 1.6f && w.reach <= 3.2f, $"{item} reaches {w.reach} m (1.6-3.2 m expected)");
                        }
                    r.Check(found, $"the player can't fight with the {item} (item asset missing?)");
                }
            }

            foreach (var kv in PlayableBuilder.CreatureTable)
            {
                var go = GameObject.Find(kv.Key);
                if (go == null) continue;   // reported by the creature checks above
                var c = go.GetComponent<Subject22.Combat.Creature>();
                r.Check(c != null, $"{kv.Key} can't fight: no Creature (run step 8)");
                if (c == null) continue;
                var box = go.GetComponent<BoxCollider>();
                r.Check(box != null && !box.isTrigger && box.bounds.size.y > 0.5f, $"{kv.Key} has no solid body to hit");
                // The body box must match the animal (a box much bigger than the mesh gives it a long reach and aura).
                if (box != null && PopulateBuilder.CreatureHeights.TryGetValue(kv.Key, out float tall))
                    r.Check(box.bounds.size.y < tall * 1.3f, $"{kv.Key}'s body box is {box.bounds.size.y:0.0} m tall for a {tall:0.0} m animal");
                r.Check(Mathf.Approximately(c.MaxHealth, kv.Value.health), $"{kv.Key} has {c.MaxHealth} HP, the GDD says {kv.Value.health}");
                r.Check(c.Moves.Count > 0, $"{kv.Key} has no attacks");
                bool red = false, yellow = false;
                foreach (var m in c.Moves)
                {
                    if (m.telegraph == Subject22.Combat.Telegraph.Red) red = true; else yellow = true;
                    // F3: the highlight has to show long enough to react to.
                    r.Check(m.windup >= 0.45f && m.damage > 0f && m.range > 0f, $"{kv.Key} {m.name}: wind-up {m.windup:0.00} s is too short to react to, or it does no damage");
                }
                r.Check(red, $"{kv.Key} has no red (dodge-only) attack (A2)");
                if (kv.Key.Contains("Wolf") || kv.Key.Contains("Bear")) r.Check(yellow, $"{kv.Key} has no yellow (parryable) attack (A2)");

                // It can move: open ground round it in at least three directions.
                var b = box != null ? box.bounds : new Bounds(go.transform.position, Vector3.one);
                var why = new List<string>();
                int open = PlayableBuilder.OpenSides(b, box, why);
                r.Check(open >= 3, $"{kv.Key} has open ground on only {open}/8 sides (body {b.size.x:0.0} x {b.size.y:0.0} x {b.size.z:0.0} m, feet at y {b.min.y:0.0}, " +
                                   $"root at y {go.transform.position.y:0.0}, scale {go.transform.lossyScale.x:0.00}): {string.Join(", ", why)}");
            }
        }

        // U2, M1, M2: named areas cover the places you can stand, campsites are safe to arrive at, the map covers both.
        /// <summary>A3: every four-legged creature has LegMotion and a way to move its legs (leg bones, or a readable mesh).</summary>
        private static void CheckLegs(Report r)
        {
            foreach (var path in Subject22.World.PlayableBuilder.BentLegModels)
            {
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                r.Check(mi == null || mi.isReadable, $"{path} isn't Read/Write enabled, so its legs can't move (tick Read/Write in its import settings)");
            }
            foreach (var c in Object.FindObjectsByType<Subject22.Combat.Creature>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                r.Check(c.GetComponent<Subject22.Combat.LegMotion>() != null, $"{c.name} has no LegMotion (run step 8)");
                string how = Subject22.Combat.LegMotion.Describe(c.gameObject, c.ModelRotation);
                r.Check(how == "bones" || how == "mesh", $"{c.name}: its legs can't move ({how})");
            }
        }

        /// <summary>I4: the GDD recipes on the player, and a reachable crafting toolbox at every campsite.</summary>
        /// <summary>The 8 Dec playtest fixes: the clock beat, the teleports, the church bunker power, quick and long loot.</summary>
        private static void CheckPlaytestFixes(Report r)
        {
            // The clock: picked up, then its batteries come out (no battery pickup lying on the floor).
            var clock = GameObject.Find("Prop_WallClock_2Batteries");
            r.Check(clock != null, "Prop_WallClock_2Batteries missing (run steps 4 and 6)");
            if (clock != null)
            {
                var beat = clock.GetComponent<Subject22.Story.ClockBeat>();
                r.Check(beat != null, "the clock has no ClockBeat (pick up, close-up, take the batteries out) - run step 8");
                if (beat != null) r.Check(beat.Battery != null && beat.Model != null, "ClockBeat has no battery item or no clock model");
                if (beat != null && beat.Model != null && beat.Model.name == "PickupModel")
                {
                    r.Check(beat.Model.Find("Clock_Dial") != null, "the Act I clock has no dial disc on its face (play-test: the dial was a small ellipse, run step 8)");
                    r.Check(beat.Model.Find("Clock_BatteryBox") != null, "the Act I clock has no battery box on its back (run step 8)");
                }
                r.Check(clock.GetComponentInChildren<Subject22.Items.Pickup>(true) == null, "the clock is still a plain battery pickup");
                r.Check(GameObject.Find("Clock_Rubble") != null, "no rubble round the clock");
            }

            // Teleports: each lands on ground with room to stand; the church bunker one inside the room, under its ceiling.
            var tools = Object.FindAnyObjectByType<Subject22.Player.PlayerDevTools>();
            if (tools != null)
            {
                bool bunker = false;
                foreach (var d in tools.Destinations)
                {
                    var at = d.position;
                    bool ground = Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var g, 2.5f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                    r.Check(ground, $"teleport '{d.label}' has no ground under it ({at:F0})");
                    if (!d.label.Contains("church bunker")) continue;
                    bunker = true;
                    bool ceiling = Physics.Raycast(at + Vector3.up * 0.5f, Vector3.up, 5f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                    r.Check(ceiling, $"teleport '{d.label}' lands with no ceiling over it: on top of the bunker, not inside ({at:F0})");
                    r.Check(at.y < WorldLayout.ChurchBunkerHatch.y - 2f, $"teleport '{d.label}' is at y {at.y:0.0}, above the bunker room (hatch ground {WorldLayout.ChurchBunkerHatch.y:0})");
                }
                r.Check(bunker, "no teleport into the church bunker");
            }

            // The church bunker is dark until the generator runs and the electric box is wired.
            var power = Object.FindAnyObjectByType<Subject22.World.BunkerPower>();
            r.Check(power != null, "the church bunker has no BunkerPower (lights off until powered) - run step 8");
            if (power != null) r.Check(power.ElectricBox != null, "BunkerPower has no electric box");
            var gen = GameObject.Find("Interact_CableConnector");
            r.Check(gen != null && gen.GetComponent<Subject22.Interaction.Interactable>() != null, "the church bunker generator can't be started");

            // Quick loot for ordinary things, a long press for what the story needs.
            int crates = 0, slowCrates = 0;
            foreach (var p in Object.FindObjectsByType<Subject22.Items.Pickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (p.name.StartsWith("OrganizerLootBox") || (p.transform.parent != null && p.transform.parent.name.StartsWith("OrganizerLootBox")))
                { crates++; if (p.HoldDuration > 0f) slowCrates++; }
                if (p.name == "Loot_Bag_5Scrap_15Wires" || p.name == "Pickup_Crowbar_T1")
                    // Hold times were halved (PR #27: story loot 1.5 s -> 0.75 s); still a held press, not a tap.
                    r.Check(p.HoldDuration >= 0.5f, $"{p.name} is story loot: it should be a long press of E (held {p.HoldDuration:0.##} s, needs 0.5 s or more)");
            }
            r.Check(slowCrates == 0, $"{slowCrates} of {crates} loot crates still need E held (ordinary loot is a tap)");
            // Batteries are rare: only the story's battery spots give them, never ordinary loot or a creature's drop.
            var batterySpots = new[] { "Loot_2Batteries_Tape_Wires", "Crate_10_Batteries" };
            foreach (var p in Object.FindObjectsByType<Subject22.Items.Pickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (System.Array.IndexOf(batterySpots, p.name) < 0)
                    foreach (var a in p.Items)
                        r.Check(a.item == null || a.item.Id != "battery", $"{p.name} gives a battery (batteries only come from the story's battery spots)");
            foreach (var cr in Object.FindObjectsByType<Subject22.Combat.Creature>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var a in cr.LootTable)
                    r.Check(a.item == null || a.item.Id != "battery", $"{cr.name} drops a battery");
            bool squeeze = false;
            foreach (var c in Subject22.UI.TutorialCards.Cards) if (c.id == "squeeze") squeeze = true;
            r.Check(squeeze, "no tutorial card for going prone through the cave's tight gap");
            // The tight gap is crawl-only: a crouching body (1.0 m) hits its ceiling, a crawling one (0.6 m) passes (play-test).
            {
                var M = WorldLayout.CaveMainPath;
                var mid = Vector3.Lerp(M[4].p, M[5].p, 0.5f);
                const float rad = 0.3f;
                bool crouchBlocked = Physics.CheckCapsule(mid + Vector3.up * (rad + 0.05f), mid + Vector3.up * (1.0f - rad), rad, ~0, QueryTriggerInteraction.Ignore);
                bool crawlFree = !Physics.CheckCapsule(mid + Vector3.up * (rad + 0.05f), mid + Vector3.up * (0.6f - rad), rad * 0.95f, ~0, QueryTriggerInteraction.Ignore);
                r.Check(crouchBlocked, "the cave's tight gap lets a crouching player through (run step 8)");
                r.Check(crawlFree, "the cave's tight gap blocks a crawling player");
                r.Check(GameObject.Find("CrawlGap_Hint_In") != null, "no 'press Z to crawl' hint before the cave's tight gap (run step 8)");
            }
        }

        private static void CheckCrafting(Report r)
        {
            var crafting = Object.FindAnyObjectByType<Subject22.Items.Crafting>(FindObjectsInactive.Include);
            r.Check(crafting != null, "the player has no Crafting (run step 8)");
            if (crafting != null)
            {
                foreach (var t in Subject22.World.PlayableBuilder.RecipeTable)
                {
                    bool found = false;
                    foreach (var rec in crafting.Recipes)
                    {
                        if (rec.id != t.id) continue;
                        found = true;
                        r.Check(rec.output != null && rec.output.name == t.output && rec.outputCount == t.count && rec.minLevel == t.level,
                                $"recipe {t.id}: makes {rec.outputCount} {(rec.output ? rec.output.name : "nothing")} at level {rec.minLevel}, the table says {t.count} {t.output} at level {t.level}");
                        r.Check(rec.inputs != null && rec.inputs.Count == t.inputs.Length, $"recipe {t.id}: an input item is missing (Assets/_Project/Data/Items)");
                    }
                    r.Check(found, $"recipe {t.id} is missing on the player (an item asset missing?)");
                }
            }
            var camps = Object.FindObjectsByType<Subject22.World.FastTravelPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var stations = Object.FindObjectsByType<Subject22.Items.CraftingStation>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            r.Check(stations.Length == camps.Length, $"{stations.Length} crafting stations for {camps.Length} campsites (step 8 couldn't find room by one?)");
            foreach (var st in stations)
            {
                var col = st.GetComponentInChildren<Collider>();
                r.Check(col != null && !col.isTrigger, $"{st.name} has no solid collider, so E can't reach it");
                bool floor = Physics.Raycast(st.transform.position + Vector3.up * 0.05f, Vector3.down, 0.4f, ~0, QueryTriggerInteraction.Ignore);
                r.Check(floor, $"{st.name} at {st.transform.position:F1} isn't standing on a floor");
            }
        }

        /// <summary>F4, F5: the bow with GDD damage and its arrows, the hit reactions and the death screen.</summary>
        private static void CheckBowAndDeath(Report r)
        {
            var player = Object.FindAnyObjectByType<Subject22.Combat.PlayerCombat>(FindObjectsInactive.Include);
            if (player == null) return;   // CheckCombat already failed
            var bow = player.GetComponent<Subject22.Combat.PlayerBow>();
            r.Check(bow != null, "the player has no PlayerBow (run step 8)");
            if (bow != null)
            {
                r.Check(bow.ArrowItem != null, "the bow has no Arrow item (Assets/_Project/Data/Items/Arrow.asset missing?)");
                foreach (var (item, damage, head) in Subject22.World.PlayableBuilder.BowTable)
                {
                    bool found = false;
                    foreach (var b in bow.Bows)
                        if (b.item != null && b.item.name == item)
                        {
                            found = true;
                            r.Check(Mathf.Approximately(b.damage, damage) && Mathf.Approximately(b.damage * b.headMultiplier, damage * head),
                                    $"{item}: {b.damage} body / {b.damage * b.headMultiplier} head, the GDD says {damage} / {damage * head}");
                        }
                    r.Check(found, $"the player can't shoot the {item} (item asset missing?)");
                }
                r.Check(GameObject.Find("MakeshiftBow_Model") == null || bow.Bows.Count > 0, "the bow lies in the world but can't be used");
            }
            r.Check(player.GetComponent<Subject22.Combat.PlayerHitReaction>() != null, "the player has no PlayerHitReaction (run step 8)");
            r.Check(player.GetComponent<Subject22.UI.DeathScreen>() != null, "the player has no DeathScreen (run step 8)");
        }

        /// <summary>A7: bird flocks, fish schools in water at least a metre deep, and the Act I rat scare.</summary>
        private static void CheckAmbientLife(Report r)
        {
            var root = GameObject.Find(Subject22.World.PlayableBuilder.AmbientRoot);
            r.Check(root != null, $"{Subject22.World.PlayableBuilder.AmbientRoot} is missing (run step 8)");
            if (root == null) return;
            var flocks = root.GetComponentsInChildren<Subject22.World.BirdFlock>(true);
            r.Check(flocks.Length == Subject22.World.PlayableBuilder.FlockTable.Length,
                    $"{flocks.Length} bird flocks, {Subject22.World.PlayableBuilder.FlockTable.Length} expected");
            var fish = root.GetComponentsInChildren<Subject22.World.FishSchool>(true);
            r.Check(fish.Length >= 2, $"only {fish.Length} fish schools: the lake spots are too shallow (see lakeSpots in PlayableBuilder.AddAmbientLife)");
            foreach (var f in fish)
            {
                var p = f.transform.position;
                bool deep = !Physics.Raycast(p + Vector3.down * 0.05f, Vector3.down, out var hit, 1f, ~0, QueryTriggerInteraction.Ignore);
                r.Check(deep, $"{f.name} at {p:F0} is in water under a metre deep (hit {(hit.collider ? hit.collider.name : "")})");
            }
            var rats = root.GetComponentInChildren<Subject22.World.RatScare>(true);
            r.Check(rats != null, "no Act I rat scare (Trigger_Rats_GroundFloor missing? run step 6, then 8)");
            if (rats != null)
            {
                bool floor = Physics.Raycast(rats.transform.position + Vector3.up * 0.3f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore);
                r.Check(floor, $"the rat scare at {rats.transform.position:F1} isn't on a floor");
            }
        }

        /// <summary>A4: an eagle over each eagle marker, with GDD health, a readable (flappable) mesh and room to fly.</summary>
        private static void CheckEagles(Report r)
        {
            var importer = AssetImporter.GetAtPath("Assets/Characters/Eagle/Eagle.obj") as ModelImporter;
            r.Check(importer != null, "the eagle model Assets/Characters/Eagle/Eagle.obj is missing");
            if (importer != null) r.Check(importer.isReadable, "the eagle model isn't Read/Write enabled, so its wings can't flap (tick Read/Write in its import settings)");
            var flags = new HashSet<string>();
            foreach (var (marker, name, act, flag) in Subject22.World.PlayableBuilder.EagleTable)
            {
                var go = GameObject.Find(name);
                r.Check(go != null, $"{name} is missing over {marker} (run step 8)");
                if (go == null) continue;
                var e = go.GetComponent<Subject22.Combat.Eagle>();
                r.Check(e != null, $"{name} has no Eagle component");
                if (e == null) continue;
                r.Check(Mathf.Approximately(e.MaxHealth, 100f), $"{name}: health {e.MaxHealth}, the GDD says 100");
                r.Check(e.ActiveFromAct == act && e.KilledFlag == flag, $"{name}: act {e.ActiveFromAct} / flag '{e.KilledFlag}', expected act {act} / '{flag}'");
                r.Check(flags.Add(e.KilledFlag), $"two eagles set '{e.KilledFlag}'");
                r.Check(e.WindupSeconds >= 0.45f, $"{name}: a {e.WindupSeconds:0.00} s wind-up is too short to react to");
                var mf = go.GetComponentInChildren<MeshFilter>();
                r.Check(mf != null && mf.sharedMesh != null, $"{name} has no mesh");
                if (mf != null && mf.sharedMesh != null)
                {
                    // The wingspan: the mesh's width (x) at the model's scale, whichever way the eagle faces.
                    float span = mf.sharedMesh.bounds.size.x * Mathf.Abs(mf.transform.lossyScale.x);
                    float span0 = Subject22.World.PlayableBuilder.EagleWingspan;
                    r.Check(span > span0 * 0.8f && span < span0 * 1.25f, $"{name}: wingspan {span:0.0} m, expected {span0} m");
                }
                foreach (var c in go.GetComponentsInChildren<Collider>())
                    r.Check(!c.enabled, $"{name}: its body box is on in the editor, where it gets in the way of ground checks (run step 8)");
                // Room to circle: nothing solid within a few metres of where it soars.
                var soar = go.transform.position;
                r.Warn(!Physics.CheckSphere(soar, 3f, ~0, QueryTriggerInteraction.Ignore), $"{name}: something solid where it soars ({soar:F0})");
            }
        }

        /// <summary>U3 and S4: the GDD level curve, the XP tables, and every objective's target and condition.</summary>
        private static void CheckProgress(Report r)
        {
            var fpc = Object.FindAnyObjectByType<Subject22.Player.FirstPersonController>();
            r.Check(fpc != null && fpc.GetComponent<Subject22.Progress.Experience>() != null, "the player has no Experience (XP, U3; run step 8)");
            r.Check(fpc != null && fpc.GetComponent<Subject22.Progress.Objectives>() != null, "the player has no Objectives (objective HUD, S4; run step 8)");
            if (fpc != null) r.Check(fpc.GetComponents<Subject22.Player.Survivor>().Length == 1, "the player has more than one Survivor");

            // GDD 3.3 leveling curve.
            float[] gdd = { 100f, 120f, 140f, 180f, 200f, 220f, 250f };
            for (int l = 1; l <= gdd.Length; l++)
                r.Check(Mathf.Approximately(Subject22.Player.Survivor.MaxFor(l), gdd[l - 1]),
                        $"level {l} max health/stamina is {Subject22.Player.Survivor.MaxFor(l)}, the GDD says {gdd[l - 1]}");
            var xp = Subject22.Progress.Experience.LevelXp;
            r.Check(xp.Length == Subject22.Progress.Experience.MaxLevel && xp[0] == 0, "the XP table needs one entry per level, starting at 0");
            for (int i = 1; i < xp.Length; i++) r.Check(xp[i] > xp[i - 1], $"XP for level {i + 1} isn't above level {i}");
            var milestoneLevels = new HashSet<int>();
            foreach (var m in Subject22.Progress.Experience.Milestones) r.Check(milestoneLevels.Add(m.level), $"two milestones for level {m.level}");
            for (int l = 2; l <= 7; l++) r.Check(milestoneLevels.Contains(l), $"no GDD milestone brings level {l}");

            // Objective targets: every one must be in the scene (pickups may be hidden, so inactive ones count).
            var names = new HashSet<string>();
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(t)) names.Add(t.name);
            var creatures = new HashSet<string>();
            foreach (var c in Object.FindObjectsByType<Subject22.Combat.Creature>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!string.IsNullOrEmpty(c.KilledFlag)) creatures.Add(c.KilledFlag);
            foreach (var e in Object.FindObjectsByType<Subject22.Combat.Eagle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!string.IsNullOrEmpty(e.KilledFlag)) creatures.Add(e.KilledFlag);
            var items = new HashSet<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:ItemDefinition"))
            {
                var def = AssetDatabase.LoadAssetAtPath<Subject22.Items.ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (def != null) { items.Add(Norm(def.Id)); items.Add(Norm(def.name)); }
            }
            string Norm(string s) => (s ?? "").Replace("_", "").Replace(" ", "").ToLowerInvariant();

            var ids = new HashSet<string>();
            var acts = new HashSet<int>();
            int lastAct = 1;
            foreach (var s in Subject22.Progress.ObjectiveTable.Steps)
            {
                r.Check(ids.Add(s.id), $"two objectives share the id '{s.id}'");
                r.Check(s.act >= lastAct && s.act <= 7, $"objective {s.id} is out of act order (act {s.act})");
                lastAct = Mathf.Max(lastAct, s.act);
                acts.Add(s.act);
                r.Check(!string.IsNullOrWhiteSpace(s.text), $"objective {s.id} has no text");
                r.Check(names.Contains(s.target), $"objective {s.id} ('{s.text}'): its target '{s.target}' isn't in the scene");
                switch (s.kind)
                {
                    case Subject22.Progress.ObjectiveKind.Item:
                        r.Check(items.Contains(Norm(s.item)), $"objective {s.id}: there is no item '{s.item}'");
                        break;
                    case Subject22.Progress.ObjectiveKind.Flag:
                        r.Check(s.flags != null && s.flags.Length > 0, $"objective {s.id} waits for no flag");
                        break;
                    case Subject22.Progress.ObjectiveKind.Kill:
                        bool all = s.flags != null && s.flags.Length > 0;
                        if (all) foreach (var f in s.flags) all &= creatures.Contains(f);
                        r.Warn(all, $"objective {s.id} ('{s.text}'): no creature sets {string.Join(", ", s.flags ?? new string[0])} yet, so reaching '{s.target}' completes it");
                        break;
                    case Subject22.Progress.ObjectiveKind.Reach:
                        r.Check(s.radius >= 1.5f, $"objective {s.id}: reach radius {s.radius} m is too small to trigger");
                        break;
                }
            }
            for (int a = 1; a <= 7; a++) r.Check(acts.Contains(a), $"act {a} has no objectives");
        }

        private static void CheckMapAndTravel(Report r)
        {
            var areas = Object.FindObjectsByType<WorldArea>(FindObjectsSortMode.None);
            r.Check(areas.Length >= 15, $"{areas.Length} map areas, 18 expected (run step 8)");
            var ids = new HashSet<string>();
            foreach (var a in areas)
            {
                r.Check(ids.Add(a.Id), $"two map areas share the id '{a.Id}'");
                r.Check(!string.IsNullOrWhiteSpace(a.Title), $"map area {a.Id} has no title");
            }
            WorldArea AreaAt(Vector3 p)
            {
                WorldArea best = null;
                foreach (var a in areas) if (a.Contains(p) && (best == null || a.Radius < best.Radius)) best = a;
                return best;
            }
            void InArea(string what, Vector3 standing, string expectedId)
            {
                var a = AreaAt(standing + Vector3.up);
                r.Check(a != null && (expectedId == null || a.Id == expectedId),
                        $"standing at {what} is in map area '{(a != null ? a.Id : "none")}', expected '{expectedId ?? "any"}'");
            }
            foreach (var (marker, id) in new[] { ("Zone_CliffEdge_ActI_Reveal", "cliff_rim"), ("Zone02_AbandonedTown", "town"),
                                                 ("Camp_ActII", "camp"), ("Zone07_UnexploredHousing", "housing") })
            {
                var go = GameObject.Find(marker);
                if (go != null && RayDown(go.transform.position, 300f, out var hit)) InArea(marker, hit.point, id);
            }
            if (RayDown(WorldLayout.ChurchCenter + new Vector3(-12f, 0f, 0f), 300f, out var church)) InArea("the church door", church.point, "summit_church");
            InArea("cave chamber A", WorldLayout.CaveChamberA, "cave");
            InArea("cave chamber B", WorldLayout.CaveChamberB, "cave");
            var player = Object.FindAnyObjectByType<Subject22.Player.FirstPersonController>();
            if (player != null) InArea("the player's start", player.transform.position, "bunker");

            var camps = Object.FindObjectsByType<FastTravelPoint>(FindObjectsSortMode.None);
            r.Check(camps.Length >= 4, $"{camps.Length} fast travel camps, 4 expected (run step 8)");
            int unlockers = 0;
            foreach (var c in camps)
            {
                if (c.UnlocksFastTravel) unlockers++;
                var p = c.Arrival;
                bool floor = Physics.Raycast(p + Vector3.up * 1f, Vector3.down, out var f, 1.6f, ~0, QueryTriggerInteraction.Ignore);
                r.Check(floor, $"fast travel {c.Id}: nothing to stand on at the arrival point");
                // Underground (below the terrain there): it must be inside a room, with a ceiling above, not on top of
                // the ceiling slab inside the hill (B47: the church bunker arrival was on its roof).
                foreach (var terr in Terrain.activeTerrains)
                {
                    var tp = terr.transform.position; var ts = terr.terrainData.size;
                    if (p.x < tp.x || p.z < tp.z || p.x > tp.x + ts.x || p.z > tp.z + ts.z) continue;
                    if (p.y > terr.SampleHeight(p) + tp.y - 0.5f) continue;
                    bool ceiling = Physics.Raycast(p + Vector3.up * 0.3f, Vector3.up, out var up, 5f, ~0, QueryTriggerInteraction.Ignore) && !(up.collider is TerrainCollider);
                    r.Check(ceiling, $"fast travel {c.Id}: the arrival point is buried in the ground (no room ceiling above it)");
                }
                bool clear = true;
                foreach (var hitCol in Physics.OverlapCapsule(p + Vector3.up * 0.45f, p + Vector3.up * 1.45f, 0.3f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    if (!(hitCol is CharacterController)) clear = false;   // the player standing at the start is fine
                r.Check(clear, $"fast travel {c.Id}: the arrival point is inside something");
                r.Check(!WaterVolume.TryGetSurface(p + Vector3.up * 0.5f, out _), $"fast travel {c.Id}: arrives in deep water");
            }
            foreach (var (marker, id) in new[] { ("FastTravel_Campsite2", "rock_shelter"), ("FastTravel_Campsite3", "church_bunker"), ("Campsite4_Bedroll", "lighthouse") })
                if (Exists(marker))
                    r.Check(System.Array.Exists(camps, c => c.Id == id), $"fast travel {id}: no camp made at {marker} (no floor with headroom near it; see the step 8 log)");
            r.Check(unlockers == 1,$"{unlockers} campsites turn fast travel on, expected 1 (the church bunker)");

            var map = Object.FindAnyObjectByType<Subject22.UI.WorldMap>();
            r.Check(map != null && map.MapTexture != null, "the player's world map has no picture (run step 8)");
            if (map == null) return;
            bool OnMap(Vector3 p) => p.x > map.WorldMin.x && p.z > map.WorldMin.y &&
                                     p.x < map.WorldMin.x + map.WorldSize && p.z < map.WorldMin.y + map.WorldSize;
            foreach (var a in areas) r.Check(OnMap(a.transform.position), $"map area {a.Id} is off the map picture");
            foreach (var c in camps) r.Check(OnMap(c.Arrival), $"fast travel {c.Id} is off the map picture");
        }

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

        // ------------------------------------------------------------------
        // Mountain: only by boat; each stage linked only by its road or climb
        // ------------------------------------------------------------------
        private const float WalkStep = 0.9f;    // max rise per 1 m cell (~42 deg)

        private class WalkGrid
        {
            public int n; public float x0, z0, cell; public float[] h; public bool[] ok;
            public int Index(Vector3 p) => Mathf.Clamp(Mathf.RoundToInt((p.z - z0) / cell), 0, n - 1) * n + Mathf.Clamp(Mathf.RoundToInt((p.x - x0) / cell), 0, n - 1);
        }

        private static WalkGrid BuildWalkGrid(Terrain t)
        {
            var g = new WalkGrid { n = 600, x0 = -300f, z0 = -300f, cell = 1f };
            g.h = new float[g.n * g.n]; g.ok = new bool[g.n * g.n];
            float ty = t.transform.position.y;
            for (int iz = 0; iz < g.n; iz++)
                for (int ix = 0; ix < g.n; ix++)
                {
                    float x = g.x0 + ix * g.cell, z = g.z0 + iz * g.cell;
                    float h = t.SampleHeight(new Vector3(x, 0f, z)) + ty;
                    int i = iz * g.n + ix;
                    g.h[i] = h;
                    bool water = h < WorldLayout.GreatLakeWaterY + 0.3f && Island01Builder.WaterMask(x, z) > 0.3f;
                    g.ok[i] = !water && WorldLayout.IslandEdgeDistance(x, z) > 1f;
                }
            return g;
        }

        /// <summary>Flood fill on foot (no climbing, no swimming) from a point.</summary>
        private static bool[] Walk(WalkGrid g, Vector3 from)
        {
            var seen = new bool[g.n * g.n];
            int s = g.Index(from);
            // Snap to the nearest walkable cell within 3 m.
            if (!g.ok[s])
                for (int r = 1; r <= 3 && !g.ok[s]; r++)
                    for (int dz = -r; dz <= r; dz++) for (int dx = -r; dx <= r; dx++)
                    {
                        int c = s + dz * g.n + dx;
                        if (c >= 0 && c < g.ok.Length && g.ok[c]) { s = c; dz = r + 1; break; }
                    }
            if (!g.ok[s]) return seen;
            var q = new Queue<int>();
            q.Enqueue(s); seen[s] = true;
            int[] off = { 1, -1, g.n, -g.n };
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                int ix = i % g.n;
                foreach (var o in off)
                {
                    int j = i + o;
                    if (j < 0 || j >= seen.Length || seen[j] || !g.ok[j]) continue;
                    if ((o == 1 && ix == g.n - 1) || (o == -1 && ix == 0)) continue;
                    if (Mathf.Abs(g.h[j] - g.h[i]) > WalkStep) continue;
                    seen[j] = true; q.Enqueue(j);
                }
            }
            return seen;
        }

        private static Vector3 RampPoint(int i, bool end)
        {
            var c = WorldLayout.MountainCenter;
            var r = WorldLayout.MountainRamps[i];
            float ang = end ? r.w : r.y;
            float rr = Island01Builder.RampRadius(i, ang);
            float a = ang * Mathf.Deg2Rad;
            return new Vector3(c.x + Mathf.Cos(a) * rr, 0f, c.z + Mathf.Sin(a) * rr);
        }

        private static void CheckMountainAccess(Report r)
        {
            var t = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            if (t == null) return;
            var g = BuildWalkGrid(t);
            var summit = WorldLayout.SummitCenter + new Vector3(-12f, 0f, 0f);

            var fromDock = Walk(g, new Vector3(-2f, 0f, 104f));
            r.Check(fromDock[g.Index(new Vector3(-2f, 0f, 104f))], "dock shore isn't walkable ground");
            r.Check(fromDock[g.Index(WorldLayout.TownCenter)], "town not reachable on foot from the lake dock");
            r.Check(!fromDock[g.Index(summit)], "mountain summit is reachable ON FOOT from the dock - the moat leaks (step 1)");
            r.Check(!fromDock[g.Index(Island01Builder.BoatLandingPoint())], "mountain boat landing is reachable on foot - should need the boat (step 1)");
            var fromHousing = Walk(g, WorldLayout.HousingAreaCenter);
            r.Check(!fromHousing[g.Index(summit)], "mountain reachable on foot from the housing area (step 1)");

            // Stage 1: landing -> road A -> bench 1, and no further without climbing.
            var s1 = Walk(g, Island01Builder.BoatLandingPoint());
            r.Check(s1[g.Index(RampPoint(0, true))], "road A doesn't connect the boat landing to bench 1 (step 1)");
            r.Check(!s1[g.Index(RampPoint(1, false))], "bench 2 reachable without climb wall 1 (step 1)");
            // Stage 2: bench 2 -> road B -> bench 3, not bench 4.
            var s2 = Walk(g, RampPoint(1, false));
            r.Check(s2[g.Index(RampPoint(1, true))], "road B doesn't connect bench 2 to bench 3 (step 1)");
            r.Check(!s2[g.Index(RampPoint(2, false))], "bench 4 reachable without climb wall 2 (step 1)");
            // Stage 3: bench 4 -> steps -> summit.
            var s3 = Walk(g, RampPoint(2, false));
            r.Check(s3[g.Index(summit)], "road C (rock steps) doesn't reach the summit (step 1)");
            r.Check(!s3[g.Index(Island01Builder.BoatLandingPoint())], "summit connects to the shore on foot - there must be no walk-down path (step 1)");
        }

        /// <summary>W3: splash, foam, spray and mist on the descent, and the roar, all where they should be.</summary>
        private static void CheckWaterfallFx(Report r, Transform wf)
        {
            var fx = wf.Find("Waterfall_FX");
            r.Check(fx != null, "waterfall FX missing (run step 4)");
            if (fx == null) return;
            float waterY = WorldLayout.LowerLakeWaterY;
            foreach (var n in new[] { "Splash_Ring", "Splash_Spray", "Foam", "Splash_Cloud", "Splash_Burst" })
            {
                var ps = fx.Find(n)?.GetComponent<ParticleSystem>();
                r.Check(ps != null && ps.main.loop && ps.GetComponent<ParticleSystemRenderer>().sharedMaterial != null, $"waterfall FX: {n} missing or has no material");
                if (ps != null) r.Check(Mathf.Abs(ps.transform.position.y - waterY) < 0.5f, $"waterfall FX: {n} at y {ps.transform.position.y:0.0}, not on the lower lake ({waterY})");
            }
            int spray = fx.Find("Spray")?.childCount ?? 0, mist = fx.Find("Mist_Path")?.childCount ?? 0;
            r.Check(spray >= 2, $"waterfall FX: spray on only {spray} descent steps (needs the steps near the falls)");
            r.Check(mist >= 4, $"waterfall FX: mist over only {mist} descent steps");

            var sound = fx.Find("Sound");
            var sources = sound != null ? sound.GetComponentsInChildren<AudioSource>() : new AudioSource[0];
            r.Check(sources.Length >= 2, $"waterfall sound: {sources.Length} sources (expected the splash, face and lip)");
            foreach (var a in sources)
                r.Check(a.clip != null && a.loop && a.playOnAwake && a.spatialBlend > 0.99f && a.maxDistance > a.minDistance,
                    $"waterfall sound {a.name}: needs a clip, loop, play on awake, full 3D and max > min distance");
            // Louder nearer: the splash source reaches furthest and is the loudest.
            var splash = sound?.Find("Roar_Splash")?.GetComponent<AudioSource>();
            r.Check(splash != null, "waterfall sound: Roar_Splash missing");
            if (splash != null)
            {
                var curve = splash.GetCustomCurve(AudioSourceCurveType.CustomRolloff);
                r.Check(splash.rolloffMode == AudioRolloffMode.Custom && curve.Evaluate(0.05f) > curve.Evaluate(0.5f) && curve.Evaluate(1f) < 0.01f,
                    "waterfall sound: Roar_Splash should get quieter with distance and be silent at its max distance");
            }
        }

        private static void CheckMountainFeatures(Report r)
        {
            var t = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            if (t == null) return;
            float G(Vector3 p) => t.SampleHeight(p) + t.transform.position.y;

            // Summit pond and the waterfall it feeds.
            var lp = WorldLayout.LedgePondCenter;
            r.Check(G(lp) < WorldLayout.LedgePondWaterY - 0.5f, $"ledge pond hollow missing: ground {G(lp):0.0} at the pond (water {WorldLayout.LedgePondWaterY})");
            var fall = GameObject.Find("Waterfall_Water");
            r.Check(fall != null, "waterfall water missing (run step 4)");
            if (fall != null)
            {
                var mesh = fall.GetComponent<MeshFilter>().sharedMesh;
                int buried = 0;
                foreach (var v in mesh.vertices) { var w = fall.transform.TransformPoint(v); if (G(w) > w.y + 0.5f) buried++; }
                r.Check(buried <= mesh.vertexCount / 10, $"waterfall is inside the cliff ({buried}/{mesh.vertexCount} points buried)");
                var fb = fall.GetComponent<Renderer>().bounds;
                r.Check(fb.size.y > 90f, $"waterfall only {fb.size.y:0} m tall - should run from the ledge pond to the lower lake");
                CheckWaterfallFx(r, fall.transform.parent);
            }

            // Act VII lighthouse (LighthouseBuilder, step 6): markers on the gallery deck, the beats wired, enough wood and scrap.
            var beacon = GameObject.Find("Lighthouse_Beacon");
            r.Check(beacon != null && beacon.GetComponent<Subject22.Story.LighthouseEnding>() != null, "Lighthouse_Beacon / LighthouseEnding missing (run step 6)");
            if (beacon != null)
            {
                var le = beacon.GetComponent<Subject22.Story.LighthouseEnding>();
                r.Check(le.scopePoint && le.lampPoint && le.bedPoint && le.pitPoint && le.pit && le.fire && le.farBeacon && le.wood && le.scrap && le.lighter,
                        "lighthouse ending: a point, the pit, the fire, the far beacon or an item is not set");
                foreach (var n in new[] { "Pickup_Binoculars", "Campsite4_Bedroll", "Crate_10_Batteries", "SignalFire_GlassLens_Point" })
                {
                    var m = GameObject.Find(n);
                    r.Check(m != null && Physics.Raycast(m.transform.position + Vector3.up * 0.5f, Vector3.down, out var dh, 1.5f, ~0, QueryTriggerInteraction.Ignore) && dh.point.y < 82f,
                            $"{n} is not on the lighthouse gallery deck (left on the lamp room roof?)");
                }
                var mats = GameObject.Find("Beacon_Materials");
                int wp = 0, sp = 0;
                if (mats != null) foreach (Transform pile in mats.transform) { if (pile.name.StartsWith("Pile_Wood")) wp++; else if (pile.name.StartsWith("Pile_Scrap")) sp++; }
                r.Check(wp * 10 >= Subject22.Story.LighthouseEnding.PitWood + 2 * Subject22.Story.LighthouseEnding.FireWood && sp * 10 >= Subject22.Story.LighthouseEnding.PitScrap,
                        $"lighthouse isle: {wp} wood piles and {sp} scrap piles - not enough for the fire pit and two fires");
            }
            r.Check(Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).All(l => l.intensity < 1000f),
                    "a light brighter than 1000 (a downloaded model brought its own sun)");

            // No lake lapping within earshot of the cave-exit camp (play-test: it read as splashes there).
            foreach (var a in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (a.name == "Amb_LakeShore")
                {
                    var c = WorldLayout.RockShelter;
                    r.Check(new Vector2(a.transform.position.x - c.x, a.transform.position.z - c.z).magnitude >= AudioBuilder.ShoreQuietRadius,
                            $"a lake-shore sound at {a.transform.position} can be heard at the cave-exit camp (run step 6)");
                }

            // The cave-exit camp's fire shows its logs (play-test: the sleeping-bag step had hidden them).
            var fireModel = GameObject.Find("Campsite2_RockShelter/Campfire_Model");
            r.Check(fireModel != null && fireModel.GetComponentsInChildren<Renderer>().Any(x => x.enabled && !x.name.StartsWith("fire")),
                    "the cave-exit camp's campfire has no visible logs (run step 6)");

            // Nothing between the cave-exit camp's campfire and its bedroll (play-test session 1: a boulder sat there).
            var exitMouth = GameObject.Find("CaveMouth_Exit/Mouth_Boulders");
            if (exitMouth != null)
                foreach (Transform bo in exitMouth.transform)
                {
                    var bp = new Vector2(bo.position.x, bo.position.z);
                    r.Check(Vector2.Distance(bp, CaveBuilder.CampClear) >= CaveBuilder.CampClearRadius,
                            $"{bo.name} lies in the cave-exit camp between the campfire and the bedroll (run step 2)");
                }

            // The starting bunker's bed: aiming at any part of it offers Sleep, and its marker stands beside it (play-test).
            var startBed = GameObject.Find("Zone01_StartingBunker/Bunker_RealProps/FG_Prop_Bed_A");
            if (startBed != null)
            {
                r.Check(startBed.GetComponent<Subject22.Story.SleepSpot>() != null, "the starting bunker bed isn't a sleep spot itself (aiming at the bed won't offer Sleep, run step 6)");
                var side = startBed.transform.Find(BunkerDressing.SideMarker + "_FG_Prop_Bed_A");
                r.Check(side != null, "the starting bunker bed has no marker point beside it (run step 6)");
                if (side != null)
                {
                    var bedB = PrefabDressing.Bounds(startBed);
                    var sp = side.position;
                    bool outside = sp.x < bedB.min.x || sp.x > bedB.max.x || sp.z < bedB.min.z || sp.z > bedB.max.z;
                    r.Check(outside && !Physics.CheckSphere(sp, 0.15f, ~0, QueryTriggerInteraction.Ignore), "the starting bunker bed's marker isn't in the open beside the bed");
                }
            }

            // The cave-exit camp's sleeping bag lies on the ground, not on the bedroll it replaced (play-test session 1).
            var campBag = GameObject.Find("Campsite2_RockShelter/SleepingBag");
            r.Check(campBag != null, "the cave-exit camp has no sleeping bag (run step 6)");
            if (campBag != null)
            {
                var bagB = PrefabDressing.Bounds(campBag);
                var roll = GameObject.Find("Campsite2_RockShelter/Bedroll");
                var bagCols = campBag.GetComponentsInChildren<Collider>().Where(c => c.enabled).ToArray();
                foreach (var c in bagCols) c.enabled = false;
                Physics.SyncTransforms();
                bool onGround = GroundProbe.Floor(bagB.center, 0.5f, 2f, roll != null ? roll.transform : null, out var bagFloor);
                foreach (var c in bagCols) c.enabled = true;
                var campFire = GameObject.Find("Campsite2_RockShelter/Campfire");
                if (campFire != null)
                {
                    float toFire = Vector2.Distance(new Vector2(bagB.center.x, bagB.center.z), new Vector2(campFire.transform.position.x, campFire.transform.position.z));
                    r.Check(toFire < 3.2f && toFire > 1.6f, $"the cave-exit camp's sleeping bag is {toFire:0.0} m from the campfire (should be in its light, 1.6-3.2 m)");
                }
                r.Check(onGround && bagB.min.y - bagFloor.point.y < 0.15f && bagFloor.point.y - bagB.min.y < 0.4f,   // tilted to the slope: its low end may be under the middle
                       
                        $"the cave-exit camp's sleeping bag floats" + (onGround ? $" {bagB.min.y - bagFloor.point.y:0.00} m above {GroundProbe.Describe(bagFloor)}" : ""));
            }

            // Loot in the abandoned buildings (play-test; LootPlacement, step 6): no crate in a wall, nothing on a roof
            // or floating, and a bandage on a floor.
            {
                var crates = GameObject.Find("OrganizerLootBoxes_CrowbarT2");
                if (crates != null)
                    foreach (Transform box in crates.transform)
                        if (box.name.StartsWith("OrganizerLootBox") && LootPlacement.Stuck(box, crates.transform.Find(box.name.Replace("OrganizerLootBox", "LootCrate")), out var inWhat))
                            r.Check(false, $"{box.name} is stuck in {inWhat} (run step 6)");
                foreach (var zone in LootPlacement.Zones)
                {
                    var z = GameObject.Find(zone);
                    if (z == null) continue;
                    foreach (var p in z.GetComponentsInChildren<Subject22.Items.Pickup>())
                    {
                        if (p.name.Contains("WallClock") || !LootPlacement.Shown(p.transform, out var lb)) continue;
                        r.Check(!LootPlacement.OnRoof(p.transform, lb, out _), $"{p.name} is on a roof the player can't reach (run step 6)");
                        if (GroundProbe.Floor(new Vector3(lb.center.x, lb.min.y, lb.center.z), 0.3f, 4f, p.transform, out var lf))
                            r.Check(lb.min.y - lf.point.y < LootPlacement.FloatTolerance + 0.04f, $"{p.name} floats {lb.min.y - lf.point.y:0.00} m above {GroundProbe.Describe(lf)} (run step 6)");
                    }
                }
                var bandage = GameObject.Find(PlayableBuilder.FloorBandageName);
                r.Check(bandage != null && bandage.GetComponent<Subject22.Items.Pickup>() != null, "no bandage lying on a building floor (run step 8)");
            }

            // Lake, hook and bow (play-test 2): a paddle to make (and its wood at the shelter), the hook's guide, 10 arrows.
            {
                bool paddle = PlayableBuilder.RecipeTable.Any(x => x.output == "Paddle") && PlayableBuilder.RecipeTable.All(x => x.output != "SwordBowHybrid");
                r.Check(paddle, "no paddle recipe, or the sword-bow hybrid is still craftable");
                r.Check(GameObject.Find(PlayableBuilder.PaddleWoodName) != null, "no planks and tape for the paddle at the rock shelter toolbox (run step 8)");
                r.Check(GameObject.Find("Descent_Platform_GrapplingHook/" + PlayableBuilder.HookGuideName) != null || Object.FindObjectsByType<Subject22.World.CrawlHint>(FindObjectsInactive.Include).Any(h => h.name == PlayableBuilder.HookGuideName),
                        "no hint on the grappling hook platform (run step 8)");
                var bowPick = GameObject.Find("Pickup_MakeshiftBow_ShoreCorpse");
                var bp = bowPick != null ? bowPick.GetComponentInChildren<Subject22.Items.Pickup>() : null;
                int arrows = 0;
                if (bp != null) foreach (var a in bp.Items) if (a.item != null && a.item.name == "Arrow") arrows += a.amount;
                r.Check(arrows == 10, $"the shore bow gives {arrows} arrows, not 10 (run step 8)");
            }

            // Church bunker order (play-test 2): cables in the church, a two-step fuse box, the corridor closed in the dark,
            // daylight down the shaft, and the bed locked until the burial.
            {
                var cables = GameObject.Find(PlayableBuilder.ChurchCablesName);
                var cp = cables != null ? cables.GetComponent<Subject22.Items.Pickup>() : null;
                bool givesCable = false;
                if (cp != null) foreach (var a in cp.Items) if (a.item != null && a.item.name == "ConnectorCable") givesCable = true;
                r.Check(givesCable && cables.transform.IsChildOf(GameObject.Find("Zone06_Church").transform), "no connector cables to pick up in the church (run step 8)");
                var bp2 = Object.FindAnyObjectByType<BunkerPower>();
                r.Check(bp2 != null && bp2.ElectricBox != null && bp2.ElectricBox.Cables != null, "the church bunker fuse box doesn't take the connector cables (run step 8)");
                r.Check(bp2 != null && bp2.DarkBlock != null && bp2.DarkBlock.enabled && !bp2.DarkBlock.isTrigger, "the church bunker corridor isn't closed until the lights are on (run step 8)");
                r.Check(GameObject.Find(PlayableBuilder.ShaftDaylightName) != null, "no daylight down the church bunker shaft (run step 8)");
                var bed = GameObject.Find("Zone06_ChurchBunker_Campsite3/Bunker_RealProps/FG_Prop_Bed_B");
                var ss = bed != null ? bed.GetComponent<Subject22.Story.SleepSpot>() : null;
                r.Check(ss != null && ss.RequiresFlag == BunkerDressing.ChurchSleepFlag, "the church bunker bed can be slept in before the burial (run step 6)");
            }

            // Generators (play-test): none at the camp; the church one is the model, gives the prompt itself, has no
            // black grey-box beside it, and won't start before the player has been in the bunker.
            r.Check(GameObject.Find("Model_Generator_Generator_Broken") == null, "there's still a generator at the abandoned camp (run step 6)");
            {
                var genModel = GameObject.Find("Model_Generator_SolarGenerator_CablePuzzle");
                var genPoint = GameObject.Find("Interact_CableConnector");
                r.Check(genModel != null && genPoint != null && genModel.transform.IsChildOf(genPoint.transform) && genPoint.GetComponent<Subject22.Interaction.Interactable>() != null,
                        "the church generator model doesn't give the 'Start the generator' prompt (run step 6)");
                var battery = GameObject.Find("SolarGenerator_CablePuzzle")?.transform.Find("Battery_Box");
                r.Check(battery == null || battery.GetComponentsInChildren<Renderer>().All(x => !x.enabled), "the black grey-box beside the church generator is still showing (run step 6)");
                var bp = Object.FindAnyObjectByType<BunkerPower>();
                r.Check(bp != null && bp.Generator != null && genPoint != null && bp.Generator.gameObject == genPoint, "the church generator isn't locked until the bunker is entered (run step 8)");
            }

            // The dead (GDD) and the generator models (BodiesBuilder, step 6): there, textured, lying on the ground.
            foreach (var n in new[] { "Body_ChurchGirl", "Body_CaveSurvivor", "Body_CampSkeleton", "Body_ShoreVictim",
                                      "Model_Generator_SolarGenerator_CablePuzzle" })
            {
                var go = GameObject.Find(n);
                r.Check(go != null, $"{n} missing (run step 6; needs the models in Assets/Characters and Assets/Environment/Generator)");
                if (go == null) continue;
                var rs = go.GetComponentsInChildren<Renderer>().Where(x => x.enabled).ToArray();
                r.Check(rs.Length > 0 && rs.All(x => x.sharedMaterials.All(m => m != null && m.shader != null && m.shader.name.StartsWith("Universal"))), $"{n}: a part has no URP material");
                if (rs.Length == 0) continue;
                var bb = rs[0].bounds; foreach (var x in rs) bb.Encapsulate(x.bounds);
                if (n.StartsWith("Body_")) r.Check(bb.size.y < 1.1f, $"{n} is {bb.size.y:0.0} m tall: should lie on the ground");
                bool ground = GroundProbe.Floor(bb.center, 0.1f, bb.extents.y + 0.6f, go.transform, out var floorHit);
                r.Check(ground, $"{n} floats: no ground under it");
                if (ground && n.StartsWith("Body_")) r.Check(bb.min.y - floorHit.point.y < 0.2f, $"{n} floats {bb.min.y - floorHit.point.y:0.00} m above {GroundProbe.Describe(floorHit)}");
            }

            // Church stands on the summit, not sunk into it.
            var church = GameObject.Find("Zone06_Church");
            if (church != null)
                foreach (Transform c in church.transform)
                    if (c.name.StartsWith("Model_"))
                        r.Check(PrefabDressing.Bounds(c.gameObject).min.y > WorldLayout.SummitY - 1.5f, $"church is sunk into the summit (base {PrefabDressing.Bounds(c.gameObject).min.y:0.0})");

            // Climb walls: ledges one jump apart, each fixed to rock.
            var mc = WorldLayout.MountainCenter;
            foreach (var wallT in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!wallT.name.StartsWith("ClimbWall_")) continue;
                var holds = wallT.Find("Ledges");
                r.Check(holds != null && holds.childCount >= 5, $"{wallT.name}: too few climb ledges");
                if (holds == null) continue;
                var ys = new List<float>();
                int loose = 0;
                float topY = float.MinValue;
                foreach (Transform l in holds) topY = Mathf.Max(topY, l.position.y);
                foreach (Transform l in holds)
                {
                    ys.Add(l.position.y);
                    // Rock rises behind the ledge's back edge, and there's open air in front of it.
                    var toRock = new Vector3(mc.x - l.position.x, 0f, mc.z - l.position.z).normalized;
                    float top = l.position.y + 0.12f;
                    bool wall = G(l.position + toRock * 0.9f) >= top + 0.4f;
                    bool air = G(l.position - toRock * 0.5f) <= top - 0.05f;
                    // The topmost ledge sits on the rounded rim (it's the step to mantle from): no drop needed in front.
                    if (!wall || (!air && l.position.y < topY - 0.01f)) loose++;
                }
                ys.Sort();
                float gap = 0f;
                for (int i = 1; i < ys.Count; i++) gap = Mathf.Max(gap, ys[i] - ys[i - 1]);
                r.Check(gap <= 2.1f, $"{wallT.name}: a {gap:0.0} m gap between ledges (max jump 2.1 m)");
                r.Check(loose == 0, $"{wallT.name}: {loose} ledges either hang off nothing or are buried in the rock");
            }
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
                // Act gate walls are meant to block the doorway (CheckActGates tests them), so skip them here.
                bool block = false; RaycastHit bh = default;
                foreach (var hh in Physics.RaycastAll(outside + Vector3.up * 1.6f, -outward, 5f, ~0, QueryTriggerInteraction.Ignore))
                    if (hh.collider.GetComponentInParent<Subject22.Story.ActGate>() == null && (!block || hh.distance < bh.distance))
                    { block = true; bh = hh; }
                r.Check(!block || bh.collider.name.StartsWith("Cave_"), $"cave {name}: doorway blocked by {(block ? bh.collider.name : "")}");
            }

            // Routes stay apart: no main-route node within 6 m of a shortcut node (except the shared chambers).
            var M = WorldLayout.CaveMainPath; var S = WorldLayout.CaveShortcut;
            float minSep = float.MaxValue;
            for (int i = 1; i < M.Length - 1; i++)
                for (int j = 1; j < S.Length - 1; j++)
                    minSep = Mathf.Min(minSep, Vector2.Distance(new Vector2(M[i].p.x, M[i].p.z), new Vector2(S[j].p.x, S[j].p.z)));
            r.Check(minSep > 8f, $"main route and shortcut only {minSep:F1} m apart (tunnels overlap)");

            // The shortcut can't be entered from chamber A (Act III): a rock lip at least 2.5 m high
            // (jump 1.1 m, mantle 2.1 m) between the chamber floor and the shelf. From the shelf the player
            // can still drop back into chamber A (Act V).
            var lip = GameObject.Find("Cave_ShortcutLip");
            r.Check(lip != null, "shortcut high lip missing (run step 2)");
            if (lip != null)
            {
                var lb = lip.GetComponent<Collider>().bounds;
                var sdir = WorldLayout.CaveShortcut[1].p - WorldLayout.CaveShortcut[0].p; sdir.y = 0f; sdir.Normalize();
                // Stand on the real floor just in front of the lip face (the tunnel floor rises a little there).
                var stand = WorldLayout.CaveShortcut[0].p + sdir * 0.5f;
                if (RayDown(stand, stand.y + 2f, out var sf, 4f)) stand = sf.point;
                float face = lb.max.y - stand.y;
                r.Check(face >= 2.5f, $"shortcut lip face only {face:F1} m high from the floor in front (mantle reaches 2.1 m; needs 2.5+)");
                // Facing the shortcut: a wall at knee, chest and full reach height.
                foreach (float hh in new[] { 0.5f, 1.4f, 2.3f })
                {
                    bool wall = Physics.Raycast(stand + Vector3.up * hh, sdir, out var wh, 3f, ~0, QueryTriggerInteraction.Ignore);
                    r.Check(wall && wh.normal.y < 0.5f, $"shortcut can be walked or climbed into from chamber A (nothing blocks at {hh} m)");
                }
                // The shelf behind the lip has floor (the Act V way back).
                var shelf = WorldLayout.CaveShortcut[1].p;
                r.Check(RayDown(shelf, shelf.y + 1.2f, out var sh, 2.5f) && Mathf.Abs(sh.point.y - shelf.y) < 0.8f, "no floor on the shortcut shelf");
            }
            r.Check(GameObject.Find("Shortcut_RubbleBlocker_ActIII") == null, "old Act III rubble blocker still in the scene");
            var flood = GameObject.Find("Water_Bodies")?.transform.Find("FloodWater_Cave_ActV");
            r.Check(flood != null && !flood.gameObject.activeSelf, "Act V cave flood plane missing or already enabled");
            // S5: the flood is swimmable cave water switched on by CaveFlood in Act V, and the underwater stretch
            // (where the ceiling is under the water) can be swum on one breath.
            if (flood != null)
            {
                var fw = flood.GetComponent<WaterVolume>();
                r.Check(fw != null && fw.underground && Mathf.Abs(fw.surfaceY - WorldLayout.CaveFloodY) < 0.01f,
                    "the Act V flood isn't swimmable underground water at the flood line (run step 8)");
                var sw = Object.FindObjectsByType<CaveFlood>(FindObjectsInactive.Include);
                r.Check(sw.Length == 1 && sw[0].Water == flood.gameObject && sw[0].Act == 5, "no CaveFlood switch for the Act V flood (run step 8)");
                var s = WorldLayout.CaveShortcut;
                float under = 0f, longest = 0f, deepest = float.MaxValue;
                for (int i = 0; i + 1 < s.Length; i++)
                    for (float t = 0f; t < 1f; t += 0.05f)
                    {
                        float seg = Vector3.Distance(s[i].p, s[i + 1].p) * 0.05f;
                        float ceiling = Mathf.Lerp(s[i].CeilingY, s[i + 1].CeilingY, t);
                        deepest = Mathf.Min(deepest, Mathf.Lerp(s[i].p.y, s[i + 1].p.y, t));
                        if (ceiling < WorldLayout.CaveFloodY - 0.2f) { under += seg; longest = Mathf.Max(longest, under); }
                        else under = 0f;
                    }
                r.Check(deepest < WorldLayout.CaveFloodY - 1.5f, "the flood doesn't make the shortcut dip a swim");
                // Play-test: the water hung over dry floor above the player. It must stay under the floors it doesn't fill,
                // and its surface must be the tunnel-shaped one (the swim area is the same cells).
                r.Check(s[0].p.y > WorldLayout.CaveFloodY + 0.2f && s[s.Length - 1].p.y > WorldLayout.CaveFloodY + 0.2f && s[s.Length - 2].p.y > WorldLayout.CaveFloodY + 0.2f,
                        "the Act V flood line is over chamber A's, chamber B's or the B tunnel's floor (it would hang over dry ground)");
                var fmf = flood.GetComponent<MeshFilter>();
                r.Check(fw != null && fw.footprintFromMesh && fmf != null && fmf.sharedMesh != null && fmf.sharedMesh.name == PlayableBuilder.FloodMeshName
                        && fmf.sharedMesh.vertexCount > 0 && Mathf.Abs(flood.position.y) < 0.01f,
                        "the Act V flood isn't the tunnel-shaped surface (run step 8)");
                // Diving at 2.4 m/s with 25 s of breath; leave half of it spare.
                r.Check(longest / 2.4f < 12.5f, $"the flooded shortcut has {longest:0} m under the ceiling: too long for one breath");            }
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

        /// <summary>P9: the lighthouse compound opens with the crowbar, has a barricade to vault, and no way round.</summary>
        private static void CheckLighthouseGate(Report r)
        {
            var compound = GameObject.Find("Zone09_LighthouseCompound");
            if (compound == null) return;
            var leaves = new List<Subject22.Interaction.Openable>();
            foreach (var n in new[] { "Gate_Hinge_L", "Gate_Hinge_R" })
            {
                var h = compound.transform.Find(n);
                var o = h != null ? h.GetComponent<Subject22.Interaction.Openable>() : null;
                r.Check(o != null, $"lighthouse gate: {n} missing or can't open (run step 8)");
                if (o == null) continue;
                leaves.Add(o);
                var so = new SerializedObject(o);
                r.Check(so.FindProperty("requiresToOpen").FindPropertyRelative("items").arraySize == 1, $"lighthouse gate: {n} doesn't need the crowbar");
                r.Check(so.FindProperty("storyFlag").stringValue == PlayableBuilder.LighthouseGateFlag, $"lighthouse gate: {n} doesn't remember being opened");
                r.Check(!o.IsOpen, $"lighthouse gate: {n} starts open");
            }
            var bar = compound.transform.Find("Gate_Barricade_Vault");
            r.Check(bar != null, "lighthouse gate: no barricade to vault inside it (run step 8)");
            if (bar != null)
            {
                float h = bar.GetComponent<Collider>().bounds.size.y;
                r.Check(h >= 0.6f && h <= 1.3f, $"lighthouse gate: the barricade is {h:0.00} m tall, not vaultable (0.6-1.3 m)");
            }
            if (leaves.Count < 2) return;

            // Closed, the gate fills the gap: a walker straight at it hits a leaf all the way across.
            Physics.SyncTransforms();
            Vector3 a = leaves[0].transform.position, b = leaves[1].transform.position;
            Vector3 inward = compound.transform.position - (a + b) * 0.5f; inward.y = 0f; inward.Normalize();
            int open = 0;
            for (int k = 1; k < 10; k++)
            {
                Vector3 p = Vector3.Lerp(a, b, k / 10f) + Vector3.up * 1.6f - inward * 2f;
                if (!Physics.Raycast(p, inward, 3f, ~0, QueryTriggerInteraction.Ignore)) open++;
            }
            r.Check(open == 0, $"lighthouse gate: {open}/9 spots across the gate have no leaf (the ring has a gap)");
        }

        /// <summary>Act VII: the steel box, the cardboard, the spare lens and the lighthouse beacon (Act7Builder, step 8).</summary>
        private static void CheckAct7(Report r)
        {
            var box = GameObject.Find("SteelBox_Gasoline_CrowbarT2");
            var lid = box != null ? box.transform.parent.Find("SteelBox_Lid") : null;
            var lidPickup = lid != null ? lid.GetComponent<Subject22.Items.Pickup>() : null;
            r.Check(lidPickup != null && lidPickup.Items.Count == 1 && lidPickup.Items[0].item != null && lidPickup.Items[0].item.name == "GasolineCan",
                "Act VII: the port steel box doesn't give the gasoline can (run step 8)");
            if (lidPickup != null)
                r.Check(new SerializedObject(lidPickup).FindProperty("requiresFlag").stringValue == Act7Builder.Tier2Flag,
                    "Act VII: the steel box isn't locked to the Tier 2 crowbar");

            // 9 Dec: the lens beacon, spare lens and cardboard were replaced by the fire pit (LighthouseBuilder, checked elsewhere).
            foreach (var gone in new[] { "Pickup_Cardboard", "Pickup_SpareLens", "Interact_DisassembleGlass" })
                r.Check(GameObject.Find(gone) == null, $"Act VII: {gone} is still in the scene (the lens version of the beacon; run step 6)");
            var point = GameObject.Find("SignalFire_GlassLens_Point");
            r.Check(point == null || point.transform.Cast<Transform>().All(c => !c.name.StartsWith("Beacon_")),
                "Act VII: pieces of the old lens beacon are still on the signal point (run step 6)");
        }

        /// <summary>Something solid within 1.5 m below the point that isn't part of `self`.</summary>
        private static bool FloorUnder(Transform self, Vector3 p)
        {
            Physics.SyncTransforms();
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 0.3f, Vector3.down, 1.8f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(self)) return true;
            return false;
        }

        /// <summary>
        /// Island 3 (scenery only, MAP_LAYOUT): the far lighthouse must read from island 2's gallery, where the
        /// binoculars beat looks at it, and nothing there may be reached or stood on.
        /// </summary>
        private static void CheckIsland3(Report r)
        {
            var root = GameObject.Find("World_Root/ISLAND_03_DISTANT");
            var beaconGo = GameObject.Find("Distant_Lighthouse_Beacon");
            if (root == null || beaconGo == null) return;   // reported by CheckIsland2AndBridge
            var blink = beaconGo.GetComponent<BeaconBlink>();
            r.Check(blink != null && blink.glow != null && blink.beaconLight != null, "island 3: the beacon has no blink, glow or light (run step 3)");
            if (blink != null) r.Check(!blink.enabledOnStart, "island 3: the beacon blinks from the start (the binoculars beat should switch it on)");
            if (blink != null && blink.beam != null)
            {
                var gal = GameObject.Find("SignalFire_GlassLens_Point");
                if (gal != null)
                {
                    float off = Vector3.Angle(blink.beam.transform.forward, gal.transform.position - beaconGo.transform.position);
                    r.Check(off < 3f, $"island 3: the beacon's beam points {off:0} degrees away from the island 2 lighthouse (run step 3)");
                }
            }
            else r.Check(false, "island 3: the beacon has no beam turned on island 2 (run step 3)");
            int solid = 0;
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) if (c.enabled) solid++;
            r.Check(solid == 0, $"island 3: {solid} collider(s) on it; it must stay out of reach (run step 3)");
            r.Warn(root.transform.Find("Island03_Lighthouse") != null, "island 3: no lighthouse model (LightHouse_A missing? run step 0), a grey cylinder stands in");
            r.Warn(root.transform.Find("Island03_CloudBand") != null, "island 3: no cloud band under it (run step 3)");
            var t3 = root.transform.Find("Terrain_Island03")?.GetComponent<Terrain>();
            r.Check(t3 != null, "island 3: no grass terrain on top (run step 3)");
            if (t3 != null) r.Warn(t3.terrainData.treeInstances.Length > 100, $"island 3: only {t3.terrainData.treeInstances.Length} trees (island 1's trees missing?)");

            // From the gallery's binoculars spot: in sight, inside the camera's draw distance and not lost in the fog.
            var scope = GameObject.Find("Point_Binoculars");
            if (scope == null) { r.Warn(false, "island 3: no Point_Binoculars on the lighthouse gallery to check the view from (run step 6)"); return; }
            Vector3 eye = scope.transform.position + Vector3.up * 0.45f, to = beaconGo.transform.position;
            float dist = Vector3.Distance(eye, to);
            Physics.SyncTransforms();
            string blocker = null;
            foreach (var h in Physics.RaycastAll(eye, (to - eye).normalized, dist, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.gameObject != scope && h.collider.GetComponentInParent<Subject22.Player.FirstPersonController>() == null) { blocker = h.collider.name; break; }
            r.Check(blocker == null, $"island 3: the view from the gallery binoculars to the far beacon is blocked by {blocker}");
            var player = Object.FindAnyObjectByType<Subject22.Player.FirstPersonController>();
            var cam = player != null ? player.GetComponentInChildren<Camera>() : null;
            if (cam != null) r.Check(cam.farClipPlane > dist * 1.2f, $"island 3: the beacon is {dist:0} m away but the camera only draws to {cam.farClipPlane:0} m");
            if (RenderSettings.fog && RenderSettings.fogMode == FogMode.Exponential)
            {
                float clear = Mathf.Exp(-RenderSettings.fogDensity * dist);
                r.Warn(clear > 0.4f, $"island 3: the fog hides {100f * (1f - clear):0}% of it at {dist:0} m");
            }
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
                // The ground past the bridge end climbs gently (it was a pit with a 6 m bank, playtest).
                var t2t = t2.GetComponent<Terrain>();
                Vector3 land = WorldLayout.Island2BridgeEnd, inward = WorldLayout.Island2Center - land;
                inward.y = 0f; inward.Normalize();
                float steepest = 0f, at = 0f;
                for (float s = 0f; s < 44f; s += 2f)
                {
                    Vector3 p0 = land + inward * s, p1 = land + inward * (s + 2f);
                    float k = Mathf.Abs(t2t.SampleHeight(p1) - t2t.SampleHeight(p0)) / 2f;
                    if (k > steepest) { steepest = k; at = s; }
                }
                float deg = Mathf.Atan(steepest) * Mathf.Rad2Deg;
                r.Check(deg < 20f, $"island 2: the ground past the bridge end climbs at {deg:0} degrees, {at:0} m in (20 at most; run step 3)");
                bool hit = RayDown(WorldLayout.Island2Center, 300f, out var h);
                r.Check(hit, "island 2 ground not solid at its centre");

                // Dressed like island 1 (Island2Vegetation, step 6), as long as island 1 has something painted to copy.
                var g1 = GameObject.Find("Terrain_Island01");
                var d1 = g1 != null && g1.TryGetComponent<Terrain>(out var t1) ? t1.terrainData : null;
                var d2 = t2.GetComponent<Terrain>().terrainData;
                // A tree type with no prefab stops Unity building the terrain's collision (everything falls through).
                r.Check(TerrainPaintKeeper.MissingTreeCount(d2) == 0, "island 2 has a tree type with no prefab, so its ground isn't solid (click in the editor: it removes them in 2 s)");
                if (d1 != null)
                    r.Warn(TerrainPaintKeeper.MissingTreeCount(d1) == 0, $"island 1 has {TerrainPaintKeeper.MissingTreeCount(d1)} tree type(s) whose prefab isn't on this PC (import Assets/Forst/Conifers [BOTD]/Conifers_URP.unitypackage, see REQUIREMENTS.txt [9])");
                if (Island2Vegetation.Locked) d1 = null;   // hand-painted: whatever the team painted is right
                if (d1 != null && d1.treeInstanceCount > 0)
                    r.Check(d2.treeInstanceCount > 0, "island 2 has no trees, bushes or fences (run step 6)");
                if (d1 != null && d1.detailPrototypes.Length > 0)
                    r.Check(d2.detailPrototypes.Length == d1.detailPrototypes.Length, "island 2 has no grass or flowers (run step 6)");
            }

            // The lighthouse gallery is a flat deck to walk round (it used to be a 5.5 m dome of a collider).
            var gallery = GameObject.Find("Zone09_LighthouseCompound/Gallery_Deck");
            if (gallery != null)
            {
                var gb = gallery.GetComponent<Renderer>().bounds;
                int domed = 0;
                foreach (float rad in new[] { 2.4f, 3.6f, 4.6f, 5.0f })
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * Mathf.PI / 4f;
                        var q = gb.center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rad;
                        if (!RayDown(q, gb.max.y + 3f, out var gh, 4f) || Mathf.Abs(gh.point.y - gb.max.y) > 0.1f) domed++;
                    }
                r.Check(domed == 0, $"lighthouse gallery: {domed}/32 spots on the deck aren't flat floor at its top (run step 3)");
            }

            CheckLighthouseGate(r);
            CheckAct7(r);

            var br = GameObject.Find("Bridge_OrganizerAsset_PLACEHOLDER");
            r.Check(br != null, "bridge missing (run step 3)");
            if (br == null) return;
            var deck = br.transform.Find("Deck");
            float len = deck.localScale.z;
            r.Check(len > 8f && len < 40f, $"bridge deck is {len:F1} m (expected ~15-30 m: island 2 rim to island 1 rim)");
            // The model's planks are where the player walks (the deck's top), not a metre above or below.
            var seg0 = br.transform.Find("OrganizerBridge_Model/BridgeSegment_0");
            if (seg0 != null)
            {
                float planks = MustUsePropsPlacer.PlankHeight(seg0.gameObject, br.transform);
                r.Check(!float.IsNaN(planks) && Mathf.Abs(planks) < 0.15f,
                    $"bridge model's planks are {planks:+0.00;-0.00} m from the walkable deck (run step 5)");
            }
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

            // The Act I clock sits on the upper floor inside the clock building.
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

        private static void CheckPopulation(Report r)
        {
            if (PrefabDressing.PackPresent)
            {
                int furnished = 0, items = 0;
                foreach (var n in new[] { "ClockBuilding_2Storey", "Ruin_A", "Ruin_B", "Ruin_C", "Ruin_D", "Ruin_E", "House_Large_GlassBox", "House_B", "House_C", "House_D" })
                {
                    var g = GameObject.Find(n)?.transform.Find("Populate_Interior");
                    if (g == null) continue;
                    if (g.childCount > 0) furnished++;
                    items += g.childCount;
                    // Every item is indoors: something solid above it.
                    foreach (Transform it in g)
                    {
                        var b = PrefabDressing.Bounds(it.gameObject);
                        bool roof = Physics.Raycast(new Vector3(b.center.x, b.max.y + 0.05f, b.center.z), Vector3.up, 15f, ~0, QueryTriggerInteraction.Ignore);
                        r.Check(roof, $"{n}: {it.name} is outside / under open sky");
                    }
                }
                r.Check(furnished >= 8, $"only {furnished}/10 buildings have furniture (run step 6)");
                r.Warn(items >= 60, $"only {items} household items placed across the town and houses");
            }
            foreach (var c in new[] { "Creature_BearBoss", "Creature_MutatedDog", "Creature_MutatedDog_A", "Creature_MutatedDog_B",
                                      "Creature_WhiteWolf", "Creature_AlphaWolf", "Creature_Wolf_A", "Creature_Wolf_B", "Creature_Wolf_C" })
            {
                var go = GameObject.Find(c);
                r.Check(go != null, $"{c} missing (run step 6)");
                if (go == null) continue;
                // Body only (not the fog particles), measured on the meshes: skinned renderer bounds are loose.
                var b = PrefabDressing.MeshBounds(go);
                if (PopulateBuilder.CreatureHeights.TryGetValue(c, out float want))
                    r.Check(Mathf.Abs(b.size.y - want) < want * 0.1f, $"{c} is {b.size.y:0.00} m tall ({want:0.00} m wanted, A6)");
                r.Check(go.transform.Find("MutationFX") != null, $"{c} has no mutation fog / glow (run step 6)");
                var bodyMat = go.GetComponentInChildren<Renderer>()?.sharedMaterial;
                var tex = bodyMat != null && bodyMat.HasProperty("_BaseMap") ? bodyMat.GetTexture("_BaseMap") : null;
                r.Check(tex != null && tex.name.EndsWith("_Mutated"), $"{c} isn't using its mutated (desaturated + blood) texture");
                r.Check(b.size.y < 3f && Vector3.Angle(go.transform.up, Vector3.up) < 100f, $"{c} has an odd size or orientation ({b.size})");
                bool grounded = Physics.Raycast(new Vector3(b.center.x, b.min.y + 0.3f, b.center.z), Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
                r.Check(grounded, $"{c} is floating");
            }
            r.Check(GameObject.Find("MakeshiftBow_Model") != null, "makeshift bow not placed at the shore corpse (run step 6)");
            var croc = GameObject.Find("Creature_Crocodile_ActIV");
            r.Check(croc != null, "Act IV crocodile missing at the boat-break point (run step 6)");
            if (croc != null)
            {
                // A5 / B14: only the eyes and back ridge above the water (the mutation FX particles don't count).
                var cb = PrefabDressing.MeshBounds(croc);   // the real mesh: skinned renderer bounds are loose
                float wy = WorldLayout.GreatLakeWaterY;
                r.Check(cb.max.y > wy + 0.03f && cb.max.y < wy + 0.45f && cb.min.y < wy - 0.3f,
                    $"crocodile isn't lurking eyes-up at the lake surface (top {cb.max.y - wy:+0.00;-0.00} m from the water)");
                r.Check(Mathf.Max(cb.size.x, cb.size.z) > 5.5f, $"crocodile is {Mathf.Max(cb.size.x, cb.size.z):0.0} m long (6 m wanted, B19)");
                r.Check(croc.GetComponent<CrocodileAmbush>() != null, "crocodile has no CrocodileAmbush (run step 6)");
                r.Check(croc.GetComponentsInChildren<Collider>().Length == 0, "crocodile has colliders that would stop the boat");
                r.Check(WaterVolume.TryGetSurface(new Vector3(croc.transform.position.x, wy - 1f, croc.transform.position.z), out _), "crocodile lurks outside the swimmable lake");
            }
            // No imported model may bring its own scene lights (one downloaded model had two 100000-lux suns).
            int dirLights = 0;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional && l.isActiveAndEnabled) dirLights++;
            r.Check(dirLights <= 1, $"{dirLights} directional lights in the scene - an imported model brought its own sun");

            // Abandoned look: no rubble heaps (mound + plank + cobbles: removed after the playtest) and nothing renders pink.
            var world = GameObject.Find("World_Root");
            if (world == null) return;
            int piles = 0;
            foreach (var t in world.GetComponentsInChildren<Transform>())
                if (t.name == "RubblePile") piles++;
            r.Check(piles == 0, $"{piles} old rubble heaps (plank and stones) left in the world (run step 6 to remove them)");
            var pink = new HashSet<string>();
            foreach (var rend in world.GetComponentsInChildren<Renderer>(true))
                foreach (var m in rend.sharedMaterials)
                    if (m != null && m.shader != null && (m.shader.name == "Hidden/InternalErrorShader" || m.shader.name == "Standard" || m.shader.name.StartsWith("Legacy Shaders/")))
                        pink.Add(m.name + " (" + rend.name + ")");
            r.Check(pink.Count == 0, $"{pink.Count} materials render pink in URP: {string.Join(", ", new List<string>(pink).GetRange(0, Mathf.Min(6, pink.Count)))}");
        }

        // Step 8: the scene can be played. One player standing in the bunker, one camera,
        // ladders and hatches in both bunkers, swimmable water, pickups and crates.
        private static void CheckPlayable(Report r)
        {
            var players = Object.FindObjectsByType<Subject22.Player.FirstPersonController>(FindObjectsSortMode.None);
            r.Check(players.Length == 1, $"{players.Length} players in the scene, expected 1 (run step 8)");
            if (players.Length == 0) return;
            var p = players[0];
            r.Check(p.GetComponent<Subject22.Player.PlayerTraversal>() != null, "player has no PlayerTraversal (vault, ledges, ladders, swimming)");
            r.Check(p.GetComponent<Subject22.Interaction.PlayerInteractor>() != null, "player has no PlayerInteractor");
            r.Check(RayDown(p.transform.position, p.transform.position.y + 0.5f, out var floor, 1.5f), "player spawn has no floor under it");

            int cams = 0, listeners = 0;
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (c.isActiveAndEnabled && c.targetTexture == null) cams++;
            foreach (var l in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) if (l.isActiveAndEnabled) listeners++;
            r.Check(cams == 1, $"{cams} active cameras, expected only the player's");
            r.Check(listeners == 1, $"{listeners} audio listeners, expected 1");

            var ladders = Object.FindObjectsByType<Ladder>(FindObjectsSortMode.None);
            r.Check(ladders.Length >= 2, $"{ladders.Length} ladder volumes, expected one in each bunker shaft");
            foreach (var l in ladders)
            {
                r.Check(RayDown(l.ClimbLine, l.BottomY + 0.5f, out _, 1.5f), $"{l.transform.parent.name}: no floor at the foot of the ladder");
                // No crack to fall into around the hatch: solid ground on a ring around the shaft.
                int cracks = 0;
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8f;
                    foreach (float rad in new[] { 1.25f, 1.6f, 1.9f })
                    {
                        var q = l.ClimbLine + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rad;
                        if (!RayDown(q, l.TopY + 1.5f, out var g, 2.5f) || Mathf.Abs(g.point.y - l.TopY) > 0.6f) cracks++;
                    }
                }
                r.Check(cracks == 0, $"{l.transform.parent.name}: {cracks} open spots in the ground around the hatch");
                var hatch = l.transform.parent.GetComponentsInChildren<Subject22.Interaction.Openable>();
                r.Check(hatch.Length > 0, $"{l.transform.parent.name}: hatch lid can't be opened");
            }

            var water = Object.FindObjectsByType<WaterVolume>(FindObjectsSortMode.None);
            r.Check(water.Length >= 2, $"{water.Length} swimmable water bodies (lake and ponds expected)");
            var lakePoint = WorldLayout.LowerLakeCenter;
            r.Check(WaterVolume.TryGetSurface(new Vector3(lakePoint.x, WorldLayout.LowerLakeWaterY - 3f, lakePoint.z), out _), "the lower lake isn't swimmable");
            r.Check(!WaterVolume.TryGetSurface(p.transform.position, out _), "the bunker counts as water");

            // The dock must stand clear of the bank (it was once buried 10 m deep in the rock-shelter slope).
            var deck = GameObject.Find("Dock_Deck");
            var island = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            if (deck != null && island != null)
            {
                var db = deck.GetComponent<Collider>().bounds;
                float under = island.SampleHeight(db.center) + island.transform.position.y;
                r.Check(under < db.min.y - 0.5f, $"the dock deck's middle is buried in the bank (ground {under:0.0} m, deck {db.min.y:0.0} m)");
                // Nothing solid may stand on the deck, so the player can walk to its end.
                var onDeck = Physics.OverlapBox(new Vector3(db.center.x, db.max.y + 1f, db.center.z), new Vector3(db.extents.x - 0.2f, 0.8f, db.extents.z - 0.3f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                var blockers = new List<string>();
                foreach (var c in onDeck) if (!c.name.StartsWith("Dock_") && !(c is TerrainCollider)) blockers.Add(c.name);
                r.Check(blockers.Count == 0, "the dock deck is blocked by " + string.Join(", ", blockers));
            }

            int pickups = Object.FindObjectsByType<Subject22.Items.Pickup>(FindObjectsSortMode.None).Length;
            r.Check(pickups >= 15, $"only {pickups} pickups and searchable crates");
            int ledges = 0;
            foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None)) if (!c.isTrigger && c.name.StartsWith("ClimbLedge")) ledges++;
            r.Check(ledges >= 20, $"only {ledges} ClimbLedge colliders for the player to grab");
            // Hanging from each ledge, the camera can find a spot outside the mountain (the top ledge of the first
            // climb had it inside the ground, playtest). Same spot as PlayerTraversal.HangPoint: 1.95 m under the top,
            // eyes 1.6 m over the feet, moved up to 1.6 m out from the wall.
            var buried = new List<string>();
            foreach (var c in Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
            {
                if (c.isTrigger || !c.name.StartsWith("ClimbLedge")) continue;
                Vector3 f = c.transform.forward; f.y = 0f; f.Normalize();
                Vector3 hang = c.bounds.center + f * (c.size.z * 0.5f * c.transform.lossyScale.z + 0.4f);
                hang.y = c.bounds.max.y - 1.95f + 1.6f;
                bool ok = false;
                for (float o = 0f; o <= 1.6f && !ok; o += 0.1f) ok = !Subject22.Player.PlayerTraversal.UnderTerrain(hang + f * o);
                if (!ok) buried.Add(c.transform.parent.parent.name + "/" + c.name);
            }
            r.Check(buried.Count == 0, $"hanging from {buried.Count} climb ledge(s) puts the camera inside the mountain: {string.Join(", ", buried)}");
        }

        // Act VI waterfall descent (TODO W1, W2): the platforms are real, flat, open floors fixed to the cliff,
        // the trail reaches them, and the grappling-hook ropes hang clear and end somewhere the player can stand or swim.
        /// <summary>
        /// S3: every act gate is there, opens at the right act, says why, and really closes the way: its wall reaches
        /// below the floor and above a jump, and each end runs into rock or out over a drop, so there's no way round.
        /// </summary>
        /// <summary>
        /// The Act IV boat (TODO P3): it floats on the lake by the dock, the player can step off onto the deck,
        /// it can row in a straight line to where it breaks, and the swim from there to the landing fits the swim limit.
        /// </summary>
        private static void CheckBoat(Report r)
        {
            var boats = Object.FindObjectsByType<Boat>(FindObjectsInactive.Include);
            r.Check(boats.Length == 1, $"{boats.Length} Act IV boats (expected 1, run step 8)");
            if (boats.Length != 1) return;
            var boat = boats[0];
            float waterY = boat.WaterY;
            var boatModel = boat.transform.Find("Hull/Model_Boat");
            r.Check(boatModel != null && boatModel.Find("Turned180") != null, "the dock boat's model isn't turned to face the way it rows (play-test: turn it 180, run step 8)");
            Vector3 p = boat.transform.position;
            var lake = GameObject.Find("Water_GreatLake")?.GetComponent<WaterVolume>();
            r.Check(lake != null && Mathf.Abs(lake.surfaceY - waterY) < 0.05f, $"boat thinks the lake is at y {waterY:0.00} but it is at {(lake != null ? lake.surfaceY : -1f):0.00} (run step 8)");
            r.Check(Mathf.Abs(p.y - waterY) < 0.05f, $"boat isn't on the lake surface (y {p.y:0.00}, water {waterY:0.00})");
            r.Check(WaterVolume.TryGetSurface(new Vector3(p.x, waterY - 0.5f, p.z), out _), "boat isn't moored in swimmable water");
            var model = boat.transform.Find("Hull/Model_Boat");
            r.Check(model != null, "boat has no Hull/Model_Boat");
            r.Check(boat.HalfLength > 1.5f && boat.HalfLength < 3.5f, $"boat is {boat.HalfLength * 2f:0.0} m long (a rowing boat is 3-7 m)");
            r.Check(boat.GetComponent<BoxCollider>() is BoxCollider bc && bc.enabled && !bc.isTrigger, "boat has no solid collider to aim E at");

            // Moored alongside the dock: the deck is close enough to step off onto.
            var deck = GameObject.Find("Dock_Deck");
            if (deck != null)
            {
                var closest = deck.GetComponent<Collider>().ClosestPoint(p + Vector3.up * 0.7f);
                float gap = Vector3.Distance(new Vector3(closest.x, 0f, closest.z), new Vector3(p.x, 0f, p.z)) - boat.HalfWidth;
                r.Check(gap < 2.5f, $"the dock deck is {gap:0.0} m from the boat's side (get out needs it within 4 m)");
            }

            // A clear row from the dock to the break point: water under every step, no ground or rock in the way.
            Vector3 land = boat.Landing; land.y = waterY;
            Vector3 start = new Vector3(p.x, waterY, p.z);
            Vector3 dir = land - start; float total = dir.magnitude; dir /= Mathf.Max(0.01f, total);
            float rowTo = total - boat.BreakDistance;
            r.Check(rowTo > 10f, $"the boat breaks only {rowTo:0} m from the dock (break {boat.BreakDistance:0} m from the landing, {total:0} m away)");
            string stuck = null;
            for (float d = boat.HalfLength + 1f; d < rowTo && stuck == null; d += 2f)
            {
                Vector3 q = start + dir * d;
                if (!WaterVolume.TryGetSurfaceIgnoringDepth(new Vector3(q.x, waterY - 0.2f, q.z), out _)) stuck = $"leaves the water at {q:F0}";
                else
                    foreach (var h in Physics.RaycastAll(new Vector3(q.x, waterY + 0.5f, q.z), Vector3.down, 1.1f, ~0, QueryTriggerInteraction.Ignore))
                        if (!h.collider.transform.IsChildOf(boat.transform)) { stuck = $"runs aground on {h.collider.name} at {q:F0}"; break; }
            }
            r.Check(stuck == null, "the straight row from the dock to the break point " + stuck);
            // From the break the player swims (2.4 m/s, 30 s limit) to the landing.
            r.Check(boat.BreakDistance / 2.4f < 25f, $"the swim from the break to the landing is {boat.BreakDistance:0} m, too far for the 30 s swim limit");
            r.Check(RayDown(boat.Landing, waterY + 20f, out var lh, 40f) && lh.point.y > waterY - 0.2f, "the mountain boat landing isn't dry ground");
        }

        /// <summary>
        /// P5 / B3: the player carries a HandLight, and the lantern, firetorch and lighter can be picked up where the
        /// story needs them, resting on something solid. B12: both bunker shafts have a lit lamp under the hatch.
        /// </summary>
        private static void CheckHandLights(Report r)
        {
            var hand = Object.FindAnyObjectByType<Subject22.Player.HandLight>(FindObjectsInactive.Include);
            r.Check(hand != null, "the player has no HandLight (run step 8)");
            if (hand != null)
            {
                var so = new UnityEditor.SerializedObject(hand);
                foreach (var f in new[] { "lantern", "firetorch", "lighter" })
                    r.Check(so.FindProperty(f).objectReferenceValue != null, $"HandLight has no {f} item (is Data/Items/Lantern.asset imported?)");
            }
            foreach (var (marker, item) in new[] { ("Pickup_Lantern", "lantern"), ("Pickup_Firetorch", "firetorch"), ("Marker_SurvivorCorpse_Lighter", "lighter") })
            {
                var go = GameObject.Find(marker);
                var p = go != null ? go.GetComponent<Subject22.Items.Pickup>() : null;
                bool gives = false;
                if (p != null) foreach (var a in p.Items) if (a.item != null && a.item.Id == item) gives = true;
                r.Check(gives, $"no {item} pickup at {marker} (run step 8)");
                if (!gives) continue;
                // The model the player sees: the real one (PropsBuilder's PropModel) once it replaced the grey stand-in.
                var model = go.transform.Find("PropModel") ?? go.transform.Find("PickupModel");
                var shown = model != null ? model.GetComponentsInChildren<Renderer>().Where(x => x.enabled).ToArray() : new Renderer[0];
                var mb = shown.Length > 0 ? shown[0].bounds : new Bounds(go.transform.position, Vector3.zero);
                foreach (var x in shown) mb.Encapsulate(x.bounds);
                // The first real surface under it (not its own collider, not a terrain hole such as the cave mouth).
                bool rests = GroundProbe.Floor(mb.center, 0.3f, 1.5f, go.transform, out var under) && Mathf.Abs(under.point.y - mb.min.y) < 0.15f;
                r.Check(rests, $"the {item} at {marker} isn't resting on anything" + (under.collider != null ? $" ({mb.min.y - under.point.y:0.00} m above {GroundProbe.Describe(under)})" : ""));
                r.Check(!WaterVolume.TryGetSurface(mb.center, out _), $"the {item} at {marker} is in the water");
            }
            // The torch puzzle: the brambles really close the main route (at crawl, crouch and head height) until burned.
            var bb = Object.FindAnyObjectByType<BrambleBarrier>(FindObjectsInactive.Include);
            r.Check(bb != null && bb.Block != null && bb.Block.enabled && !bb.Block.isTrigger, "the cave's bramble barrier isn't a solid wall (run step 8)");
            if (bb != null)
            {
                var fl = bb.transform.Find("Bramble_Flames");
                r.Check(fl != null && !fl.gameObject.activeSelf && fl.GetComponentInChildren<ParticleSystem>(true) != null, "the cave's brambles have no hidden flames to play while they burn (run step 8)");
            }
            if (bb != null && bb.Block != null)
            {
                var M = WorldLayout.CaveMainPath;
                Vector3 from = M[2].p, to = M[4].p;
                foreach (float hh in new[] { 0.3f, 0.9f, 1.6f })
                {
                    Vector3 a = from + Vector3.up * hh, d = to + Vector3.up * hh - a;
                    bool stops = false;
                    foreach (var h in Physics.RaycastAll(a, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
                        if (h.collider == bb.Block) stops = true;
                    r.Check(stops, $"the bramble wall doesn't block the main route at {hh} m");
                }
            }
            var dies = GameObject.Find("Marker_TorchDies_BearRoar");
            r.Check(dies != null && dies.GetComponent<Subject22.Story.StoryTrigger>() != null, "no torch-dies trigger in the cave (run step 8)");

            foreach (var bunker in new[] { "Zone01_StartingBunker", "Zone06_ChurchBunker_Campsite3" })
            {
                var root = GameObject.Find(bunker);
                var lamp = root != null ? FindDeep(root.transform, "Shaft_Lamp") : null;
                var light = lamp != null ? lamp.GetComponentInChildren<Light>() : null;
                r.Check(light != null && light.enabled && light.range > 3f, $"{bunker}: no lit lamp in the hatch shaft (B12, run step 8)");
            }
        }

        /// <summary>
        /// B10: the three trinkets lie on the lake beds (two on the sunken boats, one under the waterfall), in swimmable
        /// water, deep enough to need a dive and shallow enough to reach and come back up on one breath.
        /// </summary>
        private static void CheckLakeTrinkets(Report r)
        {
            var root = GameObject.Find(PlayableBuilder.TrinketsRoot);
            var pickups = root != null ? root.GetComponentsInChildren<Subject22.Items.Pickup>() : new Subject22.Items.Pickup[0];
            r.Check(pickups.Length == 3, $"{pickups.Length} lake-bed trinkets (expected Ironhide, Rad-Shield and Stamina; run step 8)");
            foreach (var p in pickups)
            {
                var model = p.transform.Find("PickupModel");
                Vector3 at = model != null ? model.position : p.transform.position;
                bool wet = WaterVolume.TryGetSurface(at + Vector3.up * 0.2f, out float surface);
                r.Check(wet, $"{p.name} isn't under swimmable water");
                if (!wet) continue;
                float depth = surface - at.y;
                // Diving at 1.8 m/s down and up with 25 s of breath: keep 40 % spare for finding it.
                r.Check(depth > 2.5f && depth * 2f / 1.8f < 15f, $"{p.name} is {depth:0.0} m down (needs 2.5-13 m for one breath)");
                float floor = float.NegativeInfinity;
                foreach (var h in Physics.RaycastAll(at + Vector3.up * 0.3f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore))
                    if (!h.collider.transform.IsChildOf(p.transform)) floor = Mathf.Max(floor, h.point.y);
                r.Check(Mathf.Abs(floor - at.y) < 0.3f, $"{p.name} isn't resting on the boat or the lake bed");
            }
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private static void CheckActGates(Report r)
        {
            var root = GameObject.Find(PlayableBuilder.ActGatesRoot);
            r.Check(root != null, "act gates missing (run step 8)");
            if (root == null) return;
            Physics.SyncTransforms();
            foreach (var (name, act) in new[] { ("ActGate_Cave_Entrance", 3), ("ActGate_Cave_Exit", 3), ("ActGate_Mountain_RoadA", 4), ("ActGate_Bridge_Island2", 7) })
            {
                var gate = root.transform.Find(name)?.GetComponent<Subject22.Story.ActGate>();
                r.Check(gate != null, $"act gate {name} missing (run step 8)");
                if (gate == null) continue;
                var zone = gate.GetComponent<BoxCollider>();
                var wall = gate.Wall;
                r.Check(gate.OpensAtAct == act, $"{name} opens at act {gate.OpensAtAct}, expected {act}");
                r.Check(!string.IsNullOrEmpty(gate.Message), $"{name} has no line to say why it's closed");
                r.Check(zone != null && zone.isTrigger, $"{name}: its own collider should be the trigger zone");
                r.Check(wall != null && !wall.isTrigger && wall.enabled, $"{name}: no solid wall");
                if (wall == null) continue;

                bool Mine(Collider c) => c.transform.IsChildOf(gate.transform);
                bool Hit(Vector3 from, Vector3 dir, float dist, out RaycastHit best)
                {
                    best = default;
                    float bd = float.MaxValue;
                    foreach (var h in Physics.RaycastAll(from, dir, dist, ~0, QueryTriggerInteraction.Ignore))
                        if (!Mine(h.collider) && h.collider.GetComponentInParent<Subject22.Player.FirstPersonController>() == null && h.distance < bd) { bd = h.distance; best = h; }
                    return bd < float.MaxValue;
                }

                var wt = wall.transform;
                var mid = wt.TransformPoint(wall.center);
                float half = wall.size.x * 0.5f, bottom = mid.y - wall.size.y * 0.5f, top = mid.y + wall.size.y * 0.5f;
                // From the wall's middle (always above the floor, under any cave ceiling).
                if (!Hit(mid, Vector3.down, wall.size.y, out var floorHit))
                {
                    r.Check(false, $"{name}: no floor under the wall");
                    continue;
                }
                float floor = floorHit.point.y;
                r.Check(bottom < floor + 0.05f, $"{name}: wall starts {bottom - floor:0.00} m above the floor - you could crawl under");
                r.Check(top > floor + 2.6f, $"{name}: wall only {top - floor:0.0} m tall - you could jump over");
                foreach (var side in new[] { 1f, -1f })
                {
                    var right = wt.right * side;
                    var at = new Vector3(mid.x, floor + 1f, mid.z);
                    if (Hit(at, right, half, out _)) continue;                     // runs into rock before its end
                    var past = at + right * (half + 0.5f);
                    bool ground = Hit(past + Vector3.up * 2f, Vector3.down, 5.5f, out var g) && g.point.y > floor - 2.5f;
                    r.Check(!ground, $"{name}: walkable ground past its {(side > 0 ? "right" : "left")} end at {past.x:0},{past.z:0} (ground y {g.point.y:0.0}, floor {floor:0.0}) - you could walk round it");
                }
            }
        }

        private static void CheckDescent(Report r)
        {
            var t = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            if (t == null) return;
            float G(Vector3 p) => t.SampleHeight(p) + t.transform.position.y;

            var eagle = CheckPlatform(r, G, "Descent_Platform_EagleFight", WorldLayout.DescentEaglePlatformY, new Vector2(6f, 5f));
            var hook = CheckPlatform(r, G, "Descent_Platform_GrapplingHook", WorldLayout.DescentHookPlatformY, new Vector2(4f, 4f));
            if (GameObject.Find("Descent_Platform_RappelLanding") is GameObject landing)
                CheckPlatform(r, G, landing.name, landing.transform.position.y, new Vector2(3.5f, 3.5f), false);

            r.Check(OnPlatform(eagle, "Spawn_Eagle_Descent"), "Spawn_Eagle_Descent isn't on the eagle-fight platform (step 4)");
            r.Check(OnPlatform(hook, "Pickup_GrapplingHook_Y65"), "the grappling hook pickup isn't on the y 65 platform (step 4)");
            var hookPickup = GameObject.Find("Pickup_GrapplingHook_Y65");
            r.Check(hookPickup != null && hookPickup.GetComponentInChildren<Subject22.Items.Pickup>() != null, "the grappling hook can't be picked up (step 8)");

            // The trail from the top ledge down to the hook platform: every step (ledge or platform floor) has the next
            // one below it within a 5 m drop, and walking off one of its ends lands on it (B17).
            var steps = new List<BoxCollider>();
            if (GameObject.Find("Descent_Ledges") is GameObject ledges)
                foreach (Transform l in ledges.transform)
                    if (l.GetComponent<BoxCollider>() is BoxCollider bc) steps.Add(bc);
            foreach (var plat in new[] { eagle, hook })
                if (plat != null && plat.Find("Floor")?.GetComponent<BoxCollider>() is BoxCollider pf) steps.Add(pf);
            steps.Sort((a, b) => b.bounds.max.y.CompareTo(a.bounds.max.y));
            r.Check(steps.Count >= 8, $"only {steps.Count} steps on the waterfall descent (step 4)");
            for (int i = 0; i + 1 < steps.Count; i++)
            {
                var upper = steps[i];
                var lower = steps[i + 1];
                float drop = upper.bounds.max.y - lower.bounds.max.y;
                r.Check(drop <= 5f, $"descent: a {drop:0.0} m drop from {Name(upper)} to {Name(lower)} (max 5 m)");
                // Off either end (stopping at the edge or walking off), or off a ledge's front: the same test the builder places them with.
                bool lands = LandmarksBuilder.DropLands(upper, lower, upper.name.StartsWith("Ledge_"));
                r.Check(lands, $"descent: walking off {Name(upper)} doesn't land on {Name(lower)} below it (step 4; details in Logs/DescentDebug.txt)");
                if (!lands) LandmarksBuilder.WriteDropReport(upper, lower.bounds.max.y, 0);
            }

            // Ropes: the two descent anchors and the lighthouse.
            var ropes = Object.FindObjectsByType<GrappleRope>(FindObjectsSortMode.None);
            int descentRopes = 0;
            foreach (var rope in ropes)
            {
                if (rope.name.StartsWith("RappelAnchor_")) descentRopes++;
                r.Check(rope.Length > 3f, $"{rope.name}: the rope is only {rope.Length:0.0} m long (step 8)");
                r.Check(rope.Top.y > rope.Bottom.y, $"{rope.name}: the rope's foot is above its top (step 8)");
                // Clear of the rock all the way down (the heightmap has no overhangs, so this is enough for the cliff).
                int buried = 0;
                for (int i = 1; i < 20; i++)
                {
                    var p = Vector3.Lerp(rope.Top, rope.Bottom, i / 20f);
                    if (G(p) > p.y + 0.3f) buried++;
                }
                r.Check(buried == 0, $"{rope.name}: {buried}/19 points of the rope are inside the rock (step 4 or 8)");
                if (rope.BottomInWater)
                    r.Check(rope.ShoreFallback.y > WorldLayout.LowerLakeWaterY && (rope.ShoreFallback - rope.Bottom).sqrMagnitude > 1f,
                        $"{rope.name}: ends in water with no shore to swim to (step 8)");
                else
                    r.Check(RayDown(rope.Bottom, rope.Bottom.y + 0.5f, out _, 1.5f), $"{rope.name}: no floor at the rope's foot (step 8)");
            }
            r.Check(descentRopes >= 1, $"{descentRopes} grappling-hook ropes on the descent, expected RappelAnchor_1 at least (steps 4 and 8)");
            r.Check(System.Array.Exists(ropes, x => x.name == "Grapple_Anchor_Top"), "no grappling-hook rope at the lighthouse gallery (step 8)");

            // Rope 1 lands on the landing platform, when there is one.
            var a1 = System.Array.Find(ropes, x => x.name == "RappelAnchor_1");
            var landingT = GameObject.Find("Descent_Platform_RappelLanding")?.transform;
            if (a1 != null && landingT != null)
                r.Check(RayDown(a1.Bottom, a1.Bottom.y + 0.5f, out var lh, 1.5f) && lh.collider.transform.IsChildOf(landingT),
                    "RappelAnchor_1's rope doesn't land on Descent_Platform_RappelLanding (step 4)");
        }

        /// <summary>
        /// Checks one descent platform: its top is near the given height and at least minSize, flat and walkable,
        /// with head room, not under the terrain, and with rock behind it. Returns its transform, or null.
        /// </summary>
        private static Transform CheckPlatform(Report r, System.Func<Vector3, float> G, string name, float y, Vector2 minSize, bool required = true)
        {
            var go = GameObject.Find(name);
            if (required) r.Check(go != null, $"{name} missing (run step 4)");
            if (go == null) return null;
            var p = go.transform;
            var floor = p.Find("Floor")?.GetComponent<BoxCollider>();
            r.Check(floor != null, $"{name}: no solid floor");
            if (floor == null) return p;

            float top = floor.bounds.max.y;
            r.Check(Mathf.Abs(top - y) < 3f, $"{name}: floor at y {top:0.0}, expected about {y:0}");
            r.Check(Vector3.Dot(floor.transform.up, Vector3.up) > 0.999f, $"{name}: floor isn't level");

            // The walkable floor: the part in front of the rock, from the group's centre.
            Vector3 f = p.forward, s = p.right;
            float halfW = minSize.x * 0.5f, halfD = minSize.y * 0.5f;
            int open = 0, total = 0, buried = 0;
            for (int i = 0; i <= 4; i++)
                for (int j = 0; j <= 4; j++)
                {
                    var q = p.position + s * Mathf.Lerp(-halfW + 0.3f, halfW - 0.3f, i / 4f) + f * Mathf.Lerp(-halfD + 0.3f, halfD - 0.6f, j / 4f);
                    total++;
                    if (G(q) > top - 0.05f) buried++;
                    // Lands on this floor from above, with 2.2 m of head room.
                    // (A pickup lying on it doesn't count as in the way.)
                    if (RayDown(q, top + 2.2f, out var h, 2.4f) && ((h.collider == floor && Mathf.Abs(h.point.y - top) < 0.05f)
                        || h.collider.GetComponentInParent<Subject22.Items.Pickup>() != null
                        || h.collider.GetComponentInParent<GrappleRope>() != null)) open++;
                }
            r.Check(buried == 0, $"{name}: {buried}/{total} points of the floor are under the terrain");
            r.Check(open == total, $"{name}: only {open}/{total} points of a {minSize.x} x {minSize.y} m floor are open to stand on");

            // Fixed to the cliff: the back of the slab is in the rock.
            var back = floor.transform.position - f * (floor.transform.lossyScale.z * 0.5f - 0.3f);
            r.Check(G(back) >= top, $"{name}: the back of the floor isn't in the rock, it hangs in the air");
            return p;
        }

        private static string Name(Collider c) => c.name == "Floor" ? c.transform.parent.name : c.name;

        /// <summary>The marker belongs to the platform and stands on it (or on the pickup lying on it).</summary>
        private static bool OnPlatform(Transform platform, string marker)
        {
            var m = GameObject.Find(marker);
            if (platform == null || m == null || !m.transform.IsChildOf(platform)) return false;
            return RayDown(m.transform.position, m.transform.position.y + 0.5f, out var h, 3f) && h.collider.transform.IsChildOf(platform);
        }

        // 7 Dec asset pass: radioactive ponds, no grey leaf squares, bunker walls, port, crowbar.
        private static void CheckAssetPass(Report r)
        {
            r.Check(GameObject.Find("RadPond_Main/RadiationFX") != null, "radioactive pond has no effects (run step 6)");
            int zones = Object.FindObjectsByType<RadiationZone>(FindObjectsSortMode.None).Length;
            r.Check(zones >= 3, $"only {zones} radioactive ponds/pools (expected the main pond + extra pools)");
            var stones = GameObject.Find("RadPond_SteppingStones");
            if (stones != null)
                foreach (Transform st in stones.transform)
                {
                    var c = st.GetComponent<Collider>();
                    if (c == null) continue;
                    r.Check(c.bounds.max.y >= WorldLayout.RadPondWaterY + 0.25f, $"{st.name} is only {c.bounds.max.y - WorldLayout.RadPondWaterY:F2} m out of the radioactive water");
                }
            int leaves = 0;
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) if (ps.name.StartsWith("ATM_Leaves")) leaves++;
            r.Check(leaves == 0, $"{leaves} falling-leaf systems in the scene (they render as grey squares)");

            // Summit bunker: walls on both sides at the foot of the ladder.
            var lad = GameObject.Find("Zone06_ChurchBunker_Campsite3/Ladder_ClimbVolume");
            if (lad != null)
            {
                var foot = new Vector3(lad.transform.position.x, lad.GetComponent<Collider>().bounds.min.y + 1.2f, lad.transform.position.z);
                foreach (var dir in new[] { Vector3.forward, Vector3.back })
                    r.Check(Physics.Raycast(foot, dir, 2.5f, ~0, QueryTriggerInteraction.Ignore), $"summit bunker: open to the void at the foot of the ladder ({dir})");
            }

            var port = GameObject.Find("Zone08_AbandonedPort");
            if (port != null)
            {
                int containers = 0, warehouses = 0;
                foreach (Transform t in port.GetComponentsInChildren<Transform>())
                {
                    if (t.name.StartsWith("ShippingContainer_") && !t.name.EndsWith("_Top")) containers++;
                    if (t.name.StartsWith("Model_PortWarehouse_")) warehouses++;
                }
                r.Check(containers >= 10, $"only {containers} container spots at the port");
                r.Check(warehouses >= 2, $"only {warehouses} warehouses at the port");
            }
            r.Check(GameObject.Find("Pickup_Crowbar_T1/PickupModel") != null, "crowbar model not placed at Pickup_Crowbar_T1 (run step 6)");
        }

        /// <summary>The largest side of everything visible under go (or the largest horizontal side).</summary>
        private static float Biggest(GameObject go, bool horizontalOnly)
        {
            var s = PrefabDressing.Bounds(go).size;
            return horizontalOnly ? Mathf.Max(s.x, s.z) : Mathf.Max(s.x, Mathf.Max(s.y, s.z));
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
                int tiny = 0; string tinyEg = "";
                foreach (Transform c in slots.transform)
                {
                    if (!c.name.StartsWith("LootCrate")) { boxes++; continue; }
                    crates++;
                    float big = Biggest(c.gameObject, false);
                    if (big < 0.4f) { tiny++; tinyEg = $"{c.name} {big:0.00} m"; }
                }
                // Crates moved by hand live under Hand_Placed (their boxes follow them).
                var hp = HandPlaced.Root(false);
                if (hp != null) foreach (Transform c in hp) if (c.name.StartsWith("LootCrate")) crates++;
                r.Check(crates == boxes && boxes >= 12, $"loot crates {crates} for {boxes} slots (expected one each, 12-15 slots)");
                r.Check(tiny == 0, $"B1: {tiny} loot crates are too small to see (e.g. {tinyEg}; should be about {MustUsePropsPlacer.CrateLength} m)");
            }
            var radioModel = GameObject.Find("MilitaryRadio_Model");
            r.Check(radioModel != null, "military radio model not placed (run step 5)");
            if (radioModel != null)
            {
                float w = Biggest(radioModel, true);
                r.Check(w >= 0.3f, $"B2: military radio only {w:0.00} m wide (should be about {MustUsePropsPlacer.RadioWidth} m)");
                var table = radioModel.transform.parent.Find("Radio_Table");
                if (table != null)
                {
                    float topY = table.TransformPoint(new Vector3(0f, 0.5f, 0f)).y;
                    foreach (var n in new[] { "MilitaryRadio_Model", "RadioHeadphones_Model", "RadioBattery_Model" })
                    {
                        var m = radioModel.transform.parent.Find(n);
                        r.Check(m != null, $"B2: {n} not placed on the radio table (run step 5)");
                        if (m == null) continue;
                        var b = PrefabDressing.Bounds(m.gameObject);
                        r.Check(Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) >= 0.08f, $"B2: {n} is too small to see ({b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m)");
                        r.Check(Mathf.Abs(b.min.y - topY) < 0.05f, $"B2: {n} isn't sitting on the table (base {b.min.y:0.00}, table top {topY:0.00})");
                    }
                }
            }
            r.Check(GameObject.Find(PlayableBuilder.ChurchCablesName + "/PickupModel") != null, "connector cable model not placed in the church (run step 8)");   // moved from the generator (play-test 2)
        }
    }
}
