namespace Subject22.Progress
{
    /// <summary>How an objective is completed.</summary>
    public enum ObjectiveKind
    {
        Reach,   // walk within `radius` of the target
        Flag,    // every flag in `flags` is set (by another system: areas, camps, the boat, the brambles...)
        Item,    // the inventory holds `item` (an ItemDefinition id)
        Kill     // every flag in `flags` is set by its creature's death; with no such creature in the scene yet
                 // (the eagle), reaching the target counts instead
    }

    public struct ObjectiveStep
    {
        public string id;          // the "obj_{id}" story flag remembers it
        public int act;
        public string text;
        public ObjectiveKind kind;
        public string target;      // scene object the marker points at
        public string[] flags;
        public string item;
        /// <summary>Reach: how close counts. Others: the search circle round the target (0 = point straight at it).</summary>
        public float radius;
        /// <summary>A search zone round a building: the marker points at the building itself and never snaps onto what's
        /// inside; within the radius it hides and the panel says the player is inside the search zone.</summary>
        public bool zone;
    }

    /// <summary>
    /// The objective chain, act by act (TODO S4), built from the GDD Part 4 flow on the generated world's markers.
    /// It is a first version for testing the acts end to end: the story script (S1) and act state machine (S2)
    /// will rewrite the text and add the radio, Morse and cutscene beats. The last step of each act sets
    /// "act{N}_complete", which opens the next act's gates (ActGate.ActReached).
    /// </summary>
    public static class ObjectiveTable
    {
        static ObjectiveStep Reach(string id, int act, string text, string target, float radius) =>
            new ObjectiveStep { id = id, act = act, text = text, kind = ObjectiveKind.Reach, target = target, radius = radius };

        static ObjectiveStep Flag(string id, int act, string text, string target, float search, params string[] flags) =>
            new ObjectiveStep { id = id, act = act, text = text, kind = ObjectiveKind.Flag, target = target, radius = search, flags = flags };

        static ObjectiveStep Zone(string id, int act, string text, string building, float radius, params string[] flags) =>
            new ObjectiveStep { id = id, act = act, text = text, kind = ObjectiveKind.Flag, target = building, radius = radius, flags = flags, zone = true };

        /// <param name="usedFlags">Any of these set also counts: the item was already used up (the lens fitted).</param>
        static ObjectiveStep Item(string id, int act, string text, string target, string item, params string[] usedFlags) =>
            new ObjectiveStep { id = id, act = act, text = text, kind = ObjectiveKind.Item, target = target, item = item, flags = usedFlags };

        static ObjectiveStep Kill(string id, int act, string text, string target, float search, params string[] flags) =>
            new ObjectiveStep { id = id, act = act, text = text, kind = ObjectiveKind.Kill, target = target, radius = search, flags = flags };

        public static readonly string[] ActTitles =
        {
            "",
            "Act I  ·  Waking Up",
            "Act II  ·  Signs of Life",
            "Act III  ·  The Cave Beast",
            "Act IV  ·  The Lake and the Church",
            "Act V  ·  The Flooded Cave",
            "Act VI  ·  The Waterfall Descent",
            "Act VII  ·  The Rescue",
        };

        public static readonly ObjectiveStep[] Steps =
        {
            // Act I (level 1 to 3)
            Reach("a1_out", 1, "Climb out of the bunker", "Marker_Hatch_Exit", 3f),
            Flag("a1_cliff", 1, "Look out from the cliff edge", "Zone_CliffEdge_ActI_Reveal", 0f, "area_cliff_rim"),
            Flag("a1_town", 1, "Search the abandoned town", "Zone02_AbandonedTown", 35f, "area_town"),
            Kill("a1_dog", 1, "Kill the mutated dog", "Creature_MutatedDog", 0f, "act1_dog_defeated"),
            // Playtest: the marker leads to the two-storey house, not to the clock; follow the ticking inside.
            Zone("a1_clock", 1, "Find the ticking clock in the two-storey house and take its batteries", "ClockBuilding_2Storey", 9f, "act1_clock_batteries"),
            Flag("a1_radio", 1, "Go back to the bunker and try the radio", "Prop_WarRadio", 0f, "act1_radio_tested"),
            Flag("a1_sleep", 1, "Sleep in the bunker bed (hold E)", "FG_Prop_Bed_A", 0f, "act1_slept"),

            // Act II (level 3 to 4)
            Flag("a2_camp", 2, "Find the camp in the woods", "Camp_ActII", 40f, "area_camp"),
            Kill("a2_wolf", 2, "Kill the white wolf", "Creature_WhiteWolf", 0f, "act2_white_wolf_defeated"),
            // GDD: the sword, 5 scrap and 15 wires are in the bag by the camp generator (locked until the wolf is dead).
            Item("a2_sword", 2, "Search the bag by the camp generator", "Loot_Bag_5Scrap_15Wires", "RustySword"),
            Flag("a2_antenna", 2, "Repair the antenna", "Interact_AntennaJunction", 0f, "antennajunction_done"),
            Flag("a2_sleep", 2, "Sleep in the bunker bed (hold E)", "FG_Prop_Bed_A", 0f, "act2_slept"),

            // Act III (level 4 to 5)
            Item("a3_torch", 3, "Take the firetorch at the cave entrance", "Pickup_Firetorch", "Firetorch"),
            Item("a3_lighter", 3, "Take the dead camper's lighter", "Marker_SurvivorCorpse_Lighter", "Lighter"),
            Flag("a3_cave", 3, "Follow the blood trail into the cave", "Marker_CaveMouth_Entrance", 0f, "area_cave"),
            Flag("a3_brambles", 3, "Burn the brambles with the lit firetorch", "Marker_TorchPuzzle_Brambles", 0f, "act3_brambles_burned"),
            Reach("a3_exit", 3, "Find the way out of the cave", "Marker_CaveMouth_Exit_BearAmbush", 4f),
            Kill("a3_bear", 3, "Kill the bear", "Creature_BearBoss", 0f, "act3_bear_defeated"),

            // Act IV (level 5 to 6)
            Flag("a4_shelter", 4, "Make camp at the rock shelter", "FastTravel_rock_shelter", 0f, "camp_rock_shelter"),
            Flag("a4_boat", 4, "Take the boat across the lake", "Boat_ActIV", 0f, "act4_boat_boarded"),
            Flag("a4_church", 4, "Climb the mountain to the church", "Zone06_Church", 30f, "area_summit_church"),
            Flag("a4_bunker", 4, "Find the bunker by the church", "FastTravel_church_bunker", 0f, "camp_church_bunker"),
            // Playtest: the bunker is dark until it's powered (BunkerPower).
            Flag("a4_generator", 4, "Start the generator next to the bunker hatch", "Interact_CableConnector", 0f, "church_generator_on"),
            Flag("a4_power", 4, "Wire up the electric box inside the bunker", "Interact_ElectricBox", 0f, "church_bunker_power"),

            // Act V (level 6)
            Reach("a5_lamp", 5, "Take the green lamp", "Prop_GreenLamp_Base", 2.5f),
            Reach("a5_flood", 5, "Swim the flooded cave shortcut", "Marker_FloodLine_ActV", 5f),
            Reach("a5_rest", 5, "Rest at the church bunker", "FastTravel_church_bunker", 4f),

            // Act VI (level 6 to 7)
            Reach("a6_ledge", 6, "Climb down the waterfall to the eagle ledge", "Spawn_Eagle_Descent", 6f),
            Kill("a6_ledge_eagle", 6, "Fight off the eagle on the ledge", "Spawn_Eagle_Descent", 0f, "act6_descent_eagle_defeated"),
            Item("a6_hook", 6, "Take the grappling hook", "Pickup_GrapplingHook_Y65", "GrapplingHook"),
            Flag("a6_falls", 6, "Rope down to the lower falls", "RappelAnchor_2", 0f, "area_lower_falls"),
            Kill("a6_eagle", 6, "Kill the bridge eagle", "Spawn_BridgeEagle_ActVI", 0f, "act6_eagle_defeated"),

            // Act VII (level 7)
            Flag("a7_island", 7, "Cross the bridge to the lighthouse isle", "ActGate_Bridge_Island2", 0f, "area_island2"),
            Kill("a7_pack", 7, "Kill the alpha wolf and its pack at the port", "Creature_AlphaWolf", 0f,
                 "act7_alpha_wolf_defeated", "act7_pack_wolf_a_defeated", "act7_pack_wolf_b_defeated", "act7_pack_wolf_c_defeated"),
            Item("a7_gasoline", 7, "Pry open the steel box at the port for the gasoline", "SteelBox_Gasoline_CrowbarT2", "GasolineCan", "act7_beacon_lit"),
            Flag("a7_gate", 7, "Pry open the lighthouse gate", "Gate_Locked_CrowbarT1", 0f, "act7_lighthouse_gate_open"),
            Item("a7_binoculars", 7, "Climb to the lighthouse gallery and take the binoculars", "Pickup_Binoculars", "Binoculars"),
            Item("a7_cardboard", 7, "Take the cardboard for a signal shutter", "Pickup_Cardboard", "Cardboard", "act7_signalled"),
            Flag("a7_smash", 7, "Smash the cracked old lamp", "SignalFire_GlassLens_Point", 0f, "act7_lamp_smashed"),
            Kill("a7_houses", 7, "Clear the eagle and the dogs from the forgotten houses", "Zone07_UnexploredHousing", 30f,
                 "act7_housing_dog_a_defeated", "act7_housing_dog_b_defeated", "act7_housing_eagle_defeated"),
            Item("a7_lens", 7, "Find the spare beacon lens in the forgotten houses", "Pickup_SpareLens", "SpareLens", "act7_lens_fitted"),
            Flag("a7_fit", 7, "Fit the spare lens in the lighthouse lamp", "SignalFire_GlassLens_Point", 0f, "act7_lens_fitted"),
            Flag("a7_fire", 7, "Light the signal fire (20 wood and the gasoline)", "SignalFire_GlassLens_Point", 0f, "act7_beacon_lit"),
            Flag("a7_signal", 7, "Signal with the cardboard shutter", "SignalFire_GlassLens_Point", 0f, "act7_signalled"),
        };
    }
}
