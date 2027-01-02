/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room D3D9 display, widescreen aspect/FOV, anisotropic filtering, and film grain hooks.
 * Addresses verified against GOG/Steam 1.0.2 CoCMainWin32.exe (CoCFix MIT reference). */
#pragma once

#define CAMERA_SET_PROJECTION 0x004347C0u
#define PLAYER_SET_PROJECTION 0x004352C0u

typedef void (__fastcall *SetProjection_t)(void *camera, void *edx, float fov, float aspect);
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
    BYTE *end = base + size;
    BYTE *p = base;
    while (p < end) {
        MEMORY_BASIC_INFORMATION mbi;
        if (!VirtualQuery(p, &mbi, sizeof(mbi)))
            break;
        BYTE *region_end = (BYTE *)mbi.BaseAddress + mbi.RegionSize;
        if (region_end <= p)
            break;
        if (region_end > end)
            region_end = end;
        if (mbi.State == MEM_COMMIT && !(mbi.Protect & (PAGE_NOACCESS | PAGE_GUARD)) &&
            (SIZE_T)(region_end - p) >= mlen) {
            BYTE *scan_end = region_end - mlen;
            for (BYTE *q = p; q <= scan_end; q++) {
                SIZE_T j;
                for (j = 0; j < mlen; j++) {
                    if (mask[j] != '?' && q[j] != (BYTE)pat[j])
                        break;
                }
                if (j == mlen) {
                    if (found == nth)
                        return q;
                    found++;
                }
            }
        }
        p = region_end;
    }
    return NULL;
}

static BYTE *rel_call_target(const BYTE *site)
{
    int32_t rel = *(const int32_t *)(site + 1);
    return (BYTE *)(site + 5 + rel);
}

static void __fastcall Hook_SetProjection(void *camera, void *edx, float fov, float aspect)
{
    float out_aspect = aspect;
    if (ui_backbuffer_w > 0 && ui_backbuffer_h > 0 && aspect > 1.25f && aspect < 1.40f) {
        out_aspect = (float)ui_backbuffer_w / (float)ui_backbuffer_h;
    }
    if (real_set_projection)
        real_set_projection(camera, edx, fov, out_aspect);
}

static void patch_camera_aspect(void)
{
    static const BYTE prologue[18] = {
        0xF3, 0x0F, 0x10, 0x44, 0x24, 0x04,
        0xF3, 0x0F, 0x10, 0x4C, 0x24, 0x08,
        0x83, 0xEC, 0x0C, 0x56, 0x8B, 0xF1
    };
    const BYTE *target = (const BYTE *)(uintptr_t)CAMERA_SET_PROJECTION;
    if (!is_readable_range(target, sizeof(prologue)) || memcmp(target, prologue, sizeof(prologue)) != 0) {
        logm("camera aspect: signature mismatch, skipped");
        return;
    }
    real_set_projection = (SetProjection_t)install_detour(CAMERA_SET_PROJECTION, prologue, 6, Hook_SetProjection);
    logm("camera aspect: %s", real_set_projection ? "installed" : "skipped");
}

static volatile LONG player_view_tick;

static void __fastcall Hook_SetPlayerProjection(void *camera, void *edx, float fov)
{
    InterlockedExchange(&player_view_tick, (LONG)GetTickCount());
    float scaled = (cfg.fov_scale != 1.0) ? (fov * (float)cfg.fov_scale) : fov;
    if (scaled < 10.0f) scaled = 10.0f;
    if (scaled > 179.0f) scaled = 179.0f;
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
    const BYTE *target = (const BYTE *)(uintptr_t)PLAYER_SET_PROJECTION;
    if (!is_readable_range(target, sizeof(wrapper)) || memcmp(target, wrapper, sizeof(wrapper)) != 0) {
        logm("player fov: signature mismatch, skipped");
        return;
    }
    real_set_player_projection = (SetPlayerProjection_t)install_detour(PLAYER_SET_PROJECTION, wrapper, 9, Hook_SetPlayerProjection);
    logm("player fov: %s (scale=%.2f)", real_set_player_projection ? "installed" : "skipped", cfg.fov_scale);
}

#define GUI_RECT_FN 0x004E1210u
#define GUI_TEXT_FN 0x004E0A50u

typedef void (__cdecl *GuiDrawRect_t)(void *renderer, float *screen, float *uv, void *a4, void *a5, void *a6);
typedef void (__fastcall *GuiDrawText_t)(void *self, void *edx, void *renderer, unsigned id, float x, float y, void *a5, void *a6);
typedef HRESULT (STDMETHODCALLTYPE *SetVertexShaderConstantF_t)(IDirect3DDevice9 *, UINT, const float *, UINT);

static GuiDrawRect_t real_gui_draw_rect;
static GuiDrawText_t real_gui_draw_text;
static SetVertexShaderConstantF_t real_set_vs_const_f;
static float ui_scale = 1.0f;
static float ui_offset = 0.0f;
static float ui_width = 0.0f;
static float ui_rect_pack_scale = 10.0f;
static BOOL ui_rect_pack_hooked;
static volatile LONG ui_in_text;

static float ui_map_x(float x)
{
    return x * ui_scale + ui_offset;
}

static void ui_update_metrics(DWORD width, DWORD height)
{
    if (width == 0 || height == 0)
        return;
    ui_backbuffer_w = width;
    ui_backbuffer_h = height;
    ui_width = (float)width;
    /* GUI rect vertices are packed into signed 16-bit ints after scaling by ui_rect_pack_scale.
     * At 4K (3840x2160), 3840 * 10 = 38400 overflows int16_t (32767) and breaks main menu graphics.
     * Halve the pack scale until max(width, height) * scale <= 30000. */
    float max_axis = (float)(width > height ? width : height);
    ui_rect_pack_scale = 10.0f;
    while (max_axis * ui_rect_pack_scale > 30000.0f)
        ui_rect_pack_scale *= 0.5f;

    float band = (float)height * (4.0f / 3.0f);
    if (band >= ui_width - 1.0f) {
        ui_scale = 1.0f;
        ui_offset = 0.0f;
    } else {
        ui_scale = band / ui_width;
        ui_offset = (ui_width - band) * 0.5f;
    }
}

static void __cdecl Hook_GuiDrawRect(void *renderer, float *screen, float *uv, void *a4, void *a5, void *a6)
{
    if (screen && ui_scale < 0.9999f && !(screen[0] <= 1.0f && screen[2] >= ui_width - 1.0f)) {
        float mapped[4];
        mapped[0] = ui_map_x(screen[0]);
        mapped[1] = screen[1];
        mapped[2] = ui_map_x(screen[2]);
        mapped[3] = screen[3];
        real_gui_draw_rect(renderer, mapped, uv, a4, a5, a6);
        return;
    }
    real_gui_draw_rect(renderer, screen, uv, a4, a5, a6);
}

static void __fastcall Hook_GuiDrawText(void *self, void *edx, void *renderer, unsigned id, float x, float y, void *a5, void *a6)
{
    if (ui_scale < 0.9999f) {
        LONG prev = InterlockedExchange(&ui_in_text, 1);
        real_gui_draw_text(self, edx, renderer, id, ui_map_x(x), y, a5, a6);
        InterlockedExchange(&ui_in_text, prev);
        return;
    }
    real_gui_draw_text(self, edx, renderer, id, x, y, a5, a6);
}

static HRESULT STDMETHODCALLTYPE Hook_SetVertexShaderConstantF(
    IDirect3DDevice9 *dev, UINT start, const float *data, UINT count)
{
    if (data && InterlockedCompareExchange(&ui_in_text, 0, 0) &&
        ui_scale < 0.9999f && start == 95 && count == 1) {
        float mapped[4] = { data[0] * ui_scale, data[1], data[2], data[3] };
        return real_set_vs_const_f(dev, start, mapped, count);
    }
    return real_set_vs_const_f(dev, start, data, count);
}

static BOOL patch_ui_rect_packing(void)
{
    static const struct {
        DWORD addr;
        BYTE expected[8];
        UINT operand_offset;
    } sites[] = {
        { 0x004E129Au, { 0xF3, 0x0F, 0x10, 0x05, 0x70, 0xAC, 0x68, 0x00 }, 4 },
        { 0x004E1438u, { 0xD9, 0x05, 0x70, 0xAC, 0x68, 0x00, 0x00, 0x00 }, 2 },
        { 0x004E145Cu, { 0xD9, 0x05, 0x70, 0xAC, 0x68, 0x00, 0x00, 0x00 }, 2 }
    };
    BYTE *first = (BYTE *)(uintptr_t)sites[0].addr;
    SIZE_T span = (SIZE_T)((sites[2].addr + 6u) - sites[0].addr);
    const float *scale_ptr = &ui_rect_pack_scale;
    DWORD old_prot = 0;

    if (!is_readable_range(first, span))
        return FALSE;
    for (UINT i = 0; i < ARRAYSIZE(sites); i++) {
        const BYTE *p = (const BYTE *)(uintptr_t)sites[i].addr;
        if (memcmp(p, sites[i].expected, sites[i].operand_offset + 4u) != 0)
            return FALSE;
    }
    if (!VirtualProtect(first, span, PAGE_EXECUTE_READWRITE, &old_prot))
        return FALSE;
    for (UINT i = 0; i < ARRAYSIZE(sites); i++) {
        BYTE *p = (BYTE *)(uintptr_t)sites[i].addr;
        memcpy(p + sites[i].operand_offset, &scale_ptr, sizeof(scale_ptr));
    }
    VirtualProtect(first, span, old_prot, &old_prot);
    FlushInstructionCache(GetCurrentProcess(), first, span);
    return TRUE;
}

static void target_resolution(HWND hwnd, UINT *out_w, UINT *out_h);

static void patch_ui_layout(void)
{
    static const BYTE rect_prologue[8] = { 0x83, 0xEC, 0x1C, 0x53, 0x8B, 0x5C, 0x24, 0x28 };
    static const BYTE text_prologue[7] = { 0x8B, 0x44, 0x24, 0x08, 0x83, 0xEC, 0x14 };
    UINT w = 0, h = 0;
    target_resolution(NULL, &w, &h);
    if (w > 0 && h > 0)
        ui_update_metrics(w, h);
    real_gui_draw_rect = (GuiDrawRect_t)install_detour(GUI_RECT_FN, rect_prologue, sizeof(rect_prologue), Hook_GuiDrawRect);
    ui_rect_pack_hooked = (real_gui_draw_rect != NULL) && patch_ui_rect_packing();
    real_gui_draw_text = (GuiDrawText_t)install_detour(GUI_TEXT_FN, text_prologue, sizeof(text_prologue), Hook_GuiDrawText);
    logm("ui layout: %lux%lu scale=%.4f offset=%.1f pack=%.1f (%s) rect=%s text=%s",
         (unsigned long)ui_backbuffer_w, (unsigned long)ui_backbuffer_h,
         ui_scale, ui_offset, ui_rect_pack_scale,
         ui_rect_pack_hooked ? "adjustable" : "stock",
         real_gui_draw_rect ? "ok" : "skipped",
         real_gui_draw_text ? "ok" : "skipped");
}

static void __fastcall Hook_GrainSkip0(void *self, void *edx)
{
    (void)self; (void)edx;
}
static void __fastcall Hook_GrainSkip1(void *self, void *edx, void *a)
{
    (void)self; (void)edx; (void)a;
}
static void __fastcall Hook_GrainSkip2(void *self, void *edx, void *a, void *b)
{
    (void)self; (void)edx; (void)a; (void)b;
}
static void __fastcall Hook_GrainSkip3(void *self, void *edx, void *a, void *b, void *c)
{
    (void)self; (void)edx; (void)a; (void)b; (void)c;
}
static void __fastcall Hook_GrainSkip4(void *self, void *edx, void *a, void *b, void *c, void *d)
{
    (void)self; (void)edx; (void)a; (void)b; (void)c; (void)d;
}

/* Scans a film-grain callee starting with sub esp, 0x26C for its matching add esp, 0x26C epilogue
 * and returns the callee stack-cleanup byte count (0, 4, 8, 12, or 16), or -1 if unrecognized. */
static int grain_detect_ret_bytes(const BYTE *target, size_t max_len)
{
    size_t i, j;
    if (!target || max_len < 16 || IsBadReadPtr(target, 16))
        return -1;
    for (i = 6; i + 10 < max_len; i++) {
        if (IsBadReadPtr(target + i, 16))
            return -1;
        /* add esp, 0x26C: 81 C4 6C 02 00 00 */
        if (target[i] == 0x81 && target[i + 1] == 0xC4 && *(const DWORD *)(target + i + 2) == 0x26Cu) {
            for (j = i + 6; j < i + 16 && j + 2 < max_len; j++) {
                if (target[j] == 0xC3)
                    return 0;
                if (target[j] == 0xC2 && target[j + 2] == 0x00) {
                    int n = (int)target[j + 1];
                    if (n == 0 || n == 4 || n == 8 || n == 12 || n == 16)
                        return n;
                    return -1;
                }
            }
        }
    }
    return -1;
}

static void patch_film_grain(void)
{
    void *hook = NULL;
    int ret_bytes;
    if (cfg.film_grain)
        return;
    BYTE *p = find_pattern("\x51\x56\xD9\x6C\x24\x28\x52\x57\x8B\xCB\xE8????\x5F\x5E\x5B\x59\xC2\x0C\x00",
                           "xxxxxxxxxxx????xxxxxxx", 0);
    if (!p)
        return;
    BYTE *target = rel_call_target(p + 10);
    if (IsBadReadPtr(target, 6) || target[0] != 0x81 || target[1] != 0xEC || *(DWORD *)(target + 2) != 0x26C)
        return;
    ret_bytes = grain_detect_ret_bytes(target, 4096);
    switch (ret_bytes) {
    case 0:  hook = (void *)Hook_GrainSkip0; break;
    case 4:  hook = (void *)Hook_GrainSkip1; break;
    case 8:  hook = (void *)Hook_GrainSkip2; break;
    case 12: hook = (void *)Hook_GrainSkip3; break;
    case 16: hook = (void *)Hook_GrainSkip4; break;
    default:
        logm("film_grain: skipped (unrecognized ret cleanup: %d)", ret_bytes);
        return;
    }
    put_call(p + 10, hook, 0);
    logm("film_grain: disabled (ret 0x%X)", ret_bytes);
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

typedef void (STDMETHODCALLTYPE *SetGammaRamp_t)(IDirect3DDevice9 *, UINT, DWORD, const D3DGAMMARAMP *);
typedef HRESULT (STDMETHODCALLTYPE *Reset_t)(IDirect3DDevice9 *, D3DPRESENT_PARAMETERS *);
static SetGammaRamp_t real_set_gamma_ramp;
static Reset_t real_device_reset;

static void gamma_remap_xbox_brightness(D3DGAMMARAMP *ramp)
{
    static BYTE pc[11][256], xbox[11][256];
    static int ready;
    if (!ramp)
        return;
    if (!ready) {
        for (int notch = 0; notch <= 10; notch++) {
            for (int i = 0; i < 256; i++) {
                pc[notch][i] = (BYTE)(255.0 * pow((double)i / 255.0, 1.0 / (0.5 + notch * 0.10)));
                xbox[notch][i] = (BYTE)(255.0 * pow((double)i / 255.0, 1.0 / (0.5 + notch * 0.07)));
            }
        }
        ready = 1;
    }
    for (int i = 0; i < 256; i++) {
        if (ramp->red[i] != ramp->green[i] || ramp->red[i] != ramp->blue[i])
            return;
    }
    int best = -1, best_error = 513;
    for (int notch = 0; notch <= 10; notch++) {
        int error = 0, i;
        for (i = 0; i < 256; i++) {
            int delta = abs((int)(ramp->red[i] >> 8) - (int)pc[notch][i]);
            if (delta > 2)
                break;
            error += delta;
        }
        if (i == 256 && error < best_error) {
            best = notch;
            best_error = error;
        }
    }
    if (best >= 0) {
        for (int i = 0; i < 256; i++) {
            WORD v = (WORD)xbox[best][i] << 8;
            ramp->red[i] = v;
            ramp->green[i] = v;
            ramp->blue[i] = v;
        }
    }
}

static D3DGAMMARAMP gamma_cur_ramp;
static volatile LONG gamma_lut_dirty;
static volatile LONG gamma_is_identity = 1;
static IDirect3DPixelShader9 *gamma_ps;
static IDirect3DTexture9 *gamma_copy_tex;
static IDirect3DTexture9 *gamma_lut_tex;
static IDirect3DStateBlock9 *gamma_sb;
static UINT gamma_copy_w, gamma_copy_h;
static D3DFORMAT gamma_copy_fmt;
static BOOL gamma_failed;

static void release_gamma_resources(void)
{
    if (gamma_sb) { IDirect3DStateBlock9_Release(gamma_sb); gamma_sb = NULL; }
    if (gamma_copy_tex) { IDirect3DTexture9_Release(gamma_copy_tex); gamma_copy_tex = NULL; }
    if (gamma_lut_tex) { IDirect3DTexture9_Release(gamma_lut_tex); gamma_lut_tex = NULL; }
    if (gamma_ps) { IDirect3DPixelShader9_Release(gamma_ps); gamma_ps = NULL; }
    gamma_copy_w = gamma_copy_h = 0;
    gamma_failed = FALSE;
}

static BOOL ensure_gamma_resources(IDirect3DDevice9 *dev, const D3DSURFACE_DESC *bd)
{
    if (gamma_failed || !dev || !bd)
        return FALSE;
    if (!gamma_ps) {
        static const char hlsl[] =
            "sampler2D sScene : register(s0);\n"
            "sampler2D sLut   : register(s1);\n"
            "float4 main(float2 uv : TEXCOORD0) : COLOR0 {\n"
            "  float4 c = tex2D(sScene, uv);\n"
            "  float r = tex2D(sLut, float2(c.r, 0.5)).r;\n"
            "  float g = tex2D(sLut, float2(c.g, 0.5)).g;\n"
            "  float b = tex2D(sLut, float2(c.b, 0.5)).b;\n"
            "  return float4(r, g, b, c.a);\n"
            "}\n";
        HMODULE d3dc = LoadLibraryA("d3dcompiler_47.dll");
        if (!d3dc) d3dc = LoadLibraryA("d3dcompiler_43.dll");
        typedef HRESULT (WINAPI *D3DCompile_fn)(const void *, SIZE_T, LPCSTR, const void *, void *, LPCSTR, LPCSTR, UINT, UINT, ID3DBlob **, ID3DBlob **);
        D3DCompile_fn compile = d3dc ? (D3DCompile_fn)GetProcAddress(d3dc, "D3DCompile") : NULL;
        ID3DBlob *code = NULL, *err = NULL;
        if (!compile || FAILED(compile(hlsl, sizeof(hlsl) - 1, "gamma", NULL, NULL, "main", "ps_2_0", 0, 0, &code, &err)) || !code) {
            if (err) err->lpVtbl->Release(err);
            gamma_failed = TRUE;
            return FALSE;
        }
        if (err) err->lpVtbl->Release(err);
        HRESULT hr = IDirect3DDevice9_CreatePixelShader(dev, (const DWORD *)code->lpVtbl->GetBufferPointer(code), &gamma_ps);
        code->lpVtbl->Release(code);
        if (FAILED(hr) || !gamma_ps) {
            gamma_failed = TRUE;
            return FALSE;
        }
    }
    if (!gamma_sb) {
        if (FAILED(IDirect3DDevice9_CreateStateBlock(dev, D3DSBT_ALL, &gamma_sb))) {
            gamma_failed = TRUE;
            return FALSE;
        }
    }
    if (!gamma_lut_tex) {
        if (FAILED(IDirect3DDevice9_CreateTexture(dev, 256, 1, 1, 0, D3DFMT_A8R8G8B8, D3DPOOL_MANAGED, &gamma_lut_tex, NULL))) {
            gamma_failed = TRUE;
            return FALSE;
        }
        InterlockedExchange(&gamma_lut_dirty, 1);
    }
    if (!gamma_copy_tex || gamma_copy_w != bd->Width || gamma_copy_h != bd->Height || gamma_copy_fmt != bd->Format) {
        if (gamma_copy_tex) { IDirect3DTexture9_Release(gamma_copy_tex); gamma_copy_tex = NULL; }
        if (FAILED(IDirect3DDevice9_CreateTexture(dev, bd->Width, bd->Height, 1, D3DUSAGE_RENDERTARGET, bd->Format, D3DPOOL_DEFAULT, &gamma_copy_tex, NULL))) {
            gamma_failed = TRUE;
            return FALSE;
        }
        gamma_copy_w = bd->Width;
        gamma_copy_h = bd->Height;
        gamma_copy_fmt = bd->Format;
    }
    if (InterlockedExchange(&gamma_lut_dirty, 0)) {
        D3DLOCKED_RECT lr;
        if (SUCCEEDED(IDirect3DTexture9_LockRect(gamma_lut_tex, 0, &lr, NULL, 0))) {
            DWORD *px = (DWORD *)lr.pBits;
            for (int i = 0; i < 256; i++) {
                BYTE r = (BYTE)(gamma_cur_ramp.red[i] >> 8);
                BYTE g = (BYTE)(gamma_cur_ramp.green[i] >> 8);
                BYTE b = (BYTE)(gamma_cur_ramp.blue[i] >> 8);
                px[i] = D3DCOLOR_ARGB(255, r, g, b);
            }
            IDirect3DTexture9_UnlockRect(gamma_lut_tex, 0);
        }
    }
    return TRUE;
}

static void apply_windowed_gamma(IDirect3DDevice9 *dev)
{
    if (!dev || gamma_failed || InterlockedCompareExchange(&gamma_is_identity, 0, 0))
        return;
    IDirect3DSurface9 *bb = NULL, *copy = NULL, *old_rt = NULL, *old_ds = NULL;
    D3DSURFACE_DESC bd;
    if (FAILED(IDirect3DDevice9_GetBackBuffer(dev, 0, 0, D3DBACKBUFFER_TYPE_MONO, &bb)) || !bb)
        return;
    if (FAILED(IDirect3DSurface9_GetDesc(bb, &bd)) || !ensure_gamma_resources(dev, &bd) ||
        FAILED(IDirect3DTexture9_GetSurfaceLevel(gamma_copy_tex, 0, &copy))) {
        IDirect3DSurface9_Release(bb);
        return;
    }
    if (SUCCEEDED(IDirect3DDevice9_StretchRect(dev, bb, NULL, copy, NULL, D3DTEXF_NONE))) {
        D3DVIEWPORT9 vp = { 0, 0, bd.Width, bd.Height, 0.0f, 1.0f };
        struct { float x, y, z, rhw, u, v; } quad[4];
        for (int i = 0; i < 4; i++) {
            quad[i].x = (i & 1 ? (float)bd.Width : 0.0f) - 0.5f;
            quad[i].y = (i & 2 ? (float)bd.Height : 0.0f) - 0.5f;
            quad[i].z = 0.0f;
            quad[i].rhw = 1.0f;
            quad[i].u = (i & 1) ? 1.0f : 0.0f;
            quad[i].v = (i & 2) ? 1.0f : 0.0f;
        }
        IDirect3DStateBlock9_Capture(gamma_sb);
        IDirect3DDevice9_GetRenderTarget(dev, 0, &old_rt);
        IDirect3DDevice9_GetDepthStencilSurface(dev, &old_ds);
        IDirect3DDevice9_SetRenderTarget(dev, 0, bb);
        IDirect3DDevice9_SetDepthStencilSurface(dev, NULL);
        IDirect3DDevice9_SetViewport(dev, &vp);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_ZENABLE, D3DZB_FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_ZWRITEENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_ALPHABLENDENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_ALPHATESTENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_STENCILENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_SCISSORTESTENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_FOGENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_CULLMODE, D3DCULL_NONE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_COLORWRITEENABLE, 0xF);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_SRGBWRITEENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_FILLMODE, D3DFILL_SOLID);
        IDirect3DDevice9_SetVertexShader(dev, NULL);
        IDirect3DDevice9_SetPixelShader(dev, gamma_ps);
        IDirect3DDevice9_SetFVF(dev, D3DFVF_XYZRHW | D3DFVF_TEX1);
        IDirect3DDevice9_SetTexture(dev, 0, (IDirect3DBaseTexture9 *)gamma_copy_tex);
        IDirect3DDevice9_SetTexture(dev, 1, (IDirect3DBaseTexture9 *)gamma_lut_tex);
        for (DWORD s = 0; s < 2; s++) {
            IDirect3DDevice9_SetSamplerState(dev, s, D3DSAMP_MINFILTER, D3DTEXF_POINT);
            IDirect3DDevice9_SetSamplerState(dev, s, D3DSAMP_MAGFILTER, D3DTEXF_POINT);
            IDirect3DDevice9_SetSamplerState(dev, s, D3DSAMP_MIPFILTER, D3DTEXF_NONE);
            IDirect3DDevice9_SetSamplerState(dev, s, D3DSAMP_ADDRESSU, D3DTADDRESS_CLAMP);
            IDirect3DDevice9_SetSamplerState(dev, s, D3DSAMP_ADDRESSV, D3DTADDRESS_CLAMP);
            IDirect3DDevice9_SetSamplerState(dev, s, D3DSAMP_SRGBTEXTURE, FALSE);
        }
        if (SUCCEEDED(IDirect3DDevice9_BeginScene(dev))) {
            IDirect3DDevice9_DrawPrimitiveUP(dev, D3DPT_TRIANGLESTRIP, 2, quad, sizeof(quad[0]));
            IDirect3DDevice9_EndScene(dev);
        }
        IDirect3DDevice9_SetRenderTarget(dev, 0, old_rt);
        IDirect3DDevice9_SetDepthStencilSurface(dev, old_ds);
        IDirect3DStateBlock9_Apply(gamma_sb);
        if (old_rt) IDirect3DSurface9_Release(old_rt);
        if (old_ds) IDirect3DSurface9_Release(old_ds);
    }
    IDirect3DSurface9_Release(copy);
    IDirect3DSurface9_Release(bb);
}

/* ---- Multiplayer in-game status notice overlay (#22) ---- */

static IDirect3DTexture9 *mp_notice_tex;
static IDirect3DStateBlock9 *mp_notice_sb;
static char mp_notice_drawn[200];
static UINT mp_notice_w, mp_notice_h;

typedef struct {
    IDirect3DTexture9 *tex;
    char key[1024];
    UINT w, h;
} MpOverlayPanelCache;

static MpOverlayPanelCache mp_ovl_feed_card;
static MpOverlayPanelCache mp_ovl_roster_card;
static MpOverlayPanelCache mp_ovl_menu_card;

static void release_mp_panel_card(MpOverlayPanelCache *card)
{
    if (card->tex) { IDirect3DTexture9_Release(card->tex); card->tex = NULL; }
    card->key[0] = 0;
    card->w = card->h = 0;
}

static void release_mp_notice_resources(void)
{
    if (mp_notice_sb) { IDirect3DStateBlock9_Release(mp_notice_sb); mp_notice_sb = NULL; }
    if (mp_notice_tex) { IDirect3DTexture9_Release(mp_notice_tex); mp_notice_tex = NULL; }
    mp_notice_drawn[0] = 0;
    mp_notice_w = mp_notice_h = 0;
    release_mp_panel_card(&mp_ovl_feed_card);
    release_mp_panel_card(&mp_ovl_roster_card);
    release_mp_panel_card(&mp_ovl_menu_card);
}

static void draw_mp_notice_overlay(IDirect3DDevice9 *dev)
{
    if (!dev || !mp_notice_text[0] || ui_backbuffer_w == 0 || ui_backbuffer_h == 0)
        return;
    if (!mp_notice_sb && FAILED(IDirect3DDevice9_CreateStateBlock(dev, D3DSBT_ALL, &mp_notice_sb)))
        return;
    if (!mp_notice_tex || strcmp(mp_notice_drawn, mp_notice_text) != 0) {
        if (mp_notice_tex) { IDirect3DTexture9_Release(mp_notice_tex); mp_notice_tex = NULL; }
        lstrcpynA(mp_notice_drawn, mp_notice_text, sizeof(mp_notice_drawn));
        int font_px = (int)(ui_backbuffer_h / 36);
        if (font_px < 16) font_px = 16;
        if (font_px > 42) font_px = 42;
        HDC hdc = CreateCompatibleDC(NULL);
        if (!hdc)
            return;
        HFONT font = CreateFontA(-font_px, 0, 0, 0, FW_SEMIBOLD, FALSE, FALSE, FALSE,
                                 DEFAULT_CHARSET, OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS,
                                 ANTIALIASED_QUALITY, DEFAULT_PITCH | FF_SWISS, "Segoe UI");
        if (!font) {
            DeleteDC(hdc);
            return;
        }
        HGDIOBJ old_font = SelectObject(hdc, font);
        RECT rc = { 0, 0, (LONG)(ui_backbuffer_w * 3 / 4), 0 };
        DrawTextA(hdc, mp_notice_drawn, -1, &rc, DT_CALCRECT | DT_SINGLELINE | DT_NOPREFIX);
        int tw = (int)(rc.right - rc.left) + font_px * 2;
        int th = (int)(rc.bottom - rc.top) + font_px;
        if (tw < 64) tw = 64;
        if (th < 28) th = 28;
        BITMAPINFO bmi;
        memset(&bmi, 0, sizeof(bmi));
        bmi.bmiHeader.biSize = sizeof(bmi.bmiHeader);
        bmi.bmiHeader.biWidth = tw;
        bmi.bmiHeader.biHeight = -th;
        bmi.bmiHeader.biPlanes = 1;
        bmi.bmiHeader.biBitCount = 32;
        bmi.bmiHeader.biCompression = BI_RGB;
        void *bits = NULL;
        HBITMAP bmp = CreateDIBSection(hdc, &bmi, DIB_RGB_COLORS, &bits, NULL, 0);
        if (bmp && bits) {
            HGDIOBJ old_bmp = SelectObject(hdc, bmp);
            RECT box = { 0, 0, tw, th };
            HBRUSH bg = CreateSolidBrush(RGB(16, 16, 22));
            FillRect(hdc, &box, bg);
            DeleteObject(bg);
            SetBkMode(hdc, TRANSPARENT);
            SetTextColor(hdc, RGB(242, 242, 248));
            DrawTextA(hdc, mp_notice_drawn, -1, &box, DT_CENTER | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
            GdiFlush();
            if (SUCCEEDED(IDirect3DDevice9_CreateTexture(dev, (UINT)tw, (UINT)th, 1, 0, D3DFMT_A8R8G8B8, D3DPOOL_MANAGED, &mp_notice_tex, NULL))) {
                D3DLOCKED_RECT lr;
                if (SUCCEEDED(IDirect3DTexture9_LockRect(mp_notice_tex, 0, &lr, NULL, 0))) {
                    const DWORD *src_px = (const DWORD *)bits;
                    for (int y = 0; y < th; y++) {
                        DWORD *dst_px = (DWORD *)((BYTE *)lr.pBits + y * lr.Pitch);
                        for (int x = 0; x < tw; x++) {
                            DWORD c = src_px[y * tw + x] & 0x00FFFFFFu;
                            BYTE a = (c == 0x00101016u) ? 205 : 255;
                            dst_px[x] = ((DWORD)a << 24) | c;
                        }
                    }
                    IDirect3DTexture9_UnlockRect(mp_notice_tex, 0);
                }
                mp_notice_w = (UINT)tw;
                mp_notice_h = (UINT)th;
            }
            SelectObject(hdc, old_bmp);
            DeleteObject(bmp);
        }
        SelectObject(hdc, old_font);
        DeleteObject(font);
        DeleteDC(hdc);
    }
    if (!mp_notice_tex || mp_notice_w == 0 || mp_notice_h == 0)
        return;

    IDirect3DSurface9 *bb = NULL, *old_rt = NULL, *old_ds = NULL;
    if (FAILED(IDirect3DDevice9_GetBackBuffer(dev, 0, 0, D3DBACKBUFFER_TYPE_MONO, &bb)) || !bb)
        return;

    D3DVIEWPORT9 vp = { 0, 0, ui_backbuffer_w, ui_backbuffer_h, 0.0f, 1.0f };
    float x0 = ((float)ui_backbuffer_w - (float)mp_notice_w) * 0.5f - 0.5f;
    float y0 = (float)ui_backbuffer_h * 0.04f - 0.5f;
    float x1 = x0 + (float)mp_notice_w;
    float y1 = y0 + (float)mp_notice_h;
    struct { float x, y, z, rhw, u, v; } quad[4] = {
        { x0, y0, 0.0f, 1.0f, 0.0f, 0.0f },
        { x1, y0, 0.0f, 1.0f, 1.0f, 0.0f },
        { x0, y1, 0.0f, 1.0f, 0.0f, 1.0f },
        { x1, y1, 0.0f, 1.0f, 1.0f, 1.0f },
    };
    IDirect3DStateBlock9_Capture(mp_notice_sb);
    IDirect3DDevice9_GetRenderTarget(dev, 0, &old_rt);
    IDirect3DDevice9_GetDepthStencilSurface(dev, &old_ds);
    IDirect3DDevice9_SetRenderTarget(dev, 0, bb);
    IDirect3DDevice9_SetDepthStencilSurface(dev, NULL);
    IDirect3DDevice9_SetViewport(dev, &vp);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ZENABLE, D3DZB_FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ZWRITEENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ALPHABLENDENABLE, TRUE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_SRCBLEND, D3DBLEND_SRCALPHA);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_DESTBLEND, D3DBLEND_INVSRCALPHA);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ALPHATESTENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_STENCILENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_SCISSORTESTENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_FOGENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_CULLMODE, D3DCULL_NONE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_LIGHTING, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_COLORWRITEENABLE, 0xF);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_SRGBWRITEENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_FILLMODE, D3DFILL_SOLID);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_COLOROP, D3DTOP_SELECTARG1);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_COLORARG1, D3DTA_TEXTURE);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_ALPHAOP, D3DTOP_SELECTARG1);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_ALPHAARG1, D3DTA_TEXTURE);
    IDirect3DDevice9_SetVertexShader(dev, NULL);
    IDirect3DDevice9_SetPixelShader(dev, NULL);
    IDirect3DDevice9_SetFVF(dev, D3DFVF_XYZRHW | D3DFVF_TEX1);
    IDirect3DDevice9_SetTexture(dev, 0, (IDirect3DBaseTexture9 *)mp_notice_tex);
    if (SUCCEEDED(IDirect3DDevice9_BeginScene(dev))) {
        IDirect3DDevice9_DrawPrimitiveUP(dev, D3DPT_TRIANGLESTRIP, 2, quad, sizeof(quad[0]));
        IDirect3DDevice9_EndScene(dev);
    }
    IDirect3DDevice9_SetRenderTarget(dev, 0, old_rt);
    IDirect3DDevice9_SetDepthStencilSurface(dev, old_ds);
    IDirect3DStateBlock9_Apply(mp_notice_sb);
    if (old_rt) IDirect3DSurface9_Release(old_rt);
    if (old_ds) IDirect3DSurface9_Release(old_ds);
    IDirect3DSurface9_Release(bb);
}

static void mp_draw_text_card(IDirect3DDevice9 *dev, MpOverlayPanelCache *card,
                              const char *title, const char *const *lines, int line_count,
                              int highlight_idx, const char *key,
                              float x0, float y0, int align_right)
{
    if (!dev || !card || !key || !key[0] || line_count <= 0 || ui_backbuffer_w == 0 || ui_backbuffer_h == 0)
        return;
    if (!mp_notice_sb && FAILED(IDirect3DDevice9_CreateStateBlock(dev, D3DSBT_ALL, &mp_notice_sb)))
        return;
    if (!card->tex || strcmp(card->key, key) != 0) {
        release_mp_panel_card(card);
        lstrcpynA(card->key, key, sizeof(card->key));
        int font_px = (int)(ui_backbuffer_h / 46);
        if (font_px < 13) font_px = 13;
        if (font_px > 26) font_px = 26;
        int pad_x = font_px;
        int pad_y = font_px / 2 + 2;
        int row_h = font_px + 6;
        HDC hdc = CreateCompatibleDC(NULL);
        if (!hdc)
            return;
        HFONT font = CreateFontA(-font_px, 0, 0, 0, FW_NORMAL, FALSE, FALSE, FALSE,
                                 DEFAULT_CHARSET, OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS,
                                 ANTIALIASED_QUALITY, DEFAULT_PITCH | FF_SWISS, "Segoe UI");
        HFONT bold = CreateFontA(-font_px, 0, 0, 0, FW_SEMIBOLD, FALSE, FALSE, FALSE,
                                 DEFAULT_CHARSET, OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS,
                                 ANTIALIASED_QUALITY, DEFAULT_PITCH | FF_SWISS, "Segoe UI");
        if (!font || !bold) {
            if (font) DeleteObject(font);
            if (bold) DeleteObject(bold);
            DeleteDC(hdc);
            return;
        }
        int max_w = 180;
        HGDIOBJ old_font = SelectObject(hdc, bold);
        if (title && title[0]) {
            RECT rc = { 0, 0, (LONG)(ui_backbuffer_w / 2), 0 };
            DrawTextA(hdc, title, -1, &rc, DT_CALCRECT | DT_SINGLELINE | DT_NOPREFIX);
            if ((int)(rc.right - rc.left) > max_w) max_w = (int)(rc.right - rc.left);
        }
        SelectObject(hdc, font);
        for (int i = 0; i < line_count; i++) {
            RECT rc = { 0, 0, (LONG)(ui_backbuffer_w / 2), 0 };
            DrawTextA(hdc, lines[i] ? lines[i] : "", -1, &rc, DT_CALCRECT | DT_SINGLELINE | DT_NOPREFIX);
            if ((int)(rc.right - rc.left) > max_w) max_w = (int)(rc.right - rc.left);
        }
        int tw = max_w + pad_x * 2;
        int th = pad_y * 2 + row_h * line_count + ((title && title[0]) ? (row_h + 4) : 0);
        if (tw > (int)(ui_backbuffer_w * 3 / 4)) tw = (int)(ui_backbuffer_w * 3 / 4);
        BITMAPINFO bmi;
        memset(&bmi, 0, sizeof(bmi));
        bmi.bmiHeader.biSize = sizeof(bmi.bmiHeader);
        bmi.bmiHeader.biWidth = tw;
        bmi.bmiHeader.biHeight = -th;
        bmi.bmiHeader.biPlanes = 1;
        bmi.bmiHeader.biBitCount = 32;
        bmi.bmiHeader.biCompression = BI_RGB;
        void *bits = NULL;
        HBITMAP bmp = CreateDIBSection(hdc, &bmi, DIB_RGB_COLORS, &bits, NULL, 0);
        if (bmp && bits) {
            HGDIOBJ old_bmp = SelectObject(hdc, bmp);
            RECT box = { 0, 0, tw, th };
            HBRUSH bg = CreateSolidBrush(RGB(14, 15, 21));
            FillRect(hdc, &box, bg);
            DeleteObject(bg);
            SetBkMode(hdc, TRANSPARENT);
            int y = pad_y;
            if (title && title[0]) {
                RECT tr = { pad_x, y, tw - pad_x, y + row_h };
                SelectObject(hdc, bold);
                SetTextColor(hdc, RGB(236, 198, 118));
                DrawTextA(hdc, title, -1, &tr, DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
                y += row_h + 4;
            }
            SelectObject(hdc, font);
            for (int i = 0; i < line_count; i++) {
                RECT lr_box = { pad_x - 4, y, tw - pad_x + 4, y + row_h };
                if (i == highlight_idx) {
                    HBRUSH hi = CreateSolidBrush(RGB(44, 72, 108));
                    FillRect(hdc, &lr_box, hi);
                    DeleteObject(hi);
                    SetTextColor(hdc, RGB(255, 255, 255));
                } else {
                    SetTextColor(hdc, RGB(232, 234, 240));
                }
                RECT tr = { pad_x, y, tw - pad_x, y + row_h };
                DrawTextA(hdc, lines[i] ? lines[i] : "", -1, &tr, DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
                y += row_h;
            }
            GdiFlush();
            if (SUCCEEDED(IDirect3DDevice9_CreateTexture(dev, (UINT)tw, (UINT)th, 1, 0, D3DFMT_A8R8G8B8, D3DPOOL_MANAGED, &card->tex, NULL))) {
                D3DLOCKED_RECT lr;
                if (SUCCEEDED(IDirect3DTexture9_LockRect(card->tex, 0, &lr, NULL, 0))) {
                    const DWORD *src_px = (const DWORD *)bits;
                    for (int py = 0; py < th; py++) {
                        DWORD *dst_px = (DWORD *)((BYTE *)lr.pBits + py * lr.Pitch);
                        for (int px = 0; px < tw; px++) {
                            DWORD c = src_px[py * tw + px] & 0x00FFFFFFu;
                            BYTE a = (c == 0x000E0F15u) ? 205 : 255;
                            dst_px[px] = ((DWORD)a << 24) | c;
                        }
                    }
                    IDirect3DTexture9_UnlockRect(card->tex, 0);
                }
                card->w = (UINT)tw;
                card->h = (UINT)th;
            }
            SelectObject(hdc, old_bmp);
            DeleteObject(bmp);
        }
        SelectObject(hdc, old_font);
        DeleteObject(font);
        DeleteObject(bold);
        DeleteDC(hdc);
    }
    if (!card->tex || card->w == 0 || card->h == 0)
        return;

    IDirect3DSurface9 *bb = NULL, *old_rt = NULL, *old_ds = NULL;
    if (FAILED(IDirect3DDevice9_GetBackBuffer(dev, 0, 0, D3DBACKBUFFER_TYPE_MONO, &bb)) || !bb)
        return;
    D3DVIEWPORT9 vp = { 0, 0, ui_backbuffer_w, ui_backbuffer_h, 0.0f, 1.0f };
    float dx = align_right ? (x0 - (float)card->w) : x0;
    float x1 = dx + (float)card->w;
    float y1 = y0 + (float)card->h;
    struct { float x, y, z, rhw, u, v; } quad[4] = {
        { dx - 0.5f, y0 - 0.5f, 0.0f, 1.0f, 0.0f, 0.0f },
        { x1 - 0.5f, y0 - 0.5f, 0.0f, 1.0f, 1.0f, 0.0f },
        { dx - 0.5f, y1 - 0.5f, 0.0f, 1.0f, 0.0f, 1.0f },
        { x1 - 0.5f, y1 - 0.5f, 0.0f, 1.0f, 1.0f, 1.0f },
    };
    IDirect3DStateBlock9_Capture(mp_notice_sb);
    IDirect3DDevice9_GetRenderTarget(dev, 0, &old_rt);
    IDirect3DDevice9_GetDepthStencilSurface(dev, &old_ds);
    IDirect3DDevice9_SetRenderTarget(dev, 0, bb);
    IDirect3DDevice9_SetDepthStencilSurface(dev, NULL);
    IDirect3DDevice9_SetViewport(dev, &vp);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ZENABLE, D3DZB_FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ZWRITEENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ALPHABLENDENABLE, TRUE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_SRCBLEND, D3DBLEND_SRCALPHA);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_DESTBLEND, D3DBLEND_INVSRCALPHA);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ALPHATESTENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_STENCILENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_SCISSORTESTENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_FOGENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_CULLMODE, D3DCULL_NONE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_LIGHTING, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_COLORWRITEENABLE, 0xF);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_SRGBWRITEENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_FILLMODE, D3DFILL_SOLID);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_COLOROP, D3DTOP_SELECTARG1);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_COLORARG1, D3DTA_TEXTURE);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_ALPHAOP, D3DTOP_SELECTARG1);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_ALPHAARG1, D3DTA_TEXTURE);
    IDirect3DDevice9_SetVertexShader(dev, NULL);
    IDirect3DDevice9_SetPixelShader(dev, NULL);
    IDirect3DDevice9_SetFVF(dev, D3DFVF_XYZRHW | D3DFVF_TEX1);
    IDirect3DDevice9_SetTexture(dev, 0, (IDirect3DBaseTexture9 *)card->tex);
    if (SUCCEEDED(IDirect3DDevice9_BeginScene(dev))) {
        IDirect3DDevice9_DrawPrimitiveUP(dev, D3DPT_TRIANGLESTRIP, 2, quad, sizeof(quad[0]));
        IDirect3DDevice9_EndScene(dev);
    }
    IDirect3DDevice9_SetRenderTarget(dev, 0, old_rt);
    IDirect3DDevice9_SetDepthStencilSurface(dev, old_ds);
    IDirect3DStateBlock9_Apply(mp_notice_sb);
    if (old_rt) IDirect3DSurface9_Release(old_rt);
    if (old_ds) IDirect3DSurface9_Release(old_ds);
    IDirect3DSurface9_Release(bb);
}

static void draw_mp_overlay_panels(IDirect3DDevice9 *dev)
{
    if (!dev || !mpg.on || ui_backbuffer_w == 0 || ui_backbuffer_h == 0)
        return;

    /* 1. Event feed (top-left) */
    if (mpg.overlay.feed_count > 0) {
        const char *lines[MP_OVL_FEED_MAX];
        char key[1024];
        size_t pos = 0;
        int n = mpg.overlay.feed_count;
        if (n > MP_OVL_FEED_MAX) n = MP_OVL_FEED_MAX;
        key[0] = 0;
        for (int i = 0; i < n; i++) {
            lines[i] = mpg.overlay.feed[i].text;
            int w = snprintf(key + pos, sizeof(key) - pos, "%s\n", lines[i]);
            if (w > 0 && (size_t)w < sizeof(key) - pos) pos += (size_t)w;
        }
        mp_draw_text_card(dev, &mp_ovl_feed_card, NULL, lines, n, -1, key,
                          (float)ui_backbuffer_w * 0.02f, (float)ui_backbuffer_h * 0.12f, 0);
    }

    /* 2. Roster panel (F9, top-right) */
    if (mpg.overlay.show_roster && mpg.overlay.roster_count > 0) {
        char bufs[MP_OVL_ROSTER_MAX][128];
        const char *lines[MP_OVL_ROSTER_MAX];
        char key[1024];
        size_t pos = 0;
        int n = mpg.overlay.roster_count;
        if (n > MP_OVL_ROSTER_MAX) n = MP_OVL_ROSTER_MAX;
        key[0] = 0;
        for (int i = 0; i < n; i++) {
            const MpOverlayRosterEntry *e = &mpg.overlay.roster[i];
            if (e->ping_ms >= 0)
                snprintf(bufs[i], sizeof(bufs[i]), "#%d  %s  (%d ms)", e->slot + 1, e->name, e->ping_ms);
            else
                snprintf(bufs[i], sizeof(bufs[i]), "#%d  %s  (%s)", e->slot + 1, e->name,
                         e->level[0] ? e->level : "--");
            lines[i] = bufs[i];
            int w = snprintf(key + pos, sizeof(key) - pos, "%s\n", lines[i]);
            if (w > 0 && (size_t)w < sizeof(key) - pos) pos += (size_t)w;
        }
        mp_draw_text_card(dev, &mp_ovl_roster_card, "Players (F9)", lines, n, -1, key,
                          (float)ui_backbuffer_w * 0.98f, (float)ui_backbuffer_h * 0.12f, 1);
    }

    /* 3. Quick menu panel (F2, left-center) */
    if (mpg.overlay.show_menu && mpg.overlay.menu_count > 0) {
        char bufs[MP_OVL_MENU_MAX + 1][96];
        const char *lines[MP_OVL_MENU_MAX + 1];
        char key[1024];
        size_t pos = 0;
        int n = mpg.overlay.menu_count;
        if (n > MP_OVL_MENU_MAX) n = MP_OVL_MENU_MAX;
        key[0] = 0;
        for (int i = 0; i < n; i++) {
            if (mpg.overlay.menu[i].action == MP_OVL_ACT_LEAVE && mpg.overlay.leave_confirm && i == mpg.overlay.menu_selected)
                snprintf(bufs[i], sizeof(bufs[i]), "Confirm Leave Session?");
            else
                snprintf(bufs[i], sizeof(bufs[i]), "%s", mpg.overlay.menu[i].label);
            lines[i] = bufs[i];
            int w = snprintf(key + pos, sizeof(key) - pos, "%d:%s\n", i == mpg.overlay.menu_selected ? 1 : 0, lines[i]);
            if (w > 0 && (size_t)w < sizeof(key) - pos) pos += (size_t)w;
        }
        snprintf(bufs[n], sizeof(bufs[n]), "Up/Down: Move  Enter: Select  Esc/F2: Close");
        lines[n] = bufs[n];
        mp_draw_text_card(dev, &mp_ovl_menu_card, "Multiplayer Menu (F2)", lines, n + 1,
                          mpg.overlay.menu_selected, key,
                          (float)ui_backbuffer_w * 0.02f, (float)ui_backbuffer_h * 0.36f, 0);
    }
}

/* ---- Optional weapon wheel (#123): drawn while the chosen pad button is held ---- */

static IDirect3DTexture9 *radial_tex[RADIAL_SLOTS + 1]; /* index 0: nothing chosen, 1..8: that slot lit */
static IDirect3DStateBlock9 *radial_sb;
static int radial_tex_size;

static void release_radial_resources(void)
{
    if (radial_sb) { IDirect3DStateBlock9_Release(radial_sb); radial_sb = NULL; }
    for (int i = 0; i <= RADIAL_SLOTS; i++)
        if (radial_tex[i]) { IDirect3DTexture9_Release(radial_tex[i]); radial_tex[i] = NULL; }
    radial_tex_size = 0;
}

static void radial_draw_weapon_icon(HDC hdc, int slot, int cx, int cy, int r)
{
    HPEN pen = CreatePen(PS_SOLID, r >= 22 ? 2 : 1, RGB(244, 244, 248));
    HBRUSH white = CreateSolidBrush(RGB(244, 244, 248));
    HBRUSH dark = CreateSolidBrush(RGB(24, 24, 28));
    HGDIOBJ old_pen = SelectObject(hdc, pen);
    HGDIOBJ old_br = SelectObject(hdc, white);
    int s = r;
    switch (slot) {
    case 0: { /* Knife / melee blade */
        POINT blade[4] = {
            { cx - s, cy + s / 2 },
            { cx + s / 4, cy - s / 2 },
            { cx + s, cy - s * 3 / 4 },
            { cx + s / 2, cy - s / 8 },
        };
        Polygon(hdc, blade, 4);
        MoveToEx(hdc, cx - s, cy + s / 2, NULL);
        LineTo(hdc, cx - s / 2, cy + s * 3 / 4);
        break;
    }
    case 1: { /* Crowbar / hooked bar */
        POINT bar[6] = {
            { cx - s, cy + s * 2 / 3 },
            { cx + s / 3, cy - s * 2 / 3 },
            { cx + s, cy - s / 2 },
            { cx + s * 2 / 3, cy - s / 4 },
            { cx + s / 4, cy - s / 3 },
            { cx - s * 3 / 4, cy + s * 3 / 4 },
        };
        Polygon(hdc, bar, 6);
        break;
    }
    case 2: { /* Pistol */
        Rectangle(hdc, cx - s * 2 / 3, cy - s / 3, cx + s, cy);
        POINT grip[4] = {
            { cx - s * 2 / 3, cy },
            { cx - s / 5, cy },
            { cx - s / 3, cy + s * 3 / 4 },
            { cx - s * 3 / 4, cy + s * 3 / 4 },
        };
        Polygon(hdc, grip, 4);
        break;
    }
    case 3: { /* Shotgun */
        Rectangle(hdc, cx - s / 2, cy - s / 4, cx + s, cy - s / 16);
        Rectangle(hdc, cx - s / 2, cy - s / 16, cx + s * 5 / 6, cy + s / 8);
        POINT stock[4] = {
            { cx - s / 2, cy - s / 5 },
            { cx - s, cy + s / 3 },
            { cx - s * 3 / 4, cy + s / 2 },
            { cx - s / 4, cy + s / 8 },
        };
        Polygon(hdc, stock, 4);
        break;
    }
    case 4: { /* Rifle */
        Rectangle(hdc, cx - s / 3, cy - s / 6, cx + s, cy + s / 16);
        Rectangle(hdc, cx - s / 6, cy - s * 2 / 5, cx + s / 3, cy - s / 5);
        POINT stock[4] = {
            { cx - s / 3, cy - s / 8 },
            { cx - s, cy + s / 4 },
            { cx - s * 4 / 5, cy + s / 2 },
            { cx - s / 6, cy + s / 8 },
        };
        Polygon(hdc, stock, 4);
        break;
    }
    case 5: { /* Thompson SMG with drum magazine */
        Rectangle(hdc, cx - s / 2, cy - s / 4, cx + s, cy);
        Ellipse(hdc, cx - s / 6, cy, cx + s / 2, cy + s * 2 / 3);
        POINT stock[4] = {
            { cx - s / 2, cy - s / 5 },
            { cx - s, cy + s / 3 },
            { cx - s * 3 / 4, cy + s / 2 },
            { cx - s / 3, cy + s / 8 },
        };
        Polygon(hdc, stock, 4);
        break;
    }
    case 6: { /* Yithian ray gun */
        Rectangle(hdc, cx - s * 2 / 3, cy - s / 5, cx + s / 2, cy + s / 6);
        Ellipse(hdc, cx + s / 4, cy - s / 2, cx + s, cy + s / 2);
        SelectObject(hdc, dark);
        Ellipse(hdc, cx + s / 2, cy - s / 4, cx + s * 3 / 4, cy + s / 4);
        SelectObject(hdc, white);
        POINT grip[4] = {
            { cx - s / 2, cy + s / 6 },
            { cx - s / 8, cy + s / 6 },
            { cx - s / 4, cy + s * 3 / 4 },
            { cx - s * 2 / 3, cy + s * 3 / 4 },
        };
        Polygon(hdc, grip, 4);
        break;
    }
    default: { /* Lantern / special item */
        Ellipse(hdc, cx - s / 2, cy - s / 2, cx + s / 2, cy + s * 2 / 3);
        Rectangle(hdc, cx - s / 3, cy - s * 3 / 4, cx + s / 3, cy - s / 2);
        SelectObject(hdc, dark);
        Ellipse(hdc, cx - s / 4, cy - s / 6, cx + s / 4, cy + s / 3);
        break;
    }
    }
    SelectObject(hdc, old_br);
    SelectObject(hdc, old_pen);
    DeleteObject(pen);
    DeleteObject(white);
    DeleteObject(dark);
}

/* The ring with its eight weapon slots as a texture. lit is the slot to highlight, or -1. The middle and the gaps
 * are left see-through so the game shows in them. */
static IDirect3DTexture9 *radial_build_texture(IDirect3DDevice9 *dev, int size, int lit)
{
    const COLORREF key = RGB(1, 2, 3);
    IDirect3DTexture9 *tex = NULL;
    HDC hdc = CreateCompatibleDC(NULL);
    if (!hdc)
        return NULL;
    BITMAPINFO bmi;
    memset(&bmi, 0, sizeof(bmi));
    bmi.bmiHeader.biSize = sizeof(bmi.bmiHeader);
    bmi.bmiHeader.biWidth = size;
    bmi.bmiHeader.biHeight = -size;
    bmi.bmiHeader.biPlanes = 1;
    bmi.bmiHeader.biBitCount = 32;
    bmi.bmiHeader.biCompression = BI_RGB;
    void *bits = NULL;
    HBITMAP bmp = CreateDIBSection(hdc, &bmi, DIB_RGB_COLORS, &bits, NULL, 0);
    if (bmp && bits) {
        HGDIOBJ old_bmp = SelectObject(hdc, bmp);
        RECT all = { 0, 0, size, size };
        HBRUSH bg = CreateSolidBrush(key);
        FillRect(hdc, &all, bg);
        DeleteObject(bg);
        const double pi = 3.14159265358979323846;
        double c = size * 0.5, outer = size * 0.5 - 4.0, inner = outer * 0.36;
        SetArcDirection(hdc, AD_CLOCKWISE);
        HPEN none = (HPEN)GetStockObject(NULL_PEN);
        HGDIOBJ old_pen = SelectObject(hdc, none);
        for (int i = 0; i < RADIAL_SLOTS; i++) {
            double a0 = ((double)i - 0.5) * 2.0 * pi / RADIAL_SLOTS, a1 = ((double)i + 0.5) * 2.0 * pi / RADIAL_SLOTS;
            HBRUSH br = CreateSolidBrush(i == lit ? RGB(48, 48, 52) : RGB(14, 14, 16));
            HPEN edge = (i == lit) ? CreatePen(PS_SOLID, size / 96 + 2, RGB(244, 244, 248)) : none;
            HGDIOBJ old_ep = SelectObject(hdc, edge);
            HGDIOBJ old_br = SelectObject(hdc, br);
            Pie(hdc, (int)(c - outer), (int)(c - outer), (int)(c + outer), (int)(c + outer),
                (int)(c + outer * 2.0 * sin(a0)), (int)(c - outer * 2.0 * cos(a0)),
                (int)(c + outer * 2.0 * sin(a1)), (int)(c - outer * 2.0 * cos(a1)));
            SelectObject(hdc, old_br);
            SelectObject(hdc, old_ep);
            if (edge != none) DeleteObject(edge);
            DeleteObject(br);
        }
        /* the gaps between slots, then the see-through middle */
        HPEN gap = CreatePen(PS_SOLID, size / 64 + 2, key);
        SelectObject(hdc, gap);
        for (int i = 0; i < RADIAL_SLOTS; i++) {
            double a = ((double)i + 0.5) * 2.0 * pi / RADIAL_SLOTS;
            MoveToEx(hdc, (int)c, (int)c, NULL);
            LineTo(hdc, (int)(c + outer * sin(a)), (int)(c - outer * cos(a)));
        }
        HBRUSH hole = CreateSolidBrush(key);
        HGDIOBJ old_br2 = SelectObject(hdc, hole);
        Ellipse(hdc, (int)(c - inner), (int)(c - inner), (int)(c + inner), (int)(c + inner));
        SelectObject(hdc, old_br2);
        DeleteObject(hole);
        SelectObject(hdc, old_pen);
        DeleteObject(gap);
        /* crisp white weapon icon + small subtle slot index */
        int font_px = size / 18;
        if (font_px < 11) font_px = 11;
        HFONT font = CreateFontA(-font_px, 0, 0, 0, FW_SEMIBOLD, FALSE, FALSE, FALSE, DEFAULT_CHARSET, OUT_DEFAULT_PRECIS,
                                 CLIP_DEFAULT_PRECIS, ANTIALIASED_QUALITY, DEFAULT_PITCH | FF_SWISS, "Segoe UI");
        HGDIOBJ old_font = font ? SelectObject(hdc, font) : NULL;
        SetBkMode(hdc, TRANSPARENT);
        for (int i = 0; i < RADIAL_SLOTS; i++) {
            double a = (double)i * 2.0 * pi / RADIAL_SLOTS;
            double r_icon = inner + (outer - inner) * 0.62;
            double r_num = inner + (outer - inner) * 0.24;
            int icon_r = size / 19;
            if (icon_r < 12) icon_r = 12;
            radial_draw_weapon_icon(hdc, i, (int)(c + r_icon * sin(a)), (int)(c - r_icon * cos(a)), icon_r);
            char num[2] = { (char)('1' + i), 0 };
            SetTextColor(hdc, i == lit ? RGB(248, 248, 252) : RGB(170, 172, 180));
            RECT box = { (int)(c + r_num * sin(a)) - font_px, (int)(c - r_num * cos(a)) - font_px,
                         (int)(c + r_num * sin(a)) + font_px, (int)(c - r_num * cos(a)) + font_px };
            DrawTextA(hdc, num, 1, &box, DT_CENTER | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
        }
        if (font) { SelectObject(hdc, old_font); DeleteObject(font); }
        GdiFlush();
        if (SUCCEEDED(IDirect3DDevice9_CreateTexture(dev, (UINT)size, (UINT)size, 1, 0, D3DFMT_A8R8G8B8, D3DPOOL_MANAGED, &tex, NULL))) {
            D3DLOCKED_RECT lr;
            if (SUCCEEDED(IDirect3DTexture9_LockRect(tex, 0, &lr, NULL, 0))) {
                const DWORD *src_px = (const DWORD *)bits;
                const DWORD key_bgr = 0x00010203u; /* RGB(1,2,3) as a 0x00RRGGBB DIB pixel */
                for (int y = 0; y < size; y++) {
                    DWORD *dst_px = (DWORD *)((BYTE *)lr.pBits + y * lr.Pitch);
                    for (int x = 0; x < size; x++) {
                        DWORD px = src_px[y * size + x] & 0x00FFFFFFu;
                        if (px == key_bgr) {
                            dst_px[x] = 0u;
                        } else {
                            BYTE a = (px == 0x000E0E10u) ? 0xB8 : (px == 0x00303034u) ? 0xDC : 0xF2;
                            dst_px[x] = ((DWORD)a << 24) | px;
                        }
                    }
                }
                IDirect3DTexture9_UnlockRect(tex, 0);
            } else {
                IDirect3DTexture9_Release(tex);
                tex = NULL;
            }
        }
        SelectObject(hdc, old_bmp);
    }
    if (bmp) DeleteObject(bmp);
    DeleteDC(hdc);
    return tex;
}

static void draw_radial_overlay(IDirect3DDevice9 *dev)
{
    if (!dev || !radial_state.open || ui_backbuffer_w == 0 || ui_backbuffer_h == 0)
        return;
    int size = (int)(ui_backbuffer_h * 0.56);
    if (size < 280) size = 280;
    if (size > 720) size = 720;
    if (size != radial_tex_size)
        release_radial_resources();
    radial_tex_size = size;
    if (!radial_sb && FAILED(IDirect3DDevice9_CreateStateBlock(dev, D3DSBT_ALL, &radial_sb)))
        return;
    int idx = radial_state.selected + 1;
    if (idx < 0 || idx > RADIAL_SLOTS)
        idx = 0;
    if (!radial_tex[idx])
        radial_tex[idx] = radial_build_texture(dev, size, idx - 1);
    if (!radial_tex[idx])
        return;

    IDirect3DSurface9 *bb = NULL, *old_rt = NULL, *old_ds = NULL;
    if (FAILED(IDirect3DDevice9_GetBackBuffer(dev, 0, 0, D3DBACKBUFFER_TYPE_MONO, &bb)) || !bb)
        return;
    D3DVIEWPORT9 vp = { 0, 0, ui_backbuffer_w, ui_backbuffer_h, 0.0f, 1.0f };
    float x0 = ((float)ui_backbuffer_w - (float)size) * 0.5f - 0.5f;
    float y0 = ((float)ui_backbuffer_h - (float)size) * 0.5f - 0.5f;
    float x1 = x0 + (float)size, y1 = y0 + (float)size;
    struct { float x, y, z, rhw, u, v; } quad[4] = {
        { x0, y0, 0.0f, 1.0f, 0.0f, 0.0f },
        { x1, y0, 0.0f, 1.0f, 1.0f, 0.0f },
        { x0, y1, 0.0f, 1.0f, 0.0f, 1.0f },
        { x1, y1, 0.0f, 1.0f, 1.0f, 1.0f },
    };
    IDirect3DStateBlock9_Capture(radial_sb);
    IDirect3DDevice9_GetRenderTarget(dev, 0, &old_rt);
    IDirect3DDevice9_GetDepthStencilSurface(dev, &old_ds);
    IDirect3DDevice9_SetRenderTarget(dev, 0, bb);
    IDirect3DDevice9_SetDepthStencilSurface(dev, NULL);
    IDirect3DDevice9_SetViewport(dev, &vp);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ZENABLE, D3DZB_FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ZWRITEENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ALPHABLENDENABLE, TRUE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_SRCBLEND, D3DBLEND_SRCALPHA);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_DESTBLEND, D3DBLEND_INVSRCALPHA);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ALPHATESTENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_STENCILENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_SCISSORTESTENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_FOGENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_CULLMODE, D3DCULL_NONE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_LIGHTING, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_COLORWRITEENABLE, 0xF);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_SRGBWRITEENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_FILLMODE, D3DFILL_SOLID);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_COLOROP, D3DTOP_SELECTARG1);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_COLORARG1, D3DTA_TEXTURE);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_ALPHAOP, D3DTOP_SELECTARG1);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_ALPHAARG1, D3DTA_TEXTURE);
    IDirect3DDevice9_SetSamplerState(dev, 0, D3DSAMP_MINFILTER, D3DTEXF_LINEAR);
    IDirect3DDevice9_SetSamplerState(dev, 0, D3DSAMP_MAGFILTER, D3DTEXF_LINEAR);
    IDirect3DDevice9_SetVertexShader(dev, NULL);
    IDirect3DDevice9_SetPixelShader(dev, NULL);
    IDirect3DDevice9_SetFVF(dev, D3DFVF_XYZRHW | D3DFVF_TEX1);
    IDirect3DDevice9_SetTexture(dev, 0, (IDirect3DBaseTexture9 *)radial_tex[idx]);
    if (SUCCEEDED(IDirect3DDevice9_BeginScene(dev))) {
        IDirect3DDevice9_DrawPrimitiveUP(dev, D3DPT_TRIANGLESTRIP, 2, quad, sizeof(quad[0]));
        IDirect3DDevice9_EndScene(dev);
    }
    IDirect3DDevice9_SetRenderTarget(dev, 0, old_rt);
    IDirect3DDevice9_SetDepthStencilSurface(dev, old_ds);
    IDirect3DStateBlock9_Apply(radial_sb);
    if (old_rt) IDirect3DSurface9_Release(old_rt);
    if (old_ds) IDirect3DSurface9_Release(old_ds);
    IDirect3DSurface9_Release(bb);
}

static void STDMETHODCALLTYPE Hook_SetGammaRamp(
    IDirect3DDevice9 *dev, UINT chain, DWORD flags, const D3DGAMMARAMP *r)
{
    if (!real_set_gamma_ramp)
        return;
    if (chain == 0 && r) {
        D3DGAMMARAMP remapped = *r;
        if (cfg.xbox_brightness)
            gamma_remap_xbox_brightness(&remapped);
        gamma_cur_ramp = remapped;
        LONG identity = 1;
        for (int i = 0; i < 256; i++) {
            int expected = i;
            if (abs((int)(remapped.red[i] >> 8) - expected) > 1 ||
                abs((int)(remapped.green[i] >> 8) - expected) > 1 ||
                abs((int)(remapped.blue[i] >> 8) - expected) > 1) {
                identity = 0;
                break;
            }
        }
        InterlockedExchange(&gamma_is_identity, identity);
        InterlockedExchange(&gamma_lut_dirty, 1);
        real_set_gamma_ramp(dev, chain, flags, &remapped);
        return;
    }
    real_set_gamma_ramp(dev, chain, flags, r);
}

static WNDPROC real_wndproc;
static RECT placed_window_rect;
static DWORD placed_window_style;
static BOOL window_being_dragged;

static LRESULT CALLBACK Hook_WndProc(HWND w, UINT msg, WPARAM wp, LPARAM lp)
{
    if (msg == WM_ENTERSIZEMOVE) {
        window_being_dragged = (cfg.mode == 2);
    } else if (msg == WM_EXITSIZEMOVE && window_being_dragged) {
        window_being_dragged = FALSE;
        if (!IsIconic(w))
            GetWindowRect(w, &placed_window_rect);
    }
    if ((msg == WM_ACTIVATEAPP && !wp) || msg == WM_DESTROY) {
        if (cfg.pad && cfg.pad_rumble)
            rumble_frame(FALSE);
    }
    if (msg == WM_ACTIVATEAPP && !wp && mpg.on)
        wp = 1;
    if (msg == WM_WINDOWPOSCHANGING && placed_window_rect.right > placed_window_rect.left) {
        WINDOWPOS *pos = (WINDOWPOS *)lp;
        if (!IsIconic(w) && pos->x > -30000 &&
            (pos->flags & (SWP_NOMOVE | SWP_NOSIZE)) != (SWP_NOMOVE | SWP_NOSIZE)) {
            pos->cx = placed_window_rect.right - placed_window_rect.left;
            pos->cy = placed_window_rect.bottom - placed_window_rect.top;
            if (window_being_dragged) {
                pos->flags &= ~SWP_NOSIZE;
            } else {
                pos->x = placed_window_rect.left;
                pos->y = placed_window_rect.top;
                pos->flags &= ~(SWP_NOMOVE | SWP_NOSIZE);
            }
        }
    } else if (msg == WM_STYLECHANGING && wp == (WPARAM)GWL_STYLE && placed_window_style) {
        STYLESTRUCT *ss = (STYLESTRUCT *)lp;
        ss->styleNew = placed_window_style | (ss->styleNew & (WS_MINIMIZE | WS_VISIBLE | WS_DISABLED));
    }
    if (mp_overlay_handle_key(msg, wp, lp))
        return 0;
    return CallWindowProcA(real_wndproc, w, msg, wp, lp);
}

static void place_window(HWND hwnd, UINT bw, UINT bh)
{
    if (!hwnd || !IsWindow(hwnd))
        return;
    HMONITOR mon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTOPRIMARY);
    MONITORINFO mi;
    mi.cbSize = sizeof(mi);
    if (!GetMonitorInfoA(mon, &mi))
        return;
    RECT r;
    DWORD style;
    if (cfg.mode != 2) {
        style = WS_POPUP | WS_VISIBLE;
        r = mi.rcMonitor;
    } else {
        static int prev_w, prev_h;
        style = WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX | WS_VISIBLE;
        r.left = 0;
        r.top = 0;
        r.right = (LONG)(bw > 0 ? bw : 1280);
        r.bottom = (LONG)(bh > 0 ? bh : 720);
        AdjustWindowRect(&r, style, FALSE);
        int rw = r.right - r.left;
        int rh = r.bottom - r.top;
        int dx = mi.rcWork.left + ((mi.rcWork.right - mi.rcWork.left) - rw) / 2;
        int dy = mi.rcWork.top + ((mi.rcWork.bottom - mi.rcWork.top) - rh) / 2;
        if (dx < mi.rcWork.left) dx = mi.rcWork.left;
        if (dy < mi.rcWork.top) dy = mi.rcWork.top;
        if (prev_w == rw && prev_h == rh && placed_window_rect.right > placed_window_rect.left) {
            dx = placed_window_rect.left;
            dy = placed_window_rect.top;
        }
        prev_w = rw;
        prev_h = rh;
        OffsetRect(&r, dx - r.left, dy - r.top);
    }
    placed_window_rect = r;
    placed_window_style = style;
    if (!real_wndproc)
        real_wndproc = (WNDPROC)SetWindowLongPtrA(hwnd, GWLP_WNDPROC, (LONG_PTR)Hook_WndProc);
    SetWindowLongA(hwnd, GWL_STYLE, (LONG)style);
    SetWindowLongA(hwnd, GWL_EXSTYLE,
                   GetWindowLongA(hwnd, GWL_EXSTYLE) & ~(WS_EX_TOPMOST | WS_EX_WINDOWEDGE | WS_EX_CLIENTEDGE));
    SetWindowPos(hwnd, HWND_NOTOPMOST, r.left, r.top, r.right - r.left, r.bottom - r.top,
                 SWP_FRAMECHANGED | SWP_SHOWWINDOW);
}

static void target_resolution(HWND hwnd, UINT *out_w, UINT *out_h)
{
    UINT w = 0, h = 0;
    if (cfg.res_width > 0 && cfg.res_height > 0) {
        w = (UINT)cfg.res_width;
        h = (UINT)cfg.res_height;
    } else if (cfg.resolution == 1280) { w = 1280; h = 720; }
    else if (cfg.resolution == 1920) { w = 1920; h = 1080; }
    else if (cfg.resolution == 2560) { w = 2560; h = 1440; }
    else if (cfg.resolution == 3840) { w = 3840; h = 2160; }
    else {
        HMONITOR mon = MonitorFromWindow(hwnd ? hwnd : GetDesktopWindow(), MONITOR_DEFAULTTOPRIMARY);
        MONITORINFO mi;
        mi.cbSize = sizeof(mi);
        if (GetMonitorInfoA(mon, &mi)) {
            w = (UINT)(mi.rcMonitor.right - mi.rcMonitor.left);
            h = (UINT)(mi.rcMonitor.bottom - mi.rcMonitor.top);
        } else {
            w = (UINT)GetSystemMetrics(SM_CXSCREEN);
            h = (UINT)GetSystemMetrics(SM_CYSCREEN);
        }
    }
    if (out_w) *out_w = w;
    if (out_h) *out_h = h;
}

static HWND game_hwnd;
static D3DPRESENT_PARAMETERS last_pp;
static BOOL have_last_pp;

static BOOL same_present_params(const D3DPRESENT_PARAMETERS *a, const D3DPRESENT_PARAMETERS *b)
{
    if (!a || !b)
        return FALSE;
    return a->BackBufferWidth == b->BackBufferWidth &&
           a->BackBufferHeight == b->BackBufferHeight &&
           a->BackBufferFormat == b->BackBufferFormat &&
           a->BackBufferCount == b->BackBufferCount &&
           a->MultiSampleType == b->MultiSampleType &&
           a->MultiSampleQuality == b->MultiSampleQuality &&
           a->SwapEffect == b->SwapEffect &&
           a->Windowed == b->Windowed &&
           a->EnableAutoDepthStencil == b->EnableAutoDepthStencil &&
           a->AutoDepthStencilFormat == b->AutoDepthStencilFormat &&
           a->PresentationInterval == b->PresentationInterval;
}

static BOOL refresh_changed;
static char refresh_device_name[32];

static void restore_display_refresh(void)
{
    if (refresh_changed) {
        ChangeDisplaySettingsExA(refresh_device_name[0] ? refresh_device_name : NULL, NULL, NULL, 0, NULL);
        refresh_changed = FALSE;
    }
}

static void set_display_refresh(HWND hwnd)
{
    if (cfg.refresh_rate <= 0 || refresh_changed)
        return;
    MONITORINFOEXA mi;
    memset(&mi, 0, sizeof(mi));
    mi.cbSize = sizeof(mi);
    HMONITOR mon = MonitorFromWindow(hwnd ? hwnd : GetDesktopWindow(), MONITOR_DEFAULTTOPRIMARY);
    if (!GetMonitorInfoA(mon, (MONITORINFO *)&mi))
        return;
    DEVMODEA cur;
    memset(&cur, 0, sizeof(cur));
    cur.dmSize = sizeof(cur);
    if (!EnumDisplaySettingsA(mi.szDevice, ENUM_CURRENT_SETTINGS, &cur))
        return;
    if ((int)cur.dmDisplayFrequency == cfg.refresh_rate)
        return;
    DEVMODEA req = cur;
    req.dmDisplayFrequency = (DWORD)cfg.refresh_rate;
    req.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_BITSPERPEL | DM_DISPLAYFREQUENCY;
    if (ChangeDisplaySettingsExA(mi.szDevice, &req, NULL, CDS_FULLSCREEN, NULL) == DISP_CHANGE_SUCCESSFUL) {
        lstrcpynA(refresh_device_name, mi.szDevice, sizeof(refresh_device_name));
        refresh_changed = TRUE;
        atexit(restore_display_refresh);
        logm("d3d9: set_display_refresh -> %d Hz on %s", cfg.refresh_rate, mi.szDevice);
    } else {
        logm("d3d9: set_display_refresh(%d Hz) unsupported on %s", cfg.refresh_rate, mi.szDevice);
    }
}

static void apply_present_params(D3DPRESENT_PARAMETERS *pp, HWND hwnd)
{
    if (!pp)
        return;
    if (hwnd)
        game_hwnd = hwnd;
    else if (pp->hDeviceWindow)
        game_hwnd = pp->hDeviceWindow;
    set_display_refresh(game_hwnd);
    /* CoCMainWin32.exe resets without releasing D3DPOOL_DEFAULT resources, so
     * exclusive fullscreen crashes on Alt+Tab. Always run windowed D3D9. */
    pp->Windowed = TRUE;
    pp->FullScreen_RefreshRateInHz = 0;
    pp->MultiSampleType = D3DMULTISAMPLE_NONE;
    pp->MultiSampleQuality = 0;
    pp->PresentationInterval = cfg.vsync ? D3DPRESENT_INTERVAL_ONE : D3DPRESENT_INTERVAL_IMMEDIATE;
    UINT w = 0, h = 0;
    target_resolution(game_hwnd, &w, &h);
    if (w > 0 && h > 0) {
        pp->BackBufferWidth = w;
        pp->BackBufferHeight = h;
    }
    if (pp->BackBufferWidth > 0 && pp->BackBufferHeight > 0)
        ui_update_metrics(pp->BackBufferWidth, pp->BackBufferHeight);
    if (game_hwnd)
        place_window(game_hwnd, pp->BackBufferWidth, pp->BackBufferHeight);
    logm("d3d9: apply_present_params -> %ux%u windowed=%d interval=0x%X mode=%d pack=%.1f",
         pp->BackBufferWidth, pp->BackBufferHeight, pp->Windowed, pp->PresentationInterval, cfg.mode, ui_rect_pack_scale);
}

typedef HRESULT (STDMETHODCALLTYPE *Present_t)(
    IDirect3DDevice9 *, const RECT *, const RECT *, HWND, const RGNDATA *);
static Present_t real_device_present;
static LARGE_INTEGER qpc_freq;
static LARGE_INTEGER qpc_next_frame;
static BOOL borderless_verified;

static void pace_frame(void)
{
    if (cfg.fps <= 0 || cfg.fps >= 240)
        return;
    if (qpc_freq.QuadPart == 0)
        QueryPerformanceFrequency(&qpc_freq);
    if (qpc_freq.QuadPart == 0)
        return;
    LONGLONG period = qpc_freq.QuadPart / cfg.fps;
    LARGE_INTEGER now;
    QueryPerformanceCounter(&now);
    if (qpc_next_frame.QuadPart == 0 || now.QuadPart > qpc_next_frame.QuadPart + period * 2) {
        qpc_next_frame.QuadPart = now.QuadPart + period;
        return;
    }
    while (now.QuadPart < qpc_next_frame.QuadPart) {
        LONGLONG left_ms = ((qpc_next_frame.QuadPart - now.QuadPart) * 1000) / qpc_freq.QuadPart;
        if (left_ms > 2)
            Sleep(1);
        QueryPerformanceCounter(&now);
    }
    qpc_next_frame.QuadPart += period;
}

static HRESULT STDMETHODCALLTYPE Hook_DevicePresent(
    IDirect3DDevice9 *dev, const RECT *src, const RECT *dst, HWND override_wnd, const RGNDATA *dirty)
{
    if (!borderless_verified && game_hwnd) {
        borderless_verified = TRUE;
        place_window(game_hwnd, ui_backbuffer_w, ui_backbuffer_h);
    }
    HWND fg = GetForegroundWindow();
    DWORD fg_pid = 0;
    if (fg)
        GetWindowThreadProcessId(fg, &fg_pid);
    BOOL focused = (fg_pid == GetCurrentProcessId());
    if (focused)
        debug_reload_tick();
    if (cfg.pad && cfg.pad_rumble)
        rumble_frame(focused);
    corona_frame++;
    if (!cfg.post_effects_off)
        apply_windowed_gamma(dev);
    draw_mp_notice_overlay(dev);
    draw_mp_overlay_panels(dev);
    draw_radial_overlay(dev);
    pace_frame();
    HRESULT hr = real_device_present ? real_device_present(dev, src, dst, override_wnd, dirty) : D3DERR_INVALIDCALL;
    mp_frame();
    return hr;
}

static HRESULT STDMETHODCALLTYPE Hook_DeviceReset(IDirect3DDevice9 *dev, D3DPRESENT_PARAMETERS *pp)
{
    apply_present_params(pp, pp && pp->hDeviceWindow ? pp->hDeviceWindow : game_hwnd);
    borderless_verified = FALSE;
    if (dev && pp && have_last_pp && same_present_params(&last_pp, pp) &&
        IDirect3DDevice9_TestCooperativeLevel(dev) == D3D_OK) {
        logm("d3d9: skipped no-op Reset (%ux%u)", pp->BackBufferWidth, pp->BackBufferHeight);
        return D3D_OK;
    }
    if (corona_sprite) {
        IDirect3DTexture9_Release(corona_sprite);
        corona_sprite = NULL;
    }
    corona_draw_error = D3D_OK;
    release_gamma_resources();
    release_mp_notice_resources();
    release_radial_resources();
    HRESULT hr = real_device_reset ? real_device_reset(dev, pp) : D3DERR_INVALIDCALL;
    if (SUCCEEDED(hr) && pp) {
        last_pp = *pp;
        have_last_pp = TRUE;
    }
    return hr;
}

typedef HRESULT (STDMETHODCALLTYPE *SetTexture_t)(IDirect3DDevice9 *, DWORD, IDirect3DBaseTexture9 *);
typedef HRESULT (STDMETHODCALLTYPE *SetFVF_t)(IDirect3DDevice9 *, DWORD);
typedef HRESULT (STDMETHODCALLTYPE *SetStreamSource_t)(IDirect3DDevice9 *, UINT, IDirect3DVertexBuffer9 *, UINT, UINT);
typedef HRESULT (STDMETHODCALLTYPE *SetVertexShader_t)(IDirect3DDevice9 *, IDirect3DVertexShader9 *);
typedef HRESULT (STDMETHODCALLTYPE *DrawPrimitiveUP_t)(IDirect3DDevice9 *, D3DPRIMITIVETYPE, UINT, const void *, UINT);

static SetTexture_t real_set_texture;
static SetFVF_t real_set_fvf;
static SetStreamSource_t real_set_stream_source;
static SetVertexShader_t real_set_vertex_shader;
static DrawPrimitiveUP_t real_draw_primitive_up;

static void calc_43_band(UINT w, UINT h, float *out_x, float *out_w)
{
    float band_w = (float)h * (4.0f / 3.0f);
    if (w == 0 || h == 0 || (float)w <= band_w + 1.0f) {
        if (out_x) *out_x = 0.0f;
        if (out_w) *out_w = (float)w;
        return;
    }
    if (out_x) *out_x = ((float)w - band_w) * 0.5f;
    if (out_w) *out_w = band_w;
}

static float effective_cursor_scale(double configured, UINT h)
{
    if (configured > 0.05) {
        double s = configured;
        if (s < 0.25) s = 0.25;
        if (s > 4.0) s = 4.0;
        return (float)s;
    }
    if (h <= 480)
        return 1.0f;
    float s = (float)h / 480.0f;
    if (s > 3.0f) s = 3.0f;
    return s;
}

static HRESULT STDMETHODCALLTYPE Hook_SetTexture(IDirect3DDevice9 *dev, DWORD stage, IDirect3DBaseTexture9 *tex)
{
    if (stage == 0)
        ui_texture0 = tex;
    return real_set_texture ? real_set_texture(dev, stage, tex) : D3DERR_INVALIDCALL;
}

static HRESULT STDMETHODCALLTYPE Hook_SetFVF(IDirect3DDevice9 *dev, DWORD fvf)
{
    ui_fvf = fvf;
    return real_set_fvf ? real_set_fvf(dev, fvf) : D3DERR_INVALIDCALL;
}

static HRESULT STDMETHODCALLTYPE Hook_SetStreamSource(
    IDirect3DDevice9 *dev, UINT stream, IDirect3DVertexBuffer9 *vb, UINT offset, UINT stride)
{
    if (stream == 0) {
        ui_stream0 = vb;
        ui_stream0_offset = offset;
        ui_stream0_stride = stride;
    }
    return real_set_stream_source ? real_set_stream_source(dev, stream, vb, offset, stride) : D3DERR_INVALIDCALL;
}

static HRESULT STDMETHODCALLTYPE Hook_SetVertexShader(IDirect3DDevice9 *dev, IDirect3DVertexShader9 *vs)
{
    ui_vertex_shader = vs;
    return real_set_vertex_shader ? real_set_vertex_shader(dev, vs) : D3DERR_INVALIDCALL;
}

typedef HRESULT (STDMETHODCALLTYPE *DrawPrimitive_t)(IDirect3DDevice9 *, D3DPRIMITIVETYPE, UINT, UINT);
static DrawPrimitive_t real_draw_primitive;

enum { RHW_NONE = 0, RHW_CURSOR = 1, RHW_VIDEO = 2 };

static BOOL caller_in_main_exe(void *ret_addr)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    if (!base || !ret_addr)
        return FALSE;
    IMAGE_DOS_HEADER *dos = (IMAGE_DOS_HEADER *)base;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE)
        return FALSE;
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE)
        return FALSE;
    uintptr_t p = (uintptr_t)ret_addr;
    uintptr_t lo = (uintptr_t)base;
    return p >= lo && p < lo + nt->OptionalHeader.SizeOfImage;
}

static UINT prim_vertex_count(D3DPRIMITIVETYPE type, UINT prims)
{
    if (prims == 0)
        return 0;
    if (type == D3DPT_TRIANGLELIST)
        return prims * 3;
    if (type == D3DPT_TRIANGLESTRIP || type == D3DPT_TRIANGLEFAN)
        return prims + 2;
    return 0;
}

static BOOL is_main_backbuffer_rt(IDirect3DDevice9 *dev)
{
    IDirect3DSurface9 *rt = NULL;
    D3DSURFACE_DESC desc;
    BOOL match = FALSE;
    if (dev && SUCCEEDED(IDirect3DDevice9_GetRenderTarget(dev, 0, &rt)) && rt) {
        if (SUCCEEDED(IDirect3DSurface9_GetDesc(rt, &desc)))
            match = (desc.Width == ui_backbuffer_w && desc.Height == ui_backbuffer_h);
        IDirect3DSurface9_Release(rt);
    }
    return match;
}

static BOOL is_video_surface_texture(IDirect3DDevice9 *dev, IDirect3DBaseTexture9 *base_tex)
{
    D3DSURFACE_DESC td;
    DWORD alpha_blend = 0;
    if (!dev || !base_tex || IDirect3DBaseTexture9_GetType(base_tex) != D3DRTYPE_TEXTURE)
        return FALSE;
    if (SUCCEEDED(IDirect3DDevice9_GetRenderState(dev, D3DRS_ALPHABLENDENABLE, &alpha_blend)) && alpha_blend != 0)
        return FALSE;
    if (FAILED(IDirect3DTexture9_GetLevelDesc((IDirect3DTexture9 *)base_tex, 0, &td)))
        return FALSE;
    if ((td.Usage & D3DUSAGE_RENDERTARGET) || td.Width < 256 || td.Height < 192)
        return FALSE;
    return (td.Usage & D3DUSAGE_DYNAMIC) != 0 || (td.Width * 3 == td.Height * 4);
}

static void clear_pillarbox_bars(IDirect3DDevice9 *dev)
{
    D3DRECT bars[2];
    LONG left = (LONG)ui_offset;
    LONG right = (LONG)(ui_width - ui_offset);
    if (left <= 0 || right >= (LONG)ui_backbuffer_w)
        return;
    bars[0].x1 = 0; bars[0].y1 = 0; bars[0].x2 = left; bars[0].y2 = (LONG)ui_backbuffer_h;
    bars[1].x1 = right; bars[1].y1 = 0; bars[1].x2 = (LONG)ui_backbuffer_w; bars[1].y2 = (LONG)ui_backbuffer_h;
    IDirect3DDevice9_Clear(dev, 2, bars, D3DCLEAR_TARGET, D3DCOLOR_XRGB(0, 0, 0), 1.0f, 0);
}

static int remap_rhw_vertices(IDirect3DDevice9 *dev, BYTE *verts, UINT stride, UINT vcount)
{
    if (!verts || vcount == 0 || vcount > 8 || stride < 16 || stride > 64 ||
        ui_backbuffer_w == 0 || ui_backbuffer_h == 0)
        return RHW_NONE;

    float min_x = 1.0e9f, max_x = -1.0e9f, min_y = 1.0e9f, max_y = -1.0e9f;
    for (UINT i = 0; i < vcount; i++) {
        float *p = (float *)(verts + i * stride);
        if (p[0] < min_x) min_x = p[0];
        if (p[0] > max_x) max_x = p[0];
        if (p[1] < min_y) min_y = p[1];
        if (p[1] > max_y) max_y = p[1];
    }

    if (max_x - min_x > ui_width * 0.5f) {
        if (!cfg.pillarbox_videos || ui_offset <= 0.0f || !is_video_surface_texture(dev, ui_texture0))
            return RHW_NONE;
        for (UINT i = 0; i < vcount; i++) {
            float *p = (float *)(verts + i * stride);
            p[0] = ui_map_x(p[0]);
        }
        return RHW_VIDEO;
    }

    float bw = max_x - min_x, bh = max_y - min_y;
    BOOL is_cursor = FALSE;
    if (bw >= 8.0f && bw <= 96.0f && bh >= 8.0f && bh <= 96.0f &&
        bw / bh >= 0.5f && bw / bh <= 2.0f &&
        ui_texture0 && IDirect3DBaseTexture9_GetType(ui_texture0) == D3DRTYPE_TEXTURE) {
        DWORD alpha_blend = 0;
        D3DSURFACE_DESC td;
        if (SUCCEEDED(IDirect3DDevice9_GetRenderState(dev, D3DRS_ALPHABLENDENABLE, &alpha_blend)) &&
            alpha_blend != 0 &&
            SUCCEEDED(IDirect3DTexture9_GetLevelDesc((IDirect3DTexture9 *)ui_texture0, 0, &td)) &&
            !(td.Usage & D3DUSAGE_RENDERTARGET) &&
            td.Width >= 8 && td.Width <= 128 && td.Height >= 8 && td.Height <= 128) {
            is_cursor = TRUE;
        }
    }
    if (!is_cursor)
        return RHW_NONE;

    float cscale = effective_cursor_scale(cfg.cursor_scale, ui_backbuffer_h);
    if (cscale > 8.0f) cscale = 8.0f;
    if (ui_scale >= 0.9999f && cscale <= 1.001f)
        return RHW_NONE;
    float dx = ui_map_x(min_x) - min_x;
    for (UINT i = 0; i < vcount; i++) {
        float *p = (float *)(verts + i * stride);
        p[0] = min_x + (p[0] - min_x) * cscale + dx;
        p[1] = min_y + (p[1] - min_y) * cscale;
    }
    return RHW_CURSOR;
}

static HRESULT STDMETHODCALLTYPE Hook_DrawPrimitive(
    IDirect3DDevice9 *dev, D3DPRIMITIVETYPE type, UINT start, UINT prim_count)
{
    UINT vcount = prim_vertex_count(type, prim_count);
    UINT bytes = 0;
    void *locked = NULL;
    BYTE saved[8 * 64];
    int kind = RHW_NONE;
    if (caller_in_main_exe(_ReturnAddress()) && !ui_vertex_shader && ui_stream0 &&
        ui_stream0_stride >= 16 && ui_stream0_stride <= 64 &&
        (ui_fvf & D3DFVF_POSITION_MASK) == D3DFVF_XYZRHW && vcount > 0 && vcount <= 8 &&
        is_main_backbuffer_rt(dev)) {
        bytes = vcount * ui_stream0_stride;
        if (SUCCEEDED(IDirect3DVertexBuffer9_Lock(
                ui_stream0, ui_stream0_offset + start * ui_stream0_stride, bytes, &locked, 0))) {
            memcpy(saved, locked, bytes);
            kind = remap_rhw_vertices(dev, (BYTE *)locked, ui_stream0_stride, vcount);
            IDirect3DVertexBuffer9_Unlock(ui_stream0);
        }
    }
    if (kind == RHW_VIDEO)
        clear_pillarbox_bars(dev);
    HRESULT hr = real_draw_primitive ? real_draw_primitive(dev, type, start, prim_count) : D3DERR_INVALIDCALL;
    if (kind != RHW_NONE && SUCCEEDED(IDirect3DVertexBuffer9_Lock(
            ui_stream0, ui_stream0_offset + start * ui_stream0_stride, bytes, &locked, 0))) {
        memcpy(locked, saved, bytes);
        IDirect3DVertexBuffer9_Unlock(ui_stream0);
    }
    return hr;
}

static HRESULT STDMETHODCALLTYPE Hook_DrawPrimitiveUP(
    IDirect3DDevice9 *dev, D3DPRIMITIVETYPE type, UINT prim_count, const void *data, UINT stride)
{
    UINT vcount = prim_vertex_count(type, prim_count);
    BYTE copy[8 * 64];
    HRESULT hr;
    if (caller_in_main_exe(_ReturnAddress()) && !ui_vertex_shader && data &&
        stride >= 16 && stride <= 64 &&
        (ui_fvf & D3DFVF_POSITION_MASK) == D3DFVF_XYZRHW && vcount > 0 && vcount <= 8 &&
        is_main_backbuffer_rt(dev)) {
        memcpy(copy, data, vcount * stride);
        int kind = remap_rhw_vertices(dev, copy, stride, vcount);
        if (kind != RHW_NONE) {
            if (kind == RHW_VIDEO)
                clear_pillarbox_bars(dev);
            hr = real_draw_primitive_up ? real_draw_primitive_up(dev, type, prim_count, copy, stride) : D3DERR_INVALIDCALL;
            ui_stream0 = NULL;
            return hr;
        }
    }
    hr = real_draw_primitive_up ? real_draw_primitive_up(dev, type, prim_count, data, stride) : D3DERR_INVALIDCALL;
    ui_stream0 = NULL;
    return hr;
}

static void display_install_device(IDirect3DDevice9 *dev)
{
    if (!dev)
        return;
    D3DCAPS9 caps;
    if (SUCCEEDED(IDirect3DDevice9_GetDeviceCaps(dev, &caps)) && caps.MaxAnisotropy > 0)
        max_device_aniso = caps.MaxAnisotropy;
    if (!real_device_reset)
        real_device_reset = (Reset_t)patch_vtable(dev, 16, Hook_DeviceReset);
    if (!real_device_present)
        real_device_present = (Present_t)patch_vtable(dev, 17, Hook_DevicePresent);
    if (!real_set_gamma_ramp)
        real_set_gamma_ramp = (SetGammaRamp_t)patch_vtable(dev, 21, Hook_SetGammaRamp);
    if (!real_set_texture)
        real_set_texture = (SetTexture_t)patch_vtable(dev, 65, Hook_SetTexture);
    if (cfg.anisotropy > 1 && !real_set_sampler_state)
        real_set_sampler_state = (SetSamplerState_t)patch_vtable(dev, 69, Hook_SetSamplerState);
    if (!real_draw_primitive)
        real_draw_primitive = (DrawPrimitive_t)patch_vtable(dev, 81, Hook_DrawPrimitive);
    if (!real_draw_primitive_up)
        real_draw_primitive_up = (DrawPrimitiveUP_t)patch_vtable(dev, 83, Hook_DrawPrimitiveUP);
    if (!real_set_fvf)
        real_set_fvf = (SetFVF_t)patch_vtable(dev, 89, Hook_SetFVF);
    if (!real_set_vertex_shader)
        real_set_vertex_shader = (SetVertexShader_t)patch_vtable(dev, 92, Hook_SetVertexShader);
    if (!real_set_vs_const_f)
        real_set_vs_const_f = (SetVertexShaderConstantF_t)patch_vtable(dev, 94, Hook_SetVertexShaderConstantF);
    if (!real_set_stream_source)
        real_set_stream_source = (SetStreamSource_t)patch_vtable(dev, 100, Hook_SetStreamSource);
    if (cfg.xbox_lighting || cfg.character_lighting > 0)
        lighting_install(dev);
}
