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
    return EXCEPTION_CONTINUE_SEARCH;
}

static void init_crash_handler(void)
{
    if (GetPrivateProfileIntA("Debug", "CrashReport", 1, ini_path) != 0) {
        SetUnhandledExceptionFilter(CoCHD_UnhandledExceptionFilter);
        logm("crash report: handler installed");
    }
}
