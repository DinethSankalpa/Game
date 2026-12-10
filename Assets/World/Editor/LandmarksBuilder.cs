using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Subject22.World
{
    /// <summary>
    /// Grey-box story buildings and set pieces for island 1, at true scale and
    /// sitting on the terrain. Every piece is a named, plain GameObject group so
    /// it can be swapped for the real asset-pack prefab later (keep the name,
    /// drop the prefab under it, delete the boxes).
    ///
    /// Scale reference: player eye 1.7 m, doors 1.2 x 2.2 m, storey 3.5 m.
    /// </summary>
    public static class LandmarksBuilder
    {
        private static Terrain _t;
        private static Material _concrete, _concreteDark, _brick, _wood, _metal, _stone, _rust, _glass, _fabric, _water;

        private static float G(float x, float z)
        {
            // Also used by the verifier's drop report outside a build, when _t isn't set yet.
            if (_t == null) _t = GameObject.Find("Terrain_Island01")?.GetComponent<Terrain>();
            return _t.SampleHeight(new Vector3(x, 0f, z)) + _t.transform.position.y;
        }

        public static void Build(Transform zonesRoot, Terrain island1)
        {
            _t = island1;
            _concrete = WorldAssets.Get("M_Concrete", new Color(0.40f, 0.39f, 0.36f), 0.1f);
            _concreteDark = WorldAssets.Get("M_ConcreteDark", new Color(0.26f, 0.26f, 0.25f), 0.08f);
            _brick = WorldAssets.Get("M_BrickRuined", new Color(0.45f, 0.30f, 0.24f), 0.05f);
            _wood = WorldAssets.Get("M_WoodOld", new Color(0.35f, 0.25f, 0.16f), 0.1f);
            _metal = WorldAssets.Get("M_MetalDark", new Color(0.20f, 0.22f, 0.22f), 0.45f, 0.7f);
            _stone = WorldAssets.Get("M_ChurchStone", new Color(0.55f, 0.53f, 0.48f), 0.05f);
            _rust = WorldAssets.Get("M_Rust", new Color(0.45f, 0.22f, 0.12f), 0.2f, 0.4f);
            _glass = WorldAssets.GetTransparent("M_GlassBox", new Color(0.75f, 0.9f, 0.95f, 0.3f));
            _fabric = WorldAssets.Get("M_Bedding", new Color(0.32f, 0.34f, 0.30f), 0.05f);
            _water = WorldAssets.GetTransparent("M_Waterfall", new Color(0.75f, 0.85f, 0.9f, 0.55f));

            var root = new GameObject("Landmarks_Greybox").transform;
            root.SetParent(zonesRoot, false);

            BuildTown(root);
            BuildCamp(root);
            BuildLakeSide(root);
            BuildSummit(root);
            BuildChurchBunker(root);
            BuildWaterfall(root);
            BuildMountainRoutes(root);
            BuildHousing(root);
            BuildLootBoxSlots(root);
            DressWithAssetPacks();
        }

        // ------------------------------------------------------------------
        // Asset-pack dressing (Flooded Grounds). Grey-box stays if the pack is missing.
        // ------------------------------------------------------------------
        private static void DressWithAssetPacks()
        {
            if (!PrefabDressing.PackPresent) return;
            PackMaterialUpgrader.ConvertAll();   // pack materials are Built-in pipeline -> pink in URP
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDressing.Prefab("Pref_Church1_A")) == null)
                PrefabDressing.ExtractAssembled();

            // Town (street runs east-west).
            var town = new (string slot, string prefab)[] {
                ("ClockBuilding_2Storey", "Pref_BrickHouse_A"), ("Ruin_A", "Pref_IndBuilding1_A"), ("Ruin_B", "Pref_IndBuilding2_A"),
                ("Ruin_C", "Pref_IndBuilding1_B"), ("Ruin_D", "Pref_BrickHouse_B"), ("Ruin_E", "Pref_IndBuilding2_B") };
            foreach (var (slot, prefab) in town)
                PrefabDressing.Dress(GameObject.Find(slot)?.transform, PrefabDressing.Prefab(prefab), 0f, _t);

            // Housing area (Act VII).
            var houses = new (string slot, string prefab)[] {
                ("House_Large_GlassBox", "Pref_Cabin2_A"), ("House_B", "Pref_Cabin1_A"), ("House_C", "Pref_Cabin1_B"), ("House_D", "Pref_Cabin2_B") };
            foreach (var (slot, prefab) in houses)
                PrefabDressing.Dress(GameObject.Find(slot)?.transform, PrefabDressing.Prefab(prefab), 0f, _t);

            // Church on the summit, nave east-west.
            PrefabDressing.Dress(GameObject.Find("Zone06_Church")?.transform, PrefabDressing.Prefab("Pref_Church1_A"), 0f, _t);

            // Real buildings are bigger than the grey-box slots: lay each row out
            // from the actual sizes so nothing overlaps or sits on the street.
            var tc = WorldLayout.TownCenter;
            ArrangeRow(new[] { "Ruin_A", "ClockBuilding_2Storey", "Ruin_B" }, tc, +1f, 4.5f + 3f, 6f);
            ArrangeRow(new[] { "Ruin_C", "Ruin_D", "Ruin_E" }, tc, -1f, 4.5f + 3f, 6f);
            var hc = WorldLayout.HousingAreaCenter;
            ArrangeRow(new[] { "House_Large_GlassBox", "House_B" }, hc, +1f, 4f, 8f);
            ArrangeRow(new[] { "House_C", "House_D" }, hc, -1f, 4f, 8f);

            Physics.SyncTransforms();
            FitStoryMarkersToInteriors();

            // Props that replace single grey boxes.
            string[] graves = { "Prop_Gravestone_A", "Prop_Gravestone_B", "Prop_Gravestone_C", "Prop_Gravestone_D", "Prop_Gravestone_E" };
            SwapBoxes("Church_Graveyard", "Grave_", i => PrefabDressing.FgProp(graves[i % graves.Length]));
            SwapBoxes("Zone02_Town_Buildings", "RustedCar_", i => PrefabDressing.FgProp(i % 2 == 0 ? "Prop_Car1_DM" : "Prop_Car_A"));
            SwapBoxes("Zone02_Town_Buildings", "StreetLight_", i => PrefabDressing.FgProp(i % 2 == 0 ? "Prop_Lamp_A" : "Prop_Lamp_B"), keepTilt: true);
            var townGroup = GameObject.Find("Zone02_Town_Buildings");
            if (townGroup != null) HandMoved.Apply(townGroup.transform, HandMoved.LightsKey, HandMoved.IsStreetLight);   // lights moved by hand

            // Wall clock lying in the rubble on the clock building's upper floor (Act I).
            var clockMarker = GameObject.Find("Prop_WallClock_2Batteries");
            if (clockMarker != null)
            {
                var c = PrefabDressing.Place(clockMarker.transform, PrefabDressing.FgProp("Prop_Clock_A"), clockMarker.transform.position, 20f, null);
                if (c != null) c.transform.position = clockMarker.transform.position + Vector3.up * 0.05f;
            }

            // Boat at the dock (Act IV).
            var boatBox = GameObject.Find("Boat_Rowing");
            if (boatBox != null)
            {
                var boat = PrefabDressing.Place(boatBox.transform.parent, PrefabDressing.FgProp("Prop_Boat_A"),
                    new Vector3(boatBox.transform.position.x + 5f, WorldLayout.GreatLakeWaterY - 0.35f, boatBox.transform.position.z), 0f, null);
                if (boat != null)
                {
                    boat.name = "Model_Boat";
                    boatBox.SetActive(false);
                    // The 11 m pack boat must lie alongside the dock, not across it (it blocked the deck):
                    // turn its long side parallel to the deck and moor it just off the deck's south edge.
                    var bb = PrefabDressing.Bounds(boat);
                    if (bb.size.z > bb.size.x) { boat.transform.Rotate(0f, 90f, 0f, Space.World); bb = PrefabDressing.Bounds(boat); }
                    var deck = GameObject.Find("Dock_Deck");
                    if (deck != null)
                    {
                        var db = deck.GetComponent<Collider>().bounds;
                        boat.transform.position += new Vector3(0f, 0f, db.min.z - 0.3f - bb.max.z);
                    }
                }
            }

            // Antenna for the Act II repair, next to the starting bunker hatch.
            var hatch = WorldLayout.BunkerHatchWorld;
            var bunker = GameObject.Find("Zone01_StartingBunker");
            if (bunker != null)
            {
                var ant = PrefabDressing.Place(bunker.transform, $"{PrefabDressing.FgRoot}/Prefabs/Buildings/Structures1/Struct_RadioTower_A.prefab",
                    new Vector3(hatch.x + 6f, 0f, hatch.z + 4f), 30f, _t, 1f, "Antenna_ActII_Repair");
                if (ant != null)
                {
                    var oldJ = ant.transform.parent.Find("Interact_AntennaJunction");
                    if (oldJ != null) Object.DestroyImmediate(oldJ.gameObject);
                    Marker(ant.transform.parent, "Interact_AntennaJunction", ant.transform.position - ant.transform.parent.position + Vector3.up * 1.2f, "Act II: repair with 20 wires + 5 scrap metal.");
                }
            }

            // Island 2: lighthouse + port office.
            var t2 = GameObject.Find("Terrain_Island02")?.GetComponent<Terrain>();
            var lhSlot = GameObject.Find("Zone09_LighthouseCompound")?.transform;
            if (lhSlot != null && t2 != null)
            {
                var lh = PrefabDressing.Dress(lhSlot, PrefabDressing.Prefab("LightHouse_A"), 45f, t2, 0.15f,
                    n => n == "Tower" || n == "Gallery_Deck" || n.StartsWith("Lamp_") || n.StartsWith("Rail_"));
                if (lh != null)
                {
                    Physics.SyncTransforms();
                    var floors = PrefabDressing.FloorsAt(lhSlot.position, lh);
                    var b = PrefabDressing.Bounds(lh);
                    float top = floors.Count > 0 ? floors[floors.Count - 1] : b.max.y - 4f;
                    foreach (var n in new[] { "Campsite4_Bedroll", "Pickup_Binoculars", "Crate_10_Batteries", "SignalFire_GlassLens_Point", "Grapple_Anchor_Top" })
                    {
                        var m = lhSlot.Find(n);
                        if (m != null) m.position = new Vector3(m.position.x, top + 0.5f, m.position.z);
                    }
                }
            }
            var port = GameObject.Find("Zone08_AbandonedPort")?.transform;
            if (port != null && t2 != null)
            {
                PrefabDressing.Place(port, PrefabDressing.Prefab("GuardHouse_A"), port.position + new Vector3(-6f, 0f, -12f), 20f, t2, 1f, "Model_PortOffice");
                PortBuilder.Build(port, t2);   // warehouses and the container yard
            }
        }

        /// <summary>
        /// Packs dressed buildings side by side along X (gap between them), centred
        /// on `centre`, each set back `setback` m from the centre line on the
        /// zSign side. Moves the whole slot so its story markers follow.
        /// </summary>
        private static void ArrangeRow(string[] slotNames, Vector3 centre, float zSign, float setback, float gap)
        {
            var slots = new List<Transform>();
            var models = new List<GameObject>();
            foreach (var n in slotNames)
            {
                var slot = GameObject.Find(n)?.transform;
                Transform model = null;
                if (slot != null) foreach (Transform c in slot) if (c.name.StartsWith("Model_")) model = c;
                if (model == null) continue;
                slots.Add(slot); models.Add(model.gameObject);
            }
            if (slots.Count == 0) return;

            float total = gap * (slots.Count - 1);
            foreach (var m in models) total += PrefabDressing.Bounds(m).size.x;
            float cursor = centre.x - total * 0.5f;
            for (int i = 0; i < slots.Count; i++)
            {
                var b = PrefabDressing.Bounds(models[i]);
                float tx = cursor + b.size.x * 0.5f;
                float tz = centre.z + zSign * (setback + b.size.z * 0.5f);
                slots[i].position += new Vector3(tx - b.center.x, 0f, tz - b.center.z);
                cursor += b.size.x + gap;

                // Re-seat on the ground at the new spot.
                b = PrefabDressing.Bounds(models[i]);
                float baseY = float.MaxValue;
                foreach (var dx in new[] { -0.45f, 0f, 0.45f })
                    foreach (var dz in new[] { -0.45f, 0f, 0.45f })
                        baseY = Mathf.Min(baseY, G(b.center.x + b.size.x * dx, b.center.z + b.size.z * dz));
                slots[i].position += Vector3.up * (baseY - 0.15f - b.min.y);
            }
        }

        /// <summary>Moves interior story markers onto the real floors of the dressed buildings.</summary>
        private static void FitStoryMarkersToInteriors()
        {
            FitClockBuilding();
            var big = GameObject.Find("House_Large_GlassBox");
            var cabin = big != null ? big.transform.Find("Model_Pref_Cabin2_A") : null;
            if (cabin != null)
            {
                var floors = PrefabDressing.FloorsAt(big.transform.position, cabin.gameObject);
                if (floors.Count > 0)
                {
                    float dy = floors[0] - big.transform.position.y;
                    foreach (Transform t in big.transform)
                        if (t.name.StartsWith("GlassBox")) t.position += Vector3.up * dy;
                }
            }
        }

        /// <summary>
        /// The Act I clock building: the rat trigger on the ground floor; the ticking clock and the knife's supply
        /// box on the floor of the upper storey, each on a clear patch of floor. The upper storey is the highest floor
        /// in the model above the ground (the ground floor is the terrain, not part of the model, so "the second floor
        /// found" used to be the roof: the clock and the box were lying up there).
        /// Absolute, so step 6 runs it again safely before the story props are set up (PlayableBuilder).
        /// </summary>
        public static string FitClockBuilding()
        {
            var clock = GameObject.Find("ClockBuilding_2Storey");
            var model = clock != null ? clock.transform.Find("Model_Pref_BrickHouse_A") : null;
            if (model == null) return "clock building: missing";
            Physics.SyncTransforms();
            Vector3 c = clock.transform.position;
            var floors = PrefabDressing.FloorsAt(c, model.gameObject);
            var terr = Terrain.activeTerrains.FirstOrDefault(t => { var tp = t.transform.position; var ts = t.terrainData.size;
                return c.x >= tp.x && c.z >= tp.z && c.x <= tp.x + ts.x && c.z <= tp.z + ts.z; });
            float ground = terr != null ? terr.SampleHeight(c) + terr.transform.position.y : c.y;
            // The ground floor is the terrain; the upper storey is the model's lowest floor above it (the ruin has no
            // ceilings; its highest surface is the roof).
            var above = floors.Where(f => f > ground + 2f).ToList();
            if (above.Count == 0) return "clock building: no upper floor";
            float upper = above.Min();
            Set(clock.transform, "Trigger_Rats_GroundFloor", new Vector3(c.x, ground + 1f, c.z));
            var clockSpot = FloorSpot(c + new Vector3(-2f, 0f, 1.5f), upper, 0.25f);
            Set(clock.transform, "Prop_WallClock_2Batteries", clockSpot + Vector3.up * 0.05f);
            return $"clock building: ground {ground:0.0}, upper floor {upper:0.0}, clock at {clockSpot}";
        }

        /// <summary>A clear patch of floor at height y near `near` (rings outward), with `radius` of room.</summary>
        private static Vector3 FloorSpot(Vector3 near, float y, float radius)
        {
            var skip = new[] { "Prop_WallClock_2Batteries", "Pickup_CanOfFood" };
            bool Ours(Collider col) => skip.Any(n => col.transform.name.StartsWith(n) || (col.transform.parent != null && col.transform.parent.name.StartsWith(n)));
            for (float r = 0f; r <= 4f; r += 0.5f)
            {
                int steps = r == 0f ? 1 : 12;
                for (int i = 0; i < steps; i++)
                {
                    float a = i * Mathf.PI * 2f / steps;
                    var p = new Vector3(near.x + Mathf.Cos(a) * r, y + 1.2f, near.z + Mathf.Sin(a) * r);
                    if (!Physics.Raycast(p, Vector3.down, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(hit.point.y - y) > 0.15f && !Ours(hit.collider)) continue;   // on furniture, not the floor
                    var blockers = Physics.OverlapSphere(new Vector3(p.x, y + radius + 0.05f, p.z), radius, ~0, QueryTriggerInteraction.Ignore);
                    if (blockers.Any(b => !Ours(b))) continue;
                    return new Vector3(p.x, y, p.z);
                }
            }
            return new Vector3(near.x, y, near.z);
        }

        private static void Set(Transform parent, string name, Vector3 world)
        {
            var t = parent.Find(name);
            if (t == null) { var go = GameObject.Find(name); t = go != null ? go.transform : null; }
            if (t != null) t.position = world;
        }

        /// <summary>Replaces grey boxes named prefix* under a group with pack props at the same spot.</summary>
        private static void SwapBoxes(string group, string prefix, System.Func<int, string> prefabFor, bool keepTilt = false)
        {
            var g = GameObject.Find(group);
            if (g == null) return;
            var boxes = new List<Transform>();
            foreach (Transform t in g.transform) if (t.name.StartsWith(prefix) && t.GetComponent<Renderer>() != null) boxes.Add(t);
            for (int i = 0; i < boxes.Count; i++)
            {
                var bx = boxes[i];
                var inst = PrefabDressing.Place(g.transform, prefabFor(i), bx.position, bx.eulerAngles.y, _t);
                if (inst == null) continue;
                inst.name = "Model_" + bx.name;
                if (keepTilt && Mathf.Abs(Mathf.DeltaAngle(0f, bx.eulerAngles.z)) > 20f)
                    inst.transform.rotation = Quaternion.Euler(0f, bx.eulerAngles.y, 80f);
                bx.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Organizer loot boxes (must-use prop): 12-15 slots across islands 1 and 2.
        /// Each slot is a 0.9 x 0.6 x 0.6 m stand-in; drop the organizer box prefab
        /// under "OrganizerLootBox_XX" and delete the stand-in. Opens with crowbar tier 2.
        /// </summary>
        private static void BuildLootBoxSlots(Transform root)
        {
            var slots = Group(root, "OrganizerLootBoxes_CrowbarT2", Vector3.zero);
            var mat = WorldAssets.Get("M_OrganizerBox_Placeholder", new Color(0.15f, 0.35f, 0.18f), 0.2f, 0.3f);
            var t = WorldLayout.TownCenter; var h = WorldLayout.HousingAreaCenter; var w = WorldLayout.WoodsCenter;
            Vector2[] island1 = {
                new Vector2(t.x - 22f, t.z + 6f), new Vector2(t.x + 24f, t.z - 6f), new Vector2(t.x + 6f, t.z + 22f),   // town
                new Vector2(w.x - 30f, w.z - 10f), new Vector2(w.x + 20f, w.z + 18f), new Vector2(-90f, 60f),          // woods
                new Vector2(115f, 60f), new Vector2(120f, 140f),                                                     // mountain shore
                new Vector2(h.x - 4f, h.z - 2f), new Vector2(h.x + 22f, h.z + 2f), new Vector2(h.x - 24f, h.z + 24f),  // housing
            };
            int i = 0;
            foreach (var p in island1)
            {
                var b = Box(slots, $"OrganizerLootBox_{i:00}", new Vector3(p.x, G(p.x, p.y) + 0.3f, p.y), new Vector3(0.9f, 0.6f, 0.6f), mat);
                b.transform.rotation = Quaternion.Euler(0f, Random(i) * 360f, 0f);
                FollowHandPlacedCrate(b.transform, i);
                i++;
            }
            // Island 2 (port, lighthouse road) - heights from that island's terrain.
            var t2 = GameObject.Find("Terrain_Island02") != null ? GameObject.Find("Terrain_Island02").GetComponent<Terrain>() : null;
            Vector2[] island2 = { new Vector2(360f, 162f), new Vector2(384f, 140f), new Vector2(402f, 205f), new Vector2(414f, 232f) };
            foreach (var p in island2)
            {
                float y = t2 != null ? t2.SampleHeight(new Vector3(p.x, 0f, p.y)) + t2.transform.position.y : WorldLayout.Island2BaseY;
                var b = Box(slots, $"OrganizerLootBox_{i:00}", new Vector3(p.x, y + 0.3f, p.y), new Vector3(0.9f, 0.6f, 0.6f), mat);
                b.transform.rotation = Quaternion.Euler(0f, Random(i) * 360f, 0f);
                FollowHandPlacedCrate(b.transform, i);
                i++;
            }
        }

        /// <summary>
        /// A crate model moved by hand (Hand_Placed/LootCrate_XX): its loot box (the loot and the sparkle) goes under it,
        /// facing the same way, instead of at the generated spot.
        /// </summary>
        private static void FollowHandPlacedCrate(Transform box, int i)
        {
            var root = HandPlaced.Root(false);
            var crate = root != null ? root.Find($"LootCrate_{i:00}") : null;
            if (crate == null) return;
            var rs = crate.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            box.SetPositionAndRotation(new Vector3(b.center.x, b.min.y + box.lossyScale.y * 0.5f, b.center.z),
                Quaternion.Euler(0f, crate.eulerAngles.y, 0f));
        }

        // ------------------------------------------------------------------
        // Zone 2 - Abandoned town & playground (Act I)
        // ------------------------------------------------------------------
        private static void BuildTown(Transform root)
        {
            var town = Group(root, "Zone02_Town_Buildings", WorldLayout.TownCenter);
            var c = WorldLayout.TownCenter;

            // Street running east-west through the block.
            Slab(town, "Street_Asphalt", new Vector3(c.x, G(c.x, c.z) + 0.02f, c.z), new Vector3(100f, 0.06f, 9f), _concreteDark, 0f);

            // Clock building: 2 storeys, ground-floor rats, upper floor clock.
            var clock = Building(town, "ClockBuilding_2Storey", new Vector3(c.x + 4f, 0f, c.z + 14f), new Vector2(10f, 8f), 2, _brick, 180f, 0.25f);
            var up = clock.position.y + 3.5f;
            Marker(clock, "Trigger_Rats_GroundFloor", new Vector3(0f, 1f, 0f), "Act I: rat squeak trigger.");
            Marker(clock, "Prop_WallClock_2Batteries", new Vector3(-3f, 3.5f + 1.6f, 3.6f), "Act I: ticking clock (2 batteries).");
            _ = up;

            // Other ruins along both sides of the street.
            Building(town, "Ruin_A", new Vector3(c.x - 30f, 0f, c.z + 14f), new Vector2(12f, 9f), 2, _concrete, 180f, 0.55f);
            Building(town, "Ruin_B", new Vector3(c.x + 30f, 0f, c.z + 15f), new Vector2(9f, 9f), 1, _brick, 180f, 0.4f);
            Building(town, "Ruin_C", new Vector3(c.x - 18f, 0f, c.z - 15f), new Vector2(14f, 9f), 2, _concrete, 0f, 0.6f);
            Building(town, "Ruin_D", new Vector3(c.x + 12f, 0f, c.z - 15f), new Vector2(10f, 10f), 1, _brick, 0f, 0.35f);
            Building(town, "Ruin_E", new Vector3(c.x + 36f, 0f, c.z - 14f), new Vector2(8f, 8f), 1, _concrete, 0f, 0.7f);

            // Rusted cars and fallen street lights.
            Vector3[] cars = { new Vector3(-8f, 0f, 2f), new Vector3(15f, 0f, -2.5f), new Vector3(-26f, 0f, -1.5f) };
            for (int i = 0; i < cars.Length; i++)
            {
                var p = new Vector3(c.x + cars[i].x, 0f, c.z + cars[i].z);
                var car = Box(town, "RustedCar_" + i, new Vector3(p.x, G(p.x, p.z) + 0.75f, p.z), new Vector3(1.8f, 1.5f, 4.4f), _rust);
                car.transform.rotation = Quaternion.Euler(0f, 80f + i * 17f, i == 1 ? 6f : 0f);
            }
            for (int i = 0; i < 4; i++)
            {
                var p = new Vector3(c.x - 40f + i * 26f, 0f, c.z + 5.5f);
                var pole = Box(town, "StreetLight_" + i, new Vector3(p.x, G(p.x, p.z) + 3f, p.z), new Vector3(0.2f, 6f, 0.2f), _metal);
                if (i % 2 == 1) pole.transform.rotation = Quaternion.Euler(0f, 0f, 70f);
            }

            // Playground on the west edge.
            var pg = Group(town, "Playground_West", new Vector3(c.x - 48f, 0f, c.z + 2f));
            float py = G(pg.position.x, pg.position.z);
            Box(pg, "Swing_Frame_L", new Vector3(pg.position.x - 2f, py + 1.4f, pg.position.z), new Vector3(0.15f, 2.8f, 0.15f), _rust);
            Box(pg, "Swing_Frame_R", new Vector3(pg.position.x + 2f, py + 1.4f, pg.position.z), new Vector3(0.15f, 2.8f, 0.15f), _rust);
            Box(pg, "Swing_Bar", new Vector3(pg.position.x, py + 2.8f, pg.position.z), new Vector3(4.2f, 0.15f, 0.15f), _rust);
            var slide = Box(pg, "Slide", new Vector3(pg.position.x + 6f, py + 1f, pg.position.z + 4f), new Vector3(0.8f, 0.1f, 4.5f), _metal);
            slide.transform.rotation = Quaternion.Euler(28f, 0f, 0f);
            var dogSpot = new Vector3(-10f, 1f, -4f);
            Marker(town, "Spawn_MutatedDog_ActI", dogSpot, "Act I: mutated dog (120 HP).");
            Marker(town, "Prop_MetalBox_RustyKnifePry", dogSpot + Subject22.Story.MacheteBox.SpawnOffset - Vector3.up,
                "Act I: pry the metal box for the machete after killing the dog.");
        }

        // ------------------------------------------------------------------
        // Zone 3 - Abandoned camp (Act II)
        // ------------------------------------------------------------------
        private static void BuildCamp(Transform root)
        {
            var c = WorldLayout.CampCenter;
            var camp = Group(root, "Zone03_AbandonedCamp", new Vector3(c.x, G(c.x, c.z), c.z));

            var tentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/kawetofe_Assets/medievalTentSmall/MedievalTentSmall.prefab");
            Vector3[] tents = { new Vector3(-5f, 0f, 3f), new Vector3(4f, 0f, 5f) };
            for (int i = 0; i < tents.Length; i++)
            {
                // A tent the user placed by hand (Subject 22 > Keep Selected As Hand-Placed) wins over the generated one.
                if (HandPlaced.Has("Tent_" + i)) continue;
                var p = camp.position + tents[i];
                p.y = G(p.x, p.z);
                if (tentPrefab != null)
                {
                    var t = (GameObject)PrefabUtility.InstantiatePrefab(tentPrefab, camp);
                    t.name = "Tent_" + i;
                    // The tent mesh is modelled Z-up and the pack prefab tilts it only -64.5 deg,
                    // so stand it upright (-90 on X), turn it, then sit it on the ground.
                    // Dineth (8 Dec): this tent rotation is exactly right. The pack's default isn't upright; keep this as it is.
                    t.transform.rotation = Quaternion.Euler(0f, 160f + i * 50f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
                    t.transform.position = p;
                    var tb = PrefabDressing.Bounds(t);
                    t.transform.position += new Vector3(p.x - tb.center.x, p.y - 0.05f - tb.min.y, p.z - tb.center.z);
                }
                else Box(camp, "Tent_" + i, p + Vector3.up, new Vector3(2.5f, 2f, 3f), _fabric);
            }
            var fire = WorldAssets.Cylinder(camp, "Campfire_Extinguished", Vector3.zero, new Vector3(1.4f, 0.1f, 1.4f), _concreteDark);
            fire.transform.position = camp.position + new Vector3(0f, 0.1f, 0f);
            Box(camp, "Generator_Broken", camp.position + new Vector3(3f, 0.45f, -3f), new Vector3(1.2f, 0.9f, 0.8f), _rust);
            Marker(camp, "Loot_Bag_5Scrap_15Wires", new Vector3(3.5f, 0.3f, -1.8f), "Act II: near generator.");
            Marker(camp, "Pickup_RustySword", new Vector3(-2f, 0.3f, -2f), "Act II.");
            Marker(camp, "Decal_BloodTrail_Start", new Vector3(1f, 0.05f, 6f), "Blood trail leads north-east toward the pond / cave.");
            Marker(camp, "Spawn_WhiteWolf_ActII", new Vector3(0f, 1f, 9f), "Act II: white wolf (200 HP).");
        }

        // ------------------------------------------------------------------
        // Zone 5 - Rock shelter campsite, dock & boat (Acts IV-V)
        // ------------------------------------------------------------------
        private static void BuildLakeSide(Transform root)
        {
            var rs = WorldLayout.RockShelter;
            var shelter = Group(root, "Campsite2_RockShelter", new Vector3(rs.x, G(rs.x, rs.z), rs.z));
            var rock = Island01Builder.RockMaterial();
            // Back wall on the south side, so it never stands in front of the cave exit.
            var roof = Box(shelter, "Overhang_Rock", shelter.position + new Vector3(0f, 4.2f, -2.5f), new Vector3(8f, 1.6f, 7f), rock);
            roof.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
            Box(shelter, "Overhang_BackWall", shelter.position + new Vector3(0f, 2f, -5.5f), new Vector3(8f, 4.5f, 1.5f), rock);
            var fire = WorldAssets.Cylinder(shelter, "Campfire", Vector3.zero, new Vector3(1.2f, 0.1f, 1.2f), _concreteDark);
            fire.transform.position = shelter.position + new Vector3(0f, 0.1f, 0f);
            // In the firelight (play-test: 3.8 m from the fire, the bag couldn't be seen at night): its foot ~1.3 m from the fire.
            Box(shelter, "Bedroll", shelter.position + new Vector3(1.6f, 0.1f, -2.3f), new Vector3(0.9f, 0.15f, 2f), _fabric);
            Marker(shelter, "FastTravel_Campsite2", new Vector3(0f, 0.5f, 0f), "Campsite #2 (eat, craft, sleep, fast travel).");

            // Dock on the lake's west shore with the boat + lantern (Act IV).
            float waterY = WorldLayout.GreatLakeWaterY;
            var dockStart = new Vector3(4f, 0f, 104f);
            // Start the deck where the ~40 degree bank comes down to deck height, so the dock isn't
            // buried in the rock-shelter slope and the player can walk down onto it.
            for (int s = 0; s < 80 && G(dockStart.x, dockStart.z) > waterY + 0.6f; s++) dockStart.x += 0.5f;
            dockStart.x -= 1f;
            var dock = Group(root, "Dock_Boat_Lantern", new Vector3(dockStart.x, waterY, dockStart.z));
            Box(dock, "Dock_Deck", new Vector3(dockStart.x + 6f, waterY + 0.6f, dockStart.z), new Vector3(14f, 0.25f, 2.6f), _wood);
            for (int i = 0; i < 4; i++)
                Box(dock, "Dock_Post_" + i, new Vector3(dockStart.x + 1f + i * 3.6f, waterY - 1f, dockStart.z + 1.4f), new Vector3(0.25f, 3.5f, 0.25f), _wood);
            Box(dock, "Boat_Rowing", new Vector3(dockStart.x + 9f, waterY + 0.25f, dockStart.z - 2.6f), new Vector3(1.4f, 0.6f, 4.2f), _wood)
                .transform.rotation = Quaternion.Euler(0f, 85f, 0f);
            Marker(dock, "Pickup_Lantern", new Vector3(9f, 1f, -2.6f), "Act IV: boat lantern.");
            // On the line from the dock to the mountain's boat landing, 31 m short of it.
            var landing = Island01Builder.BoatLandingPoint();
            var toDock = (new Vector3(dockStart.x + 9f, 0f, dockStart.z) - new Vector3(landing.x, 0f, landing.z)).normalized;
            var brk = new Vector3(landing.x, waterY, landing.z) + toDock * 31f;
            Marker(dock, "Trigger_BoatBreak_9sFromEastShore", brk - dock.position, "Act IV: ~31 m (9 s rowing) from the mountain boat landing.");

            // Sunken boats with trinkets.
            Box(root, "SunkenBoat_A_Ironhide", new Vector3(30f, WorldLayout.GreatLakeBedY + 0.4f, 95f), new Vector3(1.6f, 0.8f, 4.5f), _wood)
                .transform.rotation = Quaternion.Euler(12f, 40f, 20f);
            Box(root, "SunkenBoat_B_RadShield", new Vector3(68f, WorldLayout.GreatLakeBedY + 0.4f, 122f), new Vector3(1.6f, 0.8f, 4.5f), _wood)
                .transform.rotation = Quaternion.Euler(-8f, 120f, -25f);
        }

        // ------------------------------------------------------------------
        // Zone 6 - Summit: church + graveyard (Acts IV-V)
        // ------------------------------------------------------------------
        private static void BuildSummit(Transform root)
        {
            var cc = WorldLayout.ChurchCenter;
            float gy = G(cc.x, cc.z);
            var church = Group(root, "Zone06_Church", new Vector3(cc.x, gy, cc.z));

            // Nave 20 x 10 m, 7 m walls, door on the west gable (facing the climb).
            const float L = 20f, W = 10f, H = 7f, th = 0.6f;
            Box(church, "Floor", church.position + new Vector3(0f, 0.15f, 0f), new Vector3(L, 0.3f, W), _stone);
            Box(church, "Wall_North", church.position + new Vector3(0f, H * 0.5f, W * 0.5f), new Vector3(L, H, th), _stone);
            Box(church, "Wall_South", church.position + new Vector3(0f, H * 0.5f, -W * 0.5f), new Vector3(L, H, th), _stone);
            Box(church, "Wall_East_Apse", church.position + new Vector3(L * 0.5f, H * 0.5f, 0f), new Vector3(th, H, W), _stone);
            // West gable with a 2 m x 3 m doorway.
            Box(church, "Wall_West_L", church.position + new Vector3(-L * 0.5f, H * 0.5f, -3f), new Vector3(th, H, 4f), _stone);
            Box(church, "Wall_West_R", church.position + new Vector3(-L * 0.5f, H * 0.5f, 3f), new Vector3(th, H, 4f), _stone);
            Box(church, "Wall_West_Lintel", church.position + new Vector3(-L * 0.5f, 3f + (H - 3f) * 0.5f, 0f), new Vector3(th, H - 3f, 2f), _stone);
            // Pitched roof (two slabs), part collapsed.
            var r1 = Box(church, "Roof_N", church.position + new Vector3(0f, H + 1.8f, 2.6f), new Vector3(L + 1f, 0.35f, 6.4f), _wood);
            r1.transform.rotation = Quaternion.Euler(-35f, 0f, 0f);
            var r2 = Box(church, "Roof_S_Broken", church.position + new Vector3(3f, H + 1.8f, -2.6f), new Vector3(L - 7f, 0.35f, 6.4f), _wood);
            r2.transform.rotation = Quaternion.Euler(35f, 0f, 0f);
            // Bell tower over the west door.
            Box(church, "BellTower", church.position + new Vector3(-L * 0.5f - 2f, 8f, 0f), new Vector3(4f, 16f, 4f), _stone);
            // Pews.
            for (int i = 0; i < 6; i++)
                for (int s = -1; s <= 1; s += 2)
                    Box(church, $"Pew_{i}_{(s < 0 ? "S" : "N")}", church.position + new Vector3(-6f + i * 2.4f, 0.5f, s * 2.4f), new Vector3(0.5f, 0.9f, 3.2f), _wood);
            Marker(church, "Loot_ChurchCrates", new Vector3(8f, 0.5f, 3f), "Act IV church supplies.");

            // Graveyard (Act V burial).
            var gc = WorldLayout.GraveyardCenter;
            var yard = Group(root, "Church_Graveyard", new Vector3(gc.x, G(gc.x, gc.z), gc.z));
            for (int i = 0; i < 12; i++)
            {
                var p = yard.position + new Vector3(-7.5f + (i % 6) * 3f, 0f, (i / 6) * 3.5f - 1.75f);
                Box(yard, "Grave_" + i, new Vector3(p.x, G(p.x, p.z) + 0.5f, p.z), new Vector3(0.6f, 1f, 0.15f), _stone)
                    .transform.rotation = Quaternion.Euler(Random(i) * 10f - 5f, 0f, Random(i + 7) * 12f - 6f);
            }
            Marker(yard, "Burial_Spot_ActV", new Vector3(6f, 0.2f, 4f), "Act V: bury the woman.");

            // Ledge pond bathing point + island 2 viewpoint (Act VI).
            var lp = WorldLayout.LedgePondCenter;
            Marker(root, "Viewpoint_LedgePond_Island2Reveal", new Vector3(lp.x + 4f, WorldLayout.LedgePondWaterY + 1.7f, lp.z), "Act VI: bathe here; first sight of island 2 + bridge.").position =
                new Vector3(lp.x + 4f, WorldLayout.LedgePondWaterY + 1.7f, lp.z);
        }

        // ------------------------------------------------------------------
        // Church bunker - campsite #3 (Act IV): dark until the solar cable is connected
        // ------------------------------------------------------------------
        private static void BuildChurchBunker(Transform root)
        {
            var hatch = WorldLayout.ChurchBunkerHatch;
            float ground = G(hatch.x, hatch.z);
            float floor = WorldLayout.ChurchBunkerFloorY;
            var b = Group(root, "Zone06_ChurchBunker_Campsite3", new Vector3(hatch.x, ground, hatch.z));

            const float shaft = 1.6f, wallT = 0.3f;
            float depth = ground - floor;

            // Hatch frame + lid (opens in Act IV).
            Box(b, "Hatch_Frame", new Vector3(hatch.x, ground + 0.15f, hatch.z), new Vector3(shaft + 0.6f, 0.3f, shaft + 0.6f), _concreteDark, false);
            var lid = Box(b, "Hatch_Lid", new Vector3(hatch.x, ground + 0.34f, hatch.z), new Vector3(shaft, 0.08f, shaft), _metal);
            Marker(lid.transform, "Interact_OpenHatch", Vector3.up * 0.5f, "Act IV: 'Hello? Anyone inside?' -> foul stench.");

            // Shaft walls (ground -> corridor ceiling) + ladder.
            float ceil = floor + 2.6f;
            float sh = ground - ceil;
            Vector3 sc = new Vector3(hatch.x, ceil + sh * 0.5f, hatch.z);
            Box(b, "Shaft_N", sc + new Vector3(0f, 0f, shaft * 0.5f + wallT * 0.5f), new Vector3(shaft + wallT * 2f, sh, wallT), _concrete);
            Box(b, "Shaft_S", sc + new Vector3(0f, 0f, -shaft * 0.5f - wallT * 0.5f), new Vector3(shaft + wallT * 2f, sh, wallT), _concrete);
            Box(b, "Shaft_E", sc + new Vector3(shaft * 0.5f + wallT * 0.5f, 0f, 0f), new Vector3(wallT, sh, shaft), _concrete);
            Box(b, "Shaft_W", sc + new Vector3(-shaft * 0.5f - wallT * 0.5f, 0f, 0f), new Vector3(wallT, sh, shaft), _concrete);
            var ladder = Group(b, "Ladder", hatch);
            for (int i = 0; i < Mathf.CeilToInt(depth / 0.3f); i++)
                Box(ladder, "Rung_" + i, new Vector3(hatch.x + 0.6f, floor + 0.3f + i * 0.3f, hatch.z), new Vector3(0.06f, 0.06f, 0.6f), _metal, false);
            Marker(ladder, "Ladder_Climbable", new Vector3(0.6f, -depth * 0.5f, 0f), "Ladder volume: ground -> bunker floor.").position =
                new Vector3(hatch.x + 0.6f, floor + depth * 0.5f, hatch.z);

            // Corridor: 2.4 m wide, 2.6 m high, 14 m long, running west from the shaft.
            const float cw = 2.4f, ch = 2.6f, cl = 14f;
            float cx0 = hatch.x - shaft * 0.5f;           // corridor starts at the shaft's west side
            Vector3 cmid = new Vector3(cx0 - cl * 0.5f, floor, hatch.z);
            Box(b, "Corridor_Floor", cmid + new Vector3(1f, -0.15f, 0f), new Vector3(cl + 2f + shaft, 0.3f, cw + 0.6f), _concrete);
            Box(b, "Corridor_Ceiling", cmid + new Vector3(0f, ch + 0.15f, 0f), new Vector3(cl, 0.3f, cw + 0.6f), _concrete);
            // The side walls run on past the corridor to the shaft's far wall, so the foot of the ladder
            // is closed in (it used to be open to the void on both sides, bug B13).
            float wallEnd = hatch.x + shaft * 0.5f + 0.3f, wallStart = cx0 - cl;
            Vector3 wmid = new Vector3((wallStart + wallEnd) * 0.5f, floor, hatch.z);
            Box(b, "Corridor_Wall_N", wmid + new Vector3(0f, ch * 0.5f, cw * 0.5f + 0.15f), new Vector3(wallEnd - wallStart, ch, 0.3f), _concrete);
            Box(b, "Corridor_Wall_S", wmid + new Vector3(0f, ch * 0.5f, -cw * 0.5f - 0.15f), new Vector3(wallEnd - wallStart, ch, 0.3f), _concrete);
            // Ceiling strips either side of the shaft over that last stretch (the corridor is wider than the shaft,
            // so without them two slots opened up to the sky beside the ladder).
            float sideW = cw * 0.5f + 0.3f - (shaft * 0.5f + wallT);
            for (int sd = -1; sd <= 1; sd += 2)
                Box(b, sd > 0 ? "Corridor_Ceiling_ShaftN" : "Corridor_Ceiling_ShaftS",
                    new Vector3((cx0 + wallEnd) * 0.5f, floor + ch + 0.15f, hatch.z + sd * (shaft * 0.5f + wallT + sideW * 0.5f)),
                    new Vector3(wallEnd - cx0, 0.3f, sideW), _concrete);
            Box(b, "ShaftBase_Wall_E", new Vector3(hatch.x + shaft * 0.5f + 0.15f, floor + ch * 0.5f, hatch.z), new Vector3(0.3f, ch, cw + 0.6f), _concrete);

            // Corridor lights: off until powered.
            var lights = Group(b, "Corridor_Lights_PoweredByCable", cmid);
            for (int i = 0; i < 4; i++)
            {
                var lgo = new GameObject("CorridorLight_" + i);
                lgo.transform.SetParent(lights, false);
                lgo.transform.position = cmid + new Vector3(-cl * 0.5f + 2f + i * 3.4f, ch - 0.2f, 0f);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point; l.range = 6f; l.intensity = 2f; l.color = new Color(1f, 0.9f, 0.7f);
                lgo.SetActive(false);
            }

            // End room 6 x 6 m.
            const float rw = 6f;
            Vector3 rc = new Vector3(cx0 - cl - rw * 0.5f, floor, hatch.z);
            Box(b, "Room_Floor", rc + new Vector3(0f, -0.15f, 0f), new Vector3(rw, 0.3f, rw), _concrete);
            Box(b, "Room_Ceiling", rc + new Vector3(0f, ch + 0.15f, 0f), new Vector3(rw, 0.3f, rw), _concrete);
            Box(b, "Room_Wall_W", rc + new Vector3(-rw * 0.5f - 0.15f, ch * 0.5f, 0f), new Vector3(0.3f, ch, rw), _concrete);
            Box(b, "Room_Wall_N", rc + new Vector3(0f, ch * 0.5f, rw * 0.5f + 0.15f), new Vector3(rw + 0.6f, ch, 0.3f), _concrete);
            Box(b, "Room_Wall_S", rc + new Vector3(0f, ch * 0.5f, -rw * 0.5f - 0.15f), new Vector3(rw + 0.6f, ch, 0.3f), _concrete);
            // East wall of the room with the corridor opening.
            float side = (rw - cw) * 0.5f;
            Box(b, "Room_Wall_E_N", rc + new Vector3(rw * 0.5f + 0.15f, ch * 0.5f, cw * 0.5f + side * 0.5f), new Vector3(0.3f, ch, side), _concrete);
            Box(b, "Room_Wall_E_S", rc + new Vector3(rw * 0.5f + 0.15f, ch * 0.5f, -cw * 0.5f - side * 0.5f), new Vector3(0.3f, ch, side), _concrete);

            Box(b, "Bed", rc + new Vector3(-2f, 0.3f, 1.8f), new Vector3(2f, 0.6f, 1f), _fabric);
            Marker(b, "DeadWoman_Remains", rc + new Vector3(-1.6f, 0.4f, 1.8f) - b.position, "Act IV: the girl. 'Damn... too late.'");
            Marker(b, "Loot_2Batteries_Tape_Wires", rc + new Vector3(2f, 0.9f, -2.2f) - b.position, "Act IV.");
            Marker(b, "Pickup_Crowbar_T1", rc + new Vector3(2.5f, 0.5f, 2.2f) - b.position, "Act IV: crowbar tier 1.");
            Marker(b, "FastTravel_Campsite3", rc + new Vector3(0f, 0.5f, 0f) - b.position, "Campsite #3 - unlocks fast travel.");

            // Solar generator + cable connector on the surface next to the hatch.
            var gen = Group(b, "SolarGenerator_CablePuzzle", new Vector3(hatch.x + 5f, ground, hatch.z + 3f));
            var panel = Box(gen, "SolarPanel", gen.position + new Vector3(0f, 1.4f, 0f), new Vector3(2.4f, 0.08f, 1.4f), _metal);
            panel.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
            Box(gen, "Panel_Stand", gen.position + new Vector3(0f, 0.6f, 0f), new Vector3(0.15f, 1.2f, 0.15f), _metal);
            Box(gen, "Battery_Box", gen.position + new Vector3(1.6f, 0.4f, 0f), new Vector3(0.8f, 0.8f, 0.6f), _metal);
            Marker(gen, "Interact_CableConnector", new Vector3(1.6f, 1f, -0.5f), "Act IV: connect cable -> enable Corridor_Lights_PoweredByCable.");
        }

        // ------------------------------------------------------------------
        // Waterfall + stepping-stone descent (Acts IV, VI)
        // ------------------------------------------------------------------
        private static void BuildWaterfall(Transform root)
        {
            var top = WorldLayout.WaterfallTop;
            var bottom = WorldLayout.WaterfallBase;
            var wf = Group(root, "Waterfall_And_Descent", top);

            // Find the lip: where the ground drops off the plateau toward the lower lake.
            Vector3 dir = bottom - top; dir.y = 0f; dir.Normalize();
            Vector3 lip = top;
            for (int i = 0; i < 60; i++) { var n = lip + dir * 0.5f; if (G(n.x, n.z) < top.y - 2f) break; lip = n; }
            var pts = BuildFallingWater(wf, top, lip, dir);
            BuildDescent(wf, top, dir);
            WaterfallFx.Build(wf, pts, dir);
        }

        static readonly Color DescentStoneTint = new Color(0.72f, 0.68f, 0.63f);

        /// <summary>
        /// The Act VI way down the waterfall cliff (TODO W1, W2), south of the falls:
        /// - a switchback trail of stone ledges, each beside the one above and at most 4.5 m lower (walk off the end, land on the next);
        /// - at y 95 the eagle-fight platform (Descent_Platform_EagleFight, at least 6 x 5 m, Spawn_Eagle_Descent on it);
        /// - more ledges down to y 65, the grappling-hook platform (Descent_Platform_GrapplingHook) with the hook pickup
        ///   and RappelAnchor_1 on its outer edge. Below it there are no ledges: the rest needs the hook;
        /// - rope 1 drops to Descent_Platform_RappelLanding (with RappelAnchor_2), and rope 2 to the foot of the cliff.
        /// The ropes themselves (GrappleRope) are added by step 8 at the RappelAnchor_* markers.
        /// </summary>
        private static void BuildDescent(Transform wf, Vector3 top, Vector3 dir)
        {
            var ledges = Group(wf, "Descent_Ledges", top);
            var ledgeStones = Group(wf, "Descent_LedgeStones", top);
            var platforms = Group(wf, "Descent_Platforms", top);
            float eagleY = WorldLayout.DescentEaglePlatformY, hookY = WorldLayout.DescentHookPlatformY;

            // A trail of stone ledges down the cliff (B17: the old ledges sat almost straight under each other, so there
            // was nothing to drop onto). Each step is 4-4.5 m under the one above. The cliff leans out as it drops, so
            // where the next step can go depends on the rock there: each one is placed by trying spots in turn (beside
            // the step above, partly beside it, or in front of and below it, with deeper ledges where needed) and
            // keeping the first one that walking off the step above really lands on (DropLands, the same test the
            // verifier runs). Beside is preferred: the trail then switches back and forth along the cliff.
            // gap < 0: a ledge's near end tucks 0.4 m under the end of the step above, so there is ledge right under the
            // edge however the cliff curves (with a 0.3 m gap the curve opened it up and stepping off missed, as
            // Logs/DescentDebug.txt showed under the eagle platform). There's 4 m of head room over the tucked part.
            const float ledgeWidth = 3.6f, gap = -0.4f, maxDrop = 4.5f;
            float[] ledgeFronts = { 1.9f, 2.6f, 3.3f, 4.0f };   // how far a ledge reaches out past the rock face
            float ang = Mathf.Atan2(dir.z, dir.x) - 0.25f;   // where the trail is round the mountain: starts just south of the falls
            float sign = -1f;      // which way the next step goes along the cliff: +1 south (smaller angle), -1 back north
            float prevHalf = 0f;   // half the length of the last step placed
            BoxCollider prev = null;
            bool prevIsLedge = true;
            int idx = 0;
            Vector3 Dir(float a) => new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float AngleFor(float metres, float s, float h) => ang - s * metres / Mathf.Max(10f, CliffDistance(Dir(ang), h, Vector3.zero));

            GameObject MakeLedge(float a, float h, float front)
            {
                var d = Dir(a);
                var go = Box(ledges, "Ledge_" + idx, CliffPoint(d, h) + d * ((front - 0.3f) * 0.5f) + Vector3.down * 0.25f,
                    new Vector3(ledgeWidth, 0.5f, front + 0.3f), _stone);   // the back is 0.3 m into the rock
                go.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
                return go;
            }

            // Tries each (direction, distance along the cliff, ledge reach) in order and keeps the first that the step
            // above drops onto. If none does, it keeps the first and the verifier names it.
            GameObject Place(float h, List<(float s, float along, float front)> spots, System.Func<float, float, GameObject> make, bool switchBack)
            {
                foreach (var spot in spots)
                {
                    float a = AngleFor(spot.along, spot.s, h);
                    var go = make(a, spot.front);
                    Physics.SyncTransforms();
                    var col = StepCollider(go);
                    if (prev == null || (col != null && !Buried(col) && DropLands(prev, col, prevIsLedge)))
                    {
                        ang = a;
                        sign = switchBack && spot.along > 0f ? -spot.s : spot.s;
                        return go;
                    }
                    Object.DestroyImmediate(go);
                }
                var first = spots[0];
                Debug.LogWarning($"Waterfall descent: no spot at y {h:0.0} that the step above drops onto; details in Logs/DescentDebug.txt.");
                WriteDropReport(prev, h, spots.Count);
                ang = AngleFor(first.along, first.s, h);
                sign = switchBack ? -first.s : first.s;
                return make(ang, first.front);
            }

            void Ledge(float h)
            {
                var spots = new List<(float, float, float)>();
                if (prev == null) spots.Add((sign, 0f, ledgeFronts[0]));
                else
                {
                    float beside = prevHalf + gap + ledgeWidth * 0.5f;
                    // First, ledges sized from the rock itself: beside the end of the step above, find where there is
                    // open air down to this height, and reach the ledge out to there (the cliff bulges differently
                    // at every spot, so fixed reaches can all miss, as off the eagle platform's far end).
                    foreach (float s in new[] { sign, -sign })
                        foreach (float front in MeasuredReaches(prev, s, h, AngleFor(beside, s, h)))
                            spots.Add((s, beside, front));
                    foreach (float s in new[] { sign, -sign })
                        foreach (float along in new[] { beside, beside + 1.2f, beside * 0.6f, 0f })
                            foreach (float front in ledgeFronts)
                                spots.Add((s, along, front));
                }
                var ledge = Place(h, spots, (a, front) => MakeLedge(a, h, front), true);
                StoneLibrary.Skin(ledge, idx, 1.12f, true, ledgeStones, DescentStoneTint);
                prev = ledge.GetComponent<BoxCollider>();
                prevIsLedge = true;
                prevHalf = ledgeWidth * 0.5f;
                idx++;
            }

            // Platforms carry on south (away from the falls and the east climb wall), and the trail leaves them past
            // their far end. The guard stones block their front, so only their ends count for dropping off.
            Transform PlatformStep(string name, float h, Vector2 size, string anchor)
            {
                float half = size.x * 0.5f, beside = prevHalf + gap + half;
                var spots = new List<(float, float, float)>();
                foreach (float along in new[] { beside, half, 0f, beside + 1.5f })
                    spots.Add((1f, along, 0f));
                var p = Place(h, spots, (a, unusedFront) => Platform(platforms, name, Dir(a), h, size, idx, anchor, out float unusedRadius).gameObject, false).transform;
                prev = StepCollider(p.gameObject);
                prevIsLedge = false;
                prevHalf = half;
                idx++;
                return p;
            }

            // Ledges evenly down to the next platform, no drop more than maxDrop.
            float y = top.y - 5f;
            void LedgesDownTo(float platformY)
            {
                int n = Mathf.CeilToInt((y - platformY) / maxDrop);
                float step = (y - platformY) / n;
                for (int k = 0; k < n; k++) Ledge(y - k * step);
                y = platformY;
            }

            LedgesDownTo(eagleY);
            var eagle = PlatformStep("Descent_Platform_EagleFight", eagleY, WorldLayout.DescentEaglePlatformSize, null);
            Marker(eagle, "Spawn_Eagle_Descent", new Vector3(0f, 0.5f, 0f), "Act VI: the eagle attacks on this platform (TODO A4).");

            y -= (eagleY - hookY) / Mathf.CeilToInt((eagleY - hookY) / maxDrop);   // the first ledge under the eagle platform
            LedgesDownTo(hookY);
            var hookSize = WorldLayout.DescentHookPlatformSize;
            var hookPlatform = PlatformStep("Descent_Platform_GrapplingHook", hookY, hookSize, "RappelAnchor_1");
            Vector3 hookDir = hookPlatform.forward;
            Marker(hookPlatform, "Pickup_GrapplingHook_Y65", new Vector3(-hookSize.x * 0.25f, 0.3f, -hookSize.y * 0.15f), "Act VI: grappling hook halfway down.");
            // Below here there are no ledges: the rest of the way needs the hook.

            // Rope 1 hangs straight down from RappelAnchor_1. Where it meets the rock, a small landing platform
            // carries RappelAnchor_2 for rope 2 down to the foot of the cliff (or into the lower lake).
            var anchor1 = hookPlatform.Find("RappelAnchor_1");
            Vector3 ropeFoot = anchor1.position + hookDir * RopeOut;
            float rockUnder = G(ropeFoot.x, ropeFoot.z);
            if (rockUnder > WorldLayout.LowerLakeWaterY + 6f && rockUnder < hookY - 6f)
                Platform(platforms, "Descent_Platform_RappelLanding", hookDir, rockUnder + 0.4f, WorldLayout.DescentLandingSize, idx + 7, "RappelAnchor_2", out _);
        }

        /// <summary>
        /// Ledge reaches (how far out past the rock face, at angle <paramref name="ang"/> and height h) that put a ledge
        /// under the spots beside one end of <paramref name="upper"/> where the drop is open air all the way down:
        /// the terrain under the 0.4, 1.4 and 2.4 m spots past the end is below h. Best (shortest) first, at most two.
        /// Side <paramref name="s"/> +1 is the south end (the step's +right), -1 the north end.
        /// </summary>
        private static List<float> MeasuredReaches(BoxCollider upper, float s, float h, float ang)
        {
            var result = new List<float>();
            var t = upper.transform;
            Vector3 c = t.TransformPoint(upper.center);
            Vector3 right = t.right, fwd = t.forward;
            right.y = 0f; fwd.y = 0f; right.Normalize(); fwd.Normalize();
            float halfW = upper.size.x * 0.5f * t.lossyScale.x, halfD = upper.size.z * 0.5f * t.lossyScale.z;
            var mc = WorldLayout.MountainCenter;
            var d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            float cliff = CliffDistance(d, h, Vector3.zero);
            var reaches = new List<float>();
            for (float k = -halfD + 0.3f; k <= halfD - 0.3f + 1e-3f; k += 0.5f)
            {
                bool air = true;
                float furthest = 0f;
                foreach (float past in new[] { 0.4f, 1.4f, 2.4f })
                {
                    var p = c + right * s * (halfW + past) + fwd * k;
                    if (G(p.x, p.z) > h - 0.25f) { air = false; break; }
                    furthest = Mathf.Max(furthest, Vector2.Distance(new Vector2(p.x, p.z), new Vector2(mc.x, mc.z)));
                }
                if (!air) continue;
                float reach = furthest + 1.2f - cliff;   // the ledge reaches 1.2 m past the furthest landing spot
                if (reach >= 1.9f && reach <= 9f) reaches.Add(reach);
            }
            reaches.Sort();
            foreach (float r in reaches)
                if (result.Count < 2 && (result.Count == 0 || r > result[0] + 0.4f)) result.Add(r);
            return result;
        }

        /// <summary>
        /// For working out why no step could be placed: what is beside each end of the step above, down to height h.
        /// Appends to Logs/DescentDebug.txt (Logs is not in git).
        /// </summary>
        public static void WriteDropReport(BoxCollider upper, float h, int tried)
        {
            var t = upper.transform;
            Vector3 c = t.TransformPoint(upper.center);
            Vector3 right = t.right, fwd = t.forward;
            right.y = 0f; fwd.y = 0f; right.Normalize(); fwd.Normalize();
            float halfW = upper.size.x * 0.5f * t.lossyScale.x, halfD = upper.size.z * 0.5f * t.lossyScale.z;
            float top = upper.bounds.max.y;
            var mc = WorldLayout.MountainCenter;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"=== {System.DateTime.Now:HH:mm:ss} no step at y {h:0.00} under {(t.name == "Floor" ? t.parent.name : t.name)} ({tried} spots tried)");
            sb.AppendLine($"upper: centre {c:F2} top {top:0.00} halfW {halfW:0.00} halfD {halfD:0.00} fwd {fwd:F3} right {right:F3} " +
                          $"radius {Vector2.Distance(new Vector2(c.x, c.z), new Vector2(mc.x, mc.z)):0.00}");
            foreach (float side in new[] { -1f, 1f })
            {
                float ang = Mathf.Atan2(c.z - mc.z, c.x - mc.x);
                sb.AppendLine($"side {side:+0;-0}:");
                for (float k = -halfD + 0.3f; k <= halfD - 0.3f + 1e-3f; k += 0.5f)
                {
                    sb.Append($"  k {k,5:0.0}:");
                    foreach (float past in new[] { 0.4f, 1.4f, 2.4f })
                    {
                        var p = c + right * side * (halfW + past) + fwd * k;
                        string hit = Physics.Raycast(new Vector3(p.x, top + 0.3f, p.z), Vector3.down, out var rh, 30f, ~0, QueryTriggerInteraction.Ignore)
                            ? $"{rh.collider.name}@{rh.point.y:0.0}" : "none";
                        float r = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(mc.x, mc.z));
                        sb.Append($"  [{past}: G {G(p.x, p.z):0.0} r {r:0.0} hit {hit}]");
                    }
                    sb.AppendLine();
                }
            }
            System.IO.Directory.CreateDirectory("Logs");
            System.IO.File.AppendAllText("Logs/DescentDebug.txt", sb.ToString());
        }

        /// <summary>The solid top of a descent step: a ledge's own box, or a platform's Floor.</summary>
        private static BoxCollider StepCollider(GameObject go)
        {
            var own = go.GetComponent<BoxCollider>();
            if (own != null) return own;
            var floor = go.transform.Find("Floor");
            return floor != null ? floor.GetComponent<BoxCollider>() : null;
        }

        /// <summary>True if the terrain comes up through the outer part of the step's top (it would be buried in the rock).</summary>
        private static bool Buried(BoxCollider step)
        {
            float top = step.bounds.max.y;
            foreach (float x in new[] { -0.35f, 0f, 0.35f })
                foreach (float z in new[] { 0.2f, 0.4f })
                {
                    var p = step.transform.TransformPoint(step.center + new Vector3(x, 0.5f, z));
                    if (G(p.x, p.z) > top - 0.05f) return true;
                }
            return false;
        }

        /// <summary>
        /// True if walking off the step above lands on the one below: off either end, the drop lands on it whether
        /// the player stops at the edge or walks off at speed (0.4, 1.4 and 2.4 m past the end); or, for a ledge,
        /// off its front (0.4 and 1.4 m past it). Straight-down rays, so terrain or anything else in between blocks
        /// it. Used to place the waterfall descent, and by the verifier to check it.
        /// </summary>
        public static bool DropLands(BoxCollider upper, Collider lower, bool allowFront)
        {
            var t = upper.transform;
            Vector3 c = t.TransformPoint(upper.center);
            Vector3 right = t.right, fwd = t.forward;
            right.y = 0f; fwd.y = 0f; right.Normalize(); fwd.Normalize();
            float halfW = upper.size.x * 0.5f * t.lossyScale.x, halfD = upper.size.z * 0.5f * t.lossyScale.z;
            float top = upper.bounds.max.y;
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i <= 4; i++)
                {
                    float k = Mathf.Lerp(-halfD + 0.3f, halfD - 0.3f, i / 4f);
                    bool all = true;
                    foreach (float past in new[] { 0.4f, 1.4f, 2.4f })
                        if (!HitsFirst(c + right * side * (halfW + past) + fwd * k, top, lower)) { all = false; break; }
                    if (all) return true;
                }
            if (allowFront)
                foreach (float lat in new[] { -1f, 0f, 1f })
                    if (HitsFirst(c + fwd * (halfD + 0.4f) + right * lat, top, lower) && HitsFirst(c + fwd * (halfD + 1.4f) + right * lat, top, lower))
                        return true;
            return false;
        }

        private static bool HitsFirst(Vector3 p, float fromY, Collider target)
            => Physics.Raycast(new Vector3(p.x, fromY + 0.3f, p.z), Vector3.down, out var h, fromY + 1.3f - target.bounds.max.y, ~0, QueryTriggerInteraction.Ignore)
               && h.collider == target;

        /// <summary>How far out past its post a rope hangs (GrappleRope.Top is this far in front of the marker).</summary>
        public const float RopeOut = 0.35f;

        /// <summary>Where the cliff face is at height y, going out from the mountain's middle along d.</summary>
        private static Vector3 CliffPoint(Vector3 d, float y, Vector3 sideOffset = default)
        {
            var mc = WorldLayout.MountainCenter;
            return new Vector3(mc.x, y, mc.z) + sideOffset + d * CliffDistance(d, y, sideOffset);
        }

        private static float CliffDistance(Vector3 d, float y, Vector3 sideOffset)
        {
            var mc = WorldLayout.MountainCenter;
            Vector3 p = new Vector3(mc.x, 0f, mc.z) + sideOffset;
            float s = 0f;
            for (int i = 0; i < 800; i++)
            {
                var n = p + d * (s + 0.25f);
                if (G(n.x, n.z) < y) break;
                s += 0.25f;
            }
            return s;
        }

        /// <summary>
        /// A flat stone platform jutting out of the cliff with its top at <paramref name="topY"/>: size.x wide along
        /// the cliff and size.y of open, walkable floor out from the rock. Its back is sunk into the cliff wherever the
        /// rock face is, so there is no gap behind it. A low row of stones guards the outer edge; the side ends stay
        /// open so the trail can carry on. With an <paramref name="anchor"/> name there is a gap in the middle of the
        /// row for a rappel anchor post: a marker of that name, at the top of the post.
        /// Returns the group: at the middle of the walkable floor, facing out (+Z), unscaled.
        /// </summary>
        private static Transform Platform(Transform parent, string name, Vector3 d, float topY, Vector2 size, int seed, string anchor, out float radius)
        {
            var mc = WorldLayout.MountainCenter;
            Vector3 side = Vector3.Cross(Vector3.up, d).normalized;
            // How far out the rock face is at this height, along lines across the platform's width.
            float minOut = float.MaxValue, maxOut = 0f;
            for (int i = -2; i <= 2; i++)
            {
                float o = CliffDistance(d, topY + 0.05f, side * (i * 0.25f * size.x));
                minOut = Mathf.Min(minOut, o);
                maxOut = Mathf.Max(maxOut, o);
            }
            float front = maxOut + 0.15f + size.y;   // the walkable floor starts just past the furthest-out rock
            float back = minOut - 0.8f;              // and the slab reaches into the rock everywhere
            float depth = front - back;
            Vector3 axis = new Vector3(mc.x, topY, mc.z);
            Quaternion rot = Quaternion.LookRotation(d, Vector3.up);
            radius = front - size.y * 0.5f;

            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.SetPositionAndRotation(axis + d * radius, rot);

            const float thick = 1.2f;
            var floor = Box(g, "Floor", axis + d * ((front + back) * 0.5f) + Vector3.down * (thick * 0.5f), new Vector3(size.x, thick, depth),
                StoneLibrary.Available ? StoneLibrary.SmallMaterial(seed, DescentStoneTint) : _stone);
            floor.transform.rotation = rot;

            // A rock buttress under the back half, so it reads as part of the cliff and not a floating board.
            var buttress = Box(g, "Buttress", axis + d * (back + depth * 0.35f) + Vector3.down * (thick + 1.7f), new Vector3(size.x * 0.85f, 3.4f, depth * 0.6f), _stone, false);
            buttress.transform.rotation = rot;
            StoneLibrary.Skin(buttress, seed + 3, 1.1f, false, g, DescentStoneTint);

            // Guard stones along the outer edge (solid, about knee high).
            int n = Mathf.Max(2, Mathf.RoundToInt(size.x / 1.5f));
            for (int i = 0; i < n; i++)
            {
                float lat = (i + 0.5f) / n * size.x - size.x * 0.5f;
                if (anchor != null && Mathf.Abs(lat) < 0.9f) continue;   // the gap for the rope
                var rim = Box(g, "Rim_" + i, axis + d * (front - 0.3f) + side * lat + Vector3.up * 0.22f, new Vector3(Mathf.Min(1.1f, size.x / n - 0.15f), 0.45f, 0.55f), _stone);
                rim.transform.rotation = rot;
                StoneLibrary.Skin(rim, seed * 7 + i, 1.15f, false, g, DescentStoneTint);
            }

            if (anchor != null)
            {
                var a = Marker(g, anchor, new Vector3(0f, 1.1f, size.y * 0.5f - 0.05f), "Act VI: hold E here with the grappling hook to rope down.");
                a.localRotation = Quaternion.identity;   // faces out, the way the rope drops
                var post = WorldAssets.Box(a, "Anchor_Post", new Vector3(0f, -0.55f, 0f), new Vector3(0.22f, 1.1f, 0.22f), _rust);
                post.transform.localRotation = Quaternion.identity;
                WorldAssets.Box(a, "Anchor_Ring", new Vector3(0f, 0f, 0.13f), new Vector3(0.3f, 0.3f, 0.06f), _metal, false);
            }
            return g;
        }

        /// <summary>
        /// The waterfall: a ribbon of scrolling water that follows the cliff face from the
        /// lip to the lower lake (widening as it falls), the stream feeding it from the
        /// ledge pond, and mist where it lands.
        /// </summary>
        private static List<Vector3> BuildFallingWater(Transform wf, Vector3 top, Vector3 lip, Vector3 dir)
        {
            var mc = WorldLayout.MountainCenter;
            var side = Vector3.Cross(Vector3.up, dir).normalized;
            float waterY = WorldLayout.LowerLakeWaterY;

            // Points down the face: for each height, where the rock surface is, pushed 1.2 m out.
            var pts = new List<Vector3>();
            pts.Add(new Vector3(lip.x, WorldLayout.LedgePondWaterY - 0.2f, lip.z));
            for (float y = WorldLayout.LedgePondWaterY - 1.5f; y > waterY - 1f; y -= 2f)
            {
                var p = new Vector3(lip.x, 0f, lip.z);
                for (int s = 0; s < 300; s++) { var n = p + dir * 0.3f; if (G(n.x, n.z) < y) break; p = n; }
                pts.Add(new Vector3(p.x, y, p.z) + dir * 1.2f);
            }
            pts.Add(new Vector3(pts[pts.Count - 1].x, waterY - 1f, pts[pts.Count - 1].z) + dir * 1.5f);

            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            float along = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                if (i > 0) along += Vector3.Distance(pts[i], pts[i - 1]);
                float f = i / (float)(pts.Count - 1);
                float half = Mathf.Lerp(2f, 4.5f, f) * (1f + 0.15f * Mathf.Sin(i * 1.7f));
                verts.Add(pts[i] - side * half); verts.Add(pts[i] + side * half);
                uvs.Add(new Vector2(0f, along / 9f)); uvs.Add(new Vector2(1f, along / 9f));
                if (i > 0)
                {
                    int a = (i - 1) * 2;
                    tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
                }
            }
            var mesh = new Mesh { name = "Waterfall_Ribbon" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            WorldAssets.EnsureFolder("Assets/World/Generated");
            string meshPath = "Assets/World/Generated/Waterfall_Ribbon.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var tex = CreatureLook.MakeTexture("T_FX_WaterStreaks", 128, (u, v) =>
            {
                float streak = Mathf.PerlinNoise(u * 18f, v * 1.5f) * 0.7f + Mathf.PerlinNoise(u * 45f, v * 4f) * 0.3f;
                float a = Mathf.Clamp01(0.35f + streak * 0.75f);
                float edge = Mathf.Clamp01(Mathf.Min(u, 1f - u) * 6f);
                return new Color(0.82f + 0.18f * streak, 0.9f + 0.1f * streak, 1f, a * edge);
            });
            var mat = CreatureLook.ParticleMaterial("M_FX_Waterfall", tex, false);
            mat.SetColor("_BaseColor", new Color(0.85f, 0.93f, 1f, 0.85f));
            mat.SetFloat("_Cull", 0f);
            mat.DisableKeyword("_FADING_ON"); mat.SetFloat("_CameraFadingEnabled", 0f);
            EditorUtility.SetDirty(mat);

            var go = new GameObject("Waterfall_Water");
            go.transform.SetParent(wf, true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<CloudScroll>().speed = new Vector2(0f, 0.9f);   // water pours down

            // Stream from the ledge pond to the lip.
            var lp = WorldLayout.LedgePondCenter;
            var from = new Vector3(lp.x, WorldLayout.LedgePondWaterY - 0.1f, lp.z);
            var to = new Vector3(lip.x, WorldLayout.LedgePondWaterY - 0.1f, lip.z);
            var stream = Box(wf, "Stream_PondToFalls", (from + to) * 0.5f, new Vector3(2.6f, 0.2f, Vector3.Distance(from, to) + 1f),
                WorldAssets.GetTransparent("M_Water_LedgePond", new Color(0.35f, 0.55f, 0.55f, 0.75f)), false);
            stream.transform.position = (from + to) * 0.5f;
            stream.transform.rotation = Quaternion.LookRotation(to - from, Vector3.up);

            // Mist and spray where it hits the lower lake.
            var mist = new GameObject("Waterfall_Mist");
            mist.transform.SetParent(wf, true);
            mist.transform.position = pts[pts.Count - 1] + Vector3.up * 1.5f;
            var ps = mist.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.duration = 6f; m.loop = true; m.prewarm = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2f);
            m.startSize = new ParticleSystem.MinMaxCurve(3f, 8f);
            m.startColor = new Color(1f, 1f, 1f, 0.22f);
            m.maxParticles = 60;
            m.gravityModifier = -0.02f;
            var em = ps.emission; em.rateOverTime = 10f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 4f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = mist.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = CreatureLook.ParticleMaterial("M_FX_Mist", CreatureLook.FogTexture(), false);
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return pts;
        }

        // ------------------------------------------------------------------
        // Mountain routes: the only ways up the massif (it stands in a moat)
        // ------------------------------------------------------------------
        private static void BuildMountainRoutes(Transform root)
        {
            var c = WorldLayout.MountainCenter;
            var g = Group(root, "Zone06_Mountain_Routes", new Vector3(c.x, 0f, c.z));
            var landing = Island01Builder.BoatLandingPoint();
            Marker(g, "BoatLanding_MountainShore", new Vector3(landing.x, G(landing.x, landing.z) + 0.3f, landing.z) - g.position,
                "The only shore of the massif: boat lands here (Act IV). Swim limit applies on the moat.");

            // Road ramps (start / end markers so story code can hang eagles, ropes, rubble on them).
            for (int i = 0; i < WorldLayout.MountainRamps.Length; i++)
            {
                var r = WorldLayout.MountainRamps[i];
                foreach (var (ang, tag) in new[] { (r.y, "Start"), (r.w, "End") })
                {
                    float a = ang * Mathf.Deg2Rad;
                    float rr = Island01Builder.RampRadius(i, ang);
                    var p = new Vector3(c.x + Mathf.Cos(a) * rr, 0f, c.z + Mathf.Sin(a) * rr);
                    p.y = G(p.x, p.z) + 0.3f;
                    Marker(g, $"Route_Road{(char)('A' + i)}_{tag}", p - g.position, i == 2 ? "Rock-cut steps onto the summit." : "Mountain road ramp.");
                }
            }

            // Climb walls: stacked trigger volumes on the rock face. The climbing
            // controller should only allow climbing inside a ClimbZone.
            for (int w = 0; w < WorldLayout.MountainClimbWalls.Length; w++)
            {
                var cw = WorldLayout.MountainClimbWalls[w];
                bool east = Mathf.Abs(Mathf.DeltaAngle(cw.x, 0f)) < 60f;
                string label = east ? (cw.x < 8f ? "East_SouthOfFalls" : "East_NorthOfFalls") : $"West_{(w + 1)}";
                var wall = Group(g, "ClimbWall_" + label, new Vector3(c.x, cw.z, c.z));
                float a = cw.x * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                int k = 0;
                for (float y = cw.z; y < cw.w - 0.5f; y += 8f, k++)
                {
                    float top = Mathf.Min(y + 8f, cw.w);
                    float mid = (y + top) * 0.5f;
                    // The face is where the ground drops below this height, marching out from the summit.
                    var p = new Vector3(c.x, 0f, c.z) + dir * (Island01Builder.MountainShoreRadius(cw.x) + 4f);
                    for (int s = 0; s < 400; s++) { var n = p - dir * 0.4f; if (G(n.x, n.z) >= mid) break; p = n; }
                    float rad = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(c.x, 0f, c.z));
                    float width = 2f * cw.y * Mathf.Deg2Rad * rad;
                    var zone = new GameObject($"ClimbZone_{k}");
                    zone.transform.SetParent(wall, false);
                    zone.transform.position = new Vector3(p.x, mid, p.z);
                    zone.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);   // faces the rock
                    var bc = zone.AddComponent<BoxCollider>();
                    bc.isTrigger = true;
                    bc.size = new Vector3(width, top - y + 1f, 4f);
                    var zm = zone.AddComponent<ZoneMarker>();
                    zm.act = east ? "Act VI" : "Act IV"; zm.radius = 1.5f; zm.color = new Color(1f, 0.85f, 0.1f, 0.9f);
                    zm.notes = $"Climbable rock {y:0}-{top:0} m. Climbing is allowed only inside ClimbZones.";
                }

                // Hand-hold ledges up the wall, one jump apart (~1.9 m), zig-zagging left and right,
                // so the player climbs ledge to ledge. The last one sits just under the top edge.
                var holds = Group(wall, "Ledges", wall.position);
                var holdStones = Group(wall, "LedgeStones", wall.position);   // visuals only; "Ledges" keeps just the grab boxes
                int li = 0;
                float lateral = 0f;
                for (float y = cw.z + 1.7f; y < cw.w + 0.1f; y += 1.9f, li++)
                {
                    float ly = Mathf.Min(y, cw.w - 1.7f);   // top ledge 1.7 m under the rounded rim (one jump): mantle up from it
                    lateral = li == 0 ? 0f : Mathf.Clamp(lateral + ((li % 3 == 1) ? 1.6f : (li % 3 == 2 ? -1.1f : -0.6f)), -cw.y * 0.6f, cw.y * 0.6f);
                    float la = (cw.x + lateral) * Mathf.Deg2Rad;
                    var ld = new Vector3(Mathf.Cos(la), 0f, Mathf.Sin(la));
                    // March in from outside the cliff to the first rock at this height (the outer face;
                    // marching out from the summit would stop in hollows like the ledge pond).
                    // (start just off the massif's own shore, inside the moat, not on the far bank)
                    var p = new Vector3(c.x, 0f, c.z) + ld * (Island01Builder.MountainShoreRadius(cw.x + lateral) + 4f);
                    // First point where the face reaches ledge height AND a real wall rises behind it
                    // (not a lump with air behind). The ledge's back goes into the rock, its front sticks out.
                    for (int s = 0; s < 800; s++)
                    {
                        var n = p - ld * 0.15f;
                        p = n;
                        if (G(n.x, n.z) >= ly - 0.1f && G(n.x - ld.x * 0.6f, n.z - ld.z * 0.6f) >= ly + 0.6f) break;
                    }
                    var ledge = Box(holds, $"ClimbLedge_{li:00}", new Vector3(p.x, ly - 0.12f, p.z) + ld * 0.15f, new Vector3(1.5f, 0.24f, 0.8f), _stone);
                    ledge.transform.rotation = Quaternion.LookRotation(ld, Vector3.up);
                    // A real stone slab instead of the grey box: top level with the grab edge, set ~0.45 m back
                    // into the rock and a bit wider, so it looks like a natural shelf. The box stays as the
                    // (invisible) collider that PlayerTraversal grabs.
                    if (StoneLibrary.Available)
                    {
                        var size = new Vector3(1.95f, 0.6f, 1.35f);
                        var c0 = ledge.transform.position + Vector3.up * (0.12f + 0.02f - size.y * 0.5f) - ld * 0.25f;
                        var srot = ledge.transform.rotation * Quaternion.Euler(0f, (li % 2) * 180f, (li % 3 - 1) * 3f);
                        var st = StoneLibrary.Place(StoneLibrary.SmallPrefab(li), StoneLibrary.SmallMaterial(li, new Color(0.72f, 0.68f, 0.63f)),
                            holdStones, $"ClimbLedgeStone_{li:00}", c0, srot, size);
                        if (st != null) ledge.GetComponent<MeshRenderer>().enabled = false;
                    }
                    if (ly >= cw.w - 1.7f) break;
                }
            }
        }

        // ------------------------------------------------------------------
        // Zone 7 - Unexplored housing area (Act VII)
        // ------------------------------------------------------------------
        private static void BuildHousing(Transform root)
        {
            var c = WorldLayout.HousingAreaCenter;
            var area = Group(root, "Zone07_Housing_Buildings", c);
            var big = Building(area, "House_Large_GlassBox", new Vector3(c.x - 12f, 0f, c.z + 10f), new Vector2(12f, 10f), 1, _brick, 180f, 0.2f);
            Building(area, "House_B", new Vector3(c.x + 14f, 0f, c.z + 12f), new Vector2(9f, 8f), 2, _brick, 180f, 0.6f);
            Building(area, "House_C", new Vector3(c.x - 14f, 0f, c.z - 14f), new Vector2(9f, 9f), 1, _concrete, 0f, 0.65f);
            Building(area, "House_D", new Vector3(c.x + 13f, 0f, c.z - 13f), new Vector2(10f, 8f), 2, _brick, 0f, 0.5f);

            // The glass box (2.5 x 2 x 1.2 m aquarium frame) in the large house.
            var gb = Box(big, "GlassBox_2.5x2", big.position + new Vector3(0f, 1f, -1f), new Vector3(2.5f, 2f, 1.2f), _glass);
            Box(big, "GlassBox_Frame_Base", big.position + new Vector3(0f, 0.05f, -1f), new Vector3(2.6f, 0.1f, 1.3f), _metal);
            // Act VII: the spare beacon lens lies beside the case (Act7Builder, step 8).

            for (int i = 0; i < 8; i++)
            {
                var p = new Vector3(c.x - 20f + Random(i) * 40f, 0f, c.z - 20f + Random(i + 3) * 40f);
                WorldAssets.Cylinder(area, "Barrel_" + i, Vector3.zero, new Vector3(0.6f, 0.45f, 0.6f), _rust, true)
                    .transform.position = new Vector3(p.x, G(p.x, p.z) + 0.45f, p.z);
            }
            Marker(area, "Spawn_Eagle_And_2Dogs_ActVII", new Vector3(0f, 1f, 0f), "Act VII: 1 eagle + 2 mutated dogs.");
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        /// <summary>
        /// Hollow grey-box building: walls with a 1.2 x 2.2 m door on the front
        /// (local -Z, rotated by yaw), floors per storey and an interior stair
        /// ramp. `ruin` (0..1) knocks the top off some walls.
        /// </summary>
        private static Transform Building(Transform parent, string name, Vector3 centreXZ, Vector2 size, int storeys, Material mat, float yaw, float ruin)
        {
            float gy = Mathf.Min(G(centreXZ.x - size.x * 0.5f, centreXZ.z - size.y * 0.5f), G(centreXZ.x + size.x * 0.5f, centreXZ.z + size.y * 0.5f),
                                 G(centreXZ.x, centreXZ.z));
            var b = new GameObject(name).transform;
            b.SetParent(parent, false);
            b.position = new Vector3(centreXZ.x, gy, centreXZ.z);
            b.rotation = Quaternion.Euler(0f, yaw, 0f);

            const float storeyH = 3.5f, t = 0.3f, doorW = 1.2f, doorH = 2.2f;
            float H = storeys * storeyH;
            float sx = size.x, sz = size.y;

            LocalBox(b, "Foundation", new Vector3(0f, -0.4f, 0f), new Vector3(sx, 1f, sz), _concreteDark);
            // Back + sides, with ruined heights.
            LocalBox(b, "Wall_Back", new Vector3(0f, H * (1f - ruin * 0.5f) * 0.5f, sz * 0.5f), new Vector3(sx, H * (1f - ruin * 0.5f), t), mat);
            LocalBox(b, "Wall_Left", new Vector3(-sx * 0.5f, H * 0.5f, 0f), new Vector3(t, H, sz), mat);
            LocalBox(b, "Wall_Right", new Vector3(sx * 0.5f, H * (1f - ruin) * 0.5f + 0.5f, 0f), new Vector3(t, H * (1f - ruin) + 1f, sz), mat);
            // Front with door gap.
            float sideW = (sx - doorW) * 0.5f;
            LocalBox(b, "Wall_Front_L", new Vector3(-doorW * 0.5f - sideW * 0.5f, H * 0.5f, -sz * 0.5f), new Vector3(sideW, H, t), mat);
            LocalBox(b, "Wall_Front_R", new Vector3(doorW * 0.5f + sideW * 0.5f, H * (1f - ruin * 0.7f) * 0.5f, -sz * 0.5f), new Vector3(sideW, H * (1f - ruin * 0.7f), t), mat);
            LocalBox(b, "Wall_Front_Lintel", new Vector3(0f, doorH + (storeyH - doorH) * 0.5f, -sz * 0.5f), new Vector3(doorW, storeyH - doorH, t), mat);

            for (int s = 1; s <= storeys; s++)
            {
                bool roof = s == storeys;
                if (roof && ruin > 0.5f) continue;        // roof gone
                float y = s * storeyH;
                if (s < storeys)
                {
                    // Upper floor with a stair hole at the back-left.
                    LocalBox(b, $"Floor_{s}_Front", new Vector3(0f, y, -sz * 0.25f + 0.5f), new Vector3(sx, 0.25f, sz * 0.5f + 1f), _concrete);
                    LocalBox(b, $"Floor_{s}_BackRight", new Vector3(sx * 0.25f, y, sz * 0.25f + 0.5f), new Vector3(sx * 0.5f, 0.25f, sz * 0.5f - 1f), _concrete);
                    // Stair ramp up into the hole (rubble ramp in the clock building).
                    float run = sz * 0.5f - 1f;
                    var ramp = LocalBox(b, $"Stair_Ramp_{s}", new Vector3(-sx * 0.25f, y - storeyH * 0.5f, sz * 0.25f + 0.5f),
                        new Vector3(1.4f, 0.25f, Mathf.Sqrt(run * run + storeyH * storeyH)), _wood);
                    ramp.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(storeyH, run) * Mathf.Rad2Deg, 0f, 0f);
                }
                else
                {
                    LocalBox(b, "Roof", new Vector3(0f, y, 0f), new Vector3(sx, 0.3f, sz), _concreteDark);
                }
            }
            return b;
        }

        private static GameObject LocalBox(Transform parent, string name, Vector3 local, Vector3 size, Material mat)
        {
            var go = WorldAssets.Box(parent, name, local, size, mat, true);
            go.transform.localRotation = Quaternion.identity;
            return go;
        }

        private static Transform Group(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }

        private static GameObject Box(Transform parent, string name, Vector3 worldPos, Vector3 size, Material mat, bool collider = true)
        {
            var go = WorldAssets.Box(parent, name, Vector3.zero, size, mat, collider);
            go.transform.position = worldPos;
            return go;
        }

        private static void Slab(Transform parent, string name, Vector3 worldPos, Vector3 size, Material mat, float yaw)
        {
            var go = Box(parent, name, worldPos, size, mat, false);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static Transform Marker(Transform parent, string name, Vector3 localPos, string notes)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var m = go.AddComponent<ZoneMarker>();
            m.radius = 1.5f;
            m.notes = notes;
            m.color = new Color(1f, 0.3f, 0.8f, 0.9f);
            return go.transform;
        }

        private static float Random(int i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.5453f, 1f);
    }
}
