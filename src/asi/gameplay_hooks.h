/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room gameplay XInput proxy (for Sony DS4/DualSense USB & Bluetooth),
 * key bindings table support, and mod/Czech dub file redirection.
 * Compiled with MSVC /GS and bounded string formatting. */
#pragma once
#include "key_bindings.h"

/* ---- #47 / #56: XInputGetState IAT proxy with deadzone, invert Y, and Sony HID fallback ---- */

static XInputGetState_t real_iat_xinput_get;

static SHORT apply_stick_deadzone(SHORT raw, double dz)
{
    double n = (double)raw / 32767.0;
    double a = n < 0.0 ? -n : n;
    if (a < dz)
        return 0;
    double scaled = (a - dz) / (1.0 - dz);
    if (scaled > 1.0) scaled = 1.0;
    return (SHORT)(n < 0.0 ? -scaled * 32767.0 : scaled * 32767.0);
}

static SHORT apply_stick_curve_and_speed(SHORT raw, double dz, double curve, double speed)
{
    double n = (double)raw / 32767.0;
    double a = n < 0.0 ? -n : n;
    if (a < dz)
        return 0;
    double scaled = (a - dz) / (1.0 - dz);
    if (scaled > 1.0) scaled = 1.0;
    if (curve > 0.0 && curve != 1.0)
        scaled = pow(scaled, curve);
    if (speed > 0.0 && speed != 1.0)
        scaled *= speed;
    if (scaled > 1.0) scaled = 1.0;
    return (SHORT)(n < 0.0 ? -scaled * 32767.0 : scaled * 32767.0);
}

static DWORD WINAPI Hook_XInputGetState(DWORD idx, XINPUT_STATE *state)
{
    if (!state)
        return ERROR_INVALID_PARAMETER;
    DWORD res = real_iat_xinput_get ? real_iat_xinput_get(idx, state) : ERROR_DEVICE_NOT_CONNECTED;
    if (res != ERROR_SUCCESS && idx == 0 && cfg.pad) {
        res = sony_pad_poll(state);
        if (res != ERROR_SUCCESS)
            res = switch_pad_poll(state);
    }
    if (res == ERROR_SUCCESS && cfg.pad) {
        if (idx == 0)
            pad_index = 0;
        double dz = (cfg.deadzone > 0.0 && cfg.deadzone < 0.8) ? cfg.deadzone : 0.0;
        if (dz > 0.0) {
            state->Gamepad.sThumbLX = apply_stick_deadzone(state->Gamepad.sThumbLX, dz);
            state->Gamepad.sThumbLY = apply_stick_deadzone(state->Gamepad.sThumbLY, dz);
        }
        if (dz > 0.0 || cfg.curve != 1.0 || cfg.pad_look_speed != 1.0) {
            state->Gamepad.sThumbRX = apply_stick_curve_and_speed(state->Gamepad.sThumbRX, dz, cfg.curve, cfg.pad_look_speed);
            state->Gamepad.sThumbRY = apply_stick_curve_and_speed(state->Gamepad.sThumbRY, dz, cfg.curve, cfg.pad_look_speed);
        }
        if (cfg.pad_invert_y) {
            int ry = -(int)state->Gamepad.sThumbRY;
            if (ry > 32767) ry = 32767;
            if (ry < -32767) ry = -32767;
            state->Gamepad.sThumbRY = (SHORT)ry;
        }
    }
    return res;
}

static void patch_xinput_proxy(void)
{
    if (!cfg.pad)
        return;
    static const char *const dlls[] = { "xinput1_4.dll", "xinput1_3.dll", "xinput9_1_0.dll" };
    for (size_t i = 0; i < sizeof(dlls) / sizeof(dlls[0]); i++) {
        void *orig = patch_iat(dlls[i], "XInputGetState", Hook_XInputGetState);
        if (orig) {
            real_iat_xinput_get = (XInputGetState_t)orig;
            logm("xinput proxy: hooked %s!XInputGetState", dlls[i]);
            return;
        }
    }
}

/* ---- #55: Default Modern key layout patching via key_bindings.h ---- */

static void patch_default_keys(void)
{
    static const int known_action_ids[][3] = {
        { 400 }, { 401 }, { 402 }, { 403 }, { 410 }, { 408 }, { 526 }, { 596 },
        { 416 }, { 417 }, { 595 }, { 418 }, { 586 }, { 585 }, { 566 }, { 411 },
        { 412 }, { 413 }, { 510 }, { 424 }, { 605 }
    };
    if (!cfg.modern_keys)
        return;
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    if (!base)
        return;
    IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)base;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE)
        return;
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE)
        return;
    const IMAGE_SECTION_HEADER *sec = IMAGE_FIRST_SECTION(nt);
    for (WORD i = 0; i < nt->FileHeader.NumberOfSections; i++, sec++) {
        if (strncmp((const char *)sec->Name, ".data", 5) != 0 &&
            strncmp((const char *)sec->Name, ".rdata", 6) != 0)
            continue;
        DWORD size = sec->Misc.VirtualSize;
        if (size < BIND_RECORD * BIND_MIN_KNOWN)
            continue;
        BYTE *start = base + sec->VirtualAddress;
        if (!is_readable_range(start, size))
            continue;
        DWORD end = 0;
        DWORD off = find_key_table(start, size, known_action_ids,
                                   (int)(sizeof(known_action_ids) / sizeof(known_action_ids[0])), &end);
        if (off && end > off) {
            DWORD old_prot = 0;
            BOOL ok = FALSE;
            if (VirtualProtect(start + off, end - off, PAGE_READWRITE, &old_prot)) {
                ok = make_modern_defaults(start + off, end - off) != 0;
                VirtualProtect(start + off, end - off, old_prot, &old_prot);
            }
            if (ok) {
                logm("keys: applied modern defaults in %.8s+0x%lX", sec->Name, (unsigned long)off);
                return;
            }
        }
    }
}

/* ---- #58: Mod / Czech dub file redirection (read-only) ---- */

typedef HANDLE (WINAPI *CreateFileA_t)(
    LPCSTR, DWORD, DWORD, LPSECURITY_ATTRIBUTES, DWORD, DWORD, HANDLE);
static CreateFileA_t real_create_file_a;
static char game_root_dir[MAX_PATH];

static void init_game_root_dir(void)
{
    char exe[MAX_PATH];
    DWORD n = GetModuleFileNameA(NULL, exe, (DWORD)sizeof(exe));
    if (n == 0 || n >= sizeof(exe))
        return;
    char *s1 = strrchr(exe, '\\');
    if (s1) *s1 = '\0';
    char *s2 = strrchr(exe, '\\');
    if (s2) *s2 = '\0';
    snprintf(game_root_dir, sizeof(game_root_dir), "%s\\", exe);
}

static BOOL resolve_mod_override(const char *path, char *out, SIZE_T out_sz)
{
    if (!path || !out || out_sz == 0 || !mods_dir[0] || !game_root_dir[0])
        return FALSE;
    size_t root_len = strlen(game_root_dir);
    if (_strnicmp(path, game_root_dir, root_len) != 0)
        return FALSE;
    const char *rel = path + root_len;
    if (!rel[0] || strstr(rel, "..") != NULL)
        return FALSE;
    if (_strnicmp(rel, "mods\\", 5) == 0 || _strnicmp(rel, "Engine\\", 7) == 0)
        return FALSE;
    if (cfg.czech_dub && _strnicmp(rel, "Pc Sound\\", 9) == 0) {
        int cz_len = snprintf(out, out_sz, "%s\\.VoicePacks\\Czech\\%s", mods_dir, rel);
        if (cz_len > 0 && (size_t)cz_len < out_sz && GetFileAttributesA(out) != INVALID_FILE_ATTRIBUTES)
            return TRUE;
    }
    int len = snprintf(out, out_sz, "%s\\%s", mods_dir, rel);
    if (len > 0 && (size_t)len < out_sz && GetFileAttributesA(out) != INVALID_FILE_ATTRIBUTES)
        return TRUE;
    return FALSE;
}

static HANDLE WINAPI Hook_CreateFileA(
    LPCSTR name, DWORD access, DWORD share, LPSECURITY_ATTRIBUTES sa,
    DWORD creation, DWORD flags, HANDLE tmpl)
{
    BOOL redirected = FALSE;
    HANDLE h = INVALID_HANDLE_VALUE;
    if (real_create_file_a && name && (access & GENERIC_READ) && !(access & (GENERIC_WRITE | GENERIC_ALL)) && creation == OPEN_EXISTING) {
        char alt[MAX_PATH];
        if (resolve_mod_override(name, alt, sizeof(alt))) {
            redirected = TRUE;
            logm("mod redirect: %s -> %s", name, alt);
            h = real_create_file_a(alt, access, share, sa, creation, flags, tmpl);
        }
    }
    if (name && (cfg.xbox_lighting || cfg.character_lighting > 0)) {
        size_t nlen = strlen(name);
        if (nlen >= 4 && _stricmp(name + nlen - 4, ".pso") == 0) {
            wchar_t wpath[MAX_PATH];
            if (MultiByteToWideChar(CP_ACP, 0, name, -1, wpath, MAX_PATH) > 0)
                lighting_note_file(wpath, !redirected);
        }
    }
    if (!redirected)
        h = real_create_file_a ? real_create_file_a(name, access, share, sa, creation, flags, tmpl) : INVALID_HANDLE_VALUE;
    if (h != INVALID_HANDLE_VALUE && name && (cheats & SCRIPT_CHEATS) &&
        (access & GENERIC_READ) && !(access & (GENERIC_WRITE | GENERIC_ALL))) {
        track_cheat_script(h, name, redirected);
    }
    return h;
}

typedef DWORD (WINAPI *GetFileAttributesA_t)(LPCSTR);
typedef HANDLE (WINAPI *FindFirstFileA_t)(LPCSTR, LPWIN32_FIND_DATAA);
static GetFileAttributesA_t real_get_file_attrs_a;
static FindFirstFileA_t real_find_first_file_a;

static DWORD WINAPI Hook_GetFileAttributesA(LPCSTR name)
{
    char alt[MAX_PATH];
    if (name && resolve_mod_override(name, alt, sizeof(alt)))
        return real_get_file_attrs_a ? real_get_file_attrs_a(alt) : INVALID_FILE_ATTRIBUTES;
    return real_get_file_attrs_a ? real_get_file_attrs_a(name) : INVALID_FILE_ATTRIBUTES;
}

static HANDLE WINAPI Hook_FindFirstFileA(LPCSTR name, LPWIN32_FIND_DATAA data)
{
    char alt[MAX_PATH];
    if (name && !strchr(name, '*') && !strchr(name, '?') && resolve_mod_override(name, alt, sizeof(alt)))
        return real_find_first_file_a ? real_find_first_file_a(alt, data) : INVALID_HANDLE_VALUE;
    return real_find_first_file_a ? real_find_first_file_a(name, data) : INVALID_HANDLE_VALUE;
}

typedef HRESULT (WINAPI *D3DXCreateTextureFromFileA_t)(IDirect3DDevice9 *, LPCSTR, IDirect3DTexture9 **);
typedef HRESULT (WINAPI *D3DXCreateTextureFromFileExA_t)(
    IDirect3DDevice9 *, LPCSTR, UINT, UINT, UINT, DWORD, D3DFORMAT, D3DPOOL,
    DWORD, DWORD, D3DCOLOR, void *, PALETTEENTRY *, IDirect3DTexture9 **);
static D3DXCreateTextureFromFileA_t real_d3dx_tex_a;
static D3DXCreateTextureFromFileExA_t real_d3dx_tex_ex_a;

static HRESULT WINAPI Hook_D3DXCreateTextureFromFileA(
    IDirect3DDevice9 *dev, LPCSTR file, IDirect3DTexture9 **out_tex)
{
    char alt[MAX_PATH];
    if (file && resolve_mod_override(file, alt, sizeof(alt))) {
        logm("d3dx redirect: %s -> %s", file, alt);
        return real_d3dx_tex_a(dev, alt, out_tex);
    }
    return real_d3dx_tex_a(dev, file, out_tex);
}

static HRESULT WINAPI Hook_D3DXCreateTextureFromFileExA(
    IDirect3DDevice9 *dev, LPCSTR file, UINT w, UINT h, UINT mips, DWORD usage,
    D3DFORMAT fmt, D3DPOOL pool, DWORD filter, DWORD mip_filter, D3DCOLOR key,
    void *info, PALETTEENTRY *pal, IDirect3DTexture9 **out_tex)
{
    char alt[MAX_PATH];
    if (file && resolve_mod_override(file, alt, sizeof(alt))) {
        logm("d3dx ex redirect: %s -> %s", file, alt);
        return real_d3dx_tex_ex_a(dev, alt, w, h, mips, usage, fmt, pool, filter, mip_filter, key, info, pal, out_tex);
    }
    return real_d3dx_tex_ex_a(dev, file, w, h, mips, usage, fmt, pool, filter, mip_filter, key, info, pal, out_tex);
}

typedef HANDLE (WINAPI *CreateFileW_t)(LPCWSTR, DWORD, DWORD, LPSECURITY_ATTRIBUTES, DWORD, DWORD, HANDLE);
static CreateFileW_t real_create_file_w;

static HANDLE WINAPI Hook_CreateFileW(
    LPCWSTR name, DWORD access, DWORD share, LPSECURITY_ATTRIBUTES sa,
    DWORD disp, DWORD flags, HANDLE tmpl)
{
    if (name && (access & GENERIC_WRITE) == 0 && (disp == OPEN_EXISTING || disp == OPEN_ALWAYS)) {
        char utf8[MAX_PATH];
        int n = WideCharToMultiByte(CP_ACP, 0, name, -1, utf8, (int)sizeof(utf8), NULL, NULL);
        if (n > 0) {
            char alt[MAX_PATH];
            if (resolve_mod_override(utf8, alt, sizeof(alt))) {
                WCHAR walt[MAX_PATH];
                if (MultiByteToWideChar(CP_ACP, 0, alt, -1, walt, MAX_PATH) > 0) {
                    logm("mod redirect W: %s -> %s", utf8, alt);
                    return real_create_file_w(walt, access, share, sa, disp, flags, tmpl);
                }
            }
        }
    }
    return real_create_file_w(name, access, share, sa, disp, flags, tmpl);
}

static void patch_mod_redirection(void)
{
    init_game_root_dir();
    if (!game_root_dir[0])
        return;
    BOOL has_mods = mods_dir[0] && GetFileAttributesA(mods_dir) != INVALID_FILE_ATTRIBUTES;
    BOOL has_script_cheats = (cheats & SCRIPT_CHEATS) != 0;
    if (!has_mods && !cfg.czech_dub && !cfg.xbox_lighting && cfg.character_lighting <= 0 && !has_script_cheats)
        return;
    real_create_file_a = (CreateFileA_t)patch_iat("kernel32.dll", "CreateFileA", Hook_CreateFileA);
    if (real_create_file_a)
        logm("mod redirect: hooked kernel32!CreateFileA (mods=%d, czech_dub=%d, lighting=%d/%d, script_cheats=%d)",
             has_mods, cfg.czech_dub, cfg.xbox_lighting, cfg.character_lighting, has_script_cheats);
    if (!has_mods && !cfg.czech_dub)
        return;

    real_create_file_w = (CreateFileW_t)patch_iat("kernel32.dll", "CreateFileW", Hook_CreateFileW);
    real_get_file_attrs_a = (GetFileAttributesA_t)patch_iat("kernel32.dll", "GetFileAttributesA", Hook_GetFileAttributesA);
    real_find_first_file_a = (FindFirstFileA_t)patch_iat("kernel32.dll", "FindFirstFileA", Hook_FindFirstFileA);
    if (!has_mods)
        return;

    static const char *const d3dx_dlls[] = {
        "d3dx9_43.dll", "d3dx9_36.dll", "d3dx9_30.dll", "d3dx9_29.dll", "d3dx9_28.dll", "d3dx9_27.dll", "d3dx9_26.dll"
    };
    for (size_t i = 0; i < sizeof(d3dx_dlls) / sizeof(d3dx_dlls[0]); i++) {
        if (!real_d3dx_tex_a) {
            void *orig = patch_iat(d3dx_dlls[i], "D3DXCreateTextureFromFileA", Hook_D3DXCreateTextureFromFileA);
            if (orig) {
                real_d3dx_tex_a = (D3DXCreateTextureFromFileA_t)orig;
                logm("mod redirect: hooked %s!D3DXCreateTextureFromFileA", d3dx_dlls[i]);
            }
        }
        if (!real_d3dx_tex_ex_a) {
            void *orig = patch_iat(d3dx_dlls[i], "D3DXCreateTextureFromFileExA", Hook_D3DXCreateTextureFromFileExA);
            if (orig) {
                real_d3dx_tex_ex_a = (D3DXCreateTextureFromFileExA_t)orig;
                logm("mod redirect: hooked %s!D3DXCreateTextureFromFileExA", d3dx_dlls[i]);
            }
        }
    }
}

/* ---- #58: Minimal crash report / minidump registration ---- */

typedef BOOL (WINAPI *MiniDumpWriteDump_t)(
    HANDLE, DWORD, HANDLE, int, const void *, const void *, const void *);

static LONG WINAPI CoCHD_UnhandledExceptionFilter(EXCEPTION_POINTERS *info)
{
    if (!info || !log_path[0])
        return EXCEPTION_CONTINUE_SEARCH;
    char report[MAX_PATH];
    snprintf(report, sizeof(report), "%s", log_path);
    char *dot = strrchr(report, '.');
    if (dot)
        snprintf(dot, sizeof(report) - (size_t)(dot - report), ".crash.txt");
    FILE *f = fopen(report, "wb");
    if (f) {
        fprintf(f, "DCoTE Launcher crash report\r\n");
        if (info->ExceptionRecord) {
            fprintf(f, "ExceptionCode: 0x%08lX\r\n", (unsigned long)info->ExceptionRecord->ExceptionCode);
            fprintf(f, "ExceptionAddress: 0x%p\r\n", info->ExceptionRecord->ExceptionAddress);
        }
        fclose(f);
    }
    if (GetPrivateProfileIntA("Debug", "CrashDump", 0, ini_path) != 0) {
        HMODULE dbg = LoadLibraryA("dbghelp.dll");
        if (dbg) {
            MiniDumpWriteDump_t write_dump = (MiniDumpWriteDump_t)GetProcAddress(dbg, "MiniDumpWriteDump");
            if (write_dump) {
                char dmp[MAX_PATH];
                snprintf(dmp, sizeof(dmp), "%s", log_path);
                char *dd = strrchr(dmp, '.');
                if (dd)
                    snprintf(dd, sizeof(dmp) - (size_t)(dd - dmp), ".dmp");
                HANDLE h = CreateFileA(dmp, GENERIC_WRITE, 0, NULL, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
                if (h != INVALID_HANDLE_VALUE) {
                    struct { DWORD ThreadId; EXCEPTION_POINTERS *ExceptionPointers; BOOL ClientPointers; } mei;
                    mei.ThreadId = GetCurrentThreadId();
                    mei.ExceptionPointers = info;
                    mei.ClientPointers = FALSE;
                    write_dump(GetCurrentProcess(), GetCurrentProcessId(), h, 0, &mei, NULL, NULL);
                    CloseHandle(h);
                }
            }
            FreeLibrary(dbg);
        }
    }
    return EXCEPTION_CONTINUE_SEARCH;
}

static void init_crash_handler(void)
{
    if (GetPrivateProfileIntA("Debug", "CrashReport", 1, ini_path) != 0 ||
        GetPrivateProfileIntA("Debug", "CrashDump", 0, ini_path) != 0) {
        SetUnhandledExceptionFilter(CoCHD_UnhandledExceptionFilter);
        logm("crash report: handler installed");
    }
}

/* ---- #57: Save notice placement (adapted from CoCFix MIT) ---- */

typedef void (__fastcall *OpenSaveNotice_t)(void *, void *, int);
static OpenSaveNotice_t real_open_save_notice;

static void __fastcall Hook_OpenSaveNotice(void *dialog, void *edx, int config)
{
    if (cfg.save_notice_placement && dialog) {
        BYTE *fields = (BYTE *)dialog;
        int text_id = *(int *)(fields + 0xAFC);
        if (text_id == 0xF94 || text_id == 0xF95 || text_id == 0xF9D || text_id == 0xFA1) {
            BYTE *menu = *(BYTE **)(uintptr_t)0x6C8590;
            float top = 0.80f;
            if (menu && !IsBadReadPtr(menu + 0x240, 0x1C)) {
                float below = *(float *)(menu + 0x258) + 0.04f;
                float header = *(float *)(menu + 0x240);
                if (below > 0.85f)
                    top = (header >= 0.14f && header <= 1.0f) ? (header - 0.12f) : 0.85f;
                else if (below > top)
                    top = below;
            }
            *(float *)(fields + 0x8D8) = top;
        }
    }
    if (real_open_save_notice)
        real_open_save_notice(dialog, edx, config);
}

static void patch_save_notice(void)
{
    static const BYTE entry[] = { 0x81, 0xEC, 0x0C, 0x02, 0x00, 0x00 };
    if (!cfg.save_notice_placement || IsBadReadPtr((const void *)(uintptr_t)0x6C8590, sizeof(void *)))
        return;
    real_open_save_notice = (OpenSaveNotice_t)install_detour(0x41F5D0, entry, sizeof(entry), Hook_OpenSaveNotice);
    if (real_open_save_notice)
        logm("save_notice: installed");
}

/* ---- #57: Allow skipping legal.xmv when AllowLegalSkip=1 ---- */

static void patch_legal_skip(void)
{
    if (!cfg.allow_legal_skip)
        return;
    static const char *const langs[] = { "", "_french", "_german" };
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    if (!base)
        return;
    IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)base;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE)
        return;
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE)
        return;
    DWORD size = nt->OptionalHeader.SizeOfImage;
    BYTE *end = base + size;
    for (size_t l = 0; l < sizeof(langs) / sizeof(langs[0]); l++) {
        char needle[64], repl[64];
        snprintf(needle, sizeof(needle), "<VideoNoSkip>legal%s.xmv</VideoNoSkip>", langs[l]);
        snprintf(repl, sizeof(repl), "<Video>legal%s.xmv</Video>", langs[l]);
        SIZE_T nlen = strlen(needle);
        SIZE_T rlen = strlen(repl);
        char padded[64];
        memcpy(padded, repl, rlen);
        SIZE_T pad = nlen - rlen;
        memset(padded + rlen, ' ', pad);
        if (pad >= 7) {
            memcpy(padded + rlen, "<!--", 4);
            memcpy(padded + nlen - 3, "-->", 3);
        }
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
                    if (q[0] == '<' && memcmp(q, needle, nlen) == 0) {
                        write_code((void *)q, padded, nlen);
                        logm("legal_skip: made legal%s.xmv skippable", langs[l]);
                        q += nlen - 1;
                    }
                }
            }
            p = region_end;
        }
    }
}

/* ---- #58: FMOD audio output profile (Headphones stereo / Surround 5.1) ---- */

typedef int (WINAPI *FMOD_System_Init_t)(void *, int, unsigned, void *);
typedef int (WINAPI *FMOD_SetSpeakerMode_t)(void *, int);
typedef int (WINAPI *FMOD_GetVersion_t)(void *, unsigned *);
typedef int (WINAPI *FMOD_Close_t)(void *);
typedef int (WINAPI *FMOD_GetSoftwareFormat_t)(void *, int *, int *, int *, int *, int *, int *);
static FMOD_System_Init_t real_fmod_init;

static int WINAPI Hook_FMOD_System_Init(void *sys, int channels, unsigned flags, void *extra)
{
    HMODULE fm = GetModuleHandleA("fmodex.dll");
    FMOD_GetSoftwareFormat_t get_fmt = fm ? (FMOD_GetSoftwareFormat_t)GetProcAddress(fm, "FMOD_System_GetSoftwareFormat") : NULL;
    FMOD_GetVersion_t get_ver = fm ? (FMOD_GetVersion_t)GetProcAddress(fm, "FMOD_System_GetVersion") : NULL;
    unsigned ver = 0;
    if (get_ver && sys)
        get_ver(sys, &ver);
    if (cfg.audio_trace)
        logm("audio trace: FMOD_System_Init(channels=%d, flags=0x%X, ver=0x%08X, headphones=%d, surround=%d)",
             channels, flags, ver, cfg.headphones, cfg.surround);
    if (fm && sys && (cfg.headphones || cfg.surround)) {
        FMOD_SetSpeakerMode_t set_mode = (FMOD_SetSpeakerMode_t)GetProcAddress(fm, "FMOD_System_SetSpeakerMode");
        FMOD_Close_t close_audio = (FMOD_Close_t)GetProcAddress(fm, "FMOD_System_Close");
        if (set_mode && ver == 0x00040105) {
            if (cfg.headphones) {
                set_mode(sys, 2); /* FMOD_SPEAKERMODE_STEREO */
                int rc = real_fmod_init(sys, channels, flags, extra);
                logm("audio: requested headphone stereo mode (rc=%d)", rc);
                return rc;
            }
            if (cfg.surround && set_mode(sys, 4) == 0) { /* FMOD_SPEAKERMODE_5POINT1 */
                int rc = real_fmod_init(sys, channels, flags, extra);
                int out_ch = 0, out_rate = 0;
                if (rc == 0 && get_fmt && get_fmt(sys, &out_rate, NULL, &out_ch, NULL, NULL, NULL) == 0 && out_ch == 6) {
                    logm("audio: 5.1 surround active (rate=%d, channels=%d)", out_rate, out_ch);
                    return 0;
                }
                if (rc == 0 && close_audio)
                    close_audio(sys);
                set_mode(sys, 2);
                logm("audio: 5.1 fallback to stereo");
            }
        }
    }
    int rc = real_fmod_init ? real_fmod_init(sys, channels, flags, extra) : -1;
    if (cfg.audio_trace && rc == 0 && get_fmt && sys) {
        int out_rate = 0, out_ch = 0, out_max = 0;
        if (get_fmt(sys, &out_rate, NULL, &out_ch, &out_max, NULL, NULL) == 0)
            logm("audio trace: active format rate=%d out_channels=%d max_input=%d", out_rate, out_ch, out_max);
    }
    return rc;
}

static void patch_audio_profile(void)
{
    if (!cfg.headphones && !cfg.surround && !cfg.audio_trace)
        return;
    void *orig = patch_iat("fmodex.dll", "FMOD_System_Init", Hook_FMOD_System_Init);
    if (orig) {
        real_fmod_init = (FMOD_System_Init_t)orig;
        logm("audio: hooked fmodex!FMOD_System_Init (headphones=%d, surround=%d, trace=%d)",
             cfg.headphones, cfg.surround, cfg.audio_trace);
    }
}
