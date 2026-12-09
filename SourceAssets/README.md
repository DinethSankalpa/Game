# Source assets

The original files the game's assets were made from (9 Dec 2026). Stored with Git LFS. Model textures are cut
to 1024 px to keep the repository small; the full-size downloads stay on Dineth's computer (`3dmodels/`, `sounds/`).

## Sounds/

The downloaded sound effects under their original names. Each one is copied, renamed, into
`Assets/Audio/Sounds/` (for example `soundreality-blazing-fire-394355.mp3` became `Fire_Blazing.mp3`), and the
sound bank (`AudioBuilder`, step 6) maps them to keys such as `World.BigFire`. See `Assets/Audio/Sounds/SOURCES.txt`.

## Models/

| Folder | Game asset | Used for |
|---|---|---|
| Clock | `Assets/Environment/Clock` | the ticking wall clock (Act I batteries) |
| Generator | `Assets/Environment/Generator` | the camp generator (red, broken) and the church generator |
| Aria | `Assets/Characters/Aria` | the dead young woman in the church bunker (from the Aria+Blake unitypackage: model and textures only) |
| Survivor_BusyMan | `Assets/Characters/Survivor` | the dead camp survivor in the cave mouth |
| Skeleton | `Assets/Characters/Skeleton` | skeletons at the camp and on the shore |
| FirePit | `Assets/Environment/Props/FirePit` | the signal fire pit on the lighthouse gallery |
| Binoculars, FoodCans, Battery, Backpack, OldTorch, Rat, Paddle, SleepingBag | `Assets/Environment/Props/...` | pickups and props (`PropsBuilder`) |
| GrapplingHook | `Assets/Environment/Props/GrapplingHook` | the hook head (the rope coil is made in code with the rope texture) |
| WireFence, Padlock | `Assets/Environment/Props/Fence`, `Padlock` | the lighthouse fence panels and the gate padlock |
| ScrapPack | `Assets/Environment/Props/Scrap` | the scrap metal piles on the lighthouse isle |
| Helicopter | `Assets/Environment/Props/Helicopter` | the rescue helicopter (PZL W-3 Sokol) at the end |

Download links and licences still have to be added (TODO T4).

## Voice

`Voice/`: the hero's voice lines from ElevenLabs (voice "Jacob L. - Action Hero & Adventure"), named by recording time
and speed (`HERO_<hh_mm_ss>_sp<speed>.mp3`). They were recorded roughly in the order of `Docs/VOICE_LINES.md`, but they
aren't matched to line IDs yet (TODO C6, C7).
