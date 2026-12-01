// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System;
using System.IO;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Graphics.Regression;
using Color = Stride.Core.Mathematics.Color;
using Image = Stride.Graphics.Image;

namespace Stride.Rive.Spike.Tests;

/// <summary>
///   A game whose frames are a coloured background with Rive textures drawn over it by a <see cref="SpriteBatch"/>.
/// </summary>
public sealed class RiveSpikeGame : GameTestBase
{
    public const int Width = 512;
    public const int Height = 512;

    // sRGB-encoded, as Color is
    public static readonly Color BackgroundColor = new(32, 64, 160, 255);

    private SpriteBatch? spriteBatch;

    public RiveSpikeGame()
    {
        GraphicsDeviceManager.PreferredBackBufferWidth = Width;
        GraphicsDeviceManager.PreferredBackBufferHeight = Height;
        GraphicsDeviceManager.DeviceCreationFlags = DeviceCreationFlags.Debug;
        GraphicsDeviceManager.PreferredGraphicsProfile = [GraphicsProfile.Level_11_0];
    }

    public SpriteBatch SpriteBatch => spriteBatch ??= new SpriteBatch(GraphicsDevice);

    /// <summary>
    ///   Whether the back buffer is sRGB: the game blends in linear space and samples Rive's textures through their
    ///   sRGB view. Otherwise it blends the sRGB-encoded colours as they are, as Rive itself does.
    /// </summary>
    public bool IsBackBufferSRgb => GraphicsDevice.Presenter.BackBuffer.Format.IsSRgb;

    /// <summary>
    ///   Clears a target to the background and draws Rive textures over it, premultiplied.
    /// </summary>
    internal void Composite(Texture renderTarget, bool sampleAsSRgb, params ReadOnlySpan<(RiveTarget Target, RectangleF Destination)> layers)
    {
        var commandList = GraphicsContext.CommandList;
        foreach (var (target, _) in layers)
            commandList.ResourceBarrierTransition(target.Texture, BarrierLayout.ShaderResource);
        // An sRGB target takes linear clear values
        var background = (Color4)BackgroundColor;
        commandList.Clear(renderTarget, renderTarget.Format.IsSRgb ? background.ToLinear() : background);
        commandList.SetRenderTargetAndViewport(null, renderTarget);
        // Rive writes premultiplied colours: AlphaBlend is One, InverseSourceAlpha
        SpriteBatch.Begin(GraphicsContext, SpriteSortMode.Immediate, BlendStates.AlphaBlend);
        foreach (var (target, destination) in layers)
            SpriteBatch.Draw(sampleAsSRgb ? target.SRgbView : target.Texture, destination, Color.White);
        SpriteBatch.End();
    }

    /// <summary>
    ///   Composites over the back buffer, the way the game's colour space wants it, and reads the frame back.
    /// </summary>
    internal Image CompositeToBackBuffer(params ReadOnlySpan<(RiveTarget Target, RectangleF Destination)> layers)
    {
        var backBuffer = GraphicsDevice.Presenter.BackBuffer;
        Composite(backBuffer, IsBackBufferSRgb, layers);
        return backBuffer.GetDataAsImage(GraphicsContext.CommandList);
    }

    /// <summary>
    ///   The folder of this run's frames: tests/local/Stride.Rive.Spike.Tests/frames/&lt;Platform&gt;.&lt;API&gt;/.
    /// </summary>
    public string FramesDirectory
    {
        get
        {
            var root = AppContext.BaseDirectory;
            while (root != null && !File.Exists(Path.Combine(root, "Stride.slnx")))
                root = Path.GetDirectoryName(root.TrimEnd(Path.DirectorySeparatorChar));
            root ??= AppContext.BaseDirectory;
            var platform = OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsLinux() ? "Linux" : "macOS";
            var directory = Path.Combine(root, "tests", "local", "Stride.Rive.Spike.Tests", "frames", $"{platform}.{Stride.Graphics.GraphicsDevice.Platform}");
            Directory.CreateDirectory(directory);
            return directory;
        }
    }

    public void SaveFrame(Image image, string name)
        => ImageTester.SaveImage(image, Path.Combine(FramesDirectory, name + ".png"));

    public void Note(string line)
    {
        var text = $"{line}{Environment.NewLine}";
        File.AppendAllText(Path.Combine(FramesDirectory, "notes.txt"), text);
        Console.Write(text);
    }

    protected override void Destroy()
    {
        spriteBatch?.Dispose();
        base.Destroy();
    }

    public static Color GetPixel(Image image, int x, int y)
    {
        var pixel = image.PixelBuffer[0].GetPixel<Color>(x, y);
        return image.Description.Format is PixelFormat.B8G8R8A8_UNorm or PixelFormat.B8G8R8A8_UNorm_SRgb
            ? new Color(pixel.B, pixel.G, pixel.R, pixel.A)
            : pixel;
    }
}
