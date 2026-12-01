// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System;
using System.Diagnostics;
using System.IO;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Graphics.Regression;
using Xunit;
using Color = Stride.Core.Mathematics.Color;
using Image = Stride.Graphics.Image;

namespace Stride.Rive.Spike.Tests;

/// <summary>
///   Spike: Rive's own renderer draws .riv files into Stride textures on Stride's device, and the game draws those
///   textures over its frame. Each test saves its frames and notes in tests/local/Stride.Rive.Spike.Tests/frames/ for
///   the report; the GPU validation layers run in Debug and fail a test on any message.
/// </summary>
public sealed class RiveSpikeTests : GameTestBase
{
    private const int TargetSize = 512;

    // Time each animated scene is advanced by before it is drawn, the same on every API
    private const float AnimationTime = 0.5f;

    public static TheoryData<string, string?> Files => new()
    {
        // Vector shapes, gradients
        { "juice", null },
        { "off_road_car", null },
        // Text
        { "new_text", null },
        // Clipping
        { "circle_clips", null },
        { "clipping_and_draw_order", null },
        // Feathering
        { "feather_render_test", null },
        { "text_feather_falloff", null },
        // A state machine that reacts to a pointer
        { "click_event", "art-2" },
        { "electrified_button_simple", null },
    };

    internal static string AssetPath(string name) => Path.Combine(AppContext.BaseDirectory, "Assets", name + ".riv");

    [Theory]
    [MemberData(nameof(Files))]
    public void FileIsDrawnOverTheFrame(string file, string? artboard)
    {
        var game = new RiveSpikeGame();
        Image? frame = null;
        string? notes = null;

        game.FrameGameSystem.Draw(1, () =>
        {
            using var host = RiveHost.Create(game.GraphicsDevice);
            using var scene = host.Load(AssetPath(file), artboard);
            scene.Advance(AnimationTime);
            using var target = host.CreateTarget(TargetSize, TargetSize);

            var stopwatch = Stopwatch.StartNew();
            host.Draw(scene, target, game.GraphicsContext.CommandList);
            var recordMs = stopwatch.Elapsed.TotalMilliseconds;

            frame = game.CompositeToBackBuffer((target, new RectangleF(0, 0, TargetSize, TargetSize)));
            host.WaitIdle();
            notes = $"{file}: {scene.Width}x{scene.Height}, state machine {scene.HasStateMachine}, mode {RiveNative.ModeName(host.LastMode)} "
                + $"(preferred {RiveNative.ModeName(host.PreferredMode)}, supported 0x{host.SupportedModes:X}), target direct {host.LastTargetDirect}, "
                + $"record {recordMs:F1} ms, back buffer {game.GraphicsDevice.Presenter.BackBuffer.Format}, adapter {game.GraphicsDevice.Adapter.Description}";
        });

        RunGameTest(game);

        Assert.NotNull(frame);
        using (frame)
        {
            game.SaveFrame(frame, file);
            game.Note(notes!);
            // Rive drew something over the background
            var changed = CountPixels(frame, pixel => Difference(pixel, RiveSpikeGame.BackgroundColor) > 12);
            Assert.True(changed > 100, $"{file}: only {changed} pixels differ from the background.");
        }
    }

    /// <summary>
    ///   The known colours of the pattern, composited in linear space (sRGB back buffer, sRGB view) and in gamma
    ///   space (UNorm target, UNorm view, as Rive and browsers blend).
    /// </summary>
    [Fact]
    public void ColoursAndAlphaComeOutRight()
    {
        var game = new RiveSpikeGame();
        Image? linearFrame = null, gammaFrame = null;
        bool backBufferIsSRgb = false;

        // One composite and read-back per frame: on Direct3D 12 a second SpriteBatch composite after a read-back in
        // the same frame drew nothing (a Stride matter, Rive's texture was fine)
        RiveHost? host = null;
        RiveTarget? target = null;
        var destination = new RectangleF(0, 0, 256, 128);
        game.FrameGameSystem.Draw(1, () =>
        {
            backBufferIsSRgb = game.IsBackBufferSRgb;
            host = RiveHost.Create(game.GraphicsDevice);
            target = host.CreateTarget(256, 128);
            host.Draw(scene: null, target, game.GraphicsContext.CommandList);

            using var srgbTarget = Texture.New2D(game.GraphicsDevice, 256, 128, PixelFormat.R8G8B8A8_UNorm_SRgb, TextureFlags.RenderTarget | TextureFlags.ShaderResource);
            game.Composite(srgbTarget, sampleAsSRgb: true, (target, destination));
            linearFrame = srgbTarget.GetDataAsImage(game.GraphicsContext.CommandList);
        });
        game.FrameGameSystem.Draw(2, () =>
        {
            using var unormTarget = Texture.New2D(game.GraphicsDevice, 256, 128, PixelFormat.R8G8B8A8_UNorm, TextureFlags.RenderTarget | TextureFlags.ShaderResource);
            game.Composite(unormTarget, sampleAsSRgb: false, (target!, destination));
            gammaFrame = unormTarget.GetDataAsImage(game.GraphicsContext.CommandList);
        });
        game.FrameGameSystem.Draw(3, () =>
        {
            // The texture itself, as Rive left it
            using var raw = target!.Texture.GetDataAsImage(game.GraphicsContext.CommandList);
            game.SaveFrame(raw, "pattern-texture");
            game.Note($"pattern texture: opaque {RiveSpikeGame.GetPixel(raw, 32, 16)}, half-transparent {RiveSpikeGame.GetPixel(raw, 224, 16)}, "
                + $"disc edge {RiveSpikeGame.GetPixel(raw, 128 + 32, 64)}");
            host!.WaitIdle();
            target.Dispose();
            host.Dispose();
        });

        RunGameTest(game);

        using (linearFrame)
        using (gammaFrame)
        {
            game.SaveFrame(linearFrame!, "pattern-linear");
            game.SaveFrame(gammaFrame!, "pattern-gamma");

            var background = RiveSpikeGame.BackgroundColor;
            var opaque = new Color(0x30, 0x80, 0xC0, 0xFF);
            var alpha = 0x80 / 255f;

            // Gamma: premultiplied sRGB-encoded orange over the sRGB-encoded background, as Rive's own blending does
            var expectedGamma = new Color(
                (byte)Math.Round(255 * alpha + background.R * (1 - alpha)),
                (byte)Math.Round(128 * alpha + background.G * (1 - alpha)),
                (byte)Math.Round(0 + background.B * (1 - alpha)), 255);
            // Linear, as the sampler does it: decode(premultiplied value) + (1 - a) * decode(background)
            var expectedLinearNaive = Encode(
                Decode(MathF.Round(255 * alpha) / 255f) + (1 - alpha) * Decode(background.R / 255f),
                Decode(MathF.Round(128 * alpha) / 255f) + (1 - alpha) * Decode(background.G / 255f),
                0 + (1 - alpha) * Decode(background.B / 255f));
            // Linear, done right: a * decode(colour) + (1 - a) * decode(background)
            var expectedLinearRight = Encode(
                alpha * Decode(1f) + (1 - alpha) * Decode(background.R / 255f),
                alpha * Decode(128 / 255f) + (1 - alpha) * Decode(background.G / 255f),
                0 + (1 - alpha) * Decode(background.B / 255f));

            var gammaOpaque = RiveSpikeGame.GetPixel(gammaFrame!, 32, 16);
            var gammaHalf = RiveSpikeGame.GetPixel(gammaFrame!, 224, 16);
            var linearOpaque = RiveSpikeGame.GetPixel(linearFrame!, 32, 16);
            var linearHalf = RiveSpikeGame.GetPixel(linearFrame!, 224, 16);
            game.Note($"colours (back buffer sRGB {backBufferIsSRgb}): opaque expected {opaque}, gamma {gammaOpaque}, linear {linearOpaque}; "
                + $"half-transparent gamma {gammaHalf} expected {expectedGamma}; linear {linearHalf} expected (sampler) {expectedLinearNaive}, (right) {expectedLinearRight}");

            AssertClose(opaque, gammaOpaque, 1, "opaque, gamma");
            AssertClose(opaque, linearOpaque, 1, "opaque, linear");
            AssertClose(expectedGamma, gammaHalf, 2, "half-transparent, gamma");
            AssertClose(expectedLinearNaive, linearHalf, 2, "half-transparent, linear");
        }

        static float Decode(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
        static byte EncodeOne(float c) => (byte)Math.Round(255 * Math.Clamp(c <= 0.0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1 / 2.4f) - 0.055f, 0, 1));
        static Color Encode(float r, float g, float b) => new(EncodeOne(r), EncodeOne(g), EncodeOne(b), (byte)255);
    }

    /// <summary>
    ///   A scene that settled skips its redraw until a pointer event wakes it.
    /// </summary>
    [Fact]
    public void SettledSceneWakesOnPointer()
    {
        var game = new RiveSpikeGame();
        Image? before = null, after = null;
        int framesToSettle = -1, hit = -1;
        bool stillSettled = true, wokeUp = false;

        RiveHost? host = null;
        RiveScene? scene = null;
        RiveTarget? target = null;
        game.FrameGameSystem.Draw(1, () =>
        {
            host = RiveHost.Create(game.GraphicsDevice);
            scene = host.Load(AssetPath("click_event"), "art-2");
            target = host.CreateTarget(TargetSize, TargetSize);

            for (var i = 0; i < 600; i++)
            {
                if (!scene.Advance(1 / 60f))
                {
                    framesToSettle = i;
                    break;
                }
            }
            stillSettled = !scene.Advance(1 / 60f);
            host.Draw(scene, target, game.GraphicsContext.CommandList);
            before = game.CompositeToBackBuffer((target, new RectangleF(0, 0, TargetSize, TargetSize)));
        });
        game.FrameGameSystem.Draw(2, () =>
        {
            // (75, 75) in the artboard: the hover target of art-2 (rive-runtime's artboard_transform_test.cpp)
            var scale = TargetSize / Math.Max(scene!.Width, scene.Height);
            var x = TargetSize / 2f + (75 - scene.Width / 2) * scale;
            var y = TargetSize / 2f + (75 - scene.Height / 2) * scale;
            hit = scene.Pointer(RiveNative.PointerMove, x, y, TargetSize, TargetSize);
            wokeUp = scene.Advance(1 / 60f);
            for (var i = 0; i < 120 && scene.Advance(1 / 60f); i++) { }

            host!.Draw(scene, target!, game.GraphicsContext.CommandList);
            after = game.CompositeToBackBuffer((target!, new RectangleF(0, 0, TargetSize, TargetSize)));
            host.WaitIdle();
            target!.Dispose();
            scene.Dispose();
            host.Dispose();
        });

        RunGameTest(game);

        using (before)
        using (after)
        {
            game.SaveFrame(before!, "pointer-before");
            game.SaveFrame(after!, "pointer-after");
            var changed = CountPixels(before!, after!, 12);
            game.Note($"still frames: settled after {framesToSettle} advances, stays settled {stillSettled}, pointer hit {hit}, woke up {wokeUp}, {changed} pixels changed");
            Assert.True(framesToSettle >= 0, "The scene never settled.");
            Assert.True(stillSettled);
            Assert.True(wokeUp, "The pointer didn't wake the scene.");
            Assert.True(changed > 100, $"Only {changed} pixels changed after the pointer.");
        }
    }

    /// <summary>
    ///   Two scenes into two textures in one frame, submitted together.
    /// </summary>
    [Fact]
    public void TwoScenesInOneFrame()
    {
        var game = new RiveSpikeGame();
        Image? frame = null;

        game.FrameGameSystem.Draw(1, () =>
        {
            using var host = RiveHost.Create(game.GraphicsDevice);
            using var first = host.Load(AssetPath("juice"));
            using var second = host.Load(AssetPath("off_road_car"));
            first.Advance(AnimationTime);
            second.Advance(AnimationTime);
            using var left = host.CreateTarget(256, 256);
            using var right = host.CreateTarget(256, 256);
            host.DrawMany([(first, left), (second, right)], game.GraphicsContext.CommandList);
            frame = game.CompositeToBackBuffer(
                (left, new RectangleF(0, 128, 256, 256)),
                (right, new RectangleF(256, 128, 256, 256)));
            host.WaitIdle();
        });

        RunGameTest(game);

        using (frame)
        {
            game.SaveFrame(frame!, "two-scenes");
            Assert.True(CountPixels(frame!, 0, 128, 256, 256, p => Difference(p, RiveSpikeGame.BackgroundColor) > 12) > 100);
            Assert.True(CountPixels(frame!, 256, 128, 256, 256, p => Difference(p, RiveSpikeGame.BackgroundColor) > 12) > 100);
        }
    }

    /// <summary>
    ///   The same scene drawn a few frames in a row, the texture going back and forth between Rive and the game's
    ///   sampling: checks the hand-over keeps the validation layers quiet over frames, not only on the first one.
    /// </summary>
    [Fact]
    public void SceneIsRedrawnOverSeveralFrames()
    {
        var game = new RiveSpikeGame();
        RiveHost? host = null;
        RiveScene? scene = null;
        RiveTarget? target = null;
        Image? last = null;

        for (var frameIndex = 1; frameIndex <= 6; frameIndex++)
        {
            var index = frameIndex;
            game.FrameGameSystem.Draw(frameIndex, () =>
            {
                host ??= RiveHost.Create(game.GraphicsDevice);
                scene ??= host.Load(AssetPath("off_road_car"));
                target ??= host.CreateTarget(TargetSize, TargetSize);
                scene.Advance(1 / 30f);
                host.Draw(scene, target, game.GraphicsContext.CommandList);
                var commandList = game.GraphicsContext.CommandList;
                if (index < 6)
                {
                    game.Composite(game.GraphicsDevice.Presenter.BackBuffer, game.IsBackBufferSRgb, (target, new RectangleF(0, 0, TargetSize, TargetSize)));
                }
                else
                {
                    last = game.CompositeToBackBuffer((target, new RectangleF(0, 0, TargetSize, TargetSize)));
                    host.WaitIdle();
                    target.Dispose();
                    scene.Dispose();
                    host.Dispose();
                }
            });
        }

        RunGameTest(game);

        using (last)
        {
            Assert.NotNull(last);
            game.SaveFrame(last!, "off_road_car-frame6");
        }
    }

    /// <summary>
    ///   One context drawing a scene into targets of changing sizes (a resized view), then a target released and a
    ///   new one made, the way a resize does it.
    /// </summary>
    [Fact]
    public void TargetIsResized()
    {
        var game = new RiveSpikeGame();
        Image? frame = null;

        game.FrameGameSystem.Draw(1, () =>
        {
            using var host = RiveHost.Create(game.GraphicsDevice);
            using var scene = host.Load(AssetPath("juice"));
            scene.Advance(AnimationTime);
            var first = host.CreateTarget(512, 512);
            host.Draw(scene, first, game.GraphicsContext.CommandList);
            host.WaitIdle();
            first.Dispose();
            using var wide = host.CreateTarget(320, 160);
            host.Draw(scene, wide, game.GraphicsContext.CommandList);
            using var tall = host.CreateTarget(160, 320);
            host.Draw(scene, tall, game.GraphicsContext.CommandList);
            frame = game.CompositeToBackBuffer(
                (wide, new RectangleF(0, 0, 320, 160)),
                (tall, new RectangleF(340, 0, 160, 320)));
            host.WaitIdle();
        });

        RunGameTest(game);

        using (frame)
        {
            game.SaveFrame(frame!, "resized");
            Assert.True(CountPixels(frame!, 0, 0, 320, 160, p => Difference(p, RiveSpikeGame.BackgroundColor) > 12) > 100);
            Assert.True(CountPixels(frame!, 340, 0, 160, 320, p => Difference(p, RiveSpikeGame.BackgroundColor) > 12) > 100);
        }
    }

    internal static int Difference(Color a, Color b) => Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));

    private static void AssertClose(Color expected, Color actual, int tolerance, string what)
        => Assert.True(Difference(expected, actual) <= tolerance, $"{what}: expected {expected}, got {actual}.");

    internal static int CountPixels(Image image, Func<Color, bool> predicate)
        => CountPixels(image, 0, 0, image.Description.Width, image.Description.Height, predicate);

    internal static int CountPixels(Image image, int left, int top, int width, int height, Func<Color, bool> predicate)
    {
        var count = 0;
        for (var y = top; y < top + height; y++)
            for (var x = left; x < left + width; x++)
                if (predicate(RiveSpikeGame.GetPixel(image, x, y)))
                    count++;
        return count;
    }

    internal static int CountPixels(Image a, Image b, int tolerance)
    {
        var count = 0;
        for (var y = 0; y < a.Description.Height; y++)
            for (var x = 0; x < a.Description.Width; x++)
                if (Difference(RiveSpikeGame.GetPixel(a, x, y), RiveSpikeGame.GetPixel(b, x, y)) > tolerance)
                    count++;
        return count;
    }
}
