/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room D3D9 display, widescreen aspect/FOV, anisotropic filtering, and film grain hooks.
 * Addresses verified against GOG/Steam 1.0.2 CoCMainWin32.exe (CoCFix MIT reference). */
#pragma once

#define CAMERA_SET_PROJECTION 0x004347C0u
#define PLAYER_SET_PROJECTION 0x004352C0u

typedef void (__fastcall *SetProjection_t)(void *camera, void *edx, float fov, float aspect, float near_z, float far_z);
typedef void (__fastcall *SetPlayerProjection_t)(void *camera, void *edx, float fov);
typedef HRESULT (STDMETHODCALLTYPE *SetSamplerState_t)(IDirect3DDevice9 *, DWORD, D3DSAMPLERSTATETYPE, DWORD);

static SetProjection_t real_set_projection;
static SetPlayerProjection_t real_set_player_projection;
static SetSamplerState_t real_set_sampler_state;
static DWORD max_device_aniso = 16;

static BYTE *find_pattern(const char *pat, const char *mask, int nth)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    if (!base || !pat || !mask)
        return NULL;
    IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)base;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE)
        return NULL;
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE)
        return NULL;
    SIZE_T mlen = strlen(mask);
    DWORD size = nt->OptionalHeader.SizeOfImage;
    if (size <= mlen)
        return NULL;
    int found = 0;
    for (DWORD i = 0; i + mlen < size; i++) {
        SIZE_T j;
        for (j = 0; j < mlen; j++) {
            if (mask[j] != '?' && base[i + j] != (BYTE)pat[j])
                break;
        }
        if (j == mlen) {
            if (found == nth)
                return base + i;
            found++;
        }
    }
    return NULL;
}

static BYTE *rel_call_target(const BYTE *site)
{
    int32_t rel = *(const int32_t *)(site + 1);
    return (BYTE *)(site + 5 + rel);
}

static void __fastcall Hook_SetProjection(void *camera, void *edx, float fov, float aspect, float near_z, float far_z)
{
    float out_aspect = aspect;
    if (ui_backbuffer_w > 0 && ui_backbuffer_h > 0 && aspect > 1.25f && aspect < 1.40f) {
        out_aspect = (float)ui_backbuffer_w / (float)ui_backbuffer_h;
    }
    if (real_set_projection)
        real_set_projection(camera, edx, fov, out_aspect, near_z, far_z);
}

static void patch_camera_aspect(void)
{
    static const BYTE prologue[18] = {
        0xF3, 0x0F, 0x10, 0x44, 0x24, 0x04,
        0xF3, 0x0F, 0x10, 0x4C, 0x24, 0x08,
        0x83, 0xEC, 0x0C, 0x56, 0x8B, 0xF1
    };
    const BYTE *target = (const BYTE *)(uintptr_t)CAMERA_SET_PROJECTION;
    if (IsBadReadPtr(target, sizeof(prologue)) || memcmp(target, prologue, sizeof(prologue)) != 0) {
        logm("camera aspect: signature mismatch, skipped");
        return;
    }
    real_set_projection = (SetProjection_t)install_detour(CAMERA_SET_PROJECTION, prologue, 6, Hook_SetProjection);
    logm("camera aspect: %s", real_set_projection ? "installed" : "skipped");
}

static void __fastcall Hook_SetPlayerProjection(void *camera, void *edx, float fov)
{
    float scaled = fov * (float)cfg.fov_scale;
    if (scaled < 0.25f) scaled = 0.25f;
    if (scaled > 2.4f) scaled = 2.4f;
    if (real_set_player_projection)
        real_set_player_projection(camera, edx, scaled);
}

static void patch_player_fov(void)
{
    static const BYTE wrapper[] = {
        0x8B, 0x44, 0x24, 0x04,
        0x68, 0xA5, 0xAC, 0xA9, 0x3F,
        0x50,
        0xE8, 0xF1, 0xF4, 0xFF, 0xFF,
        0xC2, 0x04, 0x00
    };
    if (cfg.fov_scale == 1.0)
        return;
    const BYTE *target = (const BYTE *)(uintptr_t)PLAYER_SET_PROJECTION;
    if (IsBadReadPtr(target, sizeof(wrapper)) || memcmp(target, wrapper, sizeof(wrapper)) != 0) {
        logm("player fov: signature mismatch, skipped");
        return;
    }
    real_set_player_projection = (SetPlayerProjection_t)install_detour(PLAYER_SET_PROJECTION, wrapper, 9, Hook_SetPlayerProjection);
    logm("player fov: %s (scale=%.2f)", real_set_player_projection ? "installed" : "skipped", cfg.fov_scale);
}

static void __fastcall Hook_GrainSkip(void *self, void *edx, void *a, void *b, void *c)
{
    (void)self; (void)edx; (void)a; (void)b; (void)c;
}

static void patch_film_grain(void)
{
    if (cfg.film_grain)
        return;
    BYTE *p = find_pattern("\x51\x56\xD9\x6C\x24\x28\x52\x57\x8B\xCB\xE8????\x5F\x5E\x5B\x59\xC2\x0C\x00",
                           "xxxxxxxxxxx????xxxxxxx", 0);
    if (!p)
        return;
    BYTE *target = rel_call_target(p + 10);
    if (IsBadReadPtr(target, 6) || target[0] != 0x81 || target[1] != 0xEC || *(DWORD *)(target + 2) != 0x26C)
        return;
    put_call(p + 10, (void *)Hook_GrainSkip, 0);
    logm("film_grain: disabled");
}

static HRESULT STDMETHODCALLTYPE Hook_SetSamplerState(
    IDirect3DDevice9 *dev, DWORD sampler, D3DSAMPLERSTATETYPE type, DWORD value)
{
    if (!real_set_sampler_state)
        return D3DERR_INVALIDCALL;
    if (cfg.anisotropy > 1 && max_device_aniso > 1) {
        DWORD aniso = (DWORD)cfg.anisotropy;
        if (aniso > max_device_aniso) aniso = max_device_aniso;
        if ((type == D3DSAMP_MINFILTER || type == D3DSAMP_MAGFILTER) && value == D3DTEXF_LINEAR) {
            real_set_sampler_state(dev, sampler, D3DSAMP_MAXANISOTROPY, aniso);
            return real_set_sampler_state(dev, sampler, type, D3DTEXF_ANISOTROPIC);
        }
    }
    return real_set_sampler_state(dev, sampler, type, value);
}

static void apply_present_params(D3DPRESENT_PARAMETERS *pp)
{
    if (!pp)
        return;
    if (!cfg.vsync)
        pp->PresentationInterval = D3DPRESENT_INTERVAL_IMMEDIATE;
    if (cfg.mode == 1 || cfg.mode == 2)
        pp->Windowed = TRUE;
    if (cfg.resolution == 1280) { pp->BackBufferWidth = 1280; pp->BackBufferHeight = 720; }
    else if (cfg.resolution == 1920) { pp->BackBufferWidth = 1920; pp->BackBufferHeight = 1080; }
    else if (cfg.resolution == 2560) { pp->BackBufferWidth = 2560; pp->BackBufferHeight = 1440; }
    else if (cfg.resolution == 3840) { pp->BackBufferWidth = 3840; pp->BackBufferHeight = 2160; }
    if (pp->BackBufferWidth > 0) ui_backbuffer_w = pp->BackBufferWidth;
    if (pp->BackBufferHeight > 0) ui_backbuffer_h = pp->BackBufferHeight;
}

static void display_install_device(IDirect3DDevice9 *dev)
{
    if (!dev)
        return;
    D3DCAPS9 caps;
    if (SUCCEEDED(IDirect3DDevice9_GetDeviceCaps(dev, &caps)) && caps.MaxAnisotropy > 0)
        max_device_aniso = caps.MaxAnisotropy;
    if (cfg.anisotropy > 1 && !real_set_sampler_state)
        real_set_sampler_state = (SetSamplerState_t)patch_vtable(dev, 69, Hook_SetSamplerState);
    if (cfg.xbox_lighting || cfg.character_lighting > 0)
        lighting_install(dev);
}
