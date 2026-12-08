# Subject 22: assets needed

The 3D models and packs we still need, the asset-pass instructions from Dineth (7 December 2026), and the packs that are owned but not downloaded. **Scheduled tasks are in [../TODO.md](../TODO.md).** Every downloaded asset needs its link in `REQUIREMENTS.txt` (see AGENTS.md section 4).

## Models we still need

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
| Eagle (rigged, with flying and attack animations) | Acts IV, VI and VII | Done with a static model (`Assets/Characters/Eagle`); its wings flap in code. A rigged, animated eagle would still look better |
| Rats (rigged) | Act I rat scare | Stand-in built in code (`World/RatScare`); a rigged rat would look better |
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

## Asset pass: Dineth's instructions

### Still to do (in order)
1. **Military radio.** The bunker doesn't show the given radio.
   - **Cause:** `Assets/MustUse/WarRadio/SM_Radio.fbx` imports at 1/100 scale (5 cm), so it's invisible (B2).
   - **Fix:** scale it from its bounds. Also place `SM_Headphones` and `SM_RadioBattery`.
   - The re-added `3dmodels/militaryradioue_preset.blend` can't be imported without Blender. Export it to FBX first.
2. **Bunker lighting:** ceiling and wall lights in both bunkers, plus a bunch of **glowsticks** lying on the floor and shelves.
   - Lights: use *Awesome Lamps and Light Pack* or *Street Lights Pack 01* for bulbs and cages.
   - Glowsticks: if no pack has one, use a small emissive cylinder (green or orange) with a short-range point light.
3. **Placeholders → real objects.** Replace every grey box listed in section 3, using:
   - **Flooded Grounds:**
     - furniture: `Prop_Bed_A/B`, `Prop_Chair_A/B`, `Prop_Cabinet_A/B`, `Prop_LargeTable_A`, `Prop_SmallTable_A/B`, `Prop_Sofa_A`
     - lamps and wall items: `Prop_Lamp_A–E`, `Prop_Clock_A` (the wall clock), `Prop_Painting_A–D`, `Prop_Vase_A/B`
     - rugs: `Prop_Rug_A–D`
     - church: `Prop_ChurchBench_A`, `Prop_Pulpit_A`, `Prop_Gravestone_A–E`
     - outdoor: `Struct_Docking_A/B`, `Struct_Kiosk_A`, `Struct_Fence*`, `Prop_Car_A`, `Prop_Car1_DM`, `Prop_Ship_A`
   - **Crates and containers:** fix the must-use `Crate.fbx` scale (B1); *Shipping Container PBR*; *Post-Apocalyptic Barrels*.
   - **Torch, lighter, lantern:** *Old Torch*, *Electric Torch*, *Free Sci Fi Torch – Explorers Lights Sample*, *Cigarette Lighter PBR*.
   - **Crowbar:** `3dmodels/crowbar` (FBX and textures; the normal map is 58 MB, so downscale it to 2048).
   - **Rowing boat:** *Wooden row boat – Game Asset* or *Old Rowboat*. These replace the 11 m pack boat at the dock.
4. **Populate buildings with household items.** Every enterable building in the town, housing and port gets:
   - a bed, a table with chairs, a cabinet or shelf, a lamp, a rug, a painting or clock
   - some items knocked over
   - Use the Flooded Grounds props above; extend `PopulateBuilder.FurnishInteriors`.
5. **More abandoned buildings:**
   - **Town:** 6–10 more Flooded Grounds buildings (`Villa1/2`, `BrickHouse`, `Cabin1/2`, `Barn1/2`), keeping the street clear.
   - **Port (island 2):** warehouses (`IndBuilding1/2`, *Old Building*, *Old sheds*), shipping containers, barrels, a crane and a fuel tank, rusty vehicles (*Abandoned Rusty Vehicles and Props*), the docks (`Struct_Docking_A/B`).
   - Apply the abandoned look (`AbandonedDressing`) to all of them.
6. **Cave stones elsewhere:**
   - *Rock and Boulders 2* and the `CaveRockPack1` stalagmites around the cave mouths and the cliff foot
   - *Stone Tiles Material Pack* for bunker and church floors
7. **Life:** *Simple Boids* (birds over the lake and the woods, fish in the ponds) and *Fish Schools – Boids VFX Lite*.

### Packs Dineth owns that must be downloaded first
These are owned but **not downloaded**. They can't be imported until someone clicks **Download** in *Window → Package Manager → My Assets*. After importing, follow AGENTS.md section 4: gitignore the folder and add it to `REQUIREMENTS.txt` with its link.

| Pack | Asset Store id | For |
|---|---|---|
| Shipping Container PBR (Unity 6 sample) | 153468 | Port containers |
| Post-Apocalyptic Barrels | 398634 | Port, town, bunker |
| Abandoned Rusty Vehicles and Props | 364602 | Town, port |
| Old Building | 70659 | Town and port buildings |
| Old sheds | 304824 | Port, housing |
| Safehouse Towers Free | 310934 | Port |
| Medieval Village Building Kit | 116540 | Extra building parts |
| Cozy Mountain Cabin PBR | 156755 | Housing area |
| Apocalypse: Playground Environment | 352674 | Housing area |
| Awesome Lamps and Light Pack | 264218 | Bunker and interior lights |
| Street Lights Pack 01 | 309482 | Town streets, port |
| Old Torch | 203664 | Torch pickup (B3) |
| Electric Torch | 224071 | Torch pickup (B3) |
| Free Sci Fi Torch – Explorers Lights Sample | 318861 | Torch / glowstick candidates |
| Cigarette Lighter PBR | 106937 | Lighter pickup (cave corpse) |
| Wooden row boat – Game Asset | 304388 | Act IV boat |
| Old Rowboat | 31917 | Act IV boat (alternative) |
| Rock and Boulders 2 | 6947 | Cliffs, cave mouths |
| Stone Tiles Material Pack | 381878 | Bunker and church floors |
| Stone Graves | 292570 | Church graveyard |
| Colonial City LittlePack – Church Graveyard | 163089 | Church graveyard |
| Simple Boids | 164188 | Birds and fish |
| Fish Schools – Boids VFX Lite | 424642 | Fish in the lake |
| OH-1 Ninja (helicopter) | 351626 | Ending |
| FastSky / True Clouds / TENKOKU | 209857 / 107379 / 34435 | Optional sky upgrade |

### Downloaded models in the repo that still need credits
Committed under `Assets/Environment/Stones/` (from `3dmodels/stones`). The source links are **unknown**: please add them to `REQUIREMENTS.txt` section 4.
- `CaveRockPack1`: 5 cave rocks, `.3ds`, PBR textures
- `stone_small` a/b/c: FBX with LODs and 4K textures (imported at 2048)

---

## Asset pass: already done

### Done on `feature/stone-ledges-cave`
- **Climb ledges** (both climb walls) and **waterfall-descent ledges** are now real stone slabs (`stone_small` a/b/c).
  - The grey box is still there as an invisible collider, so climbing and the verifier work as before.
  - The stones sit in separate `LedgeStones` / `Descent_LedgeStones` groups.
- **Cave looks:**
  - the texture-seam "plank" is fixed
  - stalagmites, stalactites and loose stones (`CaveRockPack1`) line the tunnels
  - stone arches cover the square mouth frames
  - real stones replace the sphere boulders, the cylinder stepping stones in the rad pond, and the bear overhang
  - the bramble twigs stand on the floor
- **Cave second path:** it can't be chosen in Act III, and is the drop-down way back in Act V (see the Cave section).
- New helper `Assets/World/Editor/StoneLibrary.cs`. `StoneLibrary.Skin(box, …)` puts a stone over any grey-box cube, sphere or cylinder and hides the box.

### Done on `feature/stone-ledges-cave` (second batch)
- **Crowbar:**
  - The downloaded model now lies in the summit bunker room as the T1 crowbar pickup (`Assets/Weapons/Crowbar`, textures shrunk to 2048).
  - Any downloaded model can be placed as a pickup through `PlayableBuilder.Models`.
- **Bow:** already a model, lying at the mountain boat landing (`Pickup_MakeshiftBow_ShoreCorpse`).
- **3dmodels cleaned up:** everything already imported was sent to the Recycle Bin. Only `militaryradioue_preset.blend` is left, because it needs Blender to export.
- **Falling leaves off, dust fixed** (B23). **Cave-mouth stones are solid** (B24).
- **Summit bunker:**
  - the walls at the foot of the ladder are closed (B13)
  - concrete texture on both bunkers (Flooded Grounds `DET_Concrete1`)
- **Radioactive water** (`RadPondBuilder`, step 6):
  - **Main pond:** faint low green fog, rising green motes, bubbles, a faint green light, and murkier water. The stepping stones are raised (B25).
  - **4 new radioactive pools** round island 1, on flat clear ground near the woods, town, housing and bunker, with a stone rim and the same effects.
  - A `RadiationZone` on each costs about 4 health per second while standing in the water (stepping stones are safe). It uses the team's `Survivor` health, which is now added to the generated world's Player too.
- **W + Space front jump:**
  - A forward leap at least 6 m/s, kept until landing. It clears about 4 m, which is enough for the stepping stones.
  - Space alone still jumps straight up. At an obstacle, W + Space still vaults or mantles.
- **Port** (`PortBuilder`, step 4):
  - 3 warehouses (Flooded Grounds industrial buildings and a cabin) round the apron.
  - 10 container spots: a generated 20 ft / 40 ft container with corrugated sides, doors and locking bars, in rust-tinted paint colours, some stacked two high.
  - The wolf-fight circle, office and steel box are kept clear.
  - Swap in the *Shipping Container PBR* pack once it's downloaded.
