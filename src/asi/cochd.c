/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room Windows ASI hook host for Dark Corners of the Earth.
 * Compiled with MSVC /GS and bounded string formatting. */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <winsock2.h>
#include <ws2tcpip.h>
#include <d3d9.h>
#include <xinput.h>
#include <math.h>
#include <stdarg.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static char ini_path[MAX_PATH];
static char log_path[MAX_PATH];
static char mods_dir[MAX_PATH];
static int log_enabled;
static HMODULE self_module;

static struct {
    int fps;
    int pad;
    int loading_time;
    int lamp_glow;
    int skip_videos;
} cfg = { 60, 1, 0, 1, 3 };

static int pad_index = -1;
typedef DWORD (WINAPI *XInputGetState_t)(DWORD, XINPUT_STATE *);
static XInputGetState_t dyn_xinput_get;

static DWORD sony_pad_poll(XINPUT_STATE *state);

static DWORD pad_get(DWORD idx, XINPUT_STATE *state)
{
    if (!dyn_xinput_get) {
        HMODULE xi = GetModuleHandleA("xinput1_4.dll");
        if (!xi) xi = GetModuleHandleA("xinput1_3.dll");
        if (!xi) xi = LoadLibraryA("xinput1_3.dll");
        if (xi) dyn_xinput_get = (XInputGetState_t)GetProcAddress(xi, "XInputGetState");
    }
    DWORD res = dyn_xinput_get ? dyn_xinput_get(idx, state) : ERROR_DEVICE_NOT_CONNECTED;
    if (res != ERROR_SUCCESS && idx == 0 && cfg.pad)
        return sony_pad_poll(state);
    return res;
}

typedef struct {
    DWORD start;
    DWORD range;
    const char *lead;
    const char *root;
} ModXmlEntry;

static const ModXmlEntry mod_xmls[1] = { { 0, 0, "", "" } };

static DWORD xml_length(const BYTE *data, DWORD range, const char *lead)
{
    (void)lead;
    if (!data || range == 0)
        return 0;
    for (DWORD i = 0; i < range; i++) {
        if (data[i] == 0)
            return i;
    }
    return range;
}

static BOOL xml_root_is(const char *data, DWORD size, const char *root)
{
    if (!data || !root || !root[0] || size == 0)
        return FALSE;
    size_t rlen = strlen(root);
    for (DWORD i = 0; i + rlen + 1 < size; i++) {
        if (data[i] == '<' && data[i + 1] != '?' && data[i + 1] != '!') {
            return _strnicmp(data + i + 1, root, rlen) == 0;
        }
    }
    return FALSE;
}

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

    char root[MAX_PATH];
    snprintf(root, sizeof(root), "%s", dir);
    char *s2 = strrchr(root, '\\');
    if (s2) *s2 = '\0';
    char *s3 = strrchr(root, '\\');
    if (s3) *s3 = '\0';
    snprintf(mods_dir, sizeof(mods_dir), "%s\\mods", root);

    log_enabled = GetPrivateProfileIntA("Debug", "Log", 0, ini_path) != 0;
    cfg.fps = GetPrivateProfileIntA("Display", "FPSLimit", 60, ini_path);
    cfg.pad = GetPrivateProfileIntA("Pad", "Enabled", 1, ini_path);
    cfg.loading_time = GetPrivateProfileIntA("Game", "LoadingScreenTime", 0, ini_path);
    cfg.lamp_glow = GetPrivateProfileIntA("Enhancements", "LampGlow", 1, ini_path) != 0;
    cfg.skip_videos = GetPrivateProfileIntA("Game", "SkipVideos", 3, ini_path);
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

static BOOL write_code(DWORD addr, const void *bytes, SIZE_T len)
{
    if (!addr || !bytes || len == 0)
        return FALSE;
    BYTE *target = (BYTE *)(uintptr_t)addr;
    DWORD old_prot = 0;
    if (!VirtualProtect(target, len, PAGE_EXECUTE_READWRITE, &old_prot))
        return FALSE;
    memcpy(target, bytes, len);
    VirtualProtect(target, len, old_prot, &old_prot);
    FlushInstructionCache(GetCurrentProcess(), target, len);
    return TRUE;
}

static BOOL put_call(BYTE *site, void *hook, SIZE_T nops)
{
    if (!site || !hook)
        return FALSE;
    SIZE_T total = 5 + nops;
    BYTE patch[32];
    if (total > sizeof(patch))
        return FALSE;
    patch[0] = 0xE8;
    *(int32_t *)(patch + 1) = (int32_t)((BYTE *)hook - (site + 5));
    if (nops > 0)
        memset(patch + 5, 0x90, nops);
    return write_code((DWORD)(uintptr_t)site, patch, total);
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
#include "cheats.h"
#include "body_fade.h"
#include "multiplayer.h"
#include "loading_screens.h"
#include "script_fixes.h"
/* D3D9 UI state mirror globals referenced by lamp_glow.h. */
static UINT ui_backbuffer_w;
static UINT ui_backbuffer_h;
static DWORD ui_fvf;
static IDirect3DVertexShader9 *ui_vertex_shader;
static IDirect3DVertexBuffer9 *ui_stream0;
static DWORD ui_stream0_offset;
static DWORD ui_stream0_stride;
static IDirect3DBaseTexture9 *ui_texture0;
#include "lamp_glow.h"
#include "sony_pad.h"

static void patch_skip_videos(void)
{
    if (cfg.skip_videos <= 0)
        return;
    const BYTE *base = (const BYTE *)GetModuleHandleA(NULL);
    const IMAGE_NT_HEADERS *nt = (const IMAGE_NT_HEADERS *)(base + ((const IMAGE_DOS_HEADER *)base)->e_lfanew);
    if (!known_game(nt))
        return;
    static const BYTE video_jump[] = { 0x75, 0x76 };
    static const BYTE skip[] = { 0xEB };
    if (memcmp((const void *)(uintptr_t)MP_VIDEO_JUMP, video_jump, sizeof(video_jump)) == 0) {
        write_code(MP_VIDEO_JUMP, skip, sizeof(skip));
        logm("skip_videos: patched intro jump (mode=%d)", cfg.skip_videos);
    }
}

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
    if (cfg.lamp_glow)
        patch_lamp_glow();
    if (cfg.pad) {
        pad_index = 0;
        sony_pad_init();
    }
    mp_start();
    patch_skip_videos();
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
