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
            "Act VII  ·  The Beacon",
        };

        public static readonly ObjectiveStep[] Steps =
        {
            // Act I (level 1 to 3)
            // Play-test 9 Dec order: the radio first, then out, the edge, then batteries (the town, the dog, the machete,
            // the clock), then home to the radio. Each objective shows after the line before it ends (Objectives).
            Flag("a1_radio_first", 1, "Try the war radio", "Prop_WarRadio", 0f, Story.Act1Bunker.FlagRadioTested),
            Reach("a1_out", 1, "Climb the ladder and open the hatch", "Marker_Hatch_Exit", 3f),
            Flag("a1_cliff", 1, "Go to the cliff edge", "Zone_CliffEdge_ActI_Reveal", 0f, "area_cliff_rim"),
            Flag("a1_town", 1, "Find new batteries: search the abandoned town", "Zone02_AbandonedTown", 35f, "area_town"),
            Kill("a1_dog", 1, "Kill the mutated dog", "Creature_MutatedDog", 0f, "act1_dog_defeated"),
            Item("a1_machete", 1, "Pry open the metal box for a better blade", "Prop_MetalBox_RustyKnifePry", "MacheteKnife", Subject22.Story.MacheteBox.Flag),
            // Playtest: the marker leads to the two-storey house, not to the clock; follow the ticking inside.
            Zone("a1_clock", 1, "Find the ticking clock in the two-storey house and take its batteries", "ClockBuilding_2Storey", 9f, "act1_clock_batteries"),
            Flag("a1_radio", 1, "Go home and fit the batteries in the radio", "Prop_WarRadio", 0f, Story.WarRadio.FlagPowered),
            Flag("a1_sleep", 1, "Sleep in the bunker bed (hold E)", "Marker_SleepSide_FG_Prop_Bed_A", 0f, "act1_slept"),   // beside the bed, not on it (play-test)

            // Act II (level 3 to 4)
            Flag("a2_camp", 2, "Find the camp in the woods", "Camp_ActII", 40f, "area_camp"),
            Kill("a2_wolf", 2, "Kill the white wolf", "Creature_WhiteWolf", 0f, "act2_white_wolf_defeated"),
            // GDD: the sword, 5 scrap and 15 wires are in the bag by the camp generator (locked until the wolf is dead).
            Item("a2_sword", 2, "Search the bag by the camp generator", "Loot_Bag_5Scrap_15Wires", "RustySword"),
            Flag("a2_antenna", 2, "Repair the antenna", "Interact_AntennaJunction", 0f, "antennajunction_done"),
            Flag("a2_sleep", 2, "Sleep in the bunker bed (hold E)", "Marker_SleepSide_FG_Prop_Bed_A", 0f, "act2_slept"),

            // Act III (level 4 to 5): the radio wakes him (video after the Act II sleep), then the Morse SOS.
            Flag("a3_radio", 3, "Answer the radio", "Prop_WarRadio", 0f, Story.WarRadio.FlagMorse),
            Item("a3_torch", 3, "Take the firetorch at the cave entrance", "Pickup_Firetorch", "Firetorch"),
            Item("a3_lighter", 3, "Take the dead camper's lighter", "Marker_SurvivorCorpse_Lighter", "Lighter"),
            Flag("a3_cave", 3, "Follow the blood trail into the cave", "Marker_CaveMouth_Entrance", 0f, "area_cave"),
            Flag("a3_brambles", 3, "Burn the brambles with the lit firetorch", "Marker_TorchPuzzle_Brambles", 0f, "act3_brambles_burned"),
            Reach("a3_exit", 3, "Find the way out of the cave", "Marker_CaveMouth_Exit_BearAmbush", 4f),
            Kill("a3_bear", 3, "Kill the bear", "Creature_BearBoss", 0f, "act3_bear_defeated"),

            // Act IV (level 5 to 6). Play-test order: camp at the cave exit, craft a paddle, row (the crocodile wrecks the
            // boat), swim, the bow on the shore, the mountain, the church (the cables), the bunker: dark, the smell; wire
            // the fuse box, connect and start the generator up top, switch the fuse on for light; the batteries.
            Flag("a4_shelter", 4, "Make camp at the cave-exit shelter", "FastTravel_rock_shelter", 0f, "camp_rock_shelter"),
            Item("a4_paddle", 4, "Craft a paddle at the camp's toolbox (wood and tape)", "Crafting_rock_shelter", "Paddle", "act4_boat_boarded"),
            Flag("a4_boat", 4, "Row the boat across the lake", "Boat_ActIV", 0f, "act4_boat_boarded"),
            Flag("a4_swim", 4, "Swim to the far shore", "Pickup_MakeshiftBow_ShoreCorpse", 0f, Subject22.World.CrocodileAmbush.SurvivedFlag),
            Item("a4_bow", 4, "Search the body on the shore", "Pickup_MakeshiftBow_ShoreCorpse", "MakeshiftBow"),
            Flag("a4_church", 4, "Climb the mountain to the church", "Zone06_Church", 30f, "area_summit_church"),
            Item("a4_cables", 4, "Search the church", "Pickup_ConnectorCables", "ConnectorCables", Subject22.World.BunkerPower.WiredFlag),
            Flag("a4_bunker", 4, "Go down into the bunker by the church", "FastTravel_church_bunker", 0f, Subject22.World.BunkerPower.EnteredFlag),
            Flag("a4_fusebox", 4, "Wire the cables to the fuse box", "Interact_ElectricBox", 0f, Subject22.World.BunkerPower.WiredFlag),
            Flag("a4_generator", 4, "Connect the cable to the generator up top and start it", "Interact_CableConnector", 0f, Subject22.World.BunkerPower.GeneratorFlag),
            Flag("a4_power", 4, "Switch on the fuse box", "Interact_ElectricBox", 0f, Subject22.World.BunkerPower.PowerFlag),
            Flag("a4_batteries", 4, "Search the bunker", "Loot_2Batteries_Tape_Wires", 0f, Story.StoryBeats.BatteriesFlag),
            Item("a4_crowbar", 4, "Take the crowbar", "Pickup_Crowbar_T1", "Crowbar"),

            // Act V (level 6). Play-test order: fast travel to the cave-exit camp, rain, sleep; the cave is flooded, swim
            // through; home is flooded too (the radio is gone); fast travel to the church bunker, bury the girl, sleep.
            Flag("a5_travel", 5, "Fast travel to the cave-exit camp (open the map with M, hold Space)", "FastTravel_rock_shelter", 0f, Story.StoryBeats.ArrivedCampFlag),
            Flag("a5_sleep", 5, "Sleep till morning", "FastTravel_rock_shelter", 0f, "slept_a5_sleep"),
            Reach("a5_flood", 5, "Swim through the flooded cave", "Marker_FloodLine_ActV", 5f),
            Flag("a5_home", 5, "Go home to the bunker", "FastTravel_bunker", 0f, Story.StoryBeats.BunkerFloodedFlag),
            Flag("a5_church", 5, "Fast travel to the church bunker", "FastTravel_church_bunker", 0f, Story.StoryBeats.BurialFlag),
            Flag("a5_rest", 5, "Sleep in the church bunker", "FastTravel_church_bunker", 0f, "slept_a5_rest"),

            // Act VI (level 6 to 7)
            Flag("a6_bath", 6, "Wash in the pond by the waterfall", "Water_LedgePond", 0f, Story.StoryBeats.BathFlag),
            Reach("a6_ledge", 6, "Climb down the waterfall to the eagle ledge", "Spawn_Eagle_Descent", 6f),
            Kill("a6_ledge_eagle", 6, "Fight off the eagle on the ledge", "Spawn_Eagle_Descent", 0f, "act6_descent_eagle_defeated"),
            Item("a6_hook", 6, "Take the grappling hook", "Pickup_GrapplingHook_Y65", "GrapplingHook"),
            Flag("a6_falls", 6, "Rope down to the lower falls", "RappelAnchor_2", 0f, "area_lower_falls"),
            Kill("a6_eagle", 6, "Kill the bridge eagle", "Spawn_BridgeEagle_ActVI", 0f, "act6_eagle_defeated"),

            // Act VII (level 7). Changed 9 Dec: a big signal fire on the gallery instead of the water lens and gasoline.
            // The beats live in Story/LighthouseEnding (flags a7_*); the isle is built by LighthouseBuilder (step 6).
            Flag("a7_island", 7, "Cross the bridge to the lighthouse isle", "ActGate_Bridge_Island2", 0f, "area_island2"),
            Flag("a7_gate", 7, "Pry open the padlocked lighthouse gate (crowbar)", "Gate_Locked_CrowbarT1", 0f, "act7_lighthouse_gate_open"),
            Reach("a7_climb", 7, "Grapple up to the lighthouse gallery", "Campsite4_Bedroll", 6f),
            Flag("a7_scope", 7, "Look out with the binoculars", "Point_Binoculars", 0f, "a7_scoped"),
            Flag("a7_lamp", 7, "Get the lighthouse lamp working", "Point_Lamp", 0f, "a7_lamp_smashed"),
            Flag("a7_camp", 7, "Make camp on the gallery and sleep", "Point_Sleep", 0f, "a7_camped"),
            Flag("a7_gather", 7, "Find 60 wood and 50 scrap metal on the island", "Beacon_Materials", 40f, "a7_materials"),
            Flag("a7_pit", 7, "Build the fire pit on the gallery", "Point_FirePit", 0f, "a7_pit_built"),
            Flag("a7_light", 7, "Light the signal fire (20 wood)", "Point_FirePit", 0f, "a7_fire_1"),
            Flag("a7_wait", 7, "Watch the far island", "Point_Binoculars", 0f, "a7_no_answer"),
            Flag("a7_rest", 7, "Sleep until midnight", "Point_Sleep", 0f, "a7_rested"),
            Flag("a7_wood", 7, "Find 20 more wood", "Beacon_Materials", 40f, "a7_more_wood"),
            Flag("a7_relight", 7, "Light the signal fire again", "Point_FirePit", 0f, "a7_answered"),
        };
    }
}
