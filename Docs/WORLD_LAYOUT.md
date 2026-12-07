# Subject 22: World layout and how to rebuild it

Scale: **1 Unity unit = 1 metre**. Player eye height 1.7 m. A door is 1.2 × 2.2 m, a storey 3.5 m.
Every number below lives in `Assets/World/Editor/WorldLayout.cs`. Change it there and rebuild.
Don't hand-move the generated objects; the next rebuild replaces them.

## Rebuilding

On a slow PC, use **Subject 22 > Build Steps** and run **1 to 6** in order, one at a time. Each step saves the scene.
Step 1 clears `World_Root` (and builds the sky), so always follow it with steps 2–6. Steps 2–7 can be re-run on their own
(for example, only step 2 after editing the cave nodes). Step 6 = furniture, street props, rubble / abandoned look,
creatures with their mutation FX, the bow. Step 7 = sky, clouds and distant peaks only. See also [GENERATED_WORLD.md](GENERATED_WORLD.md).

**Subject 22 > Build Main Island World (all steps)** does everything in one go. It replaces `World_Root` (terrain, cave, bunkers,
grey-box buildings, islands 2 and 3, and the must-use props) and saves the scene.
It keeps the sun, the Global Volume and the hand-made island 2 rock cone (`Underside_FloatingRockMesh_02`).

Terrain painting is not kept. The rebuild regenerates the splatmap, so paint textures, trees and
grass **after** the layout is final, or stop rebuilding once you start painting.

## Verifying a build

**Subject 22 > Verify World** runs ~460 checks and lists anything broken. It also runs by itself after step 5 and after the full build:
ground is solid; every cave tunnel node has a floor, a rock ceiling and head room; both cave mouths are open with no floor gap;
the two routes stay apart; both bunker hatches are cut through the terrain; the bridge reaches both islands at a walkable slope;
asset-pack buildings stand on the ground, don't overlap, and keep off the street; nothing renders pink; all 4 must-use props are placed.
A failure names the object and the step to re-run.

## Asset packs (buildings)

Step 4 swaps grey-box buildings for **Flooded Grounds** prefabs: church, town buildings, cabins, lighthouse, port office, gravestones,
cars, lamps, wall clock, boat, and the Act II radio antenna. On first run it saves the pack's pre-assembled buildings as our own prefabs in
`Assets/World/Prefabs/FloodedGrounds` (or run step 0). Rows of buildings are laid out from their real sizes.
Story markers (clock, rats trigger, glass box, lighthouse-top items) are moved onto the real floors.
Pack materials are Built-in pipeline, so step 4 converts them to URP Lit every time. The pack folder is git-ignored, so each machine converts its own copy.
Without the pack, the grey boxes stay and the build still works.

## Island 1 (main), 600 × 600 m, centred on the origin

| Place | World position (x, y, z) | Act |
|---|---|---|
| Starting bunker (hatch at ground y 12, room floor y 4) | (-180, 12, -180) | Prologue–I, V flooded |
| Cliff edge, first view of the cloud sea | (-252, 12, -186) | I |
| Abandoned town, clock building, playground | (-140, 12, -80) | I |
| Abandoned camp (tents, generator) | (-105, 17, 25) | II |
| Radioactive pond + stepping stones (cross it to reach the cave) | (-56, 10.6, 50) | III |
| Cave entrance mouth | (-55, 11, 70) | III |
| Cave exit mouth + bear ledge | (-5, 11, 127) | III |
| Rock shelter campsite #2 (just outside the exit) | (0.5, 11, 123.5) | IV–V |
| Great Lake (water y 7, ~100 m across) + dock/boat (`Boat_ActIV`, rowable, breaks 31 m from the landing) | (50, 8, 108) | IV–V |
| Mountain summit plateau (r 28 m), in its moat | (175, 120, 95) | IV–VI |
| Boat landing on the mountain (foot of road A) | (~88, 9, ~70) | IV |
| Church (door faces west), graveyard | (167, 120, 92), (172, 120, 111) | IV–V |
| Church bunker hatch, campsite #3 (corridor + room at y 112.5) | (182, 120, 78) | IV–V |
| Ledge pond (island 2 reveal) / waterfall top | (194, 118, 99) / (203, 118, 99) | VI |
| Lower lake = east end of the moat (stamina trinket on the bottom) | (245, 8, 95) | VI |
| Housing area + glass box | (160, 16, -90) | VII |
| Bridge start on the east rim | (~282, 13, 205) | VI–VII |

The island has a broken, irregular rim with a generated rock underside that hangs down into the clouds (y -90).
## The mountain: only by boat, one route up

The massif stands in a **moat** that opens into the Great Lake (one water surface, y 7), so there is no walkable way onto it:
the boat (Act IV) lands at `BoatLanding_MountainShore`. Every side is sheer cliff except the stepped **west face**:

```
landing -> road A (ramp cut in the shore cliff) -> bench 1 (y 30) -> CLIMB WALL 1 -> bench 2 (y 50)
        -> road B -> bench 3 (y 68) -> CLIMB WALL 2 -> bench 4 (y 105) -> road C (rock-cut steps) -> summit (y 120)
```

The **east face** is the waterfall cliff: climbable only in the two strips either side of the falls (Act VI descent,
grappling hook at y 65). Climb walls have `ClimbZone_*` triggers (climbing allowed only inside them) and `ClimbLedge_*`
hand-holds ~1.9 m apart, zig-zagging, for ledge-to-ledge climbing. All numbers: `MountainBenches`, `MountainRamps`,
`MountainClimbWalls` in `WorldLayout.cs`. The verifier flood-fills the terrain on foot to prove each stage needs its road or climb.
On the summit the ledge pond feeds a stream to the lip and the waterfall ribbon runs down the cliff to the lower lake.
A rock spire on the north-west of the summit blocks the view of island 2 from the town and woods.

Dirt footpaths (`WorldLayout.Paths`) are painted on the terrain between the places the story connects.

## The cave (Zone04_CavernSystem): two routes, same start, same end

```
pond -> ENTRANCE -> chamber A ==== main route (Act III, ~95 m) ==== chamber B -> EXIT -> lake / rock shelter
                              \=== shortcut  (Act V,  ~55 m) ====/
```

- **Main route** heads north-north-west from chamber A and curves round to chamber B. Along it, in order:
  survivor corpse (lighter), bramble barrier (burn with the firetorch), crouch gap (1.07 m head room),
  ledge 1 and ledge 2 (+1.2 m each), and the spot where the torch dies and the bear roars.
- **Shortcut** heads east-north-east, straight to B. Its middle dips ~5 m. `FloodWater_Cave_ActV` (y 13.5, disabled)
  turns that dip into a ~15 m underwater swim. Act V plays it from B to A.
- The shortcut leaves chamber A from a shelf 3.6 m up behind a ~2.9 m rock lip (`Shortcut_HighLip`), so in Act III the player must take the main route. In Act V the player comes from chamber B and drops off the shelf into chamber A.
  **Disable it in Act V.**
- The routes have 6–15 m of rock between them and only meet in the two chambers.
- `Cave_Markers` holds an empty for every beat. Spawn items and triggers there.

Tunnel shapes come from the node lists in `WorldLayout.cs` (`CaveMainPath`, `CaveShortcut`, `CaveEntry`, `CaveExit`).
Each node is floor position + half width + half height. Edit the nodes and rebuild; the terrain hill and the
mouth openings follow automatically.

## Island 2 (lighthouse), the user's "lifted earth" chunk

Centre (392, 20, 215), about 90 m radius, standing a little higher than island 1. The hand-made ProBuilder cone is
now the deep rock core, with a generated rock skirt sealing the terrain edge. The port is on the south-west at
ground level (y ~20). The lighthouse sits on the north-east headland (ground ~46, tower 23 m, gallery ~y 69), with a
fence and a locked gate facing the port.

**Bridge note:** the organizer bridge model is one ~11 m segment. Instead of stretching it:
island 2 was moved 48 m closer (x 440 → 392), and island 1 grows a small rock **headland** where the bridge starts
(`BridgeHeadlandAngleDeg` / `BridgeHeadlandLength` in `WorldLayout.cs`). The crossing is ~20 m: 2 segments at native scale, with
a small floating rock support under the joint. For a longer crossing, shorten the headland or move island 2 back east;
the support rocks and the segment count follow automatically.

## Island 3 (backdrop)

Low-poly chunk at (1180, 35, 520) with a ruined-city silhouette. It has no colliders and casts no shadows.
`Distant_Lighthouse_Beacon` has a `BeaconBlink` component; call `SetActive(true)` from the Act VI/VII story code.

## The 4 must-use props (Assets/MustUse)

| Prop | File | Where it goes |
|---|---|---|
| Bridge | `Bridge/Bridge.fbx` | Chained along `Bridge_OrganizerAsset_PLACEHOLDER` (the grey-box deck stays as the hidden collider) |
| Loot box | `Crate/Crate.fbx` (sized from its bounds to 0.9 m) | 15 slots under `OrganizerLootBoxes_CrowbarT2` (11 on island 1, 4 on island 2) |
| Connector cable | `PowerCable/PowerCable.fbx` | `Interact_CableConnector` at the church-bunker solar generator |
| Military radio | `WarRadio/SM_Radio.fbx` | Starting-bunker radio table (`Prop_WarRadio`) |

The radio, headphones and battery FBXs have no textures, so `MustUseLook` generates worn-paint and rubber materials for them
(the radio is 0.45 m wide on the table, with the headphones and battery beside it). The original `.blend` is kept in
`WarRadio/Source~` (Unity ignores `~` folders); its own texture image is missing from the pack.

## Sky

`SkyBuilder.cs`: procedural skybox (cloud-white below the horizon), light exponential haze, a scrolling cloud-sea floor
at y -90 with billowing banks, drifting cumulus, and 16 snow-capped peaks 2–4.5 km out. No colliders, no shadows.

## Known issues / next steps

See [../TODO.md](../TODO.md) for the full plan. Short list:
- Ledges in the cave are ramps in the tunnel mesh. Add climb triggers at `Marker_LedgeClimb_1/2`.
- Creatures have no AI or animation yet; eagles have no model.
- The editor crashed with "D3D12 device removed" during heavy rebuilds; the project now runs on DirectX 11.
