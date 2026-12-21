// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Diagnostics;
using System.Text;
using Microsoft.Win32;
using Stride.Core.Assets.Editor.Settings;
using Stride.Core.Assets.Presentation.ViewModels;
using Stride.Core.Diagnostics;
using Stride.Core.Translation;

namespace Stride.Core.Assets.Editor.Components.Build;

/// <summary>
/// Starts the Linux games of a Windows editor in the Windows Subsystem for Linux: <c>wsl.exe</c> runs <c>dotnet</c> on the game in
/// its build folder, and WSLg shows its window on the Windows desktop.
/// </summary>
/// <remarks>
/// The game is the one the editor built, framework-dependent: the distribution needs the .NET runtime. WSL has no Vulkan driver for
/// the GPU unless a Mesa with Dozen is installed, so the game usually renders on the CPU (llvmpipe); its output says so.
/// </remarks>
internal sealed class WslGameRunner : IGameRunner
{
    private readonly Func<bool> isEnabled;
    private readonly Func<string> distributionSetting;
    private readonly Func<IReadOnlyList<WslDistribution>> listDistributions;
    private readonly Func<string?> findWsl;
    private readonly Func<string, IReadOnlyList<string>, CancellationToken, Task<(int ExitCode, string Output)>> runWsl;
    private readonly Func<ProcessStartInfo, ILogger, IGameProcess> startProcess;

    public WslGameRunner()
        : this(EditorSettings.RunLinuxGamesInWsl.GetValue, EditorSettings.WslDistribution.GetValue, ListDistributions, FindWsl, RunWslAsync, GameProcessLauncher.Start)
    {
    }

    /// <param name="isEnabled">Whether the setting is on.</param>
    /// <param name="distributionSetting">The distribution of the settings; empty for the default one.</param>
    /// <param name="listDistributions">Lists the installed distributions.</param>
    /// <param name="findWsl">Finds <c>wsl.exe</c>; <c>null</c> when WSL isn't installed.</param>
    /// <param name="runWsl">Runs <c>wsl.exe</c> (its path, its arguments) and gives its exit code and output.</param>
    /// <param name="startProcess">Starts the game and sends its output to the logger.</param>
    internal WslGameRunner(Func<bool> isEnabled, Func<string> distributionSetting, Func<IReadOnlyList<WslDistribution>> listDistributions, Func<string?> findWsl,
        Func<string, IReadOnlyList<string>, CancellationToken, Task<(int ExitCode, string Output)>> runWsl, Func<ProcessStartInfo, ILogger, IGameProcess> startProcess)
    {
        this.isEnabled = isEnabled;
        this.distributionSetting = distributionSetting;
        this.listDistributions = listDistributions;
        this.findWsl = findWsl;
        this.runWsl = runWsl;
        this.startProcess = startProcess;
    }

    /// <inheritdoc/>
    public bool IsEnabled => isEnabled();

    /// <inheritdoc/>
    public string EnableHint => Tr._p("Message", "To start Linux games in WSL, turn on Run Linux games in WSL in the Build settings.");

    /// <inheritdoc/>
    public Task<GameProjectBuildRequest?> PrepareBuildAsync(ProjectViewModel project, GameProjectBuildRequest request, ILogger logger, CancellationToken cancellationToken)
    {
        // A Linux game builds on Windows as it is
        return Task.FromResult<GameProjectBuildRequest?>(request);
    }

    /// <inheritdoc/>
    public async Task<IGameProcess?> StartAsync(ProjectViewModel project, IGameProjectBuild build, ILogger output, ILogger logger, CancellationToken cancellationToken)
    {
        if (findWsl() is not { } wslPath)
        {
            logger.Error(Tr._p("Message", "WSL isn't installed: run wsl --install in a terminal to install it with Ubuntu."));
            return null;
        }

        var distribution = FindDistribution(listDistributions(), distributionSetting(), logger);
        if (distribution is null)
            return null;

        // The game is framework-dependent: the distribution runs it with its own dotnet
        var (exitCode, runtimes) = await runWsl(wslPath, ["-d", distribution.Name, "--exec", "dotnet", "--list-runtimes"], cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var missing = exitCode != 0
            ? GameFrameworks.Read(build.AssemblyPath)
            : GameFrameworks.Read(build.AssemblyPath).Where(x => !HasRuntime(runtimes, x.Name, x.MajorVersion)).ToList();
        if (exitCode != 0 || missing.Count > 0)
        {
            var major = missing.Count > 0 ? missing[0].MajorVersion : Environment.Version.Major;
            logger.Error(string.Format(Tr._p("Message", "{0} has no .NET {1} runtime to run {2}: install it in WSL (on Ubuntu: sudo apt install dotnet-runtime-{1}.0)."), distribution.Name, major, project.Name));
            return null;
        }

        var startInfo = new ProcessStartInfo(wslPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        // wsl.exe needs an absolute folder for --cd
        startInfo.ArgumentList.Add("-d");
        startInfo.ArgumentList.Add(distribution.Name);
        startInfo.ArgumentList.Add("--cd");
        startInfo.ArgumentList.Add(Path.GetDirectoryName(Path.GetFullPath(build.AssemblyPath))!);
        startInfo.ArgumentList.Add("--exec");
        startInfo.ArgumentList.Add("dotnet");
        startInfo.ArgumentList.Add(Path.GetFileName(build.AssemblyPath));
        // The messages of wsl.exe itself are UTF-16 otherwise
        startInfo.Environment["WSL_UTF8"] = "1";

        logger.Info(string.Format(Tr._p("Message", "Starting {0} in WSL ({1})..."), project.Name, distribution.Name));
        var notice = Tr._p("Message", "The game renders on the CPU (llvmpipe): WSL has no Vulkan driver for the GPU unless a Mesa with Dozen is installed.");
        return startProcess(startInfo, new SoftwareRendererNotice(output, notice));
    }

    /// <summary>
    /// The distribution of the settings, or the default one; logs why there is none.
    /// </summary>
    internal static WslDistribution? FindDistribution(IReadOnlyList<WslDistribution> distributions, string name, ILogger logger)
    {
        if (distributions.Count == 0)
        {
            logger.Error(Tr._p("Message", "No WSL distribution is installed: run wsl --install in a terminal to install Ubuntu."));
            return null;
        }

        var distribution = string.IsNullOrWhiteSpace(name)
            ? distributions.FirstOrDefault(x => x.IsDefault) ?? distributions[0]
            : distributions.FirstOrDefault(x => string.Equals(x.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        if (distribution is null)
        {
            logger.Error(string.Format(Tr._p("Message", "The WSL distribution {0} of the Build settings isn't installed. Installed: {1}."), name, string.Join(", ", distributions.Select(x => x.Name))));
            return null;
        }
        if (distribution.Version < 2)
        {
            logger.Error(string.Format(Tr._p("Message", "{0} runs on WSL 1, which can't show the window of a game: run wsl --set-version {0} 2 in a terminal."), distribution.Name));
            return null;
        }
        return distribution;
    }

    private static bool HasRuntime(string runtimes, string name, int majorVersion)
    {
        // Lines such as "Microsoft.NETCore.App 10.0.1 [/usr/lib/dotnet/shared/Microsoft.NETCore.App]"
        var prefix = $"{name} {majorVersion}.";
        return runtimes.Split('\n').Any(x => x.TrimStart().StartsWith(prefix, StringComparison.Ordinal));
    }

    private static string? FindWsl()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        var path = Path.Combine(Environment.SystemDirectory, "wsl.exe");
        return File.Exists(path) ? path : null;
    }

    /// <summary>
    /// The distributions WSL registers for the user, from the registry, as <c>wsl --list --verbose</c> lists them.
    /// </summary>
    private static IReadOnlyList<WslDistribution> ListDistributions()
    {
        if (!OperatingSystem.IsWindows())
            return [];

        using var lxss = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Lxss");
        if (lxss is null)
            return [];
        var defaultId = lxss.GetValue("DefaultDistribution") as string;
        var distributions = new List<WslDistribution>();
        foreach (var id in lxss.GetSubKeyNames())
        {
            using var key = lxss.OpenSubKey(id);
            if (key?.GetValue("DistributionName") is string name)
            {
                // Version 2 is WSL 2; a distribution registered before WSL 2 has no value
                var version = key.GetValue("Version") is int value ? value : 1;
                distributions.Add(new WslDistribution(name, version, string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase)));
            }
        }
        return distributions;
    }

    private static async Task<(int ExitCode, string Output)> RunWslAsync(string wslPath, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(wslPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);
        startInfo.Environment["WSL_UTF8"] = "1";

        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errors = process.StandardError.ReadToEndAsync(cancellationToken);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            process.Kill(true);
            throw;
        }
        return (process.ExitCode, await output + await errors);
    }
}

/// <summary>
/// A Linux distribution installed in WSL.
/// </summary>
/// <param name="Name">Its name, as <c>wsl -d</c> takes it.</param>
/// <param name="Version">The version of WSL it runs on: 1 or 2.</param>
/// <param name="IsDefault">Whether it is the default distribution.</param>
internal sealed record WslDistribution(string Name, int Version, bool IsDefault);
