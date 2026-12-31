// OptiScaler custom DLSSG provider for larp-more-better. It forwards every call to the DLSS Enabler that ships with
// OptiScaler and fills in what larp-more-better's direct NGX path does differently from Streamline:
//   DLSSG.IsRecording  - without it DLSS Enabler closes the caller's command list, whose own Close then fails (E_FAIL).
//   DLSSG.EnableInterp - without it DLSS Enabler succeeds but writes nothing, so the generated pictures stay black.
//   DLSSG.MvecScale    - larp-more-better before 0.9 normalizes it by the vector size, DLSS Enabler expects pixels. Uncorrected,
//                        motion is ignored and moving objects are doubled. 0.9 sends pixels; scaled again, moving objects show
//                        the scenery through them.
//   DLSSG.Reset        - larp-more-better sets it on the first generated picture only. The others of the same frame would then be
//                        blended with the picture before the camera cut, so it is repeated for the whole group.
// It also corrects the depth and vectors, so a fast car is not repeated on the road beneath it (DarnerGuides.h).
// Installed as OptiScaler\custom\LmbDlssEnabler\dlssg\nvngx_dlssg.dll.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <string.h>
#include <wchar.h>

typedef unsigned int Result;
static const Result Fail = 0xBAD00000;
static bool Succeeded(Result r) { return (r & 0xFFF00000) != 0xBAD00000; }

// NVSDK_NGX_Parameter's table, declared in the SDK's order.
struct Parameters
{
    virtual void Set(const char*, unsigned long long) = 0;
    virtual void Set(const char*, float) = 0;
    virtual void Set(const char*, double) = 0;
    virtual void Set(const char*, unsigned int) = 0;
    virtual void Set(const char*, int) = 0;
    virtual void Set(const char*, struct ID3D11Resource*) = 0;
    virtual void Set(const char*, struct ID3D12Resource*) = 0;
    virtual void Set(const char*, void*) = 0;
    virtual Result Get(const char*, unsigned long long*) const = 0;
    virtual Result Get(const char*, float*) const = 0;
    virtual Result Get(const char*, double*) const = 0;
    virtual Result Get(const char*, unsigned int*) const = 0;
    virtual Result Get(const char*, int*) const = 0;
    virtual Result Get(const char*, struct ID3D11Resource**) const = 0;
    virtual Result Get(const char*, struct ID3D12Resource**) const = 0;
    virtual Result Get(const char*, void**) const = 0;
    virtual void Reset() = 0;
};

#ifndef GUIDES_LOG
#define GUIDES_LOG L"OptiScaler-Tools-LMB-FG.log"
#endif
#include "DarnerGuides.h"

static HMODULE self;
static INIT_ONCE once = INIT_ONCE_STATIC_INIT;
static HMODULE enabler;

static BOOL CALLBACK LoadEnabler(PINIT_ONCE, PVOID, PVOID*)
{
    wchar_t path[32768];
    DWORD length = GetModuleFileNameW(self, path, ARRAYSIZE(path));
    if (length == 0 || length >= ARRAYSIZE(path)) return TRUE;
    // ...\OptiScaler\custom\LmbDlssEnabler\dlssg\nvngx_dlssg.dll -> ...\OptiScaler
    for (int i = 0; i < 4; i++)
    {
        wchar_t* slash = wcsrchr(path, L'\\');
        if (slash == nullptr) return TRUE;
        *slash = 0;
    }
    if (wcscat_s(path, L"\\dlss-enabler-headless.dll") == 0) enabler = LoadLibraryW(path);
    return TRUE;
}

template <typename F> static F Forward(const char* name)
{
    InitOnceExecuteOnce(&once, LoadEnabler, nullptr, nullptr);
    return enabler != nullptr ? (F) GetProcAddress(enabler, name) : nullptr;
}

#define FORWARD(name, parameters, arguments)                                                                           \
    extern "C" __declspec(dllexport) Result NVSDK_NGX_D3D12_##name parameters                                          \
    {                                                                                                                  \
        static auto real = Forward<Result(*) parameters>("DLSSG_NVSDK_NGX_D3D12_" #name);                              \
        return real != nullptr ? real arguments : Fail;                                                                \
    }

FORWARD(Init, (unsigned long long app, const wchar_t* path, void* device, const void* info, int version), (app, path, device, info, version))
FORWARD(Init_Ext, (unsigned long long app, const wchar_t* path, void* device, int version, const void* info), (app, path, device, version, info))
FORWARD(Shutdown, (), ())
FORWARD(Shutdown1, (void* device), (device))
FORWARD(GetScratchBufferSize, (int feature, const Parameters* parameters, size_t* size), (feature, parameters, size))
FORWARD(CreateFeature, (void* list, int feature, Parameters* parameters, void** handle), (list, feature, parameters, handle))
extern "C" __declspec(dllexport) Result NVSDK_NGX_D3D12_ReleaseFeature(void* handle)
{
    static auto real = Forward<Result (*)(void*)>("DLSSG_NVSDK_NGX_D3D12_ReleaseFeature");
    Guides::Free();
    return real != nullptr ? real(handle) : Fail;
}
FORWARD(GetFeatureRequirements, (void* adapter, const void* discovery, void* supported), (adapter, discovery, supported))

extern "C" __declspec(dllexport) Result NVSDK_NGX_D3D12_PopulateParameters_Impl(Parameters* parameters)
{
    static auto real = Forward<Result (*)(Parameters*)>("DLSSG_NVSDK_NGX_D3D12_PopulateParameters_Impl");
    Result result = real != nullptr ? real(parameters) : Fail;
    // DLSS Enabler reports 99 to custom providers. Five generated frames (6x) is what OptiScaler offers for it.
    int most = 0;
    if (Succeeded(result) && parameters != nullptr && Succeeded(parameters->Get("DLSSG.MultiFrameCountMax", &most)) && most > 5)
        parameters->Set("DLSSG.MultiFrameCountMax", 5);
    return result;
}

// A normalized scale is a few pixels at most over the size (1/2000); one in pixels is about 1, or the size itself.
static bool Normalized(float scale, unsigned int size)
{
    const float pixels = scale < 0 ? -scale : scale;
    return pixels * (float) size <= 16.0f;
}

static void SetIfMissing(Parameters* parameters, const char* name)
{
    int value = 0;
    if (parameters != nullptr && !Succeeded(parameters->Get(name, &value))) parameters->Set(name, 1);
}

extern "C" __declspec(dllexport) Result NVSDK_NGX_D3D12_EvaluateFeature(void* list, const void* handle, Parameters* parameters, void* callback)
{
    static auto real = Forward<Result (*)(void*, const void*, Parameters*, void*)>("DLSSG_NVSDK_NGX_D3D12_EvaluateFeature");
    if (real == nullptr) return Fail;
    SetIfMissing(parameters, "DLSSG.IsRecording");
    SetIfMissing(parameters, "DLSSG.EnableInterp");
    // larp-more-better evaluates under one lock, a frame's pictures one after the other.
    static const void* resetHandle;
    static bool resetGroup;
    int index = 1, reset = 0;
    if (parameters != nullptr)
    {
        parameters->Get("DLSSG.MultiFrameIndex", &index);
        parameters->Get("DLSSG.Reset", &reset);
    }
    if (index <= 1 || handle != resetHandle) resetGroup = reset != 0;
    resetHandle = handle;
    const bool repeated = parameters != nullptr && resetGroup && reset == 0;
    if (repeated) parameters->Set("DLSSG.Reset", 1);
    float x = 0, y = 0;
    unsigned int width = 0, height = 0;
#ifdef MVEC_SCALE_IN_PIXELS
    const bool wanted = false;
#else
    const bool wanted = true;
#endif
    const bool scaled = wanted && parameters != nullptr && Succeeded(parameters->Get("DLSSG.MvecScaleX", &x)) &&
                        Succeeded(parameters->Get("DLSSG.MvecScaleY", &y)) &&
                        Succeeded(parameters->Get("DLSSG.MVecsSubrectWidth", &width)) &&
                        Succeeded(parameters->Get("DLSSG.MVecsSubrectHeight", &height)) && width != 0 && height != 0 &&
                        Normalized(x, width) && Normalized(y, height);
    if (scaled)
    {
        parameters->Set("DLSSG.MvecScaleX", x * (float) width);
        parameters->Set("DLSSG.MvecScaleY", y * (float) height);
    }
    Guides::Swap guides(self, list, parameters, index, resetGroup);
    Result result = real(list, handle, parameters, callback);
    if (scaled)
    {
        parameters->Set("DLSSG.MvecScaleX", x);
        parameters->Set("DLSSG.MvecScaleY", y);
    }
    if (repeated) parameters->Set("DLSSG.Reset", 0);
    return result;
}

BOOL WINAPI DllMain(HINSTANCE instance, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH) { self = instance; DisableThreadLibraryCalls(instance); }
    return TRUE;
}
