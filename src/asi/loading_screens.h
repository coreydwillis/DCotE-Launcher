/*
 * Loading screens ([Game] LoadingScreenTime). The game shows a level's hints while it loads, the first one after 1.5
 * seconds, and takes the screen down as soon as the level is ready. On an SSD that is before the first hint. The screen
 * has its own thread, so it keeps drawing and changing hints while the game waits here.
 * GOG 1.0(A) only. See docs/fixes/gameplay-and-stability.md.
 */
#define LOAD_VISIBLE   (*(volatile LONG *)0x79CCB4)
#define LOAD_PAGES     (*(volatile DWORD *)0x79CCAC)
#define LOAD_TIME      (*(volatile float *)0x79CC98)   /* seconds since the screen appeared */
#define LOAD_NEXT_PAGE (*(volatile float *)0x79CCA0)   /* when the next hint is due */
#define LOAD_MIN_TIME  (*(volatile float *)0x79CCA4)   /* the game's own shortest time for the hint on screen */
#define LOAD_STOP      (*(volatile BYTE *)0x79CC94)    /* 1 = no more hints */

typedef void (__fastcall *LoadingDone_t)(void *, void *, int);
static LoadingDone_t real_loading_done;
static volatile LONG loading_reading;

/* The render thread builds and updates the localized Saving/Loading label
 * before this call. Its last argument only suppresses the tip and chapter
 * text during a save. Keep the actual save flag and its status intact. */
static void __cdecl draw_loading_screen(void *renderer, float elapsed, int page, int saving)
{
    typedef void (__cdecl *DrawLoading_t)(void *, float, int, int);
    const DrawLoading_t draw = (DrawLoading_t)0x4B6500;
    draw(renderer, elapsed, page, loading_reading ? 0 : saving);
}

static BOOL patch_loading_draw(void)
{
    BYTE *site = (BYTE *)0x4B7633;
    static const BYTE expected[] = { 0xE8, 0xC8, 0xEE, 0xFF, 0xFF, 0x83, 0xC4, 0x10 };
    if (memcmp(site, expected, sizeof(expected)) != 0)
        return FALSE;
    put_call(site, draw_loading_screen, 0);
    return TRUE;
}

/* The chapter layout skips page zero's picture in normal mode. Allow it
 * whenever the extended loading-screen option is enabled. The game still
 * checks that the current page has a ready texture before reaching here. */
static BOOL patch_loading_first_picture(void)
{
    BYTE *site = (BYTE *)0x4B6570;
    static const BYTE expected[] = {
        0xE8, 0x0B, 0xB6, 0xFF, 0xFF, 0x83, 0xB8, 0xB0, 0x14, 0x00, 0x00, 0x03, 0x75, 0x16
    };
    static const BYTE fall_through[] = { 0x90, 0x90 };
    if (memcmp(site, expected, sizeof(expected)) != 0)
        return FALSE;
    write_code(site + sizeof(expected) - sizeof(fall_through), fall_through, sizeof(fall_through));
    return TRUE;
}

enum { LOAD_KEY_CONTINUE = 1, LOAD_KEY_NEXT = 2 };

static int loading_keys(void)
{
    static const BYTE go[] = { VK_SPACE, VK_RETURN, VK_ESCAPE, VK_LBUTTON };
    XINPUT_STATE st;
    DWORD pid = 0;
    int keys = 0, i;

    GetWindowThreadProcessId(GetForegroundWindow(), &pid);
    if (pid != GetCurrentProcessId())
        return 0;
    for (i = 0; i < (int)sizeof(go); i++)
        if (GetAsyncKeyState(go[i]) & 0x8000)
            keys |= LOAD_KEY_CONTINUE;
    if (GetAsyncKeyState(VK_RIGHT) & 0x8000)
        keys |= LOAD_KEY_NEXT;
    if (cfg.pad && pad_index >= 0 && pad_get(pad_index, &st) == ERROR_SUCCESS) {
        if (st.Gamepad.wButtons & (XINPUT_GAMEPAD_A | XINPUT_GAMEPAD_START))
            keys |= LOAD_KEY_CONTINUE;
        if (st.Gamepad.wButtons & XINPUT_GAMEPAD_DPAD_RIGHT)
            keys |= LOAD_KEY_NEXT;
    }
    return keys;
}
static int (*loading_input)(void) = loading_keys;   /* the test replaces it */

/* Windows calls a window hung when it doesn't look at its messages. Input meant for the loading screen is dropped, so it
 * can't skip the cutscene that follows. */
static void loading_messages(void)
{
    MSG m;
    while (PeekMessageA(&m, NULL, WM_KEYFIRST, WM_KEYLAST, PM_REMOVE)) ;
    while (PeekMessageA(&m, NULL, WM_MOUSEFIRST, WM_MOUSELAST, PM_REMOVE)) ;
    PeekMessageA(&m, NULL, 0, 0, PM_NOREMOVE);
}

static void hold_loading_screen(void)
{
    DWORD start = GetTickCount(), released;
    float from = LOAD_TIME;
    int keys, before = LOAD_KEY_CONTINUE | LOAD_KEY_NEXT;   /* a key that is already down doesn't count */

    InterlockedExchange(&loading_reading, 1);
    while (LOAD_VISIBLE) {
        DWORD waited = GetTickCount() - start;
        if (cfg.loading_time > 0 && (LOAD_TIME >= cfg.loading_time - 0.1f || waited >= (DWORD)cfg.loading_time * 1000))
            break;
        /* the screen's thread has stopped */
        if (waited > 5000 && LOAD_TIME == from)
            break;
        keys = loading_input();
        if (keys & ~before & LOAD_KEY_CONTINUE)
            break;
        if (keys & ~before & LOAD_KEY_NEXT)
            LOAD_NEXT_PAGE = 0;
        before = keys;
        loading_messages();
        Sleep(15);
    }
    for (released = GetTickCount(); (loading_input() & LOAD_KEY_CONTINUE) && GetTickCount() - released < 1000; Sleep(15))
        loading_messages();
    /* the player has seen enough: the game doesn't have to add its own shortest time */
    LOAD_STOP = 1;
    LOAD_MIN_TIME = 0;
    InterlockedExchange(&loading_reading, 0);
    logm("loading screen: %.1f s, held for %lu ms", LOAD_TIME, GetTickCount() - start);
}

static void __fastcall Hook_LoadingDone(void *self_, void *unused, int keep)
{
    /* with keep set and hints to show, the game leaves the screen up and calls this again later */
    if (!(BYTE)keep && LOAD_VISIBLE && LOAD_PAGES && mpg.on) {
        /* multiplayer: the level as soon as it is ready, no hints held */
        LOAD_STOP = 1;
        LOAD_MIN_TIME = 0;
        logm("loading screen: %.1f s, not held in multiplayer", LOAD_TIME);
    } else if (!(BYTE)keep && LOAD_VISIBLE && LOAD_PAGES && cfg.loading_time != 0) {
        hold_loading_screen();
    }
    real_loading_done(self_, unused, keep);
}

static void patch_loading_screens(void)
{
    static const BYTE done[] = { 0x51, 0x80, 0x7C, 0x24, 0x08, 0x00 }, time[] = { 0x0F, 0x2F, 0x05, 0xA4, 0xCC, 0x79, 0x00 };
    const BYTE *base = (const BYTE *)GetModuleHandleA(NULL);
    const IMAGE_NT_HEADERS *nt = (const IMAGE_NT_HEADERS *)(base + ((const IMAGE_DOS_HEADER *)base)->e_lfanew);

    if (cfg.loading_time == 0) {
        logm("loading screens: original (not held)");
        return;
    }
    if ((DWORD)base == 0x400000 && known_game(nt) &&
        memcmp((const void *)0x4B6D2A, time, sizeof(time)) == 0)
        real_loading_done = (LoadingDone_t)install_detour(0x4B4C80, done, sizeof(done), Hook_LoadingDone);
    if (real_loading_done) {
        logm("loading screen tips during save: %s", patch_loading_draw() ? "enabled during hold" : "unavailable");
        logm("loading screen first picture: %s", patch_loading_first_picture() ? "enabled" : "unavailable");
    }
    logm("loading screens: %s", !real_loading_done ? "unavailable (unknown game version)" :
         cfg.loading_time > 0 ? "held for the chosen time" :
         cfg.loading_time < 0 ? "held until a button is pressed" : "original (not held)");
}
