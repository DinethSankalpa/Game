# Subject 22: bugs found and work still to do

This is the hand-off list for the team, from play-testing on 6 December 2026. Pick an item, put your name next to it, and work on a `feature/<name>` branch.

Read `AGENT.md` first. It explains how the world is generated (menu **Subject 22 > Build Steps**) and how to play-test (**F1** in game).

> **Terrain texture painting is done by Dineth.** Don't repaint the terrain splatmap. Rebuilding step 1 regenerates the base splatmap, so check with Dineth before re-running step 1 once painting has started.

Rules that apply to every item below:
- World objects are created by code in `Assets/World/Editor`. Fix the builder, then rebuild the step. Hand edits to `World_Root` are lost on the next rebuild.
- After a rebuild, run **Subject 22 > Verify World**. It must stay at 0 failures. If you fix a bug, add a check that catches it.

---

## 1. Bugs found so far

Each bug lists what's wrong, the known or likely cause, and where to fix it. The **Cause** column says how sure we are.

### Props and pickups

| # | Bug | Cause | Where to fix |
|---|---|---|---|
| B1 | **The organizer loot boxes ("free loot boxes") are invisible.** You can search them with E, but nothing shows. | **Confirmed.** `Crate.fbx` imports at file scale 0.01, so the crate is 2 cm across, even after `MustUsePropsPlacer` scales it ×3. The grey stand-in box renderer is turned off, so nothing is visible. | `MustUsePropsPlacer.PlaceCrates`: scale from the measured bounds to about 0.9 × 0.6 × 0.6 m, or set the importer's `useFileScale = false`. Add a verifier check that each crate is at least 0.4 m. |
| B2 | **The military radio in the bunker is invisible** (about 5 cm). | **Confirmed.** Same import-scale problem in `SM_Radio.fbx`; the ×1.6 scale assumes metres. The headphones and battery models aren't placed at all. | `MustUsePropsPlacer.PlaceRadio`: size from bounds to about 0.45 m wide. Also place `SM_Headphones` and `SM_RadioBattery` on the table. |
| B3 | **Torch not placed.** | Nothing places a torch. The item assets exist (`Firetorch`, `ElectricTorch`, `GreenLamp`) but have no model and no pickup in the world. `Pickup_Lantern` at the dock has no pickup either. | `PlayableBuilder.StoryLoot`. Needs a torch or lantern model (see section 3). |
| B4 | **Power cable:** a coiled prop sits at the solar generator, but you can't take it with you. | It's a single static mesh, with no item or carry logic. See section 4. | New "carry cable" feature, D9 below. |
| B5 | **No electrical box inside the summit (church) bunker.** | The bunker builder never placed one; the cable has nothing to plug into inside. | `LandmarksBuilder` church-bunker section: add a junction box on the corridor wall, and an `Interact_` point for the cable. |

### Player and movement

| # | Bug | Cause | Where to fix |
|---|---|---|---|
| B6 | ~~**Stamina drains too fast.**~~ **Fixed (Maneesha, `feature/stamina-tuning`).** | Sprint drained 20/s and a jump cost 10, while regen was 15/s after a 1 s delay. Climbing ledges cost 4 each. | Now: sprint 8/s, jump 5, regen 20/s, vault 3, ledge jump 2, fast swim 8/s. Changed in the script defaults and on the Player in `SampleScene` and `Team_Blockout`. Fine-tune in Play mode if needed. |
| B7 | ~~**Can't move backward at the F9 teleport (mountain boat landing).**~~ **Can't reproduce (Maneesha, `fix/climb-camera-clip`).** The boat landing is now on F8. | Checked: the bow's pickup box is 1.5 m to the north of the landing, not behind it, and there's no other collider within 7 m except the terrain. Nothing in the movement code blocks walking backward. Play-tested: walking forward and backward at F8 both work. | None needed now. If it comes back, note the exact spot and which way you were facing. |
| B8 | ~~**On the last step of a climb wall the camera passes through the rock for a moment.**~~ **Fixed (Maneesha, `fix/climb-camera-clip`).** | `PlayerTraversal.TryMantleFromLedge` moved straight up from the hang point, then inward. The rim overhangs the ledge, so the path went through the rock lip. Where the face leans out, the camera could also end up inside the rock while hanging. | The climb over the top is now two legs: out from the wall and up past the rim, then in onto the top. It picks the smallest swing out (up to 1.2 m) that keeps the camera 0.25 m clear of rock the whole way. While hanging, the hang point moves up to 0.6 m out from the wall until the camera is clear. Tunable in the Inspector: `headClearance`, `maxHangPushOut`, `maxClimbOverPushOut`. |
| B9 | ~~**No prone, so the player can't get all the way through the cave.**~~ **Fixed (Maneesha, `fix/climb-camera-clip`).** | The controller only has standing (1.8 m) and crouching (1.0 m). One or more tunnel sections are lower than 1.0 m, or narrower than the 0.35 m radius allows. | Added prone to `FirstPersonController`: **Z** lies down / gets up, **C** while prone gets up into a crouch. Capsule 0.6 m tall with a 0.28 m radius, crawl at 1 m/s, no sprint or jump. Getting up checks headroom (stand, else crouch, else stay down). While prone, no ladders, ledges or vaults; deep water stands the player up to swim. Play-tested through the cave. Still to do: make the verifier walk the cave with the real capsule sizes. |
| B10 | **Can't swim underwater.** | Swimming is surface-only by design so far. | Dive with C, surface with Space, a breath meter, underwater fog. Needed for the sunken boats (`SunkenBoat_A_Ironhide`, `SunkenBoat_B_RadShield`) and the Act V flooded cave. |
| B11 | ~~**The F6 "Cave" teleport feels like it's inside the terrain.**~~ **Fixed (Maneesha, `fix/climb-camera-clip`).** | The teleport ray-casts down 2 m from the `Zone04_CavernSystem` marker. That marker is deep in the tunnel, under the terrain cover. | `PlayableBuilder.AddTeleports` now uses a point 4 m outside the entrance mouth (`WorldLayout.CaveEntranceMouth`), facing in. The saved teleport in `SampleScene` was moved to match, about 2-3 m above the ground (rebuilding step 8 puts it exactly on the ground). |

### Bunkers

| # | Bug | Cause | Where to fix |
|---|---|---|---|
| B12 | **Summit (2nd) bunker: when the hatch opens you can't see an opening**, though you can drop in. | Not yet diagnosed. The terrain hole is cut and the shaft is open. Likely the hatch frame or lid covers the view, the shaft is unlit (black on black), or the hole is hidden by the terrain's base-map distance. | Take a screenshot at the hatch and check the shaft walls' material and lighting. Add a small lamp at the top of the shaft. |
| B13 | **Summit bunker: a gap between the corridor walls right at the ladder.** | **Confirmed by measuring.** The corridor N/S walls stop at x 181.2, and the shaft walls only start at y 115.1. Between x 181.2 and 182.8, from the floor up to 115.1, the corridor is open to the void on both sides. | `LandmarksBuilder` church bunker: extend `Corridor_Wall_N` and `Corridor_Wall_S` to x 183.1. Add a verifier check that rays out from the corridor always hit a wall. |

### World and level

| # | Bug | Cause | Where to fix |
|---|---|---|---|
| B14 | **Crocodile sits on top of the water instead of lurking.** | **Confirmed.** It's placed with its top at `GreatLakeWaterY + 0.3` = 8.3 m. The lake object was moved 1 m down in the scene, so the water shows at 7 m and the croc sits 1.3 m above it. | `PopulateBuilder.Crocodile`: read the surface from the water renderer (as `WaterVolume` does). Only the eyes and back ridge above water: top at about surface + 0.15. Also decide whether the lake should be at 7 or 8 m and make the builder match. |
| B15 | **Wooden beams and logs in the cave float and look badly placed.** | Not yet diagnosed. Probably placed from tunnel-node heights instead of ray-cast onto the tunnel mesh. | `CaveBuilder` dressing: raycast each piece onto the floor or wall, align it to the surface normal, and only place supports at bends. |
| B16 | **Some terrain edges are still square.** | Likely the terrain holes, which are cut on the heightmap grid and so are always square (cave mouths, bunker hatches). Possibly also an `OrganicRect` zone with too little edge noise. | Cover hole edges with rock meshes or collars (as done for the hatches). Needs a screenshot of each place to confirm. |
| B17 | **The waterfall descent can't really be played:** you can't jump down ledge to ledge, there are no flat places to stand, and there's no grappling or rappel. | The descent has only the climb ledges (built for going up) and two `RappelAnchor_*` markers with no logic. | See D14 below. |
| B18 | **The map feels empty.** | Building interiors are sparse, the town, housing and port have few buildings, and there are few effects. | See section 2. |
| B19 | **Animals are too small.** | Current sizes: white wolf 1.1 m high, alpha wolf 1.4 m, dog 0.8 m, bear 1.9 m, crocodile 4.8 m long. | `PopulateBuilder.Creatures` size arguments. Suggestion: wolves ×1.3, alpha ×1.5 (mutated), dogs ×1.25, bear 2.6 m, crocodile 6 m. |
| B20 | **Lake water is 1 m lower in the scene than the builder makes it** (`Water_GreatLake` local y = −1). | A hand edit in the scene. Rebuilding step 1 will undo it. | Decide which height is right, then put it in `WorldLayout.GreatLakeWaterY`. |
| B21 | One climb ledge (`ClimbWall_East_SouthOfFalls/ClimbLedge_46`) had been moved 0.9 m in the saved scene. | A hand edit. Fixed by rebuilding step 4. | Don't move generated objects by hand. |
| B22 | ~~**Everything in shadow renders pure black** (e.g. the west climb wall at F9, which the sun never reaches).~~ **Fixed (Maneesha, `fix/climb-camera-clip`).** | `SampleScene` takes its ambient light from the skybox, which Unity keeps in a generated `LightingData.asset`. The scene pointed at one that was never committed, so the ambient light was zero. | New menu **Subject 22 → Generate Sky Lighting (fixes black shadows)** generates only the sky light (no lightmaps, takes seconds) with `Assets/_Project/Lighting/SkyOnly.lighting`. The result in `Assets/Scenes/SampleScene/` is committed. Run it again after changing the skybox (Build Steps 7 or Rebuild Atmosphere) and commit that folder. |

---

## 2. Missing work by area (detail for whoever picks it up)

### Player (code: `Assets/_Project/Scripts/Player`)
- ~~**D1 Prone:** see B9.~~ Done.
- **D2 Diving:** see B10.
- **D3 Stamina tuning:** see B6. Food and drink should restore stamina; the `Inventory.ApplyConsumable` hook exists.
- **D4 Health, damage and fall damage:** nothing exists yet. Falls over about 6 m should hurt, and falls over 20 m kill (GDD 3.2).
- **D5 Combat:** knife, sword and bow (the arrows exist as items). Melee swing, bow draw and aim, hits on creatures.
- **D6 Inventory UI:** a grid screen on Tab and quick-slot keys 1–4. `Inventory` already stores the items.
- **D7 Climbing feel:** hand and arm animation while hanging, a camera bob on ledge jumps, and the mantle path fix (B8).
- **D8 Ladder and ledge audio:** footsteps on wood, metal and rock; splashes.
- **D9 Carrying the power cable:**
  - Pick it up at the solar generator ("Power Cable" item).
  - While carried, a cable trails from the generator to the player, drawn as a rope or spline.
  - Plug it in at the electrical box in the summit bunker (B5); that lights `Corridor_Lights_PoweredByCable`.
  - Limit the cable length (e.g. 25 m), so the route matters.
- **D10 Grappling hook and rappel:**
  - Use the hook (pick it up at `Pickup_GrapplingHook_Y65`) at a `RappelAnchor_*` or `Grapple_Anchor_*` marker.
  - Hold E to attach, then slide down a rope to the next landing; W/S to control speed.
  - Also lets the player pull up to `Grapple_Anchor_Top` on island 2.

### Starting bunker (Act I)
- Radio, headphones and battery models (B2).
- The torch or lantern pickup (B3).
- Use the radio: story subtitles exist, but there's no static audio.
- Eat the can of food (Act I tutorial; `Pickup` supports `consumeImmediately`).
- Bunker props: a locker, shelves with cans, a first-aid kit on the wall, an electrical panel, papers on the desk. Use Flooded Grounds props where they fit.

### Abandoned town (Act I–II)
- **More buildings:** about 6–10 more around the existing ones, using the Flooded Grounds building prefabs already saved by step 0 (`PrefabDressing`). Keep the street clear for the car route.
- **Interiors:** every building with an open door should have furniture. FG prop candidates, to confirm in the pack:
  - tables, chairs, beds
  - wardrobes, cabinets, shelves, crates, barrels
  - bottles, books, papers, a TV or radio
  - pipes and boards
- Knock some over, add dust and debris (`AbandonedDressing` already does rubble, leaves and dust).
- Rat-scare trigger (`Trigger_Rats_GroundFloor`): needs rat models and a sound.
- The wall clock with batteries (`Prop_WallClock_2Batteries`) is a grey placeholder box. The verifier warns that it has no roof above it.

### Woods and camp (Act II)
- A campfire model, a tent interior, and scattered camping gear.
- The radioactive pond: a glow, a geiger-click zone and damage-over-time.
- The white wolf fight arena: clear the ground, and add a few rocks to use as cover.

### Cave (Act III and Act V)
- Fix the floating wood (B15).
- ~~Prone sections (B9).~~ Prone added; the player can crawl through.
- Torch-lit sections: the player's torch (B3) plus a few fixed light sources.
- **Act V flood:**
  - `FloodWater_Cave_ActV` rising, then switch on `Shortcut_RubbleBlocker_ActIII`.
  - Make the flood water swimmable: add a `WaterVolume`, and allow underwater swimming (D2).
- Bear boss arena at the cave exit.

### Great Lake, dock and boat (Act IV)
- **Boat:**
  - Board at the dock (E), row with W/S and A/D, and the lantern on the bow.
  - At `Trigger_BoatBreak_9sFromEastShore` the boat breaks and the crocodile attacks; swim the rest of the way.
  - The dock is fixed: it starts at the waterline, and the 11 m pack boat lies alongside it. A small rowing boat model would fit better (section 3).
- Crocodile behaviour: it lurks (B14), circles, then attacks the boat.
- Sunken boats with the Ironhide and RadShield trinkets: needs diving (D2).

### Mountain: front face (Act IV)
- Road A → climb wall 1 → road B → climb wall 2 → rock steps (road C). It all works with the current ledges.
- Add rest ledges: a 2 × 1.5 m flat spot every ~10 m of climbing, where stamina can recover.

### Mountain: waterfall descent (Act VI); highest priority for level design
The current east face is a sheer cliff with climb ledges. It needs:
- **4–6 landing platforms**, each a flat rock shelf of at least 3 × 3 m, between y 118 and the lower lake at y 8:
  - one at about y 95, for the **eagle fight** (`Spawn_Eagle_Descent` is at y 78; move it so it attacks over a landing big enough to fight on)
  - one at y 65, with the **grappling hook** pickup
- **Rappel anchors** on the landings (`RappelAnchor_1` and `_2` exist at y 68 and 38), joined by rope descents (D10).
- Ledge segments for the short drops between landings. Falls of 2 m or less shouldn't hurt.
- **Waterfall effects:**
  - spray particles where the water hits the ledges
  - a splash ring and foam at the lower lake
  - mist that drifts onto the descent path, and wet-rock darkening near the falls
  - sound that grows louder as you descend

### Summit, church and church bunker (Act V–VI)
- The bunker opening (B12), the corridor wall gap (B13), the electrical box (B5) and the cable (D9).
- Church interior: pews, an altar, broken windows, candles. FG has church props; check the pack.
- Burial spot (`Burial_Spot_ActV`): dig and burial interaction.

### Housing area (Act VII)
- About 6 more houses, using FG house prefabs. Add a fence line, a garden and a parked car.
- Interiors as in the town.
- The glass box (`Interact_DisassembleGlass`) needs a real model and an "I have the glass panel" state for the signal fire.

### Island 2: port and lighthouse (Act VII)
- **More port buildings:**
  - 2–3 warehouses, a crane, containers, a fuel tank, fishing boats
  - nets, crates and barrels on the quay
- Port office interior; the steel box with gasoline (`SteelBox_Gasoline_CrowbarT2`) is pried open with the crowbar.
- Lighthouse interior: a spiral stair (can reuse ledge or ladder logic), the lamp room, and the signal fire with the glass lens.
- Alpha wolf pack fight at the port.

### Island 3
- A backdrop only; it's fine as is. Maybe a slow fog sweep.

### Creatures (all)
- Sizes (B19).
- Rigged and animated versions of the bear, wolf, dog and crocodile: idle, walk, run, attack, hurt, death. The current models are static.
- AI: patrol, notice, chase and attack, with stats from the GDD.
- Eagles: no model at all yet (section 3).

### Sky, atmosphere and life ("map feels empty")
- Birds circling far off, falling leaves in the woods, insects over the ponds.
- Waterfall and river effects (above), and lake shore foam.
- Wind sway on grass and trees (the pack shaders support it).
- Day/night cycle and the Act V storm (`SkyBuilder`).
- Ambient audio zones: wind on the summit, birds in the woods, water near the lake, dripping in the cave.

### UI
- Main menu, pause menu, settings (mouse sensitivity, FOV, volume).
- HUD: health, stamina, breath and the interaction prompt (exists).
- Credits screen listing every third-party asset (`REQUIREMENTS.txt` section 4).

---

## 3. 3D objects we still need

These are placeholders or missing today. Free sources to search first: Unity Asset Store (free), Poly Haven, Sketchfab (CC0 or CC-BY, with credit), Quaternius and Kenney. Put every link in `REQUIREMENTS.txt` section 4 for the credits.

| Object | Used for | Now |
|---|---|---|
| Loot crate / footlocker (or fix `Crate.fbx` scale, B1) | The 15 searchable organizer boxes | Invisible (2 cm) |
| Military radio set (or fix `SM_Radio` scale, B2) | Bunker radio, Act I | Invisible (5 cm) |
| Hand torch / flashlight | Torch pickup, cave lighting | Missing |
| Hurricane lantern | Boat lantern, Act IV | Missing |
| Electrical junction box / breaker panel | Summit bunker cable puzzle | Missing |
| Cable reel and plug, or a rope/cable that can bend (spline) | Carrying the cable, D9 | One fixed coil mesh |
| Grappling hook and rope | Pickup and rappel, D10 | Grey placeholder box |
| Rusty sword, crowbar, binoculars | Story pickups | Grey placeholder boxes |
| Small wooden rowing boat with oars | Act IV boat (the FG boat is 11 m) | Pack boat, too big |
| Eagle (rigged, with flying and attack animations) | Acts IV, VI and VII | Missing |
| Rats (rigged) | Act I rat scare | Missing |
| Rigged and animated bear, wolf, dog, crocodile | All creature fights | Static models |
| Sunken boat wrecks | Trinket dives | Grey boxes |
| Glass aquarium / glass panel | Act VII lens | Grey box |
| Wall clock | Batteries pickup | Grey box |
| Campfire, bedroll, tent interior props | Campsites 2 and 3 | Grey boxes |
| Church interior (pews, altar, candles) | Summit church | Empty |
| Port: warehouse, shipping containers, crane, fuel tank, fishing boats, nets | Island 2 port | Few |
| Lighthouse interior (spiral stair, lamp) | Island 2 | Empty |
| Waterfall splash / foam particle textures | Waterfall effects | Self-made only |
| Rock shelves / ledge meshes | Waterfall descent landings | Grey stone boxes |

---

## 4. The power cable: can you take it to the lower bunker?

You asked whether the cable connector can be carried to the lower bunker, and whether its shape can change.

The organizer's `PowerCable.fbx` is **one fixed mesh**: a coil about 0.9 × 0.5 m, with no bones. It can't bend or stretch, so it can't be laid along the path as it is.

The plan (D9):
- **Pick-up:** when the player picks it up, the coil model hides, and a "Power Cable" item goes into the inventory.
- **Carrying:** while it's carried, a cable is drawn at run time as a spline or rope (a LineRenderer or a generated tube mesh) from the generator to the player's hand. It can be any shape and follows where the player walks.
- **Connecting:** at the electrical box in the lower bunker (B5), E plugs it in. The cable then stays laid along the path the player took, and the corridor lights come on.
- **Length:** a limit (e.g. 25 m) keeps the route meaningful. Show a warning near the limit.
- **The coil model** keeps its use as the "cable coiled at the generator" look, and as the inventory icon.
