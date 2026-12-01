// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System;
using System.IO;
using Stride.Graphics;

namespace Stride.Rive.Spike.Tests;

/// <summary>
///   Rive's renderer on a Stride graphics device: one native context per device, textures it draws into, and the
///   hand-over of those textures between Stride's command lists and Rive's.
/// </summary>
/// <remarks>
///   <list type="bullet">
///     <item>
///       Vulkan: a command list of Stride's moves the texture to <see cref="BarrierLayout.RenderTarget"/> and is
///       submitted; Rive records into a command buffer of its own, leaves the image in
///       <c>VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL</c>, and submits on Stride's queue under the queue lock
///       (<see cref="VulkanInterop"/>'s protocol).
///     </item>
///     <item>
///       Direct3D 12: a command list of Stride's moves the texture to <see cref="BarrierLayout.Common"/> and is
///       executed; Rive records into a command list of its own, from and back to <c>D3D12_RESOURCE_STATE_COMMON</c>,
///       executed on Stride's queue.
///     </item>
///     <item>
///       Direct3D 11: Rive draws on the immediate context right away; Stride clears its state afterwards.
///     </item>
///   </list>
/// </remarks>
internal sealed partial class RiveHost : IDisposable
{
    // 0xAARRGGBB, Rive's ColorInt
    public const uint Transparent = 0x00000000;

    private CommandList? handOverList;

    private RiveHost(GraphicsDevice device, nint context)
    {
        Device = device;
        Context = context;
    }

    public GraphicsDevice Device { get; }

    public nint Context { get; private set; }

    public int PreferredMode => RiveNative.PreferredMode(Context);

    public uint SupportedModes => RiveNative.SupportedModes(Context);

    public int LastMode => RiveNative.LastMode(Context);

    public int LastTargetDirect => RiveNative.LastTargetDirect(Context);

    public static RiveHost Create(GraphicsDevice device)
    {
        var context = CreateContext(device);
        if (context == 0)
            throw new InvalidOperationException($"Rive can't share the {GraphicsDevice.Platform} device: {RiveNative.LastError}");
        return new RiveHost(device, context);
    }

    private static partial nint CreateContext(GraphicsDevice device);

    /// <summary>
    ///   Creates a texture Rive can draw into: R8G8B8A8 UNorm, render target and shader resource, that can also be
    ///   viewed as sRGB. <paramref name="unorderedAccess"/> adds unordered access on Direct3D (Rive then draws into it
    ///   without its offscreen copy); <paramref name="vulkanUsage"/> adds <c>VkImageUsageFlags</c> on Vulkan.
    /// </summary>
    public RiveTarget CreateTarget(int width, int height, bool unorderedAccess = true, uint vulkanUsage = 0)
        => new(this, CreateTexture(Device, width, height, unorderedAccess, vulkanUsage));

    private static partial Texture CreateTexture(GraphicsDevice device, int width, int height, bool unorderedAccess, uint vulkanUsage);

    public RiveScene Load(string path, string? artboardName = null)
    {
        var bytes = File.ReadAllBytes(path);
        nint scene;
        unsafe
        {
            fixed (byte* data = bytes)
                scene = RiveNative.LoadScene(Context, data, (nuint)bytes.Length, artboardName);
        }
        if (scene == 0)
            throw new InvalidOperationException($"Rive can't load {path}: {RiveNative.LastError}");
        return new RiveScene(scene, Path.GetFileNameWithoutExtension(path));
    }

    /// <summary>
    ///   Draws a scene (or the colour pattern when <paramref name="scene"/> is null) into a target, and submits it
    ///   before Stride's next command lists. <paramref name="commandList"/> is the game's, which Direct3D 11 shares.
    /// </summary>
    public void Draw(RiveScene? scene, RiveTarget target, CommandList commandList, uint clearColor = Transparent)
    {
        BeginDraw(target, commandList);
        var (image, format, usage) = GetNativeTarget(target.Texture);
        var width = (uint)target.Texture.Width;
        var height = (uint)target.Texture.Height;
        var result = scene != null
            ? RiveNative.Draw(Context, scene.Handle, image, format, usage, width, height, clearColor)
            : RiveNative.DrawPattern(Context, image, format, usage, width, height, clearColor);
        if (result == 0)
            throw new InvalidOperationException($"Rive can't draw: {RiveNative.LastError}");
        EndDraw(commandList);
    }

    /// <summary>
    ///   Draws several scenes into their targets, then submits them all at once.
    /// </summary>
    public void DrawMany(ReadOnlySpan<(RiveScene Scene, RiveTarget Target)> draws, CommandList commandList, uint clearColor = Transparent)
    {
        foreach (var (_, target) in draws)
            BeginDraw(target, commandList);
        foreach (var (scene, target) in draws)
        {
            var (image, format, usage) = GetNativeTarget(target.Texture);
            if (RiveNative.Draw(Context, scene.Handle, image, format, usage, (uint)target.Texture.Width, (uint)target.Texture.Height, clearColor) == 0)
                throw new InvalidOperationException($"Rive can't draw: {RiveNative.LastError}");
        }
        EndDraw(commandList);
    }

    private void BeginDraw(RiveTarget target, CommandList commandList)
    {
        var layout = HandOverLayout;
        if (layout is not { } handOver)
            return;
        // Stride's own command list, submitted now: Rive's commands come after it on the queue
        handOverList ??= CommandList.New(Device);
        handOverList.Reset();
        handOverList.ResourceBarrierTransition(target.Texture, handOver);
        Device.ExecuteCommandList(handOverList.Close());
    }

    private void EndDraw(CommandList commandList) => Submit(commandList);

    private partial BarrierLayout? HandOverLayout { get; }

    private partial (nint Image, uint Format, uint Usage) GetNativeTarget(Texture texture);

    private partial void Submit(CommandList commandList);

    public void WaitIdle() => RiveNative.WaitIdle(Context);

    public void Dispose()
    {
        if (Context == 0)
            return;
        RiveNative.DestroyContext(Context);
        Context = 0;
        handOverList?.Dispose();
        handOverList = null;
    }
}

/// <summary>
///   A texture Rive draws into, with the views Stride samples it through.
/// </summary>
internal sealed class RiveTarget : IDisposable
{
    public RiveTarget(RiveHost host, Texture texture)
    {
        Host = host;
        Texture = texture;
        SRgbView = texture.ToTextureView(new TextureViewDescription { Format = PixelFormat.R8G8B8A8_UNorm_SRgb, Flags = TextureFlags.ShaderResource, Type = ViewType.Full });
    }

    public RiveHost Host { get; }

    /// <summary>The texture, viewed as UNorm: the sRGB-encoded colours Rive wrote, as they are.</summary>
    public Texture Texture { get; }

    /// <summary>The texture viewed as sRGB: the sampler decodes Rive's colours to linear.</summary>
    public Texture SRgbView { get; }

    public void Dispose()
    {
        SRgbView.Dispose();
        Texture.Dispose();
    }
}

/// <summary>
///   A Rive file, its default artboard and its default state machine.
/// </summary>
internal sealed class RiveScene : IDisposable
{
    public RiveScene(nint handle, string name)
    {
        Handle = handle;
        Name = name;
    }

    public nint Handle { get; private set; }

    public string Name { get; }

    public float Width => RiveNative.SceneWidth(Handle);

    public float Height => RiveNative.SceneHeight(Handle);

    public bool HasStateMachine => RiveNative.SceneHasStateMachine(Handle) != 0;

    /// <returns>Whether the scene changed and needs a redraw.</returns>
    public bool Advance(float seconds) => RiveNative.Advance(Handle, seconds) != 0;

    public int Pointer(int kind, float x, float y, int targetWidth, int targetHeight)
        => RiveNative.Pointer(Handle, kind, x, y, (uint)targetWidth, (uint)targetHeight);

    public void Dispose()
    {
        if (Handle == 0)
            return;
        RiveNative.DestroyScene(Handle);
        Handle = 0;
    }
}
