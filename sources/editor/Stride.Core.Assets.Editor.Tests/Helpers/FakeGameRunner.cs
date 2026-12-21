// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Stride.Core.Assets.Editor.Components.Build;
using Stride.Core.Assets.Presentation.ViewModels;
using Stride.Core.Diagnostics;

namespace Stride.Core.Assets.Editor.Tests.Helpers;

/// <summary>
/// A runner that builds with a property of its own and starts its games with a <see cref="FakeGameLauncher"/>, as WSL or Wine would.
/// </summary>
public sealed class FakeGameRunner : IGameRunner
{
    /// <summary>
    /// The property the runner adds to the builds.
    /// </summary>
    public const string Property = "StrideGraphicsApi";

    public const string Hint = "Turn the runner on in the settings.";

    /// <summary>
    /// The launcher of the games the runner starts.
    /// </summary>
    public FakeGameLauncher Launcher { get; } = new();

    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Whether the start fails, with an error.
    /// </summary>
    public bool FailToStart { get; set; }

    public string EnableHint => Hint;

    public Task<GameProjectBuildRequest?> PrepareBuildAsync(ProjectViewModel project, GameProjectBuildRequest request, ILogger logger, CancellationToken cancellationToken)
    {
        var properties = new Dictionary<string, string>(request.Properties) { [Property] = "Vulkan" };
        return Task.FromResult<GameProjectBuildRequest?>(request with { Properties = properties });
    }

    public Task<IGameProcess?> StartAsync(ProjectViewModel project, IGameProjectBuild build, ILogger output, ILogger logger, CancellationToken cancellationToken)
    {
        if (FailToStart)
        {
            logger.Error("The runner isn't installed.");
            return Task.FromResult<IGameProcess?>(null);
        }
        return Task.FromResult<IGameProcess?>(Launcher.Start(build.AssemblyPath, output));
    }
}
