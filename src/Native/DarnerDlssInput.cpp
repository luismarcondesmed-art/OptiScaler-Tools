// DarnerDlssInput.dll: lets Darner hand its picture to OptiScaler as DLSS on a card without NVIDIA's driver. Goes into a Darner "mods" folder.
//
// Darner calls DLSS through the driver's _nvngx.dll and asks the registry for its folder. Without NVIDIA's driver there is no such
// entry, so Darner gives up before it tries to load the file, which is the call OptiScaler answers. This library answers that one
// question, for darner_native.dll only, with the folder OptiScaler was loaded from. A real entry always goes first, nothing is
// written to the registry, and without OptiScaler the answer stays "not found".
#include <windows.h>
#include <psapi.h>
#include <stdio.h>
#include <string.h>

namespace {
using RegGetValueWFn = LSTATUS(WINAPI*)(HKEY, LPCWSTR, LPCWSTR, DWORD, LPDWORD, PVOID, LPDWORD);
RegGetValueWFn g_original;

void Log(const char* text) {
    wchar_t path[MAX_PATH];
    DWORD n = GetEnvironmentVariableW(L"LOCALAPPDATA", path, MAX_PATH - 64);
    if (!n || n >= MAX_PATH - 64) return;
    wcscat_s(path, L"\\darner\\logs\\darner-dlss-input.log");
    HANDLE file = CreateFileW(path, GENERIC_WRITE, FILE_SHARE_READ, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (file == INVALID_HANDLE_VALUE) return;
    DWORD written;
    WriteFile(file, text, static_cast<DWORD>(strlen(text)), &written, nullptr);
    CloseHandle(file);
}

// The folder of the loaded library that answers DLSS calls beside the program: OptiScaler, whatever its file is called.
bool OptiScalerFolder(wchar_t (&folder)[MAX_PATH]) {
    wchar_t program[MAX_PATH];
    DWORD n = GetModuleFileNameW(nullptr, program, MAX_PATH);
    if (!n || n >= MAX_PATH) return false;
    size_t length = wcsrchr(program, L'\\') - program;
    static HMODULE modules[1024];
    DWORD bytes = 0;
    if (!K32EnumProcessModules(GetCurrentProcess(), modules, sizeof modules, &bytes)) return false;
    for (DWORD i = 0; i < min(bytes, static_cast<DWORD>(sizeof modules)) / sizeof(HMODULE); ++i) {
        if (!GetProcAddress(modules[i], "NVSDK_NGX_D3D12_Init_ProjectID") || !GetProcAddress(modules[i], "NVSDK_NGX_D3D12_EvaluateFeature")) continue;
        n = GetModuleFileNameW(modules[i], folder, MAX_PATH);
        if (!n || n >= MAX_PATH) continue;
        wchar_t* end = wcsrchr(folder, L'\\');
        if (!end) continue;
        *end = 0;
        if (static_cast<size_t>(end - folder) == length && !_wcsnicmp(folder, program, length)) return true;
    }
    return false;
}

LSTATUS WINAPI RegGetValueWHook(HKEY key, LPCWSTR subkey, LPCWSTR value, DWORD flags, LPDWORD type, PVOID data, LPDWORD size) {
    DWORD room = size ? *size : 0;
    LSTATUS said = g_original(key, subkey, value, flags, type, data, size);
    if (said == ERROR_SUCCESS || !subkey || !value || !data || !size) return said;
    // The last of the three places Darner asks, so a driver known only by one of the others still goes first.
    if (key != HKEY_LOCAL_MACHINE || _wcsicmp(subkey, L"SOFTWARE\\NVIDIA Corporation\\Global\\NGXCore") || _wcsicmp(value, L"FullPath")) return said;
    wchar_t folder[MAX_PATH];
    if (!OptiScalerFolder(folder)) {
        Log("Nothing to do: OptiScaler is not loaded from Darner's folder.\r\n");
        return said;
    }
    DWORD bytes = static_cast<DWORD>((wcslen(folder) + 1) * sizeof(wchar_t));
    if (room < bytes) return said;
    memcpy(data, folder, bytes);
    *size = bytes;
    if (type) *type = REG_SZ;
    Log("Applied: Darner was sent to OptiScaler for DLSS.\r\n");
    return ERROR_SUCCESS;
}

// Replaces the function in this one module's import table.
bool Install(BYTE* base) {
    auto dos = reinterpret_cast<IMAGE_DOS_HEADER*>(base);
    auto nt = reinterpret_cast<IMAGE_NT_HEADERS*>(base + dos->e_lfanew);
    const auto& directory = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT];
    if (!directory.VirtualAddress) return false;
    for (auto library = reinterpret_cast<IMAGE_IMPORT_DESCRIPTOR*>(base + directory.VirtualAddress); library->Name; ++library) {
        if (!library->OriginalFirstThunk) continue;
        auto name = reinterpret_cast<IMAGE_THUNK_DATA*>(base + library->OriginalFirstThunk);
        auto entry = reinterpret_cast<IMAGE_THUNK_DATA*>(base + library->FirstThunk);
        for (; name->u1.AddressOfData; ++name, ++entry) {
            if (IMAGE_SNAP_BY_ORDINAL(name->u1.Ordinal)) continue;
            if (strcmp(reinterpret_cast<IMAGE_IMPORT_BY_NAME*>(base + name->u1.AddressOfData)->Name, "RegGetValueW")) continue;
            DWORD old;
            if (!VirtualProtect(&entry->u1.Function, sizeof entry->u1.Function, PAGE_READWRITE, &old)) return false;
            g_original = reinterpret_cast<RegGetValueWFn>(entry->u1.Function);
            entry->u1.Function = reinterpret_cast<ULONGLONG>(&RegGetValueWHook);
            VirtualProtect(&entry->u1.Function, sizeof entry->u1.Function, old, &old);
            return true;
        }
    }
    return false;
}
}

#ifndef DARNER_DLSS_INPUT_TEST
BOOL WINAPI DllMain(HINSTANCE self, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(self);
        auto darner = reinterpret_cast<BYTE*>(GetModuleHandleW(L"darner_native.dll"));
        if (darner && !Install(darner)) Log("Nothing was changed: this version of Darner is not supported.\r\n");
    }
    return TRUE;
}
#endif
