// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using Stride.Input;

namespace Stride.Gdk.GameInput;

/// <summary>A gamepad read through GameInput.</summary>
internal sealed unsafe class GamePadGameInput : GamePadDeviceBase
{
    private static readonly (GameInputGamepadButtons Native, GamePadButton Stride)[] ButtonMap =
    [
        (GameInputGamepadButtons.Menu, GamePadButton.Start),
        (GameInputGamepadButtons.View, GamePadButton.Back),
        (GameInputGamepadButtons.A, GamePadButton.A),
        (GameInputGamepadButtons.B, GamePadButton.B),
        (GameInputGamepadButtons.X, GamePadButton.X),
        (GameInputGamepadButtons.Y, GamePadButton.Y),
        (GameInputGamepadButtons.DPadUp, GamePadButton.PadUp),
        (GameInputGamepadButtons.DPadDown, GamePadButton.PadDown),
        (GameInputGamepadButtons.DPadLeft, GamePadButton.PadLeft),
        (GameInputGamepadButtons.DPadRight, GamePadButton.PadRight),
        (GameInputGamepadButtons.LeftShoulder, GamePadButton.LeftShoulder),
        (GameInputGamepadButtons.RightShoulder, GamePadButton.RightShoulder),
        (GameInputGamepadButtons.LeftThumbstick, GamePadButton.LeftThumb),
        (GameInputGamepadButtons.RightThumbstick, GamePadButton.RightThumb),
    ];

    private readonly GameInputSource source;
    private readonly void* device;
    private GamePadState rawState;

    /// <param name="device">The native device; the gamepad takes over the caller's reference.</param>
    public GamePadGameInput(GameInputSource source, void* device)
    {
        this.source = source;
        this.device = device;
        Id = GameInputNative.GetDeviceId(device);
        Name = GameInputNative.GetDisplayName(device) is { Length: > 0 } name ? name : "GameInput gamepad";
        ProductId = new Guid(GameInputNative.GetVendorId(device), (short)GameInputNative.GetProductId(device), 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }

    public override string Name { get; }

    public override Guid Id { get; }

    public override Guid ProductId { get; }

    public override IInputSource Source => source;

    protected override GamePadState RawState => rawState;

    public override void Update(List<InputEvent> inputEvents)
    {
        ClearButtonStates();

        // GameInput stops giving new readings when the process has no focus, so there is no focus test here
        GameInputGamepadState state;
        if (!source.TryRead(device, &state))
            return;

        foreach (var (native, button) in ButtonMap)
        {
            var isDown = (state.Buttons & native) != 0;
            if (isDown == ((rawState.Buttons & button) != 0))
                continue;

            var buttonEvent = InputEventPool<GamePadButtonEvent>.GetOrCreate(this);
            buttonEvent.Button = button;
            buttonEvent.IsDown = isDown;
            inputEvents.Add(buttonEvent);
            if (rawState.Update(buttonEvent))
                UpdateButtonState(buttonEvent);
        }

        UpdateAxis(GamePadAxis.LeftThumbX, rawState.LeftThumb.X, state.LeftThumbstickX, inputEvents);
        UpdateAxis(GamePadAxis.LeftThumbY, rawState.LeftThumb.Y, state.LeftThumbstickY, inputEvents);
        UpdateAxis(GamePadAxis.RightThumbX, rawState.RightThumb.X, state.RightThumbstickX, inputEvents);
        UpdateAxis(GamePadAxis.RightThumbY, rawState.RightThumb.Y, state.RightThumbstickY, inputEvents);
        UpdateAxis(GamePadAxis.LeftTrigger, rawState.LeftTrigger, state.LeftTrigger, inputEvents);
        UpdateAxis(GamePadAxis.RightTrigger, rawState.RightTrigger, state.RightTrigger, inputEvents);
    }

    public override void SetVibration(float smallLeft, float smallRight, float largeLeft, float largeRight)
    {
        // Same meaning as the XInput gamepad, which has two motors: the triggers' motors stay off
        var rumble = new GameInputRumbleParams
        {
            LowFrequency = Math.Clamp((smallLeft + largeLeft) * 0.5f, 0, 1),
            HighFrequency = Math.Clamp((smallRight + largeRight) * 0.5f, 0, 1),
        };
        GameInputNative.SetRumbleState(device, &rumble);
    }

    internal void ReleaseDevice() => GameInputNative.Release(device);

    private void UpdateAxis(GamePadAxis axis, float current, float value, List<InputEvent> inputEvents)
    {
        if (current == value)
            return;

        var axisEvent = InputEventPool<GamePadAxisEvent>.GetOrCreate(this);
        axisEvent.Axis = axis;
        axisEvent.Value = value;
        rawState.Update(axisEvent);
        inputEvents.Add(axisEvent);
    }
}
