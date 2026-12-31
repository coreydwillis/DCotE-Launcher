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

static DWORD WINAPI Hook_XInputGetState(DWORD idx, XINPUT_STATE *state)
{
    if (!state)
        return ERROR_INVALID_PARAMETER;
    DWORD res = real_iat_xinput_get ? real_iat_xinput_get(idx, state) : ERROR_DEVICE_NOT_CONNECTED;
    if (res != ERROR_SUCCESS && idx == 0 && cfg.pad)
        res = sony_pad_poll(state);
    if (res == ERROR_SUCCESS && cfg.pad) {
        if (cfg.deadzone > 0.0 && cfg.deadzone < 0.8) {
            state->Gamepad.sThumbLX = apply_stick_deadzone(state->Gamepad.sThumbLX, cfg.deadzone);
            state->Gamepad.sThumbLY = apply_stick_deadzone(state->Gamepad.sThumbLY, cfg.deadzone);
            state->Gamepad.sThumbRX = apply_stick_deadzone(state->Gamepad.sThumbRX, cfg.deadzone);
            state->Gamepad.sThumbRY = apply_stick_deadzone(state->Gamepad.sThumbRY, cfg.deadzone);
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

static HANDLE WINAPI Hook_CreateFileA(
    LPCSTR name, DWORD access, DWORD share, LPSECURITY_ATTRIBUTES sa,
    DWORD creation, DWORD flags, HANDLE tmpl)
{
    if (real_create_file_a && name && mods_dir[0] && game_root_dir[0] &&
        access == GENERIC_READ && creation == OPEN_EXISTING) {
        size_t root_len = strlen(game_root_dir);
        if (_strnicmp(name, game_root_dir, root_len) == 0) {
            const char *rel = name + root_len;
            if (rel[0] && _strnicmp(rel, "mods\\", 5) != 0 && _strnicmp(rel, "Engine\\", 7) != 0) {
                char alt[MAX_PATH];
                int len = snprintf(alt, sizeof(alt), "%s\\%s", mods_dir, rel);
                if (len > 0 && (size_t)len < sizeof(alt) && GetFileAttributesA(alt) != INVALID_FILE_ATTRIBUTES) {
                    logm("mod redirect: %s -> %s", rel, alt);
                    return real_create_file_a(alt, access, share, sa, creation, flags, tmpl);
                }
            }
        }
    }
    return real_create_file_a ? real_create_file_a(name, access, share, sa, creation, flags, tmpl) : INVALID_HANDLE_VALUE;
}

static void patch_mod_redirection(void)
{
    init_game_root_dir();
    if (!mods_dir[0] || !game_root_dir[0])
        return;
    if (GetFileAttributesA(mods_dir) == INVALID_FILE_ATTRIBUTES)
        return;
    real_create_file_a = (CreateFileA_t)patch_iat("kernel32.dll", "CreateFileA", Hook_CreateFileA);
    if (real_create_file_a)
        logm("mod redirect: hooked kernel32!CreateFileA (mods=%s)", mods_dir);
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
    static const char needle[] = "<VideoNoSkip>legal.xmv</VideoNoSkip>";
    static const char repl[] = "<Video>legal.xmv</Video>";
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    if (!base)
        return;
    IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)base;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE)
        return;
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE)
        return;
    SIZE_T nlen = sizeof(needle) - 1;
    DWORD size = nt->OptionalHeader.SizeOfImage;
    for (DWORD i = 0; i + nlen < size; i++) {
        if (memcmp(base + i, needle, nlen) == 0) {
            char padded[sizeof(needle) - 1];
            memset(padded, ' ', nlen);
            memcpy(padded, repl, sizeof(repl) - 1);
            write_code((DWORD)(uintptr_t)(base + i), padded, nlen);
            logm("legal_skip: made legal.xmv skippable");
            return;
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
    if (fm && sys && (cfg.headphones || cfg.surround)) {
        FMOD_SetSpeakerMode_t set_mode = (FMOD_SetSpeakerMode_t)GetProcAddress(fm, "FMOD_System_SetSpeakerMode");
        FMOD_GetVersion_t get_ver = (FMOD_GetVersion_t)GetProcAddress(fm, "FMOD_System_GetVersion");
        FMOD_Close_t close_audio = (FMOD_Close_t)GetProcAddress(fm, "FMOD_System_Close");
        FMOD_GetSoftwareFormat_t get_fmt = (FMOD_GetSoftwareFormat_t)GetProcAddress(fm, "FMOD_System_GetSoftwareFormat");
        unsigned ver = 0;
        if (set_mode && get_ver && get_ver(sys, &ver) == 0 && ver == 0x00040105) {
            if (cfg.headphones) {
                set_mode(sys, 2); /* FMOD_SPEAKERMODE_STEREO */
                logm("audio: requested headphone stereo mode");
                return real_fmod_init(sys, channels, flags, extra);
            }
            if (cfg.surround && set_mode(sys, 4) == 0) { /* FMOD_SPEAKERMODE_5POINT1 */
                int rc = real_fmod_init(sys, channels, flags, extra);
                int out_ch = 0;
                if (rc == 0 && get_fmt && get_fmt(sys, NULL, NULL, &out_ch, NULL, NULL, NULL) == 0 && out_ch == 6) {
                    logm("audio: 5.1 surround active");
                    return 0;
                }
                if (rc == 0 && close_audio)
                    close_audio(sys);
                set_mode(sys, 2);
                logm("audio: 5.1 fallback to stereo");
            }
        }
    }
    return real_fmod_init ? real_fmod_init(sys, channels, flags, extra) : -1;
}

static void patch_audio_profile(void)
{
    if (!cfg.headphones && !cfg.surround)
        return;
    void *orig = patch_iat("fmodex.dll", "FMOD_System_Init", Hook_FMOD_System_Init);
    if (orig) {
        real_fmod_init = (FMOD_System_Init_t)orig;
        logm("audio: hooked fmodex!FMOD_System_Init (headphones=%d, surround=%d)", cfg.headphones, cfg.surround);
    }
}
