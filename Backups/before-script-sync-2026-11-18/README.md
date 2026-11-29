# The Whispering Woods (Unity 6 VR, Meta Quest)

An apprentice at a magic academy dreams of the Whispering Woods the night before the Wand Ceremony: first through fear (VS1, the nightmare self), then without it (VS2, the dream self). **The woods never change. The player's body does.**

All art and sound are generated in code (meshes, textures, animals, music box waltz), so the whole experience runs before any hand-made assets exist.

## Setup

1. Open the project in Unity **6000.6.4f1**.
2. If you haven't already: **Nightmare to Dream > 1. Import XR rig (Starter Assets)**, then the XR Plug-in Management steps (Android tab: OpenXR, Meta Quest Support, Oculus Touch controller profile, Project Validation > Fix All).
3. **Nightmare to Dream > 2. Build game scenes.** This builds `Scenes/TowerRoom` and `Scenes/WhisperingWoods` and puts them in the build. Running it again overwrites both scenes.
4. Press **Play** in **TowerRoom**.

The old Bedroom/Forest scenes and the old-story scripts were moved to `Backups/before-whispering-woods-2026-11-12/`.

## The two Virtual Subjectivenesses

The switch happens at the Shrine of Courage, inside a white flash (`WorldState.cs`).

**Mappings** (physical interface to logical interface)

| | VS1 nightmare self | VS2 dream self |
| --- | --- | --- |
| Joystick tilt to movement | Slow and heavy, 1 m/s | Fast and light, 3 m/s |
| Joystick push to teleport | Off | On |
| Real head height to eye height | 15 cm lower: the woods loom | 15 cm higher: you feel light |
| Reach to grab | Arm's length only | Distance grab: things fly to your hand |

**Behaviours** (same body action, different result)

| Body action | VS1 | VS2 |
| --- | --- | --- |
| Shake the wand | Wakes the sleepy glowflies | *Levitara*: what the wand points at floats |
| Crouch | Hide: every sound disappears | Meditate: winter turns to spring at the lake |
| Whistle with a hand at the mouth | Calls the hoofbeats closer | Calls the animals, who lead the way |
| Dance | The music box stutters, branches reach for you | The woods dance with you |
| Touch a tree or stone | Cold jolt in the controller, wand dims | Branches bloom, stones chime |
| Point the wand at Pip + trigger | Nothing | Pip shows your spells |

**Felt body:** smoky, barely visible hands vs glowing hands with sparkle trails; your own breathing and a heartbeat that thumps in both controllers (faster as the hoofbeats close in) vs silence; muffled hearing vs open; tunnel vision and dark, cold light vs a full view.

**Comfort rule:** the head always maps 1:1. Eye height changes only while the screen is hidden.

## The story

- **Tower room:** Pip lands on the windowsill. Take the wand from the nightstand, lie down (or pull the trigger by the bed). The candles go out one by one.
- **Act 1 (VS1):** catch 5 glowflies with the wand tip (or a hand), shake the fading wand (**Rune of Light**), find the fallen tree, the shrine and the frozen lake. A broken waltz, then hoofbeats. Crouch behind a tree or bush for 5 s (**Rune of Stillness**). Whistle to call it: a shadow with pale eyes bows and leaves (**Rune of Courage**). Touch the wand to the shrine.
- **Act 2 (VS2):** whistle to call the animals, Levitara the fallen tree, sit still at the lake until spring raises the stepping stones, dance in the Moon Clearing until the waltz ends. The unicorn touches your wand (permanent glow, a cloak of starlight).
- **Morning:** back in the tower; the jar now holds a glowfly.

## Testing in the editor

Turn on **Project Settings > XR Plug-in Management > XR Interaction Toolkit > Use XR Interaction Simulator in scenes**.

| Key | Does |
| --- | --- |
| Enter | Trigger (sleep, ask Pip) |
| Backspace | A/X button |
| F1 | Catch the glowflies |
| F2 | Next story step |
| F3 | Skip straight to the dream self |
| F4 | Spring at the lake |
| F5 | Wand Ceremony |
| F6 / F7 / F8 / F9 / F12 | Crouch / whistle / shake / dance / cover head |
| F11 | Wake up |

Tune body detection on the headset: select **Game Systems** and adjust **Player Rig** (crouch ratio, shake, dance, whistle loudness) and **World State** (speeds, eye offsets, tunnel vision, muffled hearing).

## Where things are

- `WorldState.cs`: the VS controller (mappings + felt body).
- `WoodsFlow.cs` / `TowerFlow.cs`: the story.
- `BodyBehaviours.cs`, `Wand.cs`, `HideController.cs`, `FrozenLake.cs`, `TouchReactive.cs`, `Pip.cs`: the paired behaviours.
- `Editor/WhisperingWoodsBuilder.cs`: builds both scenes. `Editor/NightmareBuilder.cs`: menu, materials, helpers.
