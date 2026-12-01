// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

#if STRIDE_GRAPHICS_API_VULKAN
using System.Diagnostics;
using Stride.Graphics;
using Stride.Graphics.Regression;
using Xunit;
using Image = Stride.Graphics.Image;

namespace Stride.Rive.Spike.Tests;

/// <summary>
///   Vulkan only: how the target's usage and VK_EXT_rasterization_order_attachment_access change the way Rive draws.
/// </summary>
public sealed class RiveVulkanTests : GameTestBase
{
    private const uint InputAttachment = 0x80; // VK_IMAGE_USAGE_INPUT_ATTACHMENT_BIT
    private const uint Storage = 0x08; // VK_IMAGE_USAGE_STORAGE_BIT

    [Theory]
    [InlineData(0u, false)]
    [InlineData(InputAttachment, false)]
    [InlineData(Storage, false)]
    [InlineData(0u, true)]
    [InlineData(InputAttachment, true)]
    public void TargetUsageAndRasterOrder(uint usage, bool rasterOrder)
    {
        VulkanInterop.EnableRasterizationOrderAttachmentAccess = rasterOrder;
        try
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
                using var target = host.CreateTarget(512, 512, vulkanUsage: usage);

                host.Draw(scene, plain, commandList);
                var referenceMode = host.LastMode;
                // Twice: the second one runs with the pipelines already built
                host.Draw(scene, target, commandList);
                host.WaitIdle();
                var stopwatch = Stopwatch.StartNew();
                host.Draw(scene, target, commandList);
                host.WaitIdle();
                var drawMs = stopwatch.Elapsed.TotalMilliseconds;

                reference = plain.Texture.GetDataAsImage(commandList);
                variant = target.Texture.GetDataAsImage(commandList);
                notes = $"vulkan usage 0x{usage:X} raster order {rasterOrder}: device has it {VulkanInterop.GetEnabledFeatures(game.GraphicsDevice).RasterizationOrderColorAttachmentAccess}, "
                    + $"mode {RiveNative.ModeName(host.LastMode)} (plain target {RiveNative.ModeName(referenceMode)}, supported 0x{host.SupportedModes:X}), "
                    + $"target direct {host.LastTargetDirect}, draw and wait {drawMs:F1} ms";
            });

            RunGameTest(game);

            using (reference)
            using (variant)
            {
                game.SaveFrame(variant!, $"vulkan-juice-usage{usage:X}-rasterorder{rasterOrder}");
                var differing = RiveSpikeTests.CountPixels(reference!, variant!, 12);
                game.Note($"{notes}, {differing} pixels differ from the plain target by more than 12");
                Assert.Equal(0, differing);
            }
        }
        finally
        {
            VulkanInterop.EnableRasterizationOrderAttachmentAccess = false;
        }
    }
}
#endif
