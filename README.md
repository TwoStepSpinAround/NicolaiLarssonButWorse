# Mini Project - But Worse Portal

<img src="Hand-in/Poster.png" alt="Portal But Worse poster" width="400">

<!-- Put the gameplay video here: edit this README on github.com, drag the video file into the editor
     where this comment is, and GitHub inserts a link that plays inline. Then delete this comment. -->

## Overview of the Game

The idea of the project is a 3D puzzle game in the vein of Valve's *Portal*. Like in Portal, the player goes through test chambers, arriving in one elevator and leaving in another. The "worse" part is that there is no portal gun. The player is a small orange box with eyes and instead of portals can place **extras**: blue copies of themselves that copy every move the player makes. Extras are used to hold down buttons, to stand on as steps or to reach places the player can't. Each level has a limited number of extras, and the player gets 1–3 stars depending on how few extras were used. The genre of the game is a physics-based puzzle game.

The project leaves out Portal's portal gun, story, voiced AI and first-person view. It focuses on the test-chamber puzzle structure with a simpler (and worse) tool: copies of yourself that can't think for themselves.

The main parts of the game are:

- **Player** – an orange box with eyes, moving at 6 units per second, with WASD to move and Space to jump. Movement follows the direction of the camera.
- **Camera** – a Cinemachine camera orbiting the player, rotated with the mouse while the right mouse button is held.
- **Extras** – placed by holding Shift (a see-through ghost you can stand on) and set moving when Shift is released. From then on they copy the player's moves. Each level allows between 1 and 5 extras at once and has a par: using the par gives 3 stars, one more gives 2, more than that gives 1.
- **Reflection** – in mirror levels a mirror copy of the player walks on the other side of the mirror, mirroring every move.
- **Buttons and gates** – buttons are pressed by the weight of the player, extras or crates and open gates or move lifts. Heavy buttons need several boxes.
- **Elevators** – each level starts with the player rising up on an elevator and ends when the player stands on the exit elevator.
- **Hazards** – falling out of the world, falling too far, icicles that drop when something walks under them, and freezing mist that freezes the player solid after 4 seconds unless they warm up at a fire (which thaws three times as fast).
- **Play area** – each level is a floating island or a lab chamber. Falling off the edge restarts the level.

Game features:

- 20 levels in two worlds: **Sky Islands** (floating islands and lab chambers) and **Ice World** (snow, slippery ice, ski slopes, chutes and icicles).
- Each level introduces a new rule: inverted extras that move the opposite way, echo extras that repeat your moves a few seconds late, swapping places with an extra, laser grids only extras can pass, and more.
- A star rating per level based on how many extras were used, saved between play sessions.
- A level menu to replay any unlocked level, and a world-complete and win screen.

## Running It

- Download Unity 6 (6000.6.7f1 or newer)
- Clone or download the project and open it in Unity Hub
- Open `Assets/Scenes/Sky Islands/Level1` and press Play
- The game requires a computer with a mouse and keyboard

| Key | Action |
| --- | --- |
| WASD | Move |
| Space | Jump |
| Hold Shift | Place an extra; release to set it moving |
| Right mouse button | Rotate the camera |
| E / Q | Swap with your newest extra / your reflection (only in levels that allow it) |
| R | Show the cursor to click the HUD |
| Esc | Level menu |

## Project Parts

### Scripts

- **PlayerController** – reads the keyboard input and sends the same movement to the player, every active extra and the reflection. Movement is rotated based on the camera. Also spawns extras and swaps places.
- **BoxMover** – moves every box with Rigidbody physics: ground check with a raycast, jumping, sliding on ice, ski slopes, chutes, ski lifts and fall damage. Shared by the player and the extras so they move the same way.
- **Extra** – the copy of the player: a ghost while held, solid once moving. Can be inverted or frozen into an ice block.
- **Reflection** – mirrors the player's movement across the mirror plane.
- **CameraOrbit** – rotates the Cinemachine orbit camera with the mouse.
- **LevelManager** – keeps track of the extras, runs the elevator arrival and exit, handles deaths and restarts and gives stars.
- **PressureButton** – counts how many bodies stand on a button and tells its target when it is pressed.
- **MovingPlatform** – gates and lifts that move while their buttons are pressed.
- **ElevatorPlatform** – detects when the player stands on the exit elevator.
- **JumpPad, Crate, SelectiveBarrier, ExtraWall, ExtraField, InverterField** – puzzle objects: launch pads, pushable crates, laser grids, walls only extras bump into, fields that give extras back or flip them.
- **IceSurface, SlideChute, SkiSlope, SkiLift, CableRiders** – Ice World floors and lifts that change how boxes move.
- **Icicle, IcicleSensor** – icicles that shake, fall and crush what is below.
- **Frost, FreezeZone, HeatZone** – freezing mist chills boxes, fires warm them up again.
- **LevelHUD, LevelMenu, WinScreen, HudUI** – the UI: level title, hint, extras counter, cold meter, level select and win screen.
- **LevelProgress, GameWorlds** – save completed levels and stars with PlayerPrefs and list the levels of each world.
- **TiledBox** – gives cubes UVs that follow their size so textures repeat instead of stretching.
- **WorldBuilder, PrefabConverter (editor)** – editor tools used to lay out the levels from cubes and to replace shared objects with prefabs.

### Models & Prefabs

- All models are made from Unity primitives (cubes, cylinders, spheres): the player, extras, platforms, gates, seesaws, trees and icicles
- Prefabs for everything that is reused across levels: Player, Extra, cameras, Sun, HUD, elevators, Button, HeavyButton, Gate, Seesaw, Crate, JumpPad, fields, LaserGrid, Reflection, Fire and FreezingMist

### Materials, Lighting & Effects

- URP Lit materials with colour, smoothness, metallic, emission (glowing buttons, fields and lasers) and transparency (ghosts, glass, mirrors)
- Textures with normal maps downloaded from ambientCG, tinted per material
- A directional sun light, a point light on every fire, a sky material per world and a post-processing volume
- Particle systems for snowfall and freezing mist

## Time Table

| Task | Time it Took (in hours) |
| --- | --- |
| Setting up Unity, URP, Cinemachine and the GitHub project | 0.5 |
| Research and conceptualization of the game idea | 1 |
| Player movement with Rigidbody physics and camera-relative controls | 2.5 |
| Camera orbit with Cinemachine | 1.5 |
| Extras: spawning, ghost and solid state, copying the player's input | 3 |
| Reflection, inverted and echo extras, swapping places | 2.5 |
| Buttons, gates, lifts, seesaw and crates | 3 |
| Jump pads, fields, laser grids and extra walls | 1.5 |
| Elevator arrival and exit, moving between levels | 2 |
| Ice mechanics: ice, chutes, ski slope and ski lift | 3 |
| Icicles, freezing mist, fire and the cold meter | 2 |
| Level design: Sky Islands (10 levels) | 4 |
| Level design: Ice World (10 levels) | 4 |
| Finding textures, making materials, lighting and particles | 2 |
| UI: HUD, level menu, stars, win screen and saving | 2.5 |
| Playtesting and bugfixing (boxes catching on floor seams, buttons counting a box twice) | 2 |
| Making the report, readme, poster and video | 1 |
| **All** | **38** |

The timetable is also in [Hand-in/Timetable.pdf](Hand-in/Timetable.pdf).

## References

- Portal (Valve, 2007) – the original game the idea is based on
- [ambientCG](https://ambientcg.com) – CC0 textures Grass001, Rock030, MetalPlates006, WoodFloor041, Snow006, Ice002, Tiles107 and PaintedMetal009
- [Unity Manual: Rigidbody physics](https://docs.unity3d.com/Manual/rigidbody-physics-section.html)
- [Unity Manual: Hinge Joint](https://docs.unity3d.com/Manual/class-HingeJoint.html)
- [Unity Scripting API: Physics.Raycast](https://docs.unity3d.com/ScriptReference/Physics.Raycast.html)
- [Cinemachine documentation](https://docs.unity3d.com/Packages/com.unity.cinemachine@latest)
- [Input System documentation](https://docs.unity3d.com/Packages/com.unity.inputsystem@latest)
- [Unity Scripting API: PlayerPrefs](https://docs.unity3d.com/ScriptReference/PlayerPrefs.html)
- Claude (Anthropic) – AI assistant used for help with writing and debugging scripts

## AI Declaration

I used Claude (Anthropic) as an AI assistant during the project, in three ways:

- **Vibe coding:** most of the scripts were written by describing what I wanted to the AI, then testing the result in Unity and asking for changes and bug fixes until the game worked the way I wanted.
- **Grammar check:** the AI helped write and grammar-check the report and this README.
- **Tips and tricks:** advice on Unity features such as Cinemachine, Rigidbodies and triggers, finding free textures, and uploading the project to GitHub.

I have gone through the code and can explain how the main parts work.
