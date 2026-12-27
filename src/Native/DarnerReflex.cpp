// DarnerReflex.dll: makes Darner's Reflex work on a card that is not NVIDIA's. Goes into a Darner "mods" folder.
//
// Darner (render/reflex.rs) knows two ways to hold a tick back until the card can take its frame: the driver's
// sleep, and a reckoning of its own (render/lead.rs) that it uses while it generates pictures. The second needs nothing of
// NVIDIA's, but both are kept behind a question for an NVIDIA card. Here that question is not minded, and Darner always waits by
// its own reckoning. OptiScaler answers for nvapi64.dll ([fakenvapi] UseFakenvapi), which Darner still loads and sends markers to.
// Its LatencyFleX 2 must not be the output: at the 28 submissions a frame this game makes, it hung an RX 9070 XT.
//
// Every other question for the card still gets the real answer, so Darner keeps its protections for AMD cards. Darner is
// updated often, so no address of a build is kept here: the question is known by the text it leads to, and the mark for generated
// pictures by the code that asks for it. Checked with v2026.12.25.01 and v2026.12.26.01. What is not found exactly so is left alone.
#include <windows.h>
#include <stdio.h>
#include <string.h>

namespace {
void Log(const char* text) {
    wchar_t path[MAX_PATH];
    DWORD n = GetEnvironmentVariableW(L"LOCALAPPDATA", path, MAX_PATH - 64);
    if (!n || n >= MAX_PATH - 64) return;
    wcscat_s(path, L"\\darner\\logs\\darner-reflex.log");
    HANDLE file = CreateFileW(path, GENERIC_WRITE, FILE_SHARE_READ, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (file == INVALID_HANDLE_VALUE) return;
    DWORD written;
    WriteFile(file, text, static_cast<DWORD>(strlen(text)), &written, nullptr);
    CloseHandle(file);
}

struct Code { BYTE *base, *begin, *end; const IMAGE_SECTION_HEADER* sections; int count; DWORD size; };

Code Of(BYTE* base) {
    auto nt = reinterpret_cast<const IMAGE_NT_HEADERS*>(base + reinterpret_cast<const IMAGE_DOS_HEADER*>(base)->e_lfanew);
    auto text = IMAGE_FIRST_SECTION(nt);
    // No instruction looked for here is as near to the end as this.
    return {base, base + text->VirtualAddress, base + text->VirtualAddress + text->Misc.VirtualSize - 128, text, nt->FileHeader.NumberOfSections, nt->OptionalHeader.SizeOfImage};
}

// What the four bytes at `at` point to, for an instruction that ends at `next`; null if that is outside.
BYTE* Target(const Code& code, const BYTE* at, const BYTE* next) {
    int by;
    memcpy(&by, at, sizeof by);
    long long to = next - code.base + static_cast<long long>(by);
    return to > 0 && to < static_cast<long long>(code.size) - 64 ? code.base + to : nullptr;
}

// cmp r32, 10DEh; jne, where the jump leads to the text "the card is not NVIDIA's". The jump, or null if there is none or more than one.
BYTE* VendorJump(const Code& code) {
    const char why[] = "the card is not NVIDIA's";
    BYTE* found = nullptr;
    for (BYTE* p = code.begin; p < code.end; ++p) {
        if (p[0] != 0x81 || (p[1] & 0xF8) != 0xF8 || memcmp(p + 2, "\xDE\x10\x00\x00\x0F\x85", 6)) continue;
        BYTE* to = Target(code, p + 8, p + 12);
        if (!to || to < code.begin || to >= code.end) continue;
        bool says = false;
        for (int i = 0; i < 64 && !says; ++i) {
            BYTE* text = Target(code, to + i, to + i + 4);
            says = text && !memcmp(text, why, sizeof why - 1);
        }
        if (!says) continue;
        if (found) return nullptr;
        found = p + 6;
    }
    return found;
}

// movzx eax, [GENERATES]; movzx r32, r8; or r8, 4; test al, al: "mode | OURS" if pictures are generated. All of them have to ask one place.
BYTE* Generates(const Code& code) {
    BYTE* found = nullptr;
    for (BYTE* p = code.begin; p < code.end; ++p) {
        if (p[0] != 0x0F || p[1] != 0xB6 || p[2] != 0x05 || p[7] != 0x40 || p[8] != 0x0F || p[9] != 0xB6 || p[11] != 0x40 || p[12] != 0x80
            || (p[13] & 0xF8) != 0xC8 || p[14] != 0x04 || p[15] != 0x84 || p[16] != 0xC0) continue;
        BYTE* place = Target(code, p + 3, p + 7);
        if (!place || (found && found != place)) return nullptr;
        found = place;
    }
    if (!found) return nullptr;
    for (int i = 0; i < code.count; ++i) {
        DWORD at = static_cast<DWORD>(found - code.base) - code.sections[i].VirtualAddress;
        if (found - code.base >= code.sections[i].VirtualAddress && at < code.sections[i].Misc.VirtualSize)
            return code.sections[i].Characteristics & IMAGE_SCN_MEM_WRITE ? found : nullptr;
    }
    return nullptr;
}

// mov [place], r8: the one instruction that sets it, and its length; null if there is none, more than one, or one of another kind.
BYTE* Writer(const Code& code, const BYTE* place, size_t& length) {
    BYTE* found = nullptr;
    for (BYTE* p = code.begin + 1; p < code.end; ++p) {
        if (p[0] == 0xC6 && p[1] == 0x05 && Target(code, p + 2, p + 7) == place) return nullptr;
        if (p[0] != 0x88 || (p[1] & 0xC7) != 0x05 || Target(code, p + 2, p + 6) != place) continue;
        if (found) return nullptr;
        bool prefix = (p[-1] & 0xF0) == 0x40;
        found = p - prefix;
        length = 6 + prefix;
    }
    return found;
}

bool Write(BYTE* at, const void* value, size_t length) {
    DWORD old;
    if (!VirtualProtect(at, length, PAGE_EXECUTE_READWRITE, &old)) return false;
    memcpy(at, value, length);
    VirtualProtect(at, length, old, &old);
    FlushInstructionCache(GetCurrentProcess(), at, length);
    return true;
}

// NVIDIA's driver has its own Reflex, which Darner uses best as it is.
bool HasNvidiaDriver() {
    wchar_t path[MAX_PATH];
    UINT n = GetSystemDirectoryW(path, MAX_PATH - 16);
    if (!n || n >= MAX_PATH - 16) return false;
    wcscat_s(path, L"\\nvapi64.dll");
    return GetFileAttributesW(path) != INVALID_FILE_ATTRIBUTES;
}

const char* Apply(BYTE* darner) {
    const BYTE nothing6[] = {0x66, 0x0F, 0x1F, 0x44, 0x00, 0x00}, nothing7[] = {0x0F, 0x1F, 0x80, 0x00, 0x00, 0x00, 0x00};
    Code code = Of(darner);
    size_t length = 0;
    BYTE *vendor = VendorJump(code), *generates = Generates(code), *writer = generates ? Writer(code, generates, length) : nullptr;
    if (!vendor || !writer || *generates) return "Nothing was changed: this version of Darner is not supported.\r\n";
    // The wait first: with it alone Reflex stays off, as before.
    if (!Write(writer, length == 7 ? nothing7 : nothing6, length)) return "FAILED while writing.\r\n";
    *generates = 1;
    if (!Write(vendor, nothing6, sizeof nothing6)) return "FAILED while writing.\r\n";
    return "Applied: Darner's Reflex is available and waits by its own reckoning.\r\n";
}
}

#ifndef DARNER_REFLEX_TEST
BOOL WINAPI DllMain(HINSTANCE self, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(self);
        auto darner = reinterpret_cast<BYTE*>(GetModuleHandleW(L"darner_native.dll"));
        if (darner) Log(HasNvidiaDriver() ? "Nothing to do: NVIDIA's driver is here.\r\n" : Apply(darner));
    }
    return TRUE;
}
#endif
