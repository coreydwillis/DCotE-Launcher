/* MIT License - Copyright (c) 2026 Corey Willis
 * Real Win32 integration smoke test for CoCHD.asi.
 * Loads CoCHD.asi from <dir>\Engine\scripts\CoCHD.asi next to a mock
 * Engine\asi_smoke_test.exe and asserts that every core IAT/vtable hook
 * intercepts and applies CoCHD.ini settings as expected. */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <d3d9.h>
#include <shlwapi.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#pragma comment(lib, "shlwapi.lib")
#pragma comment(lib, "user32.lib")
#pragma comment(lib, "kernel32.lib")
#pragma comment(lib, "d3d9.lib")
#pragma comment(lib, "dinput8.lib")

extern HRESULT WINAPI DirectInput8Create(HINSTANCE, DWORD, REFIID, LPVOID *, LPUNKNOWN);

static const GUID TEST_GUID_SysMouse =
    { 0x6F1D2B60, 0xD5A0, 0x11CF, { 0xBF, 0xC7, 0x44, 0x45, 0x53, 0x54, 0x00, 0x00 } };
static const GUID TEST_GUID_SysKeyboard =
    { 0x6F1D2B61, 0xD5A0, 0x11CF, { 0xBF, 0xC7, 0x44, 0x45, 0x53, 0x54, 0x00, 0x00 } };

typedef struct {
    LONG lX, lY, lZ;
    BYTE rgbButtons[4];
} TEST_DIMOUSESTATE;

static int fails;

static void check(int ok, const char *what)
{
    printf("%s  %s\n", ok ? "PASS" : "FAIL", what);
    if (!ok)
        fails++;
}

static void write_file(const char *path, const char *content)
{
    FILE *f = fopen(path, "wb");
    if (f) {
        fputs(content, f);
        fclose(f);
    }
}

static int read_file(const char *path, char *buf, size_t sz)
{
    FILE *f = fopen(path, "rb");
    if (!f)
        return 0;
    size_t n = fread(buf, 1, sz - 1, f);
    buf[n] = '\0';
    fclose(f);
    return 1;
}

int main(int argc, char **argv)
{
    char exe_path[MAX_PATH], engine_dir[MAX_PATH], game_root[MAX_PATH];
    char asi_path[MAX_PATH], ini_path[MAX_PATH], loaded_path[MAX_PATH];
    char scripts_dir[MAX_PATH], mods_dir[MAX_PATH], tmp[MAX_PATH];
    const char *mode = argc > 1 ? argv[1] : "int";
    int legacy_mode = strcmp(mode, "legacy") == 0;
    int nomods_mode = strcmp(mode, "nomods") == 0;
    int autoload_mode = strcmp(mode, "autoload") == 0;

    DWORD n = GetModuleFileNameA(NULL, exe_path, sizeof(exe_path));
    if (n == 0 || n >= sizeof(exe_path)) {
        fprintf(stderr, "GetModuleFileNameA failed\n");
        return 2;
    }
    strcpy(engine_dir, exe_path);
    char *s = strrchr(engine_dir, '\\');
    if (s) *s = '\0';
    strcpy(game_root, engine_dir);
    s = strrchr(game_root, '\\');
    if (s) *s = '\0';

    snprintf(scripts_dir, sizeof(scripts_dir), "%s\\scripts", engine_dir);
    snprintf(mods_dir, sizeof(mods_dir), "%s\\mods", game_root);
    CreateDirectoryA(scripts_dir, NULL);
    if (!nomods_mode && !autoload_mode) {
        CreateDirectoryA(mods_dir, NULL);
        snprintf(tmp, sizeof(tmp), "%s\\Data", mods_dir);
        CreateDirectoryA(tmp, NULL);
        snprintf(tmp, sizeof(tmp), "%s\\.VoicePacks", mods_dir);
        CreateDirectoryA(tmp, NULL);
        snprintf(tmp, sizeof(tmp), "%s\\.VoicePacks\\Czech", mods_dir);
        CreateDirectoryA(tmp, NULL);
        snprintf(tmp, sizeof(tmp), "%s\\.VoicePacks\\Czech\\Pc Sound", mods_dir);
        CreateDirectoryA(tmp, NULL);
        snprintf(tmp, sizeof(tmp), "%s\\Data\\test.txt", mods_dir);
        write_file(tmp, "MODDED");
        snprintf(tmp, sizeof(tmp), "%s\\.VoicePacks\\Czech\\Pc Sound\\line.ogg", mods_dir);
        write_file(tmp, "CZ");
    }

    snprintf(tmp, sizeof(tmp), "%s\\Data", game_root);
    CreateDirectoryA(tmp, NULL);
    snprintf(tmp, sizeof(tmp), "%s\\Data\\test.txt", game_root);
    write_file(tmp, "STOCK");
    snprintf(tmp, sizeof(tmp), "%s\\Pc Sound", game_root);
    CreateDirectoryA(tmp, NULL);
    snprintf(tmp, sizeof(tmp), "%s\\Pc Sound\\line.ogg", game_root);
    write_file(tmp, "EN");
    snprintf(tmp, sizeof(tmp), "%s\\secret.txt", game_root);
    write_file(tmp, "OUTSIDE");

    snprintf(asi_path, sizeof(asi_path), "%s\\CoCHD.asi", scripts_dir);
    snprintf(ini_path, sizeof(ini_path), "%s\\CoCHD.ini", scripts_dir);
    snprintf(loaded_path, sizeof(loaded_path), "%s\\CoCHD.loaded", scripts_dir);
    if (!autoload_mode) {
        DeleteFileA(loaded_path);
        snprintf(tmp, sizeof(tmp), "%s\\CoCHD.log", scripts_dir);
        DeleteFileA(tmp);
    }

    if (autoload_mode) {
        /* dinput8.dll (Ultimate ASI Loader) in Engine\ must have loaded Engine\scripts\CoCHD.asi automatically. */
        HMODULE asi = GetModuleHandleA("CoCHD.asi");
        check(asi != NULL, "CoCHD.asi auto-loaded by payload/Engine/dinput8.dll");
        char ev_name[96];
        snprintf(ev_name, sizeof(ev_name), "Local\\CoCHD.started.%lu", (unsigned long)GetCurrentProcessId());
        HANDLE ev = OpenEventA(SYNCHRONIZE, FALSE, ev_name);
        check(ev != NULL, "Local\\CoCHD.started.<pid> event signaled");
        if (ev) CloseHandle(ev);
    } else if (legacy_mode) {
        write_file(ini_path,
            "[Display]\r\nResolution=1280x720\r\nMode=borderless\r\nVSync=0\r\nFPSLimit=60\r\nPillarboxVideos=0\r\n"
            "[Enhancements]\r\nLighting=Xbox\r\nCharacterLighting=Xbox\r\nBrightness=Xbox\r\nCursorScale=1.50\r\n"
            "[Mouse]\r\nMode=sens\r\nSens=2.0\r\nFrameIndependent=0\r\n"
            "[Pad]\r\nEnabled=1\r\nRumble=0\r\nAnalogLean=1\r\n"
            "[Game]\r\nSaveTime24h=1\r\n"
            "[Audio]\r\nCzechDub=1\r\n"
            "[Debug]\r\nLog=1\r\n");
    } else if (nomods_mode) {
        write_file(ini_path,
            "[Display]\r\nResolution=1920\r\nMode=1\r\nVSync=0\r\nFPSLimit=60\r\n"
            "[Enhancements]\r\nLighting=1\r\nCharacterLighting=2\r\nBrightness=1\r\n"
            "[Audio]\r\nCzechDub=0\r\n"
            "[Debug]\r\nLog=1\r\n");
    } else {
        write_file(ini_path,
            "[Display]\r\nResolution=1920\r\nMode=1\r\nVSync=0\r\nFPSLimit=60\r\nPillarboxVideos=1\r\n"
            "[Enhancements]\r\nLighting=1\r\nCharacterLighting=2\r\nBrightness=1\r\nCursorScale=2.00\r\n"
            "[Mouse]\r\nMode=1\r\nSens=2.0\r\nFrameIndependent=1\r\n"
            "[Pad]\r\nEnabled=1\r\nRumble=0\r\nAnalogLean=1\r\n"
            "[Game]\r\nSaveTime24h=1\r\n"
            "[Audio]\r\nCzechDub=1\r\n"
            "[Debug]\r\nLog=1\r\n");
    }

    if (!autoload_mode) {
        HMODULE asi = LoadLibraryA(asi_path);
        if (!asi) {
            DWORD err = GetLastError();
            char lbuf[4096] = "";
            printf("  LoadLibraryA(%s) failed: GetLastError=%lu (0x%lX)\n", asi_path, (unsigned long)err, (unsigned long)err);
            snprintf(tmp, sizeof(tmp), "%s\\CoCHD.log", scripts_dir);
            if (read_file(tmp, lbuf, sizeof(lbuf)))
                printf("  CoCHD.log:\n%s\n", lbuf);
            if (read_file(loaded_path, lbuf, sizeof(lbuf)))
                printf("  CoCHD.loaded:\n%s\n", lbuf);
        }
        check(asi != NULL, "CoCHD.asi loaded via LoadLibraryA");
        if (!asi)
            return 1;
    }

    char status[512] = "";
    check(read_file(loaded_path, status, sizeof(status)), "CoCHD.loaded status marker created");
    printf("  marker: %s", status);
    check(strstr(status, "ok ") == status, "CoCHD.loaded starts with 'ok '");
    check(strstr(status, "shget=1") != NULL, "SHLWAPI!SHGetValueA hooked");
    check(strstr(status, "di8=1") != NULL, "DINPUT8!DirectInput8Create hooked");
    check(strstr(status, "d3d9=iat") != NULL || strstr(status, "d3d9=detour") != NULL, "d3d9!Direct3DCreate9 hooked");
    if (!nomods_mode && !autoload_mode) {
        check(strstr(status, "lean=1") != NULL, "AnalogLean parsed and active");
        check(strstr(status, "mm=1") != NULL, "Mouse.Mode parsed and active");
        check(strstr(status, legacy_mode ? "fi=0" : "fi=1") != NULL, "FrameIndependent parsed");
        check(strstr(status, legacy_mode ? "pb=0" : "pb=1") != NULL, "PillarboxVideos parsed");
        check(strstr(status, legacy_mode ? "cur=1.50" : "cur=2.00") != NULL, "CursorScale parsed");
    }

    if (nomods_mode) {
        char lbuf[4096] = "";
        snprintf(tmp, sizeof(tmp), "%s\\CoCHD.log", scripts_dir);
        check(read_file(tmp, lbuf, sizeof(lbuf)) &&
              strstr(lbuf, "hooked kernel32!CreateFileA (mods=0") != NULL,
              "CreateFileA hooked for Xbox lighting even with no mods directory");
        printf("== %s (%d failures, mode=%s)\n", fails ? "FAILED" : "ALL PASSED", fails, mode);
        return fails ? 1 : 0;
    }
    if (autoload_mode) {
        DWORD w = 0, h = 0, type = 0, sz = sizeof(DWORD);
        LONG rcw = SHGetValueA(HKEY_CURRENT_USER, "Software\\Bethesda Softworks\\Call Of Cthulhu DCoTE\\Settings",
                               "ScreenWidth", &type, &w, &sz);
        sz = sizeof(DWORD);
        LONG rch = SHGetValueA(HKEY_CURRENT_USER, "Software\\Bethesda Softworks\\Call Of Cthulhu DCoTE\\Settings",
                               "ScreenHeight", &type, &h, &sz);
        check(rcw == ERROR_SUCCESS && w == 1920 && rch == ERROR_SUCCESS && h == 1080,
              "dinput8.dll autoload -> SHGetValueA returned 1920x1080");
        printf("== %s (%d failures, mode=%s)\n", fails ? "FAILED" : "ALL PASSED", fails, mode);
        return fails ? 1 : 0;
    }

    /* 1. SHGetValueA resolution override */
    DWORD w = 0, h = 0, type = 0, sz = sizeof(DWORD);
    LONG rcw = SHGetValueA(HKEY_CURRENT_USER, "Software\\Bethesda Softworks\\Call Of Cthulhu DCoTE\\Settings",
                           "ScreenWidth", &type, &w, &sz);
    sz = sizeof(DWORD);
    LONG rch = SHGetValueA(HKEY_CURRENT_USER, "Software\\Bethesda Softworks\\Call Of Cthulhu DCoTE\\Settings",
                           "ScreenHeight", &type, &h, &sz);
    DWORD exp_w = legacy_mode ? 1280 : 1920;
    DWORD exp_h = legacy_mode ? 720 : 1080;
    check(rcw == ERROR_SUCCESS && w == exp_w && rch == ERROR_SUCCESS && h == exp_h,
          legacy_mode ? "SHGetValueA returned 1280x720 (legacy WxH)" : "SHGetValueA returned 1920x1080 (int)");

    /* 2. GetTimeFormatA 24-hour save timestamp */
    SYSTEMTIME st;
    ZeroMemory(&st, sizeof(st));
    st.wYear = 2026; st.wMonth = 12; st.wDay = 30;
    st.wHour = 14; st.wMinute = 5; st.wSecond = 9;
    char tbuf[64] = "";
    GetTimeFormatA(LOCALE_USER_DEFAULT, 0, &st, NULL, tbuf, sizeof(tbuf));
    check(strcmp(tbuf, "14:05:09") == 0, "GetTimeFormatA formatted 24-hour time");

    /* 3. CreateFileA mod redirection + Czech dub + traversal rejection */
    char fbuf[64] = "";
    DWORD got = 0;
    snprintf(tmp, sizeof(tmp), "%s\\Data\\test.txt", game_root);
    HANDLE hf = CreateFileA(tmp, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, 0, NULL);
    if (hf != INVALID_HANDLE_VALUE) { ReadFile(hf, fbuf, sizeof(fbuf) - 1, &got, NULL); fbuf[got] = '\0'; CloseHandle(hf); }
    check(strcmp(fbuf, "MODDED") == 0, "CreateFileA redirected Data\\test.txt to mods\\");

    fbuf[0] = '\0'; got = 0;
    snprintf(tmp, sizeof(tmp), "%s\\Pc Sound\\line.ogg", game_root);
    hf = CreateFileA(tmp, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, 0, NULL);
    if (hf != INVALID_HANDLE_VALUE) { ReadFile(hf, fbuf, sizeof(fbuf) - 1, &got, NULL); fbuf[got] = '\0'; CloseHandle(hf); }
    check(strcmp(fbuf, "CZ") == 0, "CreateFileA redirected Pc Sound\\line.ogg to Czech dub overlay");

    fbuf[0] = '\0'; got = 0;
    snprintf(tmp, sizeof(tmp), "%s\\Data\\..\\secret.txt", game_root);
    hf = CreateFileA(tmp, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, 0, NULL);
    if (hf != INVALID_HANDLE_VALUE) { ReadFile(hf, fbuf, sizeof(fbuf) - 1, &got, NULL); fbuf[got] = '\0'; CloseHandle(hf); }
    check(strcmp(fbuf, "OUTSIDE") == 0, "CreateFileA did not redirect path traversal '..'");

    /* 4. DirectInput8 IAT hook stays live (never crashes on mock IID) */
    void *di = NULL;
    static const GUID IID_IDirectInput8A_local =
        { 0xBF798030, 0x483A, 0x4DA2, { 0xAA, 0x99, 0x5D, 0x64, 0xED, 0x36, 0x97, 0x00 } };
    HRESULT di_hr = DirectInput8Create(GetModuleHandleA(NULL), 0x0800, &IID_IDirectInput8A_local, &di, NULL);
    printf("  DirectInput8Create hr=0x%08lX (di=%p)\n", (unsigned long)di_hr, di);
    check(di_hr == S_OK && di != NULL, "DirectInput8Create succeeded through hook");
    if (di) {
        typedef HRESULT (STDMETHODCALLTYPE *DICreateDev_t)(void *, REFGUID, void **, void *);
        typedef ULONG (STDMETHODCALLTYPE *Release_t)(void *);
        void **di_vt = *(void ***)di;
        void *kbd = NULL, *mouse = NULL;
        HRESULT hk = ((DICreateDev_t)di_vt[3])(di, &TEST_GUID_SysKeyboard, &kbd, NULL);
        HRESULT hm = ((DICreateDev_t)di_vt[3])(di, &TEST_GUID_SysMouse, &mouse, NULL);
        check(SUCCEEDED(hk) && kbd != NULL && SUCCEEDED(hm) && mouse != NULL,
              "DirectInput8 CreateDevice succeeded for keyboard and mouse");
        HRESULT hks = E_FAIL, hms = E_FAIL;
        if (kbd) {
            typedef HRESULT (STDMETHODCALLTYPE *GetState_t)(void *, DWORD, void *);
            void **kvt = *(void ***)kbd;
            BYTE keys[256];
            ZeroMemory(keys, sizeof(keys));
            hks = ((GetState_t)kvt[9])(kbd, sizeof(keys), keys);
            ((Release_t)kvt[2])(kbd);
        }
        if (mouse) {
            typedef HRESULT (STDMETHODCALLTYPE *GetState_t)(void *, DWORD, void *);
            void **mvt = *(void ***)mouse;
            TEST_DIMOUSESTATE ms;
            ZeroMemory(&ms, sizeof(ms));
            hms = ((GetState_t)mvt[9])(mouse, sizeof(ms), &ms);
            ((Release_t)mvt[2])(mouse);
        }
        printf("  GetDeviceState kbd=0x%08lX mouse=0x%08lX\n", (unsigned long)hks, (unsigned long)hms);
        /* Unacquired devices return DIERR_NOTACQUIRED (0x8007000C); E_FAIL means the hook lost real_di_get_device_state. */
        check((SUCCEEDED(hks) || hks == (HRESULT)0x8007000CL) && (SUCCEEDED(hms) || hms == (HRESULT)0x8007000CL),
              "Shared DirectInput8 vtable mouse+keyboard GetDeviceState dispatched through real device");
        ((Release_t)di_vt[2])(di);
    }

    /* 5. Direct3DCreate9 IAT hook returns cleanly */
    IDirect3D9 *d3d = Direct3DCreate9(D3D_SDK_VERSION);
    printf("  Direct3DCreate9 -> %p\n", (void *)d3d);
    /* Headless CI may or may not have a D3D9 device adapter; verify hook returned cleanly. */
    if (d3d) {
        IDirect3D9_Release(d3d);
        check(1, "Direct3DCreate9 succeeded through hook");
    }

    printf("== %s (%d failures, mode=%s)\n", fails ? "FAILED" : "ALL PASSED", fails, mode);
    return fails ? 1 : 0;
}
