// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Stride.Input;

namespace Stride.Gdk.GameInput;

/// <summary>
/// Adds the gamepads of Microsoft's GameInput to Stride, the one gamepad API that Windows and Xbox consoles share.
/// Add it to <see cref="InputManager.Sources"/>.
/// </summary>
public sealed unsafe class GameInputSource : InputSourceBase
{
    private const int EventConnected = 0;
    private const int EventDisconnected = 1;

    // GameInput calls back on its own threads; Stride wants its devices added and removed on the game's thread
    private readonly ConcurrentQueue<(int Event, nint Device)> deviceEvents = new();

    // The native object is known by its address: GameInput gives one IGameInputDevice per device
    private readonly Dictionary<nint, GamePadGameInput> gamePads = [];

    private GCHandle self;
    private ulong callbackToken;
    private void* gameInput;

    /// <summary>Whether the gamepads keep working while another window has the focus. For tests.</summary>
    public bool BackgroundInput { get; init; }

    internal void* NativeGameInput => gameInput;

    /// <inheritdoc/>
    public override void Initialize(InputManager inputManager)
    {
        gameInput = GameInputNative.Create();
        if (BackgroundInput)
            GameInputNative.EnableBackgroundInput(gameInput, true);

        self = GCHandle.Alloc(this);
        ulong token;
        Marshal.ThrowExceptionForHR(GameInputNative.RegisterDeviceCallback(gameInput, GameInputNative.KindGamepad, (void*)GCHandle.ToIntPtr(self), &OnDeviceEvent, &token));
        callbackToken = token;
    }

    /// <inheritdoc/>
    public override void Update()
    {
        while (deviceEvents.TryDequeue(out var item))
        {
            var (deviceEvent, device) = item;
            if (deviceEvent == EventConnected && !gamePads.ContainsKey(device))
            {
                var gamePad = new GamePadGameInput(this, (void*)device); // takes over the callback's reference
                gamePads.Add(device, gamePad);
                RegisterDevice(gamePad);
                continue;
            }

            if (deviceEvent == EventDisconnected && gamePads.Remove(device, out var removed))
            {
                UnregisterDevice(removed);
                removed.ReleaseDevice();
            }

            GameInputNative.Release((void*)device);
        }
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        if (gameInput == null)
            return;

        // Waits for running callbacks, so none uses the handle after this
        GameInputNative.UnregisterCallback(gameInput, callbackToken);
        self.Free();

        while (deviceEvents.TryDequeue(out var item))
            GameInputNative.Release((void*)item.Device);

        base.Dispose();
        foreach (var gamePad in gamePads.Values)
            gamePad.ReleaseDevice();
        gamePads.Clear();

        GameInputNative.Release(gameInput);
        gameInput = null;
    }

    internal bool TryRead(void* device, GameInputGamepadState* state)
    {
        void* reading;
        if (GameInputNative.GetCurrentReading(gameInput, GameInputNative.KindGamepad, device, &reading) < 0)
            return false;

        var hasState = GameInputNative.GetGamepadState(reading, state);
        GameInputNative.Release(reading);
        return hasState;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void OnDeviceEvent(ulong token, void* context, int deviceEvent, void* device)
    {
        if (deviceEvent is not (EventConnected or EventDisconnected))
            return;

        GameInputNative.AddRef(device);
        ((GameInputSource)GCHandle.FromIntPtr((nint)context).Target!).deviceEvents.Enqueue((deviceEvent, (nint)device));
    }
}
