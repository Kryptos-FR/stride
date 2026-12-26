# The sample of Tessera

[Thornwick](Thornwick/README.md) is a small top-down game made with Tessera's editors, step by step in [the guide](../docs/guide.md). Its README says what the game is, how to play it and what is where. This page is about its place in Tessera's repository.

**It is also a template.** `templates/ColorRise.Tessera.Templates` makes the game template "Top-down town (Tessera)" from the folder `Thornwick`: a game made from it gets the folder without `Thornwick.Tests` and `tools`, under a name of its own. So the game's projects state their own settings, where Tessera's other projects take them from `Directory.Build.props`, and its README says nothing of this repository. `Thornwick/Thornwick.sdtpl` describes the template.

## The solution

`Thornwick/Thornwick.slnx` holds Tessera's projects (in the folder `Tessera`), the game library `Thornwick.Game`, its two heads `Thornwick.Linux` and `Thornwick.Windows`, and the tests `Thornwick.Tests`. Game Studio builds Tessera's projects with the game and loads the editor's plugins from them.

The projects use the Stride packages of `TesseraStrideVersion` (see `Directory.Build.props` of Tessera). The sample was made and played on Linux; the Windows head is not tried yet. On Linux without a display or a GPU, the game runs under Xvfb with Lavapipe, as Game Studio does.

## Open it in Game Studio

Build Game Studio from this checkout, as [Tessera's README](../README.md#try-it) says (point 1), then give it the solution. From the root of the checkout, where the build puts Game Studio:

```bash
sources/editor/Stride.GameStudio.Avalonia.Desktop/bin/Debug/net10.0/Stride.GameStudio.Avalonia.Desktop extensions/ColorRise.Tessera/sample/Thornwick/Thornwick.slnx
```

On Linux without a display or a GPU, run it under Xvfb with Lavapipe, as the check game's [README](../tests/StudioCheck/README.md) says.

Build `Thornwick.Linux` once before, as the game's README says.

## Test it

```bash
dotnet test Thornwick/Thornwick.Tests
```

The tests cover the rules, and the asset files read with Tessera's asset classes: every cell's tile exists, the door leads to the house and back, the hero is not walled in, the flipbooks have their clips. They read the game's files from the folder beside them. They also check what the template and the asset packs of `templates/packs` need.

## The town

The town, `Thornwick/Thornwick.Game/Assets/Maps/Town.sdtilemap`, is 60 by 40 cells on three layers: 7200 cells, too many to paint by hand. A text picture, `Thornwick/tools/maps/Town.txt`, draws it a character for each cell, and a tool writes the map's file from it, from this folder:

```bash
cd Thornwick
dotnet run tools/MakeMaps.cs -- Thornwick.Game
```

The tool is a .NET file-based app, without a package or a project. For each picture of `Thornwick/tools/maps` it writes the map's file whole, as Game Studio writes it, with ids made from names: two runs write the same bytes. A picture has, in order:

```text
# A line that starts with # is a remark.
map Maps/Town 60 40                                          # the URL of the map, and its size in cells
tileset 1 = 2199ea15-ee1f-4a43-8905-05ff37348fbc:Tiles/Town  # a tile set: its id is the line Id: of its file
tile g = 1/1:0,0                                             # a character, and the cell it stands for
tile ] = 1/1:8,6h                                            # the flips d, h and v follow the tile id, in that order
layer Ground                                                 # a layer, the bottom one first
gggggggggggggggggggggggggggggggggggggggggggggggggggggggggggg
...                                                          # 40 lines of 60 characters, the top row first
```

A cell is written as the map's file writes it: the slot of its tile set, a `/`, the tile id as the tile set editor shows it, and the flips. A dot or a space is an empty cell. The tool stops, with the file, the line and the reason, on a character without a `tile` line, a layer without its rows or with a row of the wrong width, a layer named twice, a slot without a `tileset` line, or a picture without its `map` line; it then writes nothing. Whether a tile exists is for the tests to say (`TownTests`). They also save the town as a picture, `Thornwick/Thornwick.Tests/bin/Debug/net10.0/pictures/Town.png`, to look at after a change.

A change made to the town in Game Studio is lost the next time the tool runs: change the picture instead. The house is the other way: it is painted in the map editor, and the tool does not write it.

## The art

The art is by Kenney (www.kenney.nl), under Creative Commons Zero (CC0 1.0): Tiny Town, Tiny Dungeon and the RPG Urban Pack. Each pack's sheet without spacing and its licence are in `Thornwick/Thornwick.Game/Resources/Kenney/<Pack>/`. See [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md).

Two pictures are drawn from the sheets by scripts, with ImageMagick (`convert`); each script writes the same bytes every time it runs:

- `Thornwick/tools/draw-people.sh` draws `RpgUrbanPack/people.png`, the figures. The pack has a column for each side a person faces and a row for each step; the flipbook editor's `Sheet` makes a clip of each row, so the script lays the six people side by side, each a block of three columns (a step, standing, the other step) by four rows (facing down, left, right and up). It also gives the outer line of each figure the colour of Tiny Town's outlines.
- `Thornwick/tools/draw-water.sh` draws `TinyTown/water.png`, the pond, as Tiny Town has no water: the pack's patch of earth with its grass banks, in nine pieces, the earth turned blue. The middle piece has short waves, and two more copies of it with the waves lower make the frames of the animated water.
