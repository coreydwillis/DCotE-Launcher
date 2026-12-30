/* D3D9 fallback for the authored corona sprites. The caller supplies a visible
 * scene object's position and the active scene camera. No engine pass is replayed. */
typedef struct {
    float x, y, z, rhw;
    D3DCOLOR color;
    float u, v;
} CoronaVertex;

typedef struct {
    CoronaVertex halo[4], core[4];
    BOOL has_core;
} CoronaSprite;

enum { CORONA_WARM, CORONA_BLUE, CORONA_RED };

static BOOL corona_vertices(const D3DVIEWPORT9 *vp, const float *matrix, const float *position,
                            float size, float range, float bounds_radius, UINT intensity, int tint, CoronaSprite *sprite)
{
    static const DWORD halo_colors[] = { 0xFFE8C4, 0x96BEFF, 0xFF6048 }, core_colors[] = { 0xFFF3DA, 0xCDE1FF, 0xFF9C84 };
    float clip[4], x, y, depth, radius, fade, forward_length_squared, depth_per_unit, pull, core_depth, strength;
    UINT i, alpha;
    for (i = 0; i < 4; i++)
        clip[i] = position[0] * matrix[i] + position[1] * matrix[4 + i] +
                  position[2] * matrix[8 + i] + matrix[12 + i];
    if (!(size > 0 && size <= 30 && range > 0 && range <= 50000 && clip[3] > 0 && clip[3] < range))
        return FALSE;
    depth = clip[2] / clip[3];
    if (!(depth > 0 && depth < 1))
        return FALSE;
    radius = (float)vp->Height * sqrtf(matrix[1] * matrix[1] + matrix[5] * matrix[5] + matrix[9] * matrix[9]) * (size * 4.0f) / clip[3];
    /* The gate lanterns are authored at size 6. Smaller fixtures (wall lamps are 1.5 to 3) get a dimmer and tighter
     * glow, so their glass stays visible. */
    strength = min(max(size / 6.0f, 0.5f), 1.0f);
    radius = min(radius * (0.6f + 0.4f * strength), (float)vp->Height * 0.16f);
    x = vp->X + vp->Width * (0.5f + 0.5f * clip[0] / clip[3]);
    y = vp->Y + vp->Height * (0.5f - 0.5f * clip[1] / clip[3]);
    if (!(radius >= 1 && x + radius >= vp->X && x - radius < vp->X + vp->Width &&
          y + radius >= vp->Y && y - radius < vp->Y + vp->Height))
        return FALSE;
    fade = min(1.0f, (range - clip[3]) / (range * 0.25f));
    alpha = (UINT)(min(intensity, 255U) * fade * strength);
    if (!alpha)
        return FALSE;
    /* Move only the small core toward the viewer, by at most the fixture's
     * bounds radius and 60 cm. Preserve the projected center and depth-test
     * both layers so nearby foreground surfaces can still occlude them. */
    forward_length_squared = matrix[3] * matrix[3] + matrix[7] * matrix[7] + matrix[11] * matrix[11];
    core_depth = depth;
    if (bounds_radius > 0 && bounds_radius < 200 && forward_length_squared > 0.001f) {
        depth_per_unit = (matrix[2] * matrix[3] + matrix[6] * matrix[7] + matrix[10] * matrix[11]) /
                         forward_length_squared;
        pull = min(min(bounds_radius, 60.0f), clip[3] * 0.15f);
        core_depth = (clip[2] - depth_per_unit * pull) / (clip[3] - pull);
    }
    sprite->has_core = core_depth > 0 && core_depth < depth;
    for (i = 0; i < 4; i++) {
        CoronaVertex *halo = &sprite->halo[i], *core = &sprite->core[i];
        halo->u = (float)(i & 1);
        halo->v = (float)(i >> 1);
        halo->x = x + (2 * halo->u - 1) * radius - 0.5f;
        halo->y = y + (2 * halo->v - 1) * radius - 0.5f;
        halo->z = vp->MinZ + depth * (vp->MaxZ - vp->MinZ);
        halo->rhw = 1;
        halo->color = (alpha * 3 / 8) << 24 | halo_colors[tint];
        *core = *halo;
        core->x = x + (halo->x - x + 0.5f) * 0.65f - 0.5f;
        core->y = y + (halo->y - y + 0.5f) * 0.65f - 0.5f;
        core->z = vp->MinZ + core_depth * (vp->MaxZ - vp->MinZ);
        core->color = (alpha * 7 / 8) << 24 | core_colors[tint];
    }
    return TRUE;
}

static HRESULT corona_texture(IDirect3DDevice9 *dev, IDirect3DTexture9 **out)
{
    IDirect3DTexture9 *texture = NULL;
    D3DLOCKED_RECT lock;
    UINT x, y;
    HRESULT hr = IDirect3DDevice9_CreateTexture(dev, 64, 64, 1, 0, D3DFMT_A8R8G8B8, D3DPOOL_MANAGED, &texture, NULL);
    if (FAILED(hr))
        return hr;
    hr = IDirect3DTexture9_LockRect(texture, 0, &lock, NULL, 0);
    if (FAILED(hr)) {
        IDirect3DTexture9_Release(texture);
        return hr;
    }
    for (y = 0; y < 64; y++) {
        DWORD *row = (DWORD *)((BYTE *)lock.pBits + y * lock.Pitch);
        for (x = 0; x < 64; x++) {
            float dx = (x - 31.5f) / 30.0f, dy = (y - 31.5f) / 30.0f;
            float falloff = max(1.0f - dx * dx - dy * dy, 0.0f);
            row[x] = D3DCOLOR_ARGB((UINT)(255.0f * falloff * falloff * falloff), 255, 255, 255);
        }
    }
    hr = IDirect3DTexture9_UnlockRect(texture, 0);
    if (FAILED(hr)) {
        IDirect3DTexture9_Release(texture);
        return hr;
    }
    *out = texture;
    return D3D_OK;
}

static HRESULT corona_draw(IDirect3DDevice9 *dev, IDirect3DTexture9 *texture, const CoronaSprite *sprite)
{
    IDirect3DStateBlock9 *state = NULL;
    IDirect3DVertexBuffer9 *stream = NULL;
    UINT offset, stride;
    HRESULT hr, restore;
    hr = IDirect3DDevice9_GetStreamSource(dev, 0, &stream, &offset, &stride);
    if (FAILED(hr))
        return hr;
    hr = IDirect3DDevice9_CreateStateBlock(dev, D3DSBT_ALL, &state);
    if (FAILED(hr)) {
        if (stream)
            IDirect3DVertexBuffer9_Release(stream);
        return hr;
    }
#define CORONA_SET(method, ...) do { hr = dev->lpVtbl->method(dev, __VA_ARGS__); if (FAILED(hr)) goto done; } while (0)
    CORONA_SET(SetVertexShader, NULL);
    CORONA_SET(SetPixelShader, NULL);
    CORONA_SET(SetFVF, D3DFVF_XYZRHW | D3DFVF_DIFFUSE | D3DFVF_TEX1);
    CORONA_SET(SetTexture, 0, (IDirect3DBaseTexture9 *)texture);
    CORONA_SET(SetTextureStageState, 0, D3DTSS_TEXCOORDINDEX, 0);
    CORONA_SET(SetTextureStageState, 0, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_DISABLE);
    CORONA_SET(SetTextureStageState, 0, D3DTSS_COLOROP, D3DTOP_MODULATE);
    CORONA_SET(SetTextureStageState, 0, D3DTSS_COLORARG1, D3DTA_TEXTURE);
    CORONA_SET(SetTextureStageState, 0, D3DTSS_COLORARG2, D3DTA_DIFFUSE);
    CORONA_SET(SetTextureStageState, 0, D3DTSS_ALPHAOP, D3DTOP_MODULATE);
    CORONA_SET(SetTextureStageState, 0, D3DTSS_ALPHAARG1, D3DTA_TEXTURE);
    CORONA_SET(SetTextureStageState, 0, D3DTSS_ALPHAARG2, D3DTA_DIFFUSE);
    CORONA_SET(SetTextureStageState, 0, D3DTSS_RESULTARG, D3DTA_CURRENT);
    CORONA_SET(SetTextureStageState, 1, D3DTSS_COLOROP, D3DTOP_DISABLE);
    CORONA_SET(SetTextureStageState, 1, D3DTSS_ALPHAOP, D3DTOP_DISABLE);
    CORONA_SET(SetSamplerState, 0, D3DSAMP_MINFILTER, D3DTEXF_LINEAR);
    CORONA_SET(SetSamplerState, 0, D3DSAMP_MAGFILTER, D3DTEXF_LINEAR);
    CORONA_SET(SetSamplerState, 0, D3DSAMP_MIPFILTER, D3DTEXF_NONE);
    CORONA_SET(SetSamplerState, 0, D3DSAMP_ADDRESSU, D3DTADDRESS_CLAMP);
    CORONA_SET(SetSamplerState, 0, D3DSAMP_ADDRESSV, D3DTADDRESS_CLAMP);
    CORONA_SET(SetSamplerState, 0, D3DSAMP_SRGBTEXTURE, FALSE);
    CORONA_SET(SetRenderState, D3DRS_ZENABLE, D3DZB_TRUE);
    CORONA_SET(SetRenderState, D3DRS_ZWRITEENABLE, FALSE);
    CORONA_SET(SetRenderState, D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
    CORONA_SET(SetRenderState, D3DRS_ALPHABLENDENABLE, TRUE);
    CORONA_SET(SetRenderState, D3DRS_BLENDOP, D3DBLENDOP_ADD);
    CORONA_SET(SetRenderState, D3DRS_SRCBLEND, D3DBLEND_SRCALPHA);
    CORONA_SET(SetRenderState, D3DRS_DESTBLEND, D3DBLEND_ONE);
    CORONA_SET(SetRenderState, D3DRS_ALPHATESTENABLE, FALSE);
    CORONA_SET(SetRenderState, D3DRS_STENCILENABLE, FALSE);
    CORONA_SET(SetRenderState, D3DRS_FOGENABLE, FALSE);
    CORONA_SET(SetRenderState, D3DRS_CULLMODE, D3DCULL_NONE);
    CORONA_SET(SetRenderState, D3DRS_FILLMODE, D3DFILL_SOLID);
    CORONA_SET(SetRenderState, D3DRS_SEPARATEALPHABLENDENABLE, FALSE);
    CORONA_SET(SetRenderState, D3DRS_COLORWRITEENABLE, D3DCOLORWRITEENABLE_RED | D3DCOLORWRITEENABLE_GREEN | D3DCOLORWRITEENABLE_BLUE);
    CORONA_SET(SetRenderState, D3DRS_DEPTHBIAS, 0);
    CORONA_SET(SetRenderState, D3DRS_SLOPESCALEDEPTHBIAS, 0);
    CORONA_SET(DrawPrimitiveUP, D3DPT_TRIANGLESTRIP, 2, sprite->halo, sizeof(CoronaVertex));
    if (sprite->has_core)
        CORONA_SET(DrawPrimitiveUP, D3DPT_TRIANGLESTRIP, 2, sprite->core, sizeof(CoronaVertex));
done:
#undef CORONA_SET
    restore = IDirect3DStateBlock9_Apply(state);
    if (SUCCEEDED(hr) && FAILED(restore))
        hr = restore;
    restore = IDirect3DDevice9_SetStreamSource(dev, 0, stream, offset, stride);
    if (SUCCEEDED(hr) && FAILED(restore))
        hr = restore;
    IDirect3DStateBlock9_Release(state);
    if (stream)
        IDirect3DVertexBuffer9_Release(stream);
    return hr;
}
