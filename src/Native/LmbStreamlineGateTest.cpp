// Test for LmbStreamlineGate.cpp, run beside a copy of OptiScaler (never in the game's folder). Built twice: as larp.exe, and with
// /LD /DRUNTIME as the larp_runtime.dll it loads, so that everything is loaded in the game's order. It asks for Streamline exactly as
// larp-more-better v0.9.1 does (larp-gpu, slfg.rs). Arguments: <folder with sl.interposer.dll> <folder with nvngx_dlssd.dll>,
// then "support" to stop before any picture is evaluated.
// "larp.exe library <larp_runtime.dll>" checks whether a real version still has what LmbStreamlineGate looks for.
#include <windows.h>
#include <stdio.h>
#include <math.h>
#ifndef RUNTIME
#define LMB_STREAMLINE_GATE_TEST
#include "LmbStreamlineGate.cpp"
int wmain(int argc, wchar_t** argv) {
    setvbuf(stdout, nullptr, _IONBF, 0);
    if (argc < 3) return 2;
    if (!wcscmp(argv[1], L"library")) {
        auto library = reinterpret_cast<BYTE*>(LoadLibraryExW(argv[2], nullptr, DONT_RESOLVE_DLL_REFERENCES));
        bool ok = library && Install(library);
        printf("%s CreateDXGIFactory1 is in its import table\n", ok ? "ok  " : "FAIL");
        return !ok;
    }
    HMODULE runtime = LoadLibraryW(L"larp_runtime.dll");
    auto run = runtime ? reinterpret_cast<int (*)(const wchar_t*, const wchar_t*, bool)>(GetProcAddress(runtime, "Run")) : nullptr;
    if (!run) { printf("FAIL larp_runtime.dll: %lu\n", GetLastError()); return 1; }
    int failed = run(argv[1], argv[2], argc > 3 && !wcscmp(argv[3], L"support"));
    // OptiScaler's threads do not outlive the test.
    TerminateProcess(GetCurrentProcess(), failed);
    return failed;
}
#else
#include <d3d12.h>
#include <dxgi1_6.h>
#pragma comment(lib, "dxgi")
#pragma comment(lib, "d3d12")

static int failed;
static void Check(bool ok, const char* what) { printf("%s %s\n", ok ? "ok  " : "FAIL", what); if (!ok) ++failed; }
struct Base { void* next; GUID kind; size_t version; };
struct Preferences {
    Base base; bool console; unsigned level; const wchar_t* const* paths; unsigned count; const wchar_t* logs; void *allocate, *release;
    void (*message)(unsigned, const char*); unsigned long long flags; const unsigned* features; unsigned featureCount, application, engine;
    const char *engineVersion, *project; unsigned api;
};
struct AdapterInfo { Base base; const void* luid; unsigned size; void* vulkan; };
struct RrOptions {
    Base base; unsigned mode, width, height; float sharpness, preExposure, exposureScale; char hdr, x, y; unsigned packed;
    float view[16], world[16]; char alpha; unsigned preset[6];
};
struct RrSettings { Base base; unsigned width, height; float sharpness; unsigned minWidth, minHeight, maxWidth, maxHeight; };
static_assert(sizeof(RrOptions) == 224 && sizeof(RrSettings) == 64 && offsetof(Preferences, api) == 136, "Streamline's layout");
static void Message(unsigned kind, const char* text) { if (kind) printf("     streamline: %s", text); }

struct Resource { Base base; char kind; void *native, *memory, *view; unsigned state, width, height, format, mips, layers; unsigned long long address; unsigned flags, usage; unsigned short internal, reserved; };
struct Tag { Base base; Resource* resource; unsigned kind, lifecycle, extent[4]; };
struct Constants {
    Base base; float viewToClip[16], clipToView[16], clipToLens[16], clipToPrevious[16], previousToClip[16], jitter[2], motionScale[2], pinhole[2],
    position[3], up[3], right[3], forward[3], nearest, farthest, fov, aspect, invalidMotion; char inverted, cameraMotion, motion3d, reset, orthographic, dilated, jittered; float separation;
};
struct Viewport { Base base; unsigned value; };
static_assert(sizeof(Resource) == 112 && sizeof(Tag) == 64 && sizeof(Constants) == 456, "Streamline's layout");
static ID3D12Device* g_device;
static ID3D12Resource* Make(D3D12_HEAP_TYPE type, unsigned long long w, unsigned h, DXGI_FORMAT f, D3D12_RESOURCE_STATES state) {
    D3D12_HEAP_PROPERTIES heap{type}; bool buffer = f == DXGI_FORMAT_UNKNOWN;
    D3D12_RESOURCE_DESC d{buffer ? D3D12_RESOURCE_DIMENSION_BUFFER : D3D12_RESOURCE_DIMENSION_TEXTURE2D, 0, w, h, 1, 1, f, {1, 0},
        buffer ? D3D12_TEXTURE_LAYOUT_ROW_MAJOR : D3D12_TEXTURE_LAYOUT_UNKNOWN, buffer ? D3D12_RESOURCE_FLAG_NONE : D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS};
    ID3D12Resource* r = nullptr;
    g_device->CreateCommittedResource(&heap, D3D12_HEAP_FLAG_NONE, &d, state, nullptr, __uuidof(ID3D12Resource), reinterpret_cast<void**>(&r));
    return r;
}
static unsigned Pitch(unsigned w) { return (w * 16 + 255) & ~255u; }
static void Copy(ID3D12GraphicsCommandList* list, ID3D12Resource* to, ID3D12Resource* from, ID3D12Resource* buffer, unsigned w, unsigned h) {
    D3D12_TEXTURE_COPY_LOCATION a{to, D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX}, b{from, D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX};
    auto& place = to == buffer ? a : b; place.Type = D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT;
    place.PlacedFootprint = {0, {DXGI_FORMAT_R32G32B32A32_FLOAT, w, h, 1, Pitch(w)}};
    list->CopyTextureRegion(&a, 0, 0, 0, &b, nullptr);
}
static void Move(ID3D12GraphicsCommandList* list, ID3D12Resource* r, D3D12_RESOURCE_STATES from, D3D12_RESOURCE_STATES to) {
    D3D12_RESOURCE_BARRIER b{D3D12_RESOURCE_BARRIER_TYPE_TRANSITION}; b.Transition = {r, 0, from, to}; list->ResourceBarrier(1, &b);
}
static float Noise() { static unsigned x = 1; x = x * 1664525 + 1013904223; return static_cast<float>(x >> 8) / 16777216.0f; }

extern "C" __declspec(dllexport) int Run(const wchar_t* streamline, const wchar_t* models, bool supportOnly) {
    setvbuf(stdout, nullptr, _IONBF, 0);
    IDXGIFactory1* one = nullptr; IDXGIFactory6* six = nullptr; IDXGIAdapter1* adapter = nullptr; DXGI_ADAPTER_DESC1 d{};
    // The settings' question comes first and is the only one by preference that is answered with an NVIDIA card.
    IDXGIAdapter1* described = nullptr;
    for (int turn = 0; turn < 2; ++turn) {
        CreateDXGIFactory1(__uuidof(IDXGIFactory1), reinterpret_cast<void**>(&one));
        one->QueryInterface(__uuidof(IDXGIFactory6), reinterpret_cast<void**>(&six));
        six->EnumAdapterByGpuPreference(0, DXGI_GPU_PREFERENCE_HIGH_PERFORMANCE, __uuidof(IDXGIAdapter1), reinterpret_cast<void**>(&adapter));
        adapter->GetDesc1(&d); printf("     asked %d: %ls (%04x), %llu MB\n", turn + 1, d.Description, d.VendorId, static_cast<unsigned long long>(d.DedicatedVideoMemory >> 20));
        Check(turn ? d.VendorId != 0x10DE : d.VendorId == 0x10DE && wcsstr(d.Description, L"RTX 50") && d.DedicatedVideoMemory, turn ? "later questions get the real card" : "the settings see an RTX 50");
        IDXGIOutput* screen = nullptr;
        Check(SUCCEEDED(adapter->EnumOutputs(0, &screen)), "with its screens"); if (screen) screen->Release();
        if (turn) adapter->Release(); else described = adapter;
        six->Release(); one->Release();
    }
    CreateDXGIFactory1(__uuidof(IDXGIFactory1), reinterpret_cast<void**>(&one));
    bool nvidia = false;
    for (UINT i = 0; SUCCEEDED(one->EnumAdapters1(i, &adapter)); ++i) {
        adapter->GetDesc1(&d); printf("     list %u: %ls (%04x)\n", i, d.Description, d.VendorId);
        nvidia |= d.VendorId == 0x10DE && !(d.Flags & DXGI_ADAPTER_FLAG_SOFTWARE); adapter->Release();
    }
    Check(nvidia, "larp-more-better's check finds an NVIDIA adapter");
    IUnknown* same = nullptr;
    Check(SUCCEEDED(one->QueryInterface(__uuidof(IDXGIFactory6), reinterpret_cast<void**>(&same))), "the factory still gives its newer interfaces");
    if (same) same->Release();
    one->Release();
    CreateDXGIFactory2(0, __uuidof(IDXGIFactory6), reinterpret_cast<void**>(&six));
    six->EnumAdapterByGpuPreference(0, DXGI_GPU_PREFERENCE_HIGH_PERFORMANCE, __uuidof(IDXGIAdapter1), reinterpret_cast<void**>(&adapter));
    adapter->GetDesc1(&d); printf("     renders on: %ls (%04x)\n", d.Description, d.VendorId);
    Check(d.VendorId != 0x10DE, "the card to render on keeps its own vendor");
    if (!nvidia) return failed;

    wchar_t path[MAX_PATH]; swprintf_s(path, L"%s\\sl.interposer.dll", streamline);
    HMODULE sl = LoadLibraryExW(path, nullptr, LOAD_WITH_ALTERED_SEARCH_PATH);
    Check(sl != nullptr, "sl.interposer.dll is loaded"); if (!sl) return failed;
    auto init = reinterpret_cast<int (*)(const Preferences*, unsigned long long)>(GetProcAddress(sl, "slInit"));
    auto supported = reinterpret_cast<int (*)(unsigned, const AdapterInfo*)>(GetProcAddress(sl, "slIsFeatureSupported"));
    auto setDevice = reinterpret_cast<int (*)(void*)>(GetProcAddress(sl, "slSetD3DDevice"));
    auto function = reinterpret_cast<int (*)(unsigned, const char*, void**)>(GetProcAddress(sl, "slGetFeatureFunction"));
    const wchar_t* paths[] = {streamline, models};
    const unsigned features[] = {0, 1001};
    Preferences p{}; p.base = {nullptr, {0x1ca10965, 0xbf8e, 0x432b, {0x8d, 0xa1, 0x67, 0x16, 0xd8, 0x79, 0xfb, 0x14}}, 1};
    p.level = 1; p.paths = paths; p.count = 2; p.message = Message; p.flags = 1 | 2 | 4 | 128; p.features = features; p.featureCount = 2;
    p.engineVersion = "1.0"; p.project = "7b1f6c1e-2d55-4a53-9d0c-3f4d0a6a9b10"; p.api = 1;
    int said = init(&p, (2ull << 48) | (14ull << 32) | (16ull << 16) | 0xfedc);
    printf("     slInit: %d\n", said); Check(said == 0, "Streamline starts"); if (said) return failed;
    AdapterInfo info{{nullptr, {0x0677315f, 0xa746, 0x4492, {0x9f, 0x42, 0xcb, 0x61, 0x42, 0xc9, 0xc3, 0xd4}}, 1}, &d.AdapterLuid, sizeof(LUID), nullptr};
    said = supported(0, &info); printf("     DLSS Super Resolution: %d\n", said); Check(said == 0, "DLSS Super Resolution is supported");
    said = supported(1001, &info); printf("     DLSS Ray Reconstruction: %d\n", said); Check(said == 0, "DLSS Ray Reconstruction is supported");
    ID3D12Device* device = nullptr;
    Check(SUCCEEDED(D3D12CreateDevice(adapter, D3D_FEATURE_LEVEL_12_0, __uuidof(ID3D12Device), reinterpret_cast<void**>(&device))), "a device");
    // Only now: larp-more-better has made no device yet when it asks the questions above.
    ID3D12Device* made = nullptr;
    Check(SUCCEEDED(D3D12CreateDevice(described, D3D_FEATURE_LEVEL_12_0, __uuidof(ID3D12Device), reinterpret_cast<void**>(&made))), "a device can be made on the card the settings see"); if (made) made->Release();
    described->Release();
    said = setDevice(device); printf("     slSetD3DDevice: %d\n", said); Check(said == 0, "Streamline takes the device");
    int (*range)(const RrOptions*, RrSettings*) = nullptr;
    function(1001, "slDLSSDGetOptimalSettings", reinterpret_cast<void**>(&range));
    Check(range != nullptr, "Ray Reconstruction has its functions"); if (!range) return failed;
    RrOptions o{}; o.base = {nullptr, {0x0ad87504, 0x774e, 0x4bf3, {0x96, 0x33, 0xa4, 0x4d, 0x1f, 0x7f, 0x9c, 0xb8}}, 3};
    o.mode = 2; o.width = 3440; o.height = 1440; o.preExposure = o.exposureScale = 1; o.hdr = 1; o.packed = 1;
    RrSettings s{}; s.base = {nullptr, {0xfbd0c637, 0xa28f, 0x41f2, {0xbc, 0x91, 0xb4, 0x21, 0xfa, 0xee, 0x8e, 0x1e}}, 1};
    said = range(&o, &s); printf("     render size for 3440x1440 balanced: %d, %ux%u\n", said, s.width, s.height);
    Check(said == 0 && s.width > 0 && s.width < 3440, "Ray Reconstruction gives a render size");
    if (supportOnly) return failed;
    // Noisy pictures of a still wall, darker on its left half: the answer has to keep both levels and lose the noise. A runtime may still
    // be preparing its network at first and only enlarge the picture, so there are 30 seconds of them.
    g_device = device;
    int (*setOptions)(const Viewport*, const RrOptions*) = nullptr; function(1001, "slDLSSDSetOptions", reinterpret_cast<void**>(&setOptions));
    auto token = reinterpret_cast<int (*)(void**, const unsigned*)>(GetProcAddress(sl, "slGetNewFrameToken"));
    auto setConstants = reinterpret_cast<int (*)(const Constants*, const void*, const Viewport*)>(GetProcAddress(sl, "slSetConstants"));
    auto setTags = reinterpret_cast<int (*)(const void*, const Viewport*, const Tag*, unsigned, void*)>(GetProcAddress(sl, "slSetTagForFrame"));
    auto evaluate = reinterpret_cast<int (*)(unsigned, const void*, const Base* const*, unsigned, void*)>(GetProcAddress(sl, "slEvaluateFeature"));
    const unsigned w = s.width, h = s.height, W = o.width, H = o.height;
    D3D12_COMMAND_QUEUE_DESC qd{}; ID3D12CommandQueue* queue = nullptr; ID3D12CommandAllocator* allocator = nullptr; ID3D12GraphicsCommandList* list = nullptr; ID3D12Fence* fence = nullptr;
    device->CreateCommandQueue(&qd, __uuidof(ID3D12CommandQueue), reinterpret_cast<void**>(&queue));
    device->CreateCommandAllocator(D3D12_COMMAND_LIST_TYPE_DIRECT, __uuidof(ID3D12CommandAllocator), reinterpret_cast<void**>(&allocator));
    device->CreateCommandList(0, D3D12_COMMAND_LIST_TYPE_DIRECT, allocator, nullptr, __uuidof(ID3D12GraphicsCommandList), reinterpret_cast<void**>(&list));
    device->CreateFence(0, D3D12_FENCE_FLAG_NONE, __uuidof(ID3D12Fence), reinterpret_cast<void**>(&fence));
    // Colour, depth, motion, diffuse albedo, specular albedo, normal and roughness, specular hit distance; then the answer.
    const unsigned kinds[] = {3, 0, 1, 7, 8, 14, 42, 4}; const float fixed[7][4] = {{}, {0.01f, 0, 0, 0}, {}, {0.5f, 0.5f, 0.5f, 1}, {0.04f, 0.04f, 0.04f, 1}, {0, 0, 1, 0.8f}, {10, 0, 0, 0}};
    const auto read = D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE, target = D3D12_RESOURCE_STATE_COPY_DEST;
    ID3D12Resource *texture[8], *upload[7], *back = Make(D3D12_HEAP_TYPE_READBACK, static_cast<unsigned long long>(Pitch(W)) * H, 1, DXGI_FORMAT_UNKNOWN, target);
    float* pixels[7];
    for (int i = 0; i < 8; ++i) texture[i] = Make(D3D12_HEAP_TYPE_DEFAULT, i == 7 ? W : w, i == 7 ? H : h, DXGI_FORMAT_R32G32B32A32_FLOAT, i == 7 ? D3D12_RESOURCE_STATE_UNORDERED_ACCESS : target);
    for (int i = 0; i < 7; ++i) {
        upload[i] = Make(D3D12_HEAP_TYPE_UPLOAD, static_cast<unsigned long long>(Pitch(w)) * h, 1, DXGI_FORMAT_UNKNOWN, D3D12_RESOURCE_STATE_GENERIC_READ);
        upload[i]->Map(0, nullptr, reinterpret_cast<void**>(&pixels[i]));
        for (unsigned y = 0; y < h; ++y) for (unsigned x = 0; x < w; ++x) memcpy(pixels[i] + y * Pitch(w) / 4 + x * 4, fixed[i], 16);
    }
    Viewport view{{nullptr, {0x171b6435, 0x9b3c, 0x4fc8, {0x99, 0x94, 0xfb, 0xe5, 0x25, 0x69, 0xaa, 0xa4}}, 1}, 7};
    for (int i = 0; i < 4; ++i) o.view[i * 5] = o.world[i * 5] = 1;
    HANDLE event = CreateEventW(nullptr, FALSE, FALSE, nullptr); int bad = 0; double inMean = 0, inSquare = 0, milliseconds = 0;
    D3D12_QUERY_HEAP_DESC hd{D3D12_QUERY_HEAP_TYPE_TIMESTAMP, 2}; ID3D12QueryHeap* times = nullptr; device->CreateQueryHeap(&hd, __uuidof(ID3D12QueryHeap), reinterpret_cast<void**>(&times));
    ID3D12Resource* stamps = Make(D3D12_HEAP_TYPE_READBACK, 16, 1, DXGI_FORMAT_UNKNOWN, target); UINT64 frequency = 1; queue->GetTimestampFrequency(&frequency);
    ULONGLONG start = GetTickCount64(); bool last = false; unsigned frame = 0; double reported = -1;
    while (!last) {
        ++frame; last = GetTickCount64() - start > 30000;
        inMean = inSquare = 0;
        for (unsigned y = 0; y < h; ++y) for (unsigned x = 0; x < w; ++x) {
            float level = x < w / 2 ? 0.1f : 0.4f, v = level * 2 * Noise(), *at = pixels[0] + y * Pitch(w) / 4 + x * 4; at[0] = at[1] = at[2] = v; at[3] = 1;
            if (x >= w / 2) { inMean += v; inSquare += v * v; }
        }
        for (int i = 0; i < 7; ++i) { Copy(list, texture[i], upload[i], upload[i], w, h); Move(list, texture[i], target, read); }
        void* now = nullptr; bad |= token(&now, &frame);
        Constants c{}; c.base = {nullptr, {0xdcd35ad7, 0x4e4a, 0x4bad, {0xa9, 0x0c, 0xe0, 0xc4, 0x9e, 0xb2, 0x3a, 0xfe}}, 2};
        const float n = 0.1f, sx = 1 / 1.7f, sy = sx * 3440 / 1440;
        c.viewToClip[0] = sx; c.viewToClip[5] = sy; c.viewToClip[11] = 1; c.viewToClip[14] = n; c.clipToView[0] = 1 / sx; c.clipToView[5] = 1 / sy; c.clipToView[11] = 1 / n; c.clipToView[14] = 1;
        for (int i = 0; i < 4; ++i) c.clipToLens[i * 5] = c.clipToPrevious[i * 5] = c.previousToClip[i * 5] = 1;
        c.motionScale[0] = c.motionScale[1] = 1; c.up[1] = c.right[0] = c.forward[2] = 1; c.nearest = n; c.farthest = 10000; c.fov = 1; c.aspect = 3440.0f / 1440; c.invalidMotion = 3.4e38f;
        c.inverted = 1; c.cameraMotion = 1; c.reset = frame == 1; c.separation = 40;
        bad |= setConstants(&c, now, &view); bad |= setOptions(&view, &o);
        Resource r[8]{}; Tag tags[8]{};
        for (int i = 0; i < 8; ++i) {
            r[i].base = {nullptr, {0x3a9d70cf, 0x2418, 0x4b72, {0x83, 0x91, 0x13, 0xf8, 0x72, 0x1c, 0x72, 0x61}}, 1}; r[i].native = texture[i]; r[i].state = i == 7 ? D3D12_RESOURCE_STATE_UNORDERED_ACCESS : read;
            tags[i].base = {nullptr, {0x4c6a5aad, 0xb445, 0x496c, {0x87, 0xff, 0x1a, 0xf3, 0x84, 0x5b, 0xe6, 0x53}}, 1}; tags[i].resource = &r[i]; tags[i].kind = kinds[i]; tags[i].lifecycle = 2;
            tags[i].extent[2] = i == 7 ? W : w; tags[i].extent[3] = i == 7 ? H : h;
        }
        bad |= setTags(now, &view, tags, 8, list);
        list->EndQuery(times, D3D12_QUERY_TYPE_TIMESTAMP, 0);
        const Base* inputs[] = {&view.base}; int result = evaluate(1001, now, inputs, 1, list); if (result && !bad) printf("     evaluate: %d\n", result); bad |= result;
        list->EndQuery(times, D3D12_QUERY_TYPE_TIMESTAMP, 1); list->ResolveQueryData(times, D3D12_QUERY_TYPE_TIMESTAMP, 0, 2, stamps, 0);
        for (int i = 0; i < 7; ++i) Move(list, texture[i], read, target);
        if (last) { Move(list, texture[7], D3D12_RESOURCE_STATE_UNORDERED_ACCESS, D3D12_RESOURCE_STATE_COPY_SOURCE); Copy(list, back, texture[7], back, W, H); }
        if (FAILED(list->Close())) bad |= 1 << 20;
        ID3D12CommandList* lists[] = {list}; queue->ExecuteCommandLists(1, lists); queue->Signal(fence, frame); fence->SetEventOnCompletion(frame, event);
        if (WaitForSingleObject(event, 20000)) { bad |= 1 << 21; break; }
        UINT64* t2 = nullptr; stamps->Map(0, nullptr, reinterpret_cast<void**>(&t2)); milliseconds = 1000.0 * static_cast<double>(t2[1] - t2[0]) / static_cast<double>(frequency); stamps->Unmap(0, nullptr);
        if (milliseconds > reported * 2 + 0.3) { printf("     picture %u, %.1f s: %.2f ms on the card\n", frame, (GetTickCount64() - start) / 1000.0, milliseconds); reported = milliseconds; }
        allocator->Reset(); list->Reset(allocator, nullptr);
    }
    Check(!bad, "every picture is evaluated"); Check(device->GetDeviceRemovedReason() == S_OK, "the card is still there");
    if (bad) { printf("     codes: %x\n", bad); return failed; }
    float* out = nullptr; back->Map(0, nullptr, reinterpret_cast<void**>(&out)); double sum[2]{}, square[2]{}; unsigned long long count = 0; bool finite = true;
    for (unsigned y = 100; y < H - 100; ++y) for (unsigned x = 100; x < W / 2 - 100; ++x) { ++count; for (int side = 0; side < 2; ++side) { double v = out[y * Pitch(W) / 4 + (x + side * W / 2) * 4]; finite &= v == v && v < 1e6; sum[side] += v; square[side] += v * v; } }
    double left = sum[0] / count, right = sum[1] / count, m = inMean / (static_cast<double>(w - w / 2) * h);
    double noiseIn = sqrt(inSquare / (static_cast<double>(w - w / 2) * h) - m * m), noiseOut = sqrt(fmax(0, square[1] / count - right * right));
    printf("     dark %.3f (0.100), light %.3f (0.400), noise %.3f -> %.4f, %.2f ms on the card\n", left, right, noiseIn, noiseOut, milliseconds);
    Check(finite && fabs(left - 0.1) < 0.03 && fabs(right - 0.4) < 0.08, "the picture keeps its levels"); Check(noiseOut < noiseIn / 5, "the noise is gone");
    return failed;
}
#endif
