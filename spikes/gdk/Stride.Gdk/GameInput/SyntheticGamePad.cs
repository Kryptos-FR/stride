using System.Runtime.InteropServices;
using Stride.Core.Mathematics;

namespace Stride.Gdk.GameInput;

/// <summary>
/// A gamepad that GameInput invents, to test a game without one. The environment variable GAMEINPUT_AUTOMATION_ENABLE
/// must be 1 before the process creates GameInput.
/// </summary>
public sealed unsafe class SyntheticGamePad : IDisposable
{
    private readonly byte[] deviceId = new byte[32];
    private void* automation;

    public SyntheticGamePad(GameInputSource source)
    {
        void* result;
        Marshal.ThrowExceptionForHR(GameInputNative.QueryAutomation(source.NativeGameInput, &result));
        automation = result;
        fixed (byte* id = deviceId)
            Marshal.ThrowExceptionForHR(GameInputNative.AddDevice(automation, GameInputNative.KindGamepad, id));
    }

    /// <summary>Sends a new state of the gamepad: whether A is down, and the sticks.</summary>
    public void Send(bool a, Vector2 leftThumb, Vector2 rightThumb)
    {
        var state = new GameInputGamepadState
        {
            Buttons = a ? GameInputGamepadButtons.A : GameInputGamepadButtons.None,
            LeftThumbstickX = leftThumb.X,
            LeftThumbstickY = leftThumb.Y,
            RightThumbstickX = rightThumb.X,
            RightThumbstickY = rightThumb.Y,
        };
        fixed (byte* id = deviceId)
            Marshal.ThrowExceptionForHR(GameInputNative.InjectGamepadReading(automation, id, &state));
    }

    /// <summary>Unplugs the gamepad.</summary>
    public void Dispose()
    {
        if (automation == null)
            return;

        fixed (byte* id = deviceId)
            GameInputNative.RemoveDevice(automation, id);
        GameInputNative.Release(automation);
        automation = null;
    }
}
