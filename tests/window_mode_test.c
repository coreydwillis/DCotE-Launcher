/* Window mode, the 60 fps cap and the controller's camera direction, with the hook's own code and a plain window.
   A window shows for a moment. Build and run: see docs/development.md. */
#include "../src/asi/cochd.c"

static int fails;

static void check(BOOL ok, const char *what)
{
    printf("%s  %s\n", ok ? "PASS" : "FAIL", what);
    if (!ok)
        fails++;
}

int main(void)
{
    WNDCLASSA wc = { 0 };
    RECT work, r, client;
    HWND w;
    DEVMODEA dm = { 0 };
    static BYTE settings[64];
    LONG x, y;
    LARGE_INTEGER start, end;

    SetProcessDPIAware();
    SystemParametersInfoA(SPI_GETWORKAREA, 0, &work, 0);
    cfg.mode = MODE_WINDOWED;
    cfg.res_auto = TRUE;
    cfg.fps = 60;
    cfg.vsync = TRUE;
    choose_mode();
    printf("      monitor %lux%lu, automatic window %lux%lu\n", mon_w, mon_h, game_w, game_h);
    check(game_w >= 640 && game_h >= 480 && game_h < mon_h, "Automatic picks a size below the monitor's");

    wc.lpfnWndProc = DefWindowProcA;
    wc.hInstance = GetModuleHandleA(NULL);
    wc.lpszClassName = "cochd-window-test";
    RegisterClassA(&wc);
    w = CreateWindowA(wc.lpszClassName, "test", WS_POPUP, 0, 0, 100, 100, NULL, NULL, wc.hInstance, NULL);
    place_window(w, game_w, game_h);
    GetWindowRect(w, &r);
    GetClientRect(w, &client);
    check((DWORD)client.right == game_w && (DWORD)client.bottom == game_h, "the picture has the back buffer's size");
    check(r.left >= work.left && r.top >= work.top && r.right <= work.right && r.bottom <= work.bottom, "the whole window fits the work area");

    x = r.left, y = r.top;
    SetWindowPos(w, NULL, x + 40, y + 30, 300, 200, SWP_NOZORDER);
    GetWindowRect(w, &r);
    check(r.left == x && r.top == y && r.right - r.left > 300, "the game can't move or resize it");

    SendMessageA(w, WM_ENTERSIZEMOVE, 0, 0);
    SetWindowPos(w, NULL, x + 40, y + 30, 300, 200, SWP_NOZORDER);
    SendMessageA(w, WM_EXITSIZEMOVE, 0, 0);
    GetWindowRect(w, &r);
    GetClientRect(w, &client);
    check(r.left == x + 40 && r.top == y + 30 && (DWORD)client.right == game_w, "the player can drag it, and it keeps its size");
    place_window(w, game_w, game_h);
    GetWindowRect(w, &r);
    check(r.left == x + 40 && r.top == y + 30, "it stays there when the game resets its device");

    place_window(w, mon_w, mon_h);
    GetWindowRect(w, &r);
    check(r.top >= work.top && r.left >= work.left, "a window as large as the monitor keeps its title bar on screen");
    DestroyWindow(w);

    dm.dmSize = sizeof(dm);
    EnumDisplaySettingsA(NULL, ENUM_CURRENT_SETTINGS, &dm);
    cfg.mode = MODE_FULLSCREEN;
    game_hz = 60;   /* wanted, whatever the monitor really does */
    update_limiter();
    printf("      monitor at %lu Hz\n", dm.dmDisplayFrequency);
    check(limiter_on == (dm.dmDisplayFrequency != 60 && dm.dmDisplayFrequency != 59), "the cap is off only at a real 60 Hz");
    cfg.fps = 120;
    update_limiter();
    check(limiter_on == (dm.dmDisplayFrequency != 120 && dm.dmDisplayFrequency != 119),
          "120 fps uses the limiter unless fullscreen VSync can pace it");
    cfg.vsync = FALSE;
    update_limiter();
    check(limiter_on, "the cap still applies with VSync off");
    cfg.fps = 30;
    update_limiter();
    QueryPerformanceFrequency(&qpc_freq);
    next_frame = 0;
    QueryPerformanceCounter(&start);
    limit_frame();
    limit_frame();
    QueryPerformanceCounter(&end);
    check(limiter_on && end.QuadPart - start.QuadPart >= qpc_freq.QuadPart / 30,
          "the 30 FPS cap waits at least one 30 FPS frame with VSync off");

    check(!game_inverts_mouse(), "no game settings: not inverted");
    settings_obj = settings;
    check(!game_inverts_mouse(), "Invert mouse off");
    *(int *)(settings + 0x1C) = 1;
    check(game_inverts_mouse(), "Invert mouse on");

    printf(fails ? "== %d FAILED\n" : "== ALL PASSED\n", fails);
    return fails;
}
