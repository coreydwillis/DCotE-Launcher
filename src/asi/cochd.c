/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room Windows ASI hook host for Dark Corners of the Earth.
 * Compiled with MSVC /GS and bounded string formatting. */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <winsock2.h>
#include <ws2tcpip.h>
#include <d3d9.h>
#include <d3dcommon.h>
#include <mmsystem.h>
#include <shlobj.h>
#include <xinput.h>
#include <math.h>
#include <stdarg.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static char ini_path[MAX_PATH];
static char log_path[MAX_PATH];
static char pad_log_path[MAX_PATH];
static char mods_dir[MAX_PATH];
static int log_enabled;
static int pad_log_enabled;
static DWORD pad_log_start_ms;
static HMODULE self_module;

static struct {
    int fps;
    int pad;
    int pad_rumble;
    int pad_invert_y;
    int pad_analog_lean;
    double pad_look_speed;
    double rumble_strength;
    double deadzone;
    double curve;
    int loading_time;
    int lamp_glow;
    int skip_videos;
    int allow_legal_skip;
    int save_time_24h;
    int save_notice_placement;
    int xbox_lighting;
    int character_lighting;
    unsigned int character_specular;
    int xbox_brightness;
    int film_grain;
    int pillarbox_videos;
    int resolution;
    int mode;
    int vsync;
    int anisotropy;
    double fov_scale;
    double cursor_scale;
    int mouse_mode;
    int frame_independent;
    double mouse_sens;
    int headphones;
    int surround;
    int czech_dub;
    int audio_trace;
    int modern_keys;
    int res_width;
    int res_height;
    int single_core;
} cfg = { 60, 1, 1, 0, 0, 1.0, 1.0, 0.15, 1.0, 0, 1, 3, 1, 1, 1, 0, 0, 100, 0, 1, 1, 0, 0, 1, 16, 1.0, 0.0, 1, 1, 1.0, 0, 0, 0, 0, 0, 0, 0, 0 };

static int pad_index = -1;
static HMODULE xinput_module;
typedef DWORD (WINAPI *XInputGetState_t)(DWORD, XINPUT_STATE *);
static XInputGetState_t dyn_xinput_get;

static DWORD sony_pad_poll(XINPUT_STATE *state);

static void rumble_install(HMODULE xinput);
static BOOL rumble_attempted;

static HMODULE load_xinput_module(void)
{
    if (!xinput_module) {
        xinput_module = GetModuleHandleA("xinput1_4.dll");
        if (!xinput_module) xinput_module = LoadLibraryA("xinput1_4.dll");
        if (!xinput_module) xinput_module = GetModuleHandleA("xinput1_3.dll");
        if (!xinput_module) xinput_module = LoadLibraryA("xinput1_3.dll");
        if (!xinput_module) xinput_module = LoadLibraryA("xinput9_1_0.dll");
    }
    return xinput_module;
}

static DWORD pad_get(DWORD idx, XINPUT_STATE *state)
{
    if (!dyn_xinput_get) {
        HMODULE xi = load_xinput_module();
        if (xi) {
            dyn_xinput_get = (XInputGetState_t)GetProcAddress(xi, "XInputGetState");
            if (cfg.pad_rumble && !rumble_attempted) {
                rumble_attempted = TRUE;
                rumble_install(xi);
            }
        }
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

static double ini_double(const char *section, const char *key, double def)
{
    char buf[64];
    if (!GetPrivateProfileStringA(section, key, "", buf, (DWORD)sizeof(buf), ini_path) || !buf[0])
        return def;
    char *end = NULL;
    double v = strtod(buf, &end);
    return (end && end != buf) ? v : def;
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
    snprintf(pad_log_path, sizeof(pad_log_path), "%s\\controller-debug.log", dir);

    char root[MAX_PATH];
    snprintf(root, sizeof(root), "%s", dir);
    char *s2 = strrchr(root, '\\');
    if (s2) *s2 = '\0';
    char *s3 = strrchr(root, '\\');
    if (s3) *s3 = '\0';
    snprintf(mods_dir, sizeof(mods_dir), "%s\\mods", root);

    log_enabled = GetPrivateProfileIntA("Debug", "Log", 0, ini_path) != 0;
    pad_log_enabled = GetPrivateProfileIntA("Debug", "ControllerLog", 0, ini_path) != 0;
    pad_log_start_ms = GetTickCount();
    if (pad_log_enabled && pad_log_path[0]) {
        FILE *pf = fopen(pad_log_path, "wb");
        if (pf) {
            fprintf(pf, "[0ms] controller-debug.log started (ini=%s)\r\n", ini_path);
            fclose(pf);
        }
    }
    {
        char buf[64];
        int rw = 0, rh = 0;
        cfg.res_width = 0;
        cfg.res_height = 0;
        GetPrivateProfileStringA("Display", "Resolution", "0", buf, (DWORD)sizeof(buf), ini_path);
        if (_stricmp(buf, "auto") == 0 || strcmp(buf, "0") == 0) {
            cfg.resolution = 0;
        } else if (sscanf(buf, "%dx%d", &rw, &rh) == 2 && rw > 0 && rh > 0) {
            cfg.resolution = rw;
            cfg.res_width = rw;
            cfg.res_height = rh;
        } else {
            cfg.resolution = atoi(buf);
        }

        GetPrivateProfileStringA("Display", "Mode", "0", buf, (DWORD)sizeof(buf), ini_path);
        if (_stricmp(buf, "borderless") == 0) cfg.mode = 1;
        else if (_stricmp(buf, "windowed") == 0) cfg.mode = 2;
        else if (_stricmp(buf, "fullscreen") == 0) cfg.mode = 0;
        else cfg.mode = atoi(buf);

        cfg.vsync = GetPrivateProfileIntA("Display", "VSync", 1, ini_path) != 0;
        cfg.fps = GetPrivateProfileIntA("Display", "FPSLimit", 60, ini_path);
        cfg.anisotropy = GetPrivateProfileIntA("Display", "Anisotropy", 16, ini_path);
        cfg.film_grain = GetPrivateProfileIntA("Display", "FilmGrain", 1, ini_path) != 0;
        cfg.pillarbox_videos = GetPrivateProfileIntA("Display", "PillarboxVideos", 1, ini_path) != 0;

        cfg.lamp_glow = GetPrivateProfileIntA("Enhancements", "LampGlow", 1, ini_path) != 0;
        GetPrivateProfileStringA("Enhancements", "Lighting", "0", buf, (DWORD)sizeof(buf), ini_path);
        cfg.xbox_lighting = (_stricmp(buf, "Xbox") == 0 || atoi(buf) == 1) ? 1 : 0;

        GetPrivateProfileStringA("Enhancements", "CharacterLighting", "0", buf, (DWORD)sizeof(buf), ini_path);
        if (_stricmp(buf, "Xbox") == 0) cfg.character_lighting = 2;
        else if (_stricmp(buf, "PC") == 0) cfg.character_lighting = 1;
        else if (_stricmp(buf, "Follow") == 0) cfg.character_lighting = 0;
        else cfg.character_lighting = atoi(buf);

        {
            int spec = GetPrivateProfileIntA("Enhancements", "CharacterSpecular", 100, ini_path);
            cfg.character_specular = (unsigned int)(spec < 0 ? 0 : (spec > 100 ? 100 : spec));
        }
        GetPrivateProfileStringA("Enhancements", "Brightness", "0", buf, (DWORD)sizeof(buf), ini_path);
        cfg.xbox_brightness = (_stricmp(buf, "Xbox") == 0 || atoi(buf) == 1) ? 1 : 0;
        cfg.single_core = GetPrivateProfileIntA("Enhancements", "SingleCore", 0, ini_path) != 0;
        cfg.fov_scale = ini_double("Enhancements", "FovScale", 1.0);
        cfg.cursor_scale = ini_double("Enhancements", "CursorScale", 0.0);

        GetPrivateProfileStringA("Mouse", "Mode", "1", buf, (DWORD)sizeof(buf), ini_path);
        if (_stricmp(buf, "off") == 0) cfg.mouse_mode = 0;
        else if (_stricmp(buf, "sens") == 0 || _stricmp(buf, "scale") == 0 || _stricmp(buf, "cm360") == 0 || _stricmp(buf, "raw") == 0) cfg.mouse_mode = 1;
        else cfg.mouse_mode = atoi(buf);
    }
    cfg.frame_independent = GetPrivateProfileIntA("Mouse", "FrameIndependent", 1, ini_path) != 0;
    cfg.mouse_sens = ini_double("Mouse", "Sens", 1.0);
    if (cfg.mouse_sens <= 0.0) cfg.mouse_sens = 1.0;

    cfg.pad = GetPrivateProfileIntA("Pad", "Enabled", 1, ini_path) != 0;
    cfg.pad_rumble = GetPrivateProfileIntA("Pad", "Rumble", 1, ini_path) != 0;
    cfg.pad_invert_y = GetPrivateProfileIntA("Pad", "InvertY", 0, ini_path) != 0;
    cfg.pad_analog_lean = GetPrivateProfileIntA("Pad", "AnalogLean", 0, ini_path) != 0;
    cfg.pad_look_speed = ini_double("Pad", "LookSpeed", 1.0);
    if (cfg.pad_look_speed > 10.0) cfg.pad_look_speed /= 200.0;
    if (cfg.pad_look_speed < 0.2) cfg.pad_look_speed = 0.2;
    if (cfg.pad_look_speed > 5.0) cfg.pad_look_speed = 5.0;
    cfg.rumble_strength = ini_double("Pad", "RumbleStrength", 1.0);
    if (cfg.rumble_strength < 0.0) cfg.rumble_strength = 0.0;
    if (cfg.rumble_strength > 2.0) cfg.rumble_strength = 2.0;
    cfg.deadzone = ini_double("Pad", "Deadzone", 0.15);
    cfg.curve = ini_double("Pad", "Curve", 1.0);
    if (cfg.curve < 0.5) cfg.curve = 0.5;
    if (cfg.curve > 3.0) cfg.curve = 3.0;

    cfg.save_time_24h = GetPrivateProfileIntA("Game", "SaveTime24h", 1, ini_path) != 0;
    cfg.allow_legal_skip = GetPrivateProfileIntA("Game", "AllowLegalSkip", 1, ini_path) != 0;
    cfg.skip_videos = GetPrivateProfileIntA("Game", "SkipVideos", 3, ini_path);
    cfg.loading_time = GetPrivateProfileIntA("Game", "LoadingScreenTime", 0, ini_path);
    cfg.save_notice_placement = GetPrivateProfileIntA("Game", "SaveNoticePlacement", 1, ini_path);
    cfg.modern_keys = GetPrivateProfileIntA("Game", "ModernKeys", 1, ini_path) != 0;

    cfg.headphones = GetPrivateProfileIntA("Audio", "Headphones", 0, ini_path) != 0;
    cfg.surround = GetPrivateProfileIntA("Audio", "Surround", 0, ini_path) != 0;
    cfg.czech_dub = GetPrivateProfileIntA("Audio", "CzechDub", 0, ini_path) != 0;
    cfg.audio_trace = GetPrivateProfileIntA("Debug", "AudioTrace", 0, ini_path) != 0;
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

static void pad_log(const char *fmt, ...)
{
    if (!pad_log_enabled || !pad_log_path[0])
        return;
    char buf[1024];
    va_list ap;
    va_start(ap, fmt);
    int len = vsnprintf(buf, sizeof(buf), fmt, ap);
    va_end(ap);
    if (len < 0)
        return;
    FILE *f = fopen(pad_log_path, "ab");
    if (!f)
        return;
    DWORD elapsed = GetTickCount() - pad_log_start_ms;
    fprintf(f, "[%lums] %s\r\n", (unsigned long)elapsed, buf);
    fclose(f);
}

static BOOL write_code(void *addr, const void *bytes, SIZE_T len)
{
    if (!addr || !bytes || len == 0)
        return FALSE;
    BYTE *target = (BYTE *)addr;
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
    return write_code(site, patch, total);
}

static BOOL is_readable_range(const void *ptr, SIZE_T len)
{
    if (!ptr || len == 0)
        return FALSE;
    const BYTE *p = (const BYTE *)ptr;
    const BYTE *end = p + len;
    if (end < p)
        return FALSE;
    while (p < end) {
        MEMORY_BASIC_INFORMATION mbi;
        if (!VirtualQuery(p, &mbi, sizeof(mbi)))
            return FALSE;
        if (mbi.State != MEM_COMMIT || (mbi.Protect & (PAGE_NOACCESS | PAGE_GUARD)))
            return FALSE;
        const BYTE *region_end = (const BYTE *)mbi.BaseAddress + mbi.RegionSize;
        if (region_end <= p)
            return FALSE;
        p = region_end;
    }
    return TRUE;
}

static void *install_detour(DWORD addr, const BYTE *expected, SIZE_T len, void *hook)
{
    if (!addr || !hook || len < 5)
        return NULL;
    BYTE *target = (BYTE *)(uintptr_t)addr;
    if (!is_readable_range(target, len))
        return NULL;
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
#include "pad_rumble.h"
#include "xbox_lighting.h"
#include "display_hooks.h"
#include "key_bindings.h"
#include "dinput_pad.h"
#include "gameplay_hooks.h"

typedef LONG (WINAPI *SHGetValueA_t)(HKEY, LPCSTR, LPCSTR, DWORD *, void *, DWORD *);
static SHGetValueA_t real_sh_get_value_a;

static LONG WINAPI Hook_SHGetValueA(HKEY hkey, LPCSTR subkey, LPCSTR value,
                                    DWORD *type, void *data, DWORD *data_len)
{
    if (subkey && value && data && data_len && *data_len >= sizeof(DWORD) &&
        strstr(subkey, "Call Of Cthulhu DCoTE") != NULL) {
        UINT w = 0, h = 0;
        target_resolution(NULL, &w, &h);
        if (_stricmp(value, "ScreenWidth") == 0 && w > 0) {
            DWORD v = (DWORD)w;
            ui_backbuffer_w = w;
            memcpy(data, &v, sizeof(v));
            if (type) *type = REG_DWORD;
            *data_len = sizeof(v);
            logm("registry: ScreenWidth -> %lu", (unsigned long)v);
            return ERROR_SUCCESS;
        }
        if (_stricmp(value, "ScreenHeight") == 0 && h > 0) {
            DWORD v = (DWORD)h;
            ui_backbuffer_h = h;
            memcpy(data, &v, sizeof(v));
            if (type) *type = REG_DWORD;
            *data_len = sizeof(v);
            logm("registry: ScreenHeight -> %lu", (unsigned long)v);
            return ERROR_SUCCESS;
        }
        if (_stricmp(value, "RefreshRate") == 0 && cfg.mode == 0) {
            DWORD v = 60;
            memcpy(data, &v, sizeof(v));
            if (type) *type = REG_DWORD;
            *data_len = sizeof(v);
            return ERROR_SUCCESS;
        }
    }
    return real_sh_get_value_a ? real_sh_get_value_a(hkey, subkey, value, type, data, data_len) : ERROR_FILE_NOT_FOUND;
}

static void patch_shgetvalue(void)
{
    real_sh_get_value_a = (SHGetValueA_t)patch_iat("SHLWAPI.dll", "SHGetValueA", Hook_SHGetValueA);
    if (real_sh_get_value_a)
        logm("registry: hooked SHLWAPI.dll!SHGetValueA");
}

typedef int (WINAPI *GetTimeFormatA_t)(LCID, DWORD, const SYSTEMTIME *, LPCSTR, LPSTR, int);
static GetTimeFormatA_t real_get_time_format_a;

static int WINAPI Hook_GetTimeFormatA(LCID locale, DWORD flags, const SYSTEMTIME *st,
                                      LPCSTR fmt, LPSTR out, int cch)
{
    if (!real_get_time_format_a)
        return 0;
    if (cfg.save_time_24h && !fmt && flags == 0)
        return real_get_time_format_a(locale, 0, st, "HH:mm:ss", out, cch);
    return real_get_time_format_a(locale, flags, st, fmt, out, cch);
}

static void patch_save_time_24h(void)
{
    if (!cfg.save_time_24h)
        return;
    real_get_time_format_a = (GetTimeFormatA_t)patch_iat("kernel32.dll", "GetTimeFormatA", Hook_GetTimeFormatA);
    if (real_get_time_format_a)
        logm("save_time_24h: hooked GetTimeFormatA");
}

typedef IDirect3D9 *(WINAPI *Direct3DCreate9_t)(UINT);
typedef HRESULT (STDMETHODCALLTYPE *CreateDevice_t)(
    IDirect3D9 *, UINT, D3DDEVTYPE, HWND, DWORD, D3DPRESENT_PARAMETERS *, IDirect3DDevice9 **);
static Direct3DCreate9_t real_d3d_create9;
static CreateDevice_t real_create_device;

static HRESULT STDMETHODCALLTYPE Hook_CreateDevice(
    IDirect3D9 *d3d, UINT adapter, D3DDEVTYPE devtype, HWND hwnd,
    DWORD flags, D3DPRESENT_PARAMETERS *pp, IDirect3DDevice9 **out_dev)
{
    D3DPRESENT_PARAMETERS orig_pp;
    BOOL have_orig = FALSE;
    if (pp) {
        orig_pp = *pp;
        have_orig = TRUE;
        apply_present_params(pp, hwnd);
    }
    HRESULT hr = real_create_device(d3d, adapter, devtype, hwnd, flags, pp, out_dev);
    if (FAILED(hr) && have_orig) {
        logm("d3d9: CreateDevice failed (hr=0x%08lX) with modified params, retrying original", (unsigned long)hr);
        *pp = orig_pp;
        if (pp->BackBufferWidth > 0) ui_backbuffer_w = pp->BackBufferWidth;
        if (pp->BackBufferHeight > 0) ui_backbuffer_h = pp->BackBufferHeight;
        hr = real_create_device(d3d, adapter, devtype, hwnd, flags, pp, out_dev);
    }
    if (SUCCEEDED(hr) && out_dev && *out_dev) {
        if (pp) {
            last_pp = *pp;
            have_last_pp = TRUE;
        }
        display_install_device(*out_dev);
        logm("d3d9: CreateDevice hooked (res=%ux%u, vsync=%d, mode=%d, aniso=%d, xbox_lighting=%d)",
             ui_backbuffer_w, ui_backbuffer_h, cfg.vsync, cfg.mode, cfg.anisotropy, cfg.xbox_lighting);
    }
    return hr;
}

static IDirect3D9 *WINAPI Hook_Direct3DCreate9(UINT sdk_version)
{
    IDirect3D9 *d3d = real_d3d_create9 ? real_d3d_create9(sdk_version) : NULL;
    if (d3d && !real_create_device)
        real_create_device = (CreateDevice_t)patch_vtable(d3d, 16, Hook_CreateDevice);
    return d3d;
}

static const char *d3d9_hook_mode = "none";

static void write_status_marker(const char *status)
{
    char path[MAX_PATH];
    DWORD n = GetModuleFileNameA(NULL, path, (DWORD)sizeof(path));
    if (n > 0 && n < sizeof(path)) {
        char *slash = strrchr(path, '\\');
        if (slash) {
            snprintf(slash + 1, sizeof(path) - (size_t)((slash + 1) - path), "scripts\\CoCHD.loaded");
            FILE *f = fopen(path, "wb");
            if (f) {
                fprintf(f, "%s\n", status ? status : "ok");
                fclose(f);
            }
        }
    }
}

static void patch_d3d9_hooks(void)
{
    real_d3d_create9 = (Direct3DCreate9_t)patch_iat("d3d9.dll", "Direct3DCreate9", Hook_Direct3DCreate9);
    if (real_d3d_create9) {
        d3d9_hook_mode = "iat";
        logm("d3d9: hooked Direct3DCreate9 via IAT");
        return;
    }
    HMODULE d3d = GetModuleHandleA("d3d9.dll");
    if (d3d) {
        void *proc = (void *)GetProcAddress(d3d, "Direct3DCreate9");
        static const BYTE hotpatch[5] = { 0x8B, 0xFF, 0x55, 0x8B, 0xEC };
        if (proc && !IsBadReadPtr(proc, sizeof(hotpatch)) && memcmp(proc, hotpatch, sizeof(hotpatch)) == 0) {
            void *tramp = install_detour((DWORD)(uintptr_t)proc, hotpatch, sizeof(hotpatch), Hook_Direct3DCreate9);
            if (tramp) {
                real_d3d_create9 = (Direct3DCreate9_t)tramp;
                d3d9_hook_mode = "detour";
                logm("d3d9: hooked Direct3DCreate9 via export detour");
                return;
            }
        }
    }
    logm("d3d9: WARNING failed to hook Direct3DCreate9");
}

static void signal_loaded_event(const char *what)
{
    char name[96];
    snprintf(name, sizeof(name), "Local\\CoCHD.%s.%lu", what, (unsigned long)GetCurrentProcessId());
    HANDLE ev = CreateEventA(NULL, TRUE, TRUE, name);
    if (ev)
        SetEvent(ev);
}

static BOOL neutralize_video_tag(BYTE *base, DWORD size, const char *needle)
{
    if (!base || !needle || !needle[0])
        return FALSE;
    SIZE_T nlen = strlen(needle);
    if (nlen < 7 || nlen > 96 || size <= nlen)
        return FALSE;
    /* CoCMainWin32.exe's XML parser (0x421C50) counts spaces outside comments as
     * text and traps (int 3 at 0x00421C06) if >= 128 text bytes appear before a tag.
     * Hiding removed tags inside an XML comment keeps text count at zero. */
    char comment[96];
    memset(comment, ' ', nlen);
    memcpy(comment, "<!--", 4);
    memcpy(comment + nlen - 3, "-->", 3);
    BOOL changed = FALSE;
    BYTE *end = base + size;
    BYTE *p = base;
    while (p < end) {
        MEMORY_BASIC_INFORMATION mbi;
        if (!VirtualQuery(p, &mbi, sizeof(mbi)))
            break;
        BYTE *region_end = (BYTE *)mbi.BaseAddress + mbi.RegionSize;
        if (region_end <= p)
            break;
        if (region_end > end)
            region_end = end;
        if (mbi.State == MEM_COMMIT && !(mbi.Protect & (PAGE_NOACCESS | PAGE_GUARD)) &&
            (SIZE_T)(region_end - p) >= nlen) {
            BYTE *scan_end = region_end - nlen;
            for (BYTE *q = p; q <= scan_end; q++) {
                if (q[0] == (BYTE)needle[0] && memcmp(q, needle, nlen) == 0) {
                    if (write_code(q, comment, nlen)) {
                        logm("skip_videos: commented out %s", needle);
                        changed = TRUE;
                    }
                    q += nlen - 1;
                }
            }
        }
        p = region_end;
    }
    return changed;
}

static void patch_skip_videos(void)
{
    if (cfg.skip_videos <= 0)
        return;
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    if (!base)
        return;
    const IMAGE_DOS_HEADER *dos = (const IMAGE_DOS_HEADER *)base;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE)
        return;
    const IMAGE_NT_HEADERS *nt = (const IMAGE_NT_HEADERS *)(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE || !known_game(nt))
        return;
    if ((cfg.skip_videos & 31) == 31) {
        static const BYTE video_jump[] = { 0x75, 0x76 };
        static const BYTE skip[] = { 0xEB };
        if (is_readable_range((const void *)(uintptr_t)MP_VIDEO_JUMP, sizeof(video_jump)) &&
            memcmp((const void *)(uintptr_t)MP_VIDEO_JUMP, video_jump, sizeof(video_jump)) == 0) {
            write_code((void *)(uintptr_t)MP_VIDEO_JUMP, skip, sizeof(skip));
            logm("skip_videos: patched intro jump (mode=%d)", cfg.skip_videos);
        }
        return;
    }
    static const struct { int bit; const char *name; } intros[] = {
        { 1,  "legal" },
        { 2,  "beth_logo" },
        { 4,  "hf_logo" },
        { 8,  "warning" },
        { 16, "cocdcote_logo" },
    };
    static const char *const langs[] = { "", "_french", "_german" };
    DWORD size = nt->OptionalHeader.SizeOfImage;
    for (size_t i = 0; i < sizeof(intros) / sizeof(intros[0]); i++) {
        if (!(cfg.skip_videos & intros[i].bit))
            continue;
        for (size_t l = 0; l < sizeof(langs) / sizeof(langs[0]); l++) {
            char tag[96];
            snprintf(tag, sizeof(tag), "<VideoNoSkip>%s%s.xmv</VideoNoSkip>", intros[i].name, langs[l]);
            neutralize_video_tag(base, size, tag);
            snprintf(tag, sizeof(tag), "<Video>%s%s.xmv</Video>", intros[i].name, langs[l]);
            neutralize_video_tag(base, size, tag);
        }
    }
}

typedef LPTOP_LEVEL_EXCEPTION_FILTER (WINAPI *SetUEF_t)(LPTOP_LEVEL_EXCEPTION_FILTER);
typedef void (WINAPI *OutputDebugStringA_t)(LPCSTR);
static SetUEF_t real_set_uef;
static OutputDebugStringA_t real_output_debug_string_a;

static LPTOP_LEVEL_EXCEPTION_FILTER WINAPI Hook_SetUnhandledExceptionFilter(LPTOP_LEVEL_EXCEPTION_FILTER filter)
{
    (void)filter;
    return NULL; /* Keep CoCHD.asi crash reporter installed */
}

static void WINAPI Hook_OutputDebugStringA(LPCSTR text)
{
    if (text && text[0] && log_enabled) {
        char line[512];
        lstrcpynA(line, text, sizeof(line));
        size_t len = strlen(line);
        while (len > 0 && (line[len - 1] == '\r' || line[len - 1] == '\n'))
            line[--len] = '\0';
        if (len > 0)
            logm("game: %s", line);
    }
    if (real_output_debug_string_a)
        real_output_debug_string_a(text);
}

static void install_all_hooks(void)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = NULL;
    BOOL known = FALSE;
    if (base) {
        IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)base;
        if (dos->e_magic == IMAGE_DOS_SIGNATURE) {
            nt = (IMAGE_NT_HEADERS *)(base + dos->e_lfanew);
            if (nt->Signature == IMAGE_NT_SIGNATURE)
                known = known_game(nt);
        }
    }
    logm("CoCHD clean-room ASI initializing (ini=%s, known=%d, same_code=%d, res=%d (%dx%d), mode=%d, vsync=%d, fps=%d)",
         ini_path, known, same_code, cfg.resolution, cfg.res_width, cfg.res_height, cfg.mode, cfg.vsync, cfg.fps);
    init_crash_handler();
    real_set_uef = (SetUEF_t)patch_iat("kernel32.dll", "SetUnhandledExceptionFilter", Hook_SetUnhandledExceptionFilter);
    if (log_enabled)
        real_output_debug_string_a = (OutputDebugStringA_t)patch_iat("kernel32.dll", "OutputDebugStringA", Hook_OutputDebugStringA);
    load_accessibility();
    if (known) {
        patch_accessibility();
        init_frame_rate();
        init_body_fade();
        init_cheats();
        patch_loading_screens();
        init_script_fixes();
        patch_ui_layout();
        patch_camera_aspect();
        patch_player_fov();
        patch_save_notice();
        if (cfg.lamp_glow)
            patch_lamp_glow();
    } else {
        logm("known_game=0: skipping hardcoded 1.0(A) RVA hooks (IAT/D3D9/DInput8/mods hooks remain active)");
    }
    patch_film_grain();
    patch_shgetvalue();
    patch_save_time_24h();
    patch_legal_skip();
    patch_default_keys();
    patch_audio_profile();
    patch_mod_redirection();
    patch_d3d9_hooks();
    patch_dinput8_hooks();
    if (known)
        patch_mouse_frametime();
    if (cfg.pad) {
        pad_index = 0;
        sony_pad_init();
        patch_xinput_proxy();
        if (known && cfg.pad_rumble) {
            HMODULE xi = GetModuleHandleA("xinput1_4.dll");
            if (!xi) xi = GetModuleHandleA("xinput1_3.dll");
            if (!xi) xi = GetModuleHandleA("xinput9_1_0.dll");
            if (xi && !rumble_attempted) {
                rumble_attempted = TRUE;
                rumble_install(xi);
            }
        }
    }
    if (known) {
        mp_start();
        atexit(mp_quit);
        patch_skip_videos();
    }
    {
        char status[256];
        snprintf(status, sizeof(status),
                 "ok known=%d same_code=%d d3d9=%s shget=%d di8=%d res=%d mode=%d vsync=%d fps=%d aniso=%d fov=%.2f pad=%d lean=%d mm=%d fi=%d pb=%d cur=%.2f log=%d",
                 known ? 1 : 0, same_code ? 1 : 0, d3d9_hook_mode,
                 real_sh_get_value_a != NULL, real_dinput8_create != NULL,
                 cfg.resolution, cfg.mode, cfg.vsync, cfg.fps, cfg.anisotropy,
                 cfg.fov_scale, cfg.pad, cfg.pad_analog_lean, cfg.mouse_mode,
                 cfg.frame_independent, cfg.pillarbox_videos, cfg.cursor_scale, log_enabled);
        write_status_marker(status);
    }
    signal_loaded_event("loaded");
    signal_loaded_event("started");
    logm("CoCHD clean-room ASI initialization complete (d3d9=%s, shget=%d, di8=%d)",
         d3d9_hook_mode, real_sh_get_value_a != NULL, real_dinput8_create != NULL);
}

static volatile LONG code_waiting;
static volatile LONG asi_started;
typedef BOOL (WINAPI *GetVersionExA_t)(LPOSVERSIONINFOA);
typedef void (WINAPI *GetStartupInfoA_t)(LPSTARTUPINFOA);
static GetVersionExA_t real_get_version_ex_a;
static GetStartupInfoA_t real_get_startup_info_a;

static void code_ready(DWORD caller)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    if (!base)
        return;
    IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)base;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE)
        return;
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE)
        return;
    const IMAGE_SECTION_HEADER *text = game_section(nt, ".text");
    if (!text || caller - (DWORD)(uintptr_t)base - text->VirtualAddress >= text->Misc.VirtualSize)
        return;
    if (!InterlockedExchange(&code_waiting, 0))
        return;
    same_code = check_code(base, nt);
    logm("steam: .text unlocked (same_code=%d), installing hooks", same_code);
    install_all_hooks();
}

static BOOL WINAPI Hook_GetVersionExA(LPOSVERSIONINFOA info)
{
    code_ready((DWORD)(uintptr_t)_ReturnAddress());
    return real_get_version_ex_a ? real_get_version_ex_a(info) : FALSE;
}

static void WINAPI Hook_GetStartupInfoA(LPSTARTUPINFOA info)
{
    code_ready((DWORD)(uintptr_t)_ReturnAddress());
    if (real_get_startup_info_a)
        real_get_startup_info_a(info);
}

static void cochd_bootstrap(void)
{
    if (InterlockedExchange(&asi_started, 1) != 0)
        return;
    if (self_module)
        init_paths(self_module);
    SetProcessDPIAware();
    timeBeginPeriod(1);
    if (cfg.single_core) {
        DWORD_PTR proc_mask = 0, sys_mask = 0;
        if (GetProcessAffinityMask(GetCurrentProcess(), &proc_mask, &sys_mask) && proc_mask)
            SetProcessAffinityMask(GetCurrentProcess(), proc_mask & (~proc_mask + 1));
    }
    write_marker();
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    if (base) {
        IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)base;
        if (dos->e_magic == IMAGE_DOS_SIGNATURE) {
            IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + dos->e_lfanew);
            if (nt->Signature == IMAGE_NT_SIGNATURE && code_locked(nt)) {
                code_waiting = 1;
                real_get_version_ex_a = (GetVersionExA_t)patch_iat("KERNEL32.dll", "GetVersionExA", Hook_GetVersionExA);
                real_get_startup_info_a = (GetStartupInfoA_t)patch_iat("KERNEL32.dll", "GetStartupInfoA", Hook_GetStartupInfoA);
                if (real_get_version_ex_a || real_get_startup_info_a) {
                    write_status_marker("deferred steam .bind waiting for game start");
                    logm("steam: code locked (.bind), waiting (GetVersionExA=%d, GetStartupInfoA=%d)",
                         real_get_version_ex_a != NULL, real_get_startup_info_a != NULL);
                    return;
                }
                code_waiting = 0;
                write_status_marker("error steam .bind imports missing");
                logm("steam: code locked (.bind) and GetVersionExA/GetStartupInfoA imports not found; skipping hooks");
                return;
            }
        }
    }
    install_all_hooks();
}

__declspec(dllexport) void InitializeASI(void)
{
    cochd_bootstrap();
}

BOOL APIENTRY DllMain(HMODULE hModule, DWORD reason, LPVOID reserved)
{
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH) {
        HMODULE pinned = NULL;
        self_module = hModule;
        DisableThreadLibraryCalls(hModule);
        GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_PIN | GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS,
                           (LPCSTR)DllMain, &pinned);
        cochd_bootstrap();
    } else if (reason == DLL_PROCESS_DETACH) {
        if (!reserved)
            rumble_frame(FALSE);
        timeEndPeriod(1);
    }
    return TRUE;
}
