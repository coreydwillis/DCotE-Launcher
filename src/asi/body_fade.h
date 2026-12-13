/* GOG death animation and HFS StartDeathFade use the same blend controller.
 * Delay the request, then use the stock controller for the fade itself. */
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
static BodyTick body_update, body_reset;
static BodyAnimation body_animation;
static BodyScript body_script;
static BodyDeactivate body_deactivate;
static const float *body_clock;
static int body_hold;
static void *body_registry;

static struct {
    BYTE *actor;
    DWORD serial;
    char name[64];
    float fade_at, cleanup_at;
    BOOL scripted, fading;
    int cleanup_index;
} pending_bodies[64];

static DWORD body_serial(const BYTE *actor)
{
    DWORD serial;
    memcpy(&serial, actor + 0x44, sizeof(serial));
    return serial;
}

static BOOL queue_body(BYTE *actor, BOOL scripted)
{
    unsigned i, empty = ARRAYSIZE(pending_bodies);
    const char *name;
    DWORD serial;
    size_t len;
    if (!actor)
        return FALSE;
    name = (const char *)actor + 1;
    len = strnlen_s(name, sizeof(pending_bodies[0].name));
    if (!len || len >= sizeof(pending_bodies[0].name) || body_lookup(name) != actor)
        return FALSE;
    serial = body_serial(actor);
    for (i = 0; i < ARRAYSIZE(pending_bodies); i++) {
        if (pending_bodies[i].actor == actor && pending_bodies[i].serial == serial) {
            pending_bodies[i].scripted |= scripted;
            return TRUE;
        }
        if (!pending_bodies[i].actor && empty == ARRAYSIZE(pending_bodies))
            empty = i;
    }
    if (empty == ARRAYSIZE(pending_bodies))
        return FALSE;
    pending_bodies[empty].actor = actor;
    pending_bodies[empty].serial = serial;
    memcpy(pending_bodies[empty].name, name, len + 1);
    pending_bodies[empty].fade_at = *body_clock + body_hold;
    pending_bodies[empty].cleanup_at = 0;
    pending_bodies[empty].fading = FALSE;
    pending_bodies[empty].scripted = scripted;
    pending_bodies[empty].cleanup_index = -1;
    logm("bodies: holding %s (%s)", name, scripted ? "scripted fade" : "death animation");
    return TRUE;
}

static void __fastcall hold_animation_body(void *state, void *unused, BYTE *actor)
{
    (void)unused;
    if (body_hold != 0 && !queue_body(actor, FALSE))
        body_animation(state, NULL, actor);
}

static float __fastcall hold_scripted_body(void *state, void *unused, BYTE *actor)
{
    (void)unused;
    return queue_body(actor, TRUE) ? 5.0f : body_script(state, NULL, actor);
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
            if (pending_bodies[i].scripted && pending_bodies[i].actor == actor &&
                pending_bodies[i].serial == serial) {
                pending_bodies[i].cleanup_index = index;
                return 1;
            }
        }
    }
    return body_deactivate(registry, NULL, index);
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
        if (body_hold == 0 || now < pending_bodies[i].fade_at)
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
            pending_bodies[i].actor = NULL;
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

static void init_body_fade(void)
{
    char path[MAX_PATH];
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    static const struct { DWORD rva; BYTE expected[5]; void *hook; } sites[] = {
        { 0x19BC05, { 0xE8, 0xC6, 0xF5, 0xFF, 0xFF }, hold_animation_body },
        { 0x1BC86E, { 0xE8, 0x9D, 0xE9, 0xFD, 0xFF }, hold_scripted_body },
        { 0x1B575B, { 0xE8, 0x90, 0x42, 0x01, 0x00 }, hold_scripted_cleanup },
        { 0x0B3402, { 0xE8, 0xD9, 0x7F, 0x01, 0x00 }, update_held_bodies },
        { 0x18DD0C, { 0xE8, 0x0F, 0xD9, 0xF3, 0xFF }, reset_held_bodies },
        { 0x18DE6E, { 0xE8, 0xAD, 0xD7, 0xF3, 0xFF }, reset_held_bodies }
    };
    unsigned i;

    if (!mods_dir[0] || sprintf_s(path, sizeof(path), "%sSettings\\DCoTEBodyFade.ini", mods_dir) < 0)
        return;
    body_hold = (int)GetPrivateProfileIntA("Bodies", "KeepSeconds", -1, path);
    if (body_hold != 0 && body_hold != 60 && body_hold != 300 && body_hold != 900)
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
    body_animation = (BodyAnimation)(base + 0x19B1D0);
    body_script = (BodyScript)(base + 0x19B210);
    body_deactivate = (BodyDeactivate)(base + 0x1C99F0);
    for (i = 0; i < ARRAYSIZE(sites); i++)
        put_call(base + sites[i].rva, sites[i].hook, 0);
    logm("bodies: native timing active (keep %d seconds; 0 means never fade)", body_hold);
}
