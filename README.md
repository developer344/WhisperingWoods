# The Whispering Woods (Unity 6 VR, Meta Quest)

An apprentice at a magic academy is so anxious about tomorrow's Wand Ceremony that the night before, they dream of the Whispering Woods. The dream comes from that worry; it isn't a test to pass before the ceremony. It is lived first through fear (VS1, the nightmare self), then without it (VS2, the dream self). **The woods never change. The player's body does.**

All art and sound are generated in code (meshes, textures, animals, music box waltz), so the whole experience runs before any hand-made assets exist.

## Setup

1. Open the project in Unity **6000.6.4f1**.
2. If you haven't already: **Whispering Woods > 1. Import XR rig (Starter Assets)**, then the XR Plug-in Management steps (Android tab: OpenXR, Meta Quest Support, Oculus Touch controller profile, Project Validation > Fix All).
3. **Whispering Woods > 2. Build game scenes.** This builds `Scenes/TowerRoom` and `Scenes/WhisperingWoods` and puts them in the build. Running it again overwrites both scenes. It also sets the app's name, company and icon (Pip on a crescent moon, night turning to dawn; `Editor/AppIdentity.cs`, or on its own via **Whispering Woods > Apply app name and icon**).
4. Press **Play** in **TowerRoom**.

The old Bedroom/Forest scenes and the old-story scripts were moved to `Backups/before-whispering-woods-2026-11-12/`.

## The two Virtual Subjectivenesses

The switch happens at the Shrine of Courage, inside a white flash (`WorldState.cs`).

**Movement mappings** (physical interface → logical interface → what the player should feel)

| Physical input | VS1 nightmare self | VS2 dream self | Felt meaning |
| --- | --- | --- | --- |
| Left stick tilt → walking speed | 1 m/s | 3 m/s | fear drags; confidence carries you |
| Right stick push → teleport | off | on: aim, let go, you're there | every step earned vs going where you look |
| Right stick side → turning | 30° steps, slow to repeat | 45° steps, quick | stiff vs nimble |
| A button → jump height | 0.45 m, barely lifts | 1.6 m, floaty | heavy vs weightless |
| Your steps → footfalls | short heavy strides, a thud in both hands | long soft strides, silent hands | you feel your own weight |
| Real head height → eye height | 15 cm lower: the woods loom | 15 cm higher: you see far | small vs tall |

**Behaviour mappings** (same body action, different result)

| Body action | VS1 nightmare self | VS2 dream self | Felt meaning |
| --- | --- | --- | --- |
| Touch with the wand tip | catches glowflies, places runes | (the same) | the wand tip is your hand of magic |
| Shake the wand | wakes the sleepy glowflies | *Levitara*: what you point at floats | holding on to light vs moving the world |
| Crouch and keep still | hide inside a bush: every sound disappears | meditate: winter turns to spring | stillness as escape vs stillness as power |
| Whistle, hand at the mouth | calls the thing that hunts you | calls the animals, who lead the way | calling danger vs calling friends |
| Dance | the music box stutters, branches reach for you | the woods dance with you, flowers open | the woods resist vs join you |
| Touch a tree or stone | cold jolt in the controller, the wand dims | branches bloom, stones chime | the world bites vs answers |
| Point the wand at Pip + trigger | nothing (Pip is far and flickering) | Pip shows your spells | alone vs accompanied |

**Felt body:** smoky, barely visible hands vs glowing hands with sparkle trails; your own breathing and a heartbeat that thumps in both controllers (faster as the hoofbeats close in) vs silence; muffled hearing vs open; tunnel vision and dark, cold light vs a full view.

**From our design model to the player's experience.** We think in "VS1/VS2" and "mappings"; the player should never need those words, only feel them and be able to name them:
- **Said once, plainly, then felt.** Play-testers found "nightmare vs dream" unclear (it read as night vs day), so the premise is now said once in the tower, on a "Nightmare to Dream" card: you're anxious about tomorrow's Wand Ceremony, and worries turn dreams into nightmares, where you're slow, small, and some spells won't work; face your fears and the same woods become a dream. Pip adds that some of the spells you're practising won't work in the nightmare, and that's how you'll know you're dreaming.
- **Felt by trying.** In the nightmare, after the first rune, Pip asks you to lift the fallen tree like the spellbook. It shudders, groans and drops back: too heavy. Anything you try to lift in the nightmare does the same, and pushing the stick to hop says once that your feet are too heavy. In the dream, the same tree is the first thing Pip sends you back to ("Too heavy in the nightmare… but now?").
- **Side by side at the change.** When the dream begins, a "What changed" card puts the two selves next to each other in things you have just felt: slow, small, no hopping, the tree wouldn't budge / quick, tall, you can hop, and that tree? Try it!
- **A name for the self you're in.** The card on the left wrist, above the badges, says which self you are and what that body can do, in the player's words ("heavy, slow steps · low jumps · small: the woods loom · no teleport"). It flips at the change.
- **Same gesture, two meanings.** The tower teaches each gesture with a neutral meaning ("a whistle calls things to you. Careful what you call!"). The woods then show what the same gesture means for the self you are.
- **The same place.** Nothing in the woods is rebuilt for the dream: same trees, same path, same signs, now readable in daylight. The sign says it: "Same woods. A different you."

**Comfort rule:** the head always maps 1:1. Eye height changes only while the screen is hidden.

## The story

- **Tower room (onboarding):** Pip lands on the windowsill and says who it is: the academy owl, your guide tonight (its wings flutter and it glows each time it speaks, and its messages are labelled "Pip the owl"). Then the story on one card: tomorrow is your Wand Ceremony and you're too nervous to sleep; worries turn dreams into nightmares; face your fears and the same woods become a dream. **Controls**, one at a time, each waiting until you try it, with a golden spark pulsing on the finger that rests on the button (thumb for the sticks and A/B/Y, middle finger for grip, index finger for the trigger): walk, turn, grab (take the wand), trigger ("squeeze it", never "pull" or "say yes"), jump, hop ("only in a dream"), hint. **Spell practice:** "in dreams you don't say spells, you do them, with your whole body"; every action that has a consequence in the dream, practised with what it does shown at once. A small glowing figure acts each one out, and the hint button shows it again:
  1. Touch a glowfly from Pip's jar with the wand tip: it flares.
  2. Shake the wand: it flares.
  3. Point at the spellbook (it lights up while aimed at, and stays "aimed" for a moment so the shake still counts) and shake: it **lifts**.
  4. Dance: the flower pots **bloom**.
  5. Crouch and keep still: the room goes quiet.
  6. Hand in front of the mouth, then whistle or blow ("fffff"): Pip flies to you. Once the hand is in place, a buzz and "That's it! Now whistle or blow" say what is still missing.

  Then **finding your way**, without spoilers: goals are on signs, glowing stones mark the path and Pip flies ahead, your wrist shows your badges and what you can do right now, and B/Y asks for a hint. Finally bed: the glowing "Zzz" and the trigger, only once the practice is over.
- **Act 1 (VS1):** Pip says you're in the nightmare, and a "Your goal" card says it once: turn the nightmare into a dream; the Shrine of Courage can do it once its three runes are back. Catch 5 glowflies with the wand tip (or a hand): the lit wand is the first rune (**Rune of Light**). Follow the trail to the Shrine of Courage: three empty rune slots, and the stone says three runes will lift the spell. Every rune has to be placed in the shrine (touch the moon disc with the wand) before the next challenge starts. After the first: Pip asks you to try lifting the fallen tree (it won't budge), then broken music, then hoofbeats; walk into the glowing bush and crouch for 5 s (**Rune of Stillness**), and place it. After the second: whistle to call what hunts you; a shadow with pale eyes bows and leaves (**Rune of Courage**). Place the third and the spell lifts.
- **Act 2 (VS2):** four dream trials, **in any order**: whistle to call the animals, Levitara the fallen tree, sit still on the river bank until spring raises the stepping stones, dance in the Moon Clearing. Nothing blocks the way in the dream: you can jump or hop over the fallen tree, and the frozen river can be walked across on the ice where the trail crosses it (until spring raises the stones). Hints and the glowing path follow the unfinished trial you are at, else the next one; the signs list all four. The Wand Ceremony starts in the clearing once all four are done. **Picking flowers (dream only; practised once in the tower):** in the tower, right after the dance makes the windowsill flowers bloom, a practice step asks you to pick the flower in the left pot with your free hand (grip; a golden spark marks the finger). That one flower can be picked before any dream (PickFlower.anyWorld); in the woods, every flower in the woods can be picked (the wild flowers everywhere, plus taller moon flowers around the music box's stump and by the trail near the shrine). Picking is our own (FlowerPicker), not an XR grab: press grip with either hand near a flower's stem or blossom (13 cm) and that hand takes it, held where you grabbed it; release grip and it drops. It works the same with the right hand while it holds the wand (an XR grab holds one thing per hand). In the tower, the wand stays in the right hand once taken, so both grips are free. In the nightmare they are closed buds that can't be taken; in the dream they open and the grip button picks them (let go and they drop into the grass). **The music box** falls silent when the nightmare lifts. Where its ballerina used to stand there is a little brass flower holder with a softly glowing ring: hold a picked flower to it and the flower is taken in, spins and bobs on the beat like a ballerina, and the waltz starts. The dance only counts (and the unicorn only comes out) while it plays. The dance: the trees sway to the waltz, the flowers open, and the unicorn steps out of the trees and dances along, its hoofbeats in time with the music. When the waltz ends, the unicorn touches your wand (permanent glow, a cloak of starlight).
- **Morning:** back in the tower; the jar now holds a glowfly.

**Controls:** left stick walk · right stick turn (in the dream, push it forward to hop) · grip grab · trigger use · A jump · **B or Y: ask Pip for a hint** · **X: next**, on every pop-up (the rest of a message, a status pill, a rune medallion, which flies straight to the wrist, and in the tower a practice step, which is skipped) · **hold the left Menu button: skip the tutorial** (only while the controls and spell practice run; a bar fills while it's held). It skips just that part: the story is never skipped, and afterwards you still get the "Finding your way" card, go to bed and press the trigger to sleep, wand in hand. The message card has a small footer saying so. In the editor: N = next, hold Tab = skip.

**Controller models:** the Meta Quest models are placed on the OpenXR grip pose with Meta's own conversion from its legacy controller pose (60° about X, offset (0, -0.0196, 0.046); WitchAvatar Controller Offset / Tilt). With Quest Link you can tune both in the Inspector during Play and see the change at once.

**Guidance (physical first, text on request):**
- **The path:** packed earth with small glowing edge stones runs from the start to the shrine, the fallen tree, the river crossing and the Moon Clearing. While a task waits somewhere, the stones between you and it pulse in a wave that runs toward it.
- **Cues in the world, one per task:**
  - Glowflies flutter toward a dark wand tip.
  - A golden thread runs from the wand tip to the next empty shrine slot, and the controller ticks faster as you get close.
  - When the hooves come, the nearest bush glows with soft moonlight and pale motes. It doesn't shake: play-testers expected a creature to jump out of a shaking bush. Bushes no longer rustle as you walk past in the nightmare.
  - Two pale eyes watch from the fog, and Pip whistles with its wing at its beak.
  - The bushes where the animals hide rustle and squeak.
  - The fallen tree shimmers, and the wand hums in a shaking rhythm when aimed at it (in the dream, and when Pip asks you to try it in the nightmare).
  - A glowing white circle on the river bank shows where to sit or crouch; a disc grows inside it as you keep still, and a calm chord breathes in and out (spring opens with soft bells, no more "pew pew").
  - Glowing steps around the music box light up in time with the music.
- **Pip tells the story; it never instructs unasked.** Everything that says what to do, where to go or how (and Pip's whistle demonstration) comes only when the player asks: B or Y. The little figure acts out the gesture, and Pip's hint gets more direct with each press. Pip's own lines are story only ("Shh… hooves! Something is hunting us…", "A fallen tree blocks our way… In the tower you lifted a spellbook. But here?").
- **No fourth wall after falling asleep.** In the dream every pop-up is story: Pip's lines, narration cards ("Your wand has gone dark…", "Your steps are light and quick now…") and the rune medallions (the rune's name and a line of story, no "badge earned" or counters). Only hints (B/Y, or pointing the wand at Pip in the dream) speak to the player about buttons and goals. The "X next" footer shows only in the tower tutorial; X still works in the dream.
- **Few pop-ups.** Badges pop quietly into their place on the left wrist with a chime and a buzz; only the three runes (Light, Stillness, Courage) and the last badge (True Wizard) are shown big in front of you, with "BADGE EARNED" and a fanfare. No counters or "well done" pills: the glowfly chimes rise in pitch, the wand brightens, the shrine lights its slots, and the dance has its progress bar.
- **The board, explicit:**
  - The shrine's sign lists the three runes. Each shows ? ? ? until the one before it is placed, then its riddle, then "found! touch the moon disc", then placed. A counter shows how many are placed.
  - Placing a rune says "Rune 1 of 3 placed · the next trial wakes".
  - The wand's three marks show it too: dark = still to find, pulsing blue = carried, steady gold = in the shrine.
  - The signs read like old carved woodland signs, in story words rather than checklists: the shrine's sign speaks as the shrine ("Bring back my three runes, and the nightmare will lift") and reveals each rune's riddle in turn; in the dream, the signs name "four wonders, in any order", and each fades to a softer italic ink once done. The ink follows the world so it always reads: pale letters on dark wood in the nightmare, dark letters on pale, sunlit wood in the dream (ObjectiveSign).

**Messages:** one card style for the whole game (TextMesh Pro, the Andika and Cinzel Decorative fonts, both under the SIL Open Font License, in Assets/NightmareToDream/Fonts). Each kind of message has its own colour accent and label: story lines in italics with no label, **PIP THE OWL** in gold, **HINT 1 OF 3** in blue, **PRACTICE** in green, goals in violet, and a small pill for counters. Messages are one or two short sentences, and there are as few as possible (play-testers found too many pop-ups: the tower intro is one Pip line and one story card, practice steps end with a chirp and a buzz rather than extra cards, and the woods intro, the shrine, the tree and the dream's start each say one thing once). The card is drawn over everything, so trees, bushes or walls can never hide it, and the nightmare's tunnel vision doesn't darken it. It looks like a little piece of magic: a midnight-violet card with a soft glow around the edge in the message's colour, a thin double border, twinkling stars at the corners (not on story lines) and the label in Cinzel's storybook capitals. It fades in and grows a touch when a message appears, and floats gently while you read (NTD/UICard shader, PromptUI). Messages stay up longer than before (3.5 s plus 10 readable characters a second; formatting tags don't count), because play-testers found they vanished too soon. The little glowing figure that acts out gestures is also drawn in front of the world (NTD/GlowOnTop: its depth is squeezed right in front of the eyes), so it never sinks into a wall or a bush. Badges join the row on your left sleeve (turn your wrist as if checking a watch); they are drawn with NTD/GlowOnTop too, so the coins never sink into your hand. Dancing (in the tower and in the Moon Clearing) shows a glowing progress bar low in your view once you start dancing on your own (never before); it shines while your dancing counts and fades a few seconds after you stop (ProgressBar).

**Pace:** the story waits for Pip to finish talking and for each badge to land before the next step, and every message stays up long enough to read. To speed it up or slow it down, change Story Pace on WoodsFlow and TowerFlow (1 = fast, 1.5 = default, 2 = slow).

**Controllers:** you see the real Quest controllers in the witch's hands (Touch Plus on Quest 3/3S, Quest 2 controllers on Quest 2), taken from the Meta XR SDK. If one sits a little off on the headset, adjust WitchAvatar > Controller Offset / Controller Tilt (and Wrist Offset / Hold Tilt for the hands). Untick Show Controllers to hide them. The hands fit themselves to the controller model: the palm moves out of it and each finger stops curling when it touches it (WitchAvatar > Fit Hands To Controller, Palm Clearance). On top of that, the hands always cover the controller they hold: every hand part also draws an invisible stencil mask (NTD/HandMask), and the controllers (NTD/ControllerMasked, same textures) are not drawn there, so a controller can never poke through the fingers or palm. There is no distance grab in either self: you grab only what your hand reaches.

**Solid world:** walls, trees, rocks, signs and the tower window block you, also when you walk or lean in your real room: the view stops at the surface and the rig slides back (HeadCollision, added automatically to Game Systems; tune Head Radius / Body Radius there). Low things (bed, desk, the fallen log) never push your head, so you can still lie down or lean over them. Bushes are the one thing you can walk into: that's where you hide (you see leaves all around you inside).

**Things to lift:** in the dream, Levitara (point the wand, then shake) lifts every rock and boulder, stump, fallen branch, mossy log and toadstool cluster, as well as the fallen tree. Anything liftable shimmers and the wand hums when you point at it. Small things fly high and spin; heavy ones rise slowly.

**The woods:** a thick mixed forest (broadleaf trees, spruces, saplings, a few dead trees) with ferns, toadstools that glow faintly in the nightmare, wild flowers, stumps and fallen branches. A frozen river winds across from wall to wall (its shape is in River.cs), with reeds and cherry trees on its banks and stepping stones under the ice where the trail crosses it. After spring you can only walk on the stones: each has its own collider (and can be teleported onto), invisible walls run along both sides of them, and there is no floor over the water.

**Performance:** the camera only draws as far as the fog lets you see (about 55 m in the nightmare, the full view in the dream). Small plants (layer *Detail*: grass, ferns, flowers, toadstools, reeds, small rocks) are drawn within 20 m in the nightmare and 32 m in the dream; bushes, big rocks, stumps and branches (layer *Props*) within 38 m and 60 m; small lights switch off beyond about 30 m. Plants only sway when you could see it. Tune it on **Game Systems > Render Distance**. The invisible walls are 22 m tall, so a teleport arc can't go over them.

**Textures:** all surfaces are generated in code at 1024 px with crevice shading, and the surface shader adds large-scale variation and close-up detail so tiling doesn't show (tune Macro / Detail on the materials in Resources/NTDMaterials). They regenerate on the next **2. Build game scenes**, or with **Whispering Woods > Regenerate textures**.

**Nightmare vision:** tunnel vision (you only see clearly in the middle), a dark filter and cold glitter in the air, all fading away as the dream arrives. Tune them on WorldState: Nightmare Clear Angle / Dark Angle (how narrow), Nightmare Dark Filter, Nightmare Glitter.

## Testing in the editor

Turn on **Project Settings > XR Plug-in Management > XR Interaction Toolkit > Use XR Interaction Simulator in scenes**.

| Key | Does |
| --- | --- |
| Enter | Trigger (sleep, ask Pip) |
| Backspace | A/X button |
| F1 | Catch the glowflies |
| F2 | Next story step |
| F3 | Skip straight to the dream self |
| F4 | Spring at the river |
| F5 | Wand Ceremony |
| F6 / F7 / F8 / F9 / F12 | Crouch / whistle / shake / dance / cover head |
| F11 | Wake up |
| H | Hint (B/Y) |

Tune body detection on the headset: select **Game Systems** and adjust **Player Rig** (crouch height ratio and drop, shake, dance, whistle loudness) and **World State** (speeds, eye offsets, tunnel vision, muffled hearing).

## Where things are

- `WorldState.cs`: the VS controller (mappings + felt body).
- `WoodsFlow.cs` / `TowerFlow.cs`: the story.
- `BodyBehaviours.cs`, `Wand.cs`, `HideController.cs`, `FrozenLake.cs`, `TouchReactive.cs`, `Pip.cs`: the paired behaviours.
- `Editor/WhisperingWoodsBuilder.cs`: builds both scenes. `Editor/NightmareBuilder.cs`: menu, materials, helpers.
