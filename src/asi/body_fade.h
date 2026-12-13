/* GOG death animation and HFS StartDeathFade use the same blend controller.
 * The registry also removes combat corpses on a separate timer. Keep the actor
 * in the scene until the delayed fade completes. */
typedef void *(__cdecl *BodyLookup)(const char *);
typedef void *(__fastcall *BodyAtIndex)(void *, void *, int);
typedef void (__fastcall *BodyBlend)(void *, void *, const char *, float, float);
typedef void (__fastcall *BodyTick)(void *, void *);
typedef void (__fastcall *BodyAnimation)(void *, void *, BYTE *);
typedef float (__fastcall *BodyScript)(void *, void *, BYTE *);
typedef BYTE (__fastcall *BodyDeactivate)(void *, void *, int);

static BodyLookup body_lookup;
static BodyAtIndex body_at_index;
static BodyBlend body_blend;
static BodyTick body_update, body_reset, body_update_actor;
static BodyAnimation body_animation;
static BodyScript body_script;
static BodyDeactivate body_deactivate;
static const float *body_clock;
static int body_hold;
static void *body_registry;

typedef struct {
    BYTE *actor;
    DWORD serial;
    char name[64];
    float fade_at, cleanup_at;
    BOOL scripted, fading, finished, removal_deferred;
    int cleanup_index;
} HeldBody;

static HeldBody pending_bodies[64];

static DWORD body_serial(const BYTE *actor)
{
    DWORD serial;
    memcpy(&serial, actor + 0x44, sizeof(serial));
    return serial;
}

/* A normal death records its game-clock timestamp in CoCCharacterDeath.
 * A scripted death response can play the same animation without setting it. */
static const BYTE *body_death_state(const BYTE *actor)
{
    const BYTE *state;
    memcpy(&state, actor + 0x1A0, sizeof(state));
    return state;
}

static HeldBody *queue_body(BYTE *actor, BOOL scripted, const char *reason)
{
    unsigned i, empty = ARRAYSIZE(pending_bodies);
    HeldBody *body;
    const char *name;
    DWORD serial;
    size_t len;
    float start = *body_clock;
    if (!actor)
        return NULL;
    name = (const char *)actor + 1;
    len = strnlen_s(name, sizeof(pending_bodies[0].name));
    if (!len || len >= sizeof(pending_bodies[0].name) || body_lookup(name) != actor)
        return NULL;
    serial = body_serial(actor);
    for (i = 0; i < ARRAYSIZE(pending_bodies); i++) {
        if (pending_bodies[i].actor == actor && pending_bodies[i].serial == serial) {
            pending_bodies[i].scripted |= scripted;
            return &pending_bodies[i];
        }
        if (!pending_bodies[i].actor && empty == ARRAYSIZE(pending_bodies))
            empty = i;
    }
    if (empty == ARRAYSIZE(pending_bodies))
        return NULL;
    if (!scripted) {
        const BYTE *state = body_death_state(actor);
        if (state && state[0]) {
            float death_time;
            memcpy(&death_time, state + 0x10, sizeof(death_time));
            if (death_time >= 0 && death_time <= start)
                start = death_time;
        }
    }
    body = &pending_bodies[empty];
    memset(body, 0, sizeof(*body));
    body->actor = actor;
    body->serial = serial;
    memcpy(body->name, name, len + 1);
    body->fade_at = start + body_hold;
    body->scripted = scripted;
    body->cleanup_index = -1;
    logm("bodies: holding %s (%s)", name, reason);
    return body;
}

static void __fastcall hold_animation_body(void *state, void *unused, BYTE *actor)
{
    (void)unused;
    if (!queue_body(actor, FALSE, "death animation"))
        body_animation(state, NULL, actor);
}

static float __fastcall hold_scripted_body(void *state, void *unused, BYTE *actor)
{
    (void)unused;
    return queue_body(actor, TRUE, "scripted fade") ? 5.0f : body_script(state, NULL, actor);
}

static BYTE __fastcall hold_scripted_cleanup(void *registry, void *unused, int index)
{
    unsigned i;
    BYTE *actor = NULL;
    (void)unused;
    if (index >= 0)
        actor = body_at_index(registry, NULL, index);
    if (actor) {
        DWORD serial = body_serial(actor);
        for (i = 0; i < ARRAYSIZE(pending_bodies); i++) {
            if (pending_bodies[i].scripted && !pending_bodies[i].finished && pending_bodies[i].actor == actor &&
                pending_bodies[i].serial == serial) {
                pending_bodies[i].cleanup_index = index;
                return 1;
            }
        }
    }
    return body_deactivate(registry, NULL, index);
}

static void __fastcall hold_combat_cleanup(void *character, void *unused)
{
    BYTE *actor = character;
    BYTE removing = actor[0x4C];
    const BYTE *state;
    HeldBody *body;
    (void)unused;
    body_update_actor(actor, NULL);
    if (removing || !actor[0x4C])
        return;
    state = body_death_state(actor);
    if (!state || !state[0])
        return;
    body = queue_body(actor, FALSE, "combat cleanup");
    if (!body || body->finished)
        return;
    actor[0x4C] = 0; /* The registry removes the actor if this flag is set after the update. */
    if (!body->removal_deferred) {
        body->removal_deferred = TRUE;
        logm("bodies: deferred combat cleanup for %s", body->name);
    }
}

static void __fastcall update_held_bodies(void *controller, void *unused)
{
    unsigned i;
    float now = *body_clock;
    (void)unused;
    body_update(controller, NULL);
    for (i = 0; i < ARRAYSIZE(pending_bodies); i++) {
        BYTE *actor;
        if (!pending_bodies[i].actor)
            continue;
        actor = body_lookup(pending_bodies[i].name);
        if (actor != pending_bodies[i].actor || body_serial(actor) != pending_bodies[i].serial) {
            pending_bodies[i].actor = NULL;
            continue;
        }
        if (pending_bodies[i].finished || body_hold == 0 || now < pending_bodies[i].fade_at)
            continue;
        if (!pending_bodies[i].fading) {
            unsigned slot;
            /* The stock controller has sixteen live fade slots. Wait for one to free up. */
            for (slot = 0; slot < 16 && ((BYTE *)controller)[0x54 + slot * 0x54]; slot++)
                ;
            if (slot == 16)
                continue;
            body_blend(controller, NULL, pending_bodies[i].name, 0.0f, 5.0f);
            pending_bodies[i].fading = TRUE;
            pending_bodies[i].cleanup_at = now + 5.0f;
            logm("bodies: fading %s", pending_bodies[i].name);
        } else if (now >= pending_bodies[i].cleanup_at) {
            int index = pending_bodies[i].cleanup_index;
            /* Keep the completed record until this actor leaves the registry, so the
             * automatic cleanup can finish without queuing the same death again. */
            pending_bodies[i].finished = TRUE;
            if (index >= 0 && body_at_index(body_registry, NULL, index) == actor)
                body_deactivate(body_registry, NULL, index);
        }
    }
}

static void __fastcall reset_held_bodies(void *controller, void *unused)
{
    (void)unused;
    memset(pending_bodies, 0, sizeof(pending_bodies));
    body_reset(controller, NULL);
}

static int body_fade_seconds(const char *section, const char *key, const char *path, int fallback)
{
    char value[16], *end;
    long seconds;
    if (!GetPrivateProfileStringA(section, key, "", value, sizeof(value), path))
        return fallback;
    seconds = strtol(value, &end, 10);
    if (end == value || *end || (seconds != -1 && seconds != 0 && seconds != 60 && seconds != 300 && seconds != 900))
        return fallback;
    return (int)seconds;
}

static int configured_body_fade(void)
{
    char path[MAX_PATH];
    int launcher = body_fade_seconds("Game", "BodyFadeSeconds", ini_path, 300);
    if (!mods_dir[0] || sprintf_s(path, sizeof(path), "%sSettings\\DCoTEBodyFade.ini", mods_dir) < 0)
        return launcher;
    return body_fade_seconds("Bodies", "KeepSeconds", path, launcher);
}

static void init_body_fade(void)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    static const struct { DWORD rva; BYTE expected[5]; void *hook; } sites[] = {
        { 0x19BC05, { 0xE8, 0xC6, 0xF5, 0xFF, 0xFF }, hold_animation_body },
        { 0x1BC86E, { 0xE8, 0x9D, 0xE9, 0xFD, 0xFF }, hold_scripted_body },
        { 0x1B575B, { 0xE8, 0x90, 0x42, 0x01, 0x00 }, hold_scripted_cleanup },
        { 0x1CA12F, { 0xE8, 0xDC, 0xC4, 0xFC, 0xFF }, hold_combat_cleanup },
        { 0x0B3402, { 0xE8, 0xD9, 0x7F, 0x01, 0x00 }, update_held_bodies },
        { 0x18DD0C, { 0xE8, 0x0F, 0xD9, 0xF3, 0xFF }, reset_held_bodies },
        { 0x18DE6E, { 0xE8, 0xAD, 0xD7, 0xF3, 0xFF }, reset_held_bodies }
    };
    unsigned i;

    body_hold = configured_body_fade();
    if (body_hold == -1)
        return;
    if (nt->FileHeader.TimeDateStamp != 0x43F60CAC || nt->OptionalHeader.SizeOfImage != 0x4E4FB0) {
        logm("bodies: native timing unavailable for this game executable");
        return;
    }
    for (i = 0; i < ARRAYSIZE(sites); i++) {
        if (!cheat_check(base, nt->OptionalHeader.SizeOfImage, sites[i].rva, sites[i].expected, sizeof(sites[i].expected))) {
            logm("bodies: native timing unavailable (fade call changed)");
            return;
        }
    }
    body_clock = (const float *)(base + 0x4A6788);
    body_registry = base + 0x4AAE10;
    body_lookup = (BodyLookup)(base + 0x78940);
    body_at_index = (BodyAtIndex)(base + 0x1C9BB0);
    body_blend = (BodyBlend)(base + 0xCB480);
    body_update = (BodyTick)(base + 0xCB3E0);
    body_reset = (BodyTick)(base + 0xCB620);
    body_update_actor = (BodyTick)(base + 0x196610);
    body_animation = (BodyAnimation)(base + 0x19B1D0);
    body_script = (BodyScript)(base + 0x19B210);
    body_deactivate = (BodyDeactivate)(base + 0x1C99F0);
    for (i = 0; i < ARRAYSIZE(sites); i++)
        put_call(base + sites[i].rva, sites[i].hook, 0);
    logm("bodies: native timing active (keep %d seconds; 0 means never fade)", body_hold);
}
