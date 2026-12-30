/* The [Accessibility] settings, checked on the game's own code: the exe is mapped from your copy of the game, patched
   with the hook's code, and its functions run with stand-ins for the engine around them. The game isn't started.
   accessibility_test.exe <CoCMainWin32.exe>. Build and run: see docs/development.md. */
#include "../src/asi/cochd.c"

static int fails;
static float angles[3], rumble_value, rotate_value;
static int angle_count;
static WORD ramp_mid;
static DWORD text_color, name_color, back_color;
static BYTE config[0x700];

static void check(BOOL ok, const char *what)
{
    printf("%s  %s\n", ok ? "PASS" : "FAIL", what);
    if (!ok)
        fails++;
}
static BOOL near_(float a, float b) { return fabs(a - b) < 0.002; }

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

/* stand-ins for the engine */
static __declspec(naked) void s_ret(void) { __asm { ret } }
static __declspec(naked) void s_ret4(void) { __asm { ret 4 } }
static __declspec(naked) void s_one(void) { __asm { fld1
    ret } }
static __declspec(naked) void s_zero4(void) { __asm { fldz
    ret 4 } }
static float __fastcall s_curve(void *a, void *b, float t) { return 0.5f; }
static void __fastcall s_rotation(void *m, void *b, float *axis, float angle) { angles[angle_count++ % 3] = angle; }
static void __fastcall s_rumble(void *a, void *b, float v) { rumble_value = v; }
static void __fastcall s_ramp(void *a, void *b, WORD *r) { int i; for (i = 0; i < 768; i++) r[i] = (WORD)(i & 255); }
static void __stdcall s_set_ramp(void *dev, UINT chain, DWORD flags, WORD *r) { ramp_mid = r[100]; }
static void *dev_vtable[32], *device[1] = { dev_vtable }, *d3d_state[40];
static void *__cdecl s_state(void) { return d3d_state; }
static BYTE player_controls[0x200];
static void *__cdecl s_controls(void) { *(void **)(player_controls + 0x1CC) = player_controls; return player_controls; }
static void *__cdecl s_config(void) { return config; }
static void __fastcall s_rotate(void *a, void *b, float angle, int mode) { rotate_value = angle; }
static void __fastcall s_text(void *a, void *b, DWORD c) { text_color = c; }
static void __fastcall s_name(void *a, void *b, DWORD c) { name_color = c; }
static void __fastcall s_back(void *a, void *b, DWORD c) { back_color = c; }

static void set(int color, float size, float back, float k)
{
    access_cfg.subtitle_color = color;
    access_cfg.subtitle_size = size;
    access_cfg.subtitle_back = back;
    access_cfg.shake = access_cfg.flash = access_cfg.distort = access_cfg.drift = k;
    shake_camera = k > 0.0001f ? k : 0.0001f;
    shake_rumble = shake_rumble_stock / shake_camera;
}

/* angles from a strong shake, vibration from a weak one (a strong one is at the vibration's limit) */
static void shake_once(float strength)
{
    static BYTE shake[0x80];
    memset(shake, 0, sizeof(shake));
    *(float *)(shake + 0) = *(float *)(shake + 4) = strength;
    shake[0x14] = shake[0x44] = 1;
    *(void **)(shake + 0x18) = *(void **)(shake + 0x1C) = *(void **)(shake + 0x20) = *(void **)(shake + 0x28) =
        *(void **)(shake + 0x50) = shake;
    angle_count = 0;
    ((Self_t)0x4D6840)(shake, NULL);
}

static void run_shake(void)
{
    float strong[3];
    shake_once(1);
    memcpy(strong, angles, sizeof(strong));
    shake_once(0.001f);
    memcpy(angles, strong, sizeof(strong));
}

static WORD run_flash(BYTE color, float normal)
{
    static BYTE gamma[0x90];
    gamma[0x70] = color;
    ((SelfFloat_t)0x4BE5F0)(gamma, NULL, normal);
    return ramp_mid;
}

static BYTE subs[0xA00];
static void run_subtitles(float gone)
{
    static void *text[4] = { 0, 0, 0, s_text }, *name[4] = { 0, 0, 0, s_name }, *back[4] = { 0, 0, 0, s_back };
    static void *other[4] = { 0, 0, 0, s_ret4 };
    *(void **)(subs + 0x14) = text;
    *(void **)(subs + 0x174) = name;
    *(void **)(subs + 0x2D4) = back;
    *(void **)(subs + 0x420) = other;
    ((Self_t)call_target((BYTE *)0x4C4599))(subs, NULL);
    ((SelfFloat_t)0x4C42C0)(subs, NULL, gone);
}

static float run_distort(DWORD vtable, float v)
{
    static BYTE effect[0x40];
    *(DWORD *)effect = vtable;
    (*(SelfFloat_t **)effect)[4](effect, NULL, v);
    return *(float *)(effect + 0x0C);
}

/* the Control Rotate effect's own function, which the game calls every frame: 0 = the effect is off */
static float run_control_rotate(float strength)
{
    ((SelfFloat_t)0x560570)(subs, NULL, strength);
    return rotate_value;
}

static float run_rotate(float v)
{
    static BYTE controls[0x200];
    *(void **)(controls + 0x1CC) = controls;
    ((SelfAngle_t)0x53E4E0)(controls, NULL, v, 1);
    return rotate_value;
}

int main(int argc, char **argv)
{
    float stock_angle, stock_rumble;
    DWORD stock_text;
    FILE *ini;

    if (argc == 2)
        return run_again(argv[1]);
    if (argc < 2 || !map_exe(argv[1])) {
        printf("FAIL  can't map the exe at 0x400000 (pass your CoCMainWin32.exe)\n");
        return 1;
    }
    stub(0x4B7D40, s_ret); stub(0x4B7B10, s_zero4); stub(0x4B7B30, s_zero4);
    stub(0x4B1D50, s_curve); stub(0x537200, s_rotation); stub(0x536DD0, s_ret); stub(0x435E00, s_ret4);
    stub(0x4D66C0, s_rumble);
    stub(0x41CE80, s_ret); stub(0x41CD80, s_one); stub(0x4BE330, s_ramp); stub(0x4BE240, s_ret);
    stub(0x401350, s_ret); stub(0x401290, s_state); stub(0x456230, s_ret); stub(0x456250, s_ret);
    d3d_state[0x68 / 4] = device;
    dev_vtable[0x54 / 4] = s_set_ramp;
    stub(0x540EC0, s_controls); stub(0x4B1B80, s_config); stub(0x43C120, s_ret4); stub(0x5462C0, s_rotate);
    *(float *)(config + 0x618) = 0.04f;
    *(float *)(config + 0x620) = 0.8f;
    *(float *)(config + 0x624) = 0.6f;

    /* the game as it is */
    run_shake();
    stock_angle = angles[0];
    stock_rumble = rumble_value;
    check(near_(run_control_rotate(0), -360) && near_(run_control_rotate(0.5f), 0), "the game's own Control Rotate rests at a whole turn");
    run_subtitles(0);
    stock_text = text_color;
    check(near_(stock_angle, -0.25f) && near_(stock_rumble, 0.5f), "the game's own shake runs in the test");
    check(text_color == 0x99FFFFFF && name_color == 0x99AEAEAE && back_color == 0xCC000000, "the game's own subtitle colors");
    check(run_flash(255, 0) == 255 && run_flash(255, 1) == 100, "the game's own white flash");

    patch_accessibility();
    check(real_subtitle_fade && real_flash_frame && real_control_rotate && shake_rumble_stock != 0, "every place is found and patched");

    set(-1, 1, -1, 1);
    run_shake();
    run_subtitles(0);
    check(near_(angles[0], stock_angle) && near_(angles[1], stock_angle) && near_(angles[2], -stock_angle) &&
          near_(rumble_value, stock_rumble), "default: shake and vibration as in the game");
    check(text_color == stock_text && back_color == 0xCC000000 && near_(*(float *)(subs + 0x988), 0.04f), "default: subtitles as in the game");
    check(run_flash(255, 0) == 255 && near_(run_distort(0x632118, 0.8f), 0.8f) && near_(run_rotate(1), 1) && near_(run_control_rotate(0), -360) && near_(run_control_rotate(0.9f), 288), "default: flashes, distortion and drift as in the game");

    set(0xFFE14D, 1.5f, 1, 0.5f);
    run_shake();
    run_subtitles(0);
    check(near_(angles[0], stock_angle / 2) && near_(angles[2], -stock_angle / 2) && near_(rumble_value, stock_rumble), "50%: half the shake, the same vibration");
    check(text_color == 0xFFFFE14D && name_color == 0xFFAEAEAE && back_color == 0xFF000000, "yellow subtitles, solid background");
    check(near_(*(float *)(subs + 0x988), 0.06f), "150% subtitle size");
    run_subtitles(0);
    check(near_(*(float *)(subs + 0x988), 0.06f), "the size doesn't grow with the next level");
    access_cfg.subtitle_size = 0.5f;
    run_subtitles(0);
    check(near_(*(float *)(subs + 0x988), 0.02f), "50% subtitle size");
    run_subtitles(0.5f);
    check(text_color >> 24 == 127 && (text_color & 0xFFFFFF) == 0xFFE14D, "a colored line still fades out");
    check(run_flash(255, 0) >= 176 && ramp_mid <= 178 && run_flash(0, 0) == 0, "50%: half the white flash, black stays");
    check(near_(run_distort(0x632118, 0.8f), 0.4f) && near_(run_distort(0x6320F0, 1), 0.5f) && near_(run_distort(0x6320BC, 1), 0.5f) &&
          near_(run_distort(0x632064, 1), 0.5f) && near_(run_distort(0x632338, 1), 1), "50%: half the distortion, other effects stay");
    check(near_(run_rotate(20), 10) && near_(run_rotate(-20), -10), "50%: half the control drift");
    check(near_(run_control_rotate(0), 0) && near_(run_control_rotate(0.25f), -90) && near_(run_control_rotate(0.5f), 0) &&
          near_(run_control_rotate(1), 0), "50%: the controls are straight while the effect is off");
    {
        float v, last = run_control_rotate(0), now;
        BOOL smooth = TRUE;
        for (v = 0.001f; v <= 1; v += 0.001f, last = now) {
            now = run_control_rotate(v);
            smooth &= fabs(now - last) < 1 && fabs(now) <= 90.01;
        }
        check(smooth, "50%: the controls turn without jumps, at most half as far");
    }
    set(-1, 1, -1, 0.11f);
    check(near_(run_control_rotate(0), 0) && near_(run_rotate(0), 0), "11%: the controls are straight while the effect is off");

    set(-1, 1, 0, 0);
    run_shake();
    run_subtitles(0);
    check(near_(angles[0], 0) && near_(angles[1], 0) && near_(angles[2], 0) && near_(rumble_value, stock_rumble), "0%: no shake, the same vibration");
    check(back_color >> 24 == 0 && text_color == stock_text, "no subtitle background");
    check(run_flash(255, 0) == 100 && run_distort(0x632118, 1) == 0 && run_rotate(1) == 0, "0%: no flash, distortion or drift");

    /* the ini */
    GetTempPathA(MAX_PATH, ini_path);
    lstrcatA(ini_path, "accessibility_test.ini");
    ini = fopen(ini_path, "w");
    fputs("[Accessibility]\nSubtitleColor=66E0FF\nSubtitleSize=900\nSubtitleBackground=80\nScreenShake=25\nFlashes=-5\n", ini);
    fclose(ini);
    load_accessibility();
    check(access_cfg.subtitle_color == 0x66E0FF && access_cfg.subtitle_size == 2 && access_cfg.subtitle_back < 0 &&
          near_(access_cfg.shake, 0.25f) && access_cfg.flash == 0 && access_cfg.distort == 1 && accessibility_changed(), "ini values are read and limited");
    WritePrivateProfileStringA("Accessibility", "SubtitleSize", "10", ini_path);
    load_accessibility();
    check(access_cfg.subtitle_size == 0.5f, "a size under 50% becomes 50%");
    ini = fopen(ini_path, "w");
    fputs("[Accessibility]\nSubtitleColor=blue\n", ini);
    fclose(ini);
    WritePrivateProfileStringA(NULL, NULL, NULL, ini_path);
    load_accessibility();
    check(!accessibility_changed(), "missing or unreadable values change nothing");
    DeleteFileA(ini_path);
    printf(fails ? "%d FAILED\n" : "all passed\n", fails);
    return fails != 0;
}
