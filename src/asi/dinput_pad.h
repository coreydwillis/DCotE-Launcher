/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room DirectInput 8 proxy for Dark Corners of the Earth.
 * CoCMainWin32.exe reads keyboard/mouse via DINPUT8.dll (not XInput), so this
 * header hooks DirectInput8Create -> CreateDevice -> GetDeviceState to apply
 * mouse sensitivity and merge XInput / Sony DS4 / DualSense HID input. */
#pragma once

typedef struct {
    LONG lX;
    LONG lY;
    LONG lZ;
    BYTE rgbButtons[4];
} CoCHD_DIMOUSESTATE;

typedef struct {
    LONG lX;
    LONG lY;
    LONG lZ;
    BYTE rgbButtons[8];
} CoCHD_DIMOUSESTATE2;

/* Standard DirectInput8 GUIDs: GUID_SysMouse / GUID_SysKeyboard */
static const GUID COCHD_GUID_SysMouse =
    { 0x6F1D2B60, 0xD5A0, 0x11CF, { 0xBF, 0xC7, 0x44, 0x45, 0x53, 0x54, 0x00, 0x00 } };
static const GUID COCHD_GUID_SysKeyboard =
    { 0x6F1D2B61, 0xD5A0, 0x11CF, { 0xBF, 0xC7, 0x44, 0x45, 0x53, 0x54, 0x00, 0x00 } };

typedef HRESULT (WINAPI *DirectInput8Create_t)(HINSTANCE, DWORD, REFIID, void **, void *);
typedef HRESULT (STDMETHODCALLTYPE *DI8_CreateDevice_t)(void *, REFGUID, void **, void *);
typedef HRESULT (STDMETHODCALLTYPE *DI8_GetDeviceState_t)(void *, DWORD, void *);

static DirectInput8Create_t real_dinput8_create;
static DI8_CreateDevice_t real_di_create_device;

static XINPUT_STATE di_pad_state;
static BOOL di_pad_ok;
static DWORD di_pad_poll_ms;
static double di_rem_x, di_rem_y;
static DWORD di_last_tick;
static LARGE_INTEGER di_qpc_freq;
static LARGE_INTEGER di_qpc_last;
static BOOL di_has_dt;
static unsigned int di_lean_frame;
static double di_gyro_roll; /* sideways tilt in degrees, positive = right side down */
static int di_gyro_have;
static double di_gyro_rem_x, di_gyro_rem_y;
static BOOL di_lean_latched; /* Pad LeanMode=1: L3 click turns leaning on or off */

static volatile LONG raw_mouse_dx;
static volatile LONG raw_mouse_dy;
static volatile LONG raw_mouse_seen;
static volatile DWORD raw_mouse_tick;
static BOOL raw_input_installed;
static HWND raw_input_hwnd;
static WNDPROC orig_game_wndproc;

static double di_frame_scale(double dt, BOOL have_prev)
{
    if (!have_prev || dt < 0.001)
        return 1.0;
    double scale = (1.0 / 60.0) / dt;
    if (scale < 0.25) scale = 0.25;
    if (scale > 4.0) scale = 4.0;
    return scale;
}

static int di_analog_lean_key(int pad_analog_lean, WORD btn, double lx, double dz, unsigned int frame_ctr)
{
    if (!pad_analog_lean || !(btn & XINPUT_GAMEPAD_LEFT_THUMB))
        return 0;
    double ax = lx < 0.0 ? -lx : lx;
    if (ax <= dz)
        return 0;
    double norm = (ax - dz) / (0.75 - dz);
    if (norm < 0.0) norm = 0.0;
    if (norm > 1.0) norm = 1.0;
    /* Duty-cycle pulse over 8 ticks for proportional corner lean; full hold at >= 0.75 tilt */
    unsigned int on_ticks = (unsigned int)(norm * 8.0 + 0.5);
    if (on_ticks == 0) on_ticks = 1;
    if ((frame_ctr & 7u) >= on_ticks)
        return -1; /* actively leaning, suppress strafe, pulse off this tick */
    return lx < 0.0 ? 0x10 : 0x12; /* Q or E */
}

static LRESULT CALLBACK Hook_RawInputWndProc(HWND hwnd, UINT msg, WPARAM wp, LPARAM lp)
{
    if (msg == WM_INPUT && cfg.mouse_mode == 1) {
        BYTE buf[64];
        UINT size = sizeof(buf);
        UINT got = GetRawInputData((HRAWINPUT)lp, RID_INPUT, buf, &size, sizeof(RAWINPUTHEADER));
        if (got != (UINT)-1 && got >= sizeof(RAWINPUTHEADER)) {
            const RAWINPUT *ri = (const RAWINPUT *)buf;
            if (ri->header.dwType == RIM_TYPEMOUSE &&
                !(ri->data.mouse.usFlags & MOUSE_MOVE_ABSOLUTE)) {
                InterlockedExchangeAdd(&raw_mouse_dx, ri->data.mouse.lLastX);
                InterlockedExchangeAdd(&raw_mouse_dy, ri->data.mouse.lLastY);
                raw_mouse_tick = GetTickCount();
                InterlockedExchange(&raw_mouse_seen, 1);
            }
        }
    }
    return orig_game_wndproc
        ? CallWindowProcA(orig_game_wndproc, hwnd, msg, wp, lp)
        : DefWindowProcA(hwnd, msg, wp, lp);
}

static void raw_input_ensure(HWND hwnd)
{
    if (cfg.mouse_mode != 1 || !hwnd || !IsWindow(hwnd))
        return;
    if (raw_input_installed && raw_input_hwnd == hwnd)
        return;
    if (GetWindowThreadProcessId(hwnd, NULL) != GetCurrentThreadId())
        return;

    RAWINPUTDEVICE rid;
    rid.usUsagePage = 0x01; /* HID generic desktop */
    rid.usUsage = 0x02;     /* Mouse */
    rid.dwFlags = 0;        /* Active only while focused */
    rid.hwndTarget = hwnd;
    if (!RegisterRawInputDevices(&rid, 1, sizeof(rid))) {
        logm("raw input: RegisterRawInputDevices failed (err=%lu)", (unsigned long)GetLastError());
        return;
    }

    LONG_PTR cur = GetWindowLongPtrA(hwnd, GWLP_WNDPROC);
    if (!cur) {
        rid.dwFlags = RIDEV_REMOVE;
        rid.hwndTarget = NULL;
        RegisterRawInputDevices(&rid, 1, sizeof(rid));
        logm("raw input: failed to read GWLP_WNDPROC (err=%lu)", (unsigned long)GetLastError());
        return;
    }
    if (cur != (LONG_PTR)Hook_RawInputWndProc) {
        SetLastError(0);
        LONG_PTR prev = SetWindowLongPtrA(hwnd, GWLP_WNDPROC, (LONG_PTR)Hook_RawInputWndProc);
        if (prev == 0 && GetLastError() != 0) {
            rid.dwFlags = RIDEV_REMOVE;
            rid.hwndTarget = NULL;
            RegisterRawInputDevices(&rid, 1, sizeof(rid));
            logm("raw input: failed to subclass GWLP_WNDPROC (err=%lu)", (unsigned long)GetLastError());
            return;
        }
        orig_game_wndproc = (WNDPROC)prev;
    }
    raw_input_hwnd = hwnd;
    raw_input_installed = TRUE;
    logm("raw input: registered WM_INPUT mouse hook (hwnd=%p)", (void *)hwnd);
}

static double di_step_dt(void)
{
    if (di_qpc_freq.QuadPart == 0)
        QueryPerformanceFrequency(&di_qpc_freq);
    if (di_qpc_freq.QuadPart > 0) {
        LARGE_INTEGER now;
        QueryPerformanceCounter(&now);
        double dt = di_has_dt
            ? (double)(now.QuadPart - di_qpc_last.QuadPart) / (double)di_qpc_freq.QuadPart
            : (1.0 / 60.0);
        di_qpc_last = now;
        di_has_dt = TRUE;
        if (dt < 0.001) dt = 0.001;
        if (dt > 0.05) dt = 0.05;
        return dt;
    }
    DWORD now = GetTickCount();
    double dt = di_last_tick ? (double)(now - di_last_tick) / 1000.0 : (1.0 / 60.0);
    di_last_tick = now;
    if (dt < 0.001) dt = 0.001;
    if (dt > 0.05) dt = 0.05;
    return dt;
}

static int di_log_src = -1; /* -1=none, 0..3=XInput slot, 100=Sony HID, 200=Switch Pro HID */

static void di_poll_pad_once(void)
{
    DWORD now = GetTickCount();
    if (di_pad_poll_ms == now && di_pad_poll_ms != 0)
        return;
    di_pad_poll_ms = now;
    if (!cfg.pad) {
        di_pad_ok = FALSE;
        return;
    }
    XINPUT_STATE st;
    for (DWORD slot = 0; slot < 4; slot++) {
        ZeroMemory(&st, sizeof(st));
        if (dyn_xinput_get && dyn_xinput_get(slot, &st) == ERROR_SUCCESS) {
            pad_index = (int)slot;
            di_pad_state = st;
            di_pad_ok = TRUE;
            if (di_log_src != (int)slot) {
                di_log_src = (int)slot;
                pad_log("dinput_pad: active source = XInput slot %lu", (unsigned long)slot);
            }
            return;
        }
    }
    ZeroMemory(&st, sizeof(st));
    if (pad_get(0, &st) == ERROR_SUCCESS) {
        pad_index = 0;
        di_pad_state = st;
        di_pad_ok = TRUE;
        int src = InterlockedCompareExchange(&sony_pad_connected, 0, 0) ? 100 : 200;
        if (di_log_src != src) {
            di_log_src = src;
            if (src == 100)
                pad_log("dinput_pad: active source = Sony HID (%s)", sony_pad_name[0] ? sony_pad_name : "PlayStation");
            else
                pad_log("dinput_pad: active source = Switch Pro HID (%s)", switch_pad_name[0] ? switch_pad_name : "Switch Pro");
        }
    } else {
        di_pad_ok = FALSE;
        if (di_log_src != -1) {
            di_log_src = -1;
            pad_log("dinput_pad: no active controller");
        }
    }
}

static double di_stick_norm(SHORT raw, double dz, double curve)
{
    double n = (double)raw / 32767.0;
    double a = n < 0.0 ? -n : n;
    if (a < dz)
        return 0.0;
    double scaled = (a - dz) / (1.0 - dz);
    if (scaled > 1.0) scaled = 1.0;
    if (curve > 0.0 && curve != 1.0)
        scaled = pow(scaled, curve);
    return n < 0.0 ? -scaled : scaled;
}

/* ---- Mouse frametime fix & pause/menu timer detection ---- */

static BYTE *di_timers_getter;
static BYTE *di_timers_obj;
static BYTE *di_settings_getter;
static BYTE *settings_obj;
static BOOL di_frametime_fixed;

static BYTE *di_singleton_from_getter(const BYTE *fn)
{
    if (!fn)
        return NULL;
    for (int i = 0; i < 64; i++) {
        if (!is_readable_range(fn + i, 6))
            break;
        if (fn[i] == 0xB8 && fn[i + 5] == 0xC3)
            return *(BYTE **)(fn + i + 1);
    }
    for (int i = 0; i < 16; i++) {
        if (!is_readable_range(fn + i, 5))
            break;
        if (fn[i] == 0xA1) {
            BYTE *const *slot = *(BYTE *const **)(fn + i + 1);
            if (is_readable_range((const BYTE *)slot, sizeof(void *)))
                return *slot;
            return NULL;
        }
    }
    return NULL;
}

static BOOL game_inverts_mouse(void)
{
    if (!settings_obj && di_settings_getter)
        settings_obj = di_singleton_from_getter(di_settings_getter);
    return settings_obj &&
           is_readable_range(settings_obj + 0x1C, sizeof(int)) &&
           *(const int *)(settings_obj + 0x1C) == 1;
}

static void patch_mouse_frametime(void)
{
    BYTE *p = find_pattern(
        "\x6A\x08\xE8????\x8B\xC8\xE8????\xD8\x0D????\xD9\x5C\x24\x08\xE8????\xF3\x0F\x10\x80\xA0\x01\x00\x00",
        "xxx????xxx????xx????xxxxx????xxxxxxxx", 0);
    if (p) {
        di_timers_getter = rel_call_target(p + 2);
        di_timers_obj = di_singleton_from_getter(di_timers_getter);
        for (int i = 0; i < 0x100; i++) {
            BYTE *q = p - i;
            if (is_readable_range(q, 12) &&
                q[0] == 0x83 && q[1] == 0xEC && q[5] == 0x8B && q[6] == 0xF1 && q[7] == 0xE8) {
                di_settings_getter = rel_call_target(q + 7);
                settings_obj = di_singleton_from_getter(di_settings_getter);
                break;
            }
        }
        if (cfg.mouse_mode != 0 && cfg.frame_independent) {
            const float *f60 = *(const float *const *)(p + 16);
            if (is_readable_range((const BYTE *)f60, sizeof(float)) && *f60 == 60.0f) {
                static const BYTE fld1[6] = { 0xDD, 0xD8, 0xD9, 0xE8, 0x90, 0x90 }; /* fstp st(0); fld1; nop; nop */
                if (write_code(p + 14, fld1, sizeof(fld1)))
                    di_frametime_fixed = TRUE;
            }
        }
    }
    if (!di_timers_obj && is_readable_range((const BYTE *)0x0079CDA0u, 1))
        di_timers_obj = (BYTE *)0x0079CCE8u;
    logm("mouse frametime: %s (timers=%p, settings=%p)",
         di_frametime_fixed ? "patched" : "unchanged", (void *)di_timers_obj, (void *)settings_obj);
}

static BOOL di_is_menu_mode(void)
{
    if (!di_timers_obj && di_timers_getter) {
        di_timers_obj = di_singleton_from_getter(di_timers_getter);
        if (di_timers_obj)
            pad_log("dinput_pad: resolved timers_obj=%p lazily", (void *)di_timers_obj);
    }
    if (di_timers_obj && is_readable_range(di_timers_obj + 0x0C + 8 * 20 + 0x0C, 1)) {
        if (*(di_timers_obj + 0x0C + 8 * 20 + 0x0C) != 0)
            return TRUE;
    }
    if (real_set_player_projection) {
        DWORD last_view = (DWORD)InterlockedCompareExchange(&player_view_tick, 0, 0);
        if (last_view == 0 || (GetTickCount() - last_view) > 1500)
            return TRUE;
        return FALSE;
    }
    CURSORINFO ci;
    ci.cbSize = sizeof(ci);
    if (GetCursorInfo(&ci) && (ci.flags & CURSOR_SHOWING))
        return TRUE;
    return FALSE;
}

/* ---- Player key bindings from Documents\Bethesda\Call of Cthulhu\Options\Configuration.Data ---- */

#define DI_MAX_TEXT 700
enum {
    DI_T_FWD = 400, DI_T_BACK = 401, DI_T_LEFT = 402, DI_T_RIGHT = 403,
    DI_T_JUMP = 408, DI_T_CROUCH = 410, DI_T_AIM = 411, DI_T_FIRE = 413,
    DI_T_LEANL = 416, DI_T_LEANR = 417, DI_T_ACTION = 418, DI_T_RELOAD = 424,
    DI_T_SNEAK = 526, DI_T_SKIP = 566, DI_T_HEAL = 585, DI_T_INVENTORY = 586,
    DI_T_WEAPON = 605,
};

static const int di_default_binds[][3] = {
    { 400, 1, 0x11 }, { 401, 1, 0x2D }, { 402, 1, 0x1E }, { 403, 1, 0x20 },
    { 410, 1, 0x2E }, { 408, 1, 0x39 }, { 526, 1, 0x2A }, { 596, 1, 0x2A },
    { 416, 1, 0x10 }, { 417, 1, 0x12 }, { 595, 1, 0x21 }, { 418, 1, 0x1F },
    { 586, 1, 0x17 }, { 585, 1, 0x23 }, { 566, 1, 0x0E }, { 411, 0, 7 },
    { 412, 0, 7 },    { 413, 0, 6 },    { 510, 0, 6 },    { 424, 1, 0x13 },
    { 605, 1, 0x2C }, { 600, 1, 0x02 }, { 601, 1, 0x03 }, { 599, 1, 0x04 },
    { 597, 1, 0x05 }, { 598, 1, 0x06 }, { 603, 1, 0x07 }, { 602, 1, 0x08 },
    { 604, 1, 0x09 },
};
static const int di_weapon_texts[8] = { 600, 601, 599, 597, 598, 603, 602, 604 };

static signed char di_bind_dev[DI_MAX_TEXT];
static int di_bind_code[DI_MAX_TEXT];
static BOOL di_binds_inited;
static char di_options_path[MAX_PATH];
static FILETIME di_options_time;
static DWORD di_options_check_ms;

static void di_load_bindings(void)
{
    DWORD now = GetTickCount();
    if (di_binds_inited && (now - di_options_check_ms) < 2000)
        return;
    di_options_check_ms = now;
    const int known = (int)(sizeof(di_default_binds) / sizeof(di_default_binds[0]));
    if (!di_binds_inited) {
        di_binds_inited = TRUE;
        for (int i = 0; i < known; i++) {
            di_bind_dev[di_default_binds[i][0]] = (signed char)di_default_binds[i][1];
            di_bind_code[di_default_binds[i][0]] = di_default_binds[i][2];
        }
        if (cfg.modern_keys) {
            for (int i = 0; i < MODERN_KEYS; i++)
                di_bind_code[modern_keys[i][0]] = modern_keys[i][2];
        }
        if (SUCCEEDED(SHGetFolderPathA(NULL, CSIDL_PERSONAL, NULL, 0, di_options_path))) {
            static const char tail[] = "\\Bethesda\\Call of Cthulhu\\Options\\Configuration.Data";
            if (strlen(di_options_path) + sizeof(tail) <= sizeof(di_options_path))
                lstrcatA(di_options_path, tail);
            else
                di_options_path[0] = 0;
        }
    }
    if (!di_options_path[0])
        return;
    WIN32_FILE_ATTRIBUTE_DATA attr;
    if (!GetFileAttributesExA(di_options_path, GetFileExInfoStandard, &attr))
        return;
    if (CompareFileTime(&attr.ftLastWriteTime, &di_options_time) == 0)
        return;
    HANDLE f = CreateFileA(di_options_path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE,
                           NULL, OPEN_EXISTING, 0, NULL);
    if (f == INVALID_HANDLE_VALUE)
        return;
    di_options_time = attr.ftLastWriteTime;
    DWORD sz = GetFileSize(f, NULL), got = 0;
    BYTE *b = (sz > 8 && sz < 65536) ? (BYTE *)malloc(sz) : NULL;
    if (b && ReadFile(f, b, sz, &got, NULL) && got == sz &&
        *(DWORD *)b == sz && *(DWORD *)(b + 4) == 0x87654321u) {
        DWORD end = 0;
        int n = 0;
        for (DWORD at = find_key_table(b, sz, di_default_binds, known, &end); at && at < end; at += BIND_RECORD) {
            int tid = (int)bind_u32(b, at + 13);
            if (tid < DI_MAX_TEXT && b[at + 4] <= 1) {
                di_bind_dev[tid] = (signed char)b[at + 4];
                di_bind_code[tid] = (int)bind_u32(b, at + 5);
                n += bind_is_known(tid, di_default_binds, known);
            }
        }
        logm("pad bindings: loaded %d of %d actions from Configuration.Data", n, known);
    }
    free(b);
    CloseHandle(f);
}

static void di_press_binding(int tid, BYTE *keys, BYTE *mouse_btns, int max_btns)
{
    if (tid <= 0 || tid >= DI_MAX_TEXT)
        return;
    int code = di_bind_code[tid];
    if (di_bind_dev[tid] == 1 && keys && code > 0 && code < 256)
        keys[code] |= 0x80;
    else if (di_bind_dev[tid] == 0 && mouse_btns && code >= 6 && code - 6 < max_btns)
        mouse_btns[code - 6] |= 0x80;
}

static WORD di_prev_buttons;
static WORD di_menu_dpad;
static DWORD di_menu_pulse_end;
static DWORD di_menu_next_pulse;
static BOOL di_menu_use_keys;
static int di_weapon_slot;
static int di_weapon_pulse_tid;
static DWORD di_weapon_pulse_until;

static double mouse_rem_x, mouse_rem_y;

static int di_log_mode = -1;
static DWORD di_menu_back_until;
static DWORD di_menu_inv_until;
static BOOL di_view_inventory;
static DWORD di_view_pressed;

static BOOL di_check_menu_mode(DWORD now)
{
    BOOL menu_mode = di_is_menu_mode();
    if (di_log_mode != (menu_mode ? 1 : 0)) {
        if (menu_mode) {
            di_menu_use_keys = TRUE;
            if (di_view_inventory && (now - di_view_pressed) > 1000)
                di_view_inventory = FALSE;
        } else {
            di_view_inventory = FALSE;
            di_menu_inv_until = 0;
            di_menu_back_until = 0;
        }
        di_log_mode = menu_mode ? 1 : 0;
        DWORD last_view = (DWORD)InterlockedCompareExchange(&player_view_tick, 0, 0);
        DWORD view_age = last_view ? (now - last_view) : 0xFFFFFFFFu;
        int paused = (di_timers_obj && is_readable_range(di_timers_obj + 0x0C + 8 * 20 + 0x0C, 1))
            ? (int)*(di_timers_obj + 0x0C + 8 * 20 + 0x0C) : -1;
        pad_log("dinput_pad: mode -> %s (timers=%p, paused=%d, view_age_ms=%lu)",
                menu_mode ? "MENU" : "GAMEPLAY", (void *)di_timers_obj, paused, (unsigned long)view_age);
    }
    return menu_mode;
}

static void di_apply_mouse_and_pad(LONG *lx, LONG *ly, BYTE *buttons, int max_buttons)
{
    BOOL had_prev_dt = di_has_dt;
    double dt = di_step_dt();
    BOOL in_menu = di_check_menu_mode(GetTickCount());

    if (cfg.mouse_mode != 0 && !in_menu) {
        /* Calibrate modern high-DPI mice to match the game's 2005 look sensitivity
         * without WM_INPUT / GetDeviceState polling races or rounding jitter. */
        double mult_x = ((cfg.mouse_sens > 0.0) ? cfg.mouse_sens : 1.0) * 0.45;
        if (cfg.mouse_scale > 0.0) {
            mult_x = cfg.mouse_scale;
        } else if (cfg.mouse_cm360 > 0.0 && cfg.mouse_dpi > 0.0) {
            double counts_360 = (cfg.mouse_cm360 / 2.54) * cfg.mouse_dpi;
            if (counts_360 > 1.0)
                mult_x = 6300.0 / counts_360;
        }
        if (cfg.frame_independent && !di_frametime_fixed)
            mult_x *= di_frame_scale(dt, had_prev_dt);
        double y_ratio = (cfg.mouse_y_ratio > 0.0) ? cfg.mouse_y_ratio : 1.0;
        double mult_y = mult_x * y_ratio;
        if (cfg.mouse_invert && !game_inverts_mouse())
            mult_y = -mult_y;
        if (mult_x != 1.0 || mult_y != 1.0) {
            mouse_rem_x += (double)(*lx) * mult_x;
            mouse_rem_y += (double)(*ly) * mult_y;
            LONG ix = (LONG)mouse_rem_x;
            LONG iy = (LONG)mouse_rem_y;
            mouse_rem_x -= (double)ix;
            mouse_rem_y -= (double)iy;
            *lx = ix;
            *ly = iy;
        }
    } else {
        mouse_rem_x = 0.0;
        mouse_rem_y = 0.0;
    }

    di_poll_pad_once();
    if (!di_pad_ok) {
        radial_state.open = 0;
        radial_state.selected = -1;
        return;
    }

    di_load_bindings();
    double dz = (cfg.deadzone >= 0.05 && cfg.deadzone < 0.8) ? cfg.deadzone : 0.15;

    if (in_menu) {
        double slx = di_stick_norm(di_pad_state.Gamepad.sThumbLX, dz, cfg.curve);
        double sly = di_stick_norm(di_pad_state.Gamepad.sThumbLY, dz, cfg.curve);
        double srx = di_stick_norm(di_pad_state.Gamepad.sThumbRX, dz, cfg.curve);
        double sry = di_stick_norm(di_pad_state.Gamepad.sThumbRY, dz, cfg.curve);
        double sx = fabs(slx) > fabs(srx) ? slx : srx;
        double sy = fabs(sly) > fabs(sry) ? sly : sry;
        double cspd = (cfg.pad_cursor_speed > 0.0) ? cfg.pad_cursor_speed : 1.0;
        double speed = (ui_backbuffer_h > 0 ? (double)ui_backbuffer_h : 1080.0) * 0.9 * cspd;
        di_rem_x += sx * speed * dt;
        di_rem_y -= sy * speed * dt;
        LONG dx = (LONG)di_rem_x;
        LONG dy = (LONG)di_rem_y;
        di_rem_x -= (double)dx;
        di_rem_y -= (double)dy;
        *lx += dx;
        *ly += dy;
        if (fabs(sx) > 0.15 || fabs(sy) > 0.15)
            di_menu_use_keys = FALSE;
        if (!di_menu_use_keys && (di_pad_state.Gamepad.wButtons & XINPUT_GAMEPAD_A) && buttons && max_buttons >= 1)
            buttons[0] |= 0x80;
        { double gy, gp, gr; (void)sony_pad_take_motion(&gy, &gp, &gr); (void)switch_pad_take_motion(&gy, &gp, &gr); di_gyro_have = 0; }
    } else {
        double rx = di_stick_norm(di_pad_state.Gamepad.sThumbRX, dz, cfg.curve);
        double ry = di_stick_norm(di_pad_state.Gamepad.sThumbRY, dz, cfg.curve);
        if (radial_state.open)
            rx = ry = 0.0; /* the right stick picks a weapon while the wheel is open */
        if ((cfg.pad_invert_y != 0) != (game_inverts_mouse() != 0))
            ry = -ry;

        double rate = 2000.0 * (cfg.pad_look_speed > 0.0 ? cfg.pad_look_speed : 1.0);
        di_rem_x += rx * rate * dt;
        di_rem_y -= ry * rate * dt;
        LONG dx = (LONG)di_rem_x;
        LONG dy = (LONG)di_rem_y;
        di_rem_x -= (double)dx;
        di_rem_y -= (double)dy;
        *lx += dx;
        *ly += dy;

        /* DualShock 4 / DualSense motion sensors: always drain, use for aim or lean (one mode at a time) */
        {
            double gy = 0.0, gp = 0.0, gr = 0.0;
            int have = 0;
            if (cfg.pad) {
                double sy = 0.0, sp = 0.0, sr = 0.0;
                int have_sony = sony_pad_take_motion(&gy, &gp, &gr);
                int have_sw = switch_pad_take_motion(&sy, &sp, &sr);
                if (di_log_src == 100 && have_sony) {
                    have = 1;
                } else if (di_log_src == 200 && have_sw) {
                    gy = sy; gp = sp; gr = sr;
                    have = 1;
                }
            }
            di_gyro_have = have;
            di_gyro_roll = gr;
            BOOL aim_on = cfg.pad_gyro_mode == 2 ||
                          (cfg.pad_gyro_mode == 3 && di_pad_state.Gamepad.bLeftTrigger > 48);
            if (have && aim_on && !radial_state.open) {
                double k = GYRO_COUNTS_PER_DEGREE * (cfg.pad_gyro_sens > 0.0 ? cfg.pad_gyro_sens : 1.0);
                if ((cfg.pad_invert_y != 0) != (game_inverts_mouse() != 0))
                    gp = -gp;
                di_gyro_rem_x += gy * k;
                di_gyro_rem_y -= gp * k;
                LONG gdx = (LONG)di_gyro_rem_x;
                LONG gdy = (LONG)di_gyro_rem_y;
                di_gyro_rem_x -= (double)gdx;
                di_gyro_rem_y -= (double)gdy;
                *lx += gdx;
                *ly += gdy;
            } else {
                di_gyro_rem_x = di_gyro_rem_y = 0.0;
            }
        }

        if (di_pad_state.Gamepad.bRightTrigger > 48)
            di_press_binding(DI_T_FIRE, NULL, buttons, max_buttons);
        if (di_pad_state.Gamepad.bLeftTrigger > 48)
            di_press_binding(DI_T_AIM, NULL, buttons, max_buttons);
    }

    if (cfg.pad) {
        static double tp_rem_x, tp_rem_y;
        LONG tdx = 0, tdy = 0;
        int tclick = 0;
        if (sony_pad_take_touch(&tdx, &tdy, &tclick) && cfg.pad_touchpad == 0) {
            const double tp_sens = (cfg.mouse_sens > 0.0) ? cfg.mouse_sens : 1.0;
            const double tp_scale = 0.35 * tp_sens;
            tp_rem_x += (double)tdx * tp_scale;
            tp_rem_y += (double)tdy * tp_scale;
            LONG mx = (LONG)tp_rem_x;
            LONG my = (LONG)tp_rem_y;
            tp_rem_x -= (double)mx;
            tp_rem_y -= (double)my;
            *lx += mx;
            *ly += my;
            if (mx != 0 || my != 0)
                di_menu_use_keys = FALSE;
            if (tclick && buttons && max_buttons >= 1)
                buttons[0] |= 0x80;
        }
    }

    /* The view stays still while the weapon wheel is open, whatever moved it (mouse, stick, gyro, touchpad). */
    if (radial_state.open) {
        *lx = 0;
        *ly = 0;
    }
}

static volatile LONG pad_dir_on;
static float pad_dir_x;
static float pad_dir_y;
static void *orig_options_getter;
static void *orig_strafe_a;
static void *orig_strafe_b;
static BOOL walk_dir_patched;

static BYTE *di_call_target(BYTE *at)
{
    return at + 5 + *(const LONG *)(at + 1);
}

static __declspec(naked) void fwd_wrap(void)
{
    __asm {
        call dword ptr [orig_options_getter]
        movss xmm0, dword ptr [eax + 4]
        cmp pad_dir_on, 0
        je fwd_done
        xorps xmm1, xmm1
        comiss xmm0, xmm1
        jbe fwd_done
        movss xmm0, pad_dir_y
    fwd_done:
        ret
    }
}

static __declspec(naked) void back_wrap(void)
{
    __asm {
        call dword ptr [orig_options_getter]
        movss xmm0, dword ptr [eax + 8]
        cmp pad_dir_on, 0
        je back_done
        xorps xmm1, xmm1
        comiss xmm0, xmm1
        jbe back_done
        movss xmm0, pad_dir_y
    back_done:
        ret
    }
}

static __declspec(naked) void strafe_a_wrap(void)
{
    __asm {
        call dword ptr [orig_strafe_a]
        cmp pad_dir_on, 0
        je sa_done
        fldz
        fcomip st, st(1)
        jae sa_done
        fstp st(0)
        fld pad_dir_x
    sa_done:
        ret
    }
}

static __declspec(naked) void strafe_b_wrap(void)
{
    __asm {
        call dword ptr [orig_strafe_b]
        cmp pad_dir_on, 0
        je sb_done
        fldz
        fcomip st, st(1)
        jae sb_done
        fstp st(0)
        fld pad_dir_x
    sb_done:
        ret
    }
}

static void patch_walk_direction(void)
{
    if (walk_dir_patched)
        return;
    BYTE *p = find_pattern(
        "\xE8????\xF3\x0F\x10\x40\x04\xF3\x0F\x11\x44\x24\x0C\xE8????\xF3\x0F\x10\x40\x08\xF3\x0F\x11\x44\x24\x14"
        "\xE8????\x8B\xC8\xE8????\xD9\x5C\x24\x20\xE8????\x8B\xC8\xE8????\xD9\x5C\x24\x1C",
        "x????xxxxxxxxxxxx????xxxxxxxxxxxx????xxx????xxxxx????xxx????xxxx", 0);
    if (!p || di_call_target(p) != di_call_target(p + 16) || di_call_target(p) != di_call_target(p + 32))
        return;
    orig_options_getter = di_call_target(p);
    orig_strafe_a = di_call_target(p + 39);
    orig_strafe_b = di_call_target(p + 55);
    put_call(p, (void *)fwd_wrap, 5);
    put_call(p + 16, (void *)back_wrap, 5);
    put_call(p + 39, (void *)strafe_a_wrap, 0);
    put_call(p + 55, (void *)strafe_b_wrap, 0);
    walk_dir_patched = TRUE;
    logm("pad: patched 360-degree analog walk direction at %p", p);
}

typedef float (__fastcall *LeanSmoother_t)(void *, void *, float);
static BOOL lean_hook_installed;
static BOOL pad_lean_mode;
static float pad_lean_amount;

static float __fastcall Hook_LeanSmoother(void *self_, void *unused, float dt)
{
    float *target = (float *)((BYTE *)self_ + 0x18);
    if (cfg.pad && (cfg.pad_analog_lean || cfg.pad_gyro_mode == 1) && pad_lean_mode && (*target * pad_lean_amount) > 0.0f) {
        *target = pad_lean_amount;
        *(float *)((BYTE *)self_ + 0x90) = pad_lean_amount;
    }
    return ((LeanSmoother_t)0x616F70)(self_, unused, dt);
}

static void patch_pad_lean(void)
{
    if (lean_hook_installed)
        return;
    static const BYTE call_bytes[] = { 0xE8, 0xA6, 0x8C, 0x0D, 0x00 };
    BYTE *site = (BYTE *)0x53E2C5;
    if (is_readable_range(site, sizeof(call_bytes)) && memcmp(site, call_bytes, sizeof(call_bytes)) == 0) {
        put_call(site, (void *)Hook_LeanSmoother, 0);
        lean_hook_installed = TRUE;
        logm("pad: patched smooth analog lean at %p", site);
    }
}

static void di_apply_pad_keys(BYTE *keys)
{
    if (!keys)
        return;
    di_poll_pad_once();
    if (!di_pad_ok) {
        radial_state.open = 0;
        radial_state.selected = -1;
        pad_dir_on = 0;
        pad_lean_mode = FALSE;
        pad_lean_amount = 0.0f;
        di_view_inventory = FALSE;
        di_menu_inv_until = 0;
        di_menu_back_until = 0;
        return;
    }

    di_load_bindings();
    DWORD now = GetTickCount();
    WORD btn = di_pad_state.Gamepad.wButtons;
    WORD pressed = btn & ~di_prev_buttons;
    di_prev_buttons = btn;

    BOOL menu_mode = di_check_menu_mode(now);
    if (pressed) {
        pad_log("dinput_pad: pressed=0x%04X held=0x%04X mode=%s use_keys=%d L=(%d,%d) R=(%d,%d) trig=(%u,%u)",
                (unsigned)pressed, (unsigned)btn, menu_mode ? "MENU" : "GAMEPLAY",
                di_menu_use_keys ? 1 : 0,
                (int)di_pad_state.Gamepad.sThumbLX, (int)di_pad_state.Gamepad.sThumbLY,
                (int)di_pad_state.Gamepad.sThumbRX, (int)di_pad_state.Gamepad.sThumbRY,
                (unsigned)di_pad_state.Gamepad.bLeftTrigger, (unsigned)di_pad_state.Gamepad.bRightTrigger);
    }

    if (btn & XINPUT_GAMEPAD_START)
        keys[0x01] |= 0x80; /* Esc: Pause / Back */

    if (menu_mode) {
        pad_dir_on = 0;
        di_lean_latched = FALSE;
        pad_lean_mode = FALSE;
        pad_lean_amount = 0.0f;
        static const struct { WORD mask; BYTE dik; } arrows[4] = {
            { XINPUT_GAMEPAD_DPAD_UP,    0xC8 },
            { XINPUT_GAMEPAD_DPAD_DOWN,  0xD0 },
            { XINPUT_GAMEPAD_DPAD_LEFT,  0xCB },
            { XINPUT_GAMEPAD_DPAD_RIGHT, 0xCD },
        };
        WORD dpad = btn & (XINPUT_GAMEPAD_DPAD_UP | XINPUT_GAMEPAD_DPAD_DOWN |
                           XINPUT_GAMEPAD_DPAD_LEFT | XINPUT_GAMEPAD_DPAD_RIGHT);
        if (dpad) {
            if (dpad != di_menu_dpad) {
                di_menu_dpad = dpad;
                di_menu_pulse_end = now + 80;
                di_menu_next_pulse = now + 400;
            } else if ((LONG)(now - di_menu_next_pulse) >= 0) {
                di_menu_pulse_end = now + 80;
                di_menu_next_pulse = now + 120;
            }
            if ((LONG)(di_menu_pulse_end - now) > 0) {
                for (int i = 0; i < 4; i++)
                    if (dpad & arrows[i].mask)
                        keys[arrows[i].dik] |= 0x80;
            }
            di_menu_use_keys = TRUE;
        } else {
            di_menu_dpad = 0;
        }
        radial_state.open = 0;
        radial_state.selected = -1;
        if (di_view_inventory && (pressed & pad_action_buttons(cfg.pad_bind, PAD_ACT_INVENTORY, 0xFFFF))) {
            di_menu_inv_until = now + 60;
            di_view_inventory = FALSE;
        }
        if ((LONG)(di_menu_inv_until - now) > 0)
            di_press_binding(DI_T_INVENTORY, keys, NULL, 0);
        /* Cross/A confirms in every menu state. Moving the cursor with a stick used to switch this off
         * until a D-pad press, so the button seemed dead; the mouse click above is sent alongside. */
        if (btn & XINPUT_GAMEPAD_A)
            keys[0x1C] |= 0x80; /* Enter */
        if (pressed & XINPUT_GAMEPAD_B)
            di_menu_back_until = now + 60;
        if ((LONG)(di_menu_back_until - now) > 0)
            keys[0x01] |= 0x80; /* Esc */
        return;
    }

    di_menu_dpad = 0;
    double dz = (cfg.deadzone >= 0.05 && cfg.deadzone < 0.8) ? cfg.deadzone : 0.20;
    double lx = (double)di_pad_state.Gamepad.sThumbLX / 32767.0;
    double ly = (double)di_pad_state.Gamepad.sThumbLY / 32767.0;

    pad_lean_mode = FALSE;
    pad_lean_amount = 0.0f;
    BOOL lean_active = FALSE;
    /* Pad LeanMode: 0 hold L3, 1 click L3 to toggle, 2 hold the aim trigger (LT/L2) */
    if (cfg.pad_lean_mode == 1 && (pressed & XINPUT_GAMEPAD_LEFT_THUMB))
        di_lean_latched = !di_lean_latched;
    BOOL lean_mod = cfg.pad_lean_mode == 1 ? di_lean_latched
                  : cfg.pad_lean_mode == 2 ? (di_pad_state.Gamepad.bLeftTrigger > 48)
                  : (btn & XINPUT_GAMEPAD_LEFT_THUMB) != 0;
    if (cfg.pad_analog_lean && lean_mod) {
        if (lean_hook_installed) {
            pad_lean_mode = TRUE;
            double ah = fabs(lx);
            if (ah > dz) {
                double tilt = (ah - dz) / (1.0 - dz);
                if (tilt > 1.0) tilt = 1.0;
                pad_lean_amount = (float)(lx < 0.0 ? -tilt : tilt);
                di_press_binding(lx < 0.0 ? DI_T_LEANL : DI_T_LEANR, keys, NULL, 0);
                lean_active = TRUE;
            }
        } else {
            int lean = di_analog_lean_key(cfg.pad_analog_lean, XINPUT_GAMEPAD_LEFT_THUMB, lx, dz, di_lean_frame++);
            if (lean != 0) {
                if (lean > 0)
                    di_press_binding(lean == 0x10 ? DI_T_LEANL : DI_T_LEANR, keys, NULL, 0);
                lean_active = TRUE;
            }
        }
    }

    /* Gyro lean: tilt the pad sideways. Stick lean wins when active; strafing stays available. */
    if (!lean_active && cfg.pad_gyro_mode == 1 && di_gyro_have) {
        double g = gyro_lean_amount(di_gyro_roll, cfg.pad_gyro_sens, cfg.pad_gyro_invert);
        if (g != 0.0) {
            if (lean_hook_installed) {
                pad_lean_mode = TRUE;
                pad_lean_amount = (float)g;
                di_press_binding(g < 0.0 ? DI_T_LEANL : DI_T_LEANR, keys, NULL, 0);
            } else {
                int lean = di_analog_lean_key(1, XINPUT_GAMEPAD_LEFT_THUMB, g, 0.0, di_lean_frame++);
                if (lean > 0)
                    di_press_binding(lean == 0x10 ? DI_T_LEANL : DI_T_LEANR, keys, NULL, 0);
            }
        }
    }

    if (lean_active)
        lx = 0.0;

    double mag = sqrt(lx * lx + ly * ly);
    BOOL moving = (mag > dz);
    if (moving) {
        double ax = fabs(lx);
        double ay = fabs(ly);
        double sx = ax > dz ? (ax - dz) / (1.0 - dz) : 0.0;
        double sy = ay > dz ? (ay - dz) / (1.0 - dz) : 0.0;
        if (sx > 1.0) sx = 1.0;
        if (sy > 1.0) sy = 1.0;
        if (sx > 0.0) {
            if (lx < 0.0) di_press_binding(DI_T_LEFT, keys, NULL, 0);
            else          di_press_binding(DI_T_RIGHT, keys, NULL, 0);
        }
        if (sy > 0.0) {
            if (ly > 0.0) di_press_binding(DI_T_FWD, keys, NULL, 0);
            else          di_press_binding(DI_T_BACK, keys, NULL, 0);
        }
        if (cfg.pad_analog_walk && walk_dir_patched && (sx > 0.0 || sy > 0.0)) {
            double norm = (mag - dz) / (1.0 - dz);
            if (norm > 1.0) norm = 1.0;
            double smag = sqrt(sx * sx + sy * sy);
            pad_dir_x = (float)((sx / smag) * norm);
            pad_dir_y = (float)((sy / smag) * norm);
            pad_dir_on = 1;
        } else {
            pad_dir_on = 0;
        }
    } else {
        pad_dir_on = 0;
    }

    if ((btn & XINPUT_GAMEPAD_LEFT_THUMB) && (!cfg.pad_analog_lean || cfg.pad_lean_mode == 2))
        di_press_binding(DI_T_SNEAK, keys, NULL, 0);

    if (pressed & pad_action_buttons(cfg.pad_bind, PAD_ACT_INVENTORY, 0xFFFF) & ~radial_button_mask(cfg.pad_radial)) {
        di_view_inventory = TRUE;
        di_view_pressed = now;
    } else if ((now - di_view_pressed) > 1000) {
        di_view_inventory = FALSE;
    }

    /* The weapon wheel (off unless a button is chosen): hold it, point the right stick at a slot, let go. It takes
     * over its button, so that button does nothing else. */
    unsigned radial_bit = radial_button_mask(cfg.pad_radial);
    if (radial_bit) {
        double rsx = (double)di_pad_state.Gamepad.sThumbRX / 32767.0;
        double rsy = (double)di_pad_state.Gamepad.sThumbRY / 32767.0;
        int pick = radial_update(&radial_state, (btn & radial_bit) != 0, rsx, rsy);
        if (pick >= 0) {
            di_weapon_slot = pick;
            di_weapon_pulse_tid = di_weapon_texts[di_weapon_slot];
            di_weapon_pulse_until = now + 120;
        }
    } else {
        radial_state.open = 0;
        radial_state.selected = -1;
    }
    unsigned usable = (unsigned)btn & ~radial_bit;
    static const int act_tid[PAD_ACT_COUNT] = { 0, DI_T_ACTION, DI_T_CROUCH, DI_T_RELOAD, DI_T_JUMP, DI_T_HEAL,
                                                DI_T_INVENTORY, DI_T_SNEAK, DI_T_SKIP, DI_T_WEAPON, DI_T_LEANL,
                                                DI_T_LEANR, 0 };
    for (int act = 1; act < PAD_ACT_COUNT; act++)
        if (act_tid[act] && pad_action_buttons(cfg.pad_bind, act, usable))
            di_press_binding(act_tid[act], keys, NULL, 0);
    if (di_pad_state.Gamepad.bRightTrigger > 48)
        di_press_binding(DI_T_FIRE, keys, NULL, 0);
    if (di_pad_state.Gamepad.bLeftTrigger > 48)
        di_press_binding(DI_T_AIM, keys, NULL, 0);

    if (pressed & pad_action_buttons(cfg.pad_bind, PAD_ACT_NEXT_SLOT, 0xFFFF) & ~radial_bit) {
        di_weapon_slot = (di_weapon_slot + 1) % 8;
        di_weapon_pulse_tid = di_weapon_texts[di_weapon_slot];
        di_weapon_pulse_until = now + 120;
    }
    if (di_weapon_pulse_tid && (LONG)(di_weapon_pulse_until - now) > 0)
        di_press_binding(di_weapon_pulse_tid, keys, NULL, 0);
}

typedef HRESULT (STDMETHODCALLTYPE *DI8_Acquire_t)(void *);
static DI8_Acquire_t real_di_acquire;
static DI8_Acquire_t real_di_alt_acquire;
static void *di_alt_acquire_vtable;
static DI8_GetDeviceState_t real_di_get_device_state;
static DI8_GetDeviceState_t real_di_alt_get_device_state;
static void *di_alt_vtable;

static HRESULT STDMETHODCALLTYPE Hook_DIAcquire(void *dev)
{
    DI8_Acquire_t fn = real_di_acquire;
    if (dev && di_alt_acquire_vtable && *(void **)dev == di_alt_acquire_vtable && real_di_alt_acquire)
        fn = real_di_alt_acquire;
    HRESULT hr = fn ? fn(dev) : E_FAIL;
    static int logged;
    if (FAILED(hr) && logged < 20) {
        logged++;
        logm("dinput8: Acquire -> 0x%08lX", (unsigned long)hr);
    }
    return hr;
}

static HRESULT STDMETHODCALLTYPE Hook_DIGetDeviceState(void *dev, DWORD size, void *data)
{
    DI8_GetDeviceState_t fn = real_di_get_device_state;
    if (dev && di_alt_vtable && *(void **)dev == di_alt_vtable && real_di_alt_get_device_state)
        fn = real_di_alt_get_device_state;
    HRESULT hr = fn ? fn(dev, size, data) : E_FAIL;
    if (FAILED(hr) || !data)
        return hr;
    if (size == sizeof(CoCHD_DIMOUSESTATE)) {
        CoCHD_DIMOUSESTATE *ms = (CoCHD_DIMOUSESTATE *)data;
        if (mpg.on && mpg.overlay.show_menu) {
            ms->lX = 0; ms->lY = 0;
            memset(ms->rgbButtons, 0, 4);
            return hr;
        }
        di_apply_mouse_and_pad(&ms->lX, &ms->lY, ms->rgbButtons, 4);
    } else if (size == sizeof(CoCHD_DIMOUSESTATE2)) {
        CoCHD_DIMOUSESTATE2 *ms = (CoCHD_DIMOUSESTATE2 *)data;
        if (mpg.on && mpg.overlay.show_menu) {
            ms->lX = 0; ms->lY = 0;
            memset(ms->rgbButtons, 0, 8);
            return hr;
        }
        di_apply_mouse_and_pad(&ms->lX, &ms->lY, ms->rgbButtons, 8);
    } else if (size == 256) {
        if (mpg.on && mpg.overlay.show_menu) {
            memset(data, 0, 256);
            return hr;
        }
        di_apply_pad_keys((BYTE *)data);
    }
    return hr;
}

static HRESULT STDMETHODCALLTYPE Hook_DICreateDevice(void *di, REFGUID guid, void **out_dev, void *unk)
{
    HRESULT hr = real_di_create_device ? real_di_create_device(di, guid, out_dev, unk) : E_FAIL;
    if (SUCCEEDED(hr) && guid && out_dev && *out_dev) {
        if (memcmp(guid, &COCHD_GUID_SysMouse, sizeof(GUID)) == 0 ||
            memcmp(guid, &COCHD_GUID_SysKeyboard, sizeof(GUID)) == 0) {
            void **vt = *(void ***)(*out_dev);
            if (vt && vt[7] != (void *)Hook_DIAcquire) {
                DI8_Acquire_t orig_acq = (DI8_Acquire_t)patch_vtable(*out_dev, 7, Hook_DIAcquire);
                if (!real_di_acquire) {
                    real_di_acquire = orig_acq;
                } else if (orig_acq && orig_acq != real_di_acquire) {
                    di_alt_acquire_vtable = (void *)vt;
                    real_di_alt_acquire = orig_acq;
                }
            }
            if (vt && vt[9] != (void *)Hook_DIGetDeviceState) {
                DI8_GetDeviceState_t orig = (DI8_GetDeviceState_t)patch_vtable(*out_dev, 9, Hook_DIGetDeviceState);
                if (!real_di_get_device_state) {
                    real_di_get_device_state = orig;
                } else if (orig && orig != real_di_get_device_state) {
                    di_alt_vtable = (void *)vt;
                    real_di_alt_get_device_state = orig;
                }
                logm("dinput8: hooked IDirectInputDevice8::Acquire + GetDeviceState (mode=%d, fi=%d, sens=%.2f, pad=%d, lean=%d)",
                     cfg.mouse_mode, cfg.frame_independent, cfg.mouse_sens, cfg.pad, cfg.pad_analog_lean);
            }
        }
    }
    return hr;
}

static HRESULT WINAPI Hook_DirectInput8Create(
    HINSTANCE hinst, DWORD version, REFIID iid, void **out_di, void *unk)
{
    HRESULT hr = real_dinput8_create ? real_dinput8_create(hinst, version, iid, out_di, unk) : E_FAIL;
    if (SUCCEEDED(hr) && out_di && *out_di && !real_di_create_device) {
        real_di_create_device = (DI8_CreateDevice_t)patch_vtable(*out_di, 3, Hook_DICreateDevice);
        logm("dinput8: hooked IDirectInput8::CreateDevice");
    }
    return hr;
}

static void patch_dinput8_hooks(void)
{
    real_dinput8_create = (DirectInput8Create_t)patch_iat("DINPUT8.dll", "DirectInput8Create", Hook_DirectInput8Create);
    if (real_dinput8_create)
        logm("dinput8: hooked DirectInput8Create via IAT");
}
