# Subject 22: what we've built so far

First-time discoveries of unique items show a small icon-and-name card. Repeat pickups and stackable loot
such as food, bandages and arrows stay in the side feed. The discovery cards and Tab wheel use the supplied
white loot icons. Wheel icons turn grey when their slot has no item. Tutorial overlays have a darker backdrop,
and the held katana shows the blade without its sheath.

## Mission location boundaries

Locked routes show a translucent veil as the player approaches. Both cave mouths open after the Act III
radio objective, and the flooded shortcut opens in Act V. The town, woods camp, rock shelter, dock, mountain,
church bunker, waterfall descent, housing and Island 2 unlock with their related story steps. The lighthouse
compound still requires opening its gate. The boundary checks also cover movement around the route barriers
and travel destinations. In the pause menu, Developer mode exposes **Bypass location restrictions** for testing.

The Cloud Rim cutscene and its objective share the same grounded lookout. The Act I radio finishes its
dialogue before the hatch unlocks. The clock's subtitle and the sky match the 1 pm dial, and the batteries
become available after the clock dialogue. The machete box sits at street level beside the dog's spawn.
The held knife, machete and katana use their imported meshes. The knife's cutting edge faces left. The electric torch uses the supplied
`3dmodels/SM_Flashlight_01.FBX`, and the firetorch uses the existing torch prop. Selecting a light stows the blade.

## Gameplay cutscene videos

Seven supplied clips are wired into the current story triggers. The full cliff reveal plays at the Cloud Rim.
The other clips cover the starting hatch, the radio controls, the Act II wake-up, the bear ambush, the church
gravestone and the helicopter rescue. Gameplay pauses during playback. Hold Space or press Esc to skip.
The supplied prologue matches the video already in the opening sequence. See [Cutscenes](CUTSCENES.md).

This document records everything done on the project so far: the fixes, the decisions, the
systems, the tools, and how to use and test each one. Update it whenever something important
is added.

- **Last updated:** 2026-12-08
- **Branch:** `feature/player-and-blockout` (pushed to GitHub; no pull request opened yet)
- **Unity:** 6000.6.11f1, URP, Input System only
- **Main scene:** `Assets/Scenes/SampleScene.unity`

Related documents:

| Document | What it's for |
|---|---|
| [READ_ME_FIRST.md](../READ_ME_FIRST.md) | Setting up the project on a new computer |
| [REQUIREMENTS.txt](../REQUIREMENTS.txt) | Exact Unity version and the 7 Asset Store packs, with links |
| [MAP_LAYOUT.md](MAP_LAYOUT.md) | The agreed three-island map (replaces GDD Part 2.1) |
| [AGENTS.md](../AGENTS.md) | Rules for commits, branches and pull requests |
| Master Game Design Document (PDF, shared separately) | The full game design: story, acts, zones, items, enemies |

---

## Contents

1. [The game in one paragraph](#1-the-game-in-one-paragraph)
2. [Timeline](#2-timeline)
3. [Getting the project to open and run](#3-getting-the-project-to-open-and-run)
4. [The map](#4-the-map)
5. [Player controller and stamina](#5-player-controller-and-stamina)
6. [Interaction system](#6-interaction-system)
7. [Inventory, items and pickups](#7-inventory-items-and-pickups)
8. [Subtitles, hints and story flags](#8-subtitles-hints-and-story-flags)
9. [Act I: the bunker opening](#9-act-i-the-bunker-opening)
10. [Island 1 blockout](#10-island-1-blockout)
11. [Islands 2 and 3](#11-islands-2-and-3)
12. [The Subject 22 menu (all editor tools)](#12-the-subject-22-menu-all-editor-tools)
13. [File map](#13-file-map)
14. [What's in the saved scene](#14-whats-in-the-saved-scene)
15. [Known limitations](#15-known-limitations)
16. [Next steps](#16-next-steps)

---

## 1. The game in one paragraph

**Subject 22** is a first-person narrative survival game made by a team of three in 7 days for a
competition. The player wakes in an underground bunker on a floating island, explores three
islands joined by sky gaps, gathers supplies, crafts, fights mutated animals, and talks in Morse
code with a stranger in a lighthouse on a far island they can see but never reach. The story is
told in seven acts.

## 2. Timeline

All commits are on `feature/player-and-blockout`, oldest first.

| Date | Commit | What happened |
|---|---|---|
| 12-01 | `27b6f25` | Initial check-in of the Unity project |
| 12-02 | `1fc6e56` | Scene work, the WebGPU water package, and the setup docs |
| 12-05 | `a81d4d9` | Fixed Unity 6.6 compile errors; added the agreed map layout ([MAP_LAYOUT.md](MAP_LAYOUT.md)) |
| 12-05 | `bbf7d1d` | First-person player controller and stamina |
| 12-05 | `f9b1bc9` | Island 1 blockout generator |
| 12-05 | `020970c` | Interaction system (E / hold E) |
| 12-05 | `799236b` | Inventory, 29 items and pickups |
| 12-06 | `c2bf96f` | Subtitles, story flags and the Act I bunker opening |
| 12-06 | `c7b81ff` | Scene saved with the player, the Island 1 blockout and the test objects |
| 12-06 | `6990e93` → `d8541a7` | Islands 2 and 3: builders, hilly terrains dressed like Island 1, the bridge, pools, and the paint-saving fix |
| 12-06 | `8781db7` | [AGENTS.md](../AGENTS.md) team rules and the pull request template |
| 12-06 | `world-cave-bunkers-props` (PR #2) | Generated world from the PDFs: terrain, moated mountain, cave, bunkers, landmarks, creatures, sky. Playable player with vault, ledge climbing, ladders and swimming. See [GENERATED_WORLD.md](GENERATED_WORLD.md) and [BUGS.md](BUGS.md) and [../TODO.md](../TODO.md) |
| 12-06 | `fix/climb-camera-clip` | B8: the camera no longer goes inside the rock while hanging or climbing over the top of a climb wall. B22: shadows were pure black because the scene's sky-light file was missing; added Generate Sky Lighting and committed the result. B11: the F6 cave teleport now stands you outside the cave entrance. B7 can't be reproduced any more. B9: prone (Z) to crawl through the low cave gap. Fly mode (V) now collides and flies prone-sized; G is the old ghost fly |
| 12-07 | `feature/descent-platforms-grapple` | TODO W1 + W2, B17. The waterfall descent is now a switchback trail of stone ledges (each beside the one above, at most 4.5 m lower) with two walkable platforms: the eagle fight at y 95 (7.5 × 6.5 m) and the grappling hook at y 65 (5.5 × 5 m). New `GrappleRope` (hold E at an anchor, needs the hook): rope 1 drops from the hook platform to a landing platform, rope 2 to the foot of the cliff; the lighthouse gallery on island 2 has one to throw the hook up and climb. The verifier checks the platforms, every drop and the ropes. Shift + F2–F4 teleport to the platforms and the lighthouse rope. The lighthouse gallery deck is flat to stand on (its collider was a dome). TODO W3: waterfall effects from `WaterfallFx` (step 4): splash rings, droplets and foam on the lower lake, spray and mist on the descent steps near the falls, and a generated looping roar (`Assets/World/Generated/A_Waterfall_Roar_v2.wav`; v2 is pink noise above ~150 Hz, louder, since the first was mostly sub-bass that laptop speakers can't play) at the splash, the face and the lip that gets louder as you come closer |
| 12-07 | `fix/crates-radio-scale` | TODO P2, B1, B2. The organizer crate and radio models import at 1/100 scale, so they were a few cm across. `MustUsePropsPlacer` (step 5) now scales each from its measured bounds: crates 0.9 m long on the ground, the radio 0.45 m wide on the bunker table, with the headphones and spare battery placed beside it. The verifier checks their sizes and that the radio set sits on the table. New `MustUseLook` gives them better materials (the models stay, as the organizer requires): the crate now uses its metalness, roughness and AO maps, and the radio, headphones and battery, which ship without textures, get generated ones (worn, chipped olive paint with grime and scratches; matte rubber), in `Assets/World/Generated/Props` |
| 12-07 | `fix/crates-radio-scale` | TODO S3: act gates. New `ActGate` (`Assets/_Project/Scripts/Story`): an invisible wall that opens when its act is reached (`act{N}_started` or `act{N-1}_complete`, for the act state machine S2 to set), with a monologue line when you walk up to it. Step 8 places four under `ActGates`: both cave mouths (Act III), the foot of mountain road A (Act IV) and the island 1 end of the bridge (Act VII). The verifier checks each one opens at its act, has a line, and really closes the way (no crawling under, jumping over or walking round). Dev tools: O turns every gate off and on. Also: build steps now refuse to run in Play mode (the changes were lost), the cloud particles no longer log "Particle Velocity curves must all be in the same mode" every frame (SkyBuilder fixed, step 8 repairs older scenes), and the cave doorway check ignores gate walls |
| 12-07 | `fix/crates-radio-scale` | TODO P3: the Act IV boat. New `Boat` (`Assets/_Project/Scripts/World`). Step 8 turns the dock's boat model (the Flooded Grounds pack boat, scaled from 11 m down to a 4.6 m rowing boat; no download needed) into `Boat_ActIV`. Hold E on it to board (Act IV on, or press O), W/S to row, A/D to steer, E to get out onto any bank or dock beside it. A lantern on the stern lights when you board. Rowing to the mountain, it breaks 31 m from the landing (the `Trigger_BoatBreak_9sFromEastShore` distance) whatever way you come: "Something hit the hull", it sinks, and you swim the rest (a swimmer who tires is put on the landing). Sets `act4_boat_boarded` and `act4_boat_broken`. The verifier checks it floats by the dock, the deck is within reach, the straight row to the break point is clear water, and the swim fits the 30 s limit. The crocodile attack itself is A5 |
| 12-08 | `feature/lake-croc-flood` | **B20:** the lake (with the moat and lower lake) is officially at 7 m (`GreatLakeWaterY`), where the team had moved it; step 8 moves the lake mesh there, and the dock, boat, crocodile and waterfall effects follow. **A5 (B14):** new `CrocodileAmbush`: the crocodile (now 6 m) lurks with only its eyes above the water near the break point, starts circling the boat as it rows close, lunges and hits the hull (the boat breaks on the hit), then circles the swimming player and sinks away once they are on land. **S5:** new `CaveFlood` turns the shortcut's flood water on in Act V (K floods it early); the water is underground-aware (`WaterVolume.underground`). Swimming can now dive (C down, Space up, W swims where you look, 25 s of breath, murky view), so the ~16 m under the tunnel ceiling can be swum (part of B10). Shift+F5 teleports to chamber B. **P5 (B3):** new `HandLight`: F switches between the electric torch, the lantern and the firetorch (needs the lighter; water puts it out), then off. New `Lantern` item. The lantern lies on the dock, the firetorch at the woods camp and the lighter on the cave corpse; the firetorch burns out at the cave's "torch dies" spot. **B12:** a lit lamp under both bunker hatches. The verifier checks all of these |
| 12-08 | `feature/lake-croc-flood` | **B10:** the Ironhide and Rad-Shield trinkets lie on the two sunken boats (step 8 now sets the boats on the real lake bed, about 6 m down) and the Stamina trinket on the lower lake bed; each glows faintly in the murky water. **Torch puzzle:** new `BrambleBarrier`: the cave's brambles are now a solid wall across the main route until you burn them with the lit firetorch (hold E); sets `act3_brambles_burned`. O lets you through without burning. **A6 / B19:** creatures are sized on their meshes, not their loose skinned-renderer boxes (new `PrefabDressing.MeshBounds`), to the heights in `PopulateBuilder.CreatureHeights`. The verifier checks the trinkets (depth fits one breath), the bramble wall (blocks at crawl, crouch and head height) and each creature's height |
| 12-08 | `feature/map-areas-travel` | **U2:** new `WorldArea` and `AreaDiscovery`: 18 named areas (from the `Zone0x_*` markers where there is one) under `World_Areas`; entering one the first time fades in its title, a gold rule and a subtitle ("THE ABANDONED TOWN", "Its clocks stopped long ago"), once per save (`area_{id}` story flags). Underground areas (both bunkers, the cave) count only with terrain overhead, so the cave and the woods above it stay apart. `AreaDiscovery.Discovered` is there for the XP system (U3). **M1:** new `WorldMap` (M opens it): a top-down picture of islands 1 and 2 that step 8 renders and saves as `Assets/World/Map/WorldMap.png` (also Subject 22 > Tools > Capture World Map), fogged except the discovered areas and a trail round where you walked, with area names, found camps, the player arrow and the objective marker (`WorldMap.SetObjective`, for S4). Wheel zooms, drag pans. **M2:** new `FastTravelPoint` on four camps under `World_FastTravel` (starting bunker, rock shelter, church bunker, lighthouse gallery). Walking up to a camp finds it; fast travel itself opens at the church bunker (MAP_LAYOUT); click a found camp twice (or click and Enter) to travel with a fade. Blocked before the camp's act, when climbing, swimming, rowing or in mid-air, and by `FastTravelPoint.ExtraBlock` (for combat). O (gates off) opens it for testing. The verifier checks the areas cover the main places, every camp has floor and headroom and isn't in water, and the map picture covers them all |
| 12-08 | `feature/combat-ai` | **F1, F2:** new `PlayerCombat` (GDD 3.1 controls): LMB light attack, Shift + LMB heavy attack (staggers), Q parry, Left Ctrl dodge (a quick step nothing can hit), all costing stamina, with the GDD damage table (rusty knife 20/35, machete 30/45, rusty sword 40/60; your best blade is used), a stand-in first-person blade (until P6), hit marker and generated swing, hit and clang sounds. **A1, A2, F3:** new `Creature` on every Creature_* model (step 8, stats in `PlayableBuilder.CreatureTable`, GDD health: dog 120, wolves 200, alpha wolf and bear 1000): idle → notice → chase → attack → stagger → dead, steering over the ground (no navigation mesh; it won't step off drops or into deep water), giving up and going home healed when led too far or when the player dies. Movesets: dog bite (red); wolf bite (red) and lunge (yellow); bear paw-strike combo (yellow), charge and bite (red). Each attack's wind-up tints the animal yellow or red with a matching light and a PARRY / DODGE cue on the HUD; a parried attack staggers it and staggered animals take 1.5× damage. The GDD radiation aura (1 HP/s near, 3 HP/s in melee), health bars (a top bar for the bosses), story flags on kills (`act1_dog_defeated`, `act2_white_wolf_defeated`, `act3_bear_defeated`, ...), `Creature.Killed` for XP, and loot (hold E on the body). Creatures sleep until their act (O wakes them). Animals hear you within 9 m even without line of sight. Step 8 moves the bear boss off its marker on the rock down to the path past the rock shelter. The crocodile circles nearer the surface, now lunge-bites a swimmer (red), and attacks a rowing boat from in front of where you look. New fight teleports (Shift + F6–F8): bear, wolf pack and housing dogs. New `AnimalVoices` (generated until AU2): dogs bark, wolves howl, the bear roars and the crocodile rumbles and hisses; animals call when they see you, now and then at home and in a chase, snarl at every wind-up (deeper for red moves), yelp when hit and cry out when they die. Dying wakes you at the last campsite found. Eating moved from F (the light, per the GDD) to R. The verifier checks the weapon table, every creature's health, body, moves and colours, wind-ups long enough to react to, and open ground round each |
| 12-08 | `feature/xp-objectives` | **U3:** new `Progress/Experience` on the player: XP for objectives (40), acts (150), areas found (50, from `AreaDiscovery.Discovered`), campsites (75), kills (half the animal's health, from `Creature.Killed`) and items (5 to 75 by category), all in one table; an XP bar under stamina, "+50 XP  Discovered: The Hollow Woods" pop-ups and a level-up banner. Levels now run 1-7 on the GDD 3.3 curve (`Survivor.MaxFor`: 100, 120, 140, 180, 200, 220, 250); the GDD's story milestones (the dog, end of Act I, end of Act II, the bear, the church bunker, the bridge eagle) always bring at least their level, and a level-up refills health and stamina. Act I checkpoints save the XP. **S4:** new `Progress/Objectives` and `ObjectiveTable`: a 31-step objective chain over all seven acts on the world's markers (a first version until S1), shown top right with the act title, and a gold on-screen marker that works in the GDD's two stages (a search circle, also drawn on the map, then snapping onto the target in sight within 15 m). Finishing an act's last objective sets `act{N}_complete`, so the act gates open in order. J completes the current objective (testing). The verifier checks the level curve, XP table, milestones and every objective's target and item |
| 12-08 | `feature/creature-motion-eagle` | **A4:** the eagle model (a free static download, converted from GLB to OBJ in `Assets/Characters/Eagle`, 2.6 m wingspan) and new `Combat/Eagle`: three eagles from step 8 (`PlayableBuilder.EagleTable`) over the waterfall descent ledge and the bridge (Act VI) and the housing area (Act VII), 100 HP each. It soars over its marker, notices you, circles overhead, then winds up (hovers, screams, glows red) and dives: red, so dodge, until the last split second when it flashes yellow, and a parry then is the GDD parry-strike (50 damage) that knocks it to the ground, where blades reach it. A swoop does 20 plus 20 bleeding over 4 s. It goes home healed when led away or when you die. Its wings flap in code (the mesh's wing vertices bend round each shoulder), it tilts and banks as it flies, and it has a generated screech. Kills give XP and set `act6_descent_eagle_defeated`, `act6_eagle_defeated` (level 7) and `act7_housing_eagle_defeated`; the objectives now include them. New Shift-page teleport to the descent eagle. The verifier checks each eagle's health, act, flag, wind-up, size and readable mesh |
| 12-08 | `feature/creature-motion-eagle` | **A3:** new `Combat/LegMotion` on every four-legged creature (step 8), driven by `Creature` each frame with its speed and attack: a walk (one leg after another) when slow and a trot (diagonal pairs) when running, the hip swinging and the lower leg folding as the paw comes forward, strides scaled to the animal's size. In a wind-up the front legs brace and the hind legs gather; the bear rears its right paw for the paw strike and brings it down on the strike; dead animals' legs fold. The bear is rigged (Mixamo-style bones), so its leg bones turn; the wolves and dogs are single static meshes, so step 8 makes them Read/Write and their leg vertices (lower half, split left/right and front/back) bend round a hip and a knee. It skips work out of sight, far away or standing still. The verifier checks each creature has legs it can move |
| 12-08 | `feature/animals-finish` | **F4:** new `Combat/PlayerBow` and `Combat/Arrow`: with the makeshift bow (or the sword-bow) and arrows, hold RMB to raise and draw (the view zooms, a sight closes in), LMB to shoot. Arrows fly with a little drop, are checked along their whole path, and stick where they land; damage and speed grow with the draw, up to the GDD's 100 body / 200 headshot (`PlayableBuilder.BowTable`; `IHasHead` on creatures and eagles). Walk over a stuck arrow to pick it up (no XP for it); arrows in an animal come back once it's dead. An arrow knocks an eagle out of the sky. Holding the draw costs stamina; a dodge or a hit lowers the bow; the arrow count shows bottom right. Stand-in bow and arrow models built in code. **F5:** new `Combat/PlayerHitReaction` (the view is knocked away from a blow, a red mark points where it came from, a thump; smaller knocks for bleeding, falls and radiation; below 30% health a heartbeat and a pulsing red edge) and `UI/DeathScreen` (at 0 health the view drops to the ground, "YOU COLLAPSED", and Space wakes you at the last camp found, else the bunk, with your inventory; the animals go home). `Survivor` gains `Damaged`, `Died`, `HoldOnDeath` and `Revive`. Creatures flinch away from each hit. **AU2:** `CombatSounds` remade: a whoosh swing, separate light and heavy flesh hits, a ringing parry clang, the bow's creak and twang, arrow impacts, the player's hurt thump, heartbeat and collapse (the animal voices were done in `AnimalVoices`). **A7:** new `World/Critters`, `BirdFlock`, `FishSchool` and `RatScare` (step 8, under `World_Ambient`): 6 bird flocks that scatter when you come near, fish schools in the Great Lake and the lower lake that dart away, and the Act I rat scare on the clock building's ground floor (once per save). Stand-in models built in code. The verifier checks the bow's damage, the hit reaction and death screen, the flocks, that the fish are in water at least a metre deep, and that the rats stand on a floor |
| 12-08 | `feature/crafting` | **I4:** new `Items/Crafting` on the Player and `Items/CraftingStation`. Step 8 puts a stand-in toolbox next to every campsite (`World_Crafting`, on flat floor in sight of the arrival spot); E opens a crafting window in the HUD style: the recipes on the left, what each needs (have / need, in red when short) on the right, W/S to choose, Enter or a click to craft, E or Esc to close (Esc doesn't also open the pause menu). Recipes (`PlayableBuilder.RecipeTable`, GDD 3.3): **Arrows** 2 Wood + 1 Scrap Metal = 5 (needs a bow), **Bandage** 2 Tape (not in the GDD's table; bandages aren't loot), **Sword-Bow Hybrid** Rusty Sword + Makeshift Bow + 4 Tape + 2 Scrap Metal at level 7 (uses up the sword and bow). Crafting gives no XP. The verifier checks the recipes and that every camp has a toolbox on a floor. Also: each animal now gives its own "sleeps until Act N, press O" hint (one shared hint left later animals silent) |
| 12-08 | `fix/playtest-feedback` | **Playtest fixes (Dineth, 8 Dec):** **Loot:** E in a ring with "Loot" (the ring fills while held); ordinary loot is a tap, story loot a 1.5 s hold; E also works on loot near the crosshair and the focus no longer drops for a frame (the prompt flicker); the floating loot markers no longer show an E that does nothing. **Clock (Act I):** new `Story/ClockBeat`: the clock lies in loose rubble upstairs in the two-storey house; hold E to pick it up, a short close-up, then E takes the batteries out; the objective points at the house and says *Inside the search zone* inside (new `ObjectiveStep.zone`); the tick carries downstairs. **Sound:** the floor creak is a short random slice, only sometimes, only on house wooden floors; no animal death cry; no idle eagle screeches; the pause menu pauses all world sound and ticks on button hover. **Eagle:** a warning scream, a dive at the face, a strike, then it flies off; no attacks while underground; a new eagle halfway up mountain road B (Act IV). **Church bunker:** dark until the generator is started and the electric box wired (new `World/BunkerPower`, two Act IV objectives); the dev teleport now lands inside the room. **Other:** vignette only below 20% health; modern XP bar at the bottom; developer mode skips loot locks and item needs and moves the story to the act of the place you walk into; a prone card after the cave brambles burn; generated icons for weapons and the bandage in the wheel (real PNGs go in `Resources/Icons`); the rubble heap prop (plank and stones) is no longer built anywhere. Verifier: `CheckPlaytestFixes`. |
| 12-09 | `feature/island2-dressing` | **P13:** island 2 is dressed like island 1. New `Island2Vegetation` (end of step 6) copies island 1's hand-painted terrain trees (trees, bushes, plants and the Flooded Grounds fences) and its grass and flower detail layers onto island 2: trees in groves at island 1's density and on slopes island 1 has them on; fences in broken runs (a quarter of the pieces missing) 6.5 m either side of the roads from the bridge to the port and from the port to the lighthouse gate, and in an arc round the inland side of the port yard; grass and flowers at island 1's average density in patches. Nothing grows on the roads, the port yard, the lighthouse compound, the bridge landing, or on/near anything placed on the island (props, loot, spawn points, campsites). The verifier checks island 2 has trees and grass (unless it is marked hand-painted). To paint it by hand instead: **Subject 22 > Island 2 > Clear Trees, Fences, Grass And Flowers** (or **Keep My Hand Painting** to keep what is there), then use the Terrain's Paint Trees / Paint Details tools; step 6 then leaves island 2 alone (lock object `Hand_Placed/Island2Vegetation_HandPainted`). **Copy From Island 1 Again** undoes that. New `TerrainPaintKeeper`: a few seconds after a brush stroke on `Terrain_Island01` or `Terrain_Island02` the terrain data is written to disk (painting otherwise stays in memory until Save Project); painting island 2 also marks it hand-painted and saves the scene. Step 1 (island 1) and step 3 (island 2, when hand-painted) copy the trees, fences, grass, flowers and ground paint before rebuilding the terrain and put them back, trees re-seated on the new ground. **A tree type with no prefab breaks a terrain's collision** (the player, the wolves and the lighthouse fell through island 2): island 1 has two tree types from a pack that isn't imported on every PC, so island 2 never copies empty tree types and removes any it gets; the verifier fails on them on island 2 and warns on island 1. |
| 12-09 | `feature/island2-finish` | **P9 (in part):** the lighthouse compound on island 2 can be entered in Act VII. Step 8 (`PlayableBuilder.AddLighthouseGate`) replaces step 3's 4 m gate box (which left 1.5 m open either side in the 7 m gap of the fence ring) with a double gate hinged on the fence posts: hold E with the crowbar to pry it ("Chained shut. A crowbar would pry it open" without); either leaf opens both, outward. `Openable` has a new optional story flag: set on opening, and a gate whose flag is already set starts open (`act7_lighthouse_gate_open`). Just inside, a 1.1 m barricade of fallen panels across the gap to vault; then the gallery rope (grappling hook) to campsite #4 and the binoculars. Objectives *Pry open the lighthouse gate* and *Climb to the lighthouse gallery and take the binoculars* come before *Light the lighthouse beacon*. The verifier checks both leaves need the crowbar and remember opening, the barricade is vaultable and the closed gate has no gaps. **B48:** act gates are one-way: the invisible wall only keeps the player out, and switches off while the player is past it (with a band either side so it never closes round them), so nobody teleported or free-roamed past a gate is trapped coming back (the likely cause of the bridge stuck spot). **Bridge look:** the organizer bridge model sat on a fixed 0.9 m lift, about a metre above the walkable (hidden) deck, so crossing looked like wading through it with the handrails overhead; step 5 now measures the model's plank height (`MustUsePropsPlacer.PlankHeight`) and lines the planks up with the deck, and the verifier checks they are within 15 cm. **TODO refresh:** U1 marked done, U10, I1, I3 and P11 updated to what the code has. |
| 12-09 | `feature/island2-finish` | **P9 (Act VII beats) and Act VII items:** new `Story/LighthouseBeacon` on the gallery's `SignalFire_GlassLens_Point`, built by the new `Act7Builder` (end of step 8): four beats in order, each a story flag so a save restores it: hold E to smash the cracked lamp glass (`act7_lamp_smashed`, glass shards and a crash), fit the spare lens (`act7_lens_fitted`, uses the Spare Lens), light the signal fire in the drum behind it (`act7_beacon_lit`, 20 Wood and half the Gasoline Can per attempt: the first leaves half, the second uses it up; flames, a flickering light and a beam out to sea through the lens), then signal with the cardboard shutter: it covers and uncovers the beam in S-O-S, then "Nothing. No answer." (`act7_signalled`, can be repeated). **Items:** the port steel box gets a lid that pries off with the Tier 2 crowbar and gives the Gasoline Can; the Cardboard lies on the gallery by the beacon; the Spare Lens lies on a crate beside the glass case in the big forgotten house (it replaces the old "take apart the glass box" point). **S9:** `Experience` sets `crowbar_tier2` at level 7 (it was never set, so the organizer crates could only be opened in developer mode). **Objectives:** Act VII now runs bridge, wolf pack, steel box, gate, binoculars, cardboard, smash the lamp, the houses, the spare lens, fit it, light the fire, signal. Item objectives also count once their item is used up (a lens fitted before its step came up). `CampfireBuilder.AddFlames` makes the fire. Optional sounds `World.GlassBreak` (`Glass_Break.mp3`) and `World.FireIgnite` (`Fire_Ignite.mp3`) fall back to existing ones. The verifier checks the steel box, cardboard, lens and beacon. |
| 12-09 | `fix/playtest-blockers` | Play-test blockers (`Docs/PLAYER_TESTING_FEEDBACK.md`): falls are measured from where the drop began, so the grappling-hook descent and fly-mode landings no longer send the player back to the hook; the rope is faster (6 m/s, 14 m/s with Shift); the death screen reads "YOU DIED" with the cause (`Survivor.Damage(amount, cause)`) and has **Restart from the last checkpoint** and **Go to main menu** buttons. |
| 12-09 | `fix/playtest-glitches` | Play-test glitches: **B50** dead animals rest on the ground (`Creature.RestOnGround`: the lowest corner of the body box sits on the ground; the bear sank half its width into it). **B51** climbing never hangs the camera inside the mountain: `PlayerTraversal.HeadClear` also checks the terrain height (`UnderTerrain`, holes excepted) and the hang point moves out up to 1.6 m or lower; the verifier checks every climb ledge. **B52** island 2's bridge landing is set from island 1's end of the bridge plus a 6° rise (`OuterIslandsBuilder.LandingY`, so the bridge stays under 12°), the ground past it climbs at 10° at most instead of a 6 m bank in 14 m, and there is no crumbling rim where the bridge lands (`OuterIslandsBuilder.Island2Height`, step 3); the verifier checks the slope past the bridge end. |
| 12-09 | `fix/playtest-glitches` | **Island 3 backdrop:** a terrain top like islands 1 and 2 (`TerrainData_Island03`: grass, mud patches, rock on slopes, dirt round the buildings, about 700 of island 1's trees in groves; no collider) on the floating rock. The town: the grey boxes and cylinder are replaced by up to 30 Flooded Grounds buildings (brick houses, industrial buildings, cabins, the church) at their real size next to the lighthouse, kept apart, leaning and half sunk, plus four broken high-rise stumps, and the `LightHouse_A` model at 32 m with the beacon in its lamp room. A cloud band (particles) floats under the island and darkens at night (new `World/NightDimmer`). Every collider on island 3 is off. `BeaconBlink` follows `DayNightCycle.Night`: by day a small dim glint (the binoculars beat may be in daylight), at night the light is on and the halo three times its size. The light is turned on island 2: a spot light and a fading beam cone (`Beacon_Beam`) aimed at the island 2 gallery, shown while it blinks at night. The lighthouse is centred where Dineth's grey-box one stood. Island 3 has hand edits on top of the build: **Subject 22 > Island 3 > Lock (Keep Hand Edits)** makes step 3 skip it, **Rebuild (Replaces Hand Edits)** builds it fresh. New verifier checks: beacon set up and off at the start, no colliders, the lighthouse model and cloud band, the line from the gallery's `Point_Binoculars` to the beacon clear, within the camera's draw distance and not hidden by fog. |
| 12-09 | `fix/story-loot-hold-check` | Verify failed on the crowbar and the scrap bag after PR #27 halved every pickup's hold time (story loot 1.5 s -> 0.75 s). The verifier now asks story loot for a held press of 0.5 s or more (was 1 s) and says how long it is held. |
| 12-09 | `fix/story-loot-hold-check` | Play-test: the cave body, lighter and torch no longer float. New `World/Editor/GroundProbe` finds the floor skipping triggers, the placed object, the player, dead bodies and terrain holes (the cave mouth is a hole; the editor's terrain collider could still be solid there). The light pickups and `BodiesBuilder` use it, refresh the terrain colliders first and log what each rests on. Verify is stricter: a pickup within 0.15 m of the floor, a body within 0.2 m. |
| 12-09 | `fix/story-loot-hold-check` | Play-test: the cave-exit camp's sleeping bag no longer floats. `PropsBuilder` lays it on the ground under it (not on the grey-box bedroll, which hung over the slope) and sinks the hidden bedroll, whose collider is the Sleep spot, under it. Verify checks the bag is within 0.15 m of the ground, and the hand-light pickups are now measured by the model the player sees (`PropModel`), not the hidden stand-in. |
| 12-10 | `fix/story-loot-hold-check` | Play-test 2: church bunker in story order: connector cables picked up in the church (`Pickup_ConnectorCables`, new `ConnectorCable` item), new `FuseBox` (wire the cables, then switch on the fuse once the generator runs), the corridor to the girl closed by `Bunker_DarkBlock` until the lights are on, daylight down the shaft, A4 voice lines (new `SayLine`), the bed locked until the burial (`SleepSpot.Lock`), a light and first-visit hint at crafting toolboxes. Cave: a flame on the held firetorch with a brighter light at its tip, the dead man along the tunnel middle, dead-branch brambles. Ladder: S alone climbs down from a hatch, W at the foot only grabs walking towards it. The bear waits until the player has passed the cave-exit camp; the camp bag tilts to the slope. Ropes: E lands out of fly mode, climbing from the foot no longer lets go at once. Verify checks the new bunker pieces. |
| 12-09 | `fix/story-loot-hold-check` | Play-test: no boulder between the cave-exit camp's campfire and sleeping bag. `CaveBuilder` keeps the cave-exit boulders 3 m from the camp (`CaveBuilder.CampClear`), and Verify checks it. **Build Steps > 2** now also runs step 4: step 2 rebuilds the bunker and cave zones, which removed the Act II antenna that step 4 puts there. |
| 12-09 | `fix/story-loot-hold-check` | Play-test: the cave-exit camp's bedroll (and its sleeping bag) moved into the firelight, 2.8 m from the fire (was 3.8 m, unseen at night); the boulder clear zone follows it. The dock boat's model is turned 180° inside the boat so it faces the way it rows (a `Turned180` marker keeps a rebuild from flipping it back). Batteries no longer come from ordinary loot: the organizer crate mix with a battery now gives 2 wire and a can of food; Verify fails if any pickup other than the story's battery spots, or any creature drop, gives one. Developer key **L** gives the Tier 2 crowbar now (opens the organizer loot boxes and the port steel box). |
| 12-10 | `fix/story-loot-hold-check` | Play-test: the Act I clock's face showed the whole photo texture as a small ellipse; a disc with just the dial (`Clock_Dial`, cropped by texture scale and offset) now covers the face, and a black battery box (`Clock_BatteryBox`) sits on the back the close-up shows. Taking the batteries says "Two batteries. Still good. That's what I came for. Let's go home." (VOICE_LINES A1_23). The bunker beds are sleep spots themselves (the old spot was a box hidden behind the bed's colliders, so E did nothing), and the sleep objectives' marker stands beside the bed (`Marker_SleepSide_<bed>`), not on it. Verify checks all of these. |
| 12-10 | `fix/story-loot-hold-check` (2) | Play-test: **ladders** - S at the top grabs the ladder and climbs down, and just after grabbing the body moves over the shaft before descending (the hatch rim stopped it). **Crawl gap** - an invisible ceiling 0.8 m over the cave's tight gap (`CrawlGap_Ceiling`, step 8) makes it crawl-only (a crouch is 1.0 m, the gap 1.07 m), and new `World/CrawlHint` triggers at both ends say "Press Z to crawl". **Brambles** - the wall stays solid with the act gates off, the unlit prompt says to light the firetorch (F) then hold E, and hidden campfire flames (`Bramble_Flames`) burn across them. **Lighthouse gallery** - the markers' own colliders are off while they're placed, so the battery crate no longer climbs onto itself each rebuild. **Cave-exit campfire** - the sleeping-bag step hid every renderer in the camp (the campfire's logs, the overhang); it now hides only the bedroll. Verify checks each. |
| 12-10 | `fix/story-loot-hold-check` (3) | Play-test: **cave flood** - `CaveFloodY` 13.5 -> 11.2 (under chamber A, chamber B and the B tunnel, so it no longer hangs over dry floor), and the flat 22x26 m box is replaced by `FloodWater_Cave_Shortcut`, a two-sided surface along the shortcut tunnel only where its floor is under water; the swim area uses the same cells (~9 m dive). **Ambience** - under a roof the day/night/wind beds keep playing at 35 %, low-passed; they fade out only underground (head well under the terrain). **Splashes** - the lake-shore sounds within 42 m of the cave-exit camp are left out, and the swim splash plays only the clip's first 1.3 s, at most every 4 s. Verify checks each. |
| 12-10 | `fix/story-loot-hold-check` (4) | Play-test: **UI size** - `HudStyle.Boost` (1.15) scales `HudStyle.S` and the text sized from the screen height; the start-menu logo is 1.3x, capped to the panel. **Generators** - none at the abandoned camp; the church one's `Interact_CableConnector` is moved onto the model and the model put under it (looking at it gives the prompt), the grey-box `Battery_Box` hidden; `BunkerPower` blocks the generator until `church_bunker_entered` (set the first time the player is down by the electric box). **Loot** - new `LootPlacement` (end of step 6) moves crowbar crates out of walls, roof loot down to the floor inside and floating loot onto its floor in the town, housing, port, camp and food cans, logging each move; food cans need a ground floor under a ceiling; `Pickup_Bandage_Floor` lies on a town building's ground floor. Verify checks each. Morse decoding ticked (Muditha, PR #27). |
| 12-10 | `feature/story-cutscene-videos` | **Story videos (with Codex):** `UI/CutsceneVideo` plays the supplied clips from `Resources/Cutscenes` (radio, hatch, cliff edge, Act II wake-up, bear, burial, helicopter) with subtitles; hold Space or Esc skips. **Act I order (play-test):** radio first (the hatch is locked until then), hatch, cliff edge, batteries in the town, dog, machete box, clock, home to fit the batteries, sleep (`ObjectiveTable`, new `Story/Act1Flow`: hatch lock, auto-close, lines after the videos). New `Story/WarRadio`: the radio's stages through the acts; the Morse decoder moves to Act III (**Answer the radio**). Objectives wait for the current line. **Morse decoder:** the received code is written out letter by letter as it plays, with END OF MESSAGE. The clock sets the sky to 4 pm. |
| 12-10 | `fix/story-loot-hold-check` | Play-test 2, story blockers: the dock boat needs a Paddle (new item; recipe 2 Wood + 1 Tape, one only), with `Pickup_PaddleWood` beside the rock shelter toolbox and a new objective. The crocodile is always visible when it strikes and the view turns to it; the wreck takes the paddle and all food but 2 cans and leaves 18% health; the head sways while swimming (`FirstPersonController.CameraRoll`, `LookToward`). The grappling hook has a story sparkle, a glint and a platform hint (`HookGuide`, `CrawlHint.Configure`). Bow: an objective to take it (10 arrows), equipped from the wheel or by drawing (the sword is put away), held in the right hand, near-straight arrows; the sword-bow hybrid recipe is gone; no weapon shows while climbing. Verify checks the paddle, the wood, the hook hint and the arrows. |
| 12-16 | `fix/story-loot-hold-check` | Merged main (PR #32, play-test round 3). Where both branches fixed the same play-test items, main's version is kept: the church bunker order and cables (`BunkerPower`, `ChurchCables`), sleep rules, bear timing, paddle and boat losses, firetorch flame, ladder grab and swim roll. This branch's duplicates are removed (`FuseBox`, `SayLine`, the `ConnectorCable` item, the bunker dark block, the church cables pickup, the paddle wood, the church bed lock), so the 12-10 rows above that mention them no longer apply. Kept from this branch: the bow rework, the hook guide, dead-branch brambles, the cave body, the camp bag, the rope fixes and the crafting hint. |
| 12-16 | `feature/voice-lines` | **Voice lines:** the renamed ElevenLabs clips moved from `SourceAssets/Voice/` to `Resources/Voice/<ID>.mp3` (98 clips; one unused take stays in `SourceAssets`). `UI/VoiceLines.cs` lists every line ID and its words from `Docs/VOICE_LINES.md`, plus a few aliases where the game text differs (A1_09 is split over two subtitles, A1_18, A4_21). `ScreenUI.Say` matches the words (case and punctuation ignored), plays the clip and keeps the subtitle up until it ends; lines without a clip are subtitles as before. 81 clips play; 17 still need a trigger (TODO C6). |
| 12-17 | `feature/voice-lines` (2) | Recorded the 13 lines the game says that had no clip (A1_19, A4_04, A4_17, A7_06, A7_12, A7_14, A7_17 to A7_21, G_10, G_11), same ElevenLabs voice and settings. 111 clips in `Resources/Voice/`; every line the game says now has a voice (94 play). |
| 12-17 | `feature/voice-lines` (3) | Developer key **N** skips to the ending (`LighthouseEnding.DevSkipToFinale`): Acts I-VI and every Act VII step up to "Sleep until midnight" count as done (quietly: no act cards, XP or old discovery lines), the gate opens, the lamp is smashed, the pit is built, it is midnight, the bag gets the lighter and 20 wood, and you stand by the bed on the gallery. Hold E at the fire pit to play the far light, the helicopter, the rescue video, the credits and the end card. `PauseMenu.DevQuiet` keeps the act cards quiet for such jumps. |
| 12-17 | `feature/voice-lines` (4) | **The ending is voiced:** the Act VII lines in `Docs/VOICE_LINES.md` now use the words the game shows (A7_05, A7_07, A7_08, A7_09, A7_11, A7_13, A7_15, A7_16 rewritten; A7_22 to A7_30 added) and all 17 are recorded. `VoiceLines.cs` was regenerated; A7_14 plays across the two subtitles "Nothing." and "No answer.". 128 clips in `Resources/Voice/`. |

## 3. Getting the project to open and run

When we started, the project wouldn't enter Play mode and the water was pink. These were the
causes and fixes:

| Problem | Cause | Fix | Committed? |
|---|---|---|---|
| Pink water | The **Simple Water Shader URP** (IgniteCoders) folder was missing even though Package Manager said "In Project" | Re-imported the pack from Package Manager | n/a (pack is gitignored) |
| `Readme.asset` parse error | An apostrophe in the IgniteCoders readme broke the YAML | In `Assets/IgniteCoders/Simple Water Shader/Info/Readme.asset`, changed `There's` → `There''s` and `doesn't` → `doesn''t` | **No**: pack is gitignored, so every teammate must do this |
| Surfaces in shadow are pure black (e.g. the F9 climb wall) | `SampleScene`'s generated sky-light file (`LightingData.asset`) was never committed, so the ambient light was zero | **Subject 22 → Generate Sky Lighting (fixes black shadows)**, then commit `Assets/Scenes/SampleScene/` | Yes |
| CS0619 `GetInstanceID` errors in the WebGPU water package | Unity 6.6 made `GetInstanceID()` an error | Added `WaterHeightQuery.NewOwnerId()` (a simple counter). `WaterBuoyancy` and `WaterSprayPump` now use their own owner id instead | Yes (the package is in `Packages/`) |
| Flooded Grounds: CS0104 `MinAttribute` is ambiguous | Unity now has its own `MinAttribute` | Added `using MinAttribute = UnityEngine.PostProcessing.MinAttribute;` to `PostProcessing/Editor/PropertyDrawers/MinDrawer.cs` | **No**: pack is gitignored |
| Flooded Grounds: CS0619 `EndNameEditAction` | Removed in Unity 6.6 | In `PostProcessing/Editor/PostProcessingFactory.cs`, the "create profile" menu now makes the asset directly with `GenerateUniqueAssetPath` and `ProjectWindowUtil.ShowCreatedAsset` | **No**: pack is gitignored |
| Flooded Grounds: lowercase `EventType` errors in CurveEditor | Old API names | Unity's API updater fixed these automatically on import | n/a |

> **Teammates:** the three gitignored fixes above must be repeated on each computer after
> importing the packs.

Other setup facts we found:
- **Input System only** is enabled (`activeInputHandler: 1`). Scripts read `Keyboard.current` and
  `Mouse.current`; the old `Input` class won't work.
- **Domain reload is off** in Enter Play Mode Options, so static fields keep their values between
  Play sessions. Our static systems reset themselves with
  `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`.

## 4. The map

Agreed on 2026-12-05 from the team's sketch. Full details are in [MAP_LAYOUT.md](MAP_LAYOUT.md).

```
 ISLAND 1 (main)        BRIDGE        ISLAND 2 (church islet)     ~1 km of open sky     ISLAND 3 (far)
 bunker, watchtower ============== church, graveyard, depot   . . . . . . . . . . . .  LIGHTHOUSE
 town, cave, camp      (sky gap)   under the bridge                                     + ruined city
 freight yard                                                                           (unreachable)
```

- **Island 1** is the main island (Acts I–III, V, VII).
- **Island 2** is a small church islet joined to Island 1 **only by the bridge** (Acts IV–VI).
  Its land area is **10% of Island 1's**.
- **Island 3** holds the **only lighthouse in the game** and a ruined city. It's about **1 km away
  at a 60° bearing from the watchtower**, and **can't be reached**: no bridge, ledge or grapple
  point leads there. The Morse conversation and the ending depend on that.

In the scene, Island 1 is the user-made terrain under the `Cube (1)` object (terrain data:
`Assets/New Terrain.asset`). Its terrain uses five layers: four from the Terrain Tools Sample Asset
Pack (**Grass_B**, the olive green on the hills, plus **Heather**, **Muddy** and **Tidal_Pools**)
and one from the Wizards Code *Hills, Mountains and Lakes* pack. It has no trees or grass painted
yet. Its pools use the `Water_mat_03` material from the IgniteCoders water pack.

## 5. Player controller and stamina

**Scripts:** `Scripts/Player/FirstPersonController.cs`, `PlayerStamina.cs`, `PlayerDebugHUD.cs`
**Add to a scene:** `Subject 22 → Add Player To Scene`

### Controls

| Key | Action |
|---|---|
| W A S D | Move |
| Mouse | Look |
| Left Shift | Sprint (uses stamina) |
| Space | Jump (costs stamina) |
| C | Crouch on/off (while prone: get up into a crouch) |
| Z | Lie down (prone) / get up. Crawl with WASD |
| E / hold E | Interact (see section 6) |
| Hold E at a rope anchor | With the grappling hook: hook on and rope down (or at the rope's foot: throw the hook up and climb). On the rope S goes down (Shift slides faster), W climbs (uses stamina), C or Space lets go |
| Esc | Unlock the mouse cursor |
| Left click | Lock the cursor again |

### Numbers (all editable in the Inspector)

| Setting | Value |
|---|---|
| Walk / sprint / crouch / crawl speed | 4 / 7 / 2 / 1 m/s |
| Jump height | 1.1 m |
| Gravity | −20 |
| Standing / crouching / prone height | 1.8 m / 1.0 m / 0.6 m (prone radius 0.28 m) |
| Sprint stamina drain | 8 per second (about 12 s of sprinting from full) |
| Jump stamina cost | 5 |
| Stamina regen | 20 per second, after 1 s without spending (full in 5 s) |
| Vault / ledge jump / fast swim | 3 / 2 / 8 per second |
| "Exhausted" below | 20 stamina (sprinting stops) |

### Behaviour
- Uses a **CharacterController**.
- **Crouch** checks for headroom before standing up, so you can't stand inside a low tunnel.
- **Prone** (B9): getting up checks headroom too: stand if it fits, else crouch, else stay down.
  No sprint, jump, ladders, ledges or vaults while prone; deep water stands you up to swim.
- **Testing keys (`PlayerDevTools`):** F1 help, F2-F12 teleports. **V** fly mode still bumps into
  walls and the ground (so it can't leave the cave) and flies in a prone-sized body, so it fits
  through the same gaps as crawling; landing gets up as far as there is room. **G** ghost fly goes
  through everything, for getting around while testing.
- **Fall recovery:** if the player falls more than **20 m in one drop** (off a cliff or the bridge), they
  return to the last stable ground. "Stable" is checked with four probe rays around the feet. The drop is
  measured from where it began (the last frame on the ground, or when a rope, ladder, swim or fly move ended),
  so roping or flying far below the last stable spot isn't a fall.
- Public API used by other systems: `InputEnabled`, `SprintAllowed`, `IsSprinting`,
  `IsCrouching`, `Teleport(position, yaw)`.
- **Climbing camera (`PlayerTraversal`):** while hanging on a ledge, and while climbing over the
  top, the camera is kept at least **0.25 m** from rock (`headClearance`). Where the rock leans
  out, the hang point moves up to 0.6 m from the wall (`maxHangPushOut`), and the climb over
  the top swings out and up past the rim before moving in (up to 1.2 m, `maxClimbOverPushOut`).
  This fixes B8, where the camera passed through the rock lip at the top of the climb walls.

### Stamina (`PlayerStamina`)
`Max`, `Current`, `Normalized`, `IsExhausted`, `TrySpend`, `Drain`, `Restore`, `SetMax`, and a
`Changed` event.

### Debug HUD (`PlayerDebugHUD`)
A temporary on-screen stamina bar and a centre dot. `ShowVitals` hides the bar but keeps the dot
(used in the Act I opening).

### What "Add Player To Scene" does
Creates a `Player` object (tagged Player) with a CharacterController and a `PlayerCamera` child
(MainCamera tag, field of view 70, far clip 3000 m so Island 3 is visible). It adds all player
components: stamina, controller, inventory (starting with the **Rusty Knife**), interactor,
prompt UI, pickup feed and debug HUD. It turns off other cameras. If a player already exists, it
adds any missing components and asks whether to move the player to the view.

## 6. Interaction system

**Scripts:** `Scripts/Interaction/`

- **`PlayerInteractor`** (on the player): looks for interactables in front of the camera
  (reach **2.5 m**). **Tap E** for normal interactions; **hold E** for ones with a hold time (a
  progress bar fills). Exposes `Current`, `HoldProgress`, `Inventory`, and the `FocusChanged` and
  `Interacted` events.
- **`IInteractable`**: the interface every interactable implements: `GetPrompt`, `CanInteract`,
  `HoldDuration`, `Interact`.
- **`InteractionPromptUI`**: shows "[E] Open door" or "[Hold E] Pry open crate" in the middle of
  the screen. Greyed out when it can't be used (for example "Needs Crowbar").
- **`Interactable`**: a general-purpose interactable you configure in the Inspector:
  - prompt text, hold time, one-shot
  - blocked state with a message (`SetBlocked`)
  - **item requirement** (needs/consumes items; see section 7)
  - **story**: subtitle lines to say and a story flag to set
  - a UnityEvent `onInteract`
- **`Openable`**: doors, gates and hatches:
  - **Swing** (hinge) or **Slide** (lift) motion
  - locked, with a message; can require an item to open
  - **one-way latch**: can only be opened from the front or the back
  - `Open`, `Close`, `Lock`, `Unlock`, and `onOpened` / `onClosed` events

**Test it:** `Subject 22 → Add Interaction Test Objects` places, in front of the scene view:

| Object | Shows |
|---|---|
| Test Door | Tap E to swing open/closed |
| Test Gate | One-way: opens only from the front side, lifts up |
| Test Crate | Hold E for 1.5 s; needs the Crowbar |
| Test Pickup: 5 Wood | Picking up items |
| Test Pickup: Can of Food | Eaten on the spot (restores stamina) |
| Test Pickup: Crowbar | Unique key item; then try the crate |

## 7. Inventory, items and pickups

**Scripts:** `Scripts/Items/`  **Item data:** `Assets/_Project/Data/Items/`

- **`ItemDefinition`** (ScriptableObject; create with `Create → Subject 22 → Item`): id, display
  name, **category** (Material, Food, Medical, KeyItem, Weapon, Ammo, Trinket), description, icon,
  stamina restore, health restore. Key items, weapons and trinkets are **unique** (max 1).
- **`Inventory`** (on the player): `Count`, `Has`, `HasAll`, `Add`, `Remove`, `TryConsume`, and
  the `Changed` and `Consumed` events. Eating food restores stamina.
- **`Pickup`**: put on any object to make it collectible. Set the items and amounts, a custom
  prompt, an optional hold time, "consume immediately" (eat on the spot), and what happens after
  (hide, destroy or keep).
- **`ItemRequirement`**: used by `Interactable` and `Openable`. Lists the items needed, whether
  they're used up, and gives messages like **"Needs 20 Wire (have 5)"**.
- **`PickupFeedUI`**: shows "+5 Wood (5)" on screen when you pick something up.

### The 29 items (from the GDD)

| Category | Items |
|---|---|
| Materials | Wood, Wire, Tape, Scrap Metal, Battery, Cardboard |
| Food & medical | Can of Food (stamina 40, health 25), Bandage (health 40) |
| Ammo | Arrow |
| Key items | Electric Torch, Wall Clock, Lighter, Firetorch, Backpack, Crowbar, Grappling Hook, Binoculars, Rescue Beacon, Spare Lens, Green Lamp, Gasoline Can |
| Weapons | Rusty Knife (starting weapon), Machete Knife, Rusty Sword, Makeshift Bow, Sword-Bow Hybrid |
| Trinkets | Stamina Trinket, Ironhide Trinket, Rad-Shield Trinket |

Health isn't implemented yet. The health values are stored in the items, ready for it.

## 8. Subtitles, hints and story flags

- **`ScreenUI`** (`Scripts/UI/`): creates itself the first time it's used. Static calls:
  - `ScreenUI.Say("line")` or `Say(lines)`: subtitles at the bottom, one after another
  - `ScreenUI.Hint("text")`: an objective/controls hint in a box at the top
  - `ScreenUI.FadeThrough(colour, ...)`: fade to a colour, run something at the peak, fade back
  - `ScreenUI.Flash(colour, ...)`: a quick full-screen flash
- **`StoryState`** (`Scripts/Story/`): global story flags: `Has`, `Set`, `Clear`, and a `FlagSet`
  event. Every flag that gets set is logged to the Console as `Story: <flag>`.
- **`StoryTrigger`**: an invisible trigger zone. When the player walks in it can say lines, show a
  hint and set a flag. It can require a flag first, or skip if a flag is already set.

## 9. Act I: the bunker opening

**Script:** `Scripts/Story/Act1Bunker.cs`  **Builder:** `Subject 22 → Build Act I Bunker`

The builder makes a grey-box bunker room (8 × 6 × 3 m) **14 m under the bunker hatch marker** on
Island 1, with:
a bed, a green lamp, a counter with a can of food, the **War Radio**, a ladder and shaft, the
inside hatch, the outside hatch ("Enter Bunker"), a surface exit facing the cliff, and a story
trigger at the cliff lookout.

### How the opening plays

1. Screen starts black. The player wakes on the **bed**, with vitals hidden, and the screen fades in.
2. A controls hint appears.
3. The player must **eat the food** (flag `act1_ate_food`) and **test the radio**
   (flag `act1_radio_tested`). The ladder stays blocked until both are done.
4. Climb the ladder and open the **hatch** (flag `act1_hatch_opened`). The first time, the screen
   flashes white, and the player arrives on the surface.
5. Walking to the **cliff edge** plays the GDD lines, then shows the hint
   **"Search the abandoned town for supplies."**

Flags used: `act1_started`, `act1_ate_food`, `act1_radio_tested`, `act1_hatch_opened`.

> The bunker hasn't been built into the saved scene yet. Run the menu item, then save.

## 10. Island 1 blockout

**Builder:** `Subject 22 → Build Island 1 Blockout` (script `Editor/Island1BlockoutGenerator.cs`)

It measures Island 1's terrain (finding the real land and ignoring the holes) and places
**25 labelled placeholder boxes** for every GDD location, snapped to the ground. Colours show what
each one is:

| Colour / kind | Meaning |
|---|---|
| Story | Story objects and puzzles |
| Landmark | Big landmarks |
| Building | Buildings |
| Area | Areas such as the graveyard or woods |
| Hazard | Dangerous areas (radiation) |
| Loot | Items to find |
| Camp | Campsites / fast travel |
| Enemy | Enemy spawns |

**Locations placed:** Bunker Hatch (Campsite 1), Watchtower (Campsite 4, Morse rail), Cliff Edge
Lookout, Town Courtyard, Act I Supply Box, Playground, Silent Building (clock), Workshop (spare
lens), Cave Bypass Exit, Middle Gate, Rock Shelter (Campsite 2), Bear Arena / Cave Exit, Bridge
Head, Boards Cache, Woods, Abandoned Camp, Generator (wire + Rusty Sword), Irradiated Hollow,
Cave Mouth, Freight Yard, Steel Box (gasoline), and the enemies: Mutated Dog, White Wolf, White
Bear boss, and Alpha Wolf + 3 Wolves.

Each placeholder is named `BO_<name>` and has a "Shape" and a floating "Label" (the label always
faces the camera, via `BlockoutLabel`). Materials are in `Assets/_Project/Blockout/Materials/`.

**`Subject 22 → Snap Selected To Ground`** drops selected objects onto the terrain.

## 11. Islands 2 and 3

**Builders:** `Subject 22 → Build Island 2 (Church Islet + Bridge)` and
`Subject 22 → Build Island 3 (Far Lighthouse)` (script `Editor/Islands23Builder.cs`).
Both can be re-run; they ask before replacing the old version.

### How the terrains are made (`Editor/IslandTerrainGen.cs`)

Both islands are generated terrains, built to look like Island 1:
- **Shape:** round, with an **uneven coastline**, ground that dips toward the cliff edge, and
  terrain holes outside the coast.
- **Hills:** **ridged noise**, so hills rise to sharp crests and peaks like Island 1's.
- **Level areas** ("flats") are carved for paths and buildings, so nothing is buried in a hill.
- **Ground paint copied from Island 1:** it measures how Island 1's five layers are mixed on
  flat, gentle, steep and very steep ground, and paints the same mix. **Grass_B (olive green)**
  goes on hills and slopes, and the sandy layers stay on flats, paths and the cliff rim.
- **Trees and grass copied from Island 1**, at Island 1's density, kept off paths and placeholders.
  Island 1 has none painted yet, so Islands 2 and 3 have none either. Paint some on Island 1 and
  rebuild, and they'll appear.
- A **rock underside** mesh hangs under each island, shaped to follow its coastline exactly.
- Fixed random seeds, so a rebuild gives the same island.

> **Fixed bug:** paint applied by script was sometimes not saved, so terrains reloaded as one
> plain layer. The generator now saves the terrain file first and stores its paint textures inside
> it.

### Island 2: the church islet

- **Size:** 10% of Island 1's land area (about 30 m radius).
- **Position:** the builder walks from the Bridge Head marker to **Island 1's real coast**, starts
  the bridge there (and moves the marker to match), then places Island 2 at least **30 m** out.
  It keeps moving it out until none of Island 1's land is near, so the islands **only connect by
  the bridge**.
- **The bridge:** 3 m wide wooden planks with handrails and supports, with a **5 m missing section**
  in the middle for **Act IV** (marked "Missing Deck (Act IV: 6 Wood + 2 Tape)"). The gap is too
  wide to jump.
- **Layout** (placed relative to the islet's centre and coast, each on levelled ground):
  - a cleared path rising from the bridge landing to the **Church Stairs** and the **Church** on a
    raised terrace
  - Stamina Trinket, Mutated Eagles ×2, Counterweight Puzzle
  - **Graveyard**, **Church Bunker Hatch (Campsite 3, fast travel)**, Solar Generator
  - **Church Lookout** on a hill facing Island 3
  - Rope Anchor and Service Steps at the cliff edge (Act VI)
- **Under the bridge (Act VI):** a **maintenance ledge** from under the deck, round the cliff face
  and down to the **Depot**, which is cut into the rock below the island (beacon, binoculars,
  supply crate). Also: the Depot Gate (needs the Crowbar), Rad-Shield Trinket, Grappling Hook and
  the Bridge Eagle.
- **Water:** 4 pools in pits between the hills, using Island 1's water material.

### Island 3: the far lighthouse

- **Position:** 1 km from the watchtower at a 60° bearing, about 15 m higher.
- **Terrain:** hilly (up to about 28 m), about 120 m radius, painted like Island 1.
  **No collisions**, because it's scenery only. Its trees are set to draw from Island 1.
- **The Signalman's Lighthouse** on a raised headland facing Island 1: white tower with red bands,
  gallery, glowing lamp room and roof, plus a point light (range 220 m).
- **`LighthouseLamp`** (`Scripts/World/`) controls the light: `SetOn(true/false)`, `IsOn`,
  `SignalPoint`. The Morse system and day/night cycle will drive it later.
- **Ruined city:** 16 leaning grey buildings on flat ground behind the lighthouse.
- The builder warns if Island 2 is in the same direction and might block the watchtower's view.

## 12. The Subject 22 menu (all editor tools)

| Menu item | What it does |
|---|---|
| Add Player To Scene | Adds or updates the player with all components |
| Build Island 1 Blockout | Places the 25 labelled Island 1 placeholders |
| Snap Selected To Ground | Drops the selected objects onto the terrain |
| Build Island 2 (Church Islet + Bridge) | Generates Island 2, the bridge, placeholders, ledge, depot, pools, trees and grass |
| Build Island 3 (Far Lighthouse) | Generates Island 3, the lighthouse, the ruins and trees |
| Build Act I Bunker | Builds the bunker room and the Act I opening |
| Add Interaction Test Objects | Places a test door, gate, crate and pickups |
| Generate Sky Lighting (fixes black shadows) | Generates only the sky (ambient) light and default reflections for the open scene, with baked and real-time GI off (`Assets/_Project/Lighting/SkyOnly.lighting`). Takes seconds. Saves the scene; commit the scene and its lighting folder (e.g. `Assets/Scenes/SampleScene/`). Run again after changing the skybox |
| Capture Menu Shots | Renders the full-HD location shots for the start menu and posters (`Art/Menu/Shots`) |
| Record Menu Videos | Plays the game and records the title zoom and drone clips to `Recordings/frames` |
| Start Menu On Play | Ticked: Play mode opens with the intro and the start menu, as the built game does. Untick for quick testing |

**After running any builder, save the scene (Ctrl+S)** before committing.

## 13. File map

```
Assets/_Project/
├── Scripts/
│   ├── Player/        FirstPersonController, PlayerStamina, PlayerDebugHUD
│   ├── Interaction/   IInteractable, PlayerInteractor, Interactable, Openable, InteractionPromptUI
│   ├── Items/         ItemDefinition, ItemAmount, Inventory, Pickup, ItemRequirement, PickupFeedUI
│   ├── Story/         StoryState, StoryTrigger, Act1Bunker
│   ├── UI/            ScreenUI
│   ├── World/         LighthouseLamp, GrappleRope (grappling-hook ropes)
│   └── Blockout/      BlockoutLabel
├── Editor/
│   ├── PlayerSetupMenu.cs          Add Player To Scene
│   ├── InteractionTestMenu.cs      Add Interaction Test Objects
│   ├── Island1BlockoutGenerator.cs Island 1 blockout, Snap To Ground, shared placeholder helpers
│   ├── Act1BunkerBuilder.cs        Build Act I Bunker
│   ├── Islands23Builder.cs         Build Island 2 / Build Island 3
│   ├── IslandTerrainGen.cs         Terrain generation and copying Island 1's look
│   └── IslandMeshUtil.cs           Rock underside meshes, materials, primitive helpers
├── Data/Items/                     29 item assets
├── Blockout/Materials/             Placeholder and bunker materials
└── Islands/                        Generated Island 2/3 terrains, rock meshes, materials
```

Namespaces: `Subject22.Player`, `Subject22.Interaction`, `Subject22.Items`, `Subject22.Story`,
`Subject22.UI`, `Subject22.World`, `Subject22.EditorTools`.

## 14. What's in the saved scene

> **Since PR #2:** `SampleScene.unity` holds the **generated world** (built by **Subject 22 > Build Steps**; see [GENERATED_WORLD.md](GENERATED_WORLD.md)) and the playable Player standing in the starting bunker.
> The scene described below (the blockout and Islands 2/3 from this branch) now includes the gg bridge, island dressing and playable Act I (F5 to save, F9 to resume at the bunker). Open **`Assets/Scenes/Team_Blockout.unity`**.
> The two layouts differ (church and lighthouse placement, bridge start; see [MAP_LAYOUT.md](MAP_LAYOUT.md)). The team still has to decide which one is canonical.

`Team_Blockout.unity` contains:
- **Island 1** (`Cube (1)` with its terrain and rock shapes) and the **Island1_Blockout** markers
- **Island2_Church**: terrain, rock underside, bridge, blockout, pools, ledge and depot
- **Island3_Lighthouse**: terrain, rock underside, lighthouse, ruins
- **Player** with its camera
- **Interaction Test Objects**
- The old second terrain (`Cube (2)`), **hidden**; it was replaced by the generated Island 2

Not in the scene yet: the **Act I bunker** (run `Build Act I Bunker`).

## 14b. Sound, day and night, sleep and the GDD story pass (8 Dec, `fix/cave-junction-swim`)

All built by step 6 (run **Subject 22 > Build Steps > 6**, then **Verify World**: 882 checks, 0 failures).

| What | How it works | Where |
|---|---|---|
| **Day and night** | `DayNightCycle` on `DirectionalLight_Sun`: a 24-minute day starting at 11:00. It turns the sun, adds moonlight at night, and fades the ambient light, reflections and fog colour. `SkipTo(hour)` jumps the clock (sleeping uses it). | `Scripts/World/DayNightCycle.cs` |
| **Ambience** | `AmbienceDirector` on the player plays 2D beds from the sound bank: day birds by day, night insects at night, wind outside (louder higher up the mountain), and a muffled bed underwater. Under a roof they fade out. 3D sources: lake waves, water at the radioactive ponds and the moat, the waterfall, bunker atmosphere. | `Scripts/Audio/AmbienceDirector.cs`, `Editor/AudioBuilder.cs` |
| **Other sounds** | The metal door sound on both bunker hatches (`HatchSound`), now and then a short creak on the wooden floors of the abandoned houses, heavy breathing on low stamina (`PlayerSounds`). Animal voices stop when they die. New bank keys: `Amb.*`, `World.MetalDoor`, `Radio.Static`, `Radio.Morse`, `Music.Drum`. | `Assets/Audio/Sounds` (see `SOURCES.txt`) |
| **Sleep** | `SleepSpot` on both bunker beds and the rock shelter bedroll: hold E, the screen fades, the clock jumps to 07:00 (or 19:00), stamina refills, and `act{N}_slept` is set. | `Scripts/Story/SleepSpot.cs` |
| **Pause menu** | Esc pauses the game and every world sound (hover ticks, click sounds): Resume, **Developer mode** (turns the act gates off, wakes every creature, skips loot locks and item needs, and moves the story to the act of the place you walk into), Quit. | `Scripts/UI/PauseMenu.cs` |
| **Parry and dodge feel** | A perfect parry or dodge slows time to 30% for 0.7 s with a dark vignette and a PARRY/DODGE label. Bosses step back after a hit (every 2.5 s at most) to give you room. | `Scripts/UI/DefenseSlowMo.cs`, `Creature.cs` |
| **Bear ambush** | The bear is hidden and silent until you walk down the path past the rock shelter in Act III; then it leaps from the rocks with a roar and a drum hit. | `Scripts/Combat/BearAmbush.cs` |
| **Story (GDD)** | The team's objective chain (`Progress/ObjectiveTable`, drawn top left by `Progress/Objectives`) now follows the GDD for Acts I–III: sleep after the radio and after the antenna, the sword in **the camp bag** (locked until the white wolf is dead), the firetorch and lighter at the cave entrance. My earlier `StoryFlow` was folded into it and removed. | `Scripts/Progress/ObjectiveTable.cs` |
| **Loot (GDD)** | No bandages or arrows as loot (they're crafted). Organizer crates and the port steel box need the Tier 2 crowbar (`Pickup.requiresFlag`, `crowbar_tier2`, set at level 7). 12 food cans in the town and housing buildings. The firetorch and the lighter are at the cave entrance; an electric torch is on the bunker's small table. | `PlayableBuilder` |
| **Inventory wheel** | 12 fixed slots, empty until found, highlighted when equipped. | `Scripts/UI/InventoryWheel.cs` |
| **Bunker** | The war radio stands on a real table; furniture has colliders. | `Editor/BunkerDressing.cs` |
| **Hand-placed objects** | **Subject 22 > Keep Selected As Hand-Placed** moves the selection under `Hand_Placed`, which no builder touches. The camp builder skips any `Tent_N` kept there. | `Editor/HandPlaced.cs` |
| **Camera** | The eye is a little higher (95% of the standing height, was 90%). | `FirstPersonController` |

## 14c. The game is called 2042: intro, start menu, options and saving (9 Dec, `feature/start-menu`)

| What | How it works | Where |
|---|---|---|
| **Opening** | Pressing Play (and the built game) runs: the intro cutscene (`Resources/Menu/Video/cutscene_intro.mp4`, from `cutscene/CUTSCENE1.mp4`), then the 2042 title animation (`title_intro.mp4`: zoom to the island, the gold blast rays draw out and turn clockwise, 2042 fades in, the tagline; a drum hit as the name lands), then the start menu. **Hold Space** to skip a video. The world waits, frozen, behind it all. Nothing is placed in the scene: `StartMenu` adds itself (and `SaveGame`) to the player when the scene loads. | `Scripts/UI/StartMenu.cs` |
| **Start menu** | Left panel with the logo and its turning rays; CONTINUE (greyed out with no save; shows the act, the objective and when it was saved), NEW GAME (asks first if there is a save), OPTIONS, QUIT TO DESKTOP. Mouse or W/S + Enter. Behind it a slow slideshow (a push-in and crossfade every 7 s) of the location shots and posters. Hover and click play the mouse-click sound (`UI_Click.mp3`, bank keys `UI.Hover` / `UI.Click`, also used by the pause menu). | `StartMenu.cs`, `Resources/Menu/` |
| **Options** | **Controls**: all 16 keyboard actions can be rebound (click one, press a key; a key in use swaps; Reset to defaults). The player scripts read keys through `GameSettings` now, and prompts show the bound key. **Audio & mouse**: Master, Music and ambience, Effects, mouse sensitivity. Saved in PlayerPrefs; shared by the start and pause menus. | `Scripts/Settings/GameSettings.cs`, `SoundMixer.cs`, `Scripts/UI/OptionsPanel.cs` |
| **Saving** | One save file (`save_2042.json` in `Application.persistentDataPath`; in a build `%USERPROFILE%/AppData/LocalLow/<company>/<product>/`): story flags (so objectives, acts, kills and tutorial cards seen), the bag, which pickups are gone, level, health, XP, the last safe position (on the ground, not swimming, climbing or in the boat), the time of day. **Autosaves** 3 s after each new story flag, every 3 minutes, and on quitting (a turning ring and SAVING bottom right). Continue loads it; animals killed in the save stay dead. | `Scripts/Story/SaveGame.cs` |
| **Pause menu** | Resume, **Options**, **Save and quit to main menu**, Developer mode, **Quit to desktop** (saves first). A New Game after playing reloads the scene and runs every static reset first, as entering Play mode does. | `Scripts/UI/PauseMenu.cs` |
| **Menu art** | **Subject 22 > Capture Menu Shots** renders the location shots (`Art/Menu/Shots`, full HD; two framings are copied from the Scene view). `python Tools/make_posters.py` grades them into `Resources/Menu/Backgrounds` and lays out the posters in `Resources/Menu/Posters` (taglines in the script). **Subject 22 > Record Menu Videos** records drone clips and the title zoom in Play mode (`Recordings/`, not committed); `python Tools/make_videos.py title` builds the title animation. The logo (`Resources/Menu/Logo/logo_2042.png`) is a stand-in cut from `references/2042.png` (Canva's Avallon Caps); replace it with a large transparent export from Canva and run both scripts again. | `Editor/MenuShots.cs`, `Editor/MenuVideos.cs`, `Tools/` |
| **Waterfall splash** | A big spray cloud and heavy droplets at the foot of the fall (`Splash_Cloud`, `Splash_Burst`), added by step 4 and refreshed by step 6. | `Editor/WaterfallFx.cs` |

| **Developer mode** | Off at every start: a player plays normally, with no help sheet, no F-key teleports, no fly. **Pause menu > Developer mode: ON** shows a toggle per tool: Free roam (act gates off, all animals awake), Fly (V, G ghost), One-hit kills, Quick travel (F2-F12, Shift for more), Developer keys (F1 help, O gates, K cave flood, J complete the objective). | `Scripts/Settings/DevMode.cs`, `PlayerDevTools`, `PauseMenu` |
| **The dead and the generators** | Step 6 (`BodiesBuilder`, also **Subject 22 > Build Steps > Bodies and generators**) lays the GDD's dead on the ground in a slack pose (humanoid muscle pose, no Animator): the young woman in the church bunker beside her batteries and crowbar (Aria), the camp survivor in the cave mouth by the lighter (the man), a skeleton at the camp and the bear's victim on the shore by the bow. The generator model sits rusty and silent at the camp and beside the church solar panel, where it hums (`World.Generator`, `FlagLoop`) once started. Models in `Assets/Characters/{Aria,Survivor,Skeleton}` and `Assets/Environment/Generator` (textures cut to 1-2K). | `Editor/BodiesBuilder.cs` |

| **Act VII: the beacon (new ending)** | No water lens or glass box any more. On the lighthouse isle: pry the padlock off the fence gate (crowbar), grapple up, look through the binoculars at the far island's blinking light, try the dead lamp and smash it (glass sound), sleep. Then 11 log piles and 6 scrap piles across the isle unlock (lighthouse, port, houses): bring 60 wood and 50 scrap to build the fire pit on the gallery, light it with 20 wood and the lighter. No answer; it burns out. Sleep till midnight, 20 more wood, light it again: the far lighthouse answers, a rescue helicopter rises out of the clouds to the gallery (far and near rotor sounds), then the end card ("To be continued") and the start menu. | `Story/LighthouseEnding.cs`, `Editor/LighthouseBuilder.cs`, `World/Helicopter.cs`, `ObjectiveTable` (Act VII "The Beacon") |
| **Lighthouse gallery fix** | Step 4 had put the gallery markers (binoculars, bedroll, battery crate, signal fire spot, rope anchor) on the lamp room's dome roof; step 6 now moves them onto the real deck ring (79.6 m), so the rope, the camp, the toolbox and fast travel follow. | `LighthouseBuilder.Gallery` |
| **Prop models** | Food cans (7 labels), binoculars, the grappling hook (hook head + rope coil), the old firetorch, the two loot bags (military backpack), the 10-battery box, wire fence panels round the lighthouse with a padlocked gate, scrap and firewood piles, sleeping bags at the rock shelter and the lighthouse camp, rats on the clock building's upper floor (they squeak and bolt; the teammate's `RatScare` sound stays), paddles in the boat. Models' own lights and cameras are never kept (the log model brought a 100000-lux sun; the verifier now fails on any light over 1000). | `Editor/PropsBuilder.cs`, `World/Rat.cs`, `Assets/Environment/Props/` |

| **The Act I clock** | It lay on the clock building's roof (28 m); it now lies on the upper floor (18 m), as does the knife's supply box, and the rat trigger is back on the ground floor (`LandmarksBuilder.FitClockBuilding`, also run by step 6). The first time the player sees it, a short cutscene turns the view to it ("A clock? Still running, after ten years?"), then a hint asks to pick it up and take the batteries (`ClockBeat`, flag `act1_clock_seen`). | `Story/ClockBeat.cs` |
| **Hand edits kept** | The camp tents are under `Hand_Placed` with their hand-set rotations; step 1 keeps island 1's hand-sculpted heights (menu toggle, on by default). | `HandPlaced`, `Island01Builder` |

**Testing in the editor:** untick **Subject 22 > Start Menu On Play** to drop straight into the world. Delete the save file to test a first start. The videos only play while the Unity window has focus (the built game always has it).

## 15. Known limitations

- **Placeholders only:** all locations are labelled boxes. The real models still need to be made
  or chosen.
- **IMGUI interface:** the HUD, prompts, subtitles and pickup feed use Unity's old `OnGUI`. They
  work but should be replaced with a proper UI.
- **No health yet**: items store health values, but nothing uses them.
- **Pools have no swimming or collision**; the player can walk into them.
- **Grass and trees copy Island 1**, so if Island 1's trees or grass change, rebuild Islands 2 and 3.
- **Three pack fixes aren't in git** (see section 3), so each teammate must apply them.
- `ReadmeEditor.cs`, `Readme.cs` and ProBuilder's `Settings.json` keep showing as changed. That's
  only line endings, and they are deliberately not committed.

## 16. Next steps

Suggested order, following the GDD:

1. Build the **Act I bunker** into the scene and play the opening end to end.
2. **Health system** (damage, healing with food and bandages, death and respawn).
3. **Act I town:** the dog fight, the metal supply box, and the clock batteries.
4. **Combat:** the Rusty Knife first, then the other weapons.
5. **Day/night cycle**, with the lighthouse lamp on only at night.
6. **Morse signalling** between the watchtower and the lighthouse.
7. **Crafting** (for example the bridge boards in Act IV).
8. Replace placeholders with real models, and IMGUI with a proper UI.
9. Open a **pull request** from `feature/player-and-blockout` to `main`, following
   [AGENTS.md](../AGENTS.md).
