// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Stride.Core.Diagnostics;

namespace Stride.Core.Assets.Editor.Components.Build;

/// <summary>
/// Passes the output of a game on, and adds a warning to it once when the game renders on the CPU: the graphics device it reports
/// is Mesa's software Vulkan driver (llvmpipe, lavapipe).
/// </summary>
/// <param name="output">The logger the output of the game goes to.</param>
/// <param name="notice">The warning.</param>
internal sealed class SoftwareRendererNotice(ILogger output, string notice) : ILogger
{
    // The line of the engine that names the graphics device of the game (GraphicsDevice)
    private const string DeviceLine = "Graphics device:";

    private int noticed;

    /// <inheritdoc/>
    public string? Module => output.Module;

    /// <inheritdoc/>
    public void Log(ILogMessage logMessage)
    {
        output.Log(logMessage);
        var text = logMessage.Text;
        if (text is not null && text.Contains(DeviceLine, StringComparison.Ordinal)
            && (text.Contains("llvmpipe", StringComparison.OrdinalIgnoreCase) || text.Contains("lavapipe", StringComparison.OrdinalIgnoreCase))
            && Interlocked.Exchange(ref noticed, 1) == 0)
        {
            output.Warning(notice);
        }
    }
}
