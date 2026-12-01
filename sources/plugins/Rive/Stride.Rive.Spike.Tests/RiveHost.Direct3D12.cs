// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

#if STRIDE_GRAPHICS_API_DIRECT3D12
using System;
using Stride.Graphics;

namespace Stride.Rive.Spike.Tests;

internal sealed unsafe partial class RiveHost
{
    private static partial nint CreateContext(GraphicsDevice device)
    {
        // Rive executes a command list of its own to build its static buffers
        lock (device.QueueLock)
            return RiveNative.CreateD3D12((nint)GraphicsMarshal.GetNativeDevice(device).Handle, (nint)GraphicsMarshal.GetNativeCommandQueue(device).Handle);
    }

    private static partial Texture CreateTexture(GraphicsDevice device, int width, int height, bool unorderedAccess, uint vulkanUsage)
    {
        var flags = TextureFlags.RenderTarget | TextureFlags.ShaderResource | (unorderedAccess ? TextureFlags.UnorderedAccess : TextureFlags.None);
        var texture = new Texture(device) { IsFormatMutable = true };
        return texture.InitializeFrom(TextureDescription.New2D(width, height, PixelFormat.R8G8B8A8_UNorm, flags));
    }

    // D3D12_RESOURCE_STATE_COMMON for Rive's legacy barriers
    private partial BarrierLayout? HandOverLayout => BarrierLayout.Common;

    private partial (nint Image, uint Format, uint Usage) GetNativeTarget(Texture texture)
        => ((nint)GraphicsMarshal.GetNativeResource(texture).Handle, 0, 0);

    private partial void Submit(CommandList commandList)
    {
        lock (Device.QueueLock)
        {
            if (RiveNative.Submit(Context, 0) == 0)
                throw new InvalidOperationException($"Rive can't submit: {RiveNative.LastError}");
        }
    }
}
#endif
