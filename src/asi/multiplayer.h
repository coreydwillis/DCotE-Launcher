/* Multiplayer preview, for the Windows game: connects src/multiplayer to the game's own functions. See
 * docs/multiplayer.md. Off unless the launcher wrote a session file (Engine\multiplayer-session.txt) for this start. */
#include "../multiplayer/mp_game.h"
#include <intrin.h>
#pragma intrinsic(_ReturnAddress)

#define MP_REGISTRY 0x008AAE10u
#define MP_VIDEO_JUMP 0x004B2364u       /* jne: past the intro videos when SkipVideos is on */

typedef void (__fastcall *MpCreateModel_t)(void *registry, void *edx, const char *name, int type, int variant);
typedef int32_t (__fastcall *MpAddCharacter_t)(void *registry, void *edx, int player, const char *name, const char *script, const char *model);
typedef void (__fastcall *MpById_t)(void *registry, void *edx, int32_t id);
typedef void (__fastcall *MpMoveTo_t)(void *mover, void *edx, void *point, int run, int a, int ctx, int suspend, int b, int c);
typedef void (__fastcall *MpTeleport_t)(void *mover, void *edx, void *point);
typedef void *(*MpGame_t)(void);
typedef const float *(__fastcall *MpCameraRotation_t)(void *camera, void *edx);
typedef void (__cdecl *MpPlayerTeleport_t)(float x, float y, float z, float w, const void *point, int convert_rotation);
typedef void (__fastcall *MpStartLevel_t)(void *menus, void *edx, const char *level);
typedef float *(__fastcall *MpCamFacing_t)(void *camera, void *edx);
typedef BYTE (__fastcall *MpDeath_t)(void *death, void *edx, void *character);
typedef void (__fastcall *MpDoorMove_t)(void *door, void *edx, int at_once, void *script);
typedef void (__fastcall *MpToggle_t)(void *object, void *edx, int on);
typedef int (__fastcall *MpLookup_t)(void *object, void *edx, const char *name);
typedef int (__fastcall *MpPickup_t)(void *registry, void *edx, const char *name, int type);
typedef uint32_t (__fastcall *MpItem_t)(void *inventory, void *edx, int id);
typedef void (__fastcall *MpAddItem_t)(void *inventory, void *edx, int id, int count, int notify);
typedef int (__fastcall *MpRunScript_t)(void *scripts, void *edx, const char *path);
typedef void (__fastcall *MpPoolSize_t)(void *pool, void *edx, DWORD count, DWORD lasting);
typedef char (__fastcall *MpGetInt_t)(void *scripts, void *edx, const char *name, int32_t *value, int persistent);

#define MP_ADD_CHARACTER 0x005C9B20u    /* the registry's AddCharacter: thiscall (player, name, script, model), ret 0x10 */
static MpAddCharacter_t mp_real_add_character;
/* a level adds a character: co-op enemies keep its name, script and model to make a second of it (#203) */
static int32_t __fastcall mp_add_character_hook(void *registry, void *edx, int player, const char *name, const char *script,
                                                const char *model)
{
    if (name && script && model && !IsBadStringPtrA(name, 64) && !IsBadStringPtrA(script, MAX_PATH) &&
        !IsBadStringPtrA(model, 64))
        mpg_character_added(player & 0xFF, name, script, model);
    return mp_real_add_character(registry, edx, player, name, script, model);
}

#define MP_VM_DISPATCH 0x00608BC0u      /* the script functions' dispatcher: cdecl (number, script context), the result */
#define MP_VM_VALUES 0x008AA554u        /* the scripts' values: 0x5AE060 gives one, 0x5AE0F0 takes it back */
typedef uint32_t (__cdecl *MpVmDispatch_t)(int id, void *ctx);
static MpVmDispatch_t mp_real_vm_dispatch;

/* argument i of a call's n: a value (a type byte, then 4 bytes) on the context's stack (+0xC, its count at +0x8C),
   the last argument on top */
static uint32_t mp_vm_arg(uint32_t ctx, int n, int i, int type)
{
    uint32_t count, value;
    if (IsBadReadPtr((void *)ctx, 0xC0))
        return 0;
    count = *(uint32_t *)(ctx + 0x8C);
    if (count < (uint32_t)n || count > 32)
        return 0;
    value = *(uint32_t *)(ctx + 0xC + 4 * (count - (uint32_t)n + (uint32_t)i));
    return value && !IsBadReadPtr((void *)value, 5) && *(BYTE *)value == type ? value : 0;
}

/* a player-only call of a mirrored script (#231): its arguments come off the stack and are freed, as the function would
   have, and the result is a new value of 0 (1.0 for a float) */
static uint32_t mp_vm_mute(uint32_t ctx, int row)
{
    typedef void *(__fastcall *MpNewValue_t)(void *pool, void *edx);
    typedef void (__fastcall *MpFreeValue_t)(void *pool, void *edx, void *value);
    uint32_t *count = (uint32_t *)(ctx + 0x8C), k;
    BYTE *result;
    float one = 1.0f;
    for (k = 0; k < mpg_muted[row].args && *count > 0 && *count <= 32; k++) {
        uint32_t value = *(uint32_t *)(ctx + 0xC + 4 * (*count - 1));
        *count -= 1;
        if (value)
            ((MpFreeValue_t)0x005AE0F0)((void *)MP_VM_VALUES, NULL, (void *)value);
    }
    result = (BYTE *)((MpNewValue_t)0x005AE060)((void *)MP_VM_VALUES, NULL);
    if (result) {
        result[0] = mpg_muted[row].real ? 1 : 2;
        if (mpg_muted[row].real)
            memcpy(result + 1, &one, 4);
        else
            memset(result + 1, 0, 4);
    }
    return (uint32_t)result;
}

/* a level script calls one of the game's script functions: the ones that set an object's state are shared (#230), and
   a mirrored script's player-only ones do nothing (#231) */
static uint32_t __cdecl mp_vm_dispatch(int id, void *ctx)
{
    int shape = mpg.on && !mpg.wc_applying ? mpg_world_command_shape((uint32_t)id) : 0;
    if (mpg.on && ctx && !IsBadReadPtr(ctx, 0xC0)) {
        const char *script = *(const char **)((uint32_t)ctx + 0xBC);
        int row = mpg_vm_muted((uint32_t)id, script && !IsBadStringPtrA(script, 256) ? script : NULL);
        if (row >= 0)
            return mp_vm_mute((uint32_t)ctx, row);
    }
    if (shape) {
        int n = shape == MPG_WC_NAME_TWO ? 3 : 2;
        uint32_t c = (uint32_t)ctx, name = mp_vm_arg(c, n, 0, 3), a = mp_vm_arg(c, n, 1, 2),
                 b = n == 3 ? mp_vm_arg(c, n, 2, 2) : a;
        const char *text = name ? *(const char **)(name + 1) : NULL, *script = *(const char **)(c + 0xBC);
        if (a && b && text && !IsBadStringPtrA(text, MP_KEY))
            mpg_world_command((uint32_t)id, script && !IsBadStringPtrA(script, 256) ? script : NULL, text,
                              *(int32_t *)(a + 1), *(int32_t *)(b + 1), GetTickCount());
    }
    return mp_real_vm_dispatch(id, ctx);
}

/* calls a script function as a level script would: a context of its own (only the stack is read, and the caller's
   script for a message), values from the scripts' own (0x5B16E0 copies a name into their strings) */
static int mp_vm_call(uint32_t id, const char *name, int count, const int32_t *numbers)
{
    static uint32_t ctx[0x100 / 4];
    BYTE from[8];
    int k;
    void *value;
    uint32_t result;
    if (!mp_real_vm_dispatch || count < 0 || count > 4)
        return 0;
    memset(ctx, 0, sizeof ctx);
    for (k = 0; k <= count; k++) {
        value = ((void *(__fastcall *)(void *, void *))0x005AE060)((void *)MP_VM_VALUES, NULL);
        if (!value)
            return 0;   /* the values made so far stay with the scripts: they'd assert sooner than leak */
        from[0] = k ? 2 : 3;
        if (k)
            memcpy(from + 1, &numbers[k - 1], 4);
        else
            memcpy(from + 1, &name, 4);
        ((void (__fastcall *)(void *, void *, const void *))0x005B16E0)(value, NULL, from);
        ctx[(0xC >> 2) + k] = (uint32_t)value;
    }
    ctx[0x8C >> 2] = (uint32_t)count + 1;
    result = mp_real_vm_dispatch((int)id, ctx);
    if (result)
        ((void (__fastcall *)(void *, void *, uint32_t))0x005AE0F0)((void *)MP_VM_VALUES, NULL, result);
    return 1;
}

#define MP_POOL_SIZE 0x00565BC0u        /* a static pool's places: thiscall (count, lasting); the level's StaticPools */
static MpPoolSize_t mp_real_pool_size;
static void *install_detour(DWORD address, const BYTE *expected, SIZE_T length, void *hook);

static uint32_t mp_rd32(uint32_t at);

/* 0x4A6FA0: MoveAI::GetCurrentZones (thiscall, 0 args, returns 64-bit zone bitmask in eax:edx).
 * When an actor stands off the navigation mesh (mesh == -1, gone, or poly out of range), the game only asserts
 * and crashes at 0x4A6FD4 ([esi+0x10]) or 0x4A7007 ([esi]). Return 0 cleanly so off-mesh characters never crash. */
#define MP_ACTOR_ZONES 0x004A6FA0u
typedef uint64_t (__fastcall *MpActorZones_t)(void *actor, void *edx);
static MpActorZones_t mp_real_actor_zones;
static uint64_t __fastcall mp_actor_zones(void *actor, void *edx)
{
    uint32_t a = (uint32_t)actor;
    if (a && !IsBadReadPtr((void *)a, 12)) {
        uint32_t mesh = *(uint32_t *)(a + 4), poly = *(uint32_t *)(a + 8), list = mp_rd32(MPG_NAV_MESHES);
        if (list && mesh != 0xFFFFFFFFu) {
            uint32_t data = mp_rd32(list), count = mp_rd32(list + 0xC);
            if (data && mesh < count) {
                uint32_t nav = mp_rd32(data + 4u * mesh);
                if (nav && poly < mp_rd32(nav + 0x10) && mp_rd32(nav + 0x14))
                    return mp_real_actor_zones(actor, edx);
            }
        }
    }
    return 0;
}

/* the level sets its pools' sizes (0x4CF2C0): in a session, room for the other players' characters (mpg_pool_size) */
static void __fastcall mp_pool_size(void *pool, void *edx, DWORD count, DWORD lasting)
{
    DWORD size = mpg_pool_size(count, lasting != 0);
    if (size != count) {
        const char *name = *(const char **)((BYTE *)pool + 0x28);
        logm("multiplayer: %s pool %lu places, %lu in this session", name && !IsBadStringPtrA(name, 64) ? name : "a",
             count, size);
    }
    mp_real_pool_size(pool, edx, size, lasting);
}

static float mp_point[4];
static char mp_script[MAX_PATH], mp_name[64], mp_model[64];

static uint32_t mp_rd32(uint32_t at) { return IsBadReadPtr((void *)at, 4) ? 0 : *(uint32_t *)at; }
static float mp_rdf(uint32_t at) { return IsBadReadPtr((void *)at, 4) ? 0.0f : *(float *)at; }
static void mp_wrf(uint32_t at, float v) { *(float *)at = v; }

/* the game keeps the strings it is given: copies that live as long as the game */
static void mp_create_model(const char *name, int type, int variant)
{
    char *copy = _strdup(name);
    if (copy)
        ((MpCreateModel_t)0x005C9BF0)((void *)MP_REGISTRY, NULL, copy, type, variant);
}
static int32_t mp_add_character(const char *name, const char *script, const char *model)
{
    lstrcpynA(mp_name, name, sizeof mp_name);
    lstrcpynA(mp_script, script, sizeof mp_script);
    lstrcpynA(mp_model, model, sizeof mp_model);
    return ((MpAddCharacter_t)0x005C9B20)((void *)MP_REGISTRY, NULL, 0, mp_name, mp_script, mp_model);
}
static void mp_activate(int32_t id) { ((MpById_t)0x005C9960)((void *)MP_REGISTRY, NULL, id); }
static void mp_deactivate(int32_t id) { ((MpById_t)0x005C99F0)((void *)MP_REGISTRY, NULL, id); }
/* as MoveToPositionWithoutSuspend: no script waits for it (context 0) */
static void mp_move_to(uint32_t mover, uint32_t point, int run)
{
    ((MpMoveTo_t)0x005BD970)((void *)mover, NULL, (void *)point, run ? 1 : 0, 0, 0, 0, 0, 1);
}
static void mp_teleport(uint32_t mover, uint32_t point) { ((MpTeleport_t)0x005BD5F0)((void *)mover, NULL, (void *)point); }

/* The stock PlayerTeleportXb script command moves Jack through the camera/physics path.
 * The AI teleport above expects a navigation actor Jack does not have. */
static int mp_teleport_player(uint32_t point)
{
    void *camera = ((MpGame_t)0x00540EC0)();
    const float *rotation = camera ? ((MpCameraRotation_t)0x0045D130)(camera, NULL) : NULL;
    if (!rotation)
        return 0;
    ((MpPlayerTeleport_t)0x005F2AA0)(rotation[0], rotation[1], rotation[2], rotation[3], (const void *)point, 0);
    return 1;
}
static void mp_start_level(const char *level)
{
    static char copy[MP_LEVEL];
    lstrcpynA(copy, level, sizeof copy);
    /* as the game's level select (menu action 2): start the level by name, on the menu manager */
    ((MpStartLevel_t)0x0040EA10)(((MpGame_t)0x0040FED0)(), NULL, copy);
}
static void mp_log(const char *text) { logm("multiplayer: %s", text); }
/* where the camera looks: the camera (0x540EC0, a static at 0x7AB310) turns its forward axis (0x53E030) */
static int mp_view(MpVec *dir)
{
    void *camera = ((MpGame_t)0x00540EC0)();
    const float *f = camera ? ((MpCamFacing_t)0x0053E030)(camera, NULL) : NULL;
    if (!f)
        return 0;
    dir->x = f[0];
    dir->y = f[1];
    dir->z = f[2];
    return 1;
}

/* as the script function Kill (0x5B8620): CoCCharacterDeath on the character's death state */
static void mp_kill(uint32_t character)
{
    void *death = (void *)mp_rd32(character + MPG_CHAR_DEATH);
    if (death)
        ((MpDeath_t)0x0059B240)(death, NULL, (void *)character);
}

/* as SetDoorOpen (0x5F5D30): the door's +0x50 opens it, +0x54 closes it; no script waits for it */
static void mp_door(uint32_t door, int open)
{
    uint32_t vtable = mp_rd32(door), fn = vtable ? mp_rd32(vtable + (open ? 0x50 : 0x54)) : 0;
    if (fn)
        ((MpDoorMove_t)fn)((void *)door, NULL, 1, NULL);
}

/* D_SetDoorLocked uses the door's lock and unlock methods, independently of opening it. */
static void mp_lock(uint32_t door, int locked)
{
    ((void (__fastcall *)(void *, void *))(locked ? 0x004FDD10 : 0x004FDD20))((void *)door, NULL);
}

static int mp_inventory(const char *name, int change)
{
    void *inventory = ((MpGame_t)0x0042ADD0)();
    int id = ((MpLookup_t)0x0042B320)(inventory, NULL, name);
    if (id < 0 || id >= 64)
        return -1;
    if (change > 0)
        ((MpAddItem_t)0x0042A090)(inventory, NULL, id, 1, 1);
    else if (change < 0)
        ((MpById_t)0x0042A370)(inventory, NULL, id);
    return ((MpItem_t)0x0042A020)(inventory, NULL, id) != 0;
}

static int mp_hide_pickup(const char *name)
{
    uint32_t pickup = (uint32_t)((MpPickup_t)0x004FA810)(((MpGame_t)0x004FD170)(), NULL, name, 0x12);
    if (!pickup || !mp_rd32(pickup + 0x5C))
        return 0;
    ((MpToggle_t)0x0051A890)((void *)pickup, NULL, 0);
    return 1;
}

/* the game starts a level script (0x4895A0, thiscall (path)): one a level object starts (a trigger walked into) may be
   played in every game (#231) */
#define MP_GAME_SCRIPT 0x004895A0u
static MpRunScript_t mp_real_game_script;
static int __fastcall mp_game_script(void *scripts, void *edx, const char *path)
{
    if (mpg.on && (uint32_t)_ReturnAddress() == MPG_HOOK_RETURN && path && !IsBadStringPtrA(path, MAX_PATH))
        mpg_hook_script(path, GetTickCount());
    return mp_real_game_script(scripts, edx, path);
}

static int mp_run_script(const char *path)
{
    return ((MpRunScript_t)0x004895A0)(((MpGame_t)0x00489BB0)(), NULL, path) != 0;
}

/* A level script's global number (D_SetGlobalInt). 0x488F00 asserts when the level's
   number store isn't made yet, so that is checked first. */
static int mp_global_int(const char *name, int32_t *value)
{
    uint32_t scripts = (uint32_t)((MpGame_t)0x00489BB0)();
    *value = 0;
    if (!scripts || !mp_rd32(scripts + 0x11EC + 4))
        return 0;
    return ((MpGetInt_t)0x00488F00)((void *)scripts, NULL, name, value, 0) != 0;
}

/* The difficulty (1 easy to 4 mythos) where the main menu's difficulty screen puts it: +0x668 of the object
   0x4B1B80 returns (D_GetDifficultyLevel reads it there). */
static void mp_set_difficulty(int level)
{
    uint32_t settings = (uint32_t)((MpGame_t)0x004B1B80)();
    if (settings && !IsBadWritePtr((void *)(settings + 0x668), 4))
        *(int32_t *)(settings + 0x668) = level;
}

/* A hit on this game's player, as PlayerApplyDamage makes it: 0x24 bytes of damage (+0 where, 2 the torso; +4 the part
   of full health; +0x10 the kind, 1 a bullet) to 0x580C90 on the wound manager (0x580730) */
static void mp_hurt_player(float part)
{
    uint32_t damage[9] = { 0 };
    void *wounds = ((MpGame_t)0x00580730)();
    if (!wounds)
        return;
    damage[0] = 2;
    memcpy(&damage[1], &part, 4);
    damage[4] = 1;
    ((void (__fastcall *)(void *, void *, void *))0x00580C90)(wounds, NULL, damage);
}

static int mp_catchup_pressed(void)
{
    return GetForegroundWindow() == *(HWND *)0x006C8044 && (GetAsyncKeyState(VK_F10) & 0x8000) != 0;
}

static void mp_scene_object(int type, const char *name)
{
    uint32_t object = (uint32_t)((MpPickup_t)0x004FA810)(((MpGame_t)0x004FD170)(), NULL, name, type);
    if (!object)
        return;
    if (type == MPG_SCENE_PLANAR)
        ((MpToggle_t)0x0050DEC0)((void *)object, NULL, 0);
    else if (type == MPG_SCENE_ANIMATION)
        ((float (__fastcall *)(void *, void *))0x00516AC0)((void *)object, NULL);
    else if (type == MPG_SCENE_STATIC && mp_rd32(object + 0x2C) && mp_rd32(object + 0x30)) {
        ((MpToggle_t)0x00510F50)((void *)object, NULL, 0);
        ((MpToggle_t)0x00510F30)((void *)object, NULL, 0);
    }
}

/* the level's object of this type and name: 0x4FA810 on the level's objects (0x4FD170), as mp_hide_pickup finds one */
static uint32_t mp_find_object(int type, const char *name)
{
    return (uint32_t)((MpPickup_t)0x004FA810)(((MpGame_t)0x004FD170)(), NULL, name, type);
}

/* the text that cochd.c draws over each frame (draw_notice), "" for none. Both run on the game's thread. */
static char mp_notice_text[200];
static void mp_notice(const char *text)
{
    lstrcpynA(mp_notice_text, text ? text : "", sizeof mp_notice_text);
}

static void mp_wake(void)
{
    HWND w = *(HWND *)0x006C8044;   /* the game's application (0x6C8040) +4: its window */
    if (w)
        SendMessageA(w, WM_ACTIVATEAPP, TRUE, 0);
}

static void mp_overlay_sync_roster(uint32_t now)
{
    int i, count = 0;
    (void)now;
    if (!mpg.on) {
        mpg.overlay.roster_count = 0;
        return;
    }
    if (mpg.net.slot >= 0 && count < MP_OVL_ROSTER_MAX) {
        MpOverlayRosterEntry *e = &mpg.overlay.roster[count++];
        e->slot = mpg.net.slot;
        mp_ovl_copy(e->name, sizeof e->name, mpg.net.cfg.name[0] ? mpg.net.cfg.name : "Player");
        mp_ovl_copy(e->level, sizeof e->level, mpg.net.cfg.level);
        e->team = 0;
        e->score = 0;
        e->ping_ms = -1;
        e->alive = 1;
    }
    for (i = 0; i < MP_MAX_PLAYERS && count < MP_OVL_ROSTER_MAX; i++) {
        if (i == mpg.net.slot || !mpg.net.peers[i].used)
            continue;
        {
            MpOverlayRosterEntry *e = &mpg.overlay.roster[count++];
            e->slot = i;
            mp_ovl_copy(e->name, sizeof e->name, mpg.net.peers[i].name[0] ? mpg.net.peers[i].name : "Player");
            e->level[0] = 0;
            e->team = 0;
            e->score = 0;
            e->ping_ms = -1;
            e->alive = 1;
        }
    }
    mpg.overlay.roster_count = count;
}

static void mp_overlay_run_action(MpOverlayAction act)
{
    uint32_t now = GetTickCount();
    switch (act) {
    case MP_OVL_ACT_TELEPORT: {
        MpVec target;
        int slot = mpg_catchup_target(now, &target);
        if (slot >= 0 && mpg_move_player(target)) {
            char msg[MP_OVL_LINE_MAX];
            snprintf(msg, sizeof msg, "Teleported to %s.",
                     mpg.net.peers[slot].name[0] ? mpg.net.peers[slot].name : "player");
            mp_ovl_push_feed(&mpg.overlay, msg, 2, now, MP_OVL_FEED_MS);
            mpg.overlay.show_menu = 0;
        } else {
            mp_ovl_push_feed(&mpg.overlay, "No player available to teleport to.", 3, now, MP_OVL_FEED_MS);
        }
        break;
    }
    case MP_OVL_ACT_LEAVE: {
        int i;
        mpg.overlay.show_menu = 0;
        mpg.overlay.show_roster = 0;
        if (mpg.on) {
            mpg_say("leaving multiplayer session from quick menu");
            if (mpg.net.cfg.role == MP_JOIN && mpg.net.slot >= 0)
                mp_send_kind(&mpg.net, MSG_LEAVE, mpg.net.slot, &mpg.net.host);
            for (i = 1; mpg.net.cfg.role == MP_HOST && i < MP_MAX_PLAYERS; i++)
                if (mpg.net.peers[i].used)
                    mp_send_kind(&mpg.net, MSG_LEAVE, 0, &mpg.net.peers[i].addr);
            if (mpg.status_path[0]) {
                FILE *f = fopen(mpg.status_path, "w");
                if (f) {
                    fputs("state=ended\n", f);
                    fclose(f);
                }
            }
            mpg_end();
        }
        break;
    }
    case MP_OVL_ACT_SAVE_COOP:
        if (mpg.coop_slot > 0) {
            if (mpg_coop_save_now())
                mp_ovl_push_feed(&mpg.overlay, "Co-op world saved.", 2, now, MP_OVL_FEED_MS);
            else
                mp_ovl_push_feed(&mpg.overlay, "Co-op save failed or not ready.", 3, now, MP_OVL_FEED_MS);
        } else {
            mp_ovl_push_feed(&mpg.overlay, "No co-op save slot selected.", 3, now, MP_OVL_FEED_MS);
        }
        break;
    case MP_OVL_ACT_DIFFICULTY: {
        static const char *const names[5] = { "", "Easy", "Normal", "Hard", "Mythos" };
        int next = mpg.net.cfg.difficulty + 1;
        if (next < 1 || next > 4)
            next = 1;
        if (mpg_rule_set_difficulty(next)) {
            char msg[MP_OVL_LINE_MAX];
            snprintf(msg, sizeof msg, "Difficulty set to %s (applies next load).", names[next]);
            mp_ovl_push_feed(&mpg.overlay, msg, 0, now, MP_OVL_FEED_MS);
        } else {
            mp_ovl_push_feed(&mpg.overlay, "Only the host can change rules.", 3, now, MP_OVL_FEED_MS);
        }
        break;
    }
    case MP_OVL_ACT_FRIENDLY_FIRE: {
        int next = !mpg.net.cfg.friendly_fire;
        if (mpg_rule_set_ff(next))
            mp_ovl_push_feed(&mpg.overlay,
                             next ? "Friendly fire: ON" : "Friendly fire: OFF",
                             0, now, MP_OVL_FEED_MS);
        else
            mp_ovl_push_feed(&mpg.overlay, "Only the host can change rules.", 3, now, MP_OVL_FEED_MS);
        break;
    }
    case MP_OVL_ACT_COOP_ENEMIES: {
        int next = !mpg.net.cfg.coop_enemies;
        if (mpg_rule_set_enemies(next))
            mp_ovl_push_feed(&mpg.overlay,
                             next ? "Twice the enemies: ON (next load)" : "Twice the enemies: OFF (next load)",
                             0, now, MP_OVL_FEED_MS);
        else
            mp_ovl_push_feed(&mpg.overlay, "Only the host can change rules.", 3, now, MP_OVL_FEED_MS);
        break;
    }
    case MP_OVL_ACT_START_ROUND:
    case MP_OVL_ACT_STOP_ROUND:
        mp_ovl_push_feed(&mpg.overlay, "Round controls are not yet wired for this mode.", 3, now, MP_OVL_FEED_MS);
        break;
    default:
        break;
    }
}

static int mp_overlay_handle_key(UINT msg, WPARAM wp, LPARAM lp)
{
    int repeated = (lp & (1 << 30)) != 0;
    if (!mpg.on)
        return 0;
    if (msg == WM_KEYDOWN && !repeated) {
        if (wp == VK_F9) {
            mpg.overlay.show_roster = !mpg.overlay.show_roster;
            return 1;
        }
        if (wp == VK_F2) {
            mpg.overlay.show_menu = !mpg.overlay.show_menu;
            if (mpg.overlay.show_menu)
                mp_ovl_build_menu(&mpg.overlay, mpg.net.cfg.role == MP_HOST);
            else
                mpg.overlay.leave_confirm = 0;
            return 1;
        }
    }
    if (!mpg.overlay.show_menu)
        return 0;
    if (msg == WM_KEYDOWN) {
        if (wp == VK_ESCAPE) {
            mpg.overlay.show_menu = 0;
            mpg.overlay.leave_confirm = 0;
            return 1;
        }
        if (wp == VK_UP || wp == 'W') {
            mp_ovl_menu_move(&mpg.overlay, -1);
            return 1;
        }
        if (wp == VK_DOWN || wp == 'S') {
            mp_ovl_menu_move(&mpg.overlay, 1);
            return 1;
        }
        if ((wp == VK_RETURN || wp == VK_SPACE) && !repeated) {
            MpOverlayAction act = mp_ovl_menu_confirm(&mpg.overlay);
            if (act != MP_OVL_ACT_NONE)
                mp_overlay_run_action(act);
            return 1;
        }
        return 1;
    }
    if (msg == WM_KEYUP || msg == WM_CHAR)
        return 1;
    return 0;
}

/* each frame, after the game has shown it */
static void mp_frame(void)
{
    if (mpg.on) {
        uint32_t now = GetTickCount();
        mpg_frame(now);
        mp_overlay_sync_roster(now);
    }
}

/* the game is closing: tell the others (no clean-up of the network: this is the end of the process) */
static void mp_quit(void)
{
    int i;
    if (!mpg.on)
        return;
    mpg_say("the game closes");
    mpg_coop_save_now();
    mpg.on = 0;
    if (mpg.net.cfg.role == MP_JOIN && mpg.net.slot >= 0)
        mp_send_kind(&mpg.net, MSG_LEAVE, mpg.net.slot, &mpg.net.host);
    for (i = 1; mpg.net.cfg.role == MP_HOST && i < MP_MAX_PLAYERS; i++)
        if (mpg.net.peers[i].used)
            mp_send_kind(&mpg.net, MSG_LEAVE, 0, &mpg.net.peers[i].addr);
    if (mpg.status_path[0]) {
        FILE *f = fopen(mpg.status_path, "w");
        if (f) {
            fputs("state=ended\n", f);
            fclose(f);
        }
    }
}

/* a joining player can't play together: no window of the game in the way, the reason, and the end of the game (at the
 * main menu, so nothing is lost; TerminateProcess, as the game's own clean-up can wait on its window) */
static void mp_fail(const char *text)
{
    HWND game = *(HWND *)0x006C8044;
    if (game)
        ShowWindow(game, SW_MINIMIZE);
    MessageBoxA(NULL, text, "Dark Corners of the Earth", MB_OK | MB_ICONWARNING | MB_TOPMOST | MB_SETFOREGROUND);
    TerminateProcess(GetCurrentProcess(), 0);
}

static void mp_start(void)
{
    static const BYTE video_jump[] = { 0x75, 0x76 };
    static const BYTE skip[] = { 0xEB };
    char path[MAX_PATH], why[160] = "", *slash;
    MpGameOps ops;
    MpConfig cfg;
    int found;

    GetModuleFileNameA(NULL, path, sizeof path);
    slash = strrchr(path, '\\');
    if (!slash)
        return;
    lstrcpyA(slash + 1, "multiplayer-session.txt");
    found = mpg_read_session(path, &cfg, why, sizeof why);
    if (found == 0)
        return;
    lstrcpyA(slash + 1, "multiplayer.log");
    mpg_open_log(path);
    lstrcpyA(slash + 1, "multiplayer-status.txt");
    if (found < 0) {
        FILE *f = fopen(path, "w");
        logm("multiplayer: not started, %s", why);
        mpg_say("not started: %s", why);
        if (f) {
            fprintf(f, "state=failed\nreason=%s\n", why);
            fclose(f);
        }
        return;
    }
    if (!known_game((const IMAGE_NT_HEADERS *)((const BYTE *)GetModuleHandleA(NULL) +
                    ((const IMAGE_DOS_HEADER *)GetModuleHandleA(NULL))->e_lfanew))) {
        logm("multiplayer: not started, this edition of the game isn't known");
        mpg_say("not started: this edition of the game isn't known");
        return;
    }
    if (memcmp((void *)MP_VIDEO_JUMP, video_jump, sizeof video_jump) != 0) {
        logm("multiplayer: not started, the game's code isn't as expected");
        mpg_say("not started: the game's code isn't as expected");
        return;
    }
    memset(&ops, 0, sizeof ops);
    ops.rd32 = mp_rd32;
    ops.rdf = mp_rdf;
    ops.wrf = mp_wrf;
    ops.point = (uint32_t)mp_point;
    ops.create_model = mp_create_model;
    ops.add_character = mp_add_character;
    ops.activate = mp_activate;
    ops.deactivate = mp_deactivate;
    ops.move_to = mp_move_to;
    ops.wake = mp_wake;
    ops.view = mp_view;
    ops.kill = mp_kill;
    ops.door = mp_door;
    ops.lock = mp_lock;
    ops.inventory = mp_inventory;
    ops.hide_pickup = mp_hide_pickup;
    ops.run_script = mp_run_script;
    ops.catchup_pressed = mp_catchup_pressed;
    ops.scene_object = mp_scene_object;
    ops.teleport = mp_teleport;
    ops.teleport_player = mp_teleport_player;
    ops.find_object = mp_find_object;
    ops.notice = mp_notice;
    ops.global_int = mp_global_int;
    ops.set_difficulty = mp_set_difficulty;
    ops.hurt_player = mp_hurt_player;
    ops.vm_call = mp_vm_call;
    ops.start_level = mp_start_level;
    ops.log = mp_log;
    ops.fail = mp_fail;
    if (!mpg_begin(&ops, &cfg)) {
        FILE *f = fopen(path, "w");
        if (f) {
            fprintf(f, "state=failed\nreason=%s\n", mpg.net.error);
            fclose(f);
        }
        return;
    }
    lstrcpynA(mpg.status_path, path, sizeof mpg.status_path);
    {
        static const BYTE pool_size[] = { 0x56, 0x57, 0x8B, 0x7C, 0x24, 0x10 };
        mp_real_pool_size = (MpPoolSize_t)install_detour(MP_POOL_SIZE, pool_size, sizeof pool_size, mp_pool_size);
        if (!mp_real_pool_size)
            mpg_say("the level's animation pools keep their sizes: the game's code isn't as expected");
    }
    {
        static const BYTE vm_dispatch[] = { 0x56, 0x8B, 0x74, 0x24, 0x08 };
        mp_real_vm_dispatch = (MpVmDispatch_t)install_detour(MP_VM_DISPATCH, vm_dispatch, sizeof vm_dispatch, mp_vm_dispatch);
        if (!mp_real_vm_dispatch) {
            mpg.ops.vm_call = NULL;
            mpg_say("what level scripts set to objects isn't shared: the game's script functions aren't as expected");
        }
    }
    {
        static const BYTE game_script[] = { 0x8B, 0x44, 0x24, 0x04, 0x85, 0xC0 };
        mp_real_game_script = (MpRunScript_t)install_detour(MP_GAME_SCRIPT, game_script, sizeof game_script, mp_game_script);
        if (!mp_real_game_script)
            mpg_say("level scripts that triggers start aren't played in every game: the game's code isn't as expected");
    }
    {
        static const BYTE add_character[] = { 0x53, 0x8B, 0xD9, 0x56, 0x33, 0xF6 };
        mp_real_add_character = (MpAddCharacter_t)install_detour(MP_ADD_CHARACTER, add_character, sizeof add_character,
                                                                 mp_add_character_hook);
        if (!mp_real_add_character)
            mpg_say("co-op enemies and multi-map characters are off: the game's AddCharacter isn't as expected");
    }
    {
        static const BYTE actor_zones[] = { 0x56, 0x57, 0x8B, 0xF9, 0x8B, 0x47, 0x04 };
        mp_real_actor_zones = (MpActorZones_t)install_detour(MP_ACTOR_ZONES, actor_zones, sizeof actor_zones,
                                                             mp_actor_zones);
        if (!mp_real_actor_zones)
            mpg_say("off-mesh crash guard is off: 0x4A6FA0 isn't as expected");
    }
    /* straight into the level: no intro videos; mpg_frame starts the level once the main menu shows */
    write_code((void *)MP_VIDEO_JUMP, skip, sizeof skip);
    logm("multiplayer: %s as %s, level %s", cfg.role == MP_HOST ? "hosting" : "joining", cfg.name, cfg.level);
}
