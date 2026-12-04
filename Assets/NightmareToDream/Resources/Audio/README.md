# Sound files

Drop a sound file here (WAV, 48 kHz, 24 bit) named **exactly** as below, without the extension in the name check: `Wind.wav`, `Step_Nightmare.wav`. The game uses it instead of the sound generated in code. Any name without a file keeps the old generated sound, so files can be added one by one.

Unity rules: mono for anything marked 3D (Unity places it in space); loops must loop cleanly (cut at zero crossings, no click at the edge). In Unity's import settings, set long loops (ambiences, music) to *Streaming* and short sounds to *Decompress On Load*.

**The nightmare filters everything.** In the nightmare, a low-pass filter on the player's head cuts all sound above 2500 Hz (`WorldState.nightmareLowPass`), and hiding in a bush turns the whole game down. Design nightmare sounds knowing this, or raise that value in the Woods scene.

## A. Replace a generated sound (same name, every use)

| File | Where it plays | How | Note |
| --- | --- | --- | --- |
| `Crackle` | Tower: fireplace | loop, 2D | dies away when you fall asleep |
| `Wind` | Tower: wind outside | loop, 2D | very quiet |
| `Heartbeat` | Falling asleep; nightmare, louder with fear | loop, 2D | **exactly 1 s, one lub-dub**: the code sets the pulse by pitch (BPM / 60) |
| `Breathing` | Nightmare, louder and faster with fear | loop, 2D | code pitch 0.9–1.25 |
| `Calm` | Frozen lake meditation, grows with progress | loop, 3D | |
| `IceCrack` | Frozen lake creaks; ice breaking | one-shot, 3D | code pitch 0.8–1.2 |
| `Stream` | River after the thaw | loop, 3D | |
| `Birdsong` | Birds at the lake after the thaw | loop, 3D | the dream bed has its own slot, `AMB_Dream` |
| `Bloom` | Buds during the thaw | one-shot, 3D | code pitch 0.9–1.25 |
| `Splash` | End of the thaw | one-shot, 3D | code pitch 0.6 |
| `Waltz` | Music box (nightmare: stutters, pitch ~0.84 with wobble) | loop, 3D | **100 BPM, 3/4**: trees sway to `DreamBpm` |
| `DreamWaltz` | Music box in the dream (almost 2D); dance practice in the tower | loop | **100 BPM, 3/4** |
| `Hoot` | Owls | one-shot, 3D | Pip's own hoot: `Pip_Arrive` |
| `Yip` | Fox; nightmare cries from bushes (slowed to ~0.5) | one-shot, 3D | |
| `Snort` | Deer; nightmare cries from bushes | one-shot, 3D | unicorn has its own slots |
| `Chirp` | Small birds; nightmare cries from bushes | one-shot, 3D | Pip has its own slots |
| `Pop` | Candles going out | one-shot, 3D | |

## B. One file per use (slots)

These used to share one generated sound. Each now has its own file name. A slot file plays at its own pitch, except where marked *keeps code pitch* (the code raises the pitch on purpose).

| File | What happens | How |
| --- | --- | --- |
| `AMB_Dream` | Dream woods bed (was `Birdsong`, 7 s) | loop, 2D, rises with the change to dream |
| `AMB_Nightmare` | **New.** Nightmare woods bed (there was none) | loop, 2D, fades out with the change to dream; volume in `WorldState.nightmareAmbience` |
| `Step_Nightmare` | Player steps, nightmare (heavy, also a thud in the hands) | one-shot, 2D |
| `Step_Dream` | Player steps, dream (light, very quiet) | one-shot, 2D |
| `Bush_Rustle` | A bush shakes: something hides in it (both worlds) | one-shot, 3D |
| `Stalker_Hoof` | The hoofbeats that hunt you in the nightmare (pairs of hits, closer with fear) | one-shot, 3D |
| `Glowfly_Catch` | A glowfly touches the wand tip (1 to 5) | one-shot, 2D, *keeps code pitch*: rises with each one |
| `Glowfly_Palm` | A glowfly lands in your palm | one-shot, 2D |
| `Wand_Wake` | Shaking the wand wakes it | one-shot, 2D |
| `Rune_Collect` | A rune goes into the wand (1 to 3) | one-shot, 2D, *keeps code pitch* |
| `Rune_Place` | A rune fills a hollow in the shrine (1 to 3) | one-shot, 3D, *keeps code pitch* |
| `Badge_Earned` | Badge earned (replaces the three-chime fanfare) | one-shot, 2D |
| `Transition_ToDream` | White flash: nightmare becomes dream | one-shot, 2D |
| `TrueWizard` | Final badge, after the unicorn's blessing | one-shot, 2D |
| `Levitate_Up` | Levitara works: object rises | one-shot, 3D |
| `Levitate_Tree` | Levitara on the fallen tree: it lifts and floats aside | one-shot, 3D |
| `Tree_Land` | The tree lands in its new place | one-shot, 3D |
| `Levitate_Fail` | Nightmare: too heavy, the object shudders | one-shot, 3D |
| `Levitate_Fail_Drop` | Nightmare: it drops back with a thud | one-shot, 3D |
| `Touch_Tree_Nightmare` | Nightmare: touching a tree or stone (cold jolt, wand dims) | one-shot, 3D |
| `Touch_Tree_Dream` | Dream: touching a tree, it blooms | one-shot, 3D |
| `Touch_Stone` | Dream: touching a stone, it chimes | one-shot, 3D |
| `Lake_Thaw` | The frozen lake breaks into spring | one-shot, 2D |
| `Dance_Nightmare` | Dancing in the nightmare (branches reach for you) | loop, 2D, fades in while dancing |
| `Spell_Shake` | Tower practice: shake | one-shot, 2D |
| `Spell_Success` | Tower practice: a spell done right | one-shot, 2D |
| `Guide_Appear` | The glowing figure appears to show a move | one-shot, 2D |
| `Pip_Arrive` | Pip lands next to you in the tower and hoots | one-shot, 3D |
| `Pip_Speak` | Each line Pip says | one-shot, 3D (make 1 file; the code no longer varies it) |
| `Pip_Hint` | Each hint | one-shot, 3D |
| `Pip_Whistle_1`, `Pip_Whistle_2` | Pip shows the whistle: two notes | one-shot, 3D |
| `Call_Dream` | Dream: your call is answered | one-shot, 2D |
| `Unicorn_Hoof` | Unicorn steps and dance beats | one-shot, 3D |
| `Unicorn_Snort` | Unicorn snorts as it comes into the clearing | one-shot, 3D |
| `Unicorn_Shadow_Snort`, `Unicorn_Shadow_Snort2`, `Unicorn_Shadow_Breath` | Nightmare: the dark shape in the fog (it is the unicorn) | one-shot, 3D |

## C. New, only if the file exists

| File | What happens | How |
| --- | --- | --- |
| `Heartbeat_Fear` | Nightmare: a second heartbeat that crossfades in as fear rises (calm `Heartbeat` fades out) | loop, 2D, **exactly 1 s**, same rules as `Heartbeat` |
| `<slot>_1` … `<slot>_8` | Variants: for `Step_Nightmare`, `Step_Dream`, `Stalker_Hoof` (and any one-shot slot) the game picks one at random, never the same twice in a row | one-shot |
| `Whistle_Nightmare` | Your own whistle in the nightmare (hand at mouth) | one-shot, 2D |
| `Whistle_Dream` | Your own whistle in the dream | one-shot, 2D |
| `Grab` | Grabbing anything | one-shot, 2D |
| `Release` | Letting go | one-shot, 2D |
| `Teleport` | Landing a hop (dream only) | one-shot, 2D |
