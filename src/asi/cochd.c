/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room game hook entry point (CoCHD.asi) for DCoTE Launcher.
 * Compiled with /GS stack security cookies enabled. */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
#include "sony_pad.h"

static void write_marker(void)
{
    char path[MAX_PATH];
    DWORD n = GetModuleFileNameA(NULL, path, MAX_PATH);
    if (n == 0 || n >= MAX_PATH) return;
    char *slash = strrchr(path, '\\');
    if (!slash) return;
    *slash = '\0';
    char ini[MAX_PATH];
    if (snprintf(ini, sizeof(ini), "%s\\scripts\\CoCHD.ini", path) <= 0) return;
    /* Placeholder marker hook: logs initialization when Debug.Log=1 */
    if (GetPrivateProfileIntA("Debug", "Log", 0, ini)) {
        char logpath[MAX_PATH];
        if (snprintf(logpath, sizeof(logpath), "%s\\CoCHD.log", path) > 0) {
            FILE *f = fopen(logpath, "a");
            if (f) {
                fprintf(f, "CoCHD.asi 0.7.3 (clean-room MIT build) initialized\n");
                fclose(f);
            }
        }
    }
}

__declspec(dllexport) void InitializeASI(void)
{
    write_marker();
}

BOOL APIENTRY DllMain(HMODULE hModule, DWORD reason, LPVOID reserved)
{
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(hModule);
    }
    return TRUE;
}
