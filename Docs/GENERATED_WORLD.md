# Subject 22: the generated world, controls and pitfalls

How the world in `SampleScene` is built and tested, the play-test controls, and the pitfalls we hit. (This file used to be `AGENT.md`; the team rules are in [../AGENTS.md](../AGENTS.md).)
**What to do next is in [../TODO.md](../TODO.md); known bugs are in [BUGS.md](BUGS.md).** Terrain texture painting is done by Dineth; don't repaint the splatmap.
The design is in the two PDFs in the repo root:
- `Master Game Design Document (Subject 22).md (4).pdf`: story, acts, mechanics
- `Environment, Terrain & Unity-MCP Specification.md.pdf`: world and zones

The layout coordinates in the PDFs are a guide, not a contract. [WORLD_LAYOUT.md](WORLD_LAYOUT.md) has the actual layout.

- Unity 6000.6.11f1, URP, 1 unit = 1 m.
- The scene is `Assets/Scenes/SampleScene.unity`.
- The asset packs to import are listed in `REQUIREMENTS.txt`.

## 0. How to play it now

Open `Assets/Scenes/SampleScene.unity` and press **Play**. You start by the bed in the bunker. Press **F1** in game for the controls and teleports.

| Key | Action |
|---|---|
| WASD, mouse | Move, look. **Esc** frees the mouse; click to look again. |
| Shift / Space / C | Sprint / jump / crouch (sprint and jump use stamina) |
| E (or hold E) | Use, open, pick up, search. Loot shows E in a ring with "Loot": ordinary loot (crates, food, trinkets, bodies) is a tap, story loot a 1.5 s hold (the ring fills) |
| E at a camp's toolbox | Crafting: W/S choose, Enter craft, E/Esc close. Arrows (2 Wood + 1 Scrap = 5, needs a bow), Bandage (2 Tape), Sword-Bow Hybrid (Rusty Sword + Makeshift Bow + 4 Tape + 2 Scrap, level 7) |
| W + Space | A forward leap (about 4 m) for gaps and stepping stones. |
| W + Space at an obstacle | Vault over low, thin things (up to 1.35 m); climb onto anything up to 2.1 m. Terrain is never mantled, so routes stay honest. |
| Space at a stone ledge | Grab a `ClimbLedge_*`. While hanging: Space climbs up, A/D + Space jumps sideways, S + Space drops down, A/D shimmies, C lets go. Space on the top ledge climbs over the rim. |
| W into a ladder | Climb with W/S, Space jumps off. Both bunker shafts have one; open the hatch with E first. |
| Deep water | You swim (Shift faster). After 30 s you tire and are put back on the last solid ground. Space climbs onto a bank or dock up to 1.9 m above the water. |
| Hold E at a rope anchor | Needs the grappling hook (on the y 65 descent platform). Hooks on and ropes down; at a rope's foot, throws the hook up and climbs. On the rope: S down (Shift slides), W up (uses stamina), C or Space lets go. |
| F2–F12 | Play-test teleports: bunker, cliff edge, town, camp, cave, dock, boat landing, climb wall, inside the church bunker, the church door, housing |
| Shift + F2–F5 | Island 2 port; waterfall descent: eagle platform (y 95), grappling hook platform (y 65); island 2: the lighthouse rope |
| Shift + F6–F10 | Cave chamber B (Act V shortcut); fights (press O first to wake the animals): the eagle on the descent ledge, then 12 m from the bear boss, the wolf pack and the housing dogs |
| O | Turns every act gate off / on (they keep you out of the cave before Act III, mountain road A before Act IV and the bridge before Act VII), and lets you take the Act IV boat early. Teleports still go anywhere |
| M | World map: the places you've found, found camps, you and the objective. Wheel zooms, drag pans. Click a green camp, then click it again (or Enter) to fast travel. Fast travel opens at the church bunker (or with O) |
| F | Switch your light: electric torch, lantern, firetorch (needs the lighter), off |
| LMB / Shift + LMB | Light attack / heavy attack (staggers). Uses your best blade: rusty knife 20/35, machete 30/45, rusty sword 40/60 (GDD) |
| Q | Parry: deflects YELLOW attacks and staggers the animal (more damage while it reels). Red attacks go through |
| Left Ctrl | Dodge: a quick step (WASD direction, else back); nothing hits you during it |
| Hold RMB, then LMB | Bow (needs the makeshift bow from the mountain boat landing, and arrows): RMB draws and zooms, LMB shoots. A full draw does 100, 200 to the head (GDD). Walk over a stuck arrow to pick it up; arrows in an animal come back when it's dead. An arrow knocks an eagle to the ground |
| Space (when down) | Get up after collapsing: you wake at the last camp you found (else the bunk), with your inventory |
| R / H | Eat a ration / use a bandage (eating moved off F, which is the light) |
| C / Space in deep water | Dive / rise. Under water W swims where you look; 25 s of breath |
| K | Floods the cave shortcut now (Act V) |
| J | Completes the current objective (gives its XP; the last one of an act ends the act, which opens the next act's gates) |
| V | Fly mode (Space up, C down, Shift fast) |

Movement uses the team's `FirstPersonController`, `PlayerInteractor`, `Inventory` and `Pickup` under `Assets/_Project`, copied in from main. On top of them:
- `PlayerTraversal`: vault, mantle, ledges, ladders and swimming. It pauses the controller through the new `MovementSuspended` flag.
- `PlayerDevTools`: F1 help, teleports, fly mode, and L for the Tier 2 crowbar (opens the organizer loot boxes without reaching level 7). Remove it from release builds.
- `Ladder` and `WaterVolume`: small world components the build places.

Not done yet: saving every act (S6; until then dying wakes you at the last camp found). The Act IV boat is at the dock (hold E; before Act IV press O first); F9 still teleports to the mountain.

---

## 1. How the world is made

**The world is generated by editor code. Don't hand-edit `World_Root`.**
All of it is built by scripts in `Assets/World/Editor`. Every position lives in `WorldLayout.cs`.
To change something, change the code or the numbers, then rebuild.

Menu **Subject 22 > Build Steps** runs the steps one at a time. On a slow PC, run them in order:

| Step | What it builds | Main file |
|---|---|---|
| 0 | Saves Flooded Grounds' demo buildings as prefabs. Runs once, and step 4 runs it automatically if needed. | `PrefabDressing.cs` |
| 1 | Island 1: terrain, moat and lakes, rock underside, zone markers, lighting, sky, clouds and distant peaks. Wipes `World_Root`. | `Island01Builder.cs`, `SkyBuilder.cs` |
| 2 | Starting bunker and the two-route cave | `BunkerBuilder.cs`, `CaveBuilder.cs` |
| 3 | Island 2 (lighthouse and port), island 3 (backdrop) and the bridge | `OuterIslandsBuilder.cs` |
| 4 | Landmarks and asset-pack dressing: town, camp, church, bunker 3, waterfall (with its splash, foam, spray, mist and sound), mountain routes, climb ledges, housing | `LandmarksBuilder.cs`, `WaterfallFx.cs` |
| 5 | The 4 organizer must-use props: bridge, crates, cable, radio | `MustUsePropsPlacer.cs` |
| 6 | Life: furniture, street props, rubble and the abandoned look, creatures and FX, the bow; island 2's trees, fences, grass and flowers (copied from island 1's painting) | `PopulateBuilder.cs`, `AbandonedDressing.cs`, `CreatureLook.cs`, `Island2Vegetation.cs` |
| 7 | Sky only: rebuilds the clouds, skybox and peaks | `SkyBuilder.cs` |
| 8 | Makes it playable: the Player in the starting bunker, ladders, opening hatches, swimmable water, pickups, searchable crates, the radio and story interactions, grappling-hook ropes, act gates (`ActGates`, one-way: they keep the player out but never trap anyone already past them), the lighthouse gate (crowbar) and barricade, the Act VII items and the lighthouse beacon (`Act7Builder`), teleports. Step 6 runs it too. | `PlayableBuilder.cs` |

**Subject 22 > Build Main Island World (all steps)** runs everything, which takes about 25 s.

**Subject 22 > Verify World** runs about 460 checks and names the step to re-run for any failure. It covers:
- **Ground and walkability:** solid ground; a flood fill proves the mountain can only be reached by boat, and that each stage needs its road or climb.
- **Cave:** floor and head room at every tunnel node; both mouths open.
- **Bunkers and bridge:** bunker hatches cut through; the bridge reaches both islands at a walkable slope.
- **Buildings:** buildings grounded, not overlapping, off the street; the church not sunk.
- **Waterfall and climbing:** the waterfall outside the cliff; climb ledges one jump apart and anchored to rock.
- **Creatures:** grounded, using their mutated textures, with FX attached.
- **Rendering:** nothing renders pink; no stray directional lights.

Treat a red verify as a broken build.

Pitfalls learned the hard way:
- **The Unity editor doesn't auto-import edited `.cs` files while it's in the background.** Refresh the asset database before running new code, or old code runs.
- **Don't refresh with ForceUpdate between step 1 and saving.** Step 1 now calls `AssetDatabase.SaveAssets()`; without that, the terrain reverted to flat.
- **Downloaded FBX files can carry their own lights.** The alligator had two 100,000-lux suns. `PopulateBuilder` turns off light and camera import for all creature models.
- **The editor crashed with "D3D12 device removed" during heavy builds.** The project now runs on DirectX 11.
- **Asset-store materials are built-in pipeline.** `PackMaterialUpgrader` converts them to URP Lit on every build, because the pack folders are git-ignored.

---

## 2. What exists now (December 2026)

### Island 1 (600 × 600 m)
- **Terrain:**
  - Rounded, broken outline with no straight edges or rectangles.
  - Rolling hills, and ridged mountain ranges along the rim with passes between them.
  - A gentle smoothing pass.
  - A floating-rock underside hanging into the cloud sea.
- **Mountain (summit plateau at y 120):** a sheer massif standing in a **moat that joins the Great Lake**. You can only reach it by boat; swimming is the designers' call.
  - **West (front) face:** stepped benches. Road A runs from the boat landing to bench 1. Climb wall 1 goes to bench 2, road B to bench 3, climb wall 2 to bench 4, and rock-cut steps (road C) reach the summit.
  - **Climb walls:** each has `ClimbZone` triggers and **ClimbLedge_xx** hand-holds, about 1.9 m apart and zig-zagging (Assassin's Creed style).
  - **East face:** the waterfall cliff, with full-height climb walls and ledges either side of the falls.
- **Summit:**
  - The church (Flooded Grounds), with its door facing the climb, and a graveyard.
  - Church bunker (campsite 3), with the solar generator and the must-use cable.
  - The ledge pond and a stream to the lip.
  - **Waterfall:** a scrolling water ribbon that follows the cliff down to the lower lake, with mist.
- **Cave:** shared entrance → chamber A → the main route (Act III) or the shortcut (Act V; it floods, with a rubble blocker) → chamber B → exit. All story markers are placed.
- **Town and housing:** Flooded Grounds buildings, with:
  - furnished interiors and some furniture knocked over
  - wrecked cars (the old rubble heaps with a plank and cobbles were removed after the 8 Dec playtest; step 6 deletes them)
  - dead trees, weeds, drifting leaves and indoor dust
  - Low Poly Street props, some knocked over
- **Roads:** a dirt-path layer (`WorldLayout.Paths`) links bunker → cliff edge → town → camp → pond/cave, cave exit → shelter → dock, town → housing, and housing → around the moat → bridge.

### Islands 2 and 3
- **Island 2:** the user's raised "lifted earth" cone, a lighthouse with fence and gate, the port and port office, and the alpha wolf pack. Trees, bushes, wooden fences, grass and flowers copied from island 1's hand painting (step 6, `Island2Vegetation`); repaint island 1, then re-run step 6 to follow it. To paint island 2 by hand, use **Subject 22 > Island 2 > Clear Trees, Fences, Grass And Flowers** first; step 6 then leaves it alone. Painting either island is saved to disk automatically a few seconds after each stroke (`TerrainPaintKeeper`); painting island 2 marks it hand-painted by itself. Steps 1 and 3 keep the hand painting when they rebuild a terrain.
- **Act VII on the lighthouse gallery** (`Story/LighthouseBeacon`, step 8): look at the lamp stand by the rail and hold E to smash the cracked glass, fit the spare lens, light the signal fire (20 wood + the gasoline can; each lighting uses half the can), then signal with the cardboard (S-O-S). The gasoline is in the steel box at the port (needs the Tier 2 crowbar, level 7), the cardboard is on the gallery, the spare lens beside the glass case in the big forgotten house on island 1.
- **Bridge:** the organizer's bridge model, two segments with a floating rock support. Island 2 was moved closer so the bridge stays at its native scale.
- **Island 3:** scenery only, about 800 m past island 2 (step 3, `OuterIslandsBuilder.BuildIsland3`). A floating rock with a grass terrain top like islands 1 and 2 (island 1's layers and trees, dirt round the buildings, no collider), a ruined town of up to 30 Flooded Grounds buildings at their real size, kept apart, and four broken high-rise stumps, the signalman's lighthouse (`LightHouse_A`, 32 m) and a cloud band under it that darkens at night (`NightDimmer`). No colliders: it can't be reached. Its beacon (`BeaconBlink`) is switched on by the binoculars beat (`LighthouseEnding`); it is a small dim glint by day and a bright light with a big halo at night, with a beam (and its spot light) turned on the island 2 lighthouse gallery. The lighthouse stands where Dineth's grey-box one did (`WorldLayout.Island3Lighthouse`). Island 3 holds hand edits: **Subject 22 > Island 3 > Lock (Keep Hand Edits)** makes step 3 leave it as it is (a `Island3_HandEdited` marker under `Hand_Placed`); **Rebuild (Replaces Hand Edits)** unlocks and builds it fresh. The verifier checks the view from the gallery binoculars is clear, inside the camera's draw distance and not lost in fog.

### Creatures
When you hit them they flinch away from the blow (smaller for the bosses); heavy hits and headshots stagger. When they hit you the view is knocked away from the blow and a red mark points where it came from; below 30% health a heartbeat plays and the screen's edge pulses red (F5).

Small animals (A7, step 8, under `World_Ambient`, stand-ins built in code by `World/Critters`): bird flocks (`BirdFlock`) wheel over the woods, town, lake, housing, summit and port and scatter when you come near; fish schools (`FishSchool`) swim in the Great Lake and the lower lake and dart away from you; rats (`RatScare`) burst out squeaking the first time you walk into the clock building's ground floor (once per save, flag `act1_rats_scattered`).

They fight (`Combat/Creature.cs`, set up by step 8 from `PlayableBuilder.CreatureTable`): idle near home, notice you (growl), chase, and attack with a yellow (parry or dodge) or red (dodge only) glow through each wind-up, plus a PARRY / DODGE cue on screen. Each gives off the GDD's radiation aura (1 HP/s near, 3 HP/s in melee). They give up and go home, healed, if you lead them too far or die. Dead, hold E to search them. Each sleeps until its act; press O to wake them all for testing. Dying wakes you at the last campsite you found. They move by steering over the ground (no navigation mesh) and only bob, lean and lunge: leg animation is A3. All share the mutated look from `CreatureLook.cs`: a desaturated texture, blood painted around the mouth from the mesh, a low pink fog, glowing motes and a faint pink light.

Their legs move in code (`Combat/LegMotion`, A3): a walk when slow, a trot when running, the paw lifting as it swings forward; front legs brace in a wind-up, the bear rears a paw for its paw strike, and dead animals' legs fold. The bear turns its leg bones; the wolves and dogs are single meshes, so their `.meta` files have Read/Write on and their leg vertices are bent round a hip and a knee.

| Creature | Where | Act | Health | Attacks (yellow = parry or dodge, red = dodge only) |
|---|---|---|---|---|
| Bear boss | On the path below the cave exit, past the rock shelter (step 8 moves it down from its marker on the rock, where it couldn't reach you; it wears a "lab collar") | III | 1000 | paw strike ×2 (yellow), charge (red), bite (red) |
| White wolf | Camp | II | 200 | bite (red), lunge (yellow) |
| Alpha wolf and 3 wolves | Island 2 port | VII | 1000 / 200 | bite (red), lunge (yellow) |
| Mutated dog | Town | I | 120 | bite (red) |
| 2 mutated dogs | Housing area | VII | 120 | bite (red) |
| Crocodile | Lurking at the boat-break point on the lake | IV | — | lunge bite at a swimmer (red: swim away during the wind-up) |
| 4 eagles (`Combat/Eagle.cs`) | Halfway up mountain road B (Act IV climb), over the waterfall descent ledge (y 95) and the bridge (Act VI), and the housing area (Act VII) | IV, VI, VII | 100 | circle overhead, scream (a warning heard anywhere), then dive at the player's face, strike and fly off; they give up while you're underground. The dive is red (dodge) until the last split second, when it flashes yellow: a parry then is the GDD parry-strike (50 damage) and knocks it to the ground, where blades reach it. A swoop does 20 plus 20 bleeding. The model is static; step 8 bends its wings in code to flap |

### XP, levels and objectives
- **XP** (`Progress/Experience.cs`, amounts in its tables): objective 40, act complete 150, area found 50, campsite 75, kill = half the animal's health, items 5 (materials, food) up to 75 (trinkets). The XP bar is under the stamina bar; gains pop up on the right.
- **Levels 1-7** follow the GDD 3.3 curve (100 to 250 max health and stamina, `Survivor.MaxFor`). XP can level you early, and the GDD's story moments always bring at least their level: the dog (2), end of Act I (3), end of Act II (4), the bear (5), the church bunker (6), the bridge eagle (7). A level-up refills health and stamina. Level 7 upgrades the crowbar to Tier 2 (`crowbar_tier2`: organizer crates and the port steel box).
- **Objectives** (`Progress/ObjectiveTable.cs`, a first version until the story script S1): the current act and objective at the top right, and a gold marker. An objective with a search area points at the middle of a circle (also on the map) and snaps onto the target once you see it within 15 m. The last objective of an act sets `act{N}_complete`. The bridge eagle has no model yet, so reaching its spot completes that one.

### Props and pickups
- All 4 organizer props are placed: bridge, 15 crates, cable and radio.
- The makeshift bow lies at the mountain's boat landing.

### Sky
- A procedural skybox with no brown band below the horizon, and light haze.
- **Cloud sea:** a scrolling cloud floor with billowing banks.
- Drifting cumulus clouds, and 16 snow-capped peaks rising out of the clouds 2–4.5 km away.

---

## 3. Future implementation plan

Moved to **[../TODO.md](../TODO.md)**, with priorities for the deadline.

---

## 4. Third-party assets

- **Asset Store packs** are **not** committed; links are in `REQUIREMENTS.txt`. Required: Flooded Grounds, Low Poly Street Pack, Medieval Tent Small, Terrain Tools Sample Asset Pack, Hills/Mountains/Lakes, the grass packs and Simple Water Shader URP.
- **Downloaded models** (bear, mutated dog, wolf, alligator, recurve bow) **are** committed under `Assets/Characters` and `Assets/Weapons`. They need credits; fill in the source links in `REQUIREMENTS.txt` section 4.
- **Organizer props:** `Assets/MustUse` (bridge, crate, power cable, military radio).
- **Generated by our code** (no licence concerns): the cloud and FX textures, the alligator hide, the distant peaks, rubble meshes and the waterfall ribbon.
- **Skipped on purpose:** "Knight Artorias and Great Grey Wolf Sif". That's FromSoftware's IP and must not ship.
