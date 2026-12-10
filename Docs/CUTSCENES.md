# Cutscenes needed to finish 2042

This file lists every cutscene the game needs, from the first frame to the end credits, in story order. It comes
from the GDD (*Part 4: Act-by-Act Gameplay, Cutscenes, Dialogues & Combat*) as changed by
[the 9 December play-test](PLAYER_TESTING_FEEDBACK.md) and the new lighthouse ending (see "The story: what changed
from the GDD" in [READ_ME_FIRST.md](../READ_ME_FIRST.md)). TODO items C1–C5 cover the cutscenes.

**Voice lines:** the exact words and the clip file for every line are in [VOICE_LINES.md](VOICE_LINES.md); where the lines below differ, that file wins.

**Two kinds:**

- **Video**: a pre-made MP4 (1080p, H.264), played full screen and skippable by holding Space. These are the
  scenes the player's body or face must show, or that are too big for the game camera: the prologue, burying the girl,
  the lab. Put the files in `Assets/_Project/Resources/Menu/Video/` (the intro is there) or `Assets/_Project/Cutscenes/`.
  They go through Git LFS.
- **In-engine**: the game camera takes over (black bars, the player's input is frozen), moves or turns, plays sounds
  and subtitles, then hands control back. `Story/ClockBeat.cs` (the clock notice) is the pattern to copy.

**Rules for every cutscene (from the play-test):**

- Show the next objective **after** the cutscene and its lines, not before. Then animate it (pop or blink).
- Subtitles at the bottom of the screen; the hero sounds grounded and practical, never cheesy (GDD tone rule).
- Each one plays once. Save its flag (for example `act1_first_sunlight_seen`) so Continue doesn't replay it.

## Summary

| # | Cutscene | Act | Kind | Status |
|---|---|---|---|---|
| 1 | Prologue: the war, the nuke, 10 years later | Start | Video | ✅ Made (`cutscene_intro.mp4`); check it has all 6 beats |
| 2 | "2042" title | Start | Video | ✅ Made (`title_intro.mp4`) |
| 3 | First sunlight (hatch opens) | I | Video | Attached to the first opening of the starting bunker hatch |
| 4 | The cliff edge: "Am I floating?" | I | Video | Full `at_the_edge.mp4` plays at the marked Cloud Rim lookout at the far end of the road |
| 5 | The ticking clock: first sight | I | In-engine | ✅ Made (`ClockBeat`) |
| 6 | Clock and batteries | I | In-engine | 🟡 Close-up exists; needs the toss and walk-back |
| 7 | The radio voice and Morse | II/III | Video and in-engine | Knob footage precedes the current radio/Morse interaction; wake-up footage plays at the end of Act II |
| 8 | The bear ambush at the cave mouth | III | Video | Attached to `BearAmbush`; the fight begins after playback |
| 9 | The crocodile ambush | IV | In-engine | 🟡 Animation works; no glimpse, no losses |
| 10 | The church bunker: the smell and the girl | IV | In-engine | ❌ Missing |
| 11 | The church bunker lights come on | IV | In-engine | ❌ Missing |
| 12 | Rain at the cave-exit camp | V | In-engine | ❌ Missing (no rain) |
| 13 | The flooded bunker | V | In-engine or video | ❌ Missing |
| 14 | Burying the girl | V | Video | Gravestone footage plays on fast travel to the church bunker after the flooded cave objective |
| 15 | The pond: seeing the lighthouse | VI | In-engine | ❌ Missing |
| 16 | Binoculars: the 3rd island and its light | VI/VII | In-engine | 🟡 Scope view works; no cutscene |
| 17 | Smashing the lighthouse lamp | VII | In-engine | 🟡 Glass break and lines only |
| 18 | The helicopter rescue | VII | Video and in-engine | Helicopter footage follows the in-engine rescue and leads into the end card |
| 19 | End credits | End | In-engine (scroll) | ❌ Missing (end card only) |
| 20 | Post-credits: the lab | End | Video | ❌ Missing |

**Removed:** the GDD's *Glass Carry* (carrying glass panes up the lighthouse). The glass lens was replaced by the
fire pit, so this cutscene is no longer needed.

Gameplay clips are under `Assets/_Project/Resources/Cutscenes/`. Hold Space or press Esc to skip.
The detailed shot lists below describe the intended sequences.

---

## Opening

### 1. Prologue (video) ✅

Plays before the title (hold Space to skip). The GDD beats, to check against the current video:

1. Black screen; radio broadcasts overlap (USA–China war, missile alerts); a date counter races from 2026.12.12 to
   2032.04.21 and freezes.
2. A distant mountain horizon; a nuclear flash. Radio voices: "Multiple ICBM launches confirmed—repeat, nuclear
   detonation in the northern sector—all channels evacuate—"
3. The hero halfway up the bunker ladder, head above the hatch; zoom into his eyes reflecting the blast.
4. He drops down and pulls the hatch shut; the camera is locked as the shockwave hits; static.
5. Card: **10 YEARS LATER**. A dim green table lamp by the bunk; an alarm beeps.
6. He wipes a fogged mirror (long hair, thick beard), trims the beard, washes his face; the view becomes first person.

### 2. "2042" title (video) ✅

Zoom in, the name fades in, light rays turn clockwise. Then the start menu.

## Act I: Awakening

### 3. First sunlight (hatch opens) ❌

- **Trigger:** the player opens the bunker hatch for the first time (hold E at the top of the ladder), after the radio
  beat ("Probably the batteries died... let's see what's happening outside").
- **Shots:** the hatch swings open into blinding noon glare (bloom, white flash); he shields his eyes; the eyes
  adjust; slow pan across ruined buildings, polluted green water and animal carcasses.
- **After:** the hatch closes behind him by itself (play-test); objective *Go to the edge*.
- **Length:** 8–12 s.

### 4. The cliff edge ❌

- **Trigger:** reach the objective marker at the Cloud Rim lookout at the far end of the road.
- **Shots:** control locks; the camera creeps to the edge and tilts down into the clouds below; a slow look left and
  right at the floating island's rim.
- **Line:** "What the hell happened? Am I floating? I can't see anything beyond the clouds... am I on top of a mountain?"
- **After:** objective *Find new batteries*.
- **Length:** 6–8 s.

### 5. The ticking clock: first sight ✅

Built in `Story/ClockBeat.cs` (the notice stage): bars, the view turns to the clock, "Tick... tick..." and "A clock?
Still running, after ten years?". Then the hint to pick it up and take the batteries.

### 6. Clock and batteries 🟡

- **Now:** a close-up when the clock is picked up; the batteries are taken.
- **Needs (GDD + play-test):** he picks up the dusty clock, smirks, tosses it aside, takes two steps, stops dead, walks
  back and prises out the batteries from the **black battery box behind the clock** (to be added).
- **Lines:** "One in the afternoon. I've got time to get back before dark." (pause) "Wait... how is that thing even
  running? There's a battery in it." Then: "Ah, here are the batteries. We can head home now."
- **After:** objective to go home. (Then the fast-travel tutorial to the cave-exit camp; see the feedback file.)
- **Length:** 8–10 s.

## Acts II–III: The voice and the cave

### 7. The radio voice and Morse ❌

- **Trigger:** back in the bunker with the batteries (the batteries are fitted).
- **Shots:** close on the radio; static; a distorted voice: "Hello..."; then Morse beeps. Hand over to the Morse
  decoding minigame (not built). After it, the radio dies again.
- **Line:** "No, no, stay on—damn it! Dead again."
- **After:** he packs his bag (the torch and the food cans become lootable now); objective *Head into the woods / cave*.
- **Length:** 6 s before the minigame, 3 s after.

### 8. The bear ambush at the cave mouth 🟡

- **Now:** `Combat/BearAmbush.cs`: the bear leaps down from the rocks with a roar once the player walks down the path.
- **Needs:** a short cutscene: he steps out with the lit fire torch; a massive, blood-streaked white bear leaps from
  the ledge above the cave mouth and lands in front of him. Line: "Oh shit." Then the fight.
- **Play-test:** don't play the bear sound yet at the campfire; let the player walk a few steps forward first. The dead
  bear must not fall through the terrain afterwards.
- **Length:** 4–6 s.

## Act IV: The lake and the church

### 9. The crocodile ambush 🟡

- **Now:** the boat and the crocodile animation work (they didn't in one test run).
- **Needs (play-test):** the boat shudders on rocks; the crocodile lunges out of the fog and smashes the hull and the
  lantern; the player gets a clear **glimpse of the crocodile** (cut to a side shot if needed). After it: the paddle is
  lost, all food but 2 cans is lost, health drops to 18%; he swims (head tilting side to side).
- **Length:** 5–7 s.

### 10. The church bunker: the smell and the girl ❌

- **Trigger:** the player opens the church bunker hatch.
- **Shots:** the open hatch shows the ladder going down (not a black hole: play-test); he covers his nose and climbs
  down into **pitch black**; his torch finds the dead girl lying on the floor.
- **Lines:** "Hello? Anyone inside?" ... "What is that bad smell?" ... "Damn... too late."
- **After:** wire the cables (found in the church) to the fuse box; go up, connect them to the generator, start it;
  come back and switch on the fuse. (Gameplay, not cutscene.)
- **Length:** 8–10 s.

### 11. The church bunker lights come on ❌

- **Trigger:** the fuse is switched on (only after the generator runs).
- **Shots:** the lights flicker on one by one down the corridor; he walks along it and looks solemnly at the girl.
- **Length:** 6–8 s.

## Act V: The flood (new order from the play-test)

### 12. Rain at the cave-exit camp ❌

- **Trigger:** resting at the cave-exit campfire after fast travelling there.
- **Shots:** thunder; rain starts pouring; the fire hisses. Objective *Sleep till morning* (the sleeping bag
  highlighted). Fade out, fade in at dawn, still raining.
- **Needs:** rain weather (TODO P13 sky work), rain sound.
- **Length:** 5 s, plus the sleep fade.

### 13. The flooded bunker ❌

- **Trigger:** opening the starting bunker's hatch after swimming through the flooded cave in the rain.
- **Shots:** he throws the hatch open; murky water fills the whole stairwell and the room below; the radio is
  underwater; he sinks to his knees in the rain.
- **Line:** "Nooo! Everything's underwater... Oh shit, the radio!! I can't reach anyone. I'm stuck on this damn
  island... shit."
- **After:** objective: fast travel to the mountain-top (church) bunker.
- **Length:** 8–10 s.

### 14. Burying the girl (video) ❌

- **Trigger:** arriving at the church bunker by fast travel.
- **Shots:** he carries the girl's body to the church graveyard in the rain; digs; lowers her; a makeshift marker.
  Then he cleans the bunker and lies down to sleep.
- **Line:** "Rest in peace."
- **Note:** after this the girl's body is gone from the bunker and a grave appears (TODO P14).
- **Length:** 20–30 s.

## Act VI: Toward the lighthouse

### 15. The pond: seeing the lighthouse ❌

- **Trigger:** next morning, [E] Bathe at the mountain ledge pond.
- **Shots:** he washes; looks up; the camera pushes in on the distant lighthouse on the 2nd island (60°).
- **Line (suggested):** "A lighthouse... someone built that. Maybe someone's still there."
- **After:** objective *Pack your things and descend the waterfall*.
- **Length:** 6–8 s.

## Act VII: The beacon (new ending)

### 16. Binoculars: the 3rd island and its light 🟡

- **Now:** the binocular view works on the lighthouse gallery (`LighthouseEnding`).
- **Needs:** a zoom through the binoculars to a distant floating island with a pulsing light.
- **Line:** "What is that? Is it an island?... It's floating too... all of them are floating. Wait—that light...
  someone should be over there!"
- **Length:** 6–8 s.

### 17. Smashing the lighthouse lamp 🟡

- **Now:** hold E smashes the lamp, with the glass-break sound and a line.
- **Needs:** he tries the lamp switch again and again, snaps, and smashes the giant lamp. Line: "Work! Damn you,
  work!" Then the new plan: gather 60 wood and 50 scrap for a fire pit.
- **Length:** 5–7 s.

### 18. The helicopter rescue 🟡

- **Now:** after the second fire at night, the helicopter rises from below the island to the lighthouse
  (`LighthouseEnding.Rescue`), then an end card and the start menu.
- **Needs:** he sits head down by the fire; searchlight beams cut through the fog; the rotor sound grows (far, then
  near); the helicopter rises into view and hovers over the gallery; he looks up into the light. Fade to white.
- **Length:** 15–20 s.

### 19. End credits ❌

Scrolling credits (team, assets and licences from REQUIREMENTS.txt, sounds) over a dark sky. Skippable.

### 20. Post-credits: the lab (video) ❌

- **Shots:** a high-ranking official in a coat talks with a scientist at a computer console; screens show the island.
- **Lines:** Official: "What's the progress?" Scientist: "Subject 22 figured it out." Official: "He's tougher than we
  thought. Run it again... but make it harder this time."
- **Length:** 15–20 s.
