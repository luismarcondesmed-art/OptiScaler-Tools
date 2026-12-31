// Runs DarnerGuides.hlsl ahead of DLSS Enabler and hands it the corrected depth and motion vectors. The caller's textures are only read, in the
// shader-readable state in which NGX receives them. Whatever cannot be handled leaves the caller's parameters as they are.
// An empty file named "repeated-car-fix.off" beside this DLL turns it off, also while the game runs.
#include <d3d12.h>
#include <math.h>
#include <stdio.h>
#include "DarnerGuidesBrightness.h"
#include "DarnerGuidesCorrect.h"
#include "DarnerGuidesFill.h"
#include "DarnerGuidesMovers.h"
#include "DarnerGuidesNearest.h"

namespace Guides
{
static const UINT Uses = 16, Descriptors = 14, Tile = 16, Directions = 6;
static const D3D12_RESOURCE_STATES Readable = (D3D12_RESOURCE_STATES) (D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE | D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE);
static const D3D12_RESOURCE_STATES Writable = D3D12_RESOURCE_STATE_UNORDERED_ACCESS;
enum { Depth, Vectors, BrightnessA, BrightnessB, Travels, Movers, Nearest, Textures };

static SRWLOCK lock = SRWLOCK_INIT;
static ID3D12RootSignature* root;
static ID3D12PipelineState *brightness, *correct, *fill, *movers, *nearest;
static ID3D12DescriptorHeap* heap;
static ID3D12Resource* textures[Textures];
static UINT64 width;
static UINT height, use, latest;
static bool previous, ready, failed, off;
static const char* told;

// One line in %TEMP%, only when the state changes.
static void Tell(const char* what)
{
    if (told == what) return;
    told = what;
    wchar_t path[MAX_PATH + 40];
    DWORD length = GetTempPathW(MAX_PATH, path);
    if (length == 0 || length >= MAX_PATH || wcscat_s(path, GUIDES_LOG) != 0) return;
    HANDLE file = CreateFileW(path, FILE_APPEND_DATA, FILE_SHARE_READ, nullptr, OPEN_ALWAYS, 0, nullptr);
    if (file == INVALID_HANDLE_VALUE) return;
    LARGE_INTEGER bytes;
    if (GetFileSizeEx(file, &bytes) && bytes.QuadPart < 65536)
    {
        SYSTEMTIME t;
        GetLocalTime(&t);
        char line[256];
        int n = sprintf_s(line, "%04d-%02d-%02d %02d:%02d:%02d repeated-car fix: %s (%ux%u)\r\n", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond, what, (UINT) width, height);
        DWORD written;
        if (n > 0) WriteFile(file, line, (DWORD) n, &written, nullptr);
    }
    CloseHandle(file);
}

template <typename T> static void Drop(T*& object) { if (object != nullptr) { object->Release(); object = nullptr; } }

// Only once the caller says that the GPU is done with the feature.
static void Free()
{
    AcquireSRWLockExclusive(&lock);
    for (auto& texture : textures) Drop(texture);
    Drop(heap); Drop(brightness); Drop(correct); Drop(fill); Drop(movers); Drop(nearest); Drop(root);
    previous = ready = failed = false;
    ReleaseSRWLockExclusive(&lock);
}

static DXGI_FORMAT DepthView(DXGI_FORMAT format)
{
    switch (format)
    {
    case DXGI_FORMAT_R32G8X24_TYPELESS: case DXGI_FORMAT_D32_FLOAT_S8X24_UINT: case DXGI_FORMAT_R32_FLOAT_X8X24_TYPELESS: return DXGI_FORMAT_R32_FLOAT_X8X24_TYPELESS;
    case DXGI_FORMAT_R32_TYPELESS: case DXGI_FORMAT_D32_FLOAT: case DXGI_FORMAT_R32_FLOAT: return DXGI_FORMAT_R32_FLOAT;
    case DXGI_FORMAT_R24G8_TYPELESS: case DXGI_FORMAT_D24_UNORM_S8_UINT: case DXGI_FORMAT_R24_UNORM_X8_TYPELESS: return DXGI_FORMAT_R24_UNORM_X8_TYPELESS;
    case DXGI_FORMAT_R16_TYPELESS: case DXGI_FORMAT_D16_UNORM: case DXGI_FORMAT_R16_UNORM: return DXGI_FORMAT_R16_UNORM;
    default: return DXGI_FORMAT_UNKNOWN;
    }
}

static DXGI_FORMAT VectorView(DXGI_FORMAT format)
{
    switch (format)
    {
    case DXGI_FORMAT_R16G16_TYPELESS: case DXGI_FORMAT_R16G16_FLOAT: return DXGI_FORMAT_R16G16_FLOAT;
    case DXGI_FORMAT_R32G32_TYPELESS: case DXGI_FORMAT_R32G32_FLOAT: return DXGI_FORMAT_R32G32_FLOAT;
    case DXGI_FORMAT_R16G16B16A16_TYPELESS: case DXGI_FORMAT_R16G16B16A16_FLOAT: return DXGI_FORMAT_R16G16B16A16_FLOAT;
    default: return DXGI_FORMAT_UNKNOWN;
    }
}

static DXGI_FORMAT PictureView(DXGI_FORMAT format)
{
    switch (format)
    {
    case DXGI_FORMAT_R16G16B16A16_TYPELESS: case DXGI_FORMAT_R16G16B16A16_FLOAT: return DXGI_FORMAT_R16G16B16A16_FLOAT;
    case DXGI_FORMAT_R10G10B10A2_TYPELESS: case DXGI_FORMAT_R10G10B10A2_UNORM: return DXGI_FORMAT_R10G10B10A2_UNORM;
    case DXGI_FORMAT_R8G8B8A8_TYPELESS: case DXGI_FORMAT_R8G8B8A8_UNORM: case DXGI_FORMAT_R8G8B8A8_UNORM_SRGB: return DXGI_FORMAT_R8G8B8A8_UNORM;
    case DXGI_FORMAT_B8G8R8A8_TYPELESS: case DXGI_FORMAT_B8G8R8A8_UNORM: case DXGI_FORMAT_B8G8R8A8_UNORM_SRGB: return DXGI_FORMAT_B8G8R8A8_UNORM;
    case DXGI_FORMAT_R11G11B10_FLOAT: return format;
    default: return DXGI_FORMAT_UNKNOWN;
    }
}

static bool Make(ID3D12Device* device)
{
    if (FAILED(device->CreateRootSignature(0, g_Correct, sizeof g_Correct, IID_PPV_ARGS(&root)))) return false;
    D3D12_COMPUTE_PIPELINE_STATE_DESC pipeline = {};
    pipeline.pRootSignature = root;
    const struct { const BYTE* code; SIZE_T size; ID3D12PipelineState** into; } programs[] = {
        { g_Brightness, sizeof g_Brightness, &brightness }, { g_Movers, sizeof g_Movers, &movers }, { g_Nearest, sizeof g_Nearest, &nearest },
        { g_Correct, sizeof g_Correct, &correct }, { g_Fill, sizeof g_Fill, &fill } };
    for (const auto& program : programs)
    {
        pipeline.CS = { program.code, program.size };
        if (FAILED(device->CreateComputePipelineState(&pipeline, IID_PPV_ARGS(program.into)))) return false;
    }
    D3D12_DESCRIPTOR_HEAP_DESC descriptors = { D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV, Uses * Descriptors, D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE, 0 };
    if (FAILED(device->CreateDescriptorHeap(&descriptors, IID_PPV_ARGS(&heap)))) return false;
    static const DXGI_FORMAT formats[Textures] = { DXGI_FORMAT_R32_FLOAT, DXGI_FORMAT_R16G16_FLOAT, DXGI_FORMAT_R16_FLOAT, DXGI_FORMAT_R16_FLOAT, DXGI_FORMAT_R8_UINT, DXGI_FORMAT_R32_UINT, DXGI_FORMAT_R32_UINT };
    for (int i = 0; i < Textures; i++)
    {
        D3D12_HEAP_PROPERTIES where = { D3D12_HEAP_TYPE_DEFAULT };
        D3D12_RESOURCE_DESC desc = {};
        desc.Dimension = D3D12_RESOURCE_DIMENSION_TEXTURE2D;
        desc.Width = i < Movers ? width : (width + Tile - 1) / Tile * (i == Nearest ? Directions : 1);
        desc.Height = i < Movers ? height : (height + Tile - 1) / Tile;
        desc.DepthOrArraySize = 1; desc.MipLevels = 1;
        desc.Format = formats[i]; desc.SampleDesc.Count = 1; desc.Flags = D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS;
        if (FAILED(device->CreateCommittedResource(&where, D3D12_HEAP_FLAG_NONE, &desc, Readable, nullptr, IID_PPV_ARGS(&textures[i])))) return false;
    }
    return true;
}

static void Turn(ID3D12GraphicsCommandList* list, ID3D12Resource* const* which, UINT count, D3D12_RESOURCE_STATES from, D3D12_RESOURCE_STATES to)
{
    D3D12_RESOURCE_BARRIER barriers[Textures] = {};
    for (UINT i = 0; i < count; i++) barriers[i].Transition = { which[i], D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES, from, to };
    list->ResourceBarrier(count, barriers);
}

static bool Record(ID3D12GraphicsCommandList* list, Parameters* p, ID3D12Resource* depth, ID3D12Resource* vectors, bool reset)
{
    ID3D12Resource* picture = nullptr;
    void* matrix = nullptr;
    p->Get("DLSSG.Backbuffer", &picture);
    p->Get("DLSSG.ClipToPrevClip", &matrix);
    if (picture == nullptr || matrix == nullptr) { Tell("inactive, no picture or camera"); return false; }
    unsigned int part[4] = {}, corner[4] = {};
    static const char* const parts[4] = { "DLSSG.DepthSubrectWidth", "DLSSG.DepthSubrectHeight", "DLSSG.MVecsSubrectWidth", "DLSSG.MVecsSubrectHeight" };
    static const char* const corners[4] = { "DLSSG.DepthSubrectBaseX", "DLSSG.DepthSubrectBaseY", "DLSSG.MVecsSubrectBaseX", "DLSSG.MVecsSubrectBaseY" };
    for (int i = 0; i < 4; i++) { p->Get(parts[i], &part[i]); p->Get(corners[i], &corner[i]); }
    const D3D12_RESOURCE_DESC d = depth->GetDesc(), v = vectors->GetDesc(), s = picture->GetDesc();
    const DXGI_FORMAT views[3] = { DepthView(d.Format), VectorView(v.Format), PictureView(s.Format) };
    if (part[0] == 0 || part[1] == 0 || part[0] != part[2] || part[1] != part[3] || corner[0] | corner[1] | corner[2] | corner[3] ||
        part[0] > d.Width || part[1] > d.Height || part[0] > v.Width || part[1] > v.Height)
    { Tell("inactive, depth and vectors differ in size"); return false; }
    if (views[0] == DXGI_FORMAT_UNKNOWN || views[1] == DXGI_FORMAT_UNKNOWN || views[2] == DXGI_FORMAT_UNKNOWN || d.SampleDesc.Count != 1 || s.SampleDesc.Count != 1)
    { Tell("inactive, unknown texture format"); return false; }
    ID3D12Device* device = nullptr;
    if (FAILED(list->GetDevice(IID_PPV_ARGS(&device)))) return false;
    if (!ready)
    {
        width = d.Width; height = d.Height; previous = false;
        ready = Make(device);
        failed = !ready;
    }
    // Another size without a new feature: the old textures may still be in use, so the originals are used until the feature is made anew.
    if (!ready || d.Width != width || d.Height != height)
    {
        device->Release();
        Tell(failed ? "inactive, the GPU refused its resources" : "inactive, the size changed");
        return false;
    }
    if (reset) previous = false;
    const UINT current = latest ^ 1;
    const UINT step = device->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV);
    const UINT first = (use++ % Uses) * Descriptors;
    D3D12_CPU_DESCRIPTOR_HANDLE cpu = heap->GetCPUDescriptorHandleForHeapStart();
    D3D12_GPU_DESCRIPTOR_HANDLE gpu = heap->GetGPUDescriptorHandleForHeapStart();
    cpu.ptr += (SIZE_T) first * step;
    gpu.ptr += (UINT64) first * step;
    ID3D12Resource* const reads[8] = { depth, vectors, picture, textures[BrightnessA + current], textures[BrightnessA + latest], textures[Travels], textures[Movers], textures[Nearest] };
    for (int i = 0; i < 8; i++, cpu.ptr += step)
    {
        D3D12_SHADER_RESOURCE_VIEW_DESC view = {};
        view.Format = i < 3 ? views[i] : i < 5 ? DXGI_FORMAT_R16_FLOAT : i == 5 ? DXGI_FORMAT_R8_UINT : DXGI_FORMAT_R32_UINT;
        view.ViewDimension = D3D12_SRV_DIMENSION_TEXTURE2D;
        view.Shader4ComponentMapping = D3D12_DEFAULT_SHADER_4_COMPONENT_MAPPING;
        view.Texture2D.MipLevels = 1;
        device->CreateShaderResourceView(reads[i], &view, cpu);
    }
    ID3D12Resource* const writes[6] = { textures[Depth], textures[Vectors], textures[BrightnessA + current], textures[Travels], textures[Movers], textures[Nearest] };
    for (int i = 0; i < 6; i++, cpu.ptr += step) device->CreateUnorderedAccessView(writes[i], nullptr, nullptr, cpu);
    device->Release();

    struct { float matrix[16], size[2], toPixels[2], pictureScale[2]; UINT hasPrevious, unused; } frame = {};
    memcpy(frame.matrix, matrix, sizeof frame.matrix);
    frame.size[0] = (float) part[0]; frame.size[1] = (float) part[1];
    frame.toPixels[0] = frame.toPixels[1] = 1;
    p->Get("DLSSG.MvecScaleX", &frame.toPixels[0]);
    p->Get("DLSSG.MvecScaleY", &frame.toPixels[1]);
    unsigned int shown[2] = {};
    p->Get("DLSSG.BackbufferSubrectWidth", &shown[0]);
    p->Get("DLSSG.BackbufferSubrectHeight", &shown[1]);
    frame.pictureScale[0] = shown[0] != 0 && shown[0] < s.Width ? (float) shown[0] / (float) s.Width : 1;
    frame.pictureScale[1] = shown[1] != 0 && shown[1] < s.Height ? (float) shown[1] / (float) s.Height : 1;
    frame.hasPrevious = previous;

    list->SetDescriptorHeaps(1, &heap);
    list->SetComputeRootSignature(root);
    list->SetComputeRoot32BitConstants(0, sizeof frame / 4, &frame, 0);
    list->SetComputeRootDescriptorTable(1, gpu);
    const UINT x = (part[0] + 7) / 8, y = (part[1] + 7) / 8;
    Turn(list, writes, 6, Readable, Writable);
    list->SetPipelineState(brightness);
    list->Dispatch(x, y, 1);
    list->SetPipelineState(movers);
    const UINT tilesX = (part[0] + Tile * 8 - 1) / (Tile * 8), tilesY = (part[1] + Tile * 8 - 1) / (Tile * 8);
    list->Dispatch(tilesX, tilesY, 1);
    Turn(list, &writes[4], 1, Writable, Readable);
    list->SetPipelineState(nearest);
    list->Dispatch(tilesX, tilesY, 1);
    Turn(list, &writes[5], 1, Writable, Readable);
    Turn(list, &writes[2], 1, Writable, Readable);
    list->SetPipelineState(correct);
    list->Dispatch(x, y, 1);
    Turn(list, &writes[3], 1, Writable, Readable);
    D3D12_RESOURCE_BARRIER order[2] = {};
    for (int i = 0; i < 2; i++) { order[i].Type = D3D12_RESOURCE_BARRIER_TYPE_UAV; order[i].UAV.pResource = writes[i]; }
    list->ResourceBarrier(2, order);
    list->SetPipelineState(fill);
    list->Dispatch(x, y, 1);
    Turn(list, writes, 2, Writable, Readable);
    latest = current;
    previous = true;
    // A camera that never moves means that the game does not send its own: still objects cannot be told from moving ones then.
    static bool moved;
    for (int i = 0; i < 16 && !moved; i++) moved = fabsf(frame.matrix[i] - (i % 5 == 0 ? 1.0f : 0.0f)) > 1e-4f;
    Tell(moved ? "active" : "active, the camera has not moved yet");
    return true;
}

static bool TurnedOff(HMODULE module)
{
    static UINT count;
    if (count++ % 64 == 0)
    {
        wchar_t path[1024];
        DWORD length = GetModuleFileNameW(module, path, ARRAYSIZE(path));
        wchar_t* slash = length != 0 && length < ARRAYSIZE(path) ? wcsrchr(path, L'\\') : nullptr;
        if (slash != nullptr) slash[1] = 0;
        off = slash != nullptr && wcscat_s(path, L"repeated-car-fix.off") == 0 && GetFileAttributesW(path) != INVALID_FILE_ATTRIBUTES;
    }
    return off;
}

// Puts the corrected textures into the parameters for one generated picture, and the caller's back afterwards.
struct Swap
{
    Parameters* parameters = nullptr;
    ID3D12Resource *depth = nullptr, *vectors = nullptr;
    bool swapped = false;

    Swap(HMODULE module, void* list, Parameters* p, int index, bool reset) : parameters(p)
    {
        // A frame's pictures are recorded one after the other; the first one's work serves all.
        static bool made;
        AcquireSRWLockExclusive(&lock);
        if (p != nullptr && list != nullptr && Succeeded(p->Get("DLSSG.Depth", &depth)) && Succeeded(p->Get("DLSSG.MVecs", &vectors)) && depth != nullptr && vectors != nullptr)
        {
            if (index <= 1)
            {
                made = false;
                if (TurnedOff(module)) { previous = false; Tell("turned off by repeated-car-fix.off"); }
                else if (!failed) made = Record((ID3D12GraphicsCommandList*) list, p, depth, vectors, reset);
            }
            if (made && ready)
            {
                p->Set("DLSSG.Depth", textures[Depth]);
                p->Set("DLSSG.MVecs", textures[Vectors]);
                swapped = true;
            }
        }
        ReleaseSRWLockExclusive(&lock);
    }
    ~Swap()
    {
        if (!swapped) return;
        parameters->Set("DLSSG.Depth", depth);
        parameters->Set("DLSSG.MVecs", vectors);
    }
};
}
