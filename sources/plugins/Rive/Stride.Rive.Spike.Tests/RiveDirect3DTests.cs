// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

#if STRIDE_GRAPHICS_API_DIRECT3D11 || STRIDE_GRAPHICS_API_DIRECT3D12
using System.Diagnostics;
using Stride.Graphics.Regression;
using Xunit;
using Image = Stride.Graphics.Image;

namespace Stride.Rive.Spike.Tests;

/// <summary>
///   Direct3D only: a target without unordered access makes Rive draw through its offscreen copy.
/// </summary>
public sealed class RiveDirect3DTests : GameTestBase
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TargetWithOrWithoutUnorderedAccess(bool unorderedAccess)
    {
        var game = new RiveSpikeGame();
        Image? reference = null, variant = null;
        string? notes = null;

        game.FrameGameSystem.Draw(1, () =>
        {
            var commandList = game.GraphicsContext.CommandList;
            using var host = RiveHost.Create(game.GraphicsDevice);
            using var scene = host.Load(RiveSpikeTests.AssetPath("juice"));
            scene.Advance(0.5f);
            using var plain = host.CreateTarget(512, 512);
            using var target = host.CreateTarget(512, 512, unorderedAccess);

            host.Draw(scene, plain, commandList);
            // Twice: the second one runs with the pipelines already built
            host.Draw(scene, target, commandList);
            host.WaitIdle();
            var times = new double[5];
            for (var i = 0; i < times.Length; i++)
            {
                var stopwatch = Stopwatch.StartNew();
                host.Draw(scene, target, commandList);
                host.WaitIdle();
                times[i] = stopwatch.Elapsed.TotalMilliseconds;
            }
            System.Array.Sort(times);

            reference = plain.Texture.GetDataAsImage(commandList);
            variant = target.Texture.GetDataAsImage(commandList);
            notes = $"{game.GraphicsDevice.Adapter.Description}: unordered access {unorderedAccess}, mode {RiveNative.ModeName(host.LastMode)} "
                + $"(supported 0x{host.SupportedModes:X}), target direct {host.LastTargetDirect}, draw and wait median {times[2]:F1} ms";
        });

        RunGameTest(game);

        using (reference)
        using (variant)
        {
            game.SaveFrame(variant!, $"d3d-juice-uav{unorderedAccess}");
            var differing = RiveSpikeTests.CountPixels(reference!, variant!, 12);
            game.Note($"{notes}, {differing} pixels differ from the target with unordered access by more than 12");
            Assert.Equal(0, differing);
        }
    }
}
#endif
