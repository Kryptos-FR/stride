// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

#if STRIDE_GRAPHICS_API_DIRECT3D11
using Stride.Graphics;

namespace Stride.Rive.Spike.Tests;

internal sealed unsafe partial class RiveHost
{
    private static partial nint CreateContext(GraphicsDevice device)
        => RiveNative.CreateD3D11((nint)GraphicsMarshal.GetNativeDevice(device).Handle, (nint)GraphicsMarshal.GetNativeDeviceContext(device).Handle);

    private static partial Texture CreateTexture(GraphicsDevice device, int width, int height, bool unorderedAccess, uint vulkanUsage)
    {
        var flags = TextureFlags.RenderTarget | TextureFlags.ShaderResource | (unorderedAccess ? TextureFlags.UnorderedAccess : TextureFlags.None);
        var texture = new Texture(device) { IsFormatMutable = true };
        return texture.InitializeFrom(TextureDescription.New2D(width, height, PixelFormat.R8G8B8A8_UNorm, flags));
    }

    // Rive draws on the immediate context: nothing to hand over
    private partial BarrierLayout? HandOverLayout => null;

    private partial (nint Image, uint Format, uint Usage) GetNativeTarget(Texture texture)
        => ((nint)GraphicsMarshal.GetNativeResource(texture).Handle, 0, 0);

    // Rive changed the immediate context's state behind Stride's back
    private partial void Submit(CommandList commandList) => commandList.ClearState();
}
#endif
