// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Diagnostics;
using Stride.Core.Assets.Editor.Components.Build;
using Stride.Core.Assets.Editor.Tests.Helpers;
using Stride.Core.Diagnostics;

namespace Stride.Core.Assets.Editor.Tests;

/// <summary>
/// The runners that start the games of the other desktop platform on this machine: a Linux game in WSL, a Windows game with Wine.
/// WSL, Wine and the game are fakes; the build folder and the Wine prefix are real folders.
/// </summary>
public sealed class GameRunnerTests : IDisposable
{
    private const string ProjectName = EditorSessionFixture.PackageName;
    private const string LinuxRuntimes = "Microsoft.AspNetCore.App 10.0.1 [/usr/lib/dotnet/shared/Microsoft.AspNetCore.App]\nMicrosoft.NETCore.App 10.0.1 [/usr/lib/dotnet/shared/Microsoft.NETCore.App]\n";

    private readonly string directory = Path.Combine(Path.GetTempPath(), "StrideGameRunnerTests", Guid.NewGuid().ToString("N"));
    private readonly List<(ProcessStartInfo StartInfo, ILogger Output)> starts = [];

    public void Dispose()
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, true);
    }

    [Fact]
    public async Task WslStartsTheGameInItsBuildFolderWithTheDotnetOfTheDefaultDistribution()
    {
        await using var fixture = await EditorSessionFixture.OpenExecutableAsync(PlatformType.Linux);
        var build = WriteBuild("Bin/Linux/Debug", """{ "runtimeOptions": { "tfm": "net10.0", "framework": { "name": "Microsoft.NETCore.App", "version": "10.0.0" } } }""");
        var wslCalls = new List<IReadOnlyList<string>>();
        var runner = new WslGameRunner(() => true, () => "", () => [new("Debian", 2, false), new("Ubuntu", 2, true)], () => "wsl.exe",
            (_, arguments, _) => { wslCalls.Add(arguments); return Task.FromResult((0, LinuxRuntimes)); }, Start);
        var logger = new LoggerResult();
        var output = new LoggerResult();

        var game = await runner.StartAsync(fixture.Session.CurrentProject!, build, output, logger, CancellationToken.None);

        Assert.NotNull(game);
        Assert.Equal(["-d", "Ubuntu", "--exec", "dotnet", "--list-runtimes"], Assert.Single(wslCalls));
        var (startInfo, gameOutput) = Assert.Single(starts);
        Assert.Equal("wsl.exe", startInfo.FileName);
        // wsl.exe refuses a relative --cd
        Assert.Equal(["-d", "Ubuntu", "--cd", Path.Combine(directory, "Bin", "Linux", "Debug"), "--exec", "dotnet", "Game.dll"], startInfo.ArgumentList);
        Assert.Equal("1", startInfo.Environment["WSL_UTF8"]);
        Assert.False(logger.HasErrors);

        // A game on the CPU renderer gets one notice
        gameOutput.Info("Graphics device: Mesa llvmpipe (LLVM 20.1.2, 256 bits) (Vulkan)");
        gameOutput.Info("Graphics device: Mesa llvmpipe (LLVM 20.1.2, 256 bits) (Vulkan)");
        Assert.Single(output.Messages, x => x.Type == LogMessageType.Warning);
        Assert.Equal(2, output.Messages.Count(x => x.Type == LogMessageType.Info));
    }

    [Fact]
    public async Task WslSaysWhichRuntimeTheDistributionLacks()
    {
        await using var fixture = await EditorSessionFixture.OpenExecutableAsync(PlatformType.Linux);
        var build = WriteBuild("Bin/Linux/Debug", """{ "runtimeOptions": { "framework": { "name": "Microsoft.NETCore.App", "version": "10.0.0" } } }""");
        var runner = new WslGameRunner(() => true, () => "ubuntu", () => [new("Ubuntu", 2, true)], () => "wsl.exe",
            (_, _, _) => Task.FromResult((0, "Microsoft.NETCore.App 8.0.12 [/usr/lib/dotnet/shared/Microsoft.NETCore.App]\n")), Start);
        var logger = new LoggerResult();

        Assert.Null(await runner.StartAsync(fixture.Session.CurrentProject!, build, new LoggerResult(), logger, CancellationToken.None));

        Assert.Empty(starts);
        Assert.Contains(logger.Messages, x => x.Type == LogMessageType.Error
            && x.Text == $"Ubuntu has no .NET 10 runtime to run {ProjectName}: install it in WSL (on Ubuntu: sudo apt install dotnet-runtime-10.0).");
    }

    [Fact]
    public void WslNeedsAnInstalledWsl2Distribution()
    {
        WslDistribution[] distributions = [new("Ubuntu", 2, true), new("Legacy", 1, false)];
        var logger = new LoggerResult();

        Assert.Null(WslGameRunner.FindDistribution(distributions, "Fedora", logger));
        Assert.Null(WslGameRunner.FindDistribution(distributions, "Legacy", logger));
        Assert.Null(WslGameRunner.FindDistribution([], "", logger));

        Assert.Equal([
            "The WSL distribution Fedora of the Build settings isn't installed. Installed: Ubuntu, Legacy.",
            "Legacy runs on WSL 1, which can't show the window of a game: run wsl --set-version Legacy 2 in a terminal.",
            "No WSL distribution is installed: run wsl --install in a terminal to install Ubuntu.",
        ], logger.Messages.Select(x => x.Text));
    }

    [Fact]
    public async Task WineBuildsTheGameWithVulkan()
    {
        await using var fixture = await EditorSessionFixture.OpenExecutableAsync(PlatformType.Windows);
        var runner = CreateWineRunner();
        var request = new GameProjectBuildRequest("MyGame.Windows.csproj", "Windows", new Dictionary<string, string> { ["SolutionPlatform"] = "Any CPU" });

        var prepared = await runner.PrepareBuildAsync(fixture.Session.CurrentProject!, request, new LoggerResult(), CancellationToken.None);

        // Direct3D effects don't compile on Linux; the Windows Forms reference needs Windows targeting
        Assert.NotNull(prepared);
        Assert.Equal("Vulkan", prepared.Properties["StrideGraphicsApi"]);
        Assert.Equal("true", prepared.Properties["EnableWindowsTargeting"]);
        Assert.Equal("Any CPU", prepared.Properties["SolutionPlatform"]);
    }

    [Fact]
    public async Task WineStartsTheGameWithTheWindowsDotnetOfThePrefix()
    {
        await using var fixture = await EditorSessionFixture.OpenExecutableAsync(PlatformType.Windows);
        var build = WriteBuild("Bin/Windows/Debug", WindowsRuntimeConfig);
        var prefix = WritePrefix("Microsoft.NETCore.App", "Microsoft.WindowsDesktop.App");
        var runner = CreateWineRunner(prefix: prefix);
        var logger = new LoggerResult();

        Assert.NotNull(await runner.StartAsync(fixture.Session.CurrentProject!, build, new LoggerResult(), logger, CancellationToken.None));

        var (startInfo, _) = Assert.Single(starts);
        Assert.Equal(Path.Combine(directory, "bin", "wine"), startInfo.FileName);
        Assert.Equal([@"C:\Program Files\dotnet\dotnet.exe", "Game.dll"], startInfo.ArgumentList);
        Assert.Equal(Path.Combine(directory, "Bin", "Windows", "Debug"), startInfo.WorkingDirectory);
        Assert.Equal(prefix, startInfo.Environment["WINEPREFIX"]);
        Assert.Equal("-all", startInfo.Environment["WINEDEBUG"]);
        Assert.False(logger.HasErrors);
    }

    [Fact]
    public async Task WineSaysWhichRuntimeThePrefixLacks()
    {
        await using var fixture = await EditorSessionFixture.OpenExecutableAsync(PlatformType.Windows);
        var build = WriteBuild("Bin/Windows/Debug", WindowsRuntimeConfig);
        var prefix = WritePrefix("Microsoft.NETCore.App");
        var runner = CreateWineRunner(prefix: prefix);
        var logger = new LoggerResult();

        Assert.Null(await runner.StartAsync(fixture.Session.CurrentProject!, build, new LoggerResult(), logger, CancellationToken.None));

        Assert.Empty(starts);
        var error = Assert.Single(logger.Messages, x => x.Type == LogMessageType.Error);
        Assert.StartsWith($"The Wine prefix {prefix} has no Microsoft.WindowsDesktop.App 10 runtime", error.Text);
    }

    [Fact]
    public void WineUsesThePrefixOfTheSettingsThenWineprefixThenTheDefaultOne()
    {
        var home = Path.Combine(directory, "home");

        Assert.Equal(Path.Combine(home, "games"), CreateWineRunner(prefix: "~/games", environment: new() { ["HOME"] = home, ["WINEPREFIX"] = "/opt/wine" }).GetPrefix());
        Assert.Equal("/opt/wine", CreateWineRunner(environment: new() { ["HOME"] = home, ["WINEPREFIX"] = "/opt/wine" }).GetPrefix());
        Assert.Equal(Path.Combine(home, ".wine"), CreateWineRunner(environment: new() { ["HOME"] = home }).GetPrefix());
    }

    private const string WindowsRuntimeConfig = """
        {
          "runtimeOptions": {
            "tfm": "net10.0",
            "frameworks": [
              { "name": "Microsoft.NETCore.App", "version": "10.0.0" },
              { "name": "Microsoft.WindowsDesktop.App", "version": "10.0.0" }
            ]
          }
        }
        """;

    private IGameProcess Start(ProcessStartInfo startInfo, ILogger output)
    {
        starts.Add((startInfo, output));
        return new FakeGameProcess(1000 + starts.Count, startInfo.FileName, output);
    }

    /// <summary>
    /// A Wine runner whose <c>wine</c> is a file of the test folder, on its <c>PATH</c>.
    /// </summary>
    private WineGameRunner CreateWineRunner(string prefix = "", Dictionary<string, string>? environment = null)
    {
        var bin = Path.Combine(directory, "bin");
        Directory.CreateDirectory(bin);
        File.WriteAllText(Path.Combine(bin, "wine"), "");
        environment ??= [];
        environment["PATH"] = bin;
        return new WineGameRunner(() => true, () => "wine", () => prefix, x => environment.GetValueOrDefault(x), Start);
    }

    /// <summary>
    /// A Wine prefix with the Windows runtimes given, in version 10.
    /// </summary>
    private string WritePrefix(params string[] runtimes)
    {
        var prefix = Path.Combine(directory, "prefix");
        foreach (var runtime in runtimes)
            Directory.CreateDirectory(Path.Combine(prefix, "drive_c", WineGameRunner.DotNetFolder, "shared", runtime, "10.0.16"));
        Directory.CreateDirectory(Path.Combine(prefix, "drive_c"));
        return prefix;
    }

    private FakeGameProjectBuild WriteBuild(string folder, string runtimeConfig)
    {
        var path = Path.Combine(directory, folder);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, "Game.dll"), "");
        File.WriteAllText(Path.Combine(path, "Game.runtimeconfig.json"), runtimeConfig);
        return new FakeGameProjectBuild(Path.Combine(path, "Game.dll"), new LoggerResult(), new Dictionary<string, IReadOnlyList<string>>());
    }
}
