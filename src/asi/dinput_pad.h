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
            return;
        }
    }
    ZeroMemory(&st, sizeof(st));
    if (pad_get(0, &st) == ERROR_SUCCESS) {
        pad_index = 0;
        di_pad_state = st;
        di_pad_ok = TRUE;
    } else {
        di_pad_ok = FALSE;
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

static void di_apply_mouse_and_pad(LONG *lx, LONG *ly, BYTE *buttons, int max_buttons)
{
    if (cfg.mouse_mode == 1 && game_hwnd)
        raw_input_ensure(game_hwnd);

    BOOL had_prev_dt = di_has_dt;
    double dt = di_step_dt();

    if (cfg.mouse_mode == 1) {
        LONG rdx = InterlockedExchange(&raw_mouse_dx, 0);
        LONG rdy = InterlockedExchange(&raw_mouse_dy, 0);
        DWORD age = GetTickCount() - raw_mouse_tick;
        if (raw_mouse_seen && (rdx != 0 || rdy != 0 || age < 250)) {
            *lx = rdx;
            *ly = rdy;
        }
    }

    if (cfg.mouse_mode != 0) {
        double mult = (cfg.mouse_sens > 0.0) ? cfg.mouse_sens : 1.0;
        if (cfg.frame_independent)
            mult *= di_frame_scale(dt, had_prev_dt);
        if (mult != 1.0) {
            double sx = (double)(*lx) * mult;
            double sy = (double)(*ly) * mult;
            *lx = (LONG)(sx >= 0.0 ? sx + 0.5 : sx - 0.5);
            *ly = (LONG)(sy >= 0.0 ? sy + 0.5 : sy - 0.5);
        }
    }

    di_poll_pad_once();
    if (!di_pad_ok)
        return;

    double dz = (cfg.deadzone >= 0.05 && cfg.deadzone < 0.8) ? cfg.deadzone : 0.15;
    double rx = di_stick_norm(di_pad_state.Gamepad.sThumbRX, dz, cfg.curve);
    double ry = di_stick_norm(di_pad_state.Gamepad.sThumbRY, dz, cfg.curve);
    if (cfg.pad_invert_y)
        ry = -ry;

    /* Base right-stick rate in counts/sec scaled by Pad.LookSpeed (default 1.0x) */
    double rate = 520.0 * (cfg.pad_look_speed > 0.0 ? cfg.pad_look_speed : 1.0);
    di_rem_x += rx * rate * dt;
    di_rem_y -= ry * rate * dt;
    LONG dx = (LONG)di_rem_x;
    LONG dy = (LONG)di_rem_y;
    di_rem_x -= (double)dx;
    di_rem_y -= (double)dy;
    *lx += dx;
    *ly += dy;

    if (buttons && max_buttons >= 2) {
        if (di_pad_state.Gamepad.bRightTrigger > 48)
            buttons[0] |= 0x80; /* Fire -> Mouse Left */
        if (di_pad_state.Gamepad.bLeftTrigger > 48)
            buttons[1] |= 0x80; /* Aim -> Mouse Right */
    }

    if (cfg.pad) {
        static double tp_rem_x, tp_rem_y;
        LONG tdx = 0, tdy = 0;
        int tclick = 0;
        if (sony_pad_take_touch(&tdx, &tdy, &tclick)) {
            /* Scale 12-bit touchpad units (~1920 wide) down to comfortable mouse counts, honoring Mouse.Sens. */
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
            if (tclick && buttons && max_buttons >= 1)
                buttons[0] |= 0x80; /* Touchpad click -> Mouse Left */
        }
    }
}

static void di_apply_pad_keys(BYTE *keys)
{
    if (!keys)
        return;
    di_poll_pad_once();
    if (!di_pad_ok)
        return;

    WORD btn = di_pad_state.Gamepad.wButtons;
    double dz = (cfg.deadzone >= 0.05 && cfg.deadzone < 0.8) ? cfg.deadzone : 0.20;
    double lx = (double)di_pad_state.Gamepad.sThumbLX / 32767.0;
    double ly = (double)di_pad_state.Gamepad.sThumbLY / 32767.0;

    int lean = di_analog_lean_key(cfg.pad_analog_lean, btn, lx, dz, di_lean_frame++);
    if (lean != 0) {
        if (lean > 0)
            keys[lean] |= 0x80; /* Q or E smooth analog lean */
    } else {
        if (lx < -dz) keys[0x1E] |= 0x80; /* A */
        if (lx > dz)  keys[0x20] |= 0x80; /* D */
        if (btn & XINPUT_GAMEPAD_LEFT_THUMB) keys[0x2A] |= 0x80; /* LShift: Sneak */
    }

    /* Forward/back movement (DirectInput scan codes) */
    if (ly > dz)  keys[0x11] |= 0x80; /* W */
    if (ly < -dz) keys[0x1F] |= 0x80; /* S */

    if (btn & XINPUT_GAMEPAD_A)              keys[0x39] |= 0x80; /* Space: Jump */
    if (btn & XINPUT_GAMEPAD_B)              keys[0x2E] |= 0x80; /* C: Crouch */
    if (btn & XINPUT_GAMEPAD_X)              keys[0x13] |= 0x80; /* R: Reload */
    if (btn & XINPUT_GAMEPAD_Y)              keys[0x21] |= 0x80; /* F: Action */
    if (btn & XINPUT_GAMEPAD_LEFT_SHOULDER)  keys[0x10] |= 0x80; /* Q: Lean left */
    if (btn & XINPUT_GAMEPAD_RIGHT_SHOULDER) keys[0x12] |= 0x80; /* E: Lean right */
    if (btn & XINPUT_GAMEPAD_START)          keys[0x01] |= 0x80; /* Esc: Menu */
    if (btn & XINPUT_GAMEPAD_BACK)           keys[0x0F] |= 0x80; /* Tab: Inventory */
    if (btn & XINPUT_GAMEPAD_DPAD_UP)        keys[0x0E] |= 0x80; /* Backspace: Skip/Journal */
    if (btn & XINPUT_GAMEPAD_DPAD_DOWN)      keys[0x2D] |= 0x80; /* X: Weapon */
    if (btn & XINPUT_GAMEPAD_DPAD_LEFT)      keys[0x10] |= 0x80; /* Q: Lean left */
    if (btn & XINPUT_GAMEPAD_DPAD_RIGHT)     keys[0x12] |= 0x80; /* E: Lean right */
}

static DI8_GetDeviceState_t real_di_get_device_state;

static HRESULT STDMETHODCALLTYPE Hook_DIGetDeviceState(void *dev, DWORD size, void *data)
{
    HRESULT hr = real_di_get_device_state ? real_di_get_device_state(dev, size, data) : E_FAIL;
    if (FAILED(hr) || !data)
        return hr;
    if (size == sizeof(CoCHD_DIMOUSESTATE)) {
        CoCHD_DIMOUSESTATE *ms = (CoCHD_DIMOUSESTATE *)data;
        di_apply_mouse_and_pad(&ms->lX, &ms->lY, ms->rgbButtons, 4);
    } else if (size == sizeof(CoCHD_DIMOUSESTATE2)) {
        CoCHD_DIMOUSESTATE2 *ms = (CoCHD_DIMOUSESTATE2 *)data;
        di_apply_mouse_and_pad(&ms->lX, &ms->lY, ms->rgbButtons, 8);
    } else if (size == 256) {
        di_apply_pad_keys((BYTE *)data);
    }
    return hr;
}

static HRESULT STDMETHODCALLTYPE Hook_DICreateDevice(void *di, REFGUID guid, void **out_dev, void *unk)
{
    HRESULT hr = real_di_create_device ? real_di_create_device(di, guid, out_dev, unk) : E_FAIL;
    if (SUCCEEDED(hr) && guid && out_dev && *out_dev && !real_di_get_device_state) {
        if (memcmp(guid, &COCHD_GUID_SysMouse, sizeof(GUID)) == 0 ||
            memcmp(guid, &COCHD_GUID_SysKeyboard, sizeof(GUID)) == 0) {
            real_di_get_device_state = (DI8_GetDeviceState_t)patch_vtable(*out_dev, 9, Hook_DIGetDeviceState);
            logm("dinput8: hooked IDirectInputDevice8::GetDeviceState (mode=%d, fi=%d, sens=%.2f, pad=%d, lean=%d)",
                 cfg.mouse_mode, cfg.frame_independent, cfg.mouse_sens, cfg.pad, cfg.pad_analog_lean);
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
