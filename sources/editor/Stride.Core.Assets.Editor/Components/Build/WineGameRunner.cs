// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Diagnostics;
using Stride.Core.Assets.Editor.Settings;
using Stride.Core.Assets.Presentation.ViewModels;
using Stride.Core.Diagnostics;
using Stride.Core.Translation;

namespace Stride.Core.Assets.Editor.Components.Build;

/// <summary>
/// Starts the Windows games of a Linux editor with Wine (or Proton through <c>umu-run</c>): the game is built with Vulkan, which Wine
/// passes to the GPU driver of the machine, and runs on the Windows .NET runtimes of the Wine prefix.
/// </summary>
/// <remarks>
/// Direct3D effects can only be compiled on Windows, so the build that runs with Wine is a Vulkan one: it checks the Windows side of
/// the game (window, input, files, Windows libraries), not its Direct3D renderer.
/// </remarks>
internal sealed class WineGameRunner : IGameRunner
{
    /// <summary>
    /// Where the Windows .NET runtimes are in a Wine prefix: the folder of <c>dotnet.exe</c>, under <c>drive_c</c>.
    /// </summary>
    internal const string DotNetFolder = "Program Files/dotnet";

    private readonly Func<bool> isEnabled;
    private readonly Func<string> commandSetting;
    private readonly Func<string> prefixSetting;
    private readonly Func<string, string?> getEnvironmentVariable;
    private readonly Func<ProcessStartInfo, ILogger, IGameProcess> startProcess;

    public WineGameRunner()
        : this(EditorSettings.RunWindowsGamesWithWine.GetValue, EditorSettings.WineCommand.GetValue, EditorSettings.WinePrefix.GetValue, Environment.GetEnvironmentVariable, GameProcessLauncher.Start)
    {
    }

    /// <param name="isEnabled">Whether the setting is on.</param>
    /// <param name="commandSetting">The command of the settings that runs Windows programs.</param>
    /// <param name="prefixSetting">The Wine prefix of the settings; empty for the default one.</param>
    /// <param name="getEnvironmentVariable">Reads an environment variable of the editor (<c>PATH</c>, <c>WINEPREFIX</c>, <c>HOME</c>).</param>
    /// <param name="startProcess">Starts the game and sends its output to the logger.</param>
    internal WineGameRunner(Func<bool> isEnabled, Func<string> commandSetting, Func<string> prefixSetting, Func<string, string?> getEnvironmentVariable, Func<ProcessStartInfo, ILogger, IGameProcess> startProcess)
    {
        this.isEnabled = isEnabled;
        this.commandSetting = commandSetting;
        this.prefixSetting = prefixSetting;
        this.getEnvironmentVariable = getEnvironmentVariable;
        this.startProcess = startProcess;
    }

    /// <inheritdoc/>
    public bool IsEnabled => isEnabled();

    /// <inheritdoc/>
    public string EnableHint => Tr._p("Message", "To start Windows games with Wine, turn on Run Windows games with Wine in the Build settings.");

    /// <inheritdoc/>
    public Task<GameProjectBuildRequest?> PrepareBuildAsync(ProjectViewModel project, GameProjectBuildRequest request, ILogger logger, CancellationToken cancellationToken)
    {
        var properties = new Dictionary<string, string>(request.Properties)
        {
            // Direct3D effects compile on Windows only; Wine passes Vulkan to the GPU driver
            ["StrideGraphicsApi"] = "Vulkan",
            // The Windows Forms reference of a Windows game resolves on Linux
            ["EnableWindowsTargeting"] = "true",
        };
        logger.Info(string.Format(Tr._p("Message", "{0} is built with Vulkan to run with Wine: Direct3D can only be built on Windows."), project.Name));
        return Task.FromResult<GameProjectBuildRequest?>(request with { Properties = properties });
    }

    /// <inheritdoc/>
    public Task<IGameProcess?> StartAsync(ProjectViewModel project, IGameProjectBuild build, ILogger output, ILogger logger, CancellationToken cancellationToken)
    {
        var command = commandSetting().Trim();
        if (command.Length == 0)
            command = "wine";
        if (FindCommand(command) is not { } commandPath)
        {
            logger.Error(string.Format(Tr._p("Message", "{0} isn't found: install Wine 10 or later, or set the Wine command in the Build settings."), command));
            return Task.FromResult<IGameProcess?>(null);
        }

        var prefix = GetPrefix();
        var driveC = Path.Combine(prefix, "drive_c");
        if (!Directory.Exists(driveC))
        {
            logger.Error(string.Format(Tr._p("Message", "The Wine prefix {0} doesn't exist: create it with WINEPREFIX={0} wineboot, or set the Wine prefix in the Build settings."), prefix));
            return Task.FromResult<IGameProcess?>(null);
        }

        // The game is framework-dependent: the prefix needs the Windows runtimes it names (.NET and the .NET Desktop runtime)
        var dotNet = Path.Combine(driveC, DotNetFolder);
        foreach (var (name, majorVersion) in GameFrameworks.Read(build.AssemblyPath))
        {
            if (!HasRuntime(dotNet, name, majorVersion))
            {
                logger.Error(string.Format(Tr._p("Message", "The Wine prefix {0} has no {1} {2} runtime: install the Windows x64 .NET {2} runtimes in it, or unzip them into {3}."), prefix, name, majorVersion, dotNet));
                return Task.FromResult<IGameProcess?>(null);
            }
        }

        var startInfo = new ProcessStartInfo(commandPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(build.AssemblyPath))!,
        };
        startInfo.ArgumentList.Add(@"C:\Program Files\dotnet\dotnet.exe");
        startInfo.ArgumentList.Add(Path.GetFileName(build.AssemblyPath));
        startInfo.Environment["WINEPREFIX"] = prefix;
        // Wine's own fixme lines would fill the Output pane
        if (getEnvironmentVariable("WINEDEBUG") is null)
            startInfo.Environment["WINEDEBUG"] = "-all";

        logger.Info(string.Format(Tr._p("Message", "Starting {0} with {1} (prefix {2})..."), project.Name, command, prefix));
        var notice = Tr._p("Message", "The game renders on the CPU (llvmpipe): Wine found no Vulkan driver for the GPU.");
        return Task.FromResult<IGameProcess?>(startProcess(startInfo, new SoftwareRendererNotice(output, notice)));
    }

    /// <summary>
    /// The Wine prefix of the games: the one of the settings, else <c>WINEPREFIX</c>, else <c>~/.wine</c>.
    /// </summary>
    internal string GetPrefix()
    {
        var prefix = prefixSetting().Trim();
        if (prefix.Length == 0)
            prefix = getEnvironmentVariable("WINEPREFIX") ?? "";
        if (prefix.Length == 0)
            prefix = Path.Combine(getEnvironmentVariable("HOME") ?? "", ".wine");
        else if (prefix.StartsWith("~/", StringComparison.Ordinal))
            prefix = Path.Combine(getEnvironmentVariable("HOME") ?? "", prefix[2..]);
        return Path.GetFullPath(prefix);
    }

    private string? FindCommand(string command)
    {
        if (command.Contains('/'))
            return File.Exists(command) ? Path.GetFullPath(command) : null;
        foreach (var folder in (getEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var path = Path.Combine(folder, command);
            if (File.Exists(path))
                return path;
        }
        return null;
    }

    private static bool HasRuntime(string dotNetFolder, string name, int majorVersion)
    {
        var folder = Path.Combine(dotNetFolder, "shared", name);
        return Directory.Exists(folder) && Directory.EnumerateDirectories(folder, $"{majorVersion}.*").Any();
    }
}
