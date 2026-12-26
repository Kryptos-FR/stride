// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Stride.Gdk.GameInput;

[Flags]
internal enum GameInputGamepadButtons : uint
{
    None = 0,
    Menu = 0x1,
    View = 0x2,
    A = 0x4,
    B = 0x8,
    X = 0x10,
    Y = 0x20,
    DPadUp = 0x40,
    DPadDown = 0x80,
    DPadLeft = 0x100,
    DPadRight = 0x200,
    LeftShoulder = 0x400,
    RightShoulder = 0x800,
    LeftThumbstick = 0x1000,
    RightThumbstick = 0x2000,
}

[StructLayout(LayoutKind.Sequential)]
internal struct GameInputGamepadState
{
    public GameInputGamepadButtons Buttons;
    public float LeftTrigger;
    public float RightTrigger;
    public float LeftThumbstickX;
    public float LeftThumbstickY;
    public float RightThumbstickX;
    public float RightThumbstickY;
}

[StructLayout(LayoutKind.Sequential)]
internal struct GameInputRumbleParams
{
    public float LowFrequency;
    public float HighFrequency;
    public float LeftTrigger;
    public float RightTrigger;
}

/// <summary>
/// The part of the GameInput v4 COM interfaces that a gamepad needs, called through their vtables: no marshalling stub is
/// generated at run time, as NativeAOT requires. The slots follow the declaration order in v4/GameInput.h.
/// </summary>
internal static unsafe partial class GameInputNative
{
    public const uint KindGamepad = 0x00040000;

    private static readonly Guid IID_IGameInput = new("F2DAAE4C-4D21-4250-8953-4F791E6279AB");
    private static readonly Guid IID_IGameInputAutomation = new("AC2B5C4A-2B8D-49A1-9ECB-69FF8B7466B0");

    // The redistributable DLL sits next to the game, as GameInput allows since 3.5
    [LibraryImport("GameInputRedist.dll")]
    private static partial int GameInputInitialize(Guid* riid, void** instance);

    public static void* Create()
    {
        void* instance;
        var iid = IID_IGameInput;
        Marshal.ThrowExceptionForHR(GameInputInitialize(&iid, &instance));
        return instance;
    }

    /// <summary>
    /// Gets the interface that adds synthetic devices, for tests. It exists only when the environment variable
    /// GAMEINPUT_AUTOMATION_ENABLE is 1 before the process creates GameInput; otherwise this returns E_NOINTERFACE.
    /// </summary>
    public static int QueryAutomation(void* gameInput, void** automation)
    {
        var iid = IID_IGameInputAutomation;
        return ((delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>)Slot(gameInput, 0))(gameInput, &iid, automation);
    }

    public static void AddRef(void* unknown) => ((delegate* unmanaged[Stdcall]<void*, uint>)Slot(unknown, 1))(unknown);

    public static void Release(void* unknown) => ((delegate* unmanaged[Stdcall]<void*, uint>)Slot(unknown, 2))(unknown);

    // IGameInput
    public static int GetCurrentReading(void* gameInput, uint kind, void* device, void** reading)
        => ((delegate* unmanaged[Stdcall]<void*, uint, void*, void**, int>)Slot(gameInput, 4))(gameInput, kind, device, reading);

    public static int RegisterDeviceCallback(void* gameInput, uint kind, void* context, delegate* unmanaged[Stdcall]<ulong, void*, int, void*, void> callback, ulong* token)
        => ((delegate* unmanaged[Stdcall]<void*, void*, uint, void*, void*, ulong*, int>)Slot(gameInput, 8))(gameInput, null, kind, context, callback, token);

    public static void UnregisterCallback(void* gameInput, ulong token)
        => ((delegate* unmanaged[Stdcall]<void*, ulong, byte>)Slot(gameInput, 9))(gameInput, token);

    public static void EnableBackgroundInput(void* gameInput, bool enable)
        => ((delegate* unmanaged[Stdcall]<void*, byte, void>)Slot(gameInput, 13))(gameInput, enable ? (byte)1 : (byte)0);

    // IGameInputReading
    public static bool GetGamepadState(void* reading, GameInputGamepadState* state)
        => ((delegate* unmanaged[Stdcall]<void*, GameInputGamepadState*, byte>)Slot(reading, 18))(reading, state) != 0;

    // IGameInputDevice
    public static ushort GetVendorId(void* device) => ((delegate* unmanaged[Stdcall]<void*, ushort>)Slot(device, 3))(device);

    public static ushort GetProductId(void* device) => ((delegate* unmanaged[Stdcall]<void*, ushort>)Slot(device, 4))(device);

    /// <summary>Gets the first 16 bytes of the APP_LOCAL_DEVICE_ID, whose 32 bytes are a hash.</summary>
    public static Guid GetDeviceId(void* device)
    {
        var id = stackalloc byte[32];
        ((delegate* unmanaged[Stdcall]<void*, byte*, void>)Slot(device, 9))(device, id);
        return new Guid(new ReadOnlySpan<byte>(id, 16));
    }

    public static string GetDisplayName(void* device)
    {
        var buffer = stackalloc byte[256];
        buffer[0] = 0;
        ((delegate* unmanaged[Stdcall]<void*, uint, byte*, uint>)Slot(device, 18))(device, 256, buffer);
        buffer[255] = 0;
        return Marshal.PtrToStringUTF8((nint)buffer) ?? "";
    }

    public static bool IsConnected(void* device) => ((delegate* unmanaged[Stdcall]<void*, byte>)Slot(device, 43))(device) != 0;

    public static void SetRumbleState(void* device, GameInputRumbleParams* rumble)
        => ((delegate* unmanaged[Stdcall]<void*, GameInputRumbleParams*, void>)Slot(device, 47))(device, rumble);

    // IGameInputAutomation
    public static int AddDevice(void* automation, uint kind, byte* deviceId)
        => ((delegate* unmanaged[Stdcall]<void*, uint, byte*, int>)Slot(automation, 3))(automation, kind, deviceId);

    public static int RemoveDevice(void* automation, byte* deviceId)
        => ((delegate* unmanaged[Stdcall]<void*, byte*, int>)Slot(automation, 4))(automation, deviceId);

    public static int InjectGamepadReading(void* automation, byte* deviceId, GameInputGamepadState* state)
        => ((delegate* unmanaged[Stdcall]<void*, byte*, GameInputGamepadState*, int>)Slot(automation, 5))(automation, deviceId, state);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void* Slot(void* unknown, int index) => (*(void***)unknown)[index];
}
