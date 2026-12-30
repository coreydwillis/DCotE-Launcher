/*
 * Lamp glow ([Enhancements] LampGlow). The levels place a CORONA object on every lamp, with a size, a range and an
 * intensity that scripts can switch off, but the PC version never reaches the render pass that draws them. The
 * groups the game registers are remembered, and a glow is drawn right after each one in the normal scene pass.
 * GOG 1.0(A) only. See docs/fixes/lighting-and-sound.md.
 */
typedef void (__fastcall *CoronaInit_t)(BYTE *, void *);
typedef BYTE (__cdecl *CoronaApply_t)(void *, int);
static CoronaInit_t original_corona_init;
static CoronaApply_t original_corona_apply;
static DWORD corona_init_context = TLS_OUT_OF_INDEXES;
static BOOL lamp_glow_installed;
static volatile LONG corona_resolved;

#include "corona_render.h"

/* Keep only groups seen by the native CORONA callback. The companion pointer
 * helps reject a render group that was freed and reused during a scene change. */
#define CORONA_GROUP_SLOTS 4096
typedef struct {
    const BYTE *group;
    const void *scene_object;
    float size, range;
    int tint;
    DWORD rendered_frame;
} CoronaGroup;
static CoronaGroup corona_groups[CORONA_GROUP_SLOTS];
static DWORD corona_frame = 1;
static UINT corona_group_count;
static IDirect3DTexture9 *corona_sprite;
static LONG corona_sprites_drawn, corona_cores_drawn;
static HRESULT corona_draw_error;

/* The glow of a lamp has no color of its own, and its name is gone by the time the level runs. The levels call these lamps
 * BLUE_LIGHT_* and *_RED_*. Node, size and range together belong to no other lamp in the game. Three red ones of 08_BOAT
 * (31516, 32332 and 34351) share theirs with a plain lamp of another level and stay white. */
static int corona_tint(DWORD node, float size, float range)
{
    static const struct { WORD node; BYTE size, range, tint; } lamps[] = {   /* range in 1000 cm */
        { 30942, 5, 4, CORONA_BLUE }, { 30943, 5, 4, CORONA_BLUE }, { 30944, 5, 4, CORONA_BLUE }, { 30945, 5, 4, CORONA_BLUE },
        { 31411, 3, 4, CORONA_BLUE }, { 31412, 3, 4, CORONA_BLUE }, { 31413, 3, 4, CORONA_BLUE }, { 31414, 3, 4, CORONA_BLUE },
        { 31868, 3, 4, CORONA_BLUE }, { 31869, 3, 4, CORONA_BLUE }, { 31870, 3, 4, CORONA_BLUE }, { 31871, 3, 4, CORONA_BLUE },
        { 32263, 3, 4, CORONA_BLUE }, { 32264, 3, 4, CORONA_BLUE }, { 32265, 3, 4, CORONA_BLUE }, { 32266, 3, 4, CORONA_BLUE },
        { 30676, 6, 6, CORONA_RED }, { 30680, 6, 6, CORONA_RED }, { 31037, 6, 6, CORONA_RED }, { 31039, 6, 6, CORONA_RED },
        { 31412, 6, 6, CORONA_RED }, { 31950, 6, 6, CORONA_RED }, { 32037, 6, 6, CORONA_RED }, { 32275, 6, 6, CORONA_RED },
        { 32334, 6, 6, CORONA_RED }, { 32740, 6, 6, CORONA_RED }, { 32945, 6, 6, CORONA_RED }, { 33199, 6, 6, CORONA_RED },
        { 33201, 6, 6, CORONA_RED }, { 33957, 6, 6, CORONA_RED }, { 34349, 6, 6, CORONA_RED },
    };
    UINT i;
    for (i = 0; i < ARRAYSIZE(lamps); i++)
        if (lamps[i].node == node && lamps[i].size == size && lamps[i].range * 1000 == range)
            return lamps[i].tint;
    return CORONA_WARM;
}

static CoronaGroup *find_corona_group(const BYTE *group, const BYTE *corona)
{
    UINT slot = ((UINT_PTR)group >> 4) & (CORONA_GROUP_SLOTS - 1);
    const void *scene_object = *(void * const *)(group + 0x34);
    UINT probe;

    /* entries of earlier levels stay behind; start over before the table gets full */
    if (corona && corona_group_count > CORONA_GROUP_SLOTS * 3 / 4) {
        memset(corona_groups, 0, sizeof(corona_groups));
        corona_group_count = 0;
    }
    for (probe = 0; probe < CORONA_GROUP_SLOTS; probe++, slot = (slot + 1) & (CORONA_GROUP_SLOTS - 1)) {
        CoronaGroup *entry = &corona_groups[slot];
        if (entry->group && entry->group != group)
            continue;
        if (corona) {
            const BYTE *size = *(const BYTE * const *)(corona + 0x2C);
            const BYTE *range = *(const BYTE * const *)(corona + 0x30);
            const BYTE *node = *(const BYTE * const *)(corona + 0x40);
            if (!entry->group)
                corona_group_count++;
            entry->group = group;
            entry->scene_object = scene_object;
            entry->size = size ? *(const float *)(size + 8) : 0;
            entry->range = range ? *(const float *)(range + 8) : 0;
            entry->tint = node ? corona_tint(*(const DWORD *)(node + 8), entry->size, entry->range) : CORONA_WARM;
            entry->rendered_frame = 0;
        }
        return entry->group && entry->scene_object == scene_object ? entry : NULL;
    }
    return NULL;
}

static BOOL corona_main_target(IDirect3DDevice9 *dev)
{
    IDirect3DSurface9 *target = NULL, *depth = NULL, *bb = NULL;
    D3DSURFACE_DESC desc, bb_desc;
    UINT want_w = ui_backbuffer_w, want_h = ui_backbuffer_h;
    BOOL match = FALSE;
    if ((!want_w || !want_h) &&
        SUCCEEDED(IDirect3DDevice9_GetBackBuffer(dev, 0, 0, D3DBACKBUFFER_TYPE_MONO, &bb)) &&
        SUCCEEDED(IDirect3DSurface9_GetDesc(bb, &bb_desc))) {
        want_w = bb_desc.Width;
        want_h = bb_desc.Height;
    }
    if (bb)
        IDirect3DSurface9_Release(bb);
    if (want_w && want_h &&
        SUCCEEDED(IDirect3DDevice9_GetRenderTarget(dev, 0, &target)) &&
        SUCCEEDED(IDirect3DSurface9_GetDesc(target, &desc)) &&
        desc.Width == want_w && desc.Height == want_h &&
        SUCCEEDED(IDirect3DDevice9_GetDepthStencilSurface(dev, &depth)))
        match = depth != NULL;
    if (depth)
        IDirect3DSurface9_Release(depth);
    if (target)
        IDirect3DSurface9_Release(target);
    return match;
}

static void draw_registered_corona(const BYTE *renderer, CoronaGroup *entry, UINT intensity)
{
    typedef float *(__fastcall *Center_t)(const BYTE *, void *, float *);
    const Center_t center = (Center_t)0x46DA90;
    const DWORD *vtable = *(const DWORD * const *)entry->group;
    IDirect3DDevice9 *dev = *(IDirect3DDevice9 * const *)(renderer + 0x68);
    const float *view_projection = (const float *)0x6F7010;
    D3DVIEWPORT9 vp;
    CoronaSprite sprite;
    float position[3], bounds_radius = 0;
    HRESULT hr;
    DWORD fvf, offset, stride;
    IDirect3DVertexShader9 *vertex_shader;
    IDirect3DVertexBuffer9 *stream;
    IDirect3DBaseTexture9 *texture;

    if (entry->rendered_frame == corona_frame || FAILED(corona_draw_error) ||
        vtable[2] != 0x46DA90 || !dev || !corona_main_target(dev) ||
        FAILED(IDirect3DDevice9_GetViewport(dev, &vp)))
        return;
    center(entry->group, NULL, position);
    /* This group class exposes its local bounding sphere as x/y/z/radius
     * at +5, which the native bounds getter at 0x46E100 returns. */
    if (vtable[1] == 0x46DF80)
        memcpy(&bounds_radius, entry->group + 0x11, sizeof(bounds_radius));
    if (!corona_vertices(&vp, view_projection, position, entry->size, entry->range, bounds_radius, intensity, entry->tint, &sprite))
        return;
    if (!corona_sprite) {
        corona_draw_error = corona_texture(dev, &corona_sprite);
        if (FAILED(corona_draw_error))
            return;
    }

    /* The device block restores D3D state. Restore the launcher's UI hook mirrors too. */
    fvf = ui_fvf;
    vertex_shader = ui_vertex_shader;
    stream = ui_stream0;
    offset = ui_stream0_offset;
    stride = ui_stream0_stride;
    texture = ui_texture0;
    hr = corona_draw(dev, corona_sprite, &sprite);
    ui_fvf = fvf;
    ui_vertex_shader = vertex_shader;
    ui_stream0 = stream;
    ui_stream0_offset = offset;
    ui_stream0_stride = stride;
    ui_texture0 = texture;
    if (SUCCEEDED(hr)) {
        entry->rendered_frame = corona_frame;
        corona_sprites_drawn++;
        if (sprite.has_core)
            corona_cores_drawn++;
    } else {
        corona_draw_error = hr;
        logm("corona sprite: draw disabled after HRESULT %08lx", (DWORD)hr);
    }
}

static void __fastcall lamp_corona_init(BYTE *corona, void *unused)
{
    BOOL first = !corona[0x44];
    void *prior = TlsGetValue(corona_init_context);
    (void)unused;
    TlsSetValue(corona_init_context, corona);
    original_corona_init(corona, NULL);
    TlsSetValue(corona_init_context, prior);
    if (first && *(void **)(corona + 0x48))
        InterlockedIncrement(&corona_resolved);
}

static BYTE __cdecl lamp_corona_apply(void *group, int intensity)
{
    const BYTE *corona = TlsGetValue(corona_init_context);
    if (corona)
        find_corona_group(group, corona);
    return original_corona_apply(group, intensity);
}

typedef void (__cdecl *SceneDispatch_t)(void *, int, const BYTE *, void *, void *, void *, float);

static void __cdecl lamp_scene_dispatch(void *renderer, int pass, const BYTE *group, void *camera,
                                        void *binding, void *weights, float amount)
{
    const SceneDispatch_t dispatch = (SceneDispatch_t)0x45F5E0;
    const BOOL eligible = *(const int *)0x6B6944 == -1 && (pass == 1 || pass == 2) &&
        (group[0x2F] & 3) == 1 && (group[0x30] & 1) && (group[0x39] & 0x3F);
    CoronaGroup *entry = eligible ? find_corona_group(group, NULL) : NULL;
    dispatch(renderer, pass, group, camera, binding, weights, amount);
    if (entry)
        draw_registered_corona(renderer, entry, (group[0x39] & 0x3F) * 4);
}

static void patch_lamp_glow(void)
{
    const BYTE *base = (const BYTE *)GetModuleHandleA(NULL);
    const IMAGE_NT_HEADERS *nt = (const IMAGE_NT_HEADERS *)(base + ((const IMAGE_DOS_HEADER *)base)->e_lfanew);
    BYTE *site = (BYTE *)0x46DE6E;
    static const BYTE init_code[] = { 0x83, 0xEC, 0x08, 0x56, 0x8B, 0xF1, 0x80, 0x7E, 0x44, 0x00 };
    static const BYTE apply_code[] = { 0x8B, 0x44, 0x24, 0x08, 0x8B, 0x4C, 0x24, 0x04 };
    static const BYTE site_code[] = { 0xE8, 0x6D, 0x17, 0xFF, 0xFF, 0x83, 0xC4, 0x1C };

    if ((DWORD)base == 0x400000 && known_game(nt) && memcmp(site, site_code, sizeof(site_code)) == 0 &&
        (corona_init_context = TlsAlloc()) != TLS_OUT_OF_INDEXES) {
        original_corona_apply = (CoronaApply_t)install_detour(0x51E560, apply_code, sizeof(apply_code), lamp_corona_apply);
        if (original_corona_apply)
            original_corona_init = (CoronaInit_t)install_detour(0x51E580, init_code, sizeof(init_code), lamp_corona_init);
        if (original_corona_init) {
            put_call(site, lamp_scene_dispatch, 0);
            lamp_glow_installed = TRUE;
        }
    }
    logm("lamp glow: %s", lamp_glow_installed ? "installed" : "unavailable (unknown game version)");
}

static void report_lamp_glow(void)
{
    if (!lamp_glow_installed)
        return;
    logm("  lamp glow: %ld lamps found, %ld glows drawn (%ld with a bright center), status %08lx",
         corona_resolved, corona_sprites_drawn, corona_cores_drawn, (DWORD)corona_draw_error);
    corona_sprites_drawn = corona_cores_drawn = 0;
}
