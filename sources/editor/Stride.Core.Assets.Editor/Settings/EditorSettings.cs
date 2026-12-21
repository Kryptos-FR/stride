// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.
#nullable disable

using System.Runtime.CompilerServices;
using Stride.Core.Diagnostics;
using Stride.Core.IO;
using Stride.Core.Presentation.Quantum.ViewModels;
using Stride.Core.Settings;
using Stride.Core.Translation;

namespace Stride.Core.Assets.Editor.Settings;

public static class EditorSettings
{
    // One container with the keys declared in the shared projects (ExternalToolsSettings...), which the WPF editor reads too
    public static SettingsContainer SettingsContainer { get; } = SharedEditorSettings.SettingsContainer;

    public static readonly string AlwaysDeleteWithoutAsking = Tr._p("Settings", "Always delete {0} without asking");
    public static readonly string AlwaysSaveNewScriptsWithoutAsking = Tr._p("Settings", "Always save new scripts without asking");

    // Categories
    public static readonly string Build = Tr._p("Settings", "Build");
    public static readonly string Environment = Tr._p("Settings", "Environment");
    public static readonly string ExternalTools = ExternalToolsSettings.ExternalTools;
    public static readonly string Interface = Tr._p("Settings", "Interface");
    public static readonly string Logging = Tr._p("Settings", "Logging");
    public static readonly string Tools = Tr._p("Settings", "Tools");

    public const string GraphicsApiDefault = "Default";

    static EditorSettings()
    {
        // The External tools keys are declared in the shared project
        RuntimeHelpers.RunClassConstructor(typeof(ExternalToolsSettings).TypeHandle);
        AskBeforeDeletingAssets = new SettingsKey<bool>("Interface/AskBeforeDeletingAssets", SettingsContainer, true)
        {
            DisplayName = $"{Interface}/{Tr._p("Settings", "Ask before deleting assets")}",
            Description = Tr._p("Settings", "Ask before deleting assets"),
        };
        AskBeforeReloadingAssemblies = new SettingsKey<bool>("Interface/AskBeforeReloadingAssemblies", SettingsContainer, true)
        {
            DisplayName = $"{Interface}/{Tr._p("Settings", "Ask before reloading assemblies")}",
            Description = Tr._p("Settings", "Ask before reloading assemblies"),
        };
        AutoReloadAssemblies = new SettingsKey<bool>("Interface/AutoReloadAssemblies", SettingsContainer, true)
        {
            DisplayName = $"{Interface}/{Tr._p("Settings", "Automatically reload assemblies")}",
            Description = Tr._p("Settings", "Automatically reload assemblies"),
        };
        AskBeforeSavingNewScripts = new SettingsKey<bool>("Interface/AskBeforeSavingNewScripts", SettingsContainer, true)
        {
            DisplayName = $"{Interface}/{Tr._p("Settings", "Ask before saving new scripts")}",
            Description = Tr._p("Settings", "Ask before saving new scripts"),
        };
        Language = new SettingsKey<SupportedLanguage>(EditorLanguageSettings.LanguageKeyName, SettingsContainer, SupportedLanguage.MachineDefault)
        {
            DisplayName = $"{Interface}/{Tr._p("Settings", "Language")}",
        };
        ResetEditorLayout = new SettingsCommand("Interface/ResetEditorLayout")
        {
            ActionName = Tr._p("Settings", "Reset"),
            DisplayName = $"{Interface}/{Tr._p("Settings", "Reset Game Studio layout")}"
        };
        ReloadLastSession = new SettingsKey<bool>("Interface/ReloadLastSession", SettingsContainer, false)
        {
            DisplayName = $"{Interface}/{Tr._p("Settings", "Automatically reload last session at startup")}",
        };
        SkipUnchangedBuilds = new SettingsKey<bool>("Build/SkipUnchangedBuilds", SettingsContainer, true)
        {
            DisplayName = $"{Build}/{Tr._p("Settings", "Skip the build when nothing changed")}",
            Description = Tr._p("Settings", "Build project and Start project don't build again when no file of the game changed since its last successful build"),
        };
        // The keys of a runner show in the dialog on the OS it runs on only: a display name without a category keeps them out of it
        RunLinuxGamesInWsl = new SettingsKey<bool>("Build/RunLinuxGamesInWsl", SettingsContainer, false)
        {
            DisplayName = OperatingSystem.IsWindows() ? $"{Build}/{Tr._p("Settings", "Run Linux games in WSL")}" : "RunLinuxGamesInWsl",
            Description = Tr._p("Settings", "Start project starts a Linux game in the Windows Subsystem for Linux (WSL 2), with the .NET runtime installed in it"),
        };
        WslDistribution = new SettingsKey<string>("Build/WslDistribution", SettingsContainer, "")
        {
            DisplayName = OperatingSystem.IsWindows() ? $"{Build}/{Tr._p("Settings", "WSL distribution")}" : "WslDistribution",
            Description = Tr._p("Settings", "The WSL distribution that runs the Linux games; empty for the default one"),
        };
        RunWindowsGamesWithWine = new SettingsKey<bool>("Build/RunWindowsGamesWithWine", SettingsContainer, false)
        {
            DisplayName = OperatingSystem.IsLinux() ? $"{Build}/{Tr._p("Settings", "Run Windows games with Wine")}" : "RunWindowsGamesWithWine",
            Description = Tr._p("Settings", "Start project builds a Windows game with Vulkan and starts it with Wine or Proton, with the Windows .NET runtimes installed in the Wine prefix"),
        };
        WineCommand = new SettingsKey<string>("Build/WineCommand", SettingsContainer, "wine")
        {
            DisplayName = OperatingSystem.IsLinux() ? $"{Build}/{Tr._p("Settings", "Wine command")}" : "WineCommand",
            Description = Tr._p("Settings", "The command that runs Windows programs: wine, or umu-run for Proton (with PROTONPATH set)"),
        };
        WinePrefix = new SettingsKey<string>("Build/WinePrefix", SettingsContainer, "")
        {
            DisplayName = OperatingSystem.IsLinux() ? $"{Build}/{Tr._p("Settings", "Wine prefix")}" : "WinePrefix",
            Description = Tr._p("Settings", "The Wine prefix the Windows games run in; empty for WINEPREFIX, else ~/.wine"),
        };
        FallbackBuildCacheDirectory = new UDirectory(Path.Combine(EditorPath.DefaultTempPath, "BuildCache"));
        UseEffectCompilerServer = new SettingsKey<bool>("Tools/UseEffectCompilerServer", SettingsContainer, false)
        {
            DisplayName = $"{Tools}/{Tr._p("Settings", "Use effect compiler server for mobile platforms")}",
        };
        GraphicsApi = new SettingsKey<string>("Environment/GraphicsApi", SettingsContainer, GraphicsApiDefault)
        {
            DisplayName = $"{Environment}/{Tr._p("Settings", "Graphics API (Game Studio only)")}",
            // "Default" follows the platform default; Windows also offers all three explicitly, other platforms only Vulkan.
            GetAcceptableValues = () => OperatingSystem.IsWindows()
                ? [GraphicsApiDefault, "Direct3D11", "Direct3D12", "Vulkan"]
                : [GraphicsApiDefault, "Vulkan"],
        };
        DebugOutputLevel = new SettingsKey<LogMessageType>("Logging/DebugOutputLevel", SettingsContainer, LogMessageType.Warning)
        {
            DisplayName = $"{Logging}/{Tr._p("Settings", "Debugger output level (Game Studio only)")}",
            Description = Tr._p("Settings", "Minimum level of the messages Game Studio writes to the attached debugger's output"),
        };
        // The module maps are edited in the settings file only: a display name without a category keeps them out of the dialog.
        DebugOutputModuleLevels = new SettingsKey<Dictionary<string, LogMessageType>>("Logging/DebugOutputModuleLevels", SettingsContainer, () => new Dictionary<string, LogMessageType>
        {
            // The graphics device and its validation layer (GraphicsDevice.DebugLogModule): quiet without a debug device.
            ["GraphicsDevice"] = LogMessageType.Debug,
            ["GraphicsDebug"] = LogMessageType.Debug,
        })
        {
            DisplayName = "DebugOutputModuleLevels",
        };
        SourceModuleLevels = new SettingsKey<Dictionary<string, LogMessageType>>("Logging/SourceModuleLevels", SettingsContainer, () => new Dictionary<string, LogMessageType>
        {
            // The global loggers shown in the debug pages need their full history.
            ["EffectCompilerCache"] = LogMessageType.Debug,
            ["Preview"] = LogMessageType.Debug,
            [GraphViewModel.DefaultLoggerName] = LogMessageType.Debug,
        })
        {
            DisplayName = "SourceModuleLevels",
        };
    }

    public static Dictionary<string, LogMessageType> GetModuleLevels(SettingsKey<Dictionary<string, LogMessageType>> key)
    {
        var levels = key.DefaultValue;
        foreach (var (module, level) in key.GetValue() ?? [])
            levels[module] = level;
        return levels;
    }

    public static SettingsKey<UFile> DefaultTextEditor => ExternalToolsSettings.DefaultTextEditor;

    public static SettingsKey<UFile> ShaderEditor => ExternalToolsSettings.ShaderEditor;

    public static SettingsKey<string> DefaultIDE => ExternalToolsSettings.DefaultIDE;

    public static SettingsKey<bool> AskBeforeDeletingAssets { get; }

    public static SettingsKey<bool> AskBeforeReloadingAssemblies { get; }

    public static SettingsKey<bool> AutoReloadAssemblies { get; }

    public static SettingsKey<bool> AskBeforeSavingNewScripts { get; }

    public static SettingsKey<SupportedLanguage> Language { get; }

    public static SettingsCommand ResetEditorLayout { get; }

    public static SettingsKey<bool> ReloadLastSession { get; }

    /// <summary>
    /// Whether Build project and Start project skip the build when nothing changed since the last successful build of the same project.
    /// </summary>
    public static SettingsKey<bool> SkipUnchangedBuilds { get; }

    /// <summary>
    /// Whether Start project starts the Linux games in WSL, on Windows.
    /// </summary>
    public static SettingsKey<bool> RunLinuxGamesInWsl { get; }

    /// <summary>
    /// The WSL distribution that runs the Linux games; empty for the default one.
    /// </summary>
    public static SettingsKey<string> WslDistribution { get; }

    /// <summary>
    /// Whether Start project starts the Windows games with Wine, on Linux.
    /// </summary>
    public static SettingsKey<bool> RunWindowsGamesWithWine { get; }

    /// <summary>
    /// The command that runs the Windows games on Linux: <c>wine</c>, or <c>umu-run</c> for Proton.
    /// </summary>
    public static SettingsKey<string> WineCommand { get; }

    /// <summary>
    /// The Wine prefix the Windows games run in; empty for the <c>WINEPREFIX</c> environment variable, else <c>~/.wine</c>.
    /// </summary>
    public static SettingsKey<string> WinePrefix { get; }

    public static UDirectory FallbackBuildCacheDirectory { get; }

    public static SettingsKey<bool> UseEffectCompilerServer { get; }

    /// <summary>
    /// The graphics API Game Studio itself loads; applied at startup, so it needs a restart.
    /// </summary>
    public static SettingsKey<string> GraphicsApi { get; }

    // The Logging keys are read once at Game Studio startup, so they need a restart.
    public static SettingsKey<LogMessageType> DebugOutputLevel { get; }

    public static SettingsKey<Dictionary<string, LogMessageType>> DebugOutputModuleLevels { get; }

    public static SettingsKey<Dictionary<string, LogMessageType>> SourceModuleLevels { get; }

    public static bool NeedRestart { get; set; }

    public static void Initialize()
    {
        SharedEditorSettings.Load(EditorPath.EditorConfigPath);

        // Settings that requires a restart must register here
        UseEffectCompilerServer.ChangesValidated += (_, _) => NeedRestart = true;
        Language.ChangesValidated += (_, _) => NeedRestart = true;
        GraphicsApi.ChangesValidated += (_, _) => NeedRestart = true;
        DebugOutputLevel.ChangesValidated += (_, _) => NeedRestart = true;
    }

    public static void Save()
    {
        SharedEditorSettings.Save();
    }

    public static IEnumerable<SettingsCommand> GetAllCommands()
    {
        yield return ResetEditorLayout;
    }
}
