-- Spike: rive_stride, a shared library with a C ABI over Rive's C++ runtime and renderer.
--
-- Run through rive-runtime's build/build_rive.sh from this folder, with RIVE_RUNTIME_DIR set to the
-- rive-runtime checkout (see build.sh). build_rive.sh puts rive-runtime/build on PREMAKE_PATH, which is how
-- the dofile('rive_build_config.lua') of Rive's scripts finds its file.

local rive = os.getenv('RIVE_RUNTIME_DIR')
if rive == nil then
    error('RIVE_RUNTIME_DIR must point to a rive-runtime checkout')
end
rive = path.getabsolute(rive)

dofile('rive_build_config.lua')
dofile(rive .. '/premake5_v2.lua')
dofile(rive .. '/decoders/premake5_v2.lua')
dofile(rive .. '/renderer/premake5_pls_renderer.lua')

project('rive_stride')
do
    kind('SharedLib')
    targetname('rive_stride')
    -- Every Rive library is linked whole into this one; their symbols stay hidden
    visibility('Hidden')

    defines({ 'YOGA_EXPORT=', 'RIVE_STRIDE_EXPORTS' })

    includedirs({
        rive .. '/include',
        rive .. '/renderer/include',
        rive .. '/renderer/src',
        pls_generated_headers,
    })
    externalincludedirs({ yoga })

    files({ 'rive_stride.cpp', 'rive_stride.h' })

    links({
        'rive_pls_renderer',
        'rive',
        'rive_decoders',
        'rive_harfbuzz',
        'rive_sheenbidi',
        'rive_yoga',
    })
    filter({ 'options:not no_rive_png' })
    do
        links({ 'libpng', 'zlib' })
    end
    filter({ 'options:not no_rive_jpeg' })
    do
        links({ 'libjpeg' })
    end
    filter({ 'options:not no_rive_webp' })
    do
        links({ 'libwebp' })
    end
    filter({})

    if _OPTIONS['with_vulkan'] then
        externalincludedirs({
            vulkan_headers .. '/include',
            vulkan_memory_allocator .. '/include',
        })
    end

    filter('system:linux')
    do
        linkgroups('On')
        links({ 'dl', 'pthread' })
        linkoptions({ '-Wl,--no-undefined', '-Wl,--exclude-libs,ALL' })
    end
    filter({})

    if rive_target_os == 'windows' then
        externalincludedirs({ dx12_headers .. '/include/directx' })
    end

    filter('system:windows')
    do
        architecture('x64')
        defines({ 'RIVE_WINDOWS', '_CRT_SECURE_NO_WARNINGS' })
        links({ 'd3d11', 'd3d12', 'dxgi', 'dxguid', 'd3dcompiler' })
    end
    filter({})
end
