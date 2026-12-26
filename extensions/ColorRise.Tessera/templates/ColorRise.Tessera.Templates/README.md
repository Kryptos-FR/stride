# ColorRise.Tessera.Templates

Templates for [Stride](https://www.stride3d.net) games made with Tessera, the tile sets, tile maps and flipbooks by Color-Rise. For Game Studio and the `stride` command line.

| Template | Short name | What it makes |
|---|---|---|
| Top-down town (Tessera) | `tessera-topdown` | A small game: a hero walks a town, cuts brambles and goes into a house and out again, among villagers. |
| Tiny Town tiles | `tessera-pack-town` | An asset pack: a tile set of a small town. |
| Townspeople | `tessera-pack-people` | An asset pack: a tile set of six figures, with a flipbook for a hero and for three villagers. |

A game made from the template, or that gets one of the packs, references the package `ColorRise.Tessera`, at the version of this package.

A game draws maps and flipbooks once its graphics compositor has Tessera's render features. A game made from the template has them. In another game, open the graphics compositor in Game Studio and use *Add package features*, above the render features: without them, a map or a flipbook in a scene does not show, and nothing warns about it.

The code is under the MIT license. The art is by Kenney (www.kenney.nl), under Creative Commons Zero (CC0 1.0).

Tessera is not affiliated with or endorsed by the Stride project.
