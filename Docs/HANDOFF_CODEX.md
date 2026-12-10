# Handover for Codex: "2042" (Subject 22)

Written 10 December 2026 by Claude Code for Codex, which takes over the implementation. Read this first, then the
files it points to. Dineth (the repo owner) agreed every decision below in conversation.

## 1. Read these, in this order

| File | What it is |
|---|---|
| `AGENTS.md` | **Team rules. Follow them exactly:** branches, PR template, `.meta` files, Git LFS, no commits to `main` |
| `READ_ME_FIRST.md` | Setup, how to rebuild the world, the story changes from the GDD, "hand edits are kept" |
| `Master Game Design Document (Subject 22).md (4).pdf` (repo root) | The GDD: story, acts, loot limits, enemies. Part 4 is act by act |
| `Docs/PLAYER_TESTING_FEEDBACK.md` | **The main work list:** the 9 Dec play-test, every issue as a checkbox (33 done, 36 open on 10 Dec) |
| `TODO.md` | Prioritised tasks. New ones: C6, C7, C8, B49 (see section 6) |
| `Docs/CUTSCENES.md` | The 20 cutscenes, in story order, with status |
| `Docs/VOICE_LINES.md` | The voice script: 140 lines with IDs; the story in one paragraph at the top |
| `Docs/PROGRESS.md` | What every system does, by date and branch |
| `Docs/GENERATED_WORLD.md` | The world builders (Subject 22 > Build Steps), controls, pitfalls |
| `Docs/BUGS.md`, `Docs/MAP_LAYOUT.md` | Known bugs; the agreed map |
| `SourceAssets/README.md` | The source sounds, models and voice clips (Git LFS) |

## 2. Project facts

- Unity **6000.6.11f1**, URP, **Input System only** (`Keyboard.current` / `Mouse.current`; key binds through
  `Settings/GameSettings`, for example `GameSettings.Held(GameAction.Interact)`).
- **Domain reload is off**: reset static fields in a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` method.
- Main scene `Assets/Scenes/SampleScene.unity`. Our code is in `Assets/_Project/Scripts/<Area>` (namespace `Subject22.<Area>`);
  the world builders are in `Assets/World/Editor` (and `Assets/_Project/Editor`).
- The world is **generated**: Subject 22 > Build Steps 1–8, then **Verify World** (`WorldVerifier`, about 1300 checks,
  must end with 0 failed). Change the builder, not the objects it made. Step 6 order (`WorldBootstrapper`):
  Populate … RadPond → `LandmarksBuilder.FitClockBuilding` → `LighthouseBuilder.Gallery` → `PlayableBuilder.Build` →
  Island2Vegetation → `BodiesBuilder` → `LighthouseBuilder.Build` → `PropsBuilder` → `AudioBuilder`.
- **Hand edits are protected:** anything under the scene's `Hand_Placed` group is never touched by builders (Dineth's
  tents are there). Step 1 keeps the hand-sculpted island 1 heights while **Subject 22 > Keep Island 1 Hand-Sculpted
  Heights** is ticked (default on). Never wipe Dineth's hand placements.
- UI is IMGUI. Use `UI/HudStyle` (`HudStyle.Style(font, size, align)` already scales by screen height; don't multiply by
  `S` again). Menu sounds: `CombatSounds.UiHover` / `UiClick`.
- Saving: `Story/SaveGame.cs` (one JSON slot, Continue on the start menu). Story progress is flags in `StoryState`.
  Objectives are in `Progress/ObjectiveTable.cs`.

## 3. Rules Dineth set (keep to them)

- **Never commit or push to `main`.** Branch, PR with every template section, and merge only when Dineth says so.
  Commit or push only when asked.
- **Don't commit:** `Packages/` (the webgpuwater deletions), `ProjectSettings/*`, `Assets/Scenes/SampleScene/Lightmap-*`,
  `Assets/New Terrain 2/3.asset`, `Assets/Campfire*`, `Assets/Plugins.meta`, `.agents/`, `.mcp.json`, `cutscene/`,
  `references/`, `voicelines/`, `didsofar.md`, and files whose only change is line endings or Unity re-serialising
  materials (`Assets/World/Materials/*.mat` show as modified locally; check `git diff` before adding).
- Asset Store packs are gitignored; list any new download in `REQUIREMENTS.txt`, `.gitignore` and the PR. Never press
  "Import Anyway".
- Imported models: no lights or cameras (strip them); keep the FBX root's rotation. Light intensity must stay < 1000.
- Keep Dineth's email out of anything sent outside.
- Follow the GDD for story and loot, as changed below. Batteries are rare: **never in normal loot boxes**.
- New objectives appear **after** the voice line or cutscene, never before.
- Say plainly what was tested in Play mode and what was only compiled.

## 4. The story as agreed (this replaces the GDD where they differ)

1. **Prologue video** (Dineth's, `Resources/Menu/Video/cutscene_intro.mp4`; hold Space to skip) → **"2042" title video**
   → start menu (Continue, New game, Options, Quit).
2. **Act I:** the radio first (it's dead; "the batteries died... almost ten years down here") → open the hatch (first
   sunlight cutscene, not built) → the hatch closes behind him → the cliff edge ("Am I floating?") → find batteries → the
   dead town: kill the mutated dog → loot the machete box → search the buildings → the clock on the **upper floor**
   (first-sight cutscene is built, `Story/ClockBeat.cs`) → it reads **4 pm** and the sky must match (TODO C8) → take 2
   batteries → home, the radio is still dead, sleep.
3. **Act II:** antenna (wire, scrap) → the abandoned camp, white wolf, rusty sword, blood → repair, still dead.
4. **Act III:** the radio voice and a **Morse SOS** minigame (not built) → the radio dies → pack the bag (the torch and
   food become lootable only now) → the green pond → the cave (corpse, lighter, burn the brambles, crawl-only gap) →
   the electric torch dies → fire torch → the bear ambush → the cave-exit campsite.
5. **Act IV:** craft **one** paddle at the camp (no 2nd paddle, no boat crafting) → row → the crocodile wrecks the boat
   (a glimpse of it; lose the paddle and all food but 2 cans; health 18%) → swim (head tilt) → the bow on the shore
   corpse (10 arrows; **the makeshift sword-bow hybrid is removed**) → the mountain with eagles → the church (the
   connecting **cables are inside the church**) → the church bunker: pitch black, "what is that bad smell", the dead
   girl → wire the fuse box → connect and start the **generator on the mountain top** (not at the camp) → switch the fuse
   → lights → the batteries ("we can head home now") and the crowbar.
6. **Act V (new order):** **fast travel is introduced here** (hold Space at the chosen place; only the cave-exit camp at
   first) → rest at the cave-exit campfire → rain → sleep till morning → still raining → the cave is flooded, swim
   through → the **bunker is flooded**: the radio is gone, he is alone → fast travel to the church bunker → **bury the
   girl** (cutscene) → sleep.
7. **Act VI:** bathe in the mountain pond → **sees the lighthouse** → pack and descend the waterfall (an eagle, the
   grappling hook and 2 ropes) → the bridge to island 2 (an eagle).
8. **Act VII: the new ending (the GDD's glass lens and cardboard are removed):** pry the lighthouse gate (crowbar) →
   rope up → binoculars: the 3rd island's light → the lamp is dead → **smash the lamp** → gather **60 wood + 50 scrap**
   (piles on island 2's open ground) → **build a fire pit** on the gallery → light it → no answer → sleep → at night more
   wood → second fire → a light blinks back → **a helicopter rises from below the island** → end card → start menu.
   Code: `Story/LighthouseEnding.cs`, `Assets/World/Editor/LighthouseBuilder.cs`; flags `a7_*`.
9. Credits and the post-credits lab scene are not built.

## 5. What exists (built by Claude Code and the team)

- **Start menu and settings:** `UI/StartMenu.cs` (intro, title, menu, a slideshow of location shots without text),
  `UI/OptionsPanel.cs` (key binds, volumes, sensitivity), `UI/PauseMenu.cs` (options, save and quit, developer mode).
  Shots and videos are made by `MenuShots.cs`, `MenuVideos.cs`, `Tools/make_posters.py` and `Tools/make_videos.py`. The
  logo is a stand-in (TODO U11: the real Canva logo).
- **Developer mode** (`Settings/DevMode.cs`, pause menu): fly (V; G for ghost), one-hit kill, quick travel
  (Shift/F-keys). F-key travel is off in normal play.
- **The dead and props:** `BodiesBuilder` (the girl in the church bunker, the cave corpse, the camp corpse, a skeleton,
  generators with a looping sound), `PropsBuilder` (cans, binoculars, torch, loot bags, hook and rope, rats, paddles,
  sleeping bags, scrap). `World/Rat.cs`, `World/Helicopter.cs`.
- **Lighthouse ending:** see section 4, part 8. The verifier checks it.
- **Death and falls (PR #24):** falls are measured from where the drop began (`FirstPersonController`), so the rope and
  fly mode no longer send you back to the hook; the rope goes 6 m/s, or 14 with Shift; the death screen says "YOU DIED",
  why, and offers Restart from the last checkpoint or Go to main menu (`Survivor.Damage(amount, cause)`).
- **PRs #26–#29 (the team, after the play-test):** bigger text and logo, one church generator, loot out of walls and
  off roofs, the cave flood at floor level, faint ambience indoors, no splashes at the camp, ladder down with S,
  crawl-only gap, burnable brambles, gallery crate, campfire logs, story-loot hold checks. See `git log` and the ticked
  boxes in the feedback file.
- **Docs:** `CUTSCENES.md` (3 done, 6 started, 11 missing on 9 Dec), `VOICE_LINES.md`.
- **Voice clips:** 99 hero clips from ElevenLabs in `SourceAssets/Voice/` (`HERO_<time>_sp<speed>.mp3`), recorded
  roughly in script order, **not yet matched to line IDs**.

## 6. What's next (in priority order)

1. The open boxes in `Docs/PLAYER_TESTING_FEEDBACK.md` (eagles that really dive and hit, the bow in the right hand
   with RMB draw and LMB shoot, the crafting balance, the crocodile glimpse and losses, the girl and the church bunker
   power order, the rain and flood, fast travel introduction, objective pop animation, more discovery dialogue…).
2. **C6:** match the clips to the IDs in `VOICE_LINES.md`, rename to `<ID>.mp3` in `Assets/_Project/Resources/Voice/`,
   and build a voice player keyed by ID that shows the subtitle (replacing `ScreenUI.Say`).
3. **C7:** the missing voice lines: ElevenLabs voice **"Jacob L. - Action Hero & Adventure"**, speed 0.70, stability
   50, similarity 75, style 0. RADIO, OFFICIAL and SCIENTIST get their own voices. If you can't use ElevenLabs, give
   Dineth a ready-to-paste list.
4. **C8:** when the clock is first seen, set `DayNightCycle` to 16:00 (add `SetHour`; it only has `SkipTo`). The clock
   face (`Assets/Environment/Clock/Clock.fbx` has no separate hands) must show 4:00 and fill the white face, with a
   small black battery box behind it.
5. **B49:** cross the island 1 ↔ island 2 bridge both ways without getting stuck (it failed in testing); add a check.
6. The missing cutscenes (`CUTSCENES.md`), the Morse minigame, credits, the post-credits lab, sky clouds, moon and stars
   (P13), burying the girl (P14).
7. **Re-test the waterfall descent from the grappling hook** with any change to movement (checklist at the end of the
   feedback file).

## 7. Tools and pitfalls

- Claude drove the editor through a Unity MCP server (HTTP on port 29531, run C# snippets). Unity only advances Play
  mode and video while focused unless `Application.runInBackground = true`. Environment variables set in a shell don't
  reach Unity's C#.
- To test past the start menu: `SessionState.SetBool(StartMenu.SkipOnceKey, true)` before entering Play mode.
- Unity 6 removed `GetInstanceID`, `EndNameEditAction` and lowercase `EventType` members: don't use them.
- Renaming a `[SerializeField]` resets it to the code default; that's how the rope speeds were changed.
- Imported FBX models can bring 100000-lux lights and cameras: strip them (the verifier fails on them).
- Git LFS is on metered billing; keep new binaries small (textures at 1K).
