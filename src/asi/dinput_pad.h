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
static DI8_GetDeviceState_t real_di_get_mouse_state;
static DI8_GetDeviceState_t real_di_get_kbd_state;

static XINPUT_STATE di_pad_state;
static BOOL di_pad_ok;
static DWORD di_pad_poll_ms;
static double di_rem_x, di_rem_y;
static DWORD di_last_tick;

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
    ZeroMemory(&st, sizeof(st));
    DWORD res = pad_get(0, &st);
    if (res == ERROR_SUCCESS) {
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
    if (cfg.mouse_sens > 0.0 && cfg.mouse_sens != 1.0 && cfg.mouse_mode != 0) {
        double sx = (double)(*lx) * cfg.mouse_sens;
        double sy = (double)(*ly) * cfg.mouse_sens;
        *lx = (LONG)(sx >= 0.0 ? sx + 0.5 : sx - 0.5);
        *ly = (LONG)(sy >= 0.0 ? sy + 0.5 : sy - 0.5);
    }

    di_poll_pad_once();
    DWORD now = GetTickCount();
    double dt = di_last_tick ? (double)(now - di_last_tick) / 1000.0 : (1.0 / 60.0);
    di_last_tick = now;
    if (dt < 0.001) dt = 0.001;
    if (dt > 0.05) dt = 0.05;

    if (!di_pad_ok)
        return;

    double dz = (cfg.deadzone > 0.05 && cfg.deadzone < 0.8) ? cfg.deadzone : 0.15;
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
}

static void di_apply_pad_keys(BYTE *keys)
{
    if (!keys)
        return;
    di_poll_pad_once();
    if (!di_pad_ok)
        return;

    WORD btn = di_pad_state.Gamepad.wButtons;
    double dz = (cfg.deadzone > 0.05 && cfg.deadzone < 0.8) ? cfg.deadzone : 0.20;
    double lx = (double)di_pad_state.Gamepad.sThumbLX / 32767.0;
    double ly = (double)di_pad_state.Gamepad.sThumbLY / 32767.0;

    /* WASD movement (DirectInput scan codes) */
    if (ly > dz)  keys[0x11] |= 0x80; /* W */
    if (ly < -dz) keys[0x1F] |= 0x80; /* S */
    if (lx < -dz) keys[0x1E] |= 0x80; /* A */
    if (lx > dz)  keys[0x20] |= 0x80; /* D */

    if (btn & XINPUT_GAMEPAD_A)              keys[0x39] |= 0x80; /* Space: Jump */
    if (btn & XINPUT_GAMEPAD_B)              keys[0x2E] |= 0x80; /* C: Crouch */
    if (btn & XINPUT_GAMEPAD_X)              keys[0x13] |= 0x80; /* R: Reload */
    if (btn & XINPUT_GAMEPAD_Y)              keys[0x21] |= 0x80; /* F: Action */
    if (btn & XINPUT_GAMEPAD_LEFT_SHOULDER)  keys[0x10] |= 0x80; /* Q: Lean left */
    if (btn & XINPUT_GAMEPAD_RIGHT_SHOULDER) keys[0x12] |= 0x80; /* E: Lean right */
    if (btn & XINPUT_GAMEPAD_LEFT_THUMB)     keys[0x2A] |= 0x80; /* LShift: Sneak */
    if (btn & XINPUT_GAMEPAD_START)          keys[0x01] |= 0x80; /* Esc: Menu */
    if (btn & XINPUT_GAMEPAD_BACK)           keys[0x0F] |= 0x80; /* Tab: Inventory */
    if (btn & XINPUT_GAMEPAD_DPAD_UP)        keys[0x0E] |= 0x80; /* Backspace: Skip/Journal */
    if (btn & XINPUT_GAMEPAD_DPAD_DOWN)      keys[0x2D] |= 0x80; /* X: Weapon */
    if (btn & XINPUT_GAMEPAD_DPAD_LEFT)      keys[0x10] |= 0x80; /* Q: Lean left */
    if (btn & XINPUT_GAMEPAD_DPAD_RIGHT)     keys[0x12] |= 0x80; /* E: Lean right */
}

static HRESULT STDMETHODCALLTYPE Hook_DIGetMouseState(void *dev, DWORD size, void *data)
{
    HRESULT hr = real_di_get_mouse_state ? real_di_get_mouse_state(dev, size, data) : E_FAIL;
    if (FAILED(hr) || !data)
        return hr;
    if (size == sizeof(CoCHD_DIMOUSESTATE)) {
        CoCHD_DIMOUSESTATE *ms = (CoCHD_DIMOUSESTATE *)data;
        di_apply_mouse_and_pad(&ms->lX, &ms->lY, ms->rgbButtons, 4);
    } else if (size == sizeof(CoCHD_DIMOUSESTATE2)) {
        CoCHD_DIMOUSESTATE2 *ms = (CoCHD_DIMOUSESTATE2 *)data;
        di_apply_mouse_and_pad(&ms->lX, &ms->lY, ms->rgbButtons, 8);
    }
    return hr;
}

static HRESULT STDMETHODCALLTYPE Hook_DIGetKbdState(void *dev, DWORD size, void *data)
{
    HRESULT hr = real_di_get_kbd_state ? real_di_get_kbd_state(dev, size, data) : E_FAIL;
    if (FAILED(hr) || !data || size != 256)
        return hr;
    di_apply_pad_keys((BYTE *)data);
    return hr;
}

static HRESULT STDMETHODCALLTYPE Hook_DICreateDevice(void *di, REFGUID guid, void **out_dev, void *unk)
{
    HRESULT hr = real_di_create_device ? real_di_create_device(di, guid, out_dev, unk) : E_FAIL;
    if (SUCCEEDED(hr) && guid && out_dev && *out_dev) {
        if (memcmp(guid, &COCHD_GUID_SysMouse, sizeof(GUID)) == 0 && !real_di_get_mouse_state) {
            real_di_get_mouse_state = (DI8_GetDeviceState_t)patch_vtable(*out_dev, 9, Hook_DIGetMouseState);
            logm("dinput8: hooked mouse GetDeviceState (sens=%.2f, pad=%d)", cfg.mouse_sens, cfg.pad);
        } else if (memcmp(guid, &COCHD_GUID_SysKeyboard, sizeof(GUID)) == 0 && !real_di_get_kbd_state) {
            real_di_get_kbd_state = (DI8_GetDeviceState_t)patch_vtable(*out_dev, 9, Hook_DIGetKbdState);
            logm("dinput8: hooked keyboard GetDeviceState (pad=%d)", cfg.pad);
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
