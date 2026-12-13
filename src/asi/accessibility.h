/*
 * Accessibility ([Accessibility] in CoCHD.ini): subtitle color, size and background, and the strength of camera shake,
 * white flashes, view distortion and control drift. Each value scales what the game does; the defaults change nothing,
 * and then nothing is patched. GOG 1.0(A) only: every place is checked first. See docs/fixes/accessibility.md.
 */
static struct {
    int subtitle_color;                 /* 0xRRGGBB, -1 = the game's */
    float subtitle_size;                /* 1 = the game's */
    float subtitle_back;                /* opacity 0..1, -1 = the game's */
    volatile float shake, flash, distort, drift;    /* 0..1, 1 = the game's */
} access_cfg = { -1, 1, -1, 1, 1, 1, 1 };

#define SUBTITLE_BACK_DEFAULT 80        /* MaxPanelOpacity in the game's settings */

typedef void (__fastcall *Self_t)(BYTE *, void *);
typedef void (__fastcall *SelfFloat_t)(BYTE *, void *, float);
typedef void (__fastcall *SelfColor_t)(BYTE *, void *, DWORD);
typedef void (__fastcall *SelfAngle_t)(BYTE *, void *, float, int);
static SelfFloat_t real_subtitle_fade, real_flash_frame;
static SelfAngle_t real_control_rotate;
static float shake_rumble_stock;
static volatile float shake_camera = 1, shake_rumble = 1;

static float ini_percent(const char *key, int def, int min, int max)
{
    int v = GetPrivateProfileIntA("Accessibility", key, def, ini_path);
    return (v < min ? min : v > max ? max : v) / 100.0f;
}

static void load_accessibility(void)
{
    char buf[16], *end;
    unsigned long rgb;
    float back;

    GetPrivateProfileStringA("Accessibility", "SubtitleColor", "default", buf, sizeof(buf), ini_path);
    rgb = strtoul(buf, &end, 16);
    access_cfg.subtitle_color = end == buf + 6 && !*end ? (int)(rgb & 0xFFFFFF) : -1;
    access_cfg.subtitle_size = ini_percent("SubtitleSize", 100, 100, 200);
    back = ini_percent("SubtitleBackground", SUBTITLE_BACK_DEFAULT, 0, 100);
    access_cfg.subtitle_back = back == SUBTITLE_BACK_DEFAULT / 100.0f ? -1 : back;
    access_cfg.shake = ini_percent("ScreenShake", 100, 0, 100);
    access_cfg.flash = ini_percent("Flashes", 100, 0, 100);
    access_cfg.distort = ini_percent("ViewDistortion", 100, 0, 100);
    access_cfg.drift = ini_percent("ControlDrift", 100, 0, 100);
    /* the controller's vibration is worked out from the shake: never quite 0, so it can be scaled back */
    shake_camera = access_cfg.shake > 0.0001f ? access_cfg.shake : 0.0001f;
    shake_rumble = shake_rumble_stock / shake_camera;
}

/* 0x4C43D0 copies the subtitle settings into the subtitle object each time a level starts. */
static void __fastcall Hook_SubtitleSettings(BYTE *subs, void *edx)
{
    ((Self_t)0x4C43D0)(subs, edx);
    *(float *)(subs + 0x988) *= access_cfg.subtitle_size;
    if (access_cfg.subtitle_back >= 0)
        *(float *)(subs + 0x98C) = access_cfg.subtitle_back;
    if (access_cfg.subtitle_color >= 0)
        *(float *)(subs + 0x990) = 1;       /* the game's text is see-through (0.6); a chosen color is solid */
}

/* 0x4C42C0 sets the colors for every step of the fade (0 = shown, 1 = gone). The line is the text at +0x14. */
static void __fastcall Hook_SubtitleFade(BYTE *subs, void *edx, float gone)
{
    real_subtitle_fade(subs, edx, gone);
    if (access_cfg.subtitle_color >= 0) {
        BYTE *text = subs + 0x14;
        DWORD alpha = (DWORD)(BYTE)(int)((1 - gone) * *(float *)(subs + 0x990) * 255);
        (*(SelfColor_t **)text)[3](text, edx, alpha << 24 | (DWORD)access_cfg.subtitle_color);
    }
}

/* 0x4D6A4B, in the shake's update: movss xmm0,[ebx]; mulss xmm0,[esp+2Ch] (strength x distance). The flags stay. */
static __declspec(naked) void shake_wrap(void)
{
    __asm {
        movss xmm0, dword ptr [ebx]
        mulss xmm0, dword ptr [esp + 0x30]
        mulss xmm0, shake_camera
        ret
    }
}

/* 0x4BE5F0 blends the gamma ramp with a flash: 0 = all flash, 1 = the normal picture. +0x70 is 255 for white. */
static void __fastcall Hook_FlashFrame(BYTE *gamma, void *edx, float normal)
{
    if (gamma[0x70])
        normal = 1 - (1 - normal) * access_cfg.flash;
    real_flash_frame(gamma, edx, normal);
}

/* SetStrength (vtable slot 4) of the post-effects that only the insanity effects use */
static void __fastcall Hook_DistortStrength(BYTE *effect, void *edx, float strength)
{
    ((SelfFloat_t)0x4649C0)(effect, edx, strength * access_cfg.distort);
}

/* 0x53E4E0 turns the directions of the player's controls, in degrees, for dizziness and Control Rotate. The game calls it
   every frame, and Control Rotate goes from -360 to 360: it rests at -360, a whole turn. So the distance from straight is
   scaled, not the angle itself. */
static void __fastcall Hook_ControlRotate(BYTE *controls, void *edx, float angle, int mode)
{
    float drift = access_cfg.drift;

    if (drift != 1) {
        float turn = (float)fmod(fabs(angle), 360);
        if (turn > 180)
            turn = 360 - turn;
        angle = (angle < 0 ? -turn : turn) * drift;
    }
    real_control_rotate(controls, edx, angle, mode);
}

static BOOL code_is(DWORD address, const char *bytes, SIZE_T n)
{
    return !IsBadReadPtr((void *)address, n) && memcmp((void *)address, bytes, n) == 0;
}

static void patch_accessibility(void)
{
    static const DWORD distort[] = { 0x632118, 0x6320F0, 0x6320BC, 0x632064 };    /* blur, motion, warp, vertigo */
    void *strength = (void *)Hook_DistortStrength;
    const volatile float *rumble = &shake_rumble;
    BOOL subs = FALSE, shake = FALSE, warp = FALSE;
    int i;

    if (code_is(0x4C4599, "\xE8\x32\xFE\xFF\xFF", 5) && code_is(0x4C43D0, "\x56\x8B\xF1\xE8", 4)) {
        real_subtitle_fade = (SelfFloat_t)install_detour(0x4C42C0,
            (const BYTE *)"\x83\xEC\x08\xF3\x0F\x10\x05\xA8\x96\x62\x00", 11, Hook_SubtitleFade);
        if (real_subtitle_fade) {
            put_call((BYTE *)0x4C4599, (void *)Hook_SubtitleSettings, 0);
            subs = TRUE;
        }
    }
    if (code_is(0x4D6A4B, "\xF3\x0F\x10\x03\xF3\x0F\x59\x44\x24\x2C", 10) &&
        code_is(0x4D6D37, "\xF3\x0F\x59\x05\x5C\x9B\x68\x00", 8)) {
        shake_rumble_stock = *(float *)0x689B5C;
        shake_rumble = shake_rumble_stock / shake_camera;
        write_code((BYTE *)0x4D6D3B, &rumble, 4);
        put_call((BYTE *)0x4D6A4B, (void *)shake_wrap, 5);
        shake = TRUE;
    }
    real_flash_frame = (SelfFloat_t)install_detour(0x4BE5F0, (const BYTE *)"\x81\xEC\x14\x06\x00\x00", 6, Hook_FlashFrame);
    if (code_is(0x4649C0, "\xF3\x0F\x10\x44\x24\x04\xF3\x0F\x10\x0D\xA8\x96\x62\x00", 14)) {
        warp = TRUE;
        for (i = 0; i < 4; i++)
            if (!code_is(distort[i] + 16, "\xC0\x49\x46\x00", 4))
                warp = FALSE;
        for (i = 0; warp && i < 4; i++)
            write_code((BYTE *)distort[i] + 16, &strength, 4);
    }
    real_control_rotate = (SelfAngle_t)install_detour(0x53E4E0,
        (const BYTE *)"\x56\x8B\xB1\xCC\x01\x00\x00", 7, Hook_ControlRotate);
    logm("accessibility: subtitles %d, shake %d, flashes %d, distortion %d, drift %d", subs, shake,
         real_flash_frame != NULL, warp, real_control_rotate != NULL);
}

static BOOL accessibility_changed(void)
{
    return access_cfg.subtitle_color >= 0 || access_cfg.subtitle_size != 1 || access_cfg.subtitle_back >= 0 ||
           access_cfg.shake != 1 || access_cfg.flash != 1 || access_cfg.distort != 1 || access_cfg.drift != 1;
}
