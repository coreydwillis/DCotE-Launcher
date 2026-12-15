/* Multiplayer preview, for the Windows game: connects src/multiplayer to the game's own functions. See
 * docs/multiplayer.md. Off unless the launcher wrote a session file (Engine\multiplayer-session.txt) for this start. */
#include "../multiplayer/mp_game.h"

#define MP_REGISTRY 0x008AAE10u
#define MP_VIDEO_JUMP 0x004B2364u       /* jne: past the intro videos when SkipVideos is on */

typedef void (__fastcall *MpCreateModel_t)(void *registry, void *edx, const char *name, int type, int variant);
typedef int32_t (__fastcall *MpAddCharacter_t)(void *registry, void *edx, int player, const char *name, const char *script, const char *model);
typedef void (__fastcall *MpById_t)(void *registry, void *edx, int32_t id);
typedef void (__fastcall *MpMoveTo_t)(void *mover, void *edx, void *point, int run, int a, int ctx, int suspend, int b, int c);
typedef void (__fastcall *MpTeleport_t)(void *mover, void *edx, void *point);
typedef void *(*MpGame_t)(void);
typedef void (__fastcall *MpStartLevel_t)(void *menus, void *edx, const char *level);
typedef float *(__fastcall *MpCamFacing_t)(void *camera, void *edx);
typedef BYTE (__fastcall *MpDeath_t)(void *death, void *edx, void *character);
typedef void (__fastcall *MpDoorMove_t)(void *door, void *edx, int at_once, void *script);
typedef void (__fastcall *MpPoolSize_t)(void *pool, void *edx, DWORD count, DWORD lasting);

#define MP_POOL_SIZE 0x00565BC0u        /* a static pool's places: thiscall (count, lasting); the level's StaticPools */
static MpPoolSize_t mp_real_pool_size;
static void *install_detour(DWORD address, const BYTE *expected, SIZE_T length, void *hook);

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

static void mp_wake(void)
{
    HWND w = *(HWND *)0x006C8044;   /* the game's application (0x6C8040) +4: its window */
    if (w)
        SendMessageA(w, WM_ACTIVATEAPP, TRUE, 0);
}

/* each frame, after the game has shown it */
static void mp_frame(void)
{
    if (mpg.on)
        mpg_frame(GetTickCount());
}

/* the game is closing: tell the others (no clean-up of the network: this is the end of the process) */
static void mp_quit(void)
{
    int i;
    if (!mpg.on)
        return;
    mpg_say("the game closes");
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
    ops.teleport = mp_teleport;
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
    /* straight into the level: no intro videos; mpg_frame starts the level once the main menu shows */
    write_code((void *)MP_VIDEO_JUMP, skip, sizeof skip);
    logm("multiplayer: %s as %s, level %s", cfg.role == MP_HOST ? "hosting" : "joining", cfg.name, cfg.level);
}
