// LmbStreamlineGate.asi: lets larp-more-better load Streamline on a card that is not NVIDIA's, so that OptiScaler can answer DLSS
// Ray Reconstruction. Goes into OptiScaler\plugins: larp-more-better loads its own "mods" folder only after it has asked.
//
// larp-more-better 0.9 loads sl.interposer.dll only when some hardware adapter in CreateDXGIFactory1's list is NVIDIA's, as on a laptop
// with two cards. This library adds one adapter to the end of that list, for larp_runtime.dll only. The real card keeps its name, place
// and vendor: spoofing it would make larp-more-better translate the shaders for NVIDIA and corrupt the picture. Lists by GPU
// preference (IDXGIFactory6) and CreateDXGIFactory2, which choose the card to render on, are not touched.
#include <windows.h>
#include <dxgi1_6.h>
#include <new>
#include <string.h>

namespace {
const UINT Nvidia = 0x10DE;
using CreateFactoryFn = HRESULT(WINAPI*)(REFIID, void**);
CreateFactoryFn g_create;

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

// The real factory with one adapter more. Any other interface asked of it is the real one's.
class Factory final : public IDXGIFactory1 {
    LONG references = 1;
    IDXGIFactory1* real;
    UINT count;
public:
    Factory(IDXGIFactory1* factory, UINT adapters) : real(factory), count(adapters) {}
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id, void** out) override {
        if (!out) return E_POINTER;
        if (id != __uuidof(IDXGIFactory1) && id != __uuidof(IDXGIFactory)) return real->QueryInterface(id, out);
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
    if (FAILED(said) || !out || !*out || id != __uuidof(IDXGIFactory1)) return said;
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
    if (auto more = new (std::nothrow) Factory(real, count)) *out = static_cast<IDXGIFactory1*>(more);
    return said;
}

// Replaces the function in this one module's import table.
bool Install(BYTE* base) {
    auto dos = reinterpret_cast<IMAGE_DOS_HEADER*>(base);
    auto nt = reinterpret_cast<IMAGE_NT_HEADERS*>(base + dos->e_lfanew);
    const auto& directory = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT];
    if (!directory.VirtualAddress) return false;
    for (auto library = reinterpret_cast<IMAGE_IMPORT_DESCRIPTOR*>(base + directory.VirtualAddress); library->Name; ++library) {
        if (!library->OriginalFirstThunk || _stricmp(reinterpret_cast<const char*>(base + library->Name), "dxgi.dll")) continue;
        auto name = reinterpret_cast<IMAGE_THUNK_DATA*>(base + library->OriginalFirstThunk);
        auto entry = reinterpret_cast<IMAGE_THUNK_DATA*>(base + library->FirstThunk);
        for (; name->u1.AddressOfData; ++name, ++entry) {
            if (IMAGE_SNAP_BY_ORDINAL(name->u1.Ordinal)) continue;
            if (strcmp(reinterpret_cast<IMAGE_IMPORT_BY_NAME*>(base + name->u1.AddressOfData)->Name, "CreateDXGIFactory1")) continue;
            DWORD old;
            if (!VirtualProtect(&entry->u1.Function, sizeof entry->u1.Function, PAGE_READWRITE, &old)) return false;
            g_create = reinterpret_cast<CreateFactoryFn>(entry->u1.Function);
            entry->u1.Function = reinterpret_cast<ULONGLONG>(&CreateFactoryHook);
            VirtualProtect(&entry->u1.Function, sizeof entry->u1.Function, old, &old);
            return true;
        }
    }
    return false;
}
}

#ifndef LMB_STREAMLINE_GATE_TEST
BOOL WINAPI DllMain(HINSTANCE self, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(self);
        auto runtime = reinterpret_cast<BYTE*>(GetModuleHandleW(L"larp_runtime.dll"));
        // The launcher, in the same folder, loads OptiScaler too: it must not replace the game's record.
        if (runtime) Log(self, Install(runtime) ? "Applied: larp-more-better may load Streamline on this card.\r\n"
           : "Nothing was changed: this version of larp-more-better is not supported.\r\n");
    }
    return TRUE;
}
#endif
