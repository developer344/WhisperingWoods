# Nightmare to Dream (Unity 6 VR, Meta Quest)

A VR game built from the team's game script: fall asleep in your bedroom, wake up in a nightmare forest, light your lantern with fireflies, break three curses with a wand, turn the nightmare into a dream, brew a waking potion, and wake up.

All art is generated in code: procedural meshes (trees with branches and leafy canopies, bushes, grass, rocks, standing stones, a timber-framed cottage, furniture, animals) and tileable textures (bark, wood, planks, stone, masonry, forest floor, leaves, plaster, fabric, metal, roof shingles, water, fur). Sounds are generated too, so the whole game runs before any hand-made art exists. Replace pieces as your art arrives.

## First-time setup (about 10 minutes)

1. **Open the project.** Unity Hub > **Add** > **Add project from disk** > choose this `NightmareToDream` folder. Open it with **6000.6.4f1**. The first import downloads packages and takes a few minutes.
   - If Unity asks to enable the new Input System backends and restart, click **Yes**.
2. **Import the XR rig.** Top menu **Nightmare to Dream > 1. Import XR rig (Starter Assets)**. Wait for compiling to finish.
3. **Turn on VR for Quest.** **Edit > Project Settings > XR Plug-in Management**:
   - **Android tab** (robot icon): tick **OpenXR**. If Android isn't listed, install *Android Build Support* for 6000.6.4f1 in Unity Hub.
   - Under **XR Plug-in Management > OpenXR**, Android tab: in **Enabled Interaction Profiles** add **Oculus Touch Controller Profile** (and **Meta Quest Touch Plus Controller Profile**). Under **OpenXR Feature Groups** tick **Meta Quest Support**.
   - **Project Validation**: click **Fix All** (it also sets the "Teleport" interaction layer).
4. **Build the scenes.** **Nightmare to Dream > 2. Build game scenes**. This creates `Scenes/Bedroom` and `Scenes/Forest` and adds them to the build.

## Test without a headset (on the Mac)

Quest Link doesn't run on macOS, so use the XR Interaction Simulator in the editor:

- **Edit > Project Settings > XR Plug-in Management > XR Interaction Toolkit** > tick **Use XR Interaction Simulator in scenes**.
- Open **Bedroom** and press **Play**. Move with WASD and the mouse; the simulator shows its own key help on screen.

Debug keys (editor only) for the body behaviours and for skipping ahead:

| Key | Does |
| --- | --- |
| Enter | Controller trigger (sleep in bed, stop the alarm) |
| Backspace | A/X button (accept a hint) |
| F1 | Catch all fireflies |
| F2 | Lift the next curse |
| F3 | Skip straight to the dream |
| F4 | Next season (dream) |
| F5 | Put all ingredients in the cauldron (dream) |
| F6 | Toggle crouch |
| F7 | Whistle / call |
| F8 | Shake controller |
| F9 | Toggle dancing |
| F10 | Cast the circle spell |
| F11 | Drink the potion |
| F12 | Toggle covering your ears/eyes |

## Build to the Quest

1. Put the Quest in developer mode and connect it with USB.
2. **File > Build Profiles > Android > Switch Platform**.
3. **Build And Run**. The first build takes a while.
4. Allow microphone access on the headset when asked (used for the whistle).

## How the game plays

**Act 1, Bedroom.** Read the note on the desk, walk to the bed, and lie down or press the trigger. The lamp goes off and the clock ticks into a heartbeat.

**Act 2, Nightmare forest.** Grab the fireflies (grip) to fill your lantern. Its light reveals a cottage. Point the lantern at the crow tree and crows burst out. From then on, footsteps follow you. Crouch behind a bush (or cover your ears) and all sound fades away. The locked cottage door says to lift three curses. Take the wand from the stand next to the door. Draw a big circle in the air at each cursed place: the river bridge, the hollow tree and the stone circle. If you're stuck for 75 s, the game offers a hint (A/X).

**Act 3, Dream.** The forest turns bright, Frutiger Aero style, and the cottage opens. Crouch or sit still to meditate and change the season; each ingredient appears in one season only. Bring the frost flower, golden leaf and morning dew to the cauldron, drink the potion, and walk through the glowing back door to wake up. You're back in the bedroom in the morning, with a firefly jar on the desk.

### Matching behaviours (same body movement, different world)

| Body movement | Nightmare | Dream |
| --- | --- | --- |
| Whistle with a hand at your mouth | Calls the monster: footsteps come closer, animals stare | Calls the animals to you |
| Crouch | Hide behind a bush; all sounds fade | Meditate; the season changes |
| Shake the controller | Wakes the sleepy fireflies in the lantern | Levitates the rock you point at |
| Dance (both hands moving) | Branches grow toward you, a drone gets louder | The forest dances with you |
| Draw a circle with the wand | Breaks a curse | Blows a bubble you can pop |

## Where things are

- `Assets/NightmareToDream/Scripts` – one script per mechanic. Start with `GameFlow.cs` (forest story), `BedroomFlow.cs`, `PlayerRig.cs` (body detection thresholds) and `BodyBehaviours.cs`.
- `Assets/NightmareToDream/Editor/NightmareBuilder.cs` – builds the scenes. Running **2. Build game scenes** again overwrites both scenes, so once you start hand-editing a scene, don't rebuild it.
- `Assets/NightmareToDream/Resources/NTDMaterials` – the materials. `Lit`, `Glow` and `Transparent` are plain; the others (Bark, Wood, Stone, Ground...) use the `NTD/Surface` shader.
- `Assets/NightmareToDream/Shaders/NTDSurface.shader` – projects each texture onto the mesh from three sides at real-world size, so meshes need no UVs. Its albedo maps are centred on mid grey, so the nightmare and dream colours set on each object (`Themeable`) stay as tuned.
- `Assets/NightmareToDream/Textures` – generated textures (`Editor/TextureGen.cs`). Edit the generators and run **Nightmare to Dream > Regenerate textures**, or drop in your own textures with the same names.
- `Assets/NightmareToDream/Generated` – meshes made by the scene builder from `Scripts/MeshFactory.cs`. They're recreated on every scene build.
- `ProceduralAudio.cs` – all sounds are generated in code. Swap in real AudioClips when you have them.

**Your body.** You play as a witch: look down to see your robe, belt and pointed boots, and your hands (long dark nails, bell sleeves) follow the controllers. The fingers curl with the grip and trigger. Select **Game Systems > Witch Avatar** to change the colours, hide the body or hands, or nudge **Wrist Offset** if the hands sit off the controllers on your headset.

Tuning: select **Game Systems** in a scene and adjust the **Player Rig** values (crouch ratio, shake threshold, dance threshold, whistle loudness) on the headset.
