// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Diagnostics;
using Stride.Core.Mathematics;
using MyTemplate;
using Stride.Engine;
using Stride.Engine.Design;
using Stride.Games;
using Stride.Gdk.GameInput;
using Stride.Graphics;
using Stride.Input;
using Stride.Rendering;
using Stride.Shaders.Compiler;

namespace GdkSpike;

/// <summary>The New Game sample, with its camera on a GameInput gamepad, and a run that checks it by itself.</summary>
internal sealed class SpikeGame(SpikeOptions options, SpikeLog log, GdkSession session) : Game
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private readonly Stopwatch stepTime = new();
    private readonly GameInputSource gameInput = new() { BackgroundInput = options.Test };
    private SyntheticGamePad? syntheticGamePad;
    private EffectRecorder? effectRecorder;
    private Task signIn = Task.CompletedTask;
    private Entity? camera;
    private Vector3 cameraStart;
    private Quaternion cameraRotationStart;
    private string? screenshot;
    private int step;
    private int stepFrames;
    private bool aPressed;
    private bool aReleased;

    protected override void Initialize()
    {
        base.Initialize();

        if (options.NoShaderCompiler)
            EffectSystem.Compiler = EffectCompilerFactory.CreateEffectCompiler(Content.FileProvider, EffectSystem, null, EffectCompilationMode.None);
        if (options.RecordEffects)
            effectRecorder = new EffectRecorder(EffectSystem);
    }

    protected override void BeginRun()
    {
        base.BeginRun();
        log.Info($"Graphics: {GraphicsDevice.Platform} on {GraphicsDevice.Adapter.Description}, {GraphicsDevice.Features.CurrentProfile}");
        Input.Sources.Add(gameInput);
        session.Start();
        if (options.SignIn)
            signIn = session.SignInAndSaveAsync();
        stepTime.Start();
    }

    protected override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        if (camera == null)
        {
            camera = SceneSystem.SceneInstance?.RootScene?.Entities.FirstOrDefault(x => x.Name == "Camera");
            camera?.Add(new BasicCameraController { Gamepad = true });
        }

        if (options.Test && camera != null)
            RunTest(camera);
    }

    protected override void EndDraw(bool present)
    {
        if (screenshot != null)
        {
            using var stream = File.Create(Path.Combine(log.Directory, screenshot));
            GraphicsDevice.Presenter.BackBuffer.Save(GraphicsContext.CommandList, stream, ImageFileType.Png);
            screenshot = null;
        }
        base.EndDraw(present);
    }

    protected override void Destroy()
    {
        syntheticGamePad?.Dispose();
        base.Destroy();
    }

    private void RunTest(Entity camera)
    {
        stepFrames++;
        var gamePad = Input.GamePads.FirstOrDefault(x => x.Source == gameInput);
        switch (step)
        {
            // The effects compile in the background, so the first frames lack some of the picture
            case 0 when stepFrames >= 120:
                log.Check("Render", true, $"{stepFrames} frames in {stepTime.Elapsed.TotalSeconds:0.0} s");
                screenshot = "start.png";
                syntheticGamePad = new SyntheticGamePad(gameInput);
                NextStep();
                break;

            case 1 when gamePad != null:
                log.Check("GameInput gamepad", true, $"'{gamePad.Name}', index {gamePad.Index}, seen after {stepFrames} frames");
                log.Info($"All gamepads: {string.Join(", ", Input.GamePads.Select(x => $"{x.Name} ({x.Source.GetType().Name})"))}");
                cameraStart = camera.Transform.Position;
                cameraRotationStart = camera.Transform.Rotation;
                syntheticGamePad!.Send(a: true, leftThumb: new(0, -1), rightThumb: new(0.25f, 0));
                NextStep();
                break;

            case 2:
                aPressed |= gamePad?.PressedButtons.Contains(GamePadButton.A) == true;
                // The camera moves by time, so frames would move it more on a slow machine
                if (stepTime.Elapsed < TimeSpan.FromSeconds(0.5) || !aPressed)
                    break;
                screenshot = "moved.png";
                syntheticGamePad!.Send(a: false, default, default);
                NextStep();
                break;

            case 3:
                aReleased |= gamePad?.ReleasedButtons.Contains(GamePadButton.A) == true;
                if (stepFrames < 30 || !aReleased)
                    break;
                var moved = Vector3.Distance(cameraStart, camera.Transform.Position);
                var turned = MathF.Abs(Quaternion.Dot(cameraRotationStart, camera.Transform.Rotation));
                log.Check("Button events", aPressed && aReleased, "A was pressed and released");
                log.Check("Sticks move the camera", moved > 0.5f && turned < 0.9999f, $"moved {moved:0.00} units, rotation dot {turned:0.0000}");
                syntheticGamePad!.Dispose();
                NextStep();
                break;

            case 4 when gamePad == null:
                log.Check("Gamepad removed", true, $"after {stepFrames} frames");
                NextStep();
                break;

            case 5 when signIn.IsCompleted:
                Finish();
                break;

            default:
                if (stepTime.Elapsed < Timeout)
                    break;
                log.Check($"Step {step}", false, $"nothing happened in {Timeout.TotalSeconds} s ({stepFrames} frames)");
                Finish();
                break;
        }
    }

    private void NextStep()
    {
        step++;
        stepFrames = 0;
        stepTime.Restart();
    }

    private void Finish()
    {
        if (effectRecorder != null)
            log.Info($"Effects recorded: {effectRecorder.Save(Path.Combine(log.Directory, "effects.bin"))}");
        Exit();
    }
}
