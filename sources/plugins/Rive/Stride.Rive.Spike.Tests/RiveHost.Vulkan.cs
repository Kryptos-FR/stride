// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

#if STRIDE_GRAPHICS_API_VULKAN
using System;
using Stride.Graphics;

namespace Stride.Rive.Spike.Tests;

internal sealed partial class RiveHost
{
    private static partial nint CreateContext(GraphicsDevice device)
    {
        var handles = VulkanInterop.GetDevice(device);
        var enabled = VulkanInterop.GetEnabledFeatures(device);
        var features = new RiveNative.VulkanFeatures
        {
            ApiVersion = handles.ApiVersion,
            IndependentBlend = enabled.IndependentBlend ? 1u : 0u,
            FillModeNonSolid = enabled.FillModeNonSolid ? 1u : 0u,
            FragmentStoresAndAtomics = enabled.FragmentStoresAndAtomics ? 1u : 0u,
            ShaderClipDistance = enabled.ShaderClipDistance ? 1u : 0u,
            SamplerAnisotropy = enabled.SamplerAnisotropy ? 1u : 0u,
            DepthBiasClamp = enabled.DepthBiasClamp ? 1u : 0u,
            DrawIndirectFirstInstance = enabled.DrawIndirectFirstInstance ? 1u : 0u,
            RasterizationOrderColorAttachmentAccess = enabled.RasterizationOrderColorAttachmentAccess ? 1u : 0u,
            FragmentShaderPixelInterlock = enabled.FragmentShaderPixelInterlock ? 1u : 0u,
        };
        // vkGetInstanceProcAddr gives its own address
        var getInstanceProcAddr = VulkanInterop.GetProcAddress(device, "vkGetInstanceProcAddr", handles.Instance, 0);
        return RiveNative.CreateVulkan(handles.Instance, handles.PhysicalDevice, handles.Device, handles.QueueFamilyIndex, in features, getInstanceProcAddr);
    }

    private static partial Texture CreateTexture(GraphicsDevice device, int width, int height, bool unorderedAccess, uint vulkanUsage)
        => VulkanInterop.CreateRenderTarget(device, width, height, vulkanUsage);

    private partial BarrierLayout? HandOverLayout => BarrierLayout.RenderTarget;

    private partial (nint Image, uint Format, uint Usage) GetNativeTarget(Texture texture)
    {
        var image = VulkanInterop.GetImage(texture);
        return ((nint)image.Image, image.Format, image.Usage);
    }

    private partial void Submit(CommandList commandList)
    {
        var queue = VulkanInterop.GetDevice(Device).Queue;
        lock (VulkanInterop.GetQueueLock(Device))
        {
            if (RiveNative.Submit(Context, queue) == 0)
                throw new InvalidOperationException($"Rive can't submit: {RiveNative.LastError}");
        }
    }
}
#endif
