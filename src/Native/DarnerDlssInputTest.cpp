// Test for DarnerDlssInput.cpp, run beside a copy of OptiScaler (never in the game's folder). It asks for DLSS exactly as
// Darner v2026.12.25.01 does (render/dlss.rs) and has one real picture upscaled on the card.
#define DARNER_DLSS_INPUT_TEST
#include "DarnerDlssInput.cpp"
#include <d3d12.h>
#include <dxgi1_6.h>
#include <vector>
#include <math.h>
#pragma comment(lib, "d3d12")
#pragma comment(lib, "dxgi")
#pragma comment(lib, "advapi32")

static int failed;
static void Check(bool ok, const char* what) { printf("%s %s\n", ok ? "ok  " : "FAIL", what); fflush(stdout); if (!ok) ++failed; }
static bool Well(unsigned said) { return (said & 0xFFF00000u) != 0xBAD00000u; }
struct Info { const wchar_t* const* paths; unsigned count; void* internal; size_t log; unsigned level; bool alone; };
struct Map {
    void* p;
    template <class T> void set(int slot, const char* n, T v) { reinterpret_cast<void (*)(void*, const char*, T)>((*reinterpret_cast<void***>(p))[slot])(p, n, v); }
    void res(const char* n, void* v) { set(1, n, v); }
    void i32(const char* n, int v) { set(3, n, v); }
    void u32(const char* n, unsigned v) { set(4, n, v); }
    void f32(const char* n, float v) { set(6, n, v); }
    template <class T> bool get(int slot, const char* n, T* v) { return Well(reinterpret_cast<unsigned (*)(void*, const char*, T*)>((*reinterpret_cast<void***>(p))[slot])(p, n, v)); }
};
static ID3D12Device* device;
static ID3D12Resource* Texture(unsigned w, unsigned h, DXGI_FORMAT f, D3D12_RESOURCE_STATES state) {
    D3D12_HEAP_PROPERTIES heap{D3D12_HEAP_TYPE_DEFAULT};
    D3D12_RESOURCE_DESC d{D3D12_RESOURCE_DIMENSION_TEXTURE2D, 0, w, h, 1, 1, f, {1, 0}, D3D12_TEXTURE_LAYOUT_UNKNOWN, D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS};
    ID3D12Resource* r = nullptr;
    device->CreateCommittedResource(&heap, D3D12_HEAP_FLAG_NONE, &d, state, nullptr, __uuidof(ID3D12Resource), reinterpret_cast<void**>(&r));
    return r;
}

int main(int argc, char** argv) {
    // DarnerDlssInputTest library <darner_native.dll>: whether that version still asks for the driver's part as this one answers.
    if (argc > 2 && !strcmp(argv[1], "library")) {
        auto darner = reinterpret_cast<BYTE*>(LoadLibraryExA(argv[2], nullptr, DONT_RESOLVE_DLL_REFERENCES));
        Check(darner != nullptr, "Darner's library is mapped"); if (!darner) return failed;
        auto nt = reinterpret_cast<IMAGE_NT_HEADERS*>(darner + reinterpret_cast<IMAGE_DOS_HEADER*>(darner)->e_lfanew);
        auto has = [&](const char* text) { size_t n = strlen(text); for (BYTE *p = darner + nt->OptionalHeader.SizeOfHeaders, *end = darner + nt->OptionalHeader.SizeOfImage - n; p < end; ++p) if (*p == BYTE(*text) && !memcmp(p, text, n)) return true; return false; };
        Check(has("SOFTWARE\\NVIDIA Corporation\\Global\\NGXCore") && has("_nvngx.dll"), "it asks for the driver's part in the registry");
        Check(Install(darner), "its import table has the question");
        return failed;
    }
    bool with = argc < 2 || strcmp(argv[1], "without");
    IDXGIFactory6* factory = nullptr;
    CreateDXGIFactory1(__uuidof(IDXGIFactory6), reinterpret_cast<void**>(&factory));
    IDXGIAdapter1* adapter = nullptr;
    factory->EnumAdapterByGpuPreference(0, DXGI_GPU_PREFERENCE_HIGH_PERFORMANCE, __uuidof(IDXGIAdapter1), reinterpret_cast<void**>(&adapter));
    Check(SUCCEEDED(D3D12CreateDevice(adapter, D3D_FEATURE_LEVEL_12_0, __uuidof(ID3D12Device), reinterpret_cast<void**>(&device))), "a device");

    DXGI_ADAPTER_DESC1 said{}; adapter->GetDesc1(&said); printf("     the card says it is: %ls (%04x:%04x)\n", said.Description, said.VendorId, said.DeviceId);
    const wchar_t* key = L"SOFTWARE\\NVIDIA Corporation\\Global\\NGXCore";
    wchar_t text[1024]{}; DWORD bytes = sizeof text;
    auto ask = [&](const wchar_t* k, const wchar_t* v) { bytes = sizeof text; text[0] = 0; return RegGetValueW(HKEY_LOCAL_MACHINE, k, v, RRF_RT_REG_SZ, nullptr, text, &bytes); };
    Check(ask(key, L"FullPath") != 0, "no NVIDIA entry before");
    if (argc > 1 && !strcmp(argv[1], "spoof")) { printf("     %ls\n", ask(key, L"FullPath") == 0 ? L"spoofing alone: Darner finds the driver's part" : L"spoofing alone: Darner does NOT find the driver's part"); fflush(stdout); TerminateProcess(GetCurrentProcess(), 0); }
    Check(Install(reinterpret_cast<BYTE*>(GetModuleHandleW(nullptr))), "installed in the import table");
    Check(ask(L"SYSTEM\\CurrentControlSet\\Services\\nvlddmkm\\NGXCore", L"NGXPath") != 0, "the driver's own keys are left alone");
    Check(ask(L"SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion", L"ProductName") == 0 && text[0], "other values are read as before");
    if (!with) { Check(ask(key, L"FullPath") != 0, "without OptiScaler: still not found"); return failed; }
    DWORD tiny = 4; wchar_t two[2];
    Check(RegGetValueW(HKEY_LOCAL_MACHINE, key, L"FullPath", RRF_RT_REG_SZ, nullptr, two, &tiny) != 0, "too little room: not answered");
    Check(ask(key, L"FullPath") == 0, "answered");
    wcscat_s(text, L"\\_nvngx.dll");
    Check(GetFileAttributesW(text) == INVALID_FILE_ATTRIBUTES, "the file itself is not there");
    HMODULE ngx = LoadLibraryExW(text, nullptr, LOAD_WITH_ALTERED_SEARCH_PATH);
    Check(ngx != nullptr, "OptiScaler answers for it");
    if (!ngx) return 1;
#define FN(name, ...) auto name = reinterpret_cast<unsigned (*)(__VA_ARGS__)>(GetProcAddress(ngx, "NVSDK_NGX_D3D12_" #name))
    FN(Init_ProjectID, const char*, int, const char*, const wchar_t*, void*, unsigned, const Info*);
    FN(GetCapabilityParameters, void**); FN(AllocateParameters, void**); FN(DestroyParameters, void*);
    FN(CreateFeature, void*, int, void*, void**); FN(EvaluateFeature, void*, const void*, const void*, const void*); FN(ReleaseFeature, void*);
    Check(Init_ProjectID && GetCapabilityParameters && AllocateParameters && DestroyParameters && CreateFeature && EvaluateFeature && ReleaseFeature, "all seven functions");
    static Info info{}; wchar_t temp[MAX_PATH]; GetTempPathW(MAX_PATH, temp);
    Check(Well(Init_ProjectID("6e0c1f52-5b0a-4c1e-9d63-2f1a7c9b4d10", 0, "1.0", temp, device, 0x15, &info)), "it begins");
    Map can{}; Check(Well(GetCapabilityParameters(&can.p)) && can.p, "it says what it can do");
    unsigned u = 0; int i = 0; can.u32("hustler.try", 0x12345678);
    Check(can.get(12, "hustler.try", &u) && u == 0x12345678, "its parameters are laid out as Darner expects");
    Check(can.get(11, "SuperSampling.Available", &i) && i == 1, "DLSS is available");
    i = 0; can.get(11, "FrameGeneration.Available", &i); printf("     DLSS frame generation available: %d\n", i);
    i = 0; can.get(11, "SuperSamplingDenoising.Available", &i); printf("     Ray Reconstruction available: %d\n", i);
    DestroyParameters(can.p);

    ID3D12CommandQueue* queue; D3D12_COMMAND_QUEUE_DESC qd{}; device->CreateCommandQueue(&qd, __uuidof(ID3D12CommandQueue), reinterpret_cast<void**>(&queue));
    ID3D12CommandAllocator* alloc; device->CreateCommandAllocator(D3D12_COMMAND_LIST_TYPE_DIRECT, __uuidof(ID3D12CommandAllocator), reinterpret_cast<void**>(&alloc));
    ID3D12GraphicsCommandList* list; device->CreateCommandList(0, D3D12_COMMAND_LIST_TYPE_DIRECT, alloc, nullptr, __uuidof(ID3D12GraphicsCommandList), reinterpret_cast<void**>(&list));
    ID3D12Fence* fence; device->CreateFence(0, D3D12_FENCE_FLAG_NONE, __uuidof(ID3D12Fence), reinterpret_cast<void**>(&fence)); UINT64 turn = 0;
    auto run = [&] { list->Close(); ID3D12CommandList* l[] = {list}; queue->ExecuteCommandLists(1, l); queue->Signal(fence, ++turn); fence->SetEventOnCompletion(turn, nullptr); alloc->Reset(); list->Reset(alloc, nullptr); };
    const unsigned rw = 2000, rh = 832, ow = 3440, oh = 1440;
    auto SRV = D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE; auto UAV = D3D12_RESOURCE_STATE_UNORDERED_ACCESS;
    auto color = Texture(rw, rh, DXGI_FORMAT_R16G16B16A16_FLOAT, UAV); auto depth = Texture(rw, rh, DXGI_FORMAT_R32_FLOAT, UAV);
    auto motion = Texture(rw, rh, DXGI_FORMAT_R16G16_FLOAT, UAV); auto out = Texture(ow, oh, DXGI_FORMAT_R16G16B16A16_FLOAT, UAV);
    ID3D12DescriptorHeap *shown, *kept; D3D12_DESCRIPTOR_HEAP_DESC hd{D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV, 4, D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE};
    device->CreateDescriptorHeap(&hd, __uuidof(ID3D12DescriptorHeap), reinterpret_cast<void**>(&shown)); hd.Flags = D3D12_DESCRIPTOR_HEAP_FLAG_NONE;
    device->CreateDescriptorHeap(&hd, __uuidof(ID3D12DescriptorHeap), reinterpret_cast<void**>(&kept));
    unsigned step = device->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV);
    ID3D12Resource* all[] = {color, depth, motion, out}; const float fill[4][4] = {{.5f, .25f, .125f, 1}, {.5f}, {}, {}};
    list->SetDescriptorHeaps(1, &shown);
    for (unsigned n = 0; n < 4; ++n) {
        auto c = kept->GetCPUDescriptorHandleForHeapStart(), s = shown->GetCPUDescriptorHandleForHeapStart(); auto g = shown->GetGPUDescriptorHandleForHeapStart();
        c.ptr += n * step; s.ptr += n * step; g.ptr += n * step;
        device->CreateUnorderedAccessView(all[n], nullptr, nullptr, c); device->CreateUnorderedAccessView(all[n], nullptr, nullptr, s);
        list->ClearUnorderedAccessViewFloat(g, c, all[n], fill[n], 0, nullptr);
    }
    auto become = [&](ID3D12Resource* r, D3D12_RESOURCE_STATES a, D3D12_RESOURCE_STATES b) { D3D12_RESOURCE_BARRIER x{}; x.Transition = {r, 0, a, b}; list->ResourceBarrier(1, &x); };
    for (int n = 0; n < 3; ++n) become(all[n], UAV, SRV);
    run();
    Map m{}; AllocateParameters(&m.p);
    for (auto [n, v] : std::vector<std::pair<const char*, unsigned>>{{"CreationNodeMask", 1}, {"VisibilityNodeMask", 1}, {"Width", rw}, {"Height", rh}, {"OutWidth", ow}, {"OutHeight", oh}}) m.u32(n, v);
    m.i32("PerfQualityValue", 1); m.i32("DLSS.Feature.Create.Flags", 1 | 2 | 8 | 64); m.i32("DLSS.Enable.Output.Subrects", 0); m.i32("FreeMemOnReleaseFeature", 1);
    void* feature = nullptr;
    Check(Well(CreateFeature(list, 1, m.p, &feature)) && feature, "the upscaler is made");
    run();
    bool drawn = true;
    for (int f = 0; f < 8; ++f) {
        m.res("Color", color); m.res("Output", out); m.res("Depth", depth); m.res("MotionVectors", motion); m.res("ExposureTexture", nullptr);
        m.f32("Jitter.Offset.X", 0); m.f32("Jitter.Offset.Y", 0); m.f32("MV.Scale.X", 1); m.f32("MV.Scale.Y", 1); m.f32("Sharpness", 0);
        m.f32("DLSS.Pre.Exposure", 1); m.f32("DLSS.Exposure.Scale", 1); m.f32("FrameTimeDeltaInMsec", 16.6f); m.i32("Reset", f == 0);
        m.u32("DLSS.Render.Subrect.Dimensions.Width", rw); m.u32("DLSS.Render.Subrect.Dimensions.Height", rh);
        drawn &= Well(EvaluateFeature(list, feature, m.p, nullptr));
        run();
    }
    Check(drawn, "eight pictures are upscaled");
    D3D12_HEAP_PROPERTIES rb{D3D12_HEAP_TYPE_READBACK}; UINT pitch = (ow * 8 + 255) & ~255u;
    D3D12_RESOURCE_DESC bd{D3D12_RESOURCE_DIMENSION_BUFFER, 0, UINT64(pitch) * oh, 1, 1, 1, DXGI_FORMAT_UNKNOWN, {1, 0}, D3D12_TEXTURE_LAYOUT_ROW_MAJOR};
    ID3D12Resource* back; device->CreateCommittedResource(&rb, D3D12_HEAP_FLAG_NONE, &bd, D3D12_RESOURCE_STATE_COPY_DEST, nullptr, __uuidof(ID3D12Resource), reinterpret_cast<void**>(&back));
    become(out, UAV, D3D12_RESOURCE_STATE_COPY_SOURCE);
    D3D12_TEXTURE_COPY_LOCATION to{back, D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT}, from{out, D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX};
    to.PlacedFootprint = {0, {DXGI_FORMAT_R16G16B16A16_FLOAT, ow, oh, 1, pitch}};
    list->CopyTextureRegion(&to, 0, 0, 0, &from, nullptr); run();
    BYTE* seen; back->Map(0, nullptr, reinterpret_cast<void**>(&seen));
    auto pixel = reinterpret_cast<unsigned short*>(seen + pitch * (oh / 2) + (ow / 2) * 8);
    printf("     middle pixel: %04x %04x %04x (put in: 3800 3400 3000)\n", pixel[0], pixel[1], pixel[2]);
    Check(abs(pixel[0] - 0x3800) < 0x80 && abs(pixel[1] - 0x3400) < 0x80 && abs(pixel[2] - 0x3000) < 0x80, "the picture that comes out is the one that went in");
    Check(device->GetDeviceRemovedReason() == S_OK, "the card is still well");

    // Frame generation: a bar that moves 120 pixels a frame, three pictures made between two (4x), as render/dlssg.rs asks for them.
    if (argc > 1 && !strcmp(argv[1], "frames")) {
        const unsigned made = 3, move = 120; void* fg = nullptr;
        Map g{}; AllocateParameters(&g.p);
        unsigned most = 0; g.get(12, "DLSSG.MultiFrameCountMax", &most);
        { Map c{}; GetCapabilityParameters(&c.p); c.get(12, "DLSSG.MultiFrameCountMax", &most); i = 0; c.get(11, "FrameGeneration.Available", &i); DestroyParameters(c.p); }
        printf("     pictures to a frame at the most: %u\n", most); Check(i == 1, "frame generation is available"); Check(most >= made, "4x is allowed");
        for (auto [n, v] : std::vector<std::pair<const char*, unsigned>>{{"CreationNodeMask", 1}, {"VisibilityNodeMask", 1}, {"Width", ow}, {"Height", oh}, {"DLSSG.BackbufferFormat", 28}, {"DLSSG.InternalWidth", rw}, {"DLSSG.InternalHeight", rh}, {"DLSSG.DynamicResolution", 0}}) g.u32(n, v);
        Check(Well(CreateFeature(list, 11, g.p, &fg)) && fg, "frame generation is made"); run();
        auto back8 = Texture(ow, oh, DXGI_FORMAT_R8G8B8A8_UNORM, UAV); ID3D12Resource* into[made]; for (auto& t : into) t = Texture(ow, oh, DXGI_FORMAT_R8G8B8A8_UNORM, UAV);
        become(motion, SRV, UAV); become(depth, SRV, UAV);
        const float grey[4] = {.2f, .2f, .2f, 1}, white[4] = {1, 1, 1, 1}, still[4] = {}, far_[4] = {.002f}, close_[4] = {.05f}, moved[4] = {-float(move) / ow, 0, 0, 0};
        auto view = [&](ID3D12Resource* r, unsigned n) { auto c = kept->GetCPUDescriptorHandleForHeapStart(), s = shown->GetCPUDescriptorHandleForHeapStart(); c.ptr += n * step; s.ptr += n * step; device->CreateUnorderedAccessView(r, nullptr, nullptr, c); device->CreateUnorderedAccessView(r, nullptr, nullptr, s); };
        view(motion, 2); view(back8, 0);
        auto clear = [&](ID3D12Resource* r, unsigned n, const float* v, const D3D12_RECT* rect) { auto c = kept->GetCPUDescriptorHandleForHeapStart(); auto s = shown->GetGPUDescriptorHandleForHeapStart(); c.ptr += n * step; s.ptr += n * step; list->ClearUnorderedAccessViewFloat(s, c, r, v, rect ? 1 : 0, rect); };
        const float same[4][4] = {{1,0,0,0},{0,1,0,0},{0,0,1,0},{0,0,0,1}}, lens[4][4] = {{1,0,0,0},{0,2.39f,0,0},{0,0,0,-1},{0,0,.1f,0}}, un[4][4] = {{1,0,0,0},{0,.4184f,0,0},{0,0,0,10},{0,0,-1,0}};
        bool well = true; const int last = 5;
        for (int f = 0; f <= last; ++f) {
            LONG at = 600 + f * move; list->SetDescriptorHeaps(1, &shown);
            D3D12_RECT bar{at, 0, at + 200, LONG(oh)}, barDrawn{LONG(at * rw / ow), 0, LONG((at + 200) * rw / ow), LONG(rh)};
            clear(back8, 0, grey, nullptr); clear(back8, 0, white, &bar); clear(motion, 2, still, nullptr); clear(motion, 2, moved, &barDrawn); clear(depth, 1, far_, nullptr); clear(depth, 1, close_, &barDrawn);
            become(back8, UAV, SRV); become(motion, UAV, SRV); become(depth, UAV, SRV);
            g.res("DLSSG.Backbuffer", back8); g.res("DLSSG.MVecs", motion); g.res("DLSSG.Depth", depth);
            for (auto n : {"DLSSG.HUDLess", "DLSSG.UI", "DLSSG.UIAlpha", "DLSSG.OutputReal", "DLSSG.OutputDisableInterpolation", "DLSSG.BidirectionalDistortionField"}) g.res(n, nullptr);
            g.set<const void*>(0, "DLSSG.CameraViewToClip", lens); g.set<const void*>(0, "DLSSG.ClipToCameraView", un);
            for (auto n : {"DLSSG.ClipToLensClip", "DLSSG.ClipToPrevClip", "DLSSG.PrevClipToClip"}) g.set<const void*>(0, n, same);
            for (auto [n, v] : std::vector<std::pair<const char*, float>>{{"DLSSG.JitterOffsetX", 0.f}, {"DLSSG.JitterOffsetY", 0.f}, {"DLSSG.MvecScaleX", float(rw)}, {"DLSSG.MvecScaleY", float(rh)}, {"DLSSG.CameraPinholeOffsetX", 0.f}, {"DLSSG.CameraPinholeOffsetY", 0.f}, {"DLSSG.CameraPosX", 0.f}, {"DLSSG.CameraPosY", 0.f}, {"DLSSG.CameraPosZ", 0.f}, {"DLSSG.CameraUpX", 0.f}, {"DLSSG.CameraUpY", 1.f}, {"DLSSG.CameraUpZ", 0.f}, {"DLSSG.CameraRightX", 1.f}, {"DLSSG.CameraRightY", 0.f}, {"DLSSG.CameraRightZ", 0.f}, {"DLSSG.CameraFwdX", 0.f}, {"DLSSG.CameraFwdY", 0.f}, {"DLSSG.CameraFwdZ", 1.f}, {"DLSSG.CameraNear", .1f}, {"DLSSG.CameraFar", 10000.f}, {"DLSSG.CameraFOV", .8f}, {"DLSSG.CameraAspectRatio", float(ow) / oh}}) g.f32(n, v);
            for (auto [n, v] : std::vector<std::pair<const char*, unsigned>>{{"DLSSG.MultiFrameCount", made}, {"DLSSG.ColorBuffersHDR", 0}, {"DLSSG.DepthInverted", 1}, {"DLSSG.CameraMotionIncluded", 1}, {"DLSSG.NotRenderingGameFrames", 0}, {"DLSSG.OrthoProjection", 0}, {"DLSSG.MvecDilated", 0}, {"DLSSG.MvecJittered", 0}, {"DLSSG.MenuDetectionEnabled", 0}, {"DLSSG.BackbufferSubrectBaseX", 0}, {"DLSSG.BackbufferSubrectBaseY", 0}, {"DLSSG.BackbufferSubrectWidth", ow}, {"DLSSG.BackbufferSubrectHeight", oh}, {"DLSSG.MVecsSubrectBaseX", 0}, {"DLSSG.MVecsSubrectBaseY", 0}, {"DLSSG.MVecsSubrectWidth", rw}, {"DLSSG.MVecsSubrectHeight", rh}, {"DLSSG.DepthSubrectBaseX", 0}, {"DLSSG.DepthSubrectBaseY", 0}, {"DLSSG.DepthSubrectWidth", rw}, {"DLSSG.DepthSubrectHeight", rh}}) g.u32(n, v);
            for (unsigned n = 0; n < made; ++n) { g.res("DLSSG.OutputInterpolated", into[n]); g.u32("DLSSG.MultiFrameIndex", n + 1); g.u32("DLSSG.Reset", f == 0 && n == 0); well &= Well(EvaluateFeature(list, fg, g.p, nullptr)); }
            become(back8, SRV, UAV); become(motion, SRV, UAV); become(depth, SRV, UAV);
            HRESULT closed = list->Close(); if (FAILED(closed)) { Check(false, "the list closes"); break; }
            ID3D12CommandList* l[] = {list}; queue->ExecuteCommandLists(1, l); queue->Signal(fence, ++turn); fence->SetEventOnCompletion(turn, nullptr); alloc->Reset(); list->Reset(alloc, nullptr);
        }
        Check(well, "every picture is taken");
        bool right = true;
        for (unsigned n = 0; n < made; ++n) {
            become(into[n], UAV, D3D12_RESOURCE_STATE_COPY_SOURCE); D3D12_TEXTURE_COPY_LOCATION src{into[n], D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX}; D3D12_TEXTURE_COPY_LOCATION dst{back, D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT}; dst.PlacedFootprint = {0, {DXGI_FORMAT_R8G8B8A8_UNORM, ow, oh, 1, (ow * 4 + 255) & ~255u}};
            list->CopyTextureRegion(&dst, 0, 0, 0, &src, nullptr); run();
            const BYTE* row = seen + ((ow * 4 + 255) & ~255u) * (oh / 2); double sum = 0, weight = 0, front = 0; for (unsigned x = 0; x < ow; ++x) if (row[x * 4] > 150) { sum += x; ++weight; front = x; }
            double middle = weight ? sum / weight : -1, wanted = 600 + (last - 1) * int(move) + 99.5 + move * (n + 1) / 4.0;
            printf("     picture %u: bar in the middle of %.0f, %.0f wide, front at %.0f (wanted %.0f, 200 wide, front at %.0f), background %u\n", n + 1, middle, weight, front, wanted, wanted + 99.5, row[40]); right &= fabs(front - wanted - 99.5) < 4;
        }
        Check(right, "the bar's front is where it should be in all three");
        Check(device->GetDeviceRemovedReason() == S_OK, "the card is still well after it");
    }
    printf("%d failed\n", failed); fflush(stdout);
    TerminateProcess(GetCurrentProcess(), failed);
}
