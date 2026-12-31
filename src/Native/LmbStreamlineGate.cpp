// LmbStreamlineGate.asi: lets larp-more-better load Streamline on a card that is not NVIDIA's, so that OptiScaler can answer DLSS
// Ray Reconstruction. Goes into OptiScaler\plugins: larp-more-better loads its own "mods" folder only after it has asked.
//
// larp-more-better 0.9 loads sl.interposer.dll only when some hardware adapter in CreateDXGIFactory1's list is NVIDIA's, as on a laptop
// with two cards. This library adds one adapter to the end of that list, for larp_runtime.dll only. The real card keeps its name, place
// and vendor: spoofing it would make larp-more-better translate the shaders for NVIDIA and corrupt the picture. Lists by GPU
// preference (IDXGIFactory6) and CreateDXGIFactory2, which choose the card to render on, are not touched, with one exception:
//
// The settings, too, block DLSS, Ray Reconstruction and Reflex on another card. Forcing them through [overrides] in lmb.toml works but locks
// their rows in the menu. larp-more-better asks which card there is once for this, before anything else, and larp-launcher.exe for its own
// menu; only those questions are answered with an RTX 50. What is asked of that answer beyond its description comes from the real card.
//
// larp.exe reads lmb.toml only when it is told where the file is, and only larp-more-better's own launcher tells it. Opened by another
// launcher or by itself, it runs without Streamline's folder and DLSS falls back to XeSS. This library then names the lmb.toml beside it.
#include <windows.h>
#include <dxgi1_6.h>
#include <new>
#include <stdio.h>
#include <string.h>

namespace {
const UINT Nvidia = 0x10DE;
using CreateFactoryFn = HRESULT(WINAPI*)(REFIID, void**);
CreateFactoryFn g_create;
bool g_launcher;
volatile LONG g_asked;

// Beside this library, so that a run that changed nothing can be told from one where it was not loaded.
void Log(HMODULE self, const char* text) {
    wchar_t path[MAX_PATH];
    DWORD n = GetModuleFileNameW(self, path, MAX_PATH);
    if (!n || n >= MAX_PATH) return;
    wchar_t* dot = wcsrchr(path, L'.');
    if (!dot || wcscpy_s(dot, MAX_PATH - (dot - path), L".log")) return;
    HANDLE file = CreateFileW(path, GENERIC_WRITE, FILE_SHARE_READ, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (file == INVALID_HANDLE_VALUE) return;
    DWORD written;
    WriteFile(file, text, static_cast<DWORD>(strlen(text)), &written, nullptr);
    CloseHandle(file);
}

// The added adapter: a description and nothing else. It has no outputs and no device can be made on it.
class Adapter final : public IDXGIAdapter1 {
    LONG references = 1;
    IDXGIFactory1* parent;
    template <class T> static void Describe(T* d) {
        ZeroMemory(d, sizeof *d);
        wcscpy_s(d->Description, L"NVIDIA (OptiScaler)");
        d->VendorId = Nvidia;
    }
public:
    explicit Adapter(IDXGIFactory1* factory) : parent(factory) { parent->AddRef(); }
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id, void** out) override {
        if (!out) return E_POINTER;
        *out = nullptr;
        if (id != __uuidof(IUnknown) && id != __uuidof(IDXGIObject) && id != __uuidof(IDXGIAdapter) && id != __uuidof(IDXGIAdapter1)) return E_NOINTERFACE;
        *out = static_cast<IDXGIAdapter1*>(this);
        AddRef();
        return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return InterlockedIncrement(&references); }
    ULONG STDMETHODCALLTYPE Release() override {
        ULONG left = InterlockedDecrement(&references);
        if (!left) { parent->Release(); delete this; }
        return left;
    }
    HRESULT STDMETHODCALLTYPE SetPrivateData(REFGUID, UINT, const void*) override { return DXGI_ERROR_UNSUPPORTED; }
    HRESULT STDMETHODCALLTYPE SetPrivateDataInterface(REFGUID, const IUnknown*) override { return DXGI_ERROR_UNSUPPORTED; }
    HRESULT STDMETHODCALLTYPE GetPrivateData(REFGUID, UINT*, void*) override { return DXGI_ERROR_NOT_FOUND; }
    HRESULT STDMETHODCALLTYPE GetParent(REFIID id, void** out) override { return parent->QueryInterface(id, out); }
    HRESULT STDMETHODCALLTYPE EnumOutputs(UINT, IDXGIOutput** out) override { if (out) *out = nullptr; return DXGI_ERROR_NOT_FOUND; }
    HRESULT STDMETHODCALLTYPE GetDesc(DXGI_ADAPTER_DESC* d) override { if (!d) return E_INVALIDARG; Describe(d); return S_OK; }
    HRESULT STDMETHODCALLTYPE CheckInterfaceSupport(REFGUID, LARGE_INTEGER*) override { return DXGI_ERROR_UNSUPPORTED; }
    HRESULT STDMETHODCALLTYPE GetDesc1(DXGI_ADAPTER_DESC1* d) override { if (!d) return E_INVALIDARG; Describe(d); return S_OK; }
};

// The real card described as an RTX 50. Its memory, outputs and every other interface are its own, so a device made on it is the real one.
class Described final : public IDXGIAdapter1 {
    LONG references = 1;
    IDXGIAdapter1* real;
public:
    explicit Described(IDXGIAdapter1* adapter) : real(adapter) {}
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id, void** out) override {
        if (!out) return E_POINTER;
        if (id != __uuidof(IDXGIAdapter1)) return real->QueryInterface(id, out);
        *out = static_cast<IDXGIAdapter1*>(this);
        AddRef();
        return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return InterlockedIncrement(&references); }
    ULONG STDMETHODCALLTYPE Release() override {
        ULONG left = InterlockedDecrement(&references);
        if (!left) { real->Release(); delete this; }
        return left;
    }
    HRESULT STDMETHODCALLTYPE SetPrivateData(REFGUID a, UINT b, const void* c) override { return real->SetPrivateData(a, b, c); }
    HRESULT STDMETHODCALLTYPE SetPrivateDataInterface(REFGUID a, const IUnknown* b) override { return real->SetPrivateDataInterface(a, b); }
    HRESULT STDMETHODCALLTYPE GetPrivateData(REFGUID a, UINT* b, void* c) override { return real->GetPrivateData(a, b, c); }
    HRESULT STDMETHODCALLTYPE GetParent(REFIID a, void** b) override { return real->GetParent(a, b); }
    HRESULT STDMETHODCALLTYPE EnumOutputs(UINT i, IDXGIOutput** out) override { return real->EnumOutputs(i, out); }
    HRESULT STDMETHODCALLTYPE GetDesc(DXGI_ADAPTER_DESC* d) override { return real->GetDesc(d); }
    // An AMD driver's number read as NVIDIA's would be reported as outdated.
    HRESULT STDMETHODCALLTYPE CheckInterfaceSupport(REFGUID, LARGE_INTEGER*) override { return DXGI_ERROR_UNSUPPORTED; }
    HRESULT STDMETHODCALLTYPE GetDesc1(DXGI_ADAPTER_DESC1* d) override {
        HRESULT said = real->GetDesc1(d);
        if (FAILED(said)) return said;
        d->VendorId = Nvidia;
        wchar_t name[ARRAYSIZE(d->Description)];
        wcsncpy_s(name, d->Description, _TRUNCATE);
        // Both programs read the generation from the name.
        _snwprintf_s(d->Description, _TRUNCATE, L"%.80s (as RTX 50, OptiScaler)", name);
        return said;
    }
};

// The real factory whose list by GPU preference describes the card as above.
class ByPreference final : public IDXGIFactory6 {
    LONG references = 1;
    IDXGIFactory6* real;
public:
    explicit ByPreference(IDXGIFactory6* factory) : real(factory) {}
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id, void** out) override {
        if (!out) return E_POINTER;
        if (id != __uuidof(IDXGIFactory6)) return real->QueryInterface(id, out);
        *out = static_cast<IDXGIFactory6*>(this);
        AddRef();
        return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return InterlockedIncrement(&references); }
    ULONG STDMETHODCALLTYPE Release() override {
        ULONG left = InterlockedDecrement(&references);
        if (!left) { real->Release(); delete this; }
        return left;
    }
    HRESULT STDMETHODCALLTYPE SetPrivateData(REFGUID a, UINT b, const void* c) override { return real->SetPrivateData(a, b, c); }
    HRESULT STDMETHODCALLTYPE SetPrivateDataInterface(REFGUID a, const IUnknown* b) override { return real->SetPrivateDataInterface(a, b); }
    HRESULT STDMETHODCALLTYPE GetPrivateData(REFGUID a, UINT* b, void* c) override { return real->GetPrivateData(a, b, c); }
    HRESULT STDMETHODCALLTYPE GetParent(REFIID a, void** b) override { return real->GetParent(a, b); }
    HRESULT STDMETHODCALLTYPE EnumAdapters(UINT i, IDXGIAdapter** out) override { return real->EnumAdapters(i, out); }
    HRESULT STDMETHODCALLTYPE MakeWindowAssociation(HWND a, UINT b) override { return real->MakeWindowAssociation(a, b); }
    HRESULT STDMETHODCALLTYPE GetWindowAssociation(HWND* a) override { return real->GetWindowAssociation(a); }
    HRESULT STDMETHODCALLTYPE CreateSwapChain(IUnknown* a, DXGI_SWAP_CHAIN_DESC* b, IDXGISwapChain** c) override { return real->CreateSwapChain(a, b, c); }
    HRESULT STDMETHODCALLTYPE CreateSoftwareAdapter(HMODULE a, IDXGIAdapter** b) override { return real->CreateSoftwareAdapter(a, b); }
    HRESULT STDMETHODCALLTYPE EnumAdapters1(UINT i, IDXGIAdapter1** out) override { return real->EnumAdapters1(i, out); }
    BOOL STDMETHODCALLTYPE IsCurrent() override { return real->IsCurrent(); }
    BOOL STDMETHODCALLTYPE IsWindowedStereoEnabled() override { return real->IsWindowedStereoEnabled(); }
    HRESULT STDMETHODCALLTYPE CreateSwapChainForHwnd(IUnknown* a, HWND b, const DXGI_SWAP_CHAIN_DESC1* c, const DXGI_SWAP_CHAIN_FULLSCREEN_DESC* d, IDXGIOutput* e, IDXGISwapChain1** f) override { return real->CreateSwapChainForHwnd(a, b, c, d, e, f); }
    HRESULT STDMETHODCALLTYPE CreateSwapChainForCoreWindow(IUnknown* a, IUnknown* b, const DXGI_SWAP_CHAIN_DESC1* c, IDXGIOutput* d, IDXGISwapChain1** e) override { return real->CreateSwapChainForCoreWindow(a, b, c, d, e); }
    HRESULT STDMETHODCALLTYPE GetSharedResourceAdapterLuid(HANDLE a, LUID* b) override { return real->GetSharedResourceAdapterLuid(a, b); }
    HRESULT STDMETHODCALLTYPE RegisterStereoStatusWindow(HWND a, UINT b, DWORD* c) override { return real->RegisterStereoStatusWindow(a, b, c); }
    HRESULT STDMETHODCALLTYPE RegisterStereoStatusEvent(HANDLE a, DWORD* b) override { return real->RegisterStereoStatusEvent(a, b); }
    void STDMETHODCALLTYPE UnregisterStereoStatus(DWORD a) override { real->UnregisterStereoStatus(a); }
    HRESULT STDMETHODCALLTYPE RegisterOcclusionStatusWindow(HWND a, UINT b, DWORD* c) override { return real->RegisterOcclusionStatusWindow(a, b, c); }
    HRESULT STDMETHODCALLTYPE RegisterOcclusionStatusEvent(HANDLE a, DWORD* b) override { return real->RegisterOcclusionStatusEvent(a, b); }
    void STDMETHODCALLTYPE UnregisterOcclusionStatus(DWORD a) override { real->UnregisterOcclusionStatus(a); }
    HRESULT STDMETHODCALLTYPE CreateSwapChainForComposition(IUnknown* a, const DXGI_SWAP_CHAIN_DESC1* b, IDXGIOutput* c, IDXGISwapChain1** d) override { return real->CreateSwapChainForComposition(a, b, c, d); }
    UINT STDMETHODCALLTYPE GetCreationFlags() override { return real->GetCreationFlags(); }
    HRESULT STDMETHODCALLTYPE EnumAdapterByLuid(LUID a, REFIID b, void** c) override { return real->EnumAdapterByLuid(a, b, c); }
    HRESULT STDMETHODCALLTYPE EnumWarpAdapter(REFIID a, void** b) override { return real->EnumWarpAdapter(a, b); }
    HRESULT STDMETHODCALLTYPE CheckFeatureSupport(DXGI_FEATURE a, void* b, UINT c) override { return real->CheckFeatureSupport(a, b, c); }
    HRESULT STDMETHODCALLTYPE EnumAdapterByGpuPreference(UINT i, DXGI_GPU_PREFERENCE preference, REFIID id, void** out) override {
        HRESULT said = real->EnumAdapterByGpuPreference(i, preference, id, out);
        if (FAILED(said) || !out || !*out || id != __uuidof(IDXGIAdapter1)) return said;
        auto adapter = static_cast<IDXGIAdapter1*>(*out);
        DXGI_ADAPTER_DESC1 d{};
        if (FAILED(adapter->GetDesc1(&d)) || d.VendorId == Nvidia || (d.Flags & DXGI_ADAPTER_FLAG_SOFTWARE)) return said;
        if (auto described = new (std::nothrow) Described(adapter)) *out = static_cast<IDXGIAdapter1*>(described);
        return said;
    }
};

// The real factory with one adapter more. Any other interface asked of it is the real one's.
class Factory final : public IDXGIFactory1 {
    LONG references = 1;
    IDXGIFactory1* real;
    UINT count;
    bool settings;
public:
    Factory(IDXGIFactory1* factory, UINT adapters, bool first) : real(factory), count(adapters), settings(first) {}
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id, void** out) override {
        if (!out) return E_POINTER;
        if (id != __uuidof(IDXGIFactory1) && id != __uuidof(IDXGIFactory)) {
            HRESULT said = real->QueryInterface(id, out);
            if (settings && SUCCEEDED(said) && id == __uuidof(IDXGIFactory6))
                if (auto described = new (std::nothrow) ByPreference(static_cast<IDXGIFactory6*>(*out))) *out = static_cast<IDXGIFactory6*>(described);
            return said;
        }
        *out = static_cast<IDXGIFactory1*>(this);
        AddRef();
        return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return InterlockedIncrement(&references); }
    ULONG STDMETHODCALLTYPE Release() override {
        ULONG left = InterlockedDecrement(&references);
        if (!left) { real->Release(); delete this; }
        return left;
    }
    HRESULT STDMETHODCALLTYPE SetPrivateData(REFGUID a, UINT b, const void* c) override { return real->SetPrivateData(a, b, c); }
    HRESULT STDMETHODCALLTYPE SetPrivateDataInterface(REFGUID a, const IUnknown* b) override { return real->SetPrivateDataInterface(a, b); }
    HRESULT STDMETHODCALLTYPE GetPrivateData(REFGUID a, UINT* b, void* c) override { return real->GetPrivateData(a, b, c); }
    HRESULT STDMETHODCALLTYPE GetParent(REFIID a, void** b) override { return real->GetParent(a, b); }
    HRESULT STDMETHODCALLTYPE EnumAdapters(UINT i, IDXGIAdapter** out) override { return real->EnumAdapters(i, out); }
    HRESULT STDMETHODCALLTYPE MakeWindowAssociation(HWND a, UINT b) override { return real->MakeWindowAssociation(a, b); }
    HRESULT STDMETHODCALLTYPE GetWindowAssociation(HWND* a) override { return real->GetWindowAssociation(a); }
    HRESULT STDMETHODCALLTYPE CreateSwapChain(IUnknown* a, DXGI_SWAP_CHAIN_DESC* b, IDXGISwapChain** c) override { return real->CreateSwapChain(a, b, c); }
    HRESULT STDMETHODCALLTYPE CreateSoftwareAdapter(HMODULE a, IDXGIAdapter** b) override { return real->CreateSoftwareAdapter(a, b); }
    HRESULT STDMETHODCALLTYPE EnumAdapters1(UINT i, IDXGIAdapter1** out) override {
        if (i != count || !out) return real->EnumAdapters1(i, out);
        *out = new (std::nothrow) Adapter(real);
        return *out ? S_OK : E_OUTOFMEMORY;
    }
    BOOL STDMETHODCALLTYPE IsCurrent() override { return real->IsCurrent(); }
};

HRESULT WINAPI CreateFactoryHook(REFIID id, void** out) {
    HRESULT said = g_create(id, out);
    if (FAILED(said) || !out || !*out) return said;
    if (g_launcher) {
        if (id == __uuidof(IDXGIFactory6))
            if (auto described = new (std::nothrow) ByPreference(static_cast<IDXGIFactory6*>(*out))) *out = static_cast<IDXGIFactory6*>(described);
        return said;
    }
    if (id != __uuidof(IDXGIFactory1)) return said;
    const bool first = InterlockedExchange(&g_asked, 1) == 0;
    auto real = static_cast<IDXGIFactory1*>(*out);
    UINT count = 0;
    IDXGIAdapter1* adapter;
    while (SUCCEEDED(real->EnumAdapters1(count, &adapter))) {
        DXGI_ADAPTER_DESC1 d{};
        bool nvidia = SUCCEEDED(adapter->GetDesc1(&d)) && d.VendorId == Nvidia;
        adapter->Release();
        // There is one already (or OptiScaler spoofs it): nothing to add.
        if (nvidia) return said;
        ++count;
    }
    if (auto more = new (std::nothrow) Factory(real, count, first)) *out = static_cast<IDXGIFactory1*>(more);
    return said;
}

// larp-launcher.exe looks dxgi.dll's functions up at their first use, which is also what loads OptiScaler and this library, and then writes
// what it found over its table. So the look-up is answered instead.
using LookUpFn = FARPROC(WINAPI*)(HMODULE, LPCSTR);
LookUpFn g_lookUp;
FARPROC WINAPI LookUpHook(HMODULE module, LPCSTR name) {
    FARPROC found = g_lookUp(module, name);
    if (!found || IS_INTRESOURCE(name) || strcmp(name, "CreateDXGIFactory1")) return found;
    g_create = reinterpret_cast<CreateFactoryFn>(found);
    return reinterpret_cast<FARPROC>(&CreateFactoryHook);
}

// Replaces one function in this one module's import table and returns what was there.
void* Replace(BYTE* base, const char* from, const char* function, void* with) {
    auto dos = reinterpret_cast<IMAGE_DOS_HEADER*>(base);
    auto nt = reinterpret_cast<IMAGE_NT_HEADERS*>(base + dos->e_lfanew);
    const auto& directory = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT];
    if (!directory.VirtualAddress) return nullptr;
    for (auto library = reinterpret_cast<IMAGE_IMPORT_DESCRIPTOR*>(base + directory.VirtualAddress); library->Name; ++library) {
        if (!library->OriginalFirstThunk || _stricmp(reinterpret_cast<const char*>(base + library->Name), from)) continue;
        auto name = reinterpret_cast<IMAGE_THUNK_DATA*>(base + library->OriginalFirstThunk);
        auto entry = reinterpret_cast<IMAGE_THUNK_DATA*>(base + library->FirstThunk);
        for (; name->u1.AddressOfData; ++name, ++entry) {
            if (IMAGE_SNAP_BY_ORDINAL(name->u1.Ordinal)) continue;
            if (strcmp(reinterpret_cast<IMAGE_IMPORT_BY_NAME*>(base + name->u1.AddressOfData)->Name, function)) continue;
            DWORD old;
            if (!VirtualProtect(&entry->u1.Function, sizeof entry->u1.Function, PAGE_READWRITE, &old)) return nullptr;
            void* was = reinterpret_cast<void*>(entry->u1.Function);
            entry->u1.Function = reinterpret_cast<ULONGLONG>(with);
            VirtualProtect(&entry->u1.Function, sizeof entry->u1.Function, old, &old);
            return was;
        }
    }
    return nullptr;
}

bool Install(BYTE* base) {
    g_create = reinterpret_cast<CreateFactoryFn>(Replace(base, "dxgi.dll", "CreateDXGIFactory1", reinterpret_cast<void*>(&CreateFactoryHook)));
    return g_create != nullptr;
}

bool InstallInLauncher(BYTE* base) {
    g_launcher = true;
    // Until the table is written the real function stands in, should the look-up already be under way.
    g_lookUp = &GetProcAddress;
    return Replace(base, "kernel32.dll", "GetProcAddress", reinterpret_cast<void*>(&LookUpHook)) != nullptr;
}

bool IsLauncher() {
    wchar_t path[MAX_PATH];
    DWORD n = GetModuleFileNameW(nullptr, path, MAX_PATH);
    if (!n || n >= MAX_PATH) return false;
    const wchar_t* name = wcsrchr(path, L'\\');
    return name && !_wcsicmp(name + 1, L"larp-launcher.exe");
}

// Runs before larp.exe's own code, which reads LARP_CONFIG when there is no --config. A file already named is kept.
bool NameSettings() {
    if (GetEnvironmentVariableW(L"LARP_CONFIG", nullptr, 0) || wcsstr(GetCommandLineW(), L"--config")) return false;
    wchar_t path[MAX_PATH];
    DWORD n = GetModuleFileNameW(nullptr, path, MAX_PATH);
    if (!n || n >= MAX_PATH) return false;
    wchar_t* name = wcsrchr(path, L'\\');
    if (!name || wcscpy_s(name + 1, MAX_PATH - (name + 1 - path), L"lmb.toml")) return false;
    DWORD kind = GetFileAttributesW(path);
    if (kind == INVALID_FILE_ATTRIBUTES || (kind & FILE_ATTRIBUTE_DIRECTORY)) return false;
    return SetEnvironmentVariableW(L"LARP_CONFIG", path) != FALSE;
}
}

#ifndef LMB_STREAMLINE_GATE_TEST
BOOL WINAPI DllMain(HINSTANCE self, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(self);
        auto runtime = reinterpret_cast<BYTE*>(GetModuleHandleW(L"larp_runtime.dll"));
        // The launcher, in the same folder, loads OptiScaler too: it must not replace the game's record.
        if (runtime) {
            bool applied = Install(runtime), named = NameSettings();
            char text[256];
            strcpy_s(text, applied ? "Applied: larp-more-better may load Streamline on this card.\r\n"
                : "Nothing was changed: this version of larp-more-better is not supported.\r\n");
            strcat_s(text, named ? "Settings: opened without larp-more-better's launcher; lmb.toml beside larp.exe is used.\r\n"
                : "Settings: given by the launcher, or no lmb.toml beside larp.exe.\r\n");
            Log(self, text);
        }
        else if (IsLauncher()) InstallInLauncher(reinterpret_cast<BYTE*>(GetModuleHandleW(nullptr)));
    }
    return TRUE;
}
#endif
