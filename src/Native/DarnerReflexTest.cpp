// Test for DarnerReflex.cpp, run beside a copy of OptiScaler (never in the game's folder).
//   DarnerReflexTest <darner_native.dll>   the two changes, on a copy in memory (nothing of Darner runs)
//   DarnerReflexTest pace                  Reflex called as render/reflex.rs does, with real work on the card in as many submissions as
//                                          the game makes: the output OptiScaler.ini names must leave the card well. LatencyFleX 2
//                                          (8) removes the device on an RX 9070 XT; LatencyFleX 1 (2) passes.
#define NOMINMAX
#define DARNER_REFLEX_TEST
#include "DarnerReflex.cpp"
#include <d3d12.h>
#include <d3dcompiler.h>
#include <dxgi1_6.h>
#include <algorithm>
#include <thread>
#include <vector>
#pragma comment(lib, "d3d12")
#pragma comment(lib, "d3dcompiler")
#pragma comment(lib, "dxgi")

static int failed;
static void Check(bool ok, const char* what) { printf("%s %s\n", ok ? "ok  " : "FAIL", what); fflush(stdout); if (!ok) ++failed; }
static double Now() { LARGE_INTEGER t, f; QueryPerformanceCounter(&t); QueryPerformanceFrequency(&f); return t.QuadPart * 1000.0 / f.QuadPart; }
static const char* volatile where = "start"; static volatile int at = 0;
// Waits with an event of its own; false if the card did not come that far in two seconds.
static bool Reached(ID3D12Fence* fence, UINT64 value) {
    if (fence->GetCompletedValue() >= value) return true;
    HANDLE e = CreateEventW(nullptr, FALSE, FALSE, nullptr); HRESULT said = fence->SetEventOnCompletion(value, e);
    bool well = SUCCEEDED(said) && WaitForSingleObject(e, 2000) == WAIT_OBJECT_0; CloseHandle(e); return well;
}
static void Busy(double ms) { double end = Now() + ms; while (Now() < end) YieldProcessor(); }

#pragma pack(push, 8)
struct SleepMode { unsigned version; BYTE low, boost; unsigned least; BYTE markers, queue, rest[30]; };
struct Marker { unsigned version; UINT64 frame; unsigned kind; UINT64 rest[8]; };
#pragma pack(pop)
// NV_LATENCY_RESULT_PARAMS_V1, times in microseconds.
struct Report { UINT64 frame, input, simBegin, simEnd, submitBegin, submitEnd, presentBegin, presentEnd, driverBegin, driverEnd, queueBegin, queueEnd, gpuBegin, gpuEnd; unsigned active, each; BYTE rest[120]; };
struct Reports { unsigned version; Report of[64]; BYTE rest[32]; };
static_assert(sizeof(Report) == 240 && sizeof(Reports) == 15400);
static_assert(sizeof(SleepMode) == 44 && sizeof(Marker) == 88);

static int Changes(const char* path) {
    auto darner = reinterpret_cast<BYTE*>(LoadLibraryExA(path, nullptr, DONT_RESOLVE_DLL_REFERENCES));
    Check(darner != nullptr, "Darner's library is mapped");
    if (!darner) return failed;
    Code code = Of(darner); size_t length = 0;
    BYTE *vendor = VendorJump(code), *generates = Generates(code), *writer = generates ? Writer(code, generates, length) : nullptr;
    Check(vendor && generates && writer, "all three places are there once");
    if (!vendor || !generates || !writer) return failed;
    printf("     vendor %llx, mark %llx, written at %llx\n", UINT64(vendor - darner), UINT64(generates - darner), UINT64(writer - darner));
    Check(*generates == 0, "the mark says no from the start");
    std::vector<BYTE> before(code.begin, code.end);
    // One place that is not as expected: nothing at all is changed.
    DWORD old; VirtualProtect(vendor, 1, PAGE_EXECUTE_READWRITE, &old); *vendor = 0x90;
    bool left = !strncmp(Apply(darner), "Nothing", 7); *vendor = 0x0F;
    Check(left && !*generates && !memcmp(before.data(), code.begin, before.size()), "an unknown version is left as it is");
    printf("     %s", Apply(darner));
    size_t changed = 0, outside = 0;
    for (size_t i = 0; i < before.size(); ++i) if (before[i] != code.begin[i]) { BYTE* p = code.begin + i; ++changed; outside += !((p >= vendor && p < vendor + 6) || (p >= writer && p < writer + length)); }
    Check(changed && !outside, "nothing but the two instructions is changed");
    Check(vendor[0] == 0x66 && vendor[1] == 0x0F && vendor[2] == 0x1F, "the card is asked, the answer is not minded");
    Check(*generates == 1 && !Writer(code, generates, length), "Darner's own wait is always on");
    Check(!strncmp(Apply(darner), "Nothing", 7), "a second time changes nothing");
    return failed;
}

struct Result { double fps, latency, slept, longest; };

int main(int argc, char** argv) {
    if (argc > 1 && strcmp(argv[1], "pace")) return Changes(argv[1]);
    IDXGIFactory6* factory = nullptr; CreateDXGIFactory1(IID_PPV_ARGS(&factory));
    IDXGIAdapter1* adapter = nullptr; factory->EnumAdapterByGpuPreference(0, DXGI_GPU_PREFERENCE_HIGH_PERFORMANCE, IID_PPV_ARGS(&adapter));
    ID3D12Device* device = nullptr;
    Check(SUCCEEDED(D3D12CreateDevice(adapter, D3D_FEATURE_LEVEL_12_0, IID_PPV_ARGS(&device))), "a device");
    DXGI_ADAPTER_DESC1 said{}; adapter->GetDesc1(&said); printf("     %ls (%04x)\n", said.Description, said.VendorId);
    // As Driver::load does.
    HMODULE nvapi = LoadLibraryExW(L"nvapi64.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32);
    Check(nvapi != nullptr, "OptiScaler answers for nvapi64.dll"); if (!nvapi) return failed;
    auto query = reinterpret_cast<void* (*)(unsigned)>(GetProcAddress(nvapi, "nvapi_QueryInterface"));
    auto begin = query ? reinterpret_cast<int (*)()>(query(0x0150e828)) : nullptr;
    Check(begin && begin() == 0, "it begins"); if (!begin) return failed;
    auto set = reinterpret_cast<int (*)(void*, SleepMode*)>(query(0xac1ca9e0));
    auto sleep = reinterpret_cast<int (*)(void*)>(query(0x852cd1d2));
    auto mark = reinterpret_cast<int (*)(void*, Marker*)>(query(0xd9984c05));
    auto tell = reinterpret_cast<int (*)(void*, Reports*)>(query(0x1a587f9c));
    Check(set && sleep && mark, "the three functions Darner uses are there"); if (!set || !sleep || !mark) return failed;
    // What the overlay asks for the card's load (driver_profile::busy): it must get along with whatever is there.
    void* cards[64]{}; unsigned count = 0;
    if (auto all = reinterpret_cast<int (*)(void**, unsigned*)>(query(0xe5ac921f))) printf("     cards: answer %d, %u; their load: %s\n", all(cards, &count), count, query(0x60ded2ed) ? "there" : "not there");

    // The renderer's queue and the one generated pictures are shown from.
    ID3D12CommandQueue *queue, *front; D3D12_COMMAND_QUEUE_DESC qd{};
    device->CreateCommandQueue(&qd, IID_PPV_ARGS(&queue)); device->CreateCommandQueue(&qd, IID_PPV_ARGS(&front));
    // Real shader work, one piece after the other: the next one waits for what the one before wrote.
    const char code[] = "RWByteAddressBuffer b : register(u0); [numthreads(64,1,1)] void main(uint3 i : SV_DispatchThreadID) { float x = i.x; for (int n = 0; n < 400; ++n) x = sin(x) + 1.1f; b.Store(i.x * 4, b.Load(i.x * 4) + asuint(x)); }";
    ID3DBlob *shader = nullptr, *root = nullptr, *why = nullptr;
    Check(SUCCEEDED(D3DCompile(code, sizeof code - 1, nullptr, nullptr, nullptr, "main", "cs_5_0", 0, 0, &shader, &why)), "the work is compiled");
    D3D12_ROOT_PARAMETER slot{}; slot.ParameterType = D3D12_ROOT_PARAMETER_TYPE_UAV; D3D12_ROOT_SIGNATURE_DESC sd{1, &slot}; ID3D12RootSignature* signature; ID3D12PipelineState* pipeline;
    D3D12SerializeRootSignature(&sd, D3D_ROOT_SIGNATURE_VERSION_1, &root, &why); device->CreateRootSignature(0, root->GetBufferPointer(), root->GetBufferSize(), IID_PPV_ARGS(&signature));
    D3D12_COMPUTE_PIPELINE_STATE_DESC cd{signature, {shader->GetBufferPointer(), shader->GetBufferSize()}}; device->CreateComputePipelineState(&cd, IID_PPV_ARGS(&pipeline));
    D3D12_HEAP_PROPERTIES heap{D3D12_HEAP_TYPE_DEFAULT};
    D3D12_RESOURCE_DESC rd{D3D12_RESOURCE_DIMENSION_BUFFER, 0, 16 << 20, 1, 1, 1, DXGI_FORMAT_UNKNOWN, {1, 0}, D3D12_TEXTURE_LAYOUT_ROW_MAJOR, D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS};
    auto work = [&](int pieces) {
        ID3D12Resource* own; device->CreateCommittedResource(&heap, D3D12_HEAP_FLAG_NONE, &rd, D3D12_RESOURCE_STATE_COMMON, nullptr, IID_PPV_ARGS(&own));
        ID3D12CommandAllocator* alloc; ID3D12GraphicsCommandList* list;
        device->CreateCommandAllocator(D3D12_COMMAND_LIST_TYPE_DIRECT, IID_PPV_ARGS(&alloc)); device->CreateCommandList(0, D3D12_COMMAND_LIST_TYPE_DIRECT, alloc, nullptr, IID_PPV_ARGS(&list));
        list->SetComputeRootSignature(signature); list->SetPipelineState(pipeline); list->SetComputeRootUnorderedAccessView(0, own->GetGPUVirtualAddress());
        for (int n = 0; n < pieces; ++n) { list->Dispatch(60000, 1, 1); D3D12_RESOURCE_BARRIER r{}; r.Type = D3D12_RESOURCE_BARRIER_TYPE_UAV; r.UAV.pResource = nullptr; list->ResourceBarrier(1, &r); }
        list->Close(); return list;
    };
    ID3D12Fence* fence; device->CreateFence(0, D3D12_FENCE_FLAG_NONE, IID_PPV_ARGS(&fence)); UINT64 turn = 0;
    auto timed = [&](ID3D12GraphicsCommandList* l, int times) { double t = Now(); for (int n = 0; n < times; ++n) { ID3D12CommandList* c[] = {l}; queue->ExecuteCommandLists(1, c); } queue->Signal(fence, ++turn); Check(Reached(fence, turn), "the card is through"); return (Now() - t) / times; };
    auto probe = work(20); timed(probe, 5); double each = timed(probe, 10) / 20;
    // A frame of some 15 ms in 28 lists, as the game's come over time.
    const int parts = 28; auto part = work(std::max(1, int(15.0 / each / parts))), little = work(1);
    double gpu = timed(part, 2 * parts) * parts; printf("     a frame takes the card %.1f ms\n", gpu);

    UINT64 id = 0;
    std::thread([&] { Sleep(40000); printf("FAIL took too long, in frame %d: %s; the card: %08lx\n", at, where, device->GetDeviceRemovedReason()); fflush(stdout); TerminateProcess(GetCurrentProcess(), 99); }).detach();
    auto run = [&](bool on, int frames) {
        SleepMode mode{44u | 1u << 16}; mode.low = on; mode.markers = 1;
        Check(set(device, &mode) == 0, on ? "low latency on" : "low latency off");
        auto say = [&](UINT64 frame, unsigned kind) { Marker m{88u | 1u << 16}; m.frame = frame; m.kind = kind; return mark(device, &m); };
        ID3D12Fence* ends; device->CreateFence(0, D3D12_FENCE_FLAG_NONE, IID_PPV_ARGS(&ends));
        std::vector<double> began(frames), done(frames), slept(frames); int refused = 0;
        std::thread watch([&] { for (int n = 0; n < frames; ++n) { while (!Reached(ends, n + 1) && device->GetDeviceRemovedReason() == S_OK) {} done[n] = Now(); } });
        for (int n = 0; n < frames; ++n) {
            // Three frames on their way at the most, as in the game.
            at = n; where = "frames before"; if (n >= 3 && !Reached(ends, n - 2)) { Check(false, "a frame is through in two seconds"); break; }
            where = "sleep"; double t = Now(); refused += sleep(device) != 0; slept[n] = Now() - t;
            where = "frame"; UINT64 frame = ++id; began[n] = Now();
            refused += say(frame, 0) != 0; Busy(3); refused += say(frame, 1) != 0;
            refused += say(frame, 2) != 0;
            for (int l = 0; l < parts; ++l) { Busy(4. / parts); ID3D12CommandList* c[] = {part}; queue->ExecuteCommandLists(1, c); }
            queue->Signal(ends, n + 1);
            refused += say(frame, 3) != 0; refused += say(frame, 4) != 0;
            for (int l = 0; l < 3; ++l) { ID3D12CommandList* c[] = {little}; front->Wait(ends, n + 1); front->ExecuteCommandLists(1, c); }
            refused += say(frame, 5) != 0;
        }
        watch.join();
        if (HRESULT gone = device->GetDeviceRemovedReason()) { printf("FAIL the card was lost (%08lx) with this output\n", gone); fflush(stdout); TerminateProcess(GetCurrentProcess(), 98); }
        static Reports seen; seen = {}; seen.version = unsigned(sizeof seen) | 1u << 16; int timed = 0;
        if (tell && tell(device, &seen) == 0) for (auto& f : seen.of) timed += f.frame && f.gpuEnd > f.gpuBegin && f.gpuBegin;
        auto& f = seen.of[63]; printf("     of the last 64 frames the card was timed in %d; the last: submitted %.1f, on the card %.1f to %.1f ms after its tick\n", timed, (f.submitBegin - double(f.simBegin)) / 1000, (f.gpuBegin - double(f.simBegin)) / 1000, (f.gpuEnd - double(f.simBegin)) / 1000);
        Check(refused == 0, "no call is refused");
        Result r{}; int from = frames / 3; // (It needs a while to know the card.)
        for (int n = from; n < frames; ++n) { r.latency += done[n] - began[n]; r.slept += slept[n]; r.longest = std::max(r.longest, slept[n]); }
        r.latency /= frames - from; r.slept /= frames - from; r.fps = (frames - from - 1) * 1000.0 / (done[frames - 1] - done[from]);
        printf("     %-3s: %.1f frames a second, %.1f ms from a tick until the card is through, waits %.1f ms (the longest %.1f)\n", on ? "on" : "off", r.fps, r.latency, r.slept, r.longest); fflush(stdout);
        return r;
    };
    Result off = run(false, 200), on = run(true, 300), again = run(false, 200);
    Check(off.slept < 1 && again.slept < 1, "off: nothing waits");
    Check(on.slept > 1 && on.longest < 100, "on: ticks wait, and never for long");
    Check(on.latency < off.latency, "on: less delay");
    Check(on.fps > off.fps * .9, "on: at least nine tenths of the frames");
    Check(device->GetDeviceRemovedReason() == S_OK, "the card is still well");
    printf("%d failed\n", failed); fflush(stdout);
    TerminateProcess(GetCurrentProcess(), failed);
}
