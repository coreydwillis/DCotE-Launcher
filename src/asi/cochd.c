/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room Windows ASI hook host for Dark Corners of the Earth.
 * Compiled with MSVC /GS and bounded string formatting. */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <winsock2.h>
#include <ws2tcpip.h>
#include <d3d9.h>
#include <xinput.h>
#include <stdarg.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static char ini_path[MAX_PATH];
static char log_path[MAX_PATH];
static int log_enabled;
static HMODULE self_module;

static void init_paths(HMODULE mod)
{
    char dir[MAX_PATH];
    DWORD n = GetModuleFileNameA(mod, dir, (DWORD)sizeof(dir));
    if (n == 0 || n >= sizeof(dir))
        return;
    char *slash = strrchr(dir, '\\');
    if (!slash)
        return;
    *slash = '\0';
    snprintf(ini_path, sizeof(ini_path), "%s\\CoCHD.ini", dir);
    snprintf(log_path, sizeof(log_path), "%s\\CoCHD.log", dir);
    log_enabled = GetPrivateProfileIntA("Debug", "Log", 0, ini_path) != 0;
}

static void logm(const char *fmt, ...)
{
    if (!log_enabled || !log_path[0])
        return;
    char buf[1024];
    va_list ap;
    va_start(ap, fmt);
    int len = vsnprintf(buf, sizeof(buf), fmt, ap);
    va_end(ap);
    if (len < 0)
        return;
    FILE *f = fopen(log_path, "ab");
    if (!f)
        return;
    fprintf(f, "%s\r\n", buf);
    fclose(f);
}

static void *install_detour(DWORD addr, const BYTE *expected, SIZE_T len, void *hook)
{
    if (!addr || !hook || len < 5)
        return NULL;
    BYTE *target = (BYTE *)(uintptr_t)addr;
    if (expected && memcmp(target, expected, len) != 0)
        return NULL;

    BYTE *tramp = (BYTE *)VirtualAlloc(NULL, len + 5, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
    if (!tramp)
        return NULL;
    memcpy(tramp, target, len);
    tramp[len] = 0xE9;
    *(int32_t *)(tramp + len + 1) = (int32_t)((target + len) - (tramp + len + 5));

    DWORD old_prot = 0;
    if (!VirtualProtect(target, len, PAGE_EXECUTE_READWRITE, &old_prot)) {
        VirtualFree(tramp, 0, MEM_RELEASE);
        return NULL;
    }
    target[0] = 0xE9;
    *(int32_t *)(target + 1) = (int32_t)((BYTE *)hook - (target + 5));
    if (len > 5)
        memset(target + 5, 0x90, len - 5);
    VirtualProtect(target, len, old_prot, &old_prot);
    FlushInstructionCache(GetCurrentProcess(), target, len);
    FlushInstructionCache(GetCurrentProcess(), tramp, len + 5);
    return tramp;
}

static void *patch_vtable(void *obj, int slot, void *hook)
{
    if (!obj || slot < 0 || !hook)
        return NULL;
    void **vt = *(void ***)obj;
    if (!vt)
        return NULL;
    DWORD old_prot = 0;
    if (!VirtualProtect(&vt[slot], sizeof(void *), PAGE_READWRITE, &old_prot))
        return NULL;
    void *orig = vt[slot];
    vt[slot] = hook;
    VirtualProtect(&vt[slot], sizeof(void *), old_prot, &old_prot);
    return orig;
}

static void *patch_iat(const char *dll_name, const char *func_name, void *hook)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    if (!base || !dll_name || !func_name || !hook)
        return NULL;
    IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)base;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE)
        return NULL;
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE)
        return NULL;
    IMAGE_DATA_DIRECTORY dir = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT];
    if (!dir.VirtualAddress)
        return NULL;

    IMAGE_IMPORT_DESCRIPTOR *imp = (IMAGE_IMPORT_DESCRIPTOR *)(base + dir.VirtualAddress);
    for (; imp->Name; imp++) {
        const char *name = (const char *)(base + imp->Name);
        if (_stricmp(name, dll_name) != 0)
            continue;
        IMAGE_THUNK_DATA *orig_thunk = (IMAGE_THUNK_DATA *)(base + (imp->OriginalFirstThunk ? imp->OriginalFirstThunk : imp->FirstThunk));
        IMAGE_THUNK_DATA *iat = (IMAGE_THUNK_DATA *)(base + imp->FirstThunk);
        for (; orig_thunk->u1.AddressOfData; orig_thunk++, iat++) {
            if (IMAGE_SNAP_BY_ORDINAL(orig_thunk->u1.Ordinal))
                continue;
            IMAGE_IMPORT_BY_NAME *ibn = (IMAGE_IMPORT_BY_NAME *)(base + orig_thunk->u1.AddressOfData);
            if (strcmp((const char *)ibn->Name, func_name) != 0)
                continue;
            DWORD old_prot = 0;
            if (!VirtualProtect(&iat->u1.Function, sizeof(ULONG_PTR), PAGE_READWRITE, &old_prot))
                return NULL;
            void *orig = (void *)(uintptr_t)iat->u1.Function;
            iat->u1.Function = (ULONG_PTR)hook;
            VirtualProtect(&iat->u1.Function, sizeof(ULONG_PTR), old_prot, &old_prot);
            return orig;
        }
    }
    return NULL;
}

static void write_marker(void)
{
    char path[MAX_PATH];
    DWORD n = GetModuleFileNameA(NULL, path, (DWORD)sizeof(path));
    if (n > 0 && n < sizeof(path)) {
        char *slash = strrchr(path, '\\');
        if (slash) {
            snprintf(slash + 1, sizeof(path) - (size_t)((slash + 1) - path), "scripts\\CoCHD.loaded");
            FILE *f = fopen(path, "wb");
            if (f) {
                fprintf(f, "ok\n");
                fclose(f);
            }
        }
    }
}

#include "game_build.h"
#include "frame_rate.h"
#include "accessibility.h"
#include "body_fade.h"
#include "cheats.h"
#include "loading_screens.h"
#include "script_fixes.h"
#include "multiplayer.h"

static void install_all_hooks(void)
{
    logm("CoCHD clean-room ASI initializing (ini=%s)", ini_path);
    load_accessibility();
    patch_accessibility();
    init_frame_rate();
    init_body_fade();
    init_cheats();
    patch_loading_screens();
    init_script_fixes();
    mp_start();
    logm("CoCHD clean-room ASI initialization complete");
}

__declspec(dllexport) void InitializeASI(void)
{
    if (self_module)
        init_paths(self_module);
    write_marker();
    install_all_hooks();
}

BOOL APIENTRY DllMain(HMODULE hModule, DWORD reason, LPVOID reserved)
{
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH) {
        self_module = hModule;
        DisableThreadLibraryCalls(hModule);
    }
    return TRUE;
}
