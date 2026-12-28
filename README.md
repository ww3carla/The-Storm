# Furtuna (The Storm)

A third-person 3D adventure game inspired by Romanian folklore, built in Unity 6 with URP and C#. University project by Carla Bozintan.

Andrei has to cross a forest at nightfall, with a storm closing in, and light the fire in the cabin on the hill. On the way he meets a forester, a grieving witch, the *iele* (dancing forest spirits) and the *pricolici* (a giant undead wolf). The player's choices lead to one of three endings.

**[Download the Windows build](../../releases)** · in-game text is in Romanian

![The witch's hut at night](Imagini/foc_noaptea.png)

| | |
|---|---|
| ![The pier on the Black Lake](Imagini/debarcader.png) | ![A wolf warning the player at night](Imagini/lup_noaptea.png) |
| ![Inside the cabin](Imagini/interior_cabana.png) | ![The broken bridge](Imagini/pod.png) |

## Features

- **Story and quests:** five chapters, branching dialogue, side quests, an inventory, checkpoints and three endings.
- **Enemy AI:** wolves patrol on a NavMesh, warn, chase, bite and retreat. They are afraid of fire and of the lantern.
- **Dynamic weather:** rain, fog, wind and lightning ramp up smoothly, and surfaces become darker and glossier as they get wet.
- **Day-night cycle:** sky, sun, moon, ambient light, fog and water reflections change from sunset to midnight.
- **Custom shaders:** water with depth colour, refraction, waves and foam; a dissolving ghost; a blended skybox.
- **Morph panel:** seven transformations (ghost dissolve, wood to charcoal, wolf to ash and more) with a slider and speed control.
- **Audio:** ambience, thunder, footsteps that depend on the surface, and 3D positional effects.
- **Editor tools:** C# generators for terrain, water, buildings, vegetation, atmosphere and NPC setup.

## Tech

Unity 6.6 (6000.6.11f1) · C# · Universal Render Pipeline · HLSL / ShaderLab · AI Navigation (NavMesh) · Input System · Particle System

## Where to look in the code

| Area | Files |
|---|---|
| Story flow and quests | [Story.cs](Assets/Furtuna/Scripts/Joc/Story.cs), [StoryWiring.cs](Assets/Furtuna/Scripts/Joc/StoryWiring.cs) |
| Witch ritual, a multi-phase encounter | [RitualSequence.cs](Assets/Furtuna/Scripts/Joc/RitualSequence.cs) |
| Enemy AI | [WolfAI.cs](Assets/Furtuna/Scripts/Inamici/WolfAI.cs), [PricoliciAI.cs](Assets/Furtuna/Scripts/Joc/PricoliciAI.cs), [IeleGuard.cs](Assets/Furtuna/Scripts/Joc/IeleGuard.cs) |
| Player and camera | [PlayerController.cs](Assets/Furtuna/Scripts/Player/PlayerController.cs), [ThirdPersonCamera.cs](Assets/Furtuna/Scripts/Player/ThirdPersonCamera.cs) |
| Weather and time of day | [Weather.cs](Assets/Furtuna/Scripts/Atmosfera/Weather.cs), [TimeOfDay.cs](Assets/Furtuna/Scripts/Atmosfera/TimeOfDay.cs) |
| Morph panel | [MorphPanel.cs](Assets/Furtuna/Scripts/UI/MorphPanel.cs) |
| Shaders | [Water](Assets/Furtuna/Shaders/Water.shader), [Ghost](Assets/Furtuna/Shaders/Ghost.shader), [SkyboxBlend](Assets/Furtuna/Shaders/SkyboxBlend.shader) |
| World generators (editor) | [TerrainBuilder.cs](Assets/Furtuna/Editor/TerrainBuilder.cs), [BuildingBuilder.cs](Assets/Furtuna/Editor/BuildingBuilder.cs) |

Code comments are in Romanian. The full design document, also in Romanian, is in [Documente](Documente).

## Controls

| Key | Action |
|---|---|
| WASD / arrows, Shift, Space | walk, run, jump |
| 1-4 | movement speed |
| Mouse | rotate the camera |
| E | talk, pick up, open doors, light fires |
| Y / N | answer in dialogues |
| L / X | lantern / torch |
| R / F / G | storm / fog / lightning (demo keys) |
| + / - / T | time speed / skip 15 minutes |
| M | morph panel |
| V | free camera |
| H | all controls |

## Running it

**To play:** download the zip from [Releases](../../releases), extract the whole folder and run `Furtuna.exe`.

**To open the project:** use Unity 6000.6.11f1 and open `Assets/Furtuna/Scenes/Padurea.unity`.

Some third-party assets are not in this repository because their licences do not allow redistributing the source files: the conifers, wolf and birds from the Unity Asset Store, and the Mixamo characters and animations. The code is complete, but **the scene opens with missing models**. The downloadable build includes everything.

## Credits

- **Textures, skies, props and plants:** [Poly Haven](https://polyhaven.com) (CC0)
- **Characters and animations:** [Mixamo](https://www.mixamo.com)
- **Unity Asset Store:** Conifers [BOTD], Realistic Furry Wolf, Living Birds
- **Sounds:** CC0 sounds from [OpenGameArt](https://opengameart.org), with authors listed in [CITESTE.txt](Assets/Furtuna/Audio/CITESTE.txt)
- **Development:** built with AI assistance (Claude Code and MCP for Unity)
