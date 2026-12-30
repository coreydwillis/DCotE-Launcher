/* A stand-in for CoCMainWin32.exe, for tests/first_start_test.ps1 (#184): a 32-bit program that imports
 * DirectInput8Create from dinput8.dll, as the game does, so the Ultimate ASI Loader in Engine\dinput8.dll loads
 * Engine\scripts\*.asi into it. It writes Engine\stub-report.txt: where dinput8.dll came from and whether
 * CoCHD.asi was loaded. With -window it shows a window for a few seconds, as the launcher waits for one.
 * first_start_sigs.h (made by the test) holds the code patterns the setup's check looks for. */
#define DIRECTINPUT_VERSION 0x0800
#include <windows.h>
#include <dinput.h>
#include <stdio.h>
#include <string.h>
#include "first_start_sigs.h"

#pragma comment(lib, "dinput8.lib")
#pragma comment(lib, "user32.lib")

static const GUID iid_input8 = {0xBF798030, 0x483A, 0x4DA2, {0xAA, 0x99, 0x5D, 0x64, 0xED, 0x36, 0x97, 0x00}};
volatile const unsigned char *keep_sigs = stub_sigs;

/* CoCHD.asi's markers for the launcher (mark_running in src/asi/cochd.c) */
static const char *marked(const char *what)
{
    char name[64];
    HANDLE h;
    sprintf(name, "Local\\CoCHD.%s.%lu", what, (unsigned long)GetCurrentProcessId());
    h = OpenEventA(SYNCHRONIZE, FALSE, name);
    if (!h)
        return "no";
    CloseHandle(h);
    return "yes";
}

static void path_of(const char *module, char *out, DWORD size)
{
    HMODULE m = GetModuleHandleA(module);
    if (!m || !GetModuleFileNameA(m, out, size))
        lstrcpynA(out, "not loaded", size);
}

int WINAPI WinMain(HINSTANCE inst, HINSTANCE prev, LPSTR cmd, int show)
{
    char exe[MAX_PATH], report[MAX_PATH], input[MAX_PATH], hook[MAX_PATH], *slash;
    STARTUPINFOA si;
    FILE *f;
    (void)prev;
    (void)show;
    GetStartupInfoA(&si);
    if (si.cb == 1) {   /* never: keeps the import of DirectInput8Create */
        void *di = NULL;
        DirectInput8Create(inst, DIRECTINPUT_VERSION, &iid_input8, &di, NULL);
    }
    GetModuleFileNameA(NULL, exe, MAX_PATH);
    lstrcpynA(report, exe, MAX_PATH);
    slash = strrchr(report, '\\');
    lstrcpyA(slash ? slash + 1 : report, "stub-report.txt");
    path_of("dinput8.dll", input, MAX_PATH);
    path_of("CoCHD.asi", hook, MAX_PATH);
    f = fopen(report, "w");
    if (f) {
        fprintf(f, "dinput8=%s\nhook=%s\nloaded=%s\nstarted=%s\nsigs=%u\n", input, hook, marked("loaded"), marked("started"),
                (unsigned)keep_sigs[0]);
        fclose(f);
    }
    if (strstr(cmd, "-window")) {
        HWND w = CreateWindowA("STATIC", "Call of Cthulhu stand-in", WS_OVERLAPPEDWINDOW | WS_VISIBLE, 0, 0, 320, 200,
                               NULL, NULL, inst, NULL);
        DWORD until = GetTickCount() + 8000;
        MSG msg;
        while ((int)(until - GetTickCount()) > 0) {
            while (PeekMessageA(&msg, NULL, 0, 0, PM_REMOVE))
                DispatchMessageA(&msg);
            Sleep(20);
        }
        DestroyWindow(w);
    }
    return 0;
}
