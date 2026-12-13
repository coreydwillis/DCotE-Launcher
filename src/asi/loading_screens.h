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
    logm("loading screen: %.1f s, held for %lu ms", LOAD_TIME, GetTickCount() - start);
}

static void __fastcall Hook_LoadingDone(void *self_, void *unused, int keep)
{
    /* with keep set and hints to show, the game leaves the screen up and calls this again later */
    if (!(BYTE)keep && LOAD_VISIBLE && LOAD_PAGES)
        hold_loading_screen();
    real_loading_done(self_, unused, keep);
}

static void patch_loading_screens(void)
{
    static const BYTE done[] = { 0x51, 0x80, 0x7C, 0x24, 0x08, 0x00 }, time[] = { 0x0F, 0x2F, 0x05, 0xA4, 0xCC, 0x79, 0x00 };
    const BYTE *base = (const BYTE *)GetModuleHandleA(NULL);
    const IMAGE_NT_HEADERS *nt = (const IMAGE_NT_HEADERS *)(base + ((const IMAGE_DOS_HEADER *)base)->e_lfanew);

    if ((DWORD)base == 0x400000 && nt->FileHeader.TimeDateStamp == 0x43F60CAC && nt->OptionalHeader.SizeOfImage == 0x4E4FB0 &&
        memcmp((const void *)0x4B6D2A, time, sizeof(time)) == 0)
        real_loading_done = (LoadingDone_t)install_detour(0x4B4C80, done, sizeof(done), Hook_LoadingDone);
    logm("loading screens: %s", !real_loading_done ? "unavailable (unknown game version)" :
         cfg.loading_time > 0 ? "held for the chosen time" : "held until a button is pressed");
}
