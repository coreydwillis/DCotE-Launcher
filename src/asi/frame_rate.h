/*
 * What goes wrong in the game at other frame rates, found in its code and checked by running that code
 * (tests/game_fixes_test.c). See docs/technical-notes.md, Frame Rate.
 *
 * 1. The clocks. Each of the game's ten clocks adds the frame time to a 32-bit float. Hours into a playthrough a frame is
 *    so small next to the total that the sum is rounded on every frame, so the clock runs fast or slow: more so the higher
 *    the frame rate, and by a few percent at 60 fps. The part that is rounded away is kept here and added to the next frame.
 * 2. Loose objects. A push on one fades by a fixed part per frame, so at 120 fps it'd get about half of the push. With an experimental
 *    cap, the fade follows elapsed time even when a slow frame dips below 60 fps.
 */
typedef struct {
    float delta, elapsed, scale;
    BYTE paused, pad[3];
    float scale2;
} GameClock;

static void __fastcall Hook_ClockTick(GameClock *c, void *edx, float seconds)
{
    static struct { GameClock *clock; float elapsed; double rest; } kept[10];
    double sum;
    int i;

    (void)edx;
    if (c->paused) {
        c->delta = 0.0f;
        return;
    }
    c->delta = c->scale2 * c->scale * seconds;
    for (i = 0; i < 10 && kept[i].clock && kept[i].clock != c; i++) ;
    if (i == 10) {
        c->elapsed += c->delta;
        return;
    }
    /* a savegame or a new level has set the clock */
    if (kept[i].clock != c || kept[i].elapsed != c->elapsed)
        kept[i].rest = 0.0;
    kept[i].clock = c;
    sum = (double)c->elapsed + kept[i].rest + c->delta;
    c->elapsed = kept[i].elapsed = (float)sum;
    kept[i].rest = sum - c->elapsed;
}

#define PUSH_FADE 0.95f     /* the game's own, per frame */
static float push_fade = PUSH_FADE;

typedef void (__fastcall *BodyStep_t)(void *, void *, float);
static BodyStep_t real_body_step;

static void __fastcall Hook_BodyStep(void *body, void *edx, float seconds)
{
    float frames = seconds * 60.0f;
    push_fade = cfg.fps > 60 && frames > 0.0f ? (float)pow(PUSH_FADE, frames) : PUSH_FADE;
    real_body_step(body, edx, seconds);
}

static void init_frame_rate(void)
{
    static const BYTE tick[] = { 0x80, 0x79, 0x0C, 0x00, 0x74, 0x0A, 0x0F, 0x57, 0xC0 };
    static const BYTE step[] = { 0xF3, 0x0F, 0x10, 0x44, 0x24, 0x04, 0x83, 0xEC, 0x50 };
    static const BYTE fade[] = { 0xF3, 0x0F, 0x10, 0x05, 0x74, 0xC1, 0x62, 0x00 };   /* movss xmm0,[0.95] */
    const float *at = &push_fade;

    /* replaced as a whole: the original is never called */
    if (install_detour(0x4D00F0, tick, sizeof(tick), Hook_ClockTick))
        logm("frame rate: clocks fixed");
    if (IsBadReadPtr((void *)0x444CC1, sizeof(fade)) || memcmp((void *)0x444CC1, fade, sizeof(fade)) != 0) {
        logm("frame rate: loose objects: bytes do not match, skipped");
        return;
    }
    real_body_step = (BodyStep_t)install_detour(0x444C80, step, sizeof(step), Hook_BodyStep);
    if (real_body_step)
        write_code((void *)(0x444CC1 + 4), &at, 4);
}
