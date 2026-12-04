# Whispering Woods: From nightmare to dream (Project Delivery)

4 December 2026

## About the project

Whispering Woods: From nightmare to dream is a VR experience built in Unity for Meta Quest, made for the Virtual Subjectivenesses course. An apprentice at a magic academy is anxious about tomorrow's Wand Ceremony and dreams of the Whispering Woods. The player lives the same woods twice: first as the nightmare self (VS1), then as the dream self (VS2). The woods never change; the player's body does: walking speed, jump height, eye height, teleport and controller vibration all differ between the two selves.

## Team

- Sarah Müller
- Saranne van der Linde
- Ximena Sanchez
- Ioannis Georgopoulos
- Sophia van Swaay

## Source code

The full Unity project is on GitHub: [github.com/developer344/WhisperingWoods](https://github.com/developer344/WhisperingWoods). The delivered version is the latest commit on `main` (95e9148, 4 December 2026).

- `Assets/NightmareToDream/Scripts`: the game code (C#)
- `Assets/NightmareToDream/Scenes`: the two scenes, TowerRoom and WhisperingWoods
- `README.md`: the design and how each part of the experience works
- `STORYLINE.md`: the full storyline, scene by scene

## How to run it

1. Open the project in Unity 6000.6.4f1.
2. Connect a Meta Quest headset and switch the build platform to Android.
3. Build and run. The build starts in TowerRoom (the tutorial) and moves on to WhisperingWoods when the player falls asleep.

The project uses the Meta XR SDK 209.0.0, the XR Interaction Toolkit 3.6.1 and OpenXR 1.18.0. Unity installs them from the package manifest when the project is first opened.
