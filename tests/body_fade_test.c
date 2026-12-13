#include <windows.h>
#include <assert.h>
#include <stdio.h>
#include <string.h>

static char mods_dir[MAX_PATH];
static void logm(const char *format, ...) { (void)format; }
static BOOL cheat_check(BYTE *base, DWORD size, DWORD rva, const void *expected, size_t length)
{
    (void)base; (void)size; (void)rva; (void)expected; (void)length;
    return FALSE;
}
static void put_call(BYTE *at, void *target, int nops)
{
    (void)at; (void)target; (void)nops;
    assert(!"offline test must not patch code");
}

#include "../src/asi/body_fade.h"

static BYTE actor[0x50], controller[17 * 0x54];
static float clock_seconds;
static int blends, removals, resets;
static const int actor_id = 75;

static void *__cdecl lookup(const char *name)
{
    return strcmp(name, "Police6") == 0 ? actor : NULL;
}

static void *__fastcall at_index(void *registry, void *unused, int id)
{
    (void)registry; (void)unused;
    return id == actor_id ? actor : NULL;
}

static void __fastcall blend(void *self, void *unused, const char *name, float alpha, float duration)
{
    (void)unused;
    assert(self == controller && lookup(name) == actor && alpha == 0.0f && duration == 5.0f);
    blends++;
}

static BYTE __fastcall deactivate(void *self, void *unused, int id)
{
    (void)self; (void)unused; (void)id;
    removals++;
    return 1;
}

static void __fastcall update(void *self, void *unused) { (void)self; (void)unused; }
static void __fastcall reset(void *self, void *unused) { (void)self; (void)unused; resets++; }

static void tick(float time)
{
    clock_seconds = time;
    update_held_bodies(controller, NULL);
}

int main(void)
{
    init_body_fade(); /* With no mods directory the patch is skipped. */
    strcpy_s((char *)actor + 1, sizeof(actor) - 1, "Police6");
    body_clock = &clock_seconds;
    body_lookup = lookup;
    body_at_index = at_index;
    body_blend = blend;
    body_update = update;
    body_reset = reset;
    body_deactivate = deactivate;
    body_hold = 60;

    hold_animation_body(NULL, NULL, actor);
    tick(59.9f);
    assert(blends == 0 && removals == 0);
    tick(60);
    assert(blends == 1);
    tick(65);
    assert(removals == 0);

    assert(hold_scripted_body(NULL, NULL, actor) == 5.0f);
    assert(hold_scripted_cleanup(NULL, NULL, actor_id) == 1);
    assert(hold_scripted_cleanup(NULL, NULL, actor_id + 1) == 1 && removals == 1);
    for (int slot = 0; slot < 16; slot++)
        controller[0x54 + slot * 0x54] = 1;
    tick(125);
    assert(blends == 1 && removals == 1);
    controller[0x54] = 0;
    tick(126);
    assert(blends == 2 && removals == 1);
    tick(131);
    assert(removals == 2);

    hold_animation_body(NULL, NULL, actor);
    actor[0x44]++; /* Same address and name, different actor instance. */
    tick(200);
    assert(blends == 2);

    body_hold = 0;
    hold_animation_body(NULL, NULL, actor);
    assert(hold_scripted_body(NULL, NULL, actor) == 5.0f);
    hold_scripted_cleanup(NULL, NULL, actor_id);
    tick(1000);
    assert(blends == 2 && removals == 2);
    reset_held_bodies(controller, NULL);
    assert(resets == 1);
    hold_scripted_cleanup(NULL, NULL, actor_id);
    assert(removals == 3);
    puts("PASS timed combat and script fades, full fade controller, actor reuse and level reset");
    return 0;
}
