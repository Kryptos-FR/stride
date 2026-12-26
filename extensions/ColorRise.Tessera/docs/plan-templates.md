# Plugin templates, step 4: `ColorRise.Tessera.Templates` implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: use superpowers:executing-plans to implement this plan task by task, in the session, with one fresh reviewer of the whole branch at the end (Nicolas's way for Tessera). Steps use checkbox (`- [ ]`) syntax for tracking.

Date: 2026-12-22. Status: **approved.** Approved by Nicolas 2026-12-26, with one change: the three template PRs (#4515, #4516, #4528) are merged in upstream master, so Tessera is rebased onto upstream master first, and step 4 goes on top (this replaces the base in plan section 1). Templates are expected in Stride 4.6, not 4.5.

**Goal:** Tessera ships a template package, `ColorRise.Tessera.Templates`, with the game template "Top-down town (Tessera)" made from Thornwick and two asset packs, and the four points of design 6.8 are shown to work on a profile that never saw Tessera.

**Architecture:** Everything is inside `extensions/ColorRise.Tessera/`. A `Microsoft.Build.NoTargets` project that references `Stride.Templates.Build` (step 2) turns `sample/Thornwick` and two pack folders into `dotnet new` templates when it packs. Tessera's runtime project names that project as its `Templates` companion (step 3). A script proves the command-line half on packages only, and Game Studio is driven by hand for the rest.

**Tech stack:** MSBuild, NuGet, the Stride template generator, bash, xUnit; the cross-platform Game Studio under Xvfb for the proof.

**Spec:** `2026-11-27-templates-design.md`, section 6.8, with 6.3 to 6.7 for what the package uses. Where the built steps differ from the design, the built steps win; the differences are in section 2. Steps before: step 1 (`2026-11-28-templates-step1-plan.md`) (PR #4515), step 2 (`2026-12-14-templates-step2-plan.md`) (PR #4516), step 3 (`2026-12-22-templates-step3-plan.md`) (`feature/template-packages-companion`, report in `templates-step3/report.md`). Execution brief: `2026-12-22-templates-step4-execution-brief.md`. The design, the plans and the reports of the template work are in the project's files (`/mnt/project-files/plugins/`), not in this repository.

## Global constraints

- **Nothing outside `extensions/ColorRise.Tessera/` changes.** A gap found in the engine, the generator or Game Studio is a written finding (Tessera's rule D1), told to Nicolas. It is fixed in the engine only on his word, and not on this branch.
- Stride through packages only, at one version: `TesseraStrideVersion`. No other Stride version number is written in Tessera.
- Short names `tessera-topdown`, `tessera-pack-town`, `tessera-pack-people`. Display names "Top-down town (Tessera)", "Tiny Town tiles", "Townspeople". Package id `ColorRise.Tessera.Templates`, version `0.1.0-dev` (Tessera's `Version`).
- Thornwick's assets, pictures and code do not change (design choice 9). Only its three project files, its README and a new `.sdtpl` do.
- Git: `git config user.name "Nicolas Musset"`, `git config user.email "musset.nicolas@gmail.com"`. Conventional commit titles, scope `tessera`. No Claude co-author line, no session link. Branch names start with `feature/`. No `-tmp` branch.
- Code: explicit access modifiers, sealed classes, no new private backing fields. Tessera's test names are sentences with underscores (`The_art_comes_with_its_licence`).
- TDD where there is a test: the red run is seen first. No mutation testing.
- **Never force-push `feature/template-packages`, `-authoring` or `-companion`** (Nicolas's signed commits, PR branches). Never push to upstream. No pull request.
- Bookkeeping files (ledger, memory) are written with the file tools, not shell heredocs. Save after each task.

## Review focus

Inputs the design does not name, most likely first. Each has a check in the task named.

1. **A game made from the template gets the "Tiny Town tiles" pack.** It already has Thornwick's copy of that art. Expected: the pack goes in beside it (own folders, own asset ids), nothing is refused, the game still builds (task 6, step H).
2. **The same pack added twice.** Expected: refused, the files named, nothing written (task 6, step H).
3. **Tessera's packages are on no NuGet source** when a game is made from the template. Expected: the game is created, and the restore fails with a message that names `ColorRise.Tessera` (task 6, step J).
4. **Thornwick opened from source after the companion line is added.** Expected: its build never restores or packs the templates project, and Game Studio opens it without a message about `ColorRise.Tessera.Templates` (task 5, step 6; task 7, step 1).
5. **A game name that is not one plain word** (`Bramble.Town`). Expected: the game library builds (task 6, step F).

---

**Built 2026-12-26**, on another base than section 1 says: Nicolas asked for a rebase first, as the three template PRs are merged in upstream `master`. Where this plan says 4.5.13, read 4.6.2. Each task has its notes, under "Done"; what the proof found is in [plugin-findings.md](plugin-findings.md), rows 23 to 26.

## 1. Base and branch

**Decision D1. A new branch, `feature/colorrise-tessera-templates`, made of three parts:**

1. the signed head of step 3, `feature/template-packages-companion` (`570d5d43` at planning, on upstream `6c926562f`, Stride 4.5.13);
2. Tessera's 109 commits, replayed on top: `git cherry-pick 659bb239e..origin/feature/colorrise-tessera-sample` (`659bb239e` is the upstream commit the Tessera stack starts from; every later commit is inside Tessera's folder, so nothing conflicts);
3. the commits of this plan.

Why: step 4 needs the engine of step 3 and Tessera in one checkout, because Tessera's `nuget.config` takes Stride's packages from `../../bin/packages`. The four existing Tessera branches stay as they are, on their base of 2026-11-24.

*Not taken:* rebasing the four Tessera branches onto the stack (they would then depend on three open PRs); a merge of the two branches (the project rebases its stacks).

**When step 3 moves** (a review fix, a re-sign): `git rebase --onto <new head> <head in the ledger> feature/colorrise-tessera-templates`, run task 6's script, push with `--force-with-lease`. Once Nicolas has signed commits on this branch, new commits go on top.

**Later, not in this plan:** when the three PRs are in an upstream branch, `git rebase --onto <that branch> 570d5d43` moves Tessera and step 4 there together.

**Done otherwise.** The base is upstream `master` at `5dc27323a` (Stride 4.6.2-beta), which holds the three PRs. Tessera's 109 commits are replayed on it without a conflict, then the commits of this plan. The four Tessera branches moved to the same base, at Nicolas's word, with the port of task 2 on top of `feature/colorrise-tessera-sample`; the three below it have the code from before the port.

## 2. Facts tried while planning

Tried in the container on `570d5d43` on 2026-12-22, with scratch files that were removed. Nothing was pushed.

| Fact | Consequence |
|---|---|
| The engine builds as `4.5.13-dev`. Tessera builds, and its 858 tests pass (419, 368, 71), with two numbers changed: `TesseraStrideVersion` `4.5.13-dev`, `TesseraAvaloniaVersion` `12.2.2` (`12.1.1` stops the restore with NU1605). | Task 2 is small. |
| `dotnet pack ColorRise.Tessera.slnx` now ends with an error on `ColorRise.Tessera.Tests`: Stride's pack-assets step runs on that project, which is not packable, and looks for `Assets/Golden/town.png`. The four packages are written. `StridePackAssets` is `true` by default (`Stride.AssetCompiler.targets`) and the target has no `IsPackable` test. | Task 2 turns it off in the test project. Finding for the engine. |
| The generator makes a template from Thornwick as it is: 12 assets kept (nothing pruned), 56 GUIDs replaced, the reference to Tessera's project becomes `PackageReference ColorRise.Tessera 0.1.0-dev`, the Stride references get `4.5.13-dev`, macOS, iOS and Android projects are added, the solution is written again with 6 projects. | Task 3 changes little. |
| Thornwick's projects state no `TargetFramework`, `LangVersion`, `Nullable` or `ImplicitUsings`: they come from Tessera's `Directory.Build.props`. Its `README.md` goes into the user's game, with text about Tessera's source, tests and tools. | Task 3. |
| With the four properties added, `StrideVerifyTemplates` builds the game library and the Linux head. Linux takes Vulkan by itself: no `StrideGraphicsApi` is needed. | Thornwick's projects get no graphics setting. |
| The asset compiler restores `ColorRise.Tessera.Assets` itself, from the `nuget.config` files above the game's folder. A `--source` or `-p:RestoreAdditionalProjectSources=` on the build's command line does not reach it. Inside Tessera's tree, Tessera's own `nuget.config` applies, and its source mapping sends `ColorRise.*` to nuget.org. | The check makes its games in a folder outside the checkout, with a `nuget.config` of its own (D8). |
| `StrideVerifyTemplatesBuildArguments` on a command line needs `;` written `%3B`. | The script does not use it. |
| What an author writes today, against the design's example: `ExcludeFolders` (not `Exclude`); a marker line `<PackageReference Include="Stride.Core" Version="..." IncludeAssets="contentfiles" />` is required; the companion line has `Kind="Templates"`; `Microsoft.Build.NoTargets/3.7.134`. | Task 5's project file. |
| The design's open point on `-dev` versions (6.8, last paragraph) is settled by step 3's manual check: a template package whose marker is `4.5.13-dev` is accepted by the `4.5.13-dev` Game Studio and CLI. | No work for it here. |
| *Add dependency* in Game Studio does not list a third-party plugin (step 3's report). | Point 3 of the proof adds the reference in the `.csproj` (D9). |
| Game Studio keeps its template registry in `<LocalAppData>/stride/template-engine/<version>`; the `stride` CLI keeps none: it reads the NuGet store at each run. | The reset between proof points (task 7). |

## 3. Engine versions

- Upstream cut `master-4.5` on 2026-12-22 at `ec6c5d456` (4.5.13-beta). Upstream `master` is now 4.6.0-beta. The templates stack sits on `6c926562f`, one day before the cut, and is in neither branch.
- **Step 4 needs a Stride that has the three template PRs.** That will be 4.6.0 or a 4.5 point release. The plan writes that number nowhere: `TesseraStrideVersion` sets the references, the marker of the template package and the version stamped in the templates. Tessera's README says "a Stride with the template packages work (PRs #4515, #4516 and step 3)".
- **Tessera without step 4 still builds on a Stride without templates.** What ties Tessera to the template work is in step 4's commits only: the templates project and one line in `ColorRise.Tessera.csproj`. A Tessera for Stride 4.5.0 is the Tessera stack without this branch's last commits.
- **Decision D11: the companion line is not made conditional.** The design (6.5, and question 1 of its section 9) says that a host built before step 3 fails on a package that names a `Templates` companion. The thread "Prepare plugin and editor fixes for 4.5" checked this on `master-4.5` on 2026-12-22: such a plugin still loads there, with one long warning, and 4.5 needs no fix for it. This plan did not run that check again; it only read that `PackageKind` has three values on `master-4.5`. So a Tessera that names its template package can be read by a Game Studio 4.5.0, should the templates ship in a 4.5 point release.

## 4. Decisions

- **D2. The move to Stride 4.5.13 is its own commit, first.** It is about the base, not about templates, and Nicolas may want it on the Tessera stack later.
- **D3. Thornwick states its own settings.** `Thornwick.Game`, `.Linux` and `.Windows` each write `TargetFramework`, `LangVersion`, `Nullable` and `ImplicitUsings`. `Thornwick.Tests` and `tools` are left out of the template and keep taking them from above.
- **D4. `Thornwick.sdtpl` names no group and no parameter.** The template shows in *Other*, with "From ColorRise.Tessera.Templates 0.1.0-dev by Color-Rise." under its description. Stride's own groups hold only Stride's templates. One line to change if Nicolas prefers `Starters`.
- **D5. Thornwick's README is split.** `sample/Thornwick/README.md` keeps what is true in a game made from the template (what the game is, how to run it, the keys, where the maps are, the art's credits, the package it needs). What is about Tessera's repository (the solution with Tessera's projects, the tests, the tools that draw the art and write the town) moves to a new `sample/README.md`, outside the sample folder. The generator can leave out folders, not files.
- **D6. The packs have folders and asset ids of their own.** A pack is a copy with new asset ids, in `Assets/TinyTown/` and `Assets/Townspeople/`, with its pictures in `Resources/TinyTown/` and `Resources/Townspeople/`. So a pack can go into a game made from the template, and into Thornwick itself, without a clash. A test keeps each copy equal to Thornwick's file apart from ids and paths.
- **D7. The templates project is in `ColorRise.Tessera.slnx`** and packs to `bin/packages` with the four others, as it would be published. Its licence is `MIT AND CC0-1.0` (the code, and Kenney's art). The proof copies the packages apart, as the design says.
- **D8. The command-line proof is a script, `tests/TemplatesCheck/run.sh`,** beside `tests/PackagesCheck/run.sh` and in its style. It does not use a new home folder (that would download every package again): it removes Tessera's packages from the NuGet store before and after, as the packages check does, and works in a temporary folder outside the checkout with a `nuget.config` of its own. It runs on Linux and macOS.
- **D9. Points 1 to 3 are done by hand in the cross-platform Game Studio in the Linux container,** with screenshots. Point 3 adds the reference to `ColorRise.Tessera` by editing the `.csproj`, because *Add dependency* cannot. Windows and the WPF Game Studio are not in this plan.
- **D10. No change to the engine.** See Global constraints.

## 5. Files

```
extensions/ColorRise.Tessera/
  Directory.Build.props                      modify  (task 2: two versions)
  Directory.Build.local.props.example        modify  (task 2)
  ColorRise.Tessera.slnx                     modify  (task 5: the templates project)
  README.md                                  modify  (tasks 2 and 8)
  docs/plugin-findings.md                    modify  (task 8)
  src/ColorRise.Tessera/ColorRise.Tessera.csproj   modify  (task 5: one line)
  tests/ColorRise.Tessera.Tests/ColorRise.Tessera.Tests.csproj   modify  (task 2)
  sample/README.md                           create  (task 3)
  sample/Thornwick/README.md                 modify  (task 3)
  sample/Thornwick/Thornwick.sdtpl           create  (task 3)
  sample/Thornwick/.sdtpl/screenshot.png     create  (task 3)
  sample/Thornwick/Thornwick.{Game,Linux,Windows}/*.csproj   modify  (task 3)
  sample/Thornwick/Thornwick.Tests/TemplateSourceTests.cs    create  (task 3)
  sample/Thornwick/Thornwick.Tests/PackTests.cs              create  (task 4)
  templates/packs/TinyTown/TinyTown.sdtpl                    create  (task 4)
  templates/packs/TinyTown/Assets/TinyTown/Town.sdtileset
  templates/packs/TinyTown/Resources/TinyTown/{tilemap_packed.png,water.png,License.txt}
  templates/packs/People/People.sdtpl
  templates/packs/People/Assets/Townspeople/{People.sdtileset,Hero.sdflipbook,Villager1..3.sdflipbook}
  templates/packs/People/Resources/Townspeople/{people.png,License.txt}
  templates/ColorRise.Tessera.Templates/ColorRise.Tessera.Templates.csproj   create  (task 5)
  templates/ColorRise.Tessera.Templates/README.md            create  (task 5)
  tests/TemplatesCheck/run.sh                create  (task 6)
```

## 6. Tasks

### Task 1: Branch, container, baseline

- [x] **Step 1.** `git fetch origin feature/template-packages-companion feature/colorrise-tessera-sample`, `git switch -c feature/colorrise-tessera-templates origin/feature/template-packages-companion`. Git identity. Write the base SHA in the ledger.
- [x] **Step 2.** `git cherry-pick 659bb239e..origin/feature/colorrise-tessera-sample`. Expected: 109 commits, no conflict. Check: `git diff --stat origin/feature/colorrise-tessera-sample HEAD -- extensions/ColorRise.Tessera` prints nothing.
- [x] **Step 3.** .NET SDK (`dotnet-install.sh --channel 10.0` into `~/.dotnet`). `git lfs pull` of `deps`, `sources/engine`, `sources/plugins`, `sources/editor`, `sources/launcher`, `sources/data`, `samples/NewGame`, `extensions`. Never commit `TestBrokenImage.txt` if LFS shows it as changed.
- [x] **Step 4.** `dotnet build Stride.slnx` (about 6 minutes; errors of WPF projects are expected on Linux), then `dotnet build sources/launcher/Stride.Cli`. Expected: `bin/packages` holds `Stride.Templates.Build.4.5.13-dev.nupkg`; `sources/launcher/Stride.Cli/bin/Debug/net10.0/stride.dll` exists. If the checkout's version is not `4.5.13-dev` (another `-devN`), write the two versions in `Directory.Build.local.props` and say so in the ledger.
- [x] **Step 5.** Push the branch. Create `/mnt/project-files/plugins/templates-step4/ledger.md`: base SHA, then per task the commit, the commands run with their counts, the red run seen, findings, and one `Ruling:` line per decision made on the way.

No commit of its own.

**Done.** `dotnet build Stride.slnx` stops on three errors in the WPF temporary project, which Linux cannot build; the packages, the `stride` command line and the cross-platform Game Studio are built.

### Task 2: Tessera on Stride 4.5.13

**Files:** `Directory.Build.props`, `Directory.Build.local.props.example`, `README.md`, `tests/ColorRise.Tessera.Tests/ColorRise.Tessera.Tests.csproj`.

- [x] **Step 1.** Run `dotnet build extensions/ColorRise.Tessera/ColorRise.Tessera.slnx`. Expected: NU1605 on Avalonia 12.1.1.
- [x] **Step 2.** In `Directory.Build.props`: `TesseraStrideVersion` default `4.5.13-dev`, `TesseraAvaloniaVersion` default `12.2.2`. The example file and the README's "Try it" name `4.5.13-dev` where they name `4.5.4-dev`.
- [x] **Step 3.** `<StridePackAssets>false</StridePackAssets>` in `ColorRise.Tessera.Tests.csproj`, with one comment line saying why. If another project of the solution fails the same way in step 4, the same line there.
- [x] **Step 4.** Run, with counts in the ledger:
  - `dotnet build ColorRise.Tessera.slnx`: 0 errors.
  - `dotnet test ColorRise.Tessera.slnx`: 419, 368 and 71 passed.
  - `dotnet test sample/Thornwick/Thornwick.Tests`: 125 passed.
  - `dotnet pack ColorRise.Tessera.slnx`: exit 0, four packages in `bin/packages`.
  - `tests/PackagesCheck/run.sh`: `TESSERA-PACKAGES-CHECK OK`.
- [x] **Step 5.** By hand: open `sample/Thornwick/Thornwick.slnx` in Game Studio (memory `tessera-step4-gs-driving`), open `Tiles/Town` and `Maps/Town`. One screenshot of the map editor. Build and run `Thornwick.Linux` once. This is the only look at a month of Game Studio changes under Tessera's editors: a fault here is fixed in this task when it is Tessera's, and is a finding when it is Game Studio's.
- [x] **Step 6.** Commit: `chore(tessera): build against Stride 4.5.13`.

**Done.** Larger than planned: Stride 4.6 has `System.Numerics` for its math types, so about ninety files changed, with no change of behaviour meant (`Vector3.TransformCoordinate` became `Vector3.Transform`, as the matrices are of worlds, without projection). `StridePackAssets` alone did not stop the pack step, which also looks at `StrideContainsAssetTypes`: the test project sets both to false (finding 23). Tests: 419, 368 and 71, and Thornwick's 125.

### Task 3: Thornwick is a template source

**Files:** the three project files, `Thornwick.sdtpl`, `.sdtpl/screenshot.png`, `sample/Thornwick/README.md`, `sample/README.md`, `Thornwick.Tests/TemplateSourceTests.cs`.

- [x] **Step 1: the failing tests,** in `Thornwick.Tests/TemplateSourceTests.cs`, reading the files with `System.Xml.Linq` and Stride's YAML reader:
  - `The_game_s_projects_state_their_own_settings`: for `Thornwick.Game`, `Thornwick.Linux` and `Thornwick.Windows`, the project file has `TargetFramework` (`net10.0`, `net10.0`, `net10.0-windows`), `LangVersion` `latest`, `Nullable` `enable`, `ImplicitUsings` `enable`.
  - `The_game_has_its_template_description`: `Thornwick.sdtpl` starts with `!TemplateSample`, its `Name` is `Top-down town (Tessera)`, it has an `Id`, a `Description`, no `Group`, and each file of `Screenshots` exists.
  - `The_game_s_readme_names_nothing_of_the_repository`: `README.md` of the sample contains none of `Thornwick.Tests`, `tools/`, `Directory.Build`, `TesseraStrideVersion`, `../`.
- [x] **Step 2.** Run them: three fail.
- [x] **Step 3.** The four properties in the three project files (D3).
- [x] **Step 4.** `Thornwick.sdtpl`:

  ```yaml
  !TemplateSample
  Id: <a new GUID, written in the ledger>
  Name: "Top-down town (Tessera)"
  Scope: Session
  Description: A small top-down game made with Tessera, with a town, a house, a hero and villagers.
  FullDescription: |
     A hero walks a town of three layers, cuts brambles and goes into a house and out again, among villagers who wander. The maps, the tile sets and the flipbooks are Tessera assets, edited in Game Studio. The art is Kenney's (CC0).
  DefaultOutputName: TopDownTown
  Screenshots:
      - .sdtpl/screenshot.png
  ```

  The screenshot is one frame of the running game in the town, 640 pixels wide or more, taken with the play scripts of `/mnt/project-files/tilemap/step4-rig/`.
- [x] **Step 5.** The two READMEs (D5). Tessera's `README.md` and `docs/guide.md` link to the one that has what they point at.
- [x] **Step 6.** Run: the three tests pass; `dotnet test sample/Thornwick/Thornwick.Tests` 128 passed; `dotnet build sample/Thornwick/Thornwick.Linux` builds.
- [x] **Step 7.** Commit: `feat(tessera): Thornwick is a template source`.

**Done.** The tests read the `.sdtpl` files as plain YAML (`TemplateFile`), as Stride has no public class for them. Nine tests failed first, then all 134 passed.

### Task 4: The two asset packs

**Files:** `templates/packs/**`, `Thornwick.Tests/PackTests.cs`.

**Produces:** the folders `templates/packs/TinyTown` and `templates/packs/People`, which task 5 names.

- [x] **Step 1: the failing tests,** in `Thornwick.Tests/PackTests.cs`. A helper finds `templates/packs` from the sample's folder (two folders up, as `SampleFiles.Find` walks). For each of the two packs:
  - `A_pack_has_assets_resources_and_its_description`: the pack folder holds `Assets`, `Resources` and one `.sdtpl`, and nothing else; the `.sdtpl` starts with `!TemplateAssetPack`, has an `Id`, `Group` `AssetPacks`, and `Requires` is the one entry `ColorRise.Tessera`.
  - `A_pack_s_assets_load_and_find_their_pictures`: every file under `Assets` loads as its Tessera asset class (`SampleAssets`' loading code, given a file); every image a tile set names exists under the pack's `Resources`; each flipbook's `TileSet` is the id of the pack's `People` tile set.
  - `A_pack_s_ids_are_its_own`: no asset id of a pack is an asset id of Thornwick or of the other pack.
  - `A_pack_is_a_copy_of_the_game_s_art`: each asset file of a pack, with its `Id` line, its image paths and its `TileSet` reference put back to Thornwick's, is equal to Thornwick's file, line for line; each picture is equal byte for byte.
  - `A_pack_s_art_comes_with_its_licence`: each `Resources/<folder>` holds Kenney's `License.txt`.
- [x] **Step 2.** Run: all fail (no folder).
- [x] **Step 3.** The copies.

  | Pack file | From Thornwick.Game | Changed |
  |---|---|---|
  | `TinyTown/Assets/TinyTown/Town.sdtileset` | `Assets/Tiles/Town.sdtileset` | new `Id`; images `!file ../../Resources/TinyTown/tilemap_packed.png` and `.../water.png` |
  | `TinyTown/Resources/TinyTown/*` | `Resources/Kenney/TinyTown/*` (two pictures, `License.txt`) | nothing |
  | `People/Assets/Townspeople/People.sdtileset` | `Assets/Tiles/People.sdtileset` | new `Id`; image `!file ../../Resources/Townspeople/people.png` |
  | `People/Assets/Townspeople/Hero.sdflipbook`, `Villager1..3.sdflipbook` | `Assets/Flipbooks/*` | new `Id`; `TileSet: <new People id>:Townspeople/People` |
  | `People/Resources/Townspeople/*` | `Resources/Kenney/RpgUrbanPack/people.png`, `License.txt` | nothing |

  The two `.sdtpl` files:

  ```yaml
  !TemplateAssetPack
  Id: <a new GUID>
  Name: "Tiny Town tiles"
  Description: A tile set of a small town, with its pictures (Kenney, CC0).
  Group: AssetPacks
  Requires:
      - ColorRise.Tessera
  ```

  and `Name: "Townspeople"`, `Description: A tile set of four figures and a flipbook for each, a hero and three villagers (Kenney, CC0).`
- [x] **Step 4.** Run: the pack tests pass.
- [x] **Step 5.** Commit: `feat(tessera): two asset packs, Tiny Town tiles and Townspeople`.

**Done.** The text of "Townspeople" says six figures, as the picture has, not four. Nine tests failed first, then all 143 passed.

### Task 5: The template package and the companion line

**Files:** `templates/ColorRise.Tessera.Templates/ColorRise.Tessera.Templates.csproj`, its `README.md`, `ColorRise.Tessera.slnx`, `src/ColorRise.Tessera/ColorRise.Tessera.csproj`.

- [x] **Step 1.** The project:

  ```xml
  <Project Sdk="Microsoft.Build.NoTargets/3.7.134">
    <PropertyGroup>
      <TargetFramework>net10.0</TargetFramework>
      <PackageId>ColorRise.Tessera.Templates</PackageId>
      <Description>Tessera's templates for Stride: the game "Top-down town" and two asset packs, Tiny Town tiles and Townspeople.</Description>
      <!-- The code is MIT; the art of the game and of the packs is Kenney's, CC0 -->
      <PackageLicenseExpression>MIT AND CC0-1.0</PackageLicenseExpression>
      <PackageReadmeFile>README.md</PackageReadmeFile>
    </PropertyGroup>
    <ItemGroup>
      <None Include="README.md" Pack="true" PackagePath="/" />
      <PackageReference Include="Stride.Templates.Build" Version="$(TesseraStrideVersion)" PrivateAssets="all" />
      <!-- The engine version these templates are made for: Game Studio and the stride CLI read it -->
      <PackageReference Include="Stride.Core" Version="$(TesseraStrideVersion)" IncludeAssets="contentfiles" />
    </ItemGroup>
    <ItemGroup>
      <StrideSampleTemplate Include="tessera-topdown" SamplePath="..\..\sample\Thornwick" ExcludeFolders="Thornwick.Tests;tools" />
      <StrideSampleTemplate Include="tessera-pack-town" SamplePath="..\packs\TinyTown" />
      <StrideSampleTemplate Include="tessera-pack-people" SamplePath="..\packs\People" />
      <StrideTemplatePackageProject Include="..\..\src\ColorRise.Tessera\ColorRise.Tessera.csproj" />
    </ItemGroup>
  </Project>
  ```

  Authors, version and output folder come from Tessera's `Directory.Build.props`. The README is ten lines: what the three templates are, that they need the `ColorRise.Tessera` package, the art's credit.
- [x] **Step 2.** In `ColorRise.Tessera.csproj`, after the two companion lines:

  ```xml
  <!-- Its templates, which Game Studio offers in the projects that use Tessera; no host loads them -->
  <StrideCompanionProject Include="..\..\templates\ColorRise.Tessera.Templates\ColorRise.Tessera.Templates.csproj" Kind="Templates" />
  ```
- [x] **Step 3.** The project in `ColorRise.Tessera.slnx`, in a folder `/templates/`.
- [x] **Step 4.** `dotnet pack ColorRise.Tessera.slnx`. Expected, each checked and written in the ledger:
  - five packages in `bin/packages`;
  - the `.sdpkg` in `ColorRise.Tessera.0.1.0-dev.nupkg` lists `ColorRise.Tessera.Templates`, `0.1.0-dev`, `Kind: Templates`, after the two others;
  - the `.nuspec` of the template package has the package type `Template`, the tag `stride-template`, the dependency `Stride.Core` `4.5.13-dev`, the licence expression;
  - `content/` has `tessera-topdown`, `tessera-pack-town`, `tessera-pack-people` and `templates.sdtpls`;
  - `content/tessera-topdown` has the 12 assets, no `MyTemplate.Tests`, no `tools`, no `.sdtpl` file; `MyTemplate.Game.csproj` has `PackageReference ColorRise.Tessera 0.1.0-dev` and no project reference that leaves the folder;
  - both packs' `template.json` have `"stride-requires": "ColorRise.Tessera/0.1.0-dev"`;
  - the build prints no warning from `StrideTemplates`.
- [x] **Step 5.** `dotnet test ColorRise.Tessera.slnx` and `tests/PackagesCheck/run.sh` still pass.
- [x] **Step 6 (review focus 4).** From a clean tree (`git clean -fdx extensions/ColorRise.Tessera/templates`), `dotnet build sample/Thornwick/Thornwick.Linux`. Expected: it builds, and `templates/ColorRise.Tessera.Templates/obj` does not exist afterwards.
- [x] **Step 7.** Commit: `feat(tessera): the template package ColorRise.Tessera.Templates`.

**Done.** `THIRD-PARTY-NOTICES.md` names the template package too: it said that no package holds the art.

### Task 6: The templates check

**Files:** `tests/TemplatesCheck/run.sh`.

In the style of `tests/PackagesCheck/run.sh`: `set -euo pipefail`, a log file, `fail` prints `TESSERA-TEMPLATES-CHECK FAILED: <what> (log: ...)` and exits with 1, the end prints `TESSERA-TEMPLATES-CHECK OK`. `STRIDE_FEED` as there. `STRIDE_CLI` is the `stride.dll` to run (default: `sources/launcher/Stride.Cli/bin/Debug/net10.0/stride.dll` of the checkout). The host project is `.Linux` or `.macOS`, from `uname`.

- [x] **Step 1.** Write the script with these steps; each line that says "expects" is a test of the script.
  - **A.** Pack the solution. Remove `colorrise.tessera*` from the NuGet store.
  - **B.** A work folder from `mktemp`, outside the checkout, with: `feed/` (the four packages, without the template package), `templates/` (the template package alone), `global.json`, and a `nuget.config` as the packages check writes it, its `tessera` source being `feed/`.
  - **C.** `dotnet pack` of the templates project with `-p:StrideVerifyTemplates=true -p:StrideVerifyTemplatesPath=<work>/verify/ -o <work>/verify-out`. Expects exit 0 and "built TemplateCheck.Game" in the output.
  - **D.** `stride template add <work>/templates/ColorRise.Tessera.Templates.<version>.nupkg --yes`. Expects exit 0; `stride template list` names `ColorRise.Tessera.Templates` and the version; `stride new list` names the three short names.
  - **E.** In `<work>/games`: `stride new tessera-topdown -n Foo`, then `dotnet build Foo/Foo.<Host>`. Expects exit 0 and a non-empty `Foo/Bin/<Host>/Debug/data`.
  - **F (review focus 5).** `stride new tessera-topdown -n Bramble.Town`, then `dotnet build` of its game library. Expects exit 0.
  - **H (review focus 1 and 2).** In `Foo`: `stride new tessera-pack-town`. Expects exit 0, `Foo.Game/Assets/TinyTown/Town.sdtileset`, one `ColorRise.Tessera` reference in `Foo.Game.csproj`, and `dotnet build Foo.<Host>` exit 0. The same command again: expects exit 1, an output that names `Assets/TinyTown/Town.sdtileset`, and no file changed.
  - **I.** `stride new stride-game -n Blank`, then in `Blank`: `stride new tessera-pack-people`. Expects `PackageReference` `ColorRise.Tessera` `0.1.0-dev` in `Blank.Game.csproj`, `Blank.Game/Assets/Townspeople/Hero.sdflipbook`, and `dotnet build Blank.<Host>` exit 0.
  - **J (review focus 3).** In `<work>/nofeed`, with a `nuget.config` that has no `tessera` source: `stride new tessera-topdown -n Lost`, then `dotnet restore Lost/Lost.Game`. Expects the restore to fail with an output that names `ColorRise.Tessera`.
  - **K.** `stride template remove ColorRise.Tessera.Templates --yes`. Expects `stride template list` and `stride new list` without Tessera's names.
  - **L.** Remove `colorrise.tessera*` from the NuGet store again.
- [x] **Step 2.** Run it. Expected: `TESSERA-TEMPLATES-CHECK OK`. A step that fails because of the engine, the generator or the CLI is a finding: tell Nicolas (a decision card when it changes what the proof can show), keep the step in the script with the finding's number, and go on with the other steps.
- [x] **Step 3.** Copy the log to `/mnt/project-files/plugins/templates-step4/cli-transcript.txt` (this is point 4 of the proof).
- [x] **Step 4.** Commit: `test(tessera): the templates check, from packages only`.

**Done.** It passes in about 50 seconds, and found nothing in the engine. The step without a feed runs first, right after the store is emptied: the generator's own check of step C leaves Tessera's packages in the store, and the restore that must fail would pass.

### Task 7: The proof in Game Studio

By hand, in the cross-platform Game Studio under Xvfb (memories `tessera-step4-gs-driving`, `templates-step3-execution`). Screenshots numbered in `/mnt/project-files/plugins/templates-step4/`, each named in the ledger with what it shows.

**The profile.** A folder outside the checkout with `feed/` (Tessera's four packages) and `templates/` (the template package). The user's NuGet configuration has nuget.org, the Stride dev source and `feed/` (`dotnet nuget add source`). **Reset** before each point: Game Studio closed, `stride template remove ColorRise.Tessera.Templates --yes`, `colorrise.tessera*` removed from the NuGet store. Before point 1, show the profile is clean: `stride template list` and the store have nothing of Tessera.

- [x] **Step 1 (review focus 4).** Open `sample/Thornwick/Thornwick.slnx`: it loads, and the log has no line about `ColorRise.Tessera.Templates`.
- [x] **Step 2: point 1.** Start screen, *Template packages*, *Add from a file...* with the `.nupkg` of `templates/`: the confirmation names the package, `0.1.0-dev`, Color-Rise and the licence. "Top-down town (Tessera)" shows in *Other* with its screenshot and "From ColorRise.Tessera.Templates 0.1.0-dev by Color-Rise.". Create a game from it: it opens; `Tiles/Town` opens in Tessera's tile set editor and `Maps/Town` in the map editor; it builds, and the Linux game runs and shows the town.
- [x] **Step 3: point 2.** New project, *New game*: the window lists "Tiny Town tiles" and "Townspeople" under `ColorRise.Tessera.Templates`, each with "adds ColorRise.Tessera 0.1.0-dev". With "Tiny Town tiles" ticked: the game opens, its library references `ColorRise.Tessera`, and `TinyTown/Town` opens in the tile set editor with its picture.
- [x] **Step 4: point 3.** Reset. Copy the template package into `feed/`. Make a blank game (no pack), close it, add `<PackageReference Include="ColorRise.Tessera" Version="0.1.0-dev" />` to its game library, open it again. *Project > Add asset pack...*: "From this project's plugins" lists the two packs under `ColorRise.Tessera`, at `0.1.0-dev`. Add "Townspeople": the four flipbooks and the tile set show in the asset view without a reload, and `Hero` opens in the flipbook editor and plays.
- [x] **Step 5.** Point 4 is task 6's transcript.
- [x] **Step 6.** Reset once more. Each thing that did not go as written is a finding in the ledger, with its screenshot.

No commit.

**Done.** The four points hold as written. A template package copied into `feed/` counts as installed, since a loose package in a local folder source does; *Add asset pack...* lists its packs once all the same, under the project's plugins. Two small things of Game Studio were found, rows 25 and 26 of the findings.

### Task 8: Documentation

- [x] **Step 1.** Tessera's `README.md`: the package table gets `ColorRise.Tessera.Templates`; "Try it" gets "Make a game from the template" (`stride template add`, `stride new tessera-topdown`, and Game Studio's *Add from a file*) and the templates check; "What works today" gets the template and the packs; "Tied to the fork" says that the template package needs a Stride with the template packages work (section 3).
- [x] **Step 2.** `docs/plugin-findings.md`: one row per finding of tasks 2, 6 and 7, with the two known ones (the pack-assets step on a project that is not packable; *Add dependency* without third-party plugins).
- [x] **Step 3.** `docs/plan-templates.md`: this plan with the executor's notes, as the earlier steps kept theirs.
- [x] **Step 4.** Commit: `docs(tessera): the template package, its check and what it found`.

**Done.** The README's steps to try the template were followed as written, outside the checkout.

### Task 9: Review, report

- [x] **Step 1.** Write `/mnt/project-files/plugins/templates-step4/review-brief.md` for a fresh reviewer (Opus) of the commits after the replayed Tessera stack: the design's 6.8, this plan, the ledger, the review focus list. The review goes in `review.md`.
- [x] **Step 2.** Fix what the review finds; a finding left is written with its reason. Run task 6's script again after the fixes.
- [x] **Step 3.** `report.md`: what was built, the four points with their screenshots, **what the proof found in the three PRs** (each finding: what, where, how to see it, a fix if one is clear), what is left.
- [x] **Step 4.** Project memory `templates-step4-execution` (branch, head, state, what waits), linked from `MEMORY.md`. Push. Reply to Nicolas with the report; the thread stays open for his review.

**Done.** The fresh reviewer found no critical issue, three important and seven minor. Fixed, each with a test or a run that failed first: the templates check failed for whoever has Tessera's packages in a NuGet source of their own (it has a home folder of its own now); its two builds with a pack did not compile the pack (its assets are root assets now, and looked for in the bundle); a pack in a game not made from the template draws nothing until the compositor gets Tessera's render features, which the packs' descriptions and the package's README now say. Two of the minor ones are fixed too, as the README they are about goes in every game made from the template: it gives the code's licence, says where the package comes from and that only Linux was tried. The script's patterns on a project file are plain text searches now. The others wait: what the check prints and leaves behind, the project URL of the packages, Thornwick's door and bramble data in "Tiny Town tiles", and an old version number in `design.md`.

## 7. Done when

- `dotnet test ColorRise.Tessera.slnx`, `dotnet test sample/Thornwick/Thornwick.Tests` and `tests/PackagesCheck/run.sh` pass.
- `tests/TemplatesCheck/run.sh` prints `TESSERA-TEMPLATES-CHECK OK`, or each step that does not pass is a finding Nicolas has seen.
- The three Game Studio points have their screenshots.
- `git diff --stat 570d5d43 HEAD` names only files under `extensions/ColorRise.Tessera/`.
- The review is done and the report is written.

## 8. Not in this step

- Any change to the engine, the generator, the CLI or Game Studio.
- Windows and the WPF Game Studio. A short Windows guide like step 1's can follow if Nicolas wants to try the package there.
- Publishing Tessera's packages, and a stable version.
- Moving the Tessera stack to upstream `master` or `master-4.5`.
- The marketplace and plugin relationships.
