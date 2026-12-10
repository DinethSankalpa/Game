# Player testing feedback

Notes from play-testing sessions, written down as the tester reported them. Each item is a
checkbox: tick it in the PR that fixes it, and add the PR number. New sessions go at the top.

---

## Session 2: 9 December 2026 (Maneesha)

- [x] When the bear is killed, its body goes through the ground. _(Same as the session 1 item; fixed in `fix/playtest-glitches`, B50: the body now rests on the ground.)_
- [x] Climbing the massive mountain, the last jump of the first climbing set shows the mountain from inside. _(Fixed in `fix/playtest-glitches`, B51: hanging never puts the camera under the terrain.)_
- [x] Glitchy ground where the bridge reaches island 2 (a pit with a steep bank and rock walls). _(Fixed in `fix/playtest-glitches`, B52: the landing matches the bridge and the ground climbs gently.)_

---

## Session 1: 9 December 2026 (Dineth, full run from the bunker to the waterfall)

### Blockers (stop the test from going further)

- [x] At the bottom of the grappling-hook descent the player is respawned back at the grappling-hook point.
- [x] Even in fly mode, landing anywhere past the grappling-hook point respawns the player back there.
- [x] Make the grappling-hook descent quicker.
- [x] Add a death screen: "You died (because ...)", with **Restart from the last checkpoint** and **Go to main menu**.

_The 4 blockers above are fixed (PR `fix/playtest-blockers`); see "Fixed so far" at the end._

### Story order: the opening (Act I)

The opening should play in this order. _(Done in `feature/story-cutscene-videos`: the objective chain below, with the radio, hatch and cliff-edge videos. See the table at the end.)_

1. **Don't** start by picking up the torch. The torch isn't lootable at first.
2. The first task is the **radio**. He adjusts it, trying to reach someone. Then he talks to himself: the radio's battery may have worn off; it's been almost 10 years inside this bunker; let's see what's happening outside.
3. Objective: **go outside**. As soon as he opens the hatch, a cutscene plays.
4. Go to the edge. He says in disbelief: "Are we floating? What has happened? Am I on top of a mountain?"
5. Objective: **find new batteries**.
6. At the abandoned place, the objective changes to **kill the mutated dog**.
7. Then **loot the machete**; the player gets the machete after killing the dog. Players would miss the machete loot box without an objective.
8. Then point him to the building to **search for the clock**.

Other notes on the opening:

- [x] **Show new objectives after the voice line or cutscene, not before. Don't rush.** _(feature/story-cutscene-videos)_
- [ ] Animate each new objective (a pop or blink at the top of the screen) so players notice it.
- [x] Close the hatch automatically when going out, so the player has to open it to get back in. _(feature/story-cutscene-videos)_
- [x] Climbing down the ladder with S sometimes doesn't work. _(Fixed in `fix/story-loot-hold-check`: S at the top grabs the ladder, and the body gets over the shaft before going down.)_
- [x] Bed: pressing or holding E doesn't sleep. Put the prompt marker beside the bed, not on top, and make sleeping work. _(Fixed in `fix/story-loot-hold-check`: the whole bed is the sleep spot; the objective marker stands beside it.)
- [ ] when continue from where we left sometimes i get a matchete equipped but i was still in act 1 how was that possible?  _
- [x] when opening the hatch from the above we need to press space before s to start decending on the ladder fix that only s is needed to go down the ladder. at the bottom of the ladder some times the player keep trying to go on the ladder even i want to go back to the bed. _(Fixed in `fix/story-loot-hold-check`: S alone climbs down from the hatch; W at the foot only grabs when walking towards the ladder.)_

### The clock and the batteries

- [x] A battery came out of a normal loot box. Batteries are rare; they must never be in normal loot boxes. That's the whole point of finding the clock. _(Fixed in `fix/story-loot-hold-check`: no crate mix has batteries; Verify checks every pickup and creature drop.)_
- [x] The clock face shows as a small ellipse that doesn't cover the whole white face. Fix it. _(Fixed in `fix/story-loot-hold-check`: a disc with just the dial covers the face.)_
- [x] There's no black battery box behind the clock. Attach a small black box behind it. _(Fixed in `fix/story-loot-hold-check`.)_
- [x] After taking the batteries, don't just say "take the green lantern" (there is no green lantern in the game). Say something like "Ah, here are the batteries. We can head home now", so players follow the story. _(Fixed in `fix/story-loot-hold-check`: he says "Two batteries. Still good. That's what I came for. Let's go home." (VOICE_LINES A1_23).)_
- [ ] The tester was offered sleep in the bunker at this point, which is wrong. See the new Act II order below.

### Loot and props

- [ ] Gold particle effect on **main** (story) loot boxes; a whitish particle effect on normal loot boxes.
- [ ] Add more lootable boxes with wood, tape and so on, within the maximum loot allowed by the GDD PDF. Otherwise players won't explore the other buildings out of curiosity. Be careful with the last act, since the glass lens was replaced by the fire pit.
- [ ] Add food cans and soft-drink cans.
- [x] A bandage lying on the floor of a building, not in a loot box. _(Fixed in `fix/story-loot-hold-check`: one on the clock building's ground floor.)_
- [x] Something is floating in the air just in front of the loot box at the abandoned buildings. _(Fixed in `fix/story-loot-hold-check`: LootPlacement sets floating loot down; the camp's scrap bag was 0.25 m up.)_
- [x] A loot box is stuck between the walls. _(Fixed in `fix/story-loot-hold-check`: crates in a wall move to free ground; OrganizerLootBox_02 was in a brick house wall.)_
- [x] At the abandoned buildings, some loot is on a roof the player can't reach. _(Fixed in `fix/story-loot-hold-check`: food cans only on a ground floor under a ceiling; Verify fails for loot on a roof.)_
- [ ] Tape and scrap-metal 3D models were requested but aren't visible in the game.
- [ ] Add objectives for important lootable items (machete, crowbar, bow) so players don't miss them. The tester never saw the crowbar. _(Machete done in `feature/story-cutscene-videos`; the crowbar and the bow still have none.)_
- [x] The rusty sword (katana) and the knife show the low-poly stand-ins, not the imported 3D models. _(Done in `feature/story-cutscene-videos`: the held knife, machete and katana use the imported meshes.)_

### UI

- [x] Make almost every text and the logo a little bigger; they're hard to read. _(Fixed in `fix/story-loot-hold-check`: all on-screen text and panels 15 % bigger, the menu logo 30 %.)_

### Audio

- [x] The ambient sound stops completely when the player enters a house. Keep playing it faintly. _(Fixed in `fix/story-loot-hold-check`: quieter and muffled under a roof; silent only underground.)_
- [x] Water-splash sounds play at the cave-exit campsite. Maybe the water is placed wrong, or the splash clip has several delayed splashes in it. _(Fixed in `fix/story-loot-hold-check`: no lake sounds within earshot of the camp; the swim splash plays only its first splash, at most every 4 s.)_

### Act II: the cave

Before heading to the cave:

1. He checks the radio and does the **Morse-code decoding**. _(Done: built by Muditha in PR #27; moved to the Act III "Answer the radio" objective and written letter by letter in `feature/story-cutscene-videos`.)_
2. The radio's battery dies again. _(Done in `feature/story-cutscene-videos`: "Dead again" after the Morse.)_
3. He packs his bag and takes the **torch**, which is lootable now, along with some food cans that are only lootable inside the bunker at this point.

Cave issues:

- [x] The dead body, the lighter and the torch in the cave float in the air instead of lying on the floor. _(Fixed in `fix/story-loot-hold-check`: placing skips the terrain hole over the cave mouth and dead bodies; the torch lies beside the body.)_
- [x] When the torch or lighter is equipped, show it and put the weapon away; otherwise how do we see? _(Done in `feature/story-cutscene-videos`: choosing a light shows it in the hand and stows the blade; the electric torch uses `SM_Flashlight_01`.)_
- [x] The fire torch's light is too weak to see with. _(Fixed in `fix/story-loot-hold-check`: brighter, from the flame.)_
- [x] No prompt to burn the wood in the cave with the fire torch (no "press E"), and the player can walk through the wood. Add a fire animation after igniting it. _(Fixed in `fix/story-loot-hold-check`: the prompt says to light the torch (F) then hold E; the wall stays solid with the act gates off; flames burn across it.)_
- [x] No "press Z to crawl" message just before the narrow path. _(Fixed in `fix/story-loot-hold-check`: a hint at each end of the gap.)_
- [x] The player can **crouch** through the small gap; only crawling should work there. _(Fixed in `fix/story-loot-hold-check`: an invisible ceiling 0.8 m over the gap floor.)_
- [ ] The water layer in the cave is far above the ground, above the player, instead of at the floor. _(Fixed in `fix/story-loot-hold-check`: the Act V flood is lowered under the dry floors and its surface follows the shortcut tunnel.)_
- [x] the man in the cave front is floating on air with his leg inside the sidewall fix that. _(Fixed in `fix/story-loot-hold-check`: lies along the tunnel's middle, tilted to the floor.)_
- [x] there is no fire when we equipped the firetorch on top of it and the light source seems to come from our body not the top of the firetorch, use the dead tree branches to replace the place holder boxes inside the cave which we are firing up _(Fixed in `fix/story-loot-hold-check`: flame on the tip, light there; brambles are dead branches.)_

### Cave-exit campsite and the lake

- [x] The sleeping bag floats in the air. _(Fixed in `fix/story-loot-hold-check`: laid on the ground, not on the grey-box bedroll over the slope.)_
- [x] At night the sleeping bag can't be seen. Move it closer to the fire or highlight it. _(Fixed in `fix/story-loot-hold-check`: moved into the firelight, 2.8 m from the fire.)_
- [x] Remove the stone between the sleeping bag and the campfire. _(Fixed in `fix/story-loot-hold-check`: the cave-exit boulders keep 3 m clear of the camp.)_
- [x] Don't play the bear sound yet; let the player walk a few steps forward from the campfire before the next quest starts. _(Fixed in `fix/story-loot-hold-check`: the bear waits until the player has walked on past the camp.)_
- [x] The dead bear sometimes falls through the terrain after dying. _(Fixed in `fix/playtest-glitches`, B50.)_
- [x] At first he can't ride the boat, because he has no paddles. He must craft them at the campsite. _(Fixed in `fix/story-loot-hold-check`: the boat needs a paddle, made at the rock shelter toolbox from the planks and tape beside it.)_
- [x] Remove the 2nd paddle crafting and the boat crafting. _(Fixed in `fix/story-loot-hold-check`: one paddle only (a key item); there is no boat recipe.)_
- [x] The boat is on the wrong side at the dock: turn it 180°. _(Fixed in `fix/story-loot-hold-check`: the model faces the way it rows.)_
- [ ] In one run the boat didn't move with the player across the lake, and the only sign of the attack was a splash sound. (In a later run the boat and the crocodile animation worked; why did the first run fail?)
- [x] After the attack the player should glimpse the crocodile (a cutscene is fine if that's easier). Then he loses the paddle and all the food except 2 cans, and drops to 18% health. _(Fixed in `fix/story-loot-hold-check`: the view turns to the crocodile as it comes in; the wreck takes the paddle and the food but 2 cans and leaves 18% health.)_
- [x] Then he swims. Fake a swim animation by tilting the head a little from side to side. _(Fixed in `fix/story-loot-hold-check`: the head rolls gently side to side while swimming.)_
- [x] wait till i'm passing the rock beside the sleeping bag to start the cut scene it too early. and the sleeping bag is floating on air. _(Fixed in `fix/story-loot-hold-check`: the bear waits until past the camp; the bag tilts to the ground.)_
- [ ] the croccadiles poison cloud doesn't move with the crocadiel it's better if we add more fog when he is moving like a trail of poison cloud

### Crafting

- [ ] Players must be able to craft bandages, the paddle, the fire pit and so on from looted items. The tester found the crafting menu late.
- [ ] The tester didn't have enough resources to craft arrows and bandages.

### New Act II/III story order (after the batteries)

1. As it's hard to climb down, introduce **fast travel** here. Ask the player to fast travel to the cave-exit campsite through the menu: choose the location and hold Space. Only that location is available for now.
2. Rest at the cave-exit campfire. Suddenly rain pours down. Objective: **sleep till morning**.
3. He wakes up in the morning; it's still raining. He tries to go back through the cave, but it's flooded, so he swims under and out. It should still be raining.
4. At the bunker, he opens the hatch but can't get in: the **bunker is flooded**. He's devastated; that radio was his only way to communicate, and now he's alone in this world.
5. In that devastation, he's asked to fast travel to the **mountain-top bunker**. A cutscene shows him burying the dead girl in the graveyard. Then he sleeps.
6. Next morning: **take a bath in the pond**. From there he sees the **lighthouse** in the distance.
7. Then **pack his things and descend the waterfall**.

### The eagles

- [ ] Eagles don't attack: they don't dive down and hit the player. They should behave like the eagles in Far Cry Primal: dive, scratch, fly away (see the GDD PDF).
- [ ] The eagle should come close enough that the player can hit it with the sword too.
- [ ] Don't show dodge indicators if the eagle isn't going to attack.
- [ ] Arrows don't seem to hit the eagle. After an arrow hits, the eagle should drop dead to the ground with no thud sound.
- [ ] On the 6th ledge (the 3rd eagle encounter) the eagle doesn't come to fight.
- [ ] The eagle should attack near the generator.

### The bow

- [x] Where is the bow? Add an objective to loot it, and give 10 arrows at first. _(Fixed in `fix/story-loot-hold-check`: objective after the lake crossing; the shore bow comes with 10 arrows.)_
- [x] When the bow is equipped, hide the sword. _(Fixed in `fix/story-loot-hold-check`: choosing the bow in the wheel, or drawing it, puts the sword away.)_
- [x] The bow is in the right hand only. Hold RMB to draw an arrow into the draw position; press LMB to shoot. _(Fixed in `fix/story-loot-hold-check`: held low in the right hand, RMB draws, LMB shoots.)_
- [x] Don't use exaggerated projectile physics for arrows. _(Fixed in `fix/story-loot-hold-check`: arrows fly nearly straight.)_
- [x] Remove the makeshift bow hybrid; it makes things too complicated. _(Fixed in `fix/story-loot-hold-check`: its recipe is gone.)_
- [x] Don't show the equipped weapon when climbing up ledges. _(Fixed in `fix/story-loot-hold-check`: no weapon on ledges, ladders or ropes.)_

### Generator, church and the bunker by the generator

- [x] There's a generator at the camp. The generator belongs on top of the mountain, not there. _(Fixed in `fix/story-loot-hold-check`: removed from the camp.)_
- [x] The real generator shows a black box instead of the generator model. _(Fixed in `fix/story-loot-hold-check`: the prompt is on the generator model; the grey-box battery box is hidden.)_
- [x] Don't let the player start the generator before going into the bunker. _(Fixed in `fix/story-loot-hold-check`: it stays locked until the player has been down in the bunker.)_
- [x] seems like we lost the must use connector cables please check it should be inside the church and loot it and then go to the bunker smell bad lights gone then come up start the generator and wire up the both ends. _(Fixed in `fix/story-loot-hold-check`: cables in the church; bunker, fuse box, generator, fuse.)_
- [x] even without firing up the generator and fixing light i can pass the level when i go along the bunker to the dead girl, i don't see any subtitles from a long time add those subtitles check the md file. but remember there is no fog in the lake if the voice line says about the lake fog add fog or change the voice line . be responsible about level clearance if you want add a blocking veil we are using to block the player from going futher the bunker before fixing light _(Fixed in `fix/story-loot-hold-check`: the corridor is closed in the dark until the lights are on; A4 lines added.)_
- [x] there is no attention grabbing method to the crafting point in the bunker players can miss it. without the subtitles the player atually don't understand the story _(Fixed in `fix/story-loot-hold-check`: toolbox light and a first-visit crafting hint.)_
- [x] before moving into the bunker after burying the girl i shouldn't be able to sleep in this bunker. _(Fixed in `fix/story-loot-hold-check`: the bed is locked until the burial.)_
- [ ] 

The intended order:

1. Ask the player to find the connecting cables (not as an objective). Place the cables inside the church, not near the generator.
2. He goes into the bunker. It's pitch black, and he sees the dead woman lying inside. He says, "What is that bad smell?"
3. He wires the connecting cables to the fuse box.
4. He goes up and connects the wire to the generator, then starts the generator.
5. He turns on the fuse in the bunker. Only then do the bunker lights come on.

- [x] When the hatch opens you can't see inside: no ladder, just the same black background until you go in. _(Fixed in `fix/story-loot-hold-check`: daylight down the shaft.)_

### Grappling hook and the waterfall descent

- [x] Where is the grappling hook? There was nowhere to jump to until the tester got down to it. _(Fixed in `fix/story-loot-hold-check`: story sparkle and a glint on the hook, and a hint on its platform.)_
- [x] See the blockers at the top: respawning at the hook point, and a slow descent. _(Fixed in `fix/story-loot-hold-check`: fixed in `fix/playtest-blockers`.)_

### Dialogue

- [ ] Add more lines for each new discovery and curious thing (see the GDD PDF).

---

## Fixed so far

### Please test the grappling-hook descent while you fix the items above

The falls logic changed (first item below), and every fall, rope and fly move goes through it. Whoever works on
the issues above, please also play the **waterfall descent from the grappling hook down** at least once:

1. Rope down `RappelAnchor_1`: hold S, and hold S and Shift. Do it once to the bottom, and once letting go
   (C or Space) a few metres above the bottom. You should stay on the ledge, not go back up to the hook.
2. Walk to `RappelAnchor_2` and rope down into the pool; swim to the shore.
3. Fly (developer mode, V) from the top and land far below: you should stay where you land.
4. Walk off a real cliff (more than 20 m in one drop): you should still be put back on the last safe ground.

Write anything odd in a new session at the top of this file.

### Fixed in `fix/playtest-blockers` (9 December 2026)

| Feedback item | What changed | Checked |
|---|---|---|
| Respawned at the grappling hook after roping down | A fall now counts from where the drop **began** (the last frame on the ground, or the moment a rope, ladder, swim or fly move let go), not from the last safe spot. Roping 40 m down and letting go near the bottom no longer counts as a 40 m fall. (`FirstPersonController`) | Play mode: let go 3 m above the bottom of `RappelAnchor_1` and stayed on the ledge at 26.6 m (before: put back at the 66 m anchor). |
| Fly mode: landing past the hook respawns you there | Same fix: fly mode pauses movement, and every paused frame resets where a fall starts. | Play mode: flew 50 m down to the pool shore and stayed there. |
| Rope descent too slow | 6 m/s holding S (was 2.6), 14 m/s with Shift (was 6). The fields were renamed (`ropeDownMps`, `ropeSlideMps`) so the new values replace the old ones saved in the scene. (`PlayerTraversal`) | Compiled only; not timed in Play mode. |
| Death screen | "YOU DIED", the reason ("Because the crocodile dragged you under."), and two buttons: **Restart from the last checkpoint** (the last campsite found, or the bunker, with full health and your inventory) and **Go to main menu** (the same, then the start menu, which saves so Continue works). Space or Enter also restarts. Hover and click sounds; the pause menu can't open over it. Every damage source now passes a reason (`Survivor.Damage(amount, cause)`): creatures, radiation aura, eagle swoop and bleeding, the crocodile, the hound, radioactive water. (`DeathScreen`, `Survivor`, callers) | Play mode: screenshot of the screen. The two buttons weren't clicked in the test. |

### Fixed in `feature/story-cutscene-videos` (10 December 2026)

| Feedback item | What changed | Checked |
|---|---|---|
| Act I order | New objective chain: **try the war radio** → climb the ladder and open the hatch → go to the cliff edge → find new batteries in the town → kill the dog → **pry the metal box for the machete** (new objective) → the clock → go home and fit the batteries → sleep. The hatch stays locked ("Check the radio first") until the radio is tried. (`ObjectiveTable`, `Story/Act1Flow`) | Play mode: start, radio, hatch, cliff edge. |
| Cutscene videos in Act I | The radio video on first use, then "...Probably the batteries died. Almost ten years down here. Time to see what's left outside."; the hatch video on first opening, then "What the hell happened out here?"; the cliff-edge video, then "Okay. Think. The radio needs power...". (Codex's `CutsceneVideo` player, `Story/WarRadio`, `Story/Act1Flow`) | Play mode: all three played with subtitles. Videos only play while the Unity window has focus (an editor limit; a build is always focused). |
| Objectives after lines | The next objective waits until the current voice line or subtitle has ended. (`Objectives`) | Play mode. |
| Hatch closes behind him | Once he's 3.5 m from the open hatch for 1.5 s it closes ("...Guess I'm knocking next time."); he opens it again to go in. | Play mode. |
| The radio through the acts | One radio, three stages: dead at first (Act I); fit the clock's batteries, still static (Act I end); after the Act II sleep and the wake-up video, **Answer the radio** (new Act III objective) opens the Morse decoder; solved: "S... O... S...", "Dead again", then the reason to go into the woods. The Morse no longer opens on the very first radio use. (`Story/WarRadio`) | Play mode, stages set by flags. |
| Morse: can't tell where letters end | The decoder writes the code out as it is heard: one box per letter, dots and dashes filling in as they beep, the playing letter lit, then "END OF MESSAGE". It says how many letters there are. The gap between letters is 3× longer. The chart uses the same • and — symbols. Replay stays. (`UI/MorseDecoder`) | Play mode: screenshot with letter 1 done and letter 2 playing; "SOS" accepted. |
| The clock at 4 pm | When the clock is first seen the sky jumps to 16:00 to match "Four in the evening" (TODO C8, sky part). The clock lines follow `VOICE_LINES.md`. | Compiled only. |
| No text under Continue | The start menu no longer shows the save's act, objective and time under Continue. (`StartMenu`) | Code only. |
| Cliff video in the middle of the road | It now waits until the player is within about 3 m of the real drop (the reveal marker is 20 m inland). (`AreaDiscovery`) | Play mode: no video on the road marker, video at the edge. |
| Lines over the videos | A video's lines are said as subtitles after it ends, not over it. (`CutsceneVideo`) | Play mode. |
| XP text cut off | XP pop-ups show only the amount ("+50 XP", bigger); gains close together add up. (`Experience`) | Play mode screenshot. |
| Bigger vitals and XP bar | Health and stamina rows (icons, bars, numbers) and the XP bar, badge and labels are about a third bigger. (`PlayerDebugHUD`, `Experience`) | Play mode screenshot. |
| Strange sound in animal fights | The generated (not recorded) sounds are gone: the dog's hurt and death yelps (now its recorded snarl), the eagle's generated calls, the generic bite and the player's hit thump (now silent until real clips are added). (`AnimalVoices`, `CombatSounds`) | Code only. The low-health heartbeat is still generated. |
| Mirrored clock face | The dial texture is flipped, so 1, 2, 3 are right of the 12 (`M_Clock_Dial`, `PlayableBuilder`). The hands are painted in the texture and show about 1:00, not 4:00 (TODO C8). | Render of the face. |
| Machete pointer to the clock building | The metal box was only an empty marker in the clock building, and nothing gave the machete. New `Story/MacheteBox`: a rusted box beside the dog with a gold sparkle; after the dog is dead, hold E: the rusty knife snaps and the machete is inside ("Piece of junk—", "A machete. Now that's a blade."). The objective pointer goes to it. | Play mode: prompt, machete given, knife taken. |

