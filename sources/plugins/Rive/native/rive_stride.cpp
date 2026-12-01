/*
 * Spike only: see rive_stride.h.
 */
#include "rive_stride.h"

#include "rive/animation/state_machine_instance.hpp"
#include "rive/artboard.hpp"
#include "rive/file.hpp"
#include "rive/renderer.hpp"
#include "rive/math/raw_path.hpp"
#include "rive/scene.hpp"
#include "rive/viewmodel/viewmodel_instance.hpp"
#include "rive/renderer/render_context.hpp"
#include "rive/renderer/rive_renderer.hpp"

#ifdef RIVE_VULKAN
#include "rive/renderer/vulkan/render_context_vulkan_impl.hpp"
#include "rive/renderer/vulkan/render_target_vulkan.hpp"
#endif

#ifdef _WIN32
#include <dxgi1_4.h>
#include "rive/renderer/d3d11/render_context_d3d_impl.hpp"
#include "rive/renderer/d3d12/render_context_d3d12_impl.hpp"
#endif

#include <algorithm>
#include <map>
#include <memory>
#include <string>
#include <tuple>
#include <vector>

using namespace rive;
using namespace rive::gpu;

namespace
{
thread_local std::string g_lastError;

void setError(std::string message) { g_lastError = std::move(message); }

enum class Api
{
  vulkan,
  d3d11,
  d3d12,
};

#ifdef RIVE_VULKAN
// One recorded draw: its command buffer, the fence of its submission and the frame number Rive used.
struct VulkanSlot
{
  VkCommandBuffer commandBuffer = VK_NULL_HANDLE;
  VkFence fence = VK_NULL_HANDLE;
  uint64_t frameNumber = 0;
  bool pending = false;   // recorded, not submitted yet
  bool submitted = false; // submitted, fence not seen signaled yet
};
#endif

#ifdef _WIN32
struct D3D12Slot
{
  ComPtr<ID3D12CommandAllocator> allocator;
  ComPtr<ID3D12GraphicsCommandList> list;
  // Rive's uploads (images, buffers), on the copy queue before `list` runs.
  ComPtr<ID3D12CommandAllocator> copyAllocator;
  ComPtr<ID3D12GraphicsCommandList> copyList;
  uint64_t frameNumber = 0;
  bool pending = false;
};
#endif
} // namespace

struct RiveStrideContext
{
  Api api;
  std::unique_ptr<RenderContext> renderContext;
  uint64_t frameNumber = 0;
  uint64_t completedFrameNumber = 0;
  int32_t lastMode = -1;
  int32_t lastTargetDirect = -1;

#ifdef RIVE_VULKAN
  VkCommandPool commandPool = VK_NULL_HANDLE;
  std::vector<VulkanSlot> vulkanSlots;
  std::map<std::tuple<uint32_t, uint32_t, uint32_t, uint32_t>,
           rcp<RenderTargetVulkanImpl>>
      vulkanTargets;
  std::map<uint64_t, VkImageView> vulkanViews;

  RenderContextVulkanImpl* vulkanImpl() const
  {
    return renderContext->static_impl_cast<RenderContextVulkanImpl>();
  }
  VulkanContext* vk() const { return vulkanImpl()->vulkanContext(); }
#endif

#ifdef _WIN32
  ComPtr<ID3D11Device> d3d11Device;
  ComPtr<ID3D11DeviceContext> d3d11Context;
  std::map<std::pair<uint32_t, uint32_t>, rcp<RenderTargetD3D>> d3d11Targets;

  ComPtr<ID3D12Device> d3d12Device;
  ComPtr<ID3D12CommandQueue> d3d12Queue;
  ComPtr<ID3D12Fence> d3d12Fence;
  // Rive's uploads go through a copy queue of the library's own: a texture written by a copy on a direct queue stays
  // in COPY_DEST, and Rive's next barrier expects COMMON (it decays only after a copy queue).
  ComPtr<ID3D12CommandQueue> d3d12CopyQueue;
  ComPtr<ID3D12Fence> d3d12CopyFence;
  uint64_t copyFenceValue = 0;
  HANDLE d3d12Event = nullptr;
  std::vector<D3D12Slot> d3d12Slots;
  std::map<std::pair<uint32_t, uint32_t>, rcp<RenderTargetD3D12>> d3d12Targets;
#endif
};

struct RiveStrideScene
{
  RiveStrideContext* context;
  rcp<File> file;
  std::unique_ptr<ArtboardInstance> artboard;
  std::unique_ptr<Scene> scene;
  rcp<ViewModelInstance> viewModel;
  bool hasStateMachine = false;
};

namespace
{
Mat2D alignment(RiveStrideScene* scene, uint32_t width, uint32_t height)
{
  return computeAlignment(Fit::contain,
                          Alignment::center,
                          AABB(0, 0, (float)width, (float)height),
                          scene->artboard->bounds());
}

void drawScene(RenderContext* renderContext,
               RiveStrideScene* scene,
               uint32_t width,
               uint32_t height)
{
  RiveRenderer renderer(renderContext);
  if (scene == nullptr)
  {
    // The colour pattern (rive_stride_draw_pattern).
    auto fill = [&](RawPath& path, ColorInt color) {
      auto renderPath = renderContext->makeRenderPath(path, FillRule::nonZero);
      auto paint = renderContext->makeRenderPaint();
      paint->style(RenderPaintStyle::fill);
      paint->color(color);
      renderer.drawPath(renderPath.get(), paint.get());
    };
    float w = (float)width, h = (float)height;
    RawPath left, right, disc;
    left.addRect(AABB(0, 0, w / 2, h));
    right.addRect(AABB(w / 2, 0, w, h));
    float r = h / 4;
    disc.addOval(AABB(w / 2 - r, h / 2 - r, w / 2 + r, h / 2 + r));
    fill(left, 0xFF3080C0);
    fill(right, 0x80FF8000);
    fill(disc, 0xFFFFFFFF);
    return;
  }
  renderer.save();
  renderer.transform(alignment(scene, width, height));
  scene->scene->draw(&renderer);
  renderer.restore();
}

RenderContext::FrameDescriptor frameDescriptor(uint32_t width,
                                               uint32_t height,
                                               uint32_t clearColor)
{
  RenderContext::FrameDescriptor desc;
  desc.renderTargetWidth = width;
  desc.renderTargetHeight = height;
  desc.loadAction = LoadAction::clear;
  desc.clearColor = clearColor;
  return desc;
}

uint32_t supportedModes(RenderContext* renderContext)
{
  const auto& features = renderContext->platformFeatures();
  uint32_t modes = 1u << RIVE_STRIDE_MODE_DEPTH_STENCIL;
  if (features.supportsRasterOrderingMode)
    modes |= 1u << RIVE_STRIDE_MODE_RASTER_ORDERING;
  if (features.supportsAtomicMode)
    modes |= 1u << RIVE_STRIDE_MODE_ATOMICS;
  if (features.supportsClockwiseMode)
    modes |= 1u << RIVE_STRIDE_MODE_CLOCKWISE;
  if (features.supportsClockwiseAtomicMode)
    modes |= 1u << RIVE_STRIDE_MODE_CLOCKWISE_ATOMIC;
  return modes;
}

#ifdef RIVE_VULKAN
// The access Stride leaves a render target in before Rive draws (VulkanInterop's protocol), and the one Rive
// must leave it in afterwards.
constexpr vkutil::ImageAccess HostColorAttachmentAccess = {
    .pipelineStages = VK_PIPELINE_STAGE_COLOR_ATTACHMENT_OUTPUT_BIT,
    .accessMask = VK_ACCESS_COLOR_ATTACHMENT_READ_BIT |
                  VK_ACCESS_COLOR_ATTACHMENT_WRITE_BIT,
    .layout = VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL,
};

// Raises completedFrameNumber from the fences that signaled. Frames complete in order: one queue.
void pollVulkan(RiveStrideContext* ctx, bool waitForOldest)
{
  auto* vk = ctx->vk();
  VulkanSlot* oldest = nullptr;
  for (auto& slot : ctx->vulkanSlots)
  {
    if (!slot.submitted)
      continue;
    if (vk->WaitForFences(vk->device, 1, &slot.fence, VK_TRUE, 0) ==
        VK_SUCCESS)
    {
      slot.submitted = false;
      ctx->completedFrameNumber =
          std::max(ctx->completedFrameNumber, slot.frameNumber);
    }
    else if (oldest == nullptr || slot.frameNumber < oldest->frameNumber)
    {
      oldest = &slot;
    }
  }
  if (waitForOldest && oldest != nullptr)
  {
    vk->WaitForFences(vk->device, 1, &oldest->fence, VK_TRUE, UINT64_MAX);
    oldest->submitted = false;
    ctx->completedFrameNumber =
        std::max(ctx->completedFrameNumber, oldest->frameNumber);
  }
}

VulkanSlot* acquireVulkanSlot(RiveStrideContext* ctx)
{
  pollVulkan(ctx, false);
  for (auto& slot : ctx->vulkanSlots)
  {
    if (!slot.submitted && !slot.pending)
      return &slot;
  }
  if (ctx->vulkanSlots.size() >= 8)
  {
    pollVulkan(ctx, true);
    for (auto& slot : ctx->vulkanSlots)
    {
      if (!slot.submitted && !slot.pending)
        return &slot;
    }
    return nullptr;
  }

  auto* vk = ctx->vk();
  VulkanSlot slot;
  VkCommandBufferAllocateInfo allocateInfo = {
      .sType = VK_STRUCTURE_TYPE_COMMAND_BUFFER_ALLOCATE_INFO,
      .commandPool = ctx->commandPool,
      .level = VK_COMMAND_BUFFER_LEVEL_PRIMARY,
      .commandBufferCount = 1,
  };
  if (vk->AllocateCommandBuffers(vk->device,
                                 &allocateInfo,
                                 &slot.commandBuffer) != VK_SUCCESS)
    return nullptr;
  VkFenceCreateInfo fenceInfo = {.sType = VK_STRUCTURE_TYPE_FENCE_CREATE_INFO};
  if (vk->CreateFence(vk->device, &fenceInfo, nullptr, &slot.fence) !=
      VK_SUCCESS)
    return nullptr;
  ctx->vulkanSlots.push_back(slot);
  return &ctx->vulkanSlots.back();
}

VkImageView vulkanView(RiveStrideContext* ctx,
                       VkImage image,
                       VkFormat format)
{
  auto key = (uint64_t)image;
  auto it = ctx->vulkanViews.find(key);
  if (it != ctx->vulkanViews.end())
    return it->second;
  auto* vk = ctx->vk();
  VkImageViewCreateInfo info = {
      .sType = VK_STRUCTURE_TYPE_IMAGE_VIEW_CREATE_INFO,
      .image = image,
      .viewType = VK_IMAGE_VIEW_TYPE_2D,
      .format = format,
      .subresourceRange =
          {
              .aspectMask = VK_IMAGE_ASPECT_COLOR_BIT,
              .levelCount = 1,
              .layerCount = 1,
          },
  };
  VkImageView view = VK_NULL_HANDLE;
  if (vk->CreateImageView(vk->device, &info, nullptr, &view) != VK_SUCCESS)
    return VK_NULL_HANDLE;
  ctx->vulkanViews[key] = view;
  return view;
}

int32_t drawVulkan(RiveStrideContext* ctx,
                   RiveStrideScene* scene,
                   VkImage image,
                   VkFormat format,
                   VkImageUsageFlags usage,
                   uint32_t width,
                   uint32_t height,
                   uint32_t clearColor)
{
  auto* vk = ctx->vk();
  VulkanSlot* slot = acquireVulkanSlot(ctx);
  if (slot == nullptr)
  {
    setError("no command buffer available");
    return 0;
  }
  VkImageView view = vulkanView(ctx, image, format);
  if (view == VK_NULL_HANDLE)
  {
    setError("vkCreateImageView failed");
    return 0;
  }

  auto key = std::make_tuple(width, height, (uint32_t)format, (uint32_t)usage);
  auto& target = ctx->vulkanTargets[key];
  if (target == nullptr)
    target = ctx->vulkanImpl()->makeRenderTarget(width, height, format, usage);
  target->setTargetImageView(view, image, HostColorAttachmentAccess);

  vk->ResetCommandBuffer(slot->commandBuffer, 0);
  VkCommandBufferBeginInfo beginInfo = {
      .sType = VK_STRUCTURE_TYPE_COMMAND_BUFFER_BEGIN_INFO,
      .flags = VK_COMMAND_BUFFER_USAGE_ONE_TIME_SUBMIT_BIT,
  };
  vk->BeginCommandBuffer(slot->commandBuffer, &beginInfo);

  slot->frameNumber = ++ctx->frameNumber;
  ctx->renderContext->beginFrame(frameDescriptor(width, height, clearColor));
  drawScene(ctx->renderContext.get(), scene, width, height);
  ctx->lastMode = (int32_t)ctx->renderContext->frameInterlockMode();
  // Rive's own choice (render_context_vulkan_impl.cpp): straight into the target when it is an input attachment,
  // as a storage image when it is an RGBA8 UNorm storage image (atomics), else through an offscreen copy.
  ctx->lastTargetDirect =
      (usage & VK_IMAGE_USAGE_INPUT_ATTACHMENT_BIT) ? 1
      : (ctx->lastMode == RIVE_STRIDE_MODE_ATOMICS && (usage & VK_IMAGE_USAGE_STORAGE_BIT) &&
         format == VK_FORMAT_R8G8B8A8_UNORM)
          ? 2
          : 0;
  ctx->renderContext->flush({
      .renderTarget = target.get(),
      .externalCommandBuffer = slot->commandBuffer,
      .currentFrameNumber = slot->frameNumber,
      .safeFrameNumber = ctx->completedFrameNumber,
  });

  // Back to the layout Stride tracks for the texture.
  target->accessTargetImage(slot->commandBuffer, HostColorAttachmentAccess);
  vk->EndCommandBuffer(slot->commandBuffer);
  slot->pending = true;
  return 1;
}

int32_t submitVulkan(RiveStrideContext* ctx, VkQueue queue)
{
  auto* vk = ctx->vk();
  // Submit in recording order.
  std::vector<VulkanSlot*> pending;
  for (auto& slot : ctx->vulkanSlots)
    if (slot.pending)
      pending.push_back(&slot);
  std::sort(pending.begin(), pending.end(), [](auto* a, auto* b) {
    return a->frameNumber < b->frameNumber;
  });
  for (auto* slot : pending)
  {
    vk->ResetFences(vk->device, 1, &slot->fence);
    VkSubmitInfo submitInfo = {
        .sType = VK_STRUCTURE_TYPE_SUBMIT_INFO,
        .commandBufferCount = 1,
        .pCommandBuffers = &slot->commandBuffer,
    };
    if (vk->QueueSubmit(queue, 1, &submitInfo, slot->fence) != VK_SUCCESS)
    {
      setError("vkQueueSubmit failed");
      return 0;
    }
    slot->pending = false;
    slot->submitted = true;
  }
  return 1;
}
#endif

#ifdef _WIN32
int32_t drawD3D11(RiveStrideContext* ctx,
                  RiveStrideScene* scene,
                  ID3D11Texture2D* texture,
                  uint32_t width,
                  uint32_t height,
                  uint32_t clearColor)
{
  auto* impl = ctx->renderContext->static_impl_cast<RenderContextD3DImpl>();
  auto& target = ctx->d3d11Targets[std::make_pair(width, height)];
  if (target == nullptr)
    target = impl->makeRenderTarget(width, height);
  target->setTargetTexture(ComPtr<ID3D11Texture2D>(texture));
  ctx->lastTargetDirect = target->targetTextureSupportsUAV() ? 1 : 0;

  ctx->renderContext->beginFrame(frameDescriptor(width, height, clearColor));
  drawScene(ctx->renderContext.get(), scene, width, height);
  ctx->lastMode = (int32_t)ctx->renderContext->frameInterlockMode();
  ctx->renderContext->flush({.renderTarget = target.get()});
  // Don't keep a reference to the host's texture.
  target->setTargetTexture(nullptr);
  return 1;
}

void pollD3D12(RiveStrideContext* ctx)
{
  ctx->completedFrameNumber = ctx->d3d12Fence->GetCompletedValue();
}

D3D12Slot* acquireD3D12Slot(RiveStrideContext* ctx)
{
  pollD3D12(ctx);
  for (auto& slot : ctx->d3d12Slots)
  {
    if (!slot.pending && slot.frameNumber <= ctx->completedFrameNumber)
      return &slot;
  }
  if (ctx->d3d12Slots.size() >= 8)
  {
    // Wait for the oldest.
    uint64_t oldest = UINT64_MAX;
    for (auto& slot : ctx->d3d12Slots)
      if (!slot.pending)
        oldest = std::min(oldest, slot.frameNumber);
    if (oldest == UINT64_MAX)
      return nullptr;
    ctx->d3d12Fence->SetEventOnCompletion(oldest, ctx->d3d12Event);
    WaitForSingleObject(ctx->d3d12Event, INFINITE);
    return acquireD3D12Slot(ctx);
  }
  D3D12Slot slot;
  if (FAILED(ctx->d3d12Device->CreateCommandAllocator(
          D3D12_COMMAND_LIST_TYPE_DIRECT,
          IID_PPV_ARGS(&slot.allocator))))
    return nullptr;
  if (FAILED(ctx->d3d12Device->CreateCommandList(0,
                                                 D3D12_COMMAND_LIST_TYPE_DIRECT,
                                                 slot.allocator.Get(),
                                                 nullptr,
                                                 IID_PPV_ARGS(&slot.list))))
    return nullptr;
  slot.list->Close();
  if (FAILED(ctx->d3d12Device->CreateCommandAllocator(
          D3D12_COMMAND_LIST_TYPE_COPY,
          IID_PPV_ARGS(&slot.copyAllocator))))
    return nullptr;
  if (FAILED(ctx->d3d12Device->CreateCommandList(0,
                                                 D3D12_COMMAND_LIST_TYPE_COPY,
                                                 slot.copyAllocator.Get(),
                                                 nullptr,
                                                 IID_PPV_ARGS(&slot.copyList))))
    return nullptr;
  slot.copyList->Close();
  ctx->d3d12Slots.push_back(slot);
  return &ctx->d3d12Slots.back();
}

int32_t drawD3D12(RiveStrideContext* ctx,
                  RiveStrideScene* scene,
                  ID3D12Resource* texture,
                  uint32_t width,
                  uint32_t height,
                  uint32_t clearColor)
{
  auto* impl = ctx->renderContext->static_impl_cast<RenderContextD3D12Impl>();
  D3D12Slot* slot = acquireD3D12Slot(ctx);
  if (slot == nullptr)
  {
    setError("no command list available");
    return 0;
  }
  slot->allocator->Reset();
  slot->list->Reset(slot->allocator.Get(), nullptr);
  slot->copyAllocator->Reset();
  slot->copyList->Reset(slot->copyAllocator.Get(), nullptr);

  auto& target = ctx->d3d12Targets[std::make_pair(width, height)];
  if (target == nullptr)
    target = impl->makeRenderTarget(width, height);
  // Rive takes an external texture to be in D3D12_RESOURCE_STATE_PRESENT (== COMMON).
  target->setTargetTexture(ComPtr<ID3D12Resource>(texture));
  ctx->lastTargetDirect = target->targetTextureSupportsUAV() ? 1 : 0;

  slot->frameNumber = ++ctx->frameNumber;
  ctx->renderContext->beginFrame(frameDescriptor(width, height, clearColor));
  drawScene(ctx->renderContext.get(), scene, width, height);
  ctx->lastMode = (int32_t)ctx->renderContext->frameInterlockMode();
  RenderContextD3D12Impl::CommandLists lists = {
      .copyComandList = slot->copyList.Get(),
      .directComandList = slot->list.Get(),
  };
  ctx->renderContext->flush({
      .renderTarget = target.get(),
      .externalCommandBuffer = &lists,
      .currentFrameNumber = slot->frameNumber,
      .safeFrameNumber = ctx->completedFrameNumber,
  });
  // Back to COMMON, which Stride's enhanced barriers see as BarrierLayout.Common. Rive may have left it there
  // already (PRESENT == COMMON), and a barrier to the same state is an error that fails Close().
  if (target->targetTexture()->lastState() != D3D12_RESOURCE_STATE_COMMON)
    impl->manager()->transition(slot->list.Get(),
                                target->targetTexture(),
                                D3D12_RESOURCE_STATE_COMMON);
  HRESULT closed = slot->list->Close();
  if (SUCCEEDED(closed))
    closed = slot->copyList->Close();
  // Not the ComPtr overload: it wraps the resource in a D3D12Texture that calls GetDesc() on it, null or not.
  target->setTargetTexture(rcp<D3D12Texture>());
  if (FAILED(closed))
  {
    setError("ID3D12GraphicsCommandList::Close failed");
    return 0;
  }
  slot->pending = true;
  return 1;
}

int32_t submitD3D12(RiveStrideContext* ctx)
{
  std::vector<D3D12Slot*> pending;
  for (auto& slot : ctx->d3d12Slots)
    if (slot.pending)
      pending.push_back(&slot);
  std::sort(pending.begin(), pending.end(), [](auto* a, auto* b) {
    return a->frameNumber < b->frameNumber;
  });
  for (auto* slot : pending)
  {
    // Uploads on the copy queue; Stride's queue waits for them, then runs the draw list
    ID3D12CommandList* copyLists[] = {slot->copyList.Get()};
    ctx->d3d12CopyQueue->ExecuteCommandLists(1, copyLists);
    ctx->d3d12CopyQueue->Signal(ctx->d3d12CopyFence.Get(), ++ctx->copyFenceValue);
    ctx->d3d12Queue->Wait(ctx->d3d12CopyFence.Get(), ctx->copyFenceValue);
    ID3D12CommandList* lists[] = {slot->list.Get()};
    ctx->d3d12Queue->ExecuteCommandLists(1, lists);
    ctx->d3d12Queue->Signal(ctx->d3d12Fence.Get(), slot->frameNumber);
    slot->pending = false;
  }
  return 1;
}
#endif
} // namespace

extern "C" {

RIVE_STRIDE_API const char* rive_stride_last_error(void)
{
  return g_lastError.c_str();
}

RIVE_STRIDE_API RiveStrideContext* rive_stride_create_vulkan(
    void* instance,
    void* physicalDevice,
    void* device,
    uint32_t queueFamilyIndex,
    const RiveStrideVulkanFeatures* features,
    void* getInstanceProcAddr)
{
#ifdef RIVE_VULKAN
  VulkanFeatures vkFeatures;
  vkFeatures.apiVersion = features->apiVersion;
  vkFeatures.independentBlend = features->independentBlend != 0;
  vkFeatures.fillModeNonSolid = features->fillModeNonSolid != 0;
  vkFeatures.fragmentStoresAndAtomics =
      features->fragmentStoresAndAtomics != 0;
  vkFeatures.shaderClipDistance = features->shaderClipDistance != 0;
  vkFeatures.samplerAnisotropy = features->samplerAnisotropy != 0;
  vkFeatures.depthBiasClamp = features->depthBiasClamp != 0;
  vkFeatures.drawIndirectFirstInstance =
      features->drawIndirectFirstInstance != 0;
  vkFeatures.rasterizationOrderColorAttachmentAccess =
      features->rasterizationOrderColorAttachmentAccess != 0;
  vkFeatures.fragmentShaderPixelInterlock =
      features->fragmentShaderPixelInterlock != 0;

  auto renderContext = RenderContextVulkanImpl::MakeContext(
      (VkInstance)instance,
      (VkPhysicalDevice)physicalDevice,
      (VkDevice)device,
      vkFeatures,
      (PFN_vkGetInstanceProcAddr)getInstanceProcAddr);
  if (renderContext == nullptr)
  {
    setError("RenderContextVulkanImpl::MakeContext failed");
    return nullptr;
  }
  auto* ctx = new RiveStrideContext{.api = Api::vulkan};
  ctx->renderContext = std::move(renderContext);
  auto* vk = ctx->vk();
  VkCommandPoolCreateInfo poolInfo = {
      .sType = VK_STRUCTURE_TYPE_COMMAND_POOL_CREATE_INFO,
      .flags = VK_COMMAND_POOL_CREATE_RESET_COMMAND_BUFFER_BIT,
      .queueFamilyIndex = queueFamilyIndex,
  };
  if (vk->CreateCommandPool(vk->device, &poolInfo, nullptr, &ctx->commandPool) !=
      VK_SUCCESS)
  {
    setError("vkCreateCommandPool failed");
    delete ctx;
    return nullptr;
  }
  return ctx;
#else
  setError("built without Vulkan");
  return nullptr;
#endif
}

RIVE_STRIDE_API RiveStrideContext* rive_stride_create_d3d11(
    void* device,
    void* immediateContext)
{
#ifdef _WIN32
  ComPtr<ID3D11Device> d3dDevice((ID3D11Device*)device);
  ComPtr<ID3D11DeviceContext> d3dContext(
      (ID3D11DeviceContext*)immediateContext);
  D3DContextOptions options;
  ComPtr<IDXGIDevice> dxgiDevice;
  ComPtr<IDXGIAdapter> adapter;
  DXGI_ADAPTER_DESC adapterDesc{};
  if (SUCCEEDED(d3dDevice.As(&dxgiDevice)) &&
      SUCCEEDED(dxgiDevice->GetAdapter(&adapter)) &&
      SUCCEEDED(adapter->GetDesc(&adapterDesc)))
  {
    options.isIntel = adapterDesc.VendorId == 0x163C ||
                      adapterDesc.VendorId == 0x8086 ||
                      adapterDesc.VendorId == 0x8087;
  }
  auto renderContext =
      RenderContextD3DImpl::MakeContext(d3dDevice, d3dContext, options);
  if (renderContext == nullptr)
  {
    setError("RenderContextD3DImpl::MakeContext failed");
    return nullptr;
  }
  auto* ctx = new RiveStrideContext{.api = Api::d3d11};
  ctx->renderContext = std::move(renderContext);
  ctx->d3d11Device = d3dDevice;
  ctx->d3d11Context = d3dContext;
  return ctx;
#else
  setError("Direct3D is only on Windows");
  return nullptr;
#endif
}

RIVE_STRIDE_API RiveStrideContext* rive_stride_create_d3d12(
    void* device,
    void* commandQueue)
{
#ifdef _WIN32
  ComPtr<ID3D12Device> d3dDevice((ID3D12Device*)device);
  ComPtr<ID3D12CommandQueue> queue((ID3D12CommandQueue*)commandQueue);
  ComPtr<ID3D12Fence> fence;
  if (FAILED(d3dDevice->CreateFence(0,
                                    D3D12_FENCE_FLAG_NONE,
                                    IID_PPV_ARGS(&fence))))
  {
    setError("CreateFence failed");
    return nullptr;
  }

  // Rive builds its static buffers with a command list of the host's, executed once.
  ComPtr<ID3D12CommandAllocator> allocator;
  ComPtr<ID3D12GraphicsCommandList> initList;
  d3dDevice->CreateCommandAllocator(D3D12_COMMAND_LIST_TYPE_DIRECT,
                                    IID_PPV_ARGS(&allocator));
  d3dDevice->CreateCommandList(0,
                               D3D12_COMMAND_LIST_TYPE_DIRECT,
                               allocator.Get(),
                               nullptr,
                               IID_PPV_ARGS(&initList));
  D3DContextOptions options;
  LUID luid = d3dDevice->GetAdapterLuid();
  ComPtr<IDXGIFactory4> factory;
  ComPtr<IDXGIAdapter1> adapter;
  DXGI_ADAPTER_DESC1 adapterDesc{};
  if (SUCCEEDED(CreateDXGIFactory1(IID_PPV_ARGS(&factory))) &&
      SUCCEEDED(factory->EnumAdapterByLuid(luid, IID_PPV_ARGS(&adapter))) &&
      SUCCEEDED(adapter->GetDesc1(&adapterDesc)))
  {
    options.isIntel = adapterDesc.VendorId == 0x163C ||
                      adapterDesc.VendorId == 0x8086 ||
                      adapterDesc.VendorId == 0x8087;
  }
  auto renderContext =
      RenderContextD3D12Impl::MakeContext(d3dDevice, initList.Get(), options);
  if (renderContext == nullptr)
  {
    setError("RenderContextD3D12Impl::MakeContext failed");
    return nullptr;
  }
  initList->Close();
  ID3D12CommandList* lists[] = {initList.Get()};
  queue->ExecuteCommandLists(1, lists);

  auto* ctx = new RiveStrideContext{.api = Api::d3d12};
  ctx->renderContext = std::move(renderContext);
  ctx->d3d12Device = d3dDevice;
  ctx->d3d12Queue = queue;
  ctx->d3d12Fence = fence;
  D3D12_COMMAND_QUEUE_DESC copyQueueDesc = {.Type = D3D12_COMMAND_LIST_TYPE_COPY};
  if (FAILED(d3dDevice->CreateCommandQueue(&copyQueueDesc,
                                           IID_PPV_ARGS(&ctx->d3d12CopyQueue))) ||
      FAILED(d3dDevice->CreateFence(0,
                                    D3D12_FENCE_FLAG_NONE,
                                    IID_PPV_ARGS(&ctx->d3d12CopyFence))))
  {
    setError("can't create the copy queue");
    delete ctx;
    return nullptr;
  }
  ctx->d3d12Event = CreateEvent(nullptr, FALSE, FALSE, nullptr);
  // Frame 1 is the init list: wait for it here, so the allocator can go.
  ctx->frameNumber = 1;
  queue->Signal(fence.Get(), 1);
  fence->SetEventOnCompletion(1, ctx->d3d12Event);
  WaitForSingleObject(ctx->d3d12Event, INFINITE);
  ctx->completedFrameNumber = 1;
  return ctx;
#else
  setError("Direct3D is only on Windows");
  return nullptr;
#endif
}

RIVE_STRIDE_API void rive_stride_wait_idle(RiveStrideContext* ctx)
{
  if (ctx == nullptr)
    return;
#ifdef RIVE_VULKAN
  if (ctx->api == Api::vulkan)
  {
    auto* vk = ctx->vk();
    for (auto& slot : ctx->vulkanSlots)
    {
      if (slot.submitted)
      {
        vk->WaitForFences(vk->device, 1, &slot.fence, VK_TRUE, UINT64_MAX);
        slot.submitted = false;
        ctx->completedFrameNumber =
            std::max(ctx->completedFrameNumber, slot.frameNumber);
      }
    }
  }
#endif
#ifdef _WIN32
  if (ctx->api == Api::d3d12)
  {
    uint64_t last = 0;
    for (auto& slot : ctx->d3d12Slots)
      if (!slot.pending)
        last = std::max(last, slot.frameNumber);
    if (ctx->d3d12Fence->GetCompletedValue() < last)
    {
      ctx->d3d12Fence->SetEventOnCompletion(last, ctx->d3d12Event);
      WaitForSingleObject(ctx->d3d12Event, INFINITE);
    }
    pollD3D12(ctx);
  }
#endif
}

RIVE_STRIDE_API void rive_stride_context_destroy(RiveStrideContext* ctx)
{
  if (ctx == nullptr)
    return;
  rive_stride_wait_idle(ctx);
#ifdef RIVE_VULKAN
  if (ctx->api == Api::vulkan)
  {
    auto* vk = ctx->vk();
    ctx->vulkanTargets.clear();
    for (auto& [image, view] : ctx->vulkanViews)
      vk->DestroyImageView(vk->device, view, nullptr);
    for (auto& slot : ctx->vulkanSlots)
      vk->DestroyFence(vk->device, slot.fence, nullptr);
    vk->DestroyCommandPool(vk->device, ctx->commandPool, nullptr);
  }
#endif
#ifdef _WIN32
  ctx->d3d11Targets.clear();
  ctx->d3d12Targets.clear();
  ctx->d3d12Slots.clear();
  if (ctx->d3d12Event != nullptr)
    CloseHandle(ctx->d3d12Event);
#endif
  ctx->renderContext.reset();
  delete ctx;
}

RIVE_STRIDE_API int32_t rive_stride_preferred_mode(RiveStrideContext* ctx)
{
  auto desc = frameDescriptor(1, 1, 0);
  return (int32_t)ctx->renderContext->selectInterlockMode(desc);
}

RIVE_STRIDE_API uint32_t rive_stride_supported_modes(RiveStrideContext* ctx)
{
  return supportedModes(ctx->renderContext.get());
}

RIVE_STRIDE_API int32_t rive_stride_last_mode(RiveStrideContext* ctx)
{
  return ctx->lastMode;
}

RIVE_STRIDE_API int32_t rive_stride_last_target_direct(RiveStrideContext* ctx)
{
  return ctx->lastTargetDirect;
}

RIVE_STRIDE_API RiveStrideScene* rive_stride_scene_load(
    RiveStrideContext* ctx,
    const uint8_t* bytes,
    size_t length,
    const char* artboardName)
{
  ImportResult result;
  auto file = File::import(Span<const uint8_t>(bytes, length),
                           ctx->renderContext.get(),
                           &result);
  if (file == nullptr)
  {
    setError("File::import failed: " + std::to_string((int)result));
    return nullptr;
  }
  auto artboard = artboardName != nullptr
                      ? file->artboardNamed(artboardName)
                      : file->artboardDefault();
  if (artboard == nullptr)
  {
    setError("the file has no artboard");
    return nullptr;
  }
  auto* scene = new RiveStrideScene{.context = ctx, .file = file};
  std::unique_ptr<Scene> playing = artboard->defaultStateMachine();
  if (playing == nullptr && artboard->stateMachineCount() > 0)
    playing = artboard->stateMachineAt(0);
  scene->hasStateMachine = playing != nullptr;
  if (playing == nullptr && artboard->animationCount() > 0)
    playing = artboard->animationAt(0);
  if (playing == nullptr)
    playing = artboard->defaultScene();
  scene->viewModel = file->createDefaultViewModelInstance(artboard.get());
  if (scene->viewModel != nullptr && playing != nullptr)
    playing->bindViewModelInstance(scene->viewModel);
  scene->artboard = std::move(artboard);
  scene->scene = std::move(playing);
  // Settle the first frame.
  if (scene->scene != nullptr)
    scene->scene->advanceAndApply(0);
  return scene;
}

RIVE_STRIDE_API void rive_stride_scene_destroy(RiveStrideScene* scene)
{
  delete scene;
}

RIVE_STRIDE_API float rive_stride_scene_width(RiveStrideScene* scene)
{
  return scene->artboard->width();
}

RIVE_STRIDE_API float rive_stride_scene_height(RiveStrideScene* scene)
{
  return scene->artboard->height();
}

RIVE_STRIDE_API int32_t
rive_stride_scene_has_state_machine(RiveStrideScene* scene)
{
  return scene->hasStateMachine ? 1 : 0;
}

RIVE_STRIDE_API int32_t rive_stride_scene_advance(RiveStrideScene* scene,
                                                  float seconds)
{
  if (scene->scene == nullptr)
    return 0;
  return scene->scene->advanceAndApply(seconds) ? 1 : 0;
}

RIVE_STRIDE_API int32_t rive_stride_scene_pointer(RiveStrideScene* scene,
                                                  int32_t kind,
                                                  float x,
                                                  float y,
                                                  uint32_t targetWidth,
                                                  uint32_t targetHeight)
{
  if (scene->scene == nullptr)
    return 0;
  Mat2D inverse =
      alignment(scene, targetWidth, targetHeight).invertOrIdentity();
  Vec2D position = inverse * Vec2D(x, y);
  HitResult hit = HitResult::none;
  switch (kind)
  {
    case RIVE_STRIDE_POINTER_DOWN:
      hit = scene->scene->pointerDown(position);
      break;
    case RIVE_STRIDE_POINTER_MOVE:
      hit = scene->scene->pointerMove(position);
      break;
    case RIVE_STRIDE_POINTER_UP:
      hit = scene->scene->pointerUp(position);
      break;
  }
  return (int32_t)hit;
}

RIVE_STRIDE_API int32_t rive_stride_draw(RiveStrideContext* ctx,
                                         RiveStrideScene* scene,
                                         void* image,
                                         uint32_t format,
                                         uint32_t usage,
                                         uint32_t width,
                                         uint32_t height,
                                         uint32_t clearColor)
{
  if (scene != nullptr && scene->scene == nullptr)
  {
    setError("the scene has nothing to draw");
    return 0;
  }
  switch (ctx->api)
  {
#ifdef RIVE_VULKAN
    case Api::vulkan:
      return drawVulkan(ctx,
                        scene,
                        (VkImage)image,
                        (VkFormat)format,
                        (VkImageUsageFlags)usage,
                        width,
                        height,
                        clearColor);
#endif
#ifdef _WIN32
    case Api::d3d11:
      return drawD3D11(ctx,
                       scene,
                       (ID3D11Texture2D*)image,
                       width,
                       height,
                       clearColor);
    case Api::d3d12:
      return drawD3D12(ctx,
                       scene,
                       (ID3D12Resource*)image,
                       width,
                       height,
                       clearColor);
#endif
    default:
      setError("this graphics API is not built in");
      return 0;
  }
}

RIVE_STRIDE_API int32_t rive_stride_draw_pattern(RiveStrideContext* ctx,
                                                 void* image,
                                                 uint32_t format,
                                                 uint32_t usage,
                                                 uint32_t width,
                                                 uint32_t height,
                                                 uint32_t clearColor)
{
  return rive_stride_draw(ctx,
                          nullptr,
                          image,
                          format,
                          usage,
                          width,
                          height,
                          clearColor);
}

RIVE_STRIDE_API int32_t rive_stride_submit(RiveStrideContext* ctx, void* queue)
{
  switch (ctx->api)
  {
#ifdef RIVE_VULKAN
    case Api::vulkan:
      return submitVulkan(ctx, (VkQueue)queue);
#endif
#ifdef _WIN32
    case Api::d3d12:
      return submitD3D12(ctx);
#endif
    default:
      return 1;
  }
}

} // extern "C"
