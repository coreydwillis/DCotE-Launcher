/* Settings XMLs, the script guards and loading screens, checked on the game's own code: the exe is mapped from your copy
   of the game, and its functions run with stand-ins for the engine around them. The game isn't started.
   game_fixes_test.exe <CoCMainWin32.exe>. Build and run: see docs/development.md. */
#include "../src/asi/cochd.c"

static int fails;

static void check(BOOL ok, const char *what)
{
    printf("%s  %s\n", ok ? "PASS" : "FAIL", what);
    if (!ok)
        fails++;
}

#define GAME_SIZE 0x600000              /* more than the exe's image */

/* Windows can put a heap at 0x400000 before main runs: start again, with the game's addresses set aside first. */
static int run_again(const char *path)
{
    char exe[MAX_PATH], cmd[2 * MAX_PATH + 16];
    STARTUPINFOA si = { sizeof(si) };
    PROCESS_INFORMATION pi;
    DWORD code = 1;

    GetModuleFileNameA(NULL, exe, MAX_PATH);
    sprintf(cmd, "\"%s\" \"%s\" again", exe, path);
    if (!CreateProcessA(exe, cmd, NULL, NULL, TRUE, CREATE_SUSPENDED, NULL, NULL, &si, &pi))
        return 1;
    VirtualAllocEx(pi.hProcess, (void *)0x400000, GAME_SIZE, MEM_RESERVE, PAGE_EXECUTE_READWRITE);
    ResumeThread(pi.hThread);
    WaitForSingleObject(pi.hProcess, INFINITE);
    GetExitCodeProcess(pi.hProcess, &code);
    return (int)code;
}

static BOOL map_exe(const char *path)
{
    HANDLE f = CreateFileA(path, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, 0, NULL);
    DWORD size, got;
    BYTE *file;
    IMAGE_NT_HEADERS *nt;
    IMAGE_SECTION_HEADER *sec;
    int i;

    if (f == INVALID_HANDLE_VALUE)
        return FALSE;
    size = GetFileSize(f, NULL);
    file = (BYTE *)malloc(size);
    ReadFile(f, file, size, &got, NULL);
    CloseHandle(f);
    nt = (IMAGE_NT_HEADERS *)(file + ((IMAGE_DOS_HEADER *)file)->e_lfanew);
    if (nt->OptionalHeader.SizeOfImage > GAME_SIZE ||
        !VirtualAlloc((void *)0x400000, GAME_SIZE, MEM_COMMIT, PAGE_EXECUTE_READWRITE))
        return FALSE;
    sec = IMAGE_FIRST_SECTION(nt);
    for (i = 0; i < nt->FileHeader.NumberOfSections; i++)
        memcpy((BYTE *)0x400000 + sec[i].VirtualAddress, file + sec[i].PointerToRawData,
               min(sec[i].SizeOfRawData, sec[i].Misc.VirtualSize));
    free(file);
    return TRUE;
}

static void stub(DWORD at, void *to)
{
    *(BYTE *)at = 0xE9;
    *(LONG *)(at + 1) = (LONG)to - (LONG)(at + 5);
}

static __declspec(naked) void s_ret(void) { __asm { ret } }
static __declspec(naked) void s_ret4(void) { __asm { ret 4 } }

/* ---- settings ---- */

typedef char *(__fastcall *ReadLine_t)(void *, void *, char *, int, char *);

/* Reads a text with the game's own line reader. Returns the number of bytes it got through, or -1 if a line is too long. */
static int read_lines(char *text)
{
    static char line[0x8000];
    char *p = text, *next;
    while ((next = ((ReadLine_t)0x421A70)(NULL, NULL, line, 0x400, p)) != NULL) {
        if (strlen(line) >= 0x400)
            return -1;
        if (next > text + strlen(text))     /* the last line has no line break */
            return (int)strlen(text);
        p = next;
    }
    return (int)(p - text);
}

static void test_settings(void)
{
    static char t[0x8000], stock[19290];
    DWORD i;

    memset(t, 0, sizeof(t));
    strcpy(t, "<DCoTESettings>\r\n</DCoTESettings>\r\n");
    memset(t + strlen(t), ' ', 4352);
    check(read_lines(t) == -1, "a run of 4352 spaces is too long for the game's line buffer");

    memset(t, 0, sizeof(t));
    strcpy(t, "\n<DCoTESettings>\n\n\n<A>1</A>\n\n</DCoTESettings>\n\n   ");
    check(read_lines(t) < 10, "the game stops reading at an empty line");
    check(xml_fit(t, (DWORD)strlen(t), 6000) && strlen(t) == 6000, "the text gets the length of the game's own");
    check(read_lines(t) == 6000 && strstr(t, "<DCoTESettings>") && strstr(t, "<A>1</A>") && strstr(t, "</DCoTESettings>"),
          "then the game reads all of it, whatever the padding and empty lines");

    /* the game's parser itself, 0x421D80: 4352 spaces would run over its return address */
    memset(t, 0, sizeof(t));
    strcpy(t, "<DCoTESettings>\r\n<A>1</A>\r\n</DCoTESettings>\r\n");
    check(xml_fit(t, (DWORD)strlen(t), 6000) && strstr(t, "<!--") && !strcmp(t + 5997, "-->"), "the rest is a comment");
    {
        static BYTE doc[0x40000];
        check(((BYTE (__fastcall *)(void *, void *, char *))0x421D80)(doc, NULL, t), "the game's parser reads a much shorter text");
    }
    memset(t, 0, sizeof(t));
    strcpy(t, "<A>");
    memset(t + 3, ' ', 130);
    strcpy(t + 133, "</A>");
    check(!xml_fit(t, (DWORD)strlen(t), 6000), "128 characters between two tags are refused");

    memcpy(stock, (void *)(0x400000 + mod_xmls[0].start), sizeof(stock));
    memset(t, 0, sizeof(t));
    memcpy(t, stock, sizeof(stock));
    check(xml_fit(t, sizeof(stock), sizeof(stock)), "the game's own settings pass");
    for (i = sizeof(stock); i-- > 0 && strchr(" \t\r\n", stock[i]);)
        ;
    check(memcmp(t, stock, i + 1) == 0 && read_lines(t) == sizeof(stock), "and are read unchanged");
    memset(t, 'x', 1500);
    check(!xml_fit(t, 1500, 1600), "a line that is too long is refused");
}

/* ---- scripts ---- */

static BYTE vm_value[16], vm_result[16];
static void *__fastcall s_pop(void *a, void *b) { return vm_value; }
static void *__fastcall s_missing(void *a, void *b, int c) { return NULL; }
static void *__fastcall s_result(void *a, void *b) { return vm_result; }

static BOOL run_script(DWORD at)
{
    static BYTE vm[64];
    memset(vm_result, 0xCC, sizeof(vm_result));
    __try {
        ((void *(__cdecl *)(void *))at)(vm);
        return TRUE;
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        return FALSE;
    }
}

/* GetWaypointsInRange(result, character, range, zone) in a level with one zone or none */
static int zone_reads;
static void __stdcall s_waypoints(void *result, float *at, float range) { zone_reads++; }
static BOOL near_waypoints(int zones, int zone, DWORD *result)
{
    static DWORD tree[4], data[4], actor[100];
    static float at[3];
    void *r = NULL;
    memset(result, 0xCC, 18 * 4);
    tree[1] = zones;
    tree[2] = zones ? (DWORD)at : 0;
    data[1] = (DWORD)tree;
    actor[0x16C / 4] = (DWORD)at;
    __try {
        r = ((void *(__fastcall *)(void *, void *, void *, void *, float, int))0x5C00A0)(data, NULL, result, actor, 1000.0f, zone);
    } __except (EXCEPTION_EXECUTE_HANDLER) { return FALSE; }
    return r == result;
}

static void test_waypoints(void)
{
    DWORD r[18], none[18] = { 0 };
    none[16] = 8;
    none[17] = 512;
    stub(0x47B268, s_ret);      /* atexit */
    check(!near_waypoints(0, -1, r), "a character that fights crashes in a level without combat positions");
    patch_waypoints((BYTE *)0x400000, 0x4E4FB0);
    check(near_waypoints(0, -1, r) && !memcmp(r, none, sizeof(r)), "with the fix it finds none");
    check(near_waypoints(0, 0, r) && !memcmp(r, none, sizeof(r)), "also for the first zone");
    stub(0x5C76A0, s_waypoints);
    check(near_waypoints(1, 1, r) && !zone_reads && !memcmp(r, none, sizeof(r)), "and outside the zones of a level");
    check(near_waypoints(1, 0, r) && zone_reads == 1, "a zone of the level is searched as before");
}

/* a character's lists: 8 attackers of 5 values from [6], their count at [46], 8 threats from [48], their count at [56] */
static DWORD lists[60];
static void add_attackers(int n)
{
    int i;
    memset(lists, 0, sizeof(lists));
    for (i = 0; i < 8; i++)
        lists[6 + 5 * i] = (DWORD)-1;
    for (i = 1; i <= n; i++)
        ((void (__fastcall *)(void *, void *, DWORD, int))0x592930)(lists, NULL, 100 + i, 1);
}

static BOOL attackers_ok(int n)
{
    int i;
    for (i = 0; i < 6; i++)
        if (lists[i])
            return FALSE;
    for (i = 0; i < n; i++)
        if (lists[6 + 5 * i] != (DWORD)(101 + i))
            return FALSE;
    return lists[46] == (DWORD)n;
}

static BOOL threats_ok(int n, int expected)
{
    int i;
    memset(lists, 0, sizeof(lists));
    for (i = 1; i <= n; i++)
        ((void (__fastcall *)(void *, void *, DWORD))0x592D40)(lists, NULL, 200 + i);
    for (i = 0; i < expected; i++)
        if (lists[48 + i] != (DWORD)(201 + i))
            return FALSE;
    return lists[56] == (DWORD)expected;
}

static void test_attackers(void)
{
    add_attackers(8);
    check(attackers_ok(8) && threats_ok(8, 8), "a character has room for 8 attackers and 8 threats");
    add_attackers(9);
    check(!attackers_ok(8) && !threats_ok(9, 8), "a ninth overwrites other values");
    patch_attackers((BYTE *)0x400000, 0x4E4FB0);
    add_attackers(8);
    check(attackers_ok(8) && threats_ok(7, 7) && threats_ok(8, 8), "with the fix 8 still fit");
    add_attackers(9);
    check(attackers_ok(8) && threats_ok(9, 8), "and a ninth is left out");
    add_attackers(49);
    check(attackers_ok(8) && threats_ok(49, 8), "also with 49");
    add_attackers(8);
    ((void (__fastcall *)(void *, void *, DWORD, int))0x592930)(lists, NULL, 103, 1);
    check(attackers_ok(8) && lists[6 + 5 * 2 + 3] == 2, "a known attacker is counted again in a full list");
    ((void (__fastcall *)(void *, void *, DWORD))0x592AB0)(lists, NULL, 103);
    ((void (__fastcall *)(void *, void *, DWORD, int))0x592930)(lists, NULL, 300, 1);
    check(lists[46] == 8 && lists[6 + 5 * 2] == 300, "a free place is used again");
}

static void test_scripts(void)
{
    stub(0x5B19E0, s_pop); stub(0x5B1F80, s_ret); stub(0x5B35B0, s_ret); stub(0x5B0DF0, s_missing);
    stub(0x5AE060, s_result); stub(0x5AE0F0, s_ret4);
    check(!run_script(0x5B6090) && !run_script(0x5BBEA0), "both script functions crash without their character");
    patch_script_fixes((BYTE *)0x400000, 0x4E4FB0);
    check(run_script(0x5B6090) && *(float *)(vm_result + 1) == 0, "GetExperienceFloat returns 0.0");
    check(run_script(0x5BBEA0) && vm_result[0] == 2 && *(int *)(vm_result + 1) == 0, "SetVisibility returns 0");
}

/* ---- loading screens ---- */

static BYTE config[0x14B4];
static void *__cdecl s_config(void) { return config; }
static volatile DWORD slept;
static volatile LONG drawing, saw_first_hint;
static void WINAPI s_sleep(DWORD ms) { slept = ms; }
static LONG WINAPI s_exchange(volatile LONG *p, LONG v) { return InterlockedExchange(p, v); }
#define PAGE (*(volatile int *)0x6BA3C4)

/* the loading screen's thread: the clock runs 20 times as fast, and the game's own code changes the hints */
static DWORD WINAPI draw(void *unused)
{
    while (drawing) {
        LOAD_TIME = LOAD_TIME + 0.04f;
        if (!LOAD_STOP)
            ((void (__cdecl *)(void))0x4B6D50)();
        if (PAGE == 0)
            InterlockedExchange(&saw_first_hint, 1);
        Sleep(2);
    }
    return 0;
}

static float load(int keep, float ready)
{
    static BYTE pages[0x200];
    HANDLE t;

    LOAD_TIME = LOAD_NEXT_PAGE = LOAD_MIN_TIME = 0;
    LOAD_STOP = 0;
    LOAD_PAGES = 3;
    *(void **)0x79CCA8 = pages;
    PAGE = -2;
    *(LONG *)0x79CCB8 = 0;
    LOAD_VISIBLE = 1;
    slept = 0;
    saw_first_hint = 0;
    drawing = 1;
    t = CreateThread(NULL, 0, draw, NULL, 0, NULL);
    while (LOAD_TIME < ready)
        Sleep(1);
    ((LoadingDone_t)0x4B4C80)(NULL, NULL, keep);
    drawing = 0;
    WaitForSingleObject(t, INFINITE);
    CloseHandle(t);
    return LOAD_TIME;
}

static float press_at;
static int press_key;
static int s_press(void) { return LOAD_TIME >= press_at && LOAD_TIME < press_at + 1 ? press_key : 0; }

static void test_loading(void)
{
    static const BYTE done[] = { 0x51, 0x80, 0x7C, 0x24, 0x08, 0x00 };
    float t;

    *(float *)(config + 0x10) = 8.5f;
    stub(0x4B1B80, s_config); stub(0x47C58D, s_ret); stub(0x47B268, s_ret);
    *(void **)0x6280EC = s_sleep;
    *(void **)0x6281A4 = s_exchange;
    loading_input = s_press;

    t = load(0, 0.5f);
    check(PAGE < 0 && t < 2, "the game's own code: a level that is ready after half a second shows no hint");
    check(*(LONG *)0x79CCB8 == 1, "and the screen is closed");

    real_loading_done = (LoadingDone_t)install_detour(0x4B4C80, done, sizeof(done), Hook_LoadingDone);
    cfg.loading_time = 10;
    t = load(0, 0.5f);
    check(t > 9.8f && t < 11 && saw_first_hint && slept == 0, "10 seconds: the first hint is shown during the wait");
    check(*(LONG *)0x79CCB8 == 1 && *(float *)0x79CC9C <= t, "and the screen closes without more waiting");
    t = load(0, 12);
    check(t < 13, "a level that takes longer isn't held");
    t = load(1, 0.5f);
    check(t < 2 && *(LONG *)0x79CCB8 == 0, "a screen the game keeps up itself is left alone");

    press_key = LOAD_KEY_CONTINUE, press_at = 4;
    t = load(0, 0.5f);
    check(t >= 4 && t < 6.5f, "a button continues");
    press_at = 0;
    t = load(0, 0.5f);
    check(t > 9.8f, "a button that was already down doesn't");
    press_key = LOAD_KEY_NEXT, press_at = 4;
    t = load(0, 0.5f);
    check(t > 9.8f && PAGE == 1, "right shows the next hint");
    cfg.loading_time = -1;
    press_key = LOAD_KEY_CONTINUE, press_at = 25;
    t = load(0, 0.5f);
    check(t >= 25 && t < 28 && PAGE >= 1, "until a button: hints change until one is pressed");
    LOAD_PAGES = 0;
    press_at = 1000;
    LOAD_VISIBLE = 0;
    ((LoadingDone_t)0x4B4C80)(NULL, NULL, 0);
    check(TRUE, "no loading screen, no waiting");
}

/* ---- loading tip rendering ---- */

static BYTE tip_item, panel_item, picture_item, chapter_item;
static void *status_vtable[4] = { NULL, NULL, NULL, s_ret4 };
static void **status_panel = status_vtable;
static unsigned tip_draws, backdrop_draws, status_draws, picture_draws, chapter_draws;

static void __fastcall count_loading_draw(void *item, void *unused)
{
    (void)unused;
    if (item == &tip_item)
        tip_draws++;
    if (item == &panel_item)
        backdrop_draws++;
    if (item == &status_panel)
        status_draws++;
    if (item == &picture_item)
        picture_draws++;
    if (item == &chapter_item)
        chapter_draws++;
}

static BOOL __fastcall loading_picture_ready(void *item, void *unused, int slot)
{
    (void)item;
    (void)unused;
    (void)slot;
    return TRUE;
}

static void test_loading_tips(void)
{
    typedef void (__cdecl *DrawLoading_t)(void *, float, int, int);
    DrawLoading_t draw;
    unsigned before;

    /* Run the game's draw decisions with stubbed GUI objects. 0x43BB50 is
       the leaf used by the usual status label as well as the separate tip. */
    *(BYTE *)0x79CCD5 = 0;
    *(BYTE *)0x79CCD4 = 1;
    *(void **)0x79CCC0 = &status_panel;
    *(void **)0x79CCC4 = &tip_item;
    *(void **)0x79CCC8 = NULL;
    *(void **)0x79CCCC = &picture_item;
    *(void **)0x79CCD0 = &panel_item;
    *(BYTE *)0x79CC91 = 1;
    stub(0x43AC60, s_ret4);
    stub(0x43B130, loading_picture_ready);
    stub(0x43B910, s_ret);
    stub(0x43BB50, count_loading_draw);

    ((DrawLoading_t)0x4B6500)(NULL, 2.0f, 0, 1);
    check(tip_draws == 0, "the stock saving path skips the loading tip");
    check(patch_loading_draw(), "the loading render call site matches");
    draw = (DrawLoading_t)(0x4B7638 + *(LONG *)0x4B7634);
    draw(NULL, 2.0f, 0, 1);
    check(tip_draws == 0, "saving without a reading pause keeps stock behavior");
    before = status_draws;
    InterlockedExchange(&loading_reading, 1);
    draw(NULL, 2.0f, 0, 1);
    check(tip_draws == 1 && backdrop_draws == 1 && status_draws == before + 1 && *(BYTE *)0x79CC91 == 1,
          "the reading pause draws the tip and preserves the saving label and flag");
    draw(NULL, 2.0f, -1, 1);
    check(tip_draws == 1, "a screen without a current hint page draws no tip");
    InterlockedExchange(&loading_reading, 0);
    draw(NULL, 2.0f, 0, 0);
    check(tip_draws == 2, "loading continues to draw the game's normal tip");

    *(void **)0x79CCC8 = &chapter_item;
    before = picture_draws;
    draw(NULL, 2.0f, 0, 0);
    check(picture_draws == before && chapter_draws == 1,
          "the stock chapter layout skips the first picture");
    draw(NULL, 2.0f, 1, 0);
    check(picture_draws == before + 1, "the stock chapter layout draws the next picture");

    check(patch_loading_first_picture(), "the first picture branch matches");
    draw(NULL, 2.0f, 0, 0);
    check(picture_draws == before + 2 && tip_draws == 5 && chapter_draws == 3,
          "the extended loading screen shows the first picture, tip and chapter title");
    InterlockedExchange(&loading_reading, 1);
    draw(NULL, 2.0f, 0, 1);
    draw(NULL, 2.0f, 1, 1);
    check(picture_draws == before + 4 && tip_draws == 7 && chapter_draws == 5,
          "both cards show pictures and tips during the reading pause");
    draw(NULL, 2.0f, -1, 1);
    check(picture_draws == before + 4 && tip_draws == 7 && chapter_draws == 5,
          "the chapter layout still requires a current page");
    InterlockedExchange(&loading_reading, 0);
}

/* ---- frame rate ---- */

typedef void (__fastcall *ClockTick_t)(GameClock *, void *, float);

/* runs a clock that already stands at `hours` for ten minutes: how far off it is, in percent */
static double clock_error(double hours, int fps)
{
    GameClock c = { 0.0f, (float)(hours * 3600.0), 1.0f, 0, { 0 }, 1.0f };
    float from = c.elapsed;
    int i, frames = fps * 600;
    for (i = 0; i < frames; i++)
        ((ClockTick_t)0x4D00F0)(&c, NULL, 1.0f / fps);
    return ((double)c.elapsed - from) / 600.0 * 100.0 - 100.0;
}

/* How much of a push a loose object gets in two seconds: the sum of force * time over the game's own steps. The collision
   that follows isn't run. */
static __declspec(naked) void s_body_end(void) { __asm { pop edi } __asm { pop esi } __asm { add esp, 50h } __asm { ret 4 } }
static double push(int fps)
{
    static BYTE body[0x600];
    double sum = 0;
    int i;
    memset(body, 0, sizeof(body));
    *(float *)(body + 0x4A0) = 100000.0f;
    for (i = 0; i < fps * 2; i++) {
        sum += *(float *)(body + 0x4A0) / fps;
        ((BodyStep_t)0x444C80)(body, NULL, 1.0f / fps);
    }
    return sum;
}

static void test_frame_rate(void)
{
    static const int rates[] = { 60, 120, 144, 165, 240 };
    GameClock c = { 5.0f, 100.0f, 1.0f, 1, { 0 }, 1.0f };
    double before = 0, after = 0, base, e;
    float rest;
    int i, h;

    stub(0x450480, s_ret4);
    stub(0x443A20, s_ret4);
    stub(0x444EDC, s_body_end);
    for (h = 1; h <= 20; h++)
        for (i = 0; i < 5; i++) {
            e = fabs(clock_error(h, rates[i]));
            if (e > before) before = e;
        }
    printf("      the game's clocks are off by up to %.1f%%\n", before);
    check(before > 5, "the game's own clocks run wrong late in a playthrough");
    base = push(60);
    e = push(120) / base;
    printf("      a push at 120 fps: %.2f of the one at 60\n", e);
    check(e < 0.6, "the game's own loose objects get about half of a push at 120 fps");

    init_frame_rate();
    cfg.fps = 60;
    for (h = 1; h <= 20; h++)
        for (i = 0; i < 5; i++) {
            e = fabs(clock_error(h, rates[i]));
            if (e > after) after = e;
        }
    printf("      with the fix: up to %.4f%%\n", after);
    check(after < 0.01, "with the fix the clocks are right at every rate");
    ((ClockTick_t)0x4D00F0)(&c, NULL, 0.01f);
    check(c.delta == 0.0f && c.elapsed == 100.0f, "a paused clock stands still");
    c.paused = 0, c.scale = 0.5f;
    ((ClockTick_t)0x4D00F0)(&c, NULL, 0.5f);
    check(c.delta == 0.25f && c.elapsed == 100.25f, "a slowed clock runs slower");
    c.elapsed = 65536.0f, c.scale = 1.0f;
    ((ClockTick_t)0x4D00F0)(&c, NULL, 0.001f);      /* leaves a rest */
    c.elapsed = 10.0f;
    ((ClockTick_t)0x4D00F0)(&c, NULL, 0.25f);
    rest = c.elapsed;
    check(rest == 10.25f, "a clock set by a savegame starts exactly there");
    check(fabs(push(60) / base - 1) < 0.001, "a push at 60 fps is the game's own");
    cfg.fps = 120;
    for (i = 1; i < 5; i++) {
        e = push(rates[i]) / base;
        printf("      a push at %d fps: %.3f\n", rates[i], e);
        check(fabs(e - 1) < 0.03, "a push is the same as at 60");
    }
    {
        static BYTE body[0x600];
        float *force = (float *)(body + 0x4A0);
        *force = 100000.0f;
        for (i = 0; i < 12; i++)
            ((BodyStep_t)0x444C80)(body, NULL, (i & 1) ? 1.0f / 40.0f : 1.0f / 120.0f);
        check(fabs(*force / 100000.0 - pow(PUSH_FADE, 12.0)) < 0.00001,
              "a push decays by elapsed time across fast frames and slow frames");
    }
    cfg.fps = 60;
}

int main(int argc, char **argv)
{
    char ini[MAX_PATH];

    if (argc < 2) {
        puts("usage: game_fixes_test.exe <CoCMainWin32.exe>");
        return 2;
    }
    if (argc < 3)
        return run_again(argv[1]);
    if (!map_exe(argv[1])) {
        puts("the game's exe couldn't be read");
        return 2;
    }
    stub(0x53CBA0, s_ret);      /* the game's asserts do nothing in the release build */
    GetTempPathA(MAX_PATH, ini);
    strcat(ini, "cochd-fixes-test.ini");
    WritePrivateProfileStringA("Game", "LoadingScreenTime", "-1", ini);
    check((int)GetPrivateProfileIntA("Game", "LoadingScreenTime", 0, ini) == -1, "-1 is read from the ini");
    DeleteFileA(ini);
    test_settings();
    test_waypoints();
    test_attackers();
    test_scripts();
    test_loading();
    test_loading_tips();
    test_frame_rate();
    puts(fails ? "FAILED" : "all passed");
    return fails;
}
