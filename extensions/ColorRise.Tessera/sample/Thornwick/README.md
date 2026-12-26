# Thornwick

Brambles grew over the village of Thornwick in the night.
Step out of your house and cut them all.

A small top-down game made with [Stride](https://www.stride3d.net) and Tessera, its tile sets, tile maps and flipbooks by Color-Rise: a hero walks a town of three layers, cuts brambles, goes into a house and out again, among villagers who wander.

## Run the game

From this folder, on Linux:

```bash
cd Thornwick.Linux
dotnet run
```

On another system, the same with its project, such as `Thornwick.Windows`: the game was made and played on Linux, and is not tried on the others yet. The build compiles the assets first, and puts the game in `Bin/Linux/Debug` (its assets in `data`), or in the folder of the other system.

## Play

The window's title counts the brambles left, twelve at the start.

| Key | What it does |
|---|---|
| The arrows, or W, A, S and D | Walk one cell that way; hold the key to keep walking. The hero turns to a wall, a tree, the water, a fence or a villager and stays. |
| Space | Cut the bramble the hero faces: a sprout takes its place, and the hero can walk over it. |
| Escape | Close the game. |

The hero starts under the door of their house. Stepping onto a door goes through it: the house's door, in the town, leads into the house, and the mat inside leads back out. The three brambles across the lane, in the north-west, keep the garden behind them until they are cut.

## Open it in Game Studio

Open the solution of this folder in Game Studio. The tile sets, the maps and the flipbooks open in Tessera's editors with a double click.

Build the game once: Game Studio then lists the game's scripts, and shows the help text of their properties (`Thornwick.Game.csproj` sets `GenerateDocumentationFile` for it).

## What is where

| What | Where |
|---|---|
| The rules, plain classes that need no running game | `Thornwick.Game`: `Place` (a map of the scene, its frame, who stands where), `GridWalker` (a walker on the cells), `WanderPlan` (a villager's next step), `CameraFraming` (the zoom and the view), `Brambles`, `Doors` and `TileKinds` (what the game reads from tile data), `HeroKeys`, `HeroCommands` and `FrameTime` |
| The scripts | `Thornwick.Game`: `World` (the places, the doors, the count of the brambles in the title), `PlayerController` (the hero), `Wanderer` (a villager), `FollowCamera` |
| The assets | `Thornwick.Game/Assets`: the tile sets `Tiles/Town`, `Tiles/Indoors` and `Tiles/People`; the flipbooks `Flipbooks/Hero` and `Villager1` to `3`; the maps `Maps/Town` and `Maps/House`; `MainScene` and `GraphicsCompositor` |
| The art | `Thornwick.Game/Resources/Kenney` |

## What it needs

The game library uses the package `ColorRise.Tessera`. It is not on nuget.org yet: its packages must be in a NuGet source of yours (`dotnet nuget add source <folder>`), or the build stops at "Unable to find package ColorRise.Tessera". Game Studio and the build find Tessera's editors and asset compilers from it, so the game references nothing else of Tessera.

## Licences

The code is under the MIT license, by Color-Rise.

The art is by Kenney (www.kenney.nl), under Creative Commons Zero (CC0 1.0): Tiny Town, Tiny Dungeon and the RPG Urban Pack. The licence of each pack is beside its pictures, in `Thornwick.Game/Resources/Kenney/<Pack>/License.txt`. Color-Rise drew two of the pictures from the packs' own: the figures (`RpgUrbanPack/people.png`) and the pond (`TinyTown/water.png`).
