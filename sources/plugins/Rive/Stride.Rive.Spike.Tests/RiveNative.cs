// Copyright (c) .NET Foundation and Contributors (https://dotnetfoundation.org/ & https://stride3d.net)
// Distributed under the MIT license. See the LICENSE.md file in the project root for more information.

using System.Runtime.InteropServices;

namespace Stride.Rive.Spike.Tests;

/// <summary>
///   The C ABI of the spike's native library (sources/plugins/Rive/native/rive_stride.h).
/// </summary>
internal static unsafe partial class RiveNative
{
    private const string Library = "rive_stride";

    public const int ModeRasterOrdering = 0;
    public const int ModeAtomics = 1;
    public const int ModeClockwise = 2;
    public const int ModeClockwiseAtomic = 3;
    public const int ModeDepthStencil = 4;

    public const int PointerDown = 0;
    public const int PointerMove = 1;
    public const int PointerUp = 2;

    [StructLayout(LayoutKind.Sequential)]
    public struct VulkanFeatures
    {
        public uint ApiVersion;
        public uint IndependentBlend;
        public uint FillModeNonSolid;
        public uint FragmentStoresAndAtomics;
        public uint ShaderClipDistance;
        public uint SamplerAnisotropy;
        public uint DepthBiasClamp;
        public uint DrawIndirectFirstInstance;
        public uint RasterizationOrderColorAttachmentAccess;
        public uint FragmentShaderPixelInterlock;
    }

    [LibraryImport(Library, EntryPoint = "rive_stride_last_error")]
    private static partial nint LastErrorNative();

    public static string LastError => Marshal.PtrToStringUTF8(LastErrorNative()) ?? string.Empty;

    [LibraryImport(Library, EntryPoint = "rive_stride_create_vulkan")]
    public static partial nint CreateVulkan(nint instance, nint physicalDevice, nint device, uint queueFamilyIndex, in VulkanFeatures features, nint getInstanceProcAddr);

    [LibraryImport(Library, EntryPoint = "rive_stride_create_d3d11")]
    public static partial nint CreateD3D11(nint device, nint immediateContext);

    [LibraryImport(Library, EntryPoint = "rive_stride_create_d3d12")]
    public static partial nint CreateD3D12(nint device, nint commandQueue);

    [LibraryImport(Library, EntryPoint = "rive_stride_context_destroy")]
    public static partial void DestroyContext(nint context);

    [LibraryImport(Library, EntryPoint = "rive_stride_preferred_mode")]
    public static partial int PreferredMode(nint context);

    [LibraryImport(Library, EntryPoint = "rive_stride_supported_modes")]
    public static partial uint SupportedModes(nint context);

    [LibraryImport(Library, EntryPoint = "rive_stride_last_mode")]
    public static partial int LastMode(nint context);

    [LibraryImport(Library, EntryPoint = "rive_stride_last_target_direct")]
    public static partial int LastTargetDirect(nint context);

    [LibraryImport(Library, EntryPoint = "rive_stride_scene_load", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint LoadScene(nint context, byte* bytes, nuint length, string? artboardName);

    [LibraryImport(Library, EntryPoint = "rive_stride_scene_destroy")]
    public static partial void DestroyScene(nint scene);

    [LibraryImport(Library, EntryPoint = "rive_stride_scene_width")]
    public static partial float SceneWidth(nint scene);

    [LibraryImport(Library, EntryPoint = "rive_stride_scene_height")]
    public static partial float SceneHeight(nint scene);

    [LibraryImport(Library, EntryPoint = "rive_stride_scene_has_state_machine")]
    public static partial int SceneHasStateMachine(nint scene);

    [LibraryImport(Library, EntryPoint = "rive_stride_scene_advance")]
    public static partial int Advance(nint scene, float seconds);

    [LibraryImport(Library, EntryPoint = "rive_stride_scene_pointer")]
    public static partial int Pointer(nint scene, int kind, float x, float y, uint targetWidth, uint targetHeight);

    [LibraryImport(Library, EntryPoint = "rive_stride_draw")]
    public static partial int Draw(nint context, nint scene, nint image, uint format, uint usage, uint width, uint height, uint clearColor);

    [LibraryImport(Library, EntryPoint = "rive_stride_draw_pattern")]
    public static partial int DrawPattern(nint context, nint image, uint format, uint usage, uint width, uint height, uint clearColor);

    [LibraryImport(Library, EntryPoint = "rive_stride_submit")]
    public static partial int Submit(nint context, nint queue);

    [LibraryImport(Library, EntryPoint = "rive_stride_wait_idle")]
    public static partial void WaitIdle(nint context);

    public static string ModeName(int mode) => mode switch
    {
        ModeRasterOrdering => "rasterOrdering",
        ModeAtomics => "atomics",
        ModeClockwise => "clockwise",
        ModeClockwiseAtomic => "clockwiseAtomic",
        ModeDepthStencil => "depthStencil",
        _ => $"none ({mode})",
    };
}
