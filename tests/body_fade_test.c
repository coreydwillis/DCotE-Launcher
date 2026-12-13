#include <windows.h>
#include <assert.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static char mods_dir[MAX_PATH];
static char ini_path[MAX_PATH];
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

#include "../src/asi/game_build.h"
#include "../src/asi/body_fade.h"
#include "../src/asi/script_fixes.h"

static __declspec(naked) void test_zero_result(void)
{
    __asm ret
}

static __declspec(naked) void *lookup_experience_fixture(void *character)
{
    __asm {
        mov eax, [esp+4]
        call check_experience_float_actor
        ret
    }
}

static void verify_experience_lookup(void)
{
    BYTE character[0x180] = { 0 };
    int experience = 1;
    void *state = &experience;
    experience_float_zero = (BYTE *)test_zero_result;
    assert(lookup_experience_fixture(NULL) == NULL);
    assert(lookup_experience_fixture(character) == NULL);
    memcpy(character + 0x17C, &state, sizeof(state));
    assert(lookup_experience_fixture(character) == state);
    init_script_fixes(); /* The fixture's executable is deliberately unsupported. */
    puts("PASS failed experience lookups return zero and valid lookups keep their data");
}

static BYTE actor[0x1CC], death_state[0x14], controller[17 * 0x54];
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

static void __fastcall update_actor(void *self, void *unused)
{
    BYTE *character = self;
    float death_time;
    (void)unused;
    memcpy(&death_time, death_state + 0x10, sizeof(death_time));
    if (death_state[0] && clock_seconds >= death_time + 5.0f)
        character[0x4C] = 1;
}

static void start_combat_death(float time)
{
    const BYTE *state = death_state;
    death_state[0] = 1;
    actor[0x4C] = 0;
    memcpy(death_state + 0x10, &time, sizeof(time));
    memcpy(actor + 0x1A0, &state, sizeof(state));
    clock_seconds = time;
}

static void tick(float time)
{
    clock_seconds = time;
    update_held_bodies(controller, NULL);
}

static void verify_combat_duration(int seconds)
{
    float start = clock_seconds + 1.0f;
    int previous_blends = blends;
    body_hold = seconds;
    actor[0x44]++;
    start_combat_death(start);
    clock_seconds = start + 2.0f;
    hold_animation_body(death_state, NULL, actor);
    tick(start + seconds - 0.5f);
    hold_combat_cleanup(actor, NULL);
    assert(actor[0x4C] == 0 && blends == previous_blends);
    tick(start + seconds);
    hold_combat_cleanup(actor, NULL);
    assert(actor[0x4C] == 0 && blends == previous_blends + 1);
    tick(start + seconds + 5.0f);
    hold_combat_cleanup(actor, NULL);
    assert(actor[0x4C] == 1);
}

static void verify_body_fade_config(void)
{
    char temp[MAX_PATH], folder[MAX_PATH], settings[MAX_PATH], policy[MAX_PATH];
    DWORD length = GetTempPathA(sizeof(temp), temp);
    assert(length > 0 && length < sizeof(temp));
    assert(GetTempFileNameA(temp, "bcf", 0, folder) != 0);
    assert(DeleteFileA(folder) && CreateDirectoryA(folder, NULL));
    assert(sprintf_s(ini_path, sizeof(ini_path), "%s\\CoCHD.ini", folder) > 0);
    assert(sprintf_s(mods_dir, sizeof(mods_dir), "%s\\", folder) > 0);
    assert(sprintf_s(settings, sizeof(settings), "%sSettings", mods_dir) > 0);
    assert(CreateDirectoryA(settings, NULL));
    assert(sprintf_s(policy, sizeof(policy), "%s\\DCoTEBodyFade.ini", settings) > 0);

    assert(configured_body_fade() == 300);
    assert(WritePrivateProfileStringA("Game", "BodyFadeSeconds", "-1", ini_path));
    assert(configured_body_fade() == -1);
    assert(WritePrivateProfileStringA("Bodies", "KeepSeconds", "0", policy));
    assert(configured_body_fade() == 0);
    assert(WritePrivateProfileStringA("Game", "BodyFadeSeconds", "900", ini_path));
    assert(WritePrivateProfileStringA("Bodies", "KeepSeconds", "-1", policy));
    assert(configured_body_fade() == -1);
    assert(WritePrivateProfileStringA("Bodies", "KeepSeconds", "invalid", policy));
    assert(configured_body_fade() == 900);
    assert(DeleteFileA(policy) && configured_body_fade() == 900);
    assert(DeleteFileA(ini_path) && RemoveDirectoryA(settings) && RemoveDirectoryA(folder));
    ini_path[0] = mods_dir[0] = '\0';
}

int main(void)
{
    verify_experience_lookup();
    verify_body_fade_config();
    init_body_fade(); /* The fixture executable does not match the GOG build. */
    strcpy_s((char *)actor + 1, sizeof(actor) - 1, "Police6");
    body_clock = &clock_seconds;
    body_lookup = lookup;
    body_at_index = at_index;
    body_blend = blend;
    body_update = update;
    body_reset = reset;
    body_update_actor = update_actor;
    body_deactivate = deactivate;
    body_hold = 60;

    start_combat_death(0);
    clock_seconds = 2;
    hold_animation_body(death_state, NULL, actor);
    clock_seconds = 5;
    hold_combat_cleanup(actor, NULL);
    assert(actor[0x4C] == 0 && pending_bodies[0].removal_deferred);
    tick(59.9f);
    assert(blends == 0 && removals == 0);
    tick(60);
    assert(blends == 1);
    hold_combat_cleanup(actor, NULL);
    assert(actor[0x4C] == 0);
    tick(65);
    hold_combat_cleanup(actor, NULL);
    assert(actor[0x4C] == 1 && removals == 0);
    tick(150);
    assert(blends == 1); /* Completing cleanup must not requeue the same actor. */

    actor[0x44]++;
    start_combat_death(150);
    clock_seconds = 155;
    hold_combat_cleanup(actor, NULL); /* Some deaths never reach the animation callback. */
    assert(actor[0x4C] == 0);
    tick(209.9f);
    assert(blends == 1);
    tick(210);
    assert(blends == 2);
    tick(215);
    hold_combat_cleanup(actor, NULL);
    assert(actor[0x4C] == 1);

    actor[0x44]++;
    death_state[0] = 0;
    assert(hold_scripted_body(NULL, NULL, actor) == 5.0f);
    assert(hold_scripted_cleanup(NULL, NULL, actor_id) == 1);
    assert(hold_scripted_cleanup(NULL, NULL, actor_id + 1) == 1 && removals == 1);
    for (int slot = 0; slot < 16; slot++)
        controller[0x54 + slot * 0x54] = 1;
    tick(275);
    assert(blends == 2 && removals == 1);
    controller[0x54] = 0;
    tick(276);
    assert(blends == 3 && removals == 1);
    tick(281);
    assert(removals == 2);

    actor[0x44]++;
    hold_animation_body(NULL, NULL, actor);
    actor[0x44]++; /* Same address and name, different actor instance. */
    tick(400);
    assert(blends == 3);

    body_hold = 0;
    start_combat_death(400);
    clock_seconds = 402;
    hold_animation_body(death_state, NULL, actor);
    for (int elapsed = 5; elapsed <= 24 * 60 * 60; elapsed++) {
        tick(400.0f + elapsed);
        hold_combat_cleanup(actor, NULL);
        assert(actor[0x4C] == 0 && blends == 3);
    }
    actor[0x4C] = 1; /* Removal already requested by another system. */
    hold_combat_cleanup(actor, NULL);
    assert(actor[0x4C] == 1);
    actor[0x44]++;
    death_state[0] = 0;
    assert(hold_scripted_body(NULL, NULL, actor) == 5.0f);
    hold_scripted_cleanup(NULL, NULL, actor_id);
    {
        float start = clock_seconds;
        for (int elapsed = 1; elapsed <= 24 * 60 * 60; elapsed++) {
            tick(start + elapsed);
            assert(blends == 3 && removals == 2);
        }
    }
    reset_held_bodies(controller, NULL);
    assert(resets == 1);
    hold_scripted_cleanup(NULL, NULL, actor_id);
    assert(removals == 3);
    verify_combat_duration(300);
    verify_combat_duration(900);
    puts("PASS 60/300/900 second holds and 24 simulated game hours in Never Fade for combat and scripted deaths");
    puts("PASS combat despawn without a death note, scripted cleanup, actor reuse and level reset");
    return 0;
}
