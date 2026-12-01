/*
 * Spike only: a C ABI over Rive's C++ runtime and renderer, for Stride to call through P/Invoke.
 *
 * One context per graphics device, made from the host's own device. Scenes are a file, its default artboard
 * and its default state machine (or first animation). A draw records Rive's commands for one scene into one
 * host texture:
 *   - Vulkan: into a command buffer of the library's own; the host then calls rive_submit under its queue lock.
 *   - Direct3D 11: straight on the host's immediate context; the host clears its state afterwards.
 *   - Direct3D 12: into a command list of the library's own; rive_submit executes it on the host's queue.
 */
#pragma once

#include <stddef.h>
#include <stdint.h>

#if defined(_WIN32)
#define RIVE_STRIDE_API __declspec(dllexport)
#else
#define RIVE_STRIDE_API __attribute__((visibility("default")))
#endif

#ifdef __cplusplus
extern "C" {
#endif

typedef struct RiveStrideContext RiveStrideContext;
typedef struct RiveStrideScene RiveStrideScene;

/* What the host's Vulkan device enabled; mirrors rive::gpu::VulkanFeatures. */
typedef struct RiveStrideVulkanFeatures
{
    uint32_t apiVersion;
    uint32_t independentBlend;
    uint32_t fillModeNonSolid;
    uint32_t fragmentStoresAndAtomics;
    uint32_t shaderClipDistance;
    uint32_t samplerAnisotropy;
    uint32_t depthBiasClamp;
    uint32_t drawIndirectFirstInstance;
    uint32_t rasterizationOrderColorAttachmentAccess;
    uint32_t fragmentShaderPixelInterlock;
} RiveStrideVulkanFeatures;

/* Interlock modes, as rive::gpu::InterlockMode numbers them. */
enum
{
    RIVE_STRIDE_MODE_RASTER_ORDERING = 0,
    RIVE_STRIDE_MODE_ATOMICS = 1,
    RIVE_STRIDE_MODE_CLOCKWISE = 2,
    RIVE_STRIDE_MODE_CLOCKWISE_ATOMIC = 3,
    RIVE_STRIDE_MODE_DEPTH_STENCIL = 4,
};

enum
{
    RIVE_STRIDE_POINTER_DOWN = 0,
    RIVE_STRIDE_POINTER_MOVE = 1,
    RIVE_STRIDE_POINTER_UP = 2,
};

/* The last error of this thread, or an empty string. */
RIVE_STRIDE_API const char* rive_stride_last_error(void);

/* Contexts. getInstanceProcAddr is a PFN_vkGetInstanceProcAddr. */
RIVE_STRIDE_API RiveStrideContext* rive_stride_create_vulkan(
    void* instance,
    void* physicalDevice,
    void* device,
    uint32_t queueFamilyIndex,
    const RiveStrideVulkanFeatures* features,
    void* getInstanceProcAddr);
RIVE_STRIDE_API RiveStrideContext* rive_stride_create_d3d11(
    void* device,
    void* immediateContext);
RIVE_STRIDE_API RiveStrideContext* rive_stride_create_d3d12(
    void* device,
    void* commandQueue);
RIVE_STRIDE_API void rive_stride_context_destroy(RiveStrideContext*);

/* The interlock mode Rive picks for a frame without MSAA, and the platform's support for each mode, as bits
 * (1 << mode). */
RIVE_STRIDE_API int32_t rive_stride_preferred_mode(RiveStrideContext*);
RIVE_STRIDE_API uint32_t rive_stride_supported_modes(RiveStrideContext*);
/* The mode the last draw used. */
RIVE_STRIDE_API int32_t rive_stride_last_mode(RiveStrideContext*);
/* Whether the last draw rendered straight into the host's texture (1) or through an offscreen copy (0), on
 * Direct3D. -1 elsewhere. */
RIVE_STRIDE_API int32_t rive_stride_last_target_direct(RiveStrideContext*);

/* Scenes: the named artboard, or the default one when artboardName is null. */
RIVE_STRIDE_API RiveStrideScene* rive_stride_scene_load(
    RiveStrideContext*,
    const uint8_t* bytes,
    size_t length,
    const char* artboardName);
RIVE_STRIDE_API void rive_stride_scene_destroy(RiveStrideScene*);
RIVE_STRIDE_API float rive_stride_scene_width(RiveStrideScene*);
RIVE_STRIDE_API float rive_stride_scene_height(RiveStrideScene*);
/* 1 when the scene plays a state machine, 0 for a plain animation or a still artboard. */
RIVE_STRIDE_API int32_t rive_stride_scene_has_state_machine(RiveStrideScene*);
/* Advances the state machine or animation. 1 if the scene changed and needs a redraw, 0 if it has settled. */
RIVE_STRIDE_API int32_t rive_stride_scene_advance(RiveStrideScene*, float seconds);
/* A pointer event in the pixels of the target the scene is drawn into (Fit.contain, centred). Returns
 * rive::HitResult (0 none, 1 hit, 2 hit and opaque). */
RIVE_STRIDE_API int32_t rive_stride_scene_pointer(
    RiveStrideScene*,
    int32_t kind,
    float x,
    float y,
    uint32_t targetWidth,
    uint32_t targetHeight);

/*
 * Draws a scene into a host texture, cleared to clearColor (0xAARRGGBB) first.
 *   - Vulkan: image is a VkImage, format a VkFormat, usage its VkImageUsageFlags. The image must be in
 *     VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL when the recorded commands run, and is left in it.
 *   - Direct3D 11: image is an ID3D11Texture2D. Draws now, on the immediate context.
 *   - Direct3D 12: image is an ID3D12Resource, in D3D12_RESOURCE_STATE_COMMON when the commands run, and left
 *     in it.
 * Returns 1, or 0 on failure (see rive_stride_last_error).
 */
RIVE_STRIDE_API int32_t rive_stride_draw(
    RiveStrideContext*,
    RiveStrideScene*,
    void* image,
    uint32_t format,
    uint32_t usage,
    uint32_t width,
    uint32_t height,
    uint32_t clearColor);

/* Draws a known pattern instead of a scene, for the colour checks: the left half opaque 0xFF3080C0, the right half
 * 0x80FF8000 (half-transparent orange), and an opaque white disc of radius height/4 at the centre for anti-aliased
 * edges. Same rules as rive_stride_draw. */
RIVE_STRIDE_API int32_t rive_stride_draw_pattern(
    RiveStrideContext*,
    void* image,
    uint32_t format,
    uint32_t usage,
    uint32_t width,
    uint32_t height,
    uint32_t clearColor);

/* Submits what the draws since the last submit recorded: on the given VkQueue for Vulkan (the host holds its
 * queue lock), on the context's queue for Direct3D 12 (queue is ignored). Nothing on Direct3D 11. */
RIVE_STRIDE_API int32_t rive_stride_submit(RiveStrideContext*, void* queue);

/* Waits until the GPU is done with everything submitted. */
RIVE_STRIDE_API void rive_stride_wait_idle(RiveStrideContext*);

#ifdef __cplusplus
}
#endif
