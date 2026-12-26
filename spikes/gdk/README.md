# GDK spike: a Stride sample as an Xbox on PC game

The New Game sample as Microsoft wants an Xbox game on PC to be: Direct3D 12, NativeAOT, the Gaming Runtime, gamepads
through GameInput, and an `.msixvc` package. This is a test of the approach, not code to merge.

| Folder | What it is |
|---|---|
| `Stride.Gdk` | A Stride input source for GameInput gamepads, made from public Stride API only |
| `GdkSpike.Game` | The New Game sample; `build.ps1` copies its assets |
| `GdkSpike.Windows` | The game: window, Gaming Runtime, sign-in, save, and the checks |
| `GdkSpike.EffectLog` | Turns the effects a run used into an effect log, so that the asset build compiles them |

## What you need

- Windows 11, the .NET 10 SDK, PowerShell 7, and Visual Studio's C++ tools (NativeAOT needs its linker).
- `git lfs pull --include samples/NewGame`.
- No GDK installation: its tools come from Microsoft's NuGet packages. **Their license applies: don't share the GDK's
  files, `out\layout`, or the package.**

## Build and check

```powershell
cd spikes\gdk
.\build.ps1
```

This makes `out\layout\GdkSpike.exe` and `out\package\*.msixvc`, after two test runs with an invented gamepad.
`.\build.ps1 Publish,Run` repeats only those steps.

## Checks that need a real PC

These need the Xbox app (it installs Gaming Services), Windows' Developer Mode, and an Xbox account signed in to the Xbox
app.

1. **A real gamepad.** Run `out\layout\GdkSpike.exe` and use the sticks: the camera moves. A makes it faster. Unplug the
   gamepad and plug it in again.
2. **Install the package.** Then start "Stride GDK spike" from the Start menu.

   ```powershell
   external\gdk-core\native\bin\wdapp.exe install (Get-Item out\package\*.msixvc).FullName
   ```

   Remove it with `wdapp.exe list`, then `wdapp.exe uninstall <package full name>`.
3. **Sign in and save.** The invented identity in `MicrosoftGame.config` can't sign in. Put the `Identity`, `StoreId`,
   `MSAAppId` and `TitleId` of a title of yours from Partner Center in `out\layout\MicrosoftGame.config`, or those that
   Microsoft publishes for its own sample (`external\xbox-gdk-dotnet\samples\GDK.Net.UserSample\MicrosoftGame.config`),
   for a local test only. Then run `out\layout\GdkSpike.exe --sign-in`.

The game writes what happened to `%LOCALAPPDATA%\StrideGdkSpike\log.txt`.
