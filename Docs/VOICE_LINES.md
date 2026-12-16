# Voice lines: the full script

Every spoken line in 2042, in the order the player hears it. Generate each one in ElevenLabs and save it as
**`<ID>.mp3`** in **`Assets/_Project/Resources/Voice/`** (for example `Assets/_Project/Resources/Voice/A1_03.mp3`). Code
will load each clip by its ID and show the line as a subtitle.

The lines tell the story, so a player who only listens still knows **where he is, what he wants and why he goes next**.
Cutscene numbers (CS 3 and so on) refer to [CUTSCENES.md](CUTSCENES.md). Where the two disagree on wording, **this
file wins**.

## The story in one paragraph

Ten years ago, war and a nuclear strike sent Subject 22 into a bunker. He climbs out to find his piece of land
**floating above the clouds**. The radio is his only hope of reaching anyone, so he hunts for batteries (the clock in the
dead town), repairs the antenna, and finally hears a voice and an SOS in Morse before the radio dies again. He follows
the trail of another survivor into the cave (dead), beats the bear, and crosses the lake (the crocodile takes his boat
and food). On the mountain, in the church bunker, he finds a dead girl, and the batteries he needs. He goes home, but a
storm floods the cave and **his bunker: the radio is gone, and he is alone.** He buries the girl, and from the
mountain pond he sees **a lighthouse on a second island**. He climbs down the waterfall, crosses the bridge and climbs
the lighthouse. Through binoculars he sees a **third floating island with a blinking light**. The lamp is dead, so he
smashes it, builds a fire pit from wood and scrap, and lights a fire as a signal. The first night: no answer. The
second: a light blinks back, and **a helicopter rises out of the clouds**. After the credits, a lab: it was all a test,
and they'll run it again.

## Voices

| Voice | Who | ElevenLabs voice to look for |
|---|---|---|
| **HERO** | Subject 22, about 40, ten years alone in a bunker | Male, low, a little rough and tired; calm and practical. Not a movie-trailer voice. Same voice for every line. |
| **RADIO** | A voice from far away, on the radio | Any adult voice; add heavy radio crackle and EQ after generating (or ask ElevenLabs for "through a broken radio"). |
| **OFFICIAL** | Post-credits: high-ranking official in a coat | Male or female, 50s, cold, quiet authority |
| **SCIENTIST** | Post-credits: scientist at a console | Neutral, flat, matter-of-fact |

**Tone (GDD rule):** grounded, gritty, practical. Short sentences. He swears when it fits, but no jokes or
heroic one-liners. Most lines are him **talking to himself**, so record them quieter and closer than speech to
another person.

**Delivery tags:** the *Delivery* column uses ElevenLabs v3 audio tags such as `[sighs]` or `[whispering]`. Paste the
line with its tags into a v3 voice. On an older model, leave the tags out and use the *Delivery* notes as direction.
`...` is a pause; `—` is a cut-off.

---

## Act I: Awakening (the bunker, the edge, the dead town)

| ID | When it plays | Line | Delivery |
|---|---|---|---|
| A1_01 | First look at the war radio (it's the first objective) | "The radio. Let's see if anyone's still out there." | quiet, to himself |
| A1_02 | Turning the radio knobs (static) | "Hello? This is... hello? Anyone copy?" | hopeful, rusty voice, unused for years |
| A1_03 | The radio stays dead | "Shit... damn it, why isn't this working? ...Probably the batteries died." | `[frustrated]` then `[sighs]` |
| A1_04 | Right after A1_03 (sets the next objective: go outside) | "Almost ten years down here. Time to see what's left outside." | `[exhales]` resolved |
| A1_05 | Optional: eating a can of food in the bunker | "Still tastes like tin." | dry, mouth half full |
| A1_06 | CS 3: hatch opens into blinding light | "Agh— damn, that's bright." | `[groans]` squinting |
| A1_07 | CS 3: the view clears over the ruins | "What the hell happened out here?" | slow, shocked |
| A1_08 | The hatch shuts behind him on its own | "...Guess I'm knocking next time." | dry, flat |
| A1_09 | CS 4: at the cliff edge | "What the hell happened? Am I floating? I can't see anything beyond the clouds... am I on top of a mountain?" | `[disbelief]`, quieter as he goes |
| A1_10 | After A1_09 (objective: find new batteries) | "Okay. Think. The radio needs power. There were houses down that way... maybe something's left." | `[deep breath]` steadying himself |
| A1_11 | Entering the abandoned town | "Hello? ...Anyone?" | calling out, then lower |
| A1_12 | First sight of the mutated dog | "That's no dog. Not anymore." | `[whispering]` tense |
| A1_13 | The dog's green smoke hurts him (first time) | "Its breath... it's burning me. Keep your distance." | pained, quick |
| A1_14 | The dog is dead (objective: loot the box) | "Rest easy, boy. You didn't ask for this." | `[panting]` then soft |
| A1_15 | Prying the metal box: the rusty knife snaps | "Aah, shit. The knife broke trying to open the box." | `[grunts]` effort, then annoyed |
| A1_16 | Taking the machete from the box | "A machete. Now that's a blade." | quietly pleased |
| A1_17 | Looking at the buildings (objective: search them) | "If there's power anywhere in this town, it's inside one of these." | practical |
| A1_18 | Rat jump-scare | "Shit! ...Just rats. Just rats." | `[gasps]` then `[nervous laugh]` |
| A1_19 | Hears the ticking (CS 5) | "Tick... tick... Is that a clock?" | `[whispering]` curious |
| A1_20 | CS 5: sees it | "A clock. Still running, after ten years?" | slow realisation |
| A1_21 | CS 6: picks it up, reads it | "One in the afternoon. I've got time to get back before dark." | casual, tossing it aside |
| A1_22 | CS 6: stops dead, walks back | "Wait... how is that thing even running? ...There's a battery in it." | `[pause]` then sharp |
| A1_23 | Takes the 2 batteries from the black box | "Two batteries. Still good. That's what I came for. Let's go home." | relieved |
| A1_24 | Fits the batteries; the radio only hisses | "Come on, come on... ...Still nothing. Signal must be dead." | hopeful, then flat |
| A1_25 | Going to bed (end of Act I) | "Ohh, come on... Let's see what happens in the morning." | `[sighs]` tired |

## Act II: Signs of life (the antenna, the camp)

| ID | When it plays | Line | Delivery |
|---|---|---|---|
| A2_01 | Waking to the alarm | "Power's fine. So it's the antenna. I need wire, and scrap to patch it." | groggy, then working it out |
| A2_02 | Entering the abandoned camp | "Hello? Anyone out here?" | calling, careful |
| A2_03 | First sight of the white wolf | "Easy... easy..." | `[whispering]` |
| A2_04 | The wolf is dead | "Damn thing nearly had me." | `[panting]` |
| A2_05 | Finds the body at the camp | "Poor bastard. Been here a while." | quiet, grim |
| A2_06 | Inspects the blood stains | "Is this blood? ...It's not that old. So there are other people on this island. I need to find them." | slow, then determined |
| A2_07 | Takes the rusty sword | "Rusty, but it'll cut." | testing the weight |
| A2_08 | Has enough wire and scrap | "That's enough to fix the antenna. Back to the bunker." | practical |
| A2_09 | Repairs the antenna, tests the radio: dead | "Antenna's fixed. Radio's still dead. ...Tomorrow." | `[sighs]` |

## Act III: The voice, the cave and the bear

| ID | Voice | When it plays | Line | Delivery |
|---|---|---|---|---|
| A3_01 | RADIO | Wakes to static (CS 7) | "...hello... hello... anyone..." | broken by static |
| A3_02 | HERO | Rushes to the radio | "I'm here! I'm here— can you hear me?" | `[shouting]` desperate |
| A3_03 | RADIO | Before the Morse beeps | "...if anyone can hear this... ...try again at dawn..." | fading |
| A3_04 | HERO | The Morse starts (minigame) | "Morse. ...Okay. Dot, dash... write it down." | focused, quick |
| A3_05 | HERO | Decodes it | "S... O... S. Someone's out there. And they're in trouble." | slow, then grave |
| A3_06 | HERO | The radio dies again | "No, no, stay on— damn it! Dead again." | `[angry]` |
| A3_07 | HERO | Objective: pack the bag (torch and food now lootable) | "That blood at the camp led into the woods. If someone's alive, that's where they went. Torch, food, sword." | resolved, packing |
| A3_08 | HERO | At the radioactive green pond | "Don't touch the water. Stones only." | careful |
| A3_09 | HERO | Picks up the unlit fire torch at the cave mouth | "A torch. No way to light it... yet." | |
| A3_10 | HERO | Turns on the electric torch inside | "Blood trail. Someone came in here hurt." | `[whispering]` |
| A3_11 | HERO | Finds the corpse in the cave | "This must be the guy from the camp... whoever got him wasn't human." | grim, quiet |
| A3_12 | HERO | Takes the lighter from the corpse | "A lighter. Thanks, friend." | soft |
| A3_13 | HERO | Dry wood blocks the way | "Dry wood. It'll burn." | |
| A3_14 | HERO | The wood is burned through | "That did it. The gap behind is low... I'll have to crawl." | |
| A3_15 | HERO | The electric torch dies near the exit | "No— come on. Battery's gone." | frustrated |
| A3_16 | HERO | A roar echoes ahead | "...What the hell was that?" | `[whispering]` scared |
| A3_17 | HERO | Lights the fire torch | "Fire it is." | grim |
| A3_18 | HERO | CS 8: the bear lands in front of him | "Oh shit." | `[gasps]` |
| A3_19 | HERO | The bear is dead | "Still breathing. ...Barely." | `[heavy breathing]` |
| A3_20 | HERO | Reaches the cave-exit campsite | "Someone camped here once. I'll rest a while." | exhausted |

## Act IV: The lake, the mountain and the church bunker

| ID | When it plays | Line | Delivery |
|---|---|---|---|
| A4_01 | Sees the boat at the lake | "A boat. No paddles though." | |
| A4_02 | Objective: craft paddles at the camp | "Some wood and tape, I can make a paddle." | practical |
| A4_03 | Crafts the paddle | "That'll row." | |
| A4_04 | Rowing out on the dark lake (there is no fog) | "Dark water. Keep rowing." | uneasy, low |
| A4_05 | CS 9: the boat hits something | "What was— " | cut off |
| A4_06 | CS 9: the crocodile smashes the boat | "Shit! The boat!" | `[shouting]` |
| A4_07 | In the water after the attack | "Lost the paddle... the food... Swim. Just swim!" | `[panting]` panicked |
| A4_08 | Crawls onto the shore (18% health) | "Made it... barely. Two cans left. Make them count." | `[coughing]` exhausted |
| A4_09 | Finds the corpse with the bow on the shore | "Another one. ...He had a bow. Sorry, friend, I need it more than you now." | quiet |
| A4_10 | Takes the bow and arrows | "Ten arrows. Don't waste them." | |
| A4_11 | Looks up at the mountain | "The only way is up." | `[sighs]` |
| A4_12 | First eagle fight (middle) | "Go away, dammit!" | `[shouting]` |
| A4_13 | Second eagle fight (middle) | "So annoying!" | `[frustrated]` |
| A4_14 | Reaches the church | "A church. Up here?" | wonder |
| A4_15 | Finds the connecting cables in the church | "Cables. Long enough to run power somewhere." | |
| A4_16 | Sees the generator (not an objective) | "A generator. No line running from it... I'd better see what it's meant to power first." | thinking |
| A4_17 | CS 10: opens the church bunker hatch | "Hello? Anyone inside?" | calling down |
| A4_18 | CS 10: the smell | "What is that bad smell?" | `[coughs]` covering nose |
| A4_19 | CS 10: sees the dead girl | "Damn... too late." | `[sighs]` heavy |
| A4_20 | Finds the fuse box in the dark | "Fuse box. Wire it up, start the generator, and this place has light." | practical |
| A4_21 | Wires the cables to the fuse box | "That's this end. Now the generator." | |
| A4_22 | Starts the generator | "Come on... start. ...There we go." | effort, then relief |
| A4_23 | CS 11: switches on the fuse, the lights come on | "Lights. Finally." | quiet |
| A4_24 | Takes the batteries | "Batteries... and they're good. We can head home now. The radio gets another chance." | relieved, hopeful |
| A4_25 | Takes the crowbar | "A crowbar. That'll open a few doors." | |
| A4_26 | Fast travel tutorial (objective: fast travel to the cave-exit camp) | "Long way down. I'll make for the camp by the cave and rest there." | tired |

## Act V: The flood

| ID | When it plays | Line | Delivery |
|---|---|---|---|
| A5_01 | CS 12: rain starts at the cave-exit camp | "Great. Rain." | `[sighs]` |
| A5_02 | Objective: sleep till morning | "Nothing to do but wait it out. Sleep." | |
| A5_03 | Wakes; still raining | "Still pouring." | groggy |
| A5_04 | The cave is flooded | "The cave's flooded. ...Then I swim." | grim, deep breath |
| A5_05 | Out of the water on the far side | "Through. Almost home." | `[gasping]` |
| A5_06 | CS 13: opens his bunker's hatch | "Nooo! Everything's underwater... Oh shit, the radio!! I can't reach anyone. I'm stuck on this damn island... shit." | `[shouting]`, breaking at the end |
| A5_07 | After CS 13 (objective: fast travel to the church bunker) | "...The church bunker. It's all I've got left." | `[defeated]` quiet |
| A5_08 | CS 14: burying the girl | "Rest in peace." | soft |
| A5_09 | Lies down after the burial | "Tomorrow. ...Just get through tonight." | `[exhausted]` |

## Act VI: Toward the lighthouse

| ID | When it plays | Line | Delivery |
|---|---|---|---|
| A6_01 | Objective: bathe in the pond | "Ten years of dirt." | almost a laugh |
| A6_02 | CS 15: sees the lighthouse across the water | "Wait... is that a lighthouse? On another island. Someone built that. Maybe someone's still there." | wonder, then hope |
| A6_03 | Objective: pack and go down the waterfall | "Nothing keeping me here now. Down the waterfall." | resolved |
| A6_04 | Eagle on the waterfall descent | "Not you again!" | `[shouting]` |
| A6_05 | Finds the grappling hook | "A grappling hook. That'll get me down." | |
| A6_06 | Lands at the foot of the waterfall | "Down. Never doing that again." | `[panting]` |
| A6_07 | Sees the bridge to the second island | "A bridge. Somebody wanted people to cross." | |
| A6_08 | Bridge eagle is dead | "Last one, I hope." | |

## Act VII: The beacon (the new ending)

| ID | When it plays | Line | Delivery |
|---|---|---|---|
| A7_01 | Reaches the lighthouse gate | "Chained shut. ...That's what the crowbar's for." | |
| A7_02 | Throws the hook up the lighthouse | "Up we go." | effort |
| A7_03 | Picks up the binoculars on the gallery | "Binoculars." | curious |
| A7_04 | CS 16: sees the third island | "What is that? Is it an island? ...It's floating too... all of them are floating." | slow, awed |
| A7_05 | Looks through the binoculars: the far island | "Another island. Another lighthouse." | slow, awed |
| A7_06 | Tries the lighthouse lamp switch | "Come on, come on... nothing. It's dead." | |
| A7_07 | Smashes the dead lamp (CS 17) | "Useless!" | `[shouting]` rage |
| A7_08 | After the smash | "Smart. Really smart." | `[sighs]` bitter |
| A7_09 | The new plan | "A fire, then. A big one, up here, where they can see it." |  |
| A7_10 | Enough wood and scrap | "That's enough. Back up top." | |
| A7_11 | Builds the fire pit | "That'll hold a fire. Now wood to burn, and the lighter." |  |
| A7_12 | Lights the first fire | "Come on... burn." | `[whispering]` |
| A7_13 | Lights the first fire, watching the far island | "Come on... see it. Please see it." | `[whispering]` hopeful |
| A7_14 | No reply | "Nothing. No answer." | flat |
| A7_15 | The first fire burns out | "It's burned out. I can't... I need to rest." | `[defeated]` |
| A7_16 | Wakes at midnight | "Midnight. I can't just give up." | tired but stubborn |
| A7_17 | Lights the second fire | "Please. Please..." | `[whispering]` |
| A7_18 | A light blinks back | "Is that... a light?" | `[gasps]` |
| A7_19 | CS 18: the rotor sound grows | "...What's that sound?" | |
| A7_20 | CS 18: the helicopter rises from the clouds | "A helicopter..." | `[breathless]` |
| A7_21 | CS 18: the searchlight hits him | "Here! I'm here!" | `[shouting]` crying out |
| A7_22 | Pries the padlock off the lighthouse gate | "Come on... there." | effort |
| A7_23 | After A7_05 | "Someone's out there, signalling." | `[excited]` |
| A7_24 | Wakes in the morning on the gallery | "Morning." | tired |
| A7_25 | After A7_24 (objective: 60 wood and 50 scrap) | "Wood and scrap metal: enough for a fire pit they can't miss." |  |
| A7_26 | After A7_16 (objective: 20 more wood) | "More wood. One more try." |  |
| A7_27 | The far light answers | "There! It's blinking back!" | `[excited]` |
| A7_28 | After A7_27 | "I can't read it... I can't read Morse." | laughing, close to tears |
| A7_29 | The helicopter hovers by the gallery | "They saw it. They came." | `[breathless]` |
| A7_30 | After A7_29 | "I'm going home." | `[crying]` quiet |

## Post-credits: the lab (CS 20)

| ID | Voice | Line | Delivery |
|---|---|---|---|
| PC_01 | OFFICIAL | "What's the progress?" | cold, not looking up |
| PC_02 | SCIENTIST | "Subject 22 figured it out." | flat |
| PC_03 | OFFICIAL | "He's tougher than we thought. Run it again... but make it harder this time." | quiet, a slight smile |

---

## Short reactions (any time)

These play during normal play, not tied to a scene. Keep them under 2 seconds.

| ID | When it plays | Line |
|---|---|---|
| G_01 | Health below 30% | "I need to patch this up." |
| G_02 | Uses a bandage | "That'll hold." |
| G_03 | Stamina empty (hungry) | "Need to eat something." |
| G_04 | Eats | "Better." |
| G_05 | Swimming too long | "Can't stay afloat much longer..." |
| G_06 | Out of breath under water | `[gasps]` "Air—" |
| G_07 | Tries a locked door or box without the tool | "I need something to pry this open." |
| G_08 | Not enough materials to craft | "Not enough. I need more." |
| G_09 | Can't carry more | "Can't carry any more." |
| G_10 | Finds food or soft-drink cans | "Food. Still sealed." |
| G_11 | Finds a bandage on a floor | "A bandage. Lucky." |
| G_12 | Opens a gold (story) loot box | "This is what I was looking for." |
| G_13 | Rest at a campsite | "I'll rest here." |
| G_14 | Wakes up | "Morning already." |
| G_15 | Enters radioactive water | "This water's poison. Get out!" |
| G_16 | Finds a skeleton | "Whoever this was... they didn't make it." |
| G_17 | Arrow kills an eagle | "Got you." |
| G_18 | Gets hit hard | `[grunts]` |
| G_19 | Dies | `[pained groan]` |

## Checklist for adding the files

1. Generate each line with its voice and delivery; export MP3 (44.1 kHz).
2. Name it exactly by its ID: `A1_03.mp3`, `PC_02.mp3`. The game will look the clip up by name, so typos matter.
3. Put it in `Assets/_Project/Resources/Voice/` (create the folder). MP3s go through Git LFS automatically.
4. Changed a line's words when generating? Change it in this file too, because the subtitles come from here.
5. Not done yet: the code that plays the clips (a voice player keyed by ID that also shows the subtitle).
   The lines that already show as subtitles (`ScreenUI.Say`) should switch to these IDs.
