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

static void STDMETHODCALLTYPE Hook_SetGammaRamp(
    IDirect3DDevice9 *dev, UINT chain, DWORD flags, const D3DGAMMARAMP *r)
{
    if (!real_set_gamma_ramp)
        return;
    if (chain == 0 && r && cfg.xbox_brightness) {
        D3DGAMMARAMP remapped = *r;
        gamma_remap_xbox_brightness(&remapped);
        real_set_gamma_ramp(dev, chain, flags, &remapped);
        return;
    }
    real_set_gamma_ramp(dev, chain, flags, r);
}

static void apply_borderless_window(HWND hwnd)
{
    if (!hwnd || (cfg.mode != 0 && cfg.mode != 1))
        return;
    HMONITOR mon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTOPRIMARY);
    MONITORINFO mi;
    mi.cbSize = sizeof(mi);
    if (!GetMonitorInfoA(mon, &mi))
        return;
    LONG_PTR style = GetWindowLongPtrA(hwnd, GWL_STYLE);
    style &= ~(WS_CAPTION | WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_SYSMENU);
    style |= WS_POPUP;
    SetWindowLongPtrA(hwnd, GWL_STYLE, style);
    SetWindowPos(hwnd, HWND_TOP,
                 mi.rcMonitor.left, mi.rcMonitor.top,
                 mi.rcMonitor.right - mi.rcMonitor.left,
                 mi.rcMonitor.bottom - mi.rcMonitor.top,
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

static void apply_present_params(D3DPRESENT_PARAMETERS *pp, HWND hwnd)
{
    if (!pp)
        return;
    if (hwnd)
        game_hwnd = hwnd;
    else if (pp->hDeviceWindow)
        game_hwnd = pp->hDeviceWindow;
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
    if (pp->BackBufferWidth > 0) ui_backbuffer_w = pp->BackBufferWidth;
    if (pp->BackBufferHeight > 0) ui_backbuffer_h = pp->BackBufferHeight;
    if ((cfg.mode == 0 || cfg.mode == 1) && game_hwnd)
        apply_borderless_window(game_hwnd);
    logm("d3d9: apply_present_params -> %ux%u windowed=%d interval=0x%X mode=%d",
         pp->BackBufferWidth, pp->BackBufferHeight, pp->Windowed, pp->PresentationInterval, cfg.mode);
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
    if (!borderless_verified && game_hwnd && (cfg.mode == 0 || cfg.mode == 1)) {
        borderless_verified = TRUE;
        apply_borderless_window(game_hwnd);
    }
    HWND fg = GetForegroundWindow();
    DWORD fg_pid = 0;
    if (fg)
        GetWindowThreadProcessId(fg, &fg_pid);
    BOOL focused = (fg_pid == GetCurrentProcessId());
    if (cfg.pad && cfg.pad_rumble)
        rumble_frame(focused);
    pace_frame();
    return real_device_present ? real_device_present(dev, src, dst, override_wnd, dirty) : D3DERR_INVALIDCALL;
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

static BOOL is_pillarbox_video_draw(IDirect3DDevice9 *dev, IDirect3DBaseTexture9 *base_tex)
{
    if (!dev || !base_tex)
        return FALSE;
    DWORD alpha_blend = 0, z_enable = 0;
    if (SUCCEEDED(IDirect3DDevice9_GetRenderState(dev, D3DRS_ALPHABLENDENABLE, &alpha_blend)) && alpha_blend != 0)
        return FALSE;
    if (SUCCEEDED(IDirect3DDevice9_GetRenderState(dev, D3DRS_ZENABLE, &z_enable)) && z_enable != D3DZB_FALSE)
        return FALSE;
    if (IDirect3DBaseTexture9_GetType(base_tex) != D3DRTYPE_TEXTURE)
        return FALSE;
    D3DSURFACE_DESC td;
    if (FAILED(IDirect3DTexture9_GetLevelDesc((IDirect3DTexture9 *)base_tex, 0, &td)))
        return FALSE;
    if (td.Width < 256 || td.Height < 192)
        return FALSE;
    float tex_aspect = (float)td.Width / (float)td.Height;
    return tex_aspect >= 1.25f && tex_aspect <= 1.42f;
}

static HRESULT STDMETHODCALLTYPE Hook_DrawPrimitiveUP(
    IDirect3DDevice9 *dev, D3DPRIMITIVETYPE type, UINT prim_count, const void *data, UINT stride)
{
    if (real_draw_primitive_up && data && ui_texture0 && !ui_vertex_shader &&
        (ui_fvf & D3DFVF_POSITION_MASK) == D3DFVF_XYZRHW &&
        prim_count == 2 && (type == D3DPT_TRIANGLESTRIP || type == D3DPT_TRIANGLELIST) &&
        stride >= 16 && stride <= 64 && ui_backbuffer_w > 0 && ui_backbuffer_h > 0 &&
        is_main_backbuffer_rt(dev)) {
        UINT vcount = (type == D3DPT_TRIANGLESTRIP) ? 4 : 6;
        const BYTE *src = (const BYTE *)data;
        float min_x = *(const float *)(src), max_x = min_x;
        float min_y = *(const float *)(src + 4), max_y = min_y;
        for (UINT i = 1; i < vcount; i++) {
            float x = *(const float *)(src + i * stride);
            float y = *(const float *)(src + i * stride + 4);
            if (x < min_x) min_x = x;
            if (x > max_x) max_x = x;
            if (y < min_y) min_y = y;
            if (y > max_y) max_y = y;
        }

        /* 1. Pillarbox opaque full-screen 4:3 video quads into centered 4:3 band on widescreen displays. */
        if (cfg.pillarbox_videos && ui_backbuffer_w * 3 > ui_backbuffer_h * 4 &&
            min_x <= 2.0f && max_x >= (float)ui_backbuffer_w - 2.0f &&
            min_y <= 2.0f && max_y >= (float)ui_backbuffer_h - 2.0f &&
            is_pillarbox_video_draw(dev, ui_texture0)) {
            float band_x = 0.0f, band_w = (float)ui_backbuffer_w;
            calc_43_band(ui_backbuffer_w, ui_backbuffer_h, &band_x, &band_w);
            if (band_x >= 1.0f) {
                BYTE copy[6 * 64];
                memcpy(copy, src, vcount * stride);
                float span_x = max_x - min_x;
                if (span_x > 1.0f) {
                    for (UINT i = 0; i < vcount; i++) {
                        float *px = (float *)(copy + i * stride);
                        *px = band_x + ((*px - min_x) / span_x) * band_w;
                    }
                    D3DRECT bars[2];
                    bars[0].x1 = 0;
                    bars[0].y1 = 0;
                    bars[0].x2 = (LONG)band_x;
                    bars[0].y2 = (LONG)ui_backbuffer_h;
                    bars[1].x1 = (LONG)(band_x + band_w);
                    bars[1].y1 = 0;
                    bars[1].x2 = (LONG)ui_backbuffer_w;
                    bars[1].y2 = (LONG)ui_backbuffer_h;
                    IDirect3DDevice9_Clear(dev, 2, bars, D3DCLEAR_TARGET, D3DCOLOR_XRGB(0, 0, 0), 1.0f, 0);
                    return real_draw_primitive_up(dev, type, prim_count, copy, stride);
                }
            }
        }

        /* 2. Scale small textured 2D quad anchored at the current cursor hotspot. */
        float cscale = effective_cursor_scale(cfg.cursor_scale, ui_backbuffer_h);
        float bw = max_x - min_x, bh = max_y - min_y;
        if (cscale != 1.0f && game_hwnd && bw >= 8.0f && bw <= 96.0f && bh >= 8.0f && bh <= 96.0f &&
            bw / bh >= 0.5f && bw / bh <= 2.0f) {
            POINT pt;
            if (GetCursorPos(&pt) && ScreenToClient(game_hwnd, &pt)) {
                float dx = min_x - (float)pt.x;
                float dy = min_y - (float)pt.y;
                if (dx >= -16.0f && dx <= 16.0f && dy >= -16.0f && dy <= 16.0f) {
                    BYTE copy[6 * 64];
                    memcpy(copy, src, vcount * stride);
                    for (UINT i = 0; i < vcount; i++) {
                        float *px = (float *)(copy + i * stride);
                        float *py = (float *)(copy + i * stride + 4);
                        *px = min_x + (*px - min_x) * cscale;
                        *py = min_y + (*py - min_y) * cscale;
                    }
                    return real_draw_primitive_up(dev, type, prim_count, copy, stride);
                }
            }
        }
    }
    return real_draw_primitive_up ? real_draw_primitive_up(dev, type, prim_count, data, stride) : D3DERR_INVALIDCALL;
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
    if (cfg.xbox_brightness && !real_set_gamma_ramp)
        real_set_gamma_ramp = (SetGammaRamp_t)patch_vtable(dev, 21, Hook_SetGammaRamp);
    if (!real_set_texture)
        real_set_texture = (SetTexture_t)patch_vtable(dev, 65, Hook_SetTexture);
    if (cfg.anisotropy > 1 && !real_set_sampler_state)
        real_set_sampler_state = (SetSamplerState_t)patch_vtable(dev, 69, Hook_SetSamplerState);
    if (!real_draw_primitive_up)
        real_draw_primitive_up = (DrawPrimitiveUP_t)patch_vtable(dev, 83, Hook_DrawPrimitiveUP);
    if (!real_set_fvf)
        real_set_fvf = (SetFVF_t)patch_vtable(dev, 89, Hook_SetFVF);
    if (!real_set_vertex_shader)
        real_set_vertex_shader = (SetVertexShader_t)patch_vtable(dev, 92, Hook_SetVertexShader);
    if (!real_set_stream_source)
        real_set_stream_source = (SetStreamSource_t)patch_vtable(dev, 100, Hook_SetStreamSource);
    if (cfg.xbox_lighting || cfg.character_lighting > 0)
        lighting_install(dev);
}
