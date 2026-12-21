// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Diagnostics.CodeAnalysis;
using Stride.Core.Assets.Presentation.ViewModels;
using Stride.Core.Diagnostics;

namespace Stride.Core.Assets.Editor.Components.Build;

/// <summary>
/// Starts the games of another platform on this machine, through a layer that runs them (WSL for Linux games on Windows, Wine for
/// Windows games on Linux), for the Start project command (<see cref="BuildAndRunViewModel"/>).
/// </summary>
/// <remarks>
/// The host of the editor registers one per platform with <see cref="BuildAndRunViewModel.RegisterRunner"/>. While it is enabled, it
/// takes the place of the deploy step of its platform, and the game's output and exit code show in the Output pane as those of a game
/// of the editor's own platform do.
/// </remarks>
[Experimental("STREXP008")]
public interface IGameRunner
{
    /// <summary>
    /// Whether the user turned it on, in the settings.
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// How to turn it on, for the log of a Start project that needs it while it is off.
    /// </summary>
    string EnableHint { get; }

    /// <summary>
    /// Prepares the build of a game: adds what the build needs to run through this layer.
    /// </summary>
    /// <param name="project">The executable project to build.</param>
    /// <param name="request">The build the editor would run without a runner.</param>
    /// <param name="logger">The log of the build, in the Output pane.</param>
    /// <param name="cancellationToken">Canceled by Cancel build.</param>
    /// <returns>The build to run, or <c>null</c> to stop before it starts, once the reason is logged as an error.</returns>
    Task<GameProjectBuildRequest?> PrepareBuildAsync(ProjectViewModel project, GameProjectBuildRequest request, ILogger logger, CancellationToken cancellationToken);

    /// <summary>
    /// Checks that this layer can run a game that was just built, and starts it.
    /// </summary>
    /// <param name="project">The executable project that was built.</param>
    /// <param name="build">The build, with its assembly.</param>
    /// <param name="output">The logger that receives what the game writes to its standard output (info) and error (errors).</param>
    /// <param name="logger">The log of the build, in the Output pane.</param>
    /// <param name="cancellationToken">Canceled by Cancel build.</param>
    /// <returns>The running game, or <c>null</c> when it can't start, once the reason is logged as an error.</returns>
    Task<IGameProcess?> StartAsync(ProjectViewModel project, IGameProjectBuild build, ILogger output, ILogger logger, CancellationToken cancellationToken);
}
