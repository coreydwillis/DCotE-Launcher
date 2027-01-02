/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room Nintendo Switch Pro Controller HID report parser, device matcher, and optional Windows reader.
 * Supports standard full input reports (0x30, with 6-axis IMU) and simple HID reports (0x3F) over USB and Bluetooth. */
#pragma once
#include <stdint.h>
#include <string.h>
#include "gyro_motion.h"

#define SWITCH_VID 0x057Eu
#define SWITCH_PID_PRO 0x2009u

/* Normalized Switch Pro state (physical button positions and centered sticks). */
typedef struct {
    int lx, ly, rx, ry;   /* -32767..32767 (up is negative, matching HID) */
    uint32_t buttons;     /* SW_BTN_* bits */
    int motion_valid;     /* 1 when report carried IMU gyro/accel data */
    int gyro[3], accel[3];
} SwitchPadState;

/* Button bits in SwitchPadState.buttons (Nintendo labels). */
#define SW_BTN_Y       (1u << 0)  /* West face */
#define SW_BTN_X       (1u << 1)  /* North face */
#define SW_BTN_B       (1u << 2)  /* South face */
#define SW_BTN_A       (1u << 3)  /* East face */
#define SW_BTN_L       (1u << 4)
#define SW_BTN_R       (1u << 5)
#define SW_BTN_ZL      (1u << 6)
#define SW_BTN_ZR      (1u << 7)
#define SW_BTN_MINUS   (1u << 8)
#define SW_BTN_PLUS    (1u << 9)
#define SW_BTN_L3      (1u << 10)
#define SW_BTN_R3      (1u << 11)
#define SW_BTN_HOME    (1u << 12)
#define SW_BTN_CAPTURE (1u << 13)
#define SW_BTN_DUP     (1u << 14)
#define SW_BTN_DDOWN   (1u << 15)
#define SW_BTN_DLEFT   (1u << 16)
#define SW_BTN_DRIGHT  (1u << 17)

static inline char sw_tolower_ascii(char c)
{
    return (c >= 'A' && c <= 'Z') ? (char)(c + ('a' - 'A')) : c;
}

static inline int sw_contains_ci(const char *haystack, const char *needle)
{
    size_t i, j;
    if (!haystack || !needle || !needle[0])
        return 0;
    for (i = 0; haystack[i]; i++) {
        for (j = 0; needle[j]; j++) {
            if (!haystack[i + j] ||
                sw_tolower_ascii(haystack[i + j]) != sw_tolower_ascii(needle[j]))
                break;
        }
        if (!needle[j])
            return 1;
    }
    return 0;
}

static inline int switch_is_known_pid(uint16_t pid)
{
    return pid == 0x2009u || pid == 0x2006u || pid == 0x2007u ||
           pid == 0x200Eu || pid == 0x2017u || pid == 0x2019u;
}

static inline int switch_is_gamepad_usage(uint16_t usage_page, uint16_t usage)
{
    return usage_page == 0x01u && (usage == 0x04u || usage == 0x05u);
}

/* Matches USB (vid_057e&pid_XXXX) and Bluetooth (vid&0002057e_pid&XXXX) Nintendo Switch controller paths:
 * Pro (2009), Joy-Con L (2006), Joy-Con R (2007), Charging Grip (200e), SNES (2017), N64 (2019). */
static inline int switch_is_device_path(const char *path)
{
    if (!path)
        return 0;
    if (!sw_contains_ci(path, "vid_057e") && !sw_contains_ci(path, "vid&0002057e"))
        return 0;
    return sw_contains_ci(path, "pid_2009") || sw_contains_ci(path, "pid&2009") ||
           sw_contains_ci(path, "pid_2006") || sw_contains_ci(path, "pid&2006") ||
           sw_contains_ci(path, "pid_2007") || sw_contains_ci(path, "pid&2007") ||
           sw_contains_ci(path, "pid_200e") || sw_contains_ci(path, "pid&200e") ||
           sw_contains_ci(path, "pid_2017") || sw_contains_ci(path, "pid&2017") ||
           sw_contains_ci(path, "pid_2019") || sw_contains_ci(path, "pid&2019");
}

static inline const char *switch_device_base_name(const char *path)
{
    if (!path) return "Nintendo Controller";
    if (sw_contains_ci(path, "pid_2009") || sw_contains_ci(path, "pid&2009")) return "Switch Pro";
    if (sw_contains_ci(path, "pid_200e") || sw_contains_ci(path, "pid&200e")) return "Joy-Con Grip";
    if (sw_contains_ci(path, "pid_2006") || sw_contains_ci(path, "pid&2006")) return "Joy-Con (L)";
    if (sw_contains_ci(path, "pid_2007") || sw_contains_ci(path, "pid&2007")) return "Joy-Con (R)";
    if (sw_contains_ci(path, "pid_2017") || sw_contains_ci(path, "pid&2017")) return "Nintendo SNES";
    if (sw_contains_ci(path, "pid_2019") || sw_contains_ci(path, "pid&2019")) return "Nintendo N64";
    return "Nintendo Controller";
}

static inline int switch_is_bluetooth_path(const char *path)
{
    if (!path)
        return 0;
    return sw_contains_ci(path, "vid&0002057e") ||
           sw_contains_ci(path, "bth") ||
           sw_contains_ci(path, "{00001124-0000-1000-8000-00805f9b34fb}");
}

static inline int sw_clamp_axis(int v)
{
    if (v > 32767) return 32767;
    if (v < -32767) return -32767;
    return v;
}

/* Scales a 12-bit Switch stick axis (nominal range ~200..3900, center 2048) to -32767..32767. */
static inline int sw_stick12(int raw, int invert)
{
    int centered = raw - 2048;
    int scaled = (centered * 32767) / 1450;
    if (invert)
        scaled = -scaled;
    return sw_clamp_axis(scaled);
}

static inline int16_t sw_rd_i16(const uint8_t *p)
{
    return (int16_t)((uint16_t)p[0] | ((uint16_t)p[1] << 8));
}

/* Parses a Switch Pro Controller input report (0x30 full report or 0x3F simple report).
 * Returns 1 when parsed successfully, 0 for unrecognized or truncated reports. */
static inline int switch_parse_report(const uint8_t *buf, size_t len, SwitchPadState *out)
{
    if (!buf || !out || len < 12)
        return 0;
    memset(out, 0, sizeof(*out));

    if (buf[0] == 0x30 || buf[0] == 0x21 || buf[0] == 0x31) {
        uint8_t b_right = buf[3];
        uint8_t b_mid   = buf[4];
        uint8_t b_left  = buf[5];
        int lx12 = (int)(buf[6] | ((buf[7] & 0x0Fu) << 8));
        int ly12 = (int)((buf[7] >> 4) | (buf[8] << 4));
        int rx12 = (int)(buf[9] | ((buf[10] & 0x0Fu) << 8));
        int ry12 = (int)((buf[10] >> 4) | (buf[11] << 4));

        if (b_right & 0x01u) out->buttons |= SW_BTN_Y;
        if (b_right & 0x02u) out->buttons |= SW_BTN_X;
        if (b_right & 0x04u) out->buttons |= SW_BTN_B;
        if (b_right & 0x08u) out->buttons |= SW_BTN_A;
        if (b_right & 0x40u) out->buttons |= SW_BTN_R;
        if (b_right & 0x80u) out->buttons |= SW_BTN_ZR;

        if (b_mid & 0x01u) out->buttons |= SW_BTN_MINUS;
        if (b_mid & 0x02u) out->buttons |= SW_BTN_PLUS;
        if (b_mid & 0x04u) out->buttons |= SW_BTN_R3;
        if (b_mid & 0x08u) out->buttons |= SW_BTN_L3;
        if (b_mid & 0x10u) out->buttons |= SW_BTN_HOME;
        if (b_mid & 0x20u) out->buttons |= SW_BTN_CAPTURE;

        if (b_left & 0x01u) out->buttons |= SW_BTN_DDOWN;
        if (b_left & 0x02u) out->buttons |= SW_BTN_DUP;
        if (b_left & 0x04u) out->buttons |= SW_BTN_DRIGHT;
        if (b_left & 0x08u) out->buttons |= SW_BTN_DLEFT;
        if (b_left & 0x40u) out->buttons |= SW_BTN_L;
        if (b_left & 0x80u) out->buttons |= SW_BTN_ZL;

        /* Switch Y axis increases upward; invert to match HID convention (up is negative). */
        out->lx = sw_stick12(lx12, 0);
        out->ly = sw_stick12(ly12, 1);
        out->rx = sw_stick12(rx12, 0);
        out->ry = sw_stick12(ry12, 1);

        if (buf[0] == 0x30 && len >= 25) {
            /* Sample 0 IMU block at bytes 13..24: accel X,Y,Z then gyro X,Y,Z (int16 LE). */
            out->accel[0] = (int)sw_rd_i16(buf + 13);
            out->accel[1] = (int)sw_rd_i16(buf + 15);
            out->accel[2] = (int)sw_rd_i16(buf + 17);
            out->gyro[0]  = (int)sw_rd_i16(buf + 19);
            out->gyro[1]  = (int)sw_rd_i16(buf + 21);
            out->gyro[2]  = (int)sw_rd_i16(buf + 23);
            out->motion_valid = 1;
        }
        return 1;
    }

    if (buf[0] == 0x3F) {
        uint8_t b1 = buf[1];
        uint8_t b2 = buf[2];
        uint8_t hat = buf[3];
        if (b1 & 0x01u) out->buttons |= SW_BTN_B;
        if (b1 & 0x02u) out->buttons |= SW_BTN_A;
        if (b1 & 0x04u) out->buttons |= SW_BTN_Y;
        if (b1 & 0x08u) out->buttons |= SW_BTN_X;
        if (b1 & 0x10u) out->buttons |= SW_BTN_L;
        if (b1 & 0x20u) out->buttons |= SW_BTN_R;
        if (b1 & 0x40u) out->buttons |= SW_BTN_ZL;
        if (b1 & 0x80u) out->buttons |= SW_BTN_ZR;

        if (b2 & 0x01u) out->buttons |= SW_BTN_MINUS;
        if (b2 & 0x02u) out->buttons |= SW_BTN_PLUS;
        if (b2 & 0x04u) out->buttons |= SW_BTN_L3;
        if (b2 & 0x08u) out->buttons |= SW_BTN_R3;
        if (b2 & 0x10u) out->buttons |= SW_BTN_HOME;
        if (b2 & 0x20u) out->buttons |= SW_BTN_CAPTURE;

        switch (hat) {
        case 0: out->buttons |= SW_BTN_DUP; break;
        case 1: out->buttons |= SW_BTN_DUP | SW_BTN_DRIGHT; break;
        case 2: out->buttons |= SW_BTN_DRIGHT; break;
        case 3: out->buttons |= SW_BTN_DDOWN | SW_BTN_DRIGHT; break;
        case 4: out->buttons |= SW_BTN_DDOWN; break;
        case 5: out->buttons |= SW_BTN_DDOWN | SW_BTN_DLEFT; break;
        case 6: out->buttons |= SW_BTN_DLEFT; break;
        case 7: out->buttons |= SW_BTN_DUP | SW_BTN_DLEFT; break;
        default: break;
        }

        out->lx = sw_clamp_axis((int)((uint16_t)buf[4] | ((uint16_t)buf[5] << 8)) - 32768);
        out->ly = sw_clamp_axis((int)((uint16_t)buf[6] | ((uint16_t)buf[7] << 8)) - 32768);
        out->rx = sw_clamp_axis((int)((uint16_t)buf[8] | ((uint16_t)buf[9] << 8)) - 32768);
        out->ry = sw_clamp_axis((int)((uint16_t)buf[10] | ((uint16_t)buf[11] << 8)) - 32768);
        return 1;
    }

    return 0;
}

#if defined(_WIN32) && !defined(SWITCH_PAD_PORTABLE_ONLY)
/* Maps Switch Pro physical button positions to XInput so south/east/west/north match Xbox & PlayStation layout. */
static inline void switch_to_xinput(const SwitchPadState *st, XINPUT_STATE *xi, DWORD packet)
{
    WORD w = 0;
    ZeroMemory(xi, sizeof(*xi));
    xi->dwPacketNumber = packet;
    if (st->buttons & SW_BTN_B)     w |= XINPUT_GAMEPAD_A;              /* South */
    if (st->buttons & SW_BTN_A)     w |= XINPUT_GAMEPAD_B;              /* East */
    if (st->buttons & SW_BTN_Y)     w |= XINPUT_GAMEPAD_X;              /* West */
    if (st->buttons & SW_BTN_X)     w |= XINPUT_GAMEPAD_Y;              /* North */
    if (st->buttons & SW_BTN_L)     w |= XINPUT_GAMEPAD_LEFT_SHOULDER;
    if (st->buttons & SW_BTN_R)     w |= XINPUT_GAMEPAD_RIGHT_SHOULDER;
    if (st->buttons & SW_BTN_MINUS) w |= XINPUT_GAMEPAD_BACK;
    if (st->buttons & SW_BTN_PLUS)  w |= XINPUT_GAMEPAD_START;
    if (st->buttons & SW_BTN_L3)    w |= XINPUT_GAMEPAD_LEFT_THUMB;
    if (st->buttons & SW_BTN_R3)    w |= XINPUT_GAMEPAD_RIGHT_THUMB;
    if (st->buttons & SW_BTN_DUP)   w |= XINPUT_GAMEPAD_DPAD_UP;
    if (st->buttons & SW_BTN_DDOWN) w |= XINPUT_GAMEPAD_DPAD_DOWN;
    if (st->buttons & SW_BTN_DLEFT) w |= XINPUT_GAMEPAD_DPAD_LEFT;
    if (st->buttons & SW_BTN_DRIGHT)w |= XINPUT_GAMEPAD_DPAD_RIGHT;

    xi->Gamepad.wButtons = w;
    xi->Gamepad.bLeftTrigger  = (st->buttons & SW_BTN_ZL) ? 255 : 0;
    xi->Gamepad.bRightTrigger = (st->buttons & SW_BTN_ZR) ? 255 : 0;
    /* XInput Y axis is positive upward. */
    xi->Gamepad.sThumbLX = (SHORT)st->lx;
    xi->Gamepad.sThumbLY = (SHORT)(-st->ly);
    xi->Gamepad.sThumbRX = (SHORT)st->rx;
    xi->Gamepad.sThumbRY = (SHORT)(-st->ry);
}

/* Windows HID background reader for Switch Pro Controller (reuses setupapi/hid helpers from Win32). */
#include <setupapi.h>
#include <hidsdi.h>
#include <hidpi.h>

static CRITICAL_SECTION switch_pad_lock;
static volatile LONG switch_pad_lock_init;
static volatile LONG switch_pad_started;
static volatile LONG switch_pad_stop;
static volatile LONG switch_pad_connected;
static volatile LONG switch_pad_packet;
static volatile LONG switch_pad_last_ms;
#define SWITCH_STALE_MS 2500u
static volatile LONG switch_motion_seen;
static SwitchPadState switch_pad_latest;
static GyroMotion switch_motion;
static char switch_pad_name[64];

static void switch_send_subcmd(HANDLE h, uint8_t pkt_num, uint8_t subcmd, uint8_t arg)
{
    uint8_t out[49];
    DWORD wrote = 0;
    ZeroMemory(out, sizeof(out));
    out[0] = 0x01; /* Output report: rumble + subcommand */
    out[1] = pkt_num & 0x0Fu;
    out[2] = 0x00; out[3] = 0x01; out[4] = 0x40; out[5] = 0x40;
    out[6] = 0x00; out[7] = 0x01; out[8] = 0x40; out[9] = 0x40;
    out[10] = subcmd;
    out[11] = arg;
    WriteFile(h, out, sizeof(out), &wrote, NULL);
}

static HANDLE switch_open_device(int *is_bt, const char **out_name)
{
    GUID hid_guid;
    HDEVINFO info;
    DWORD idx;
    HidD_GetHidGuid(&hid_guid);
    info = SetupDiGetClassDevsA(&hid_guid, NULL, NULL, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
    if (info == INVALID_HANDLE_VALUE)
        return INVALID_HANDLE_VALUE;
    for (idx = 0; idx < 64; idx++) {
        SP_DEVICE_INTERFACE_DATA ifd;
        DWORD need = 0;
        ifd.cbSize = sizeof(ifd);
        if (!SetupDiEnumDeviceInterfaces(info, NULL, &hid_guid, idx, &ifd))
            break;
        SetupDiGetDeviceInterfaceDetailA(info, &ifd, NULL, 0, &need, NULL);
        if (!need || need > 2048)
            continue;
        {
            uint8_t raw[2048];
            PSP_DEVICE_INTERFACE_DETAIL_DATA_A det = (PSP_DEVICE_INTERFACE_DETAIL_DATA_A)raw;
            det->cbSize = sizeof(*det);
            if (!SetupDiGetDeviceInterfaceDetailA(info, &ifd, det, need, NULL, NULL))
                continue;
            if (!switch_is_device_path(det->DevicePath))
                continue;
            {
                HANDLE h = CreateFileA(det->DevicePath, GENERIC_READ | GENERIC_WRITE,
                                       FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_EXISTING,
                                       FILE_ATTRIBUTE_NORMAL, NULL);
                if (h != INVALID_HANDLE_VALUE) {
                    HIDD_ATTRIBUTES attr;
                    attr.Size = sizeof(attr);
                    if (!HidD_GetAttributes(h, &attr) || attr.VendorID != SWITCH_VID || !switch_is_known_pid(attr.ProductID)) {
                        CloseHandle(h);
                        continue;
                    }
                    {
                        PHIDP_PREPARSED_DATA pp = NULL;
                        HIDP_CAPS caps;
                        if (!HidD_GetPreparsedData(h, &pp) || !pp) {
                            CloseHandle(h);
                            continue;
                        }
                        if (HidP_GetCaps(pp, &caps) != HIDP_STATUS_SUCCESS ||
                            !switch_is_gamepad_usage(caps.UsagePage, caps.Usage)) {
                            HidD_FreePreparsedData(pp);
                            CloseHandle(h);
                            continue;
                        }
                        HidD_FreePreparsedData(pp);
                    }
                    if (is_bt)
                        *is_bt = switch_is_bluetooth_path(det->DevicePath);
                    if (out_name)
                        *out_name = switch_device_base_name(det->DevicePath);
                    SetupDiDestroyDeviceInfoList(info);
                    return h;
                }
            }
        }
    }
    SetupDiDestroyDeviceInfoList(info);
    return INVALID_HANDLE_VALUE;
}

static DWORD WINAPI switch_pad_thread(LPVOID param)
{
    uint8_t pkt = 0;
    (void)param;
    while (!InterlockedCompareExchange(&switch_pad_stop, 0, 0)) {
        int is_bt = 0;
        const char *base_name = "Switch Pro";
        HANDLE h = switch_open_device(&is_bt, &base_name);
        if (h == INVALID_HANDLE_VALUE) {
            Sleep(1000);
            continue;
        }
        /* Switch into standard full input report mode (0x30) and enable the 6-axis IMU. */
        switch_send_subcmd(h, pkt++, 0x40, 0x01); /* enable IMU */
        Sleep(20);
        switch_send_subcmd(h, pkt++, 0x03, 0x30); /* full 60Hz input reports */
        EnterCriticalSection(&switch_pad_lock);
        snprintf(switch_pad_name, sizeof(switch_pad_name), "%s (%s)", base_name, is_bt ? "Bluetooth" : "USB");
        ZeroMemory(&switch_motion, sizeof(switch_motion));
        LeaveCriticalSection(&switch_pad_lock);
        InterlockedExchange(&switch_motion_seen, 0);
        InterlockedExchange(&switch_pad_last_ms, (LONG)GetTickCount());
        InterlockedExchange(&switch_pad_connected, 1);

        {
            uint8_t buf[64];
            DWORD got = 0, last_ms = GetTickCount();
            while (!InterlockedCompareExchange(&switch_pad_stop, 0, 0)) {
                if (!ReadFile(h, buf, sizeof(buf), &got, NULL) || got == 0)
                    break;
                SwitchPadState st;
                if (switch_parse_report(buf, (size_t)got, &st)) {
                    DWORD now = GetTickCount();
                    double dt = (double)(now - last_ms) / 1000.0;
                    last_ms = now;
                    if (dt < 0.0 || dt > 0.2)
                        dt = 0.016;
                    EnterCriticalSection(&switch_pad_lock);
                    switch_pad_latest = st;
                    if (st.motion_valid) {
                        /* Switch Pro gyro is ~16.4 counts/dps (same as gyro_motion.h); accel is ~4096/g so double to match 8192/g. */
                        int sw_accel[3] = { st.accel[0] * 2, st.accel[1] * 2, st.accel[2] * 2 };
                        gyro_motion_update(&switch_motion, st.gyro, sw_accel, dt);
                    }
                    LeaveCriticalSection(&switch_pad_lock);
                    if (st.motion_valid)
                        InterlockedExchange(&switch_motion_seen, 1);
                    InterlockedExchange(&switch_pad_last_ms, (LONG)now);
                    InterlockedIncrement(&switch_pad_packet);
                }
            }
        }
        CloseHandle(h);
        InterlockedExchange(&switch_pad_connected, 0);
        InterlockedExchange(&switch_motion_seen, 0);
        Sleep(250);
    }
    return 0;
}

static void switch_pad_init(void)
{
    if (!InterlockedCompareExchange(&switch_pad_lock_init, 1, 0))
        InitializeCriticalSection(&switch_pad_lock);
    if (!InterlockedCompareExchange(&switch_pad_started, 1, 0)) {
        HANDLE th = CreateThread(NULL, 0, switch_pad_thread, NULL, 0, NULL);
        if (th) CloseHandle(th);
    }
}

static int switch_pad_is_fresh(void)
{
    DWORD last;
    if (!InterlockedCompareExchange(&switch_pad_connected, 0, 0))
        return 0;
    last = (DWORD)InterlockedCompareExchange(&switch_pad_last_ms, 0, 0);
    if ((DWORD)(GetTickCount() - last) > SWITCH_STALE_MS)
        return 0;
    return 1;
}

static int switch_pad_take_motion(double *yaw_deg, double *pitch_deg, double *roll_deg)
{
    if (!switch_pad_is_fresh() ||
        !InterlockedCompareExchange(&switch_pad_lock_init, 0, 0) ||
        !InterlockedCompareExchange(&switch_motion_seen, 0, 0))
        return 0;
    EnterCriticalSection(&switch_pad_lock);
    gyro_motion_take(&switch_motion, yaw_deg, pitch_deg);
    if (roll_deg) *roll_deg = switch_motion.have_roll ? switch_motion.roll_deg : 0.0;
    LeaveCriticalSection(&switch_pad_lock);
    return 1;
}

static DWORD switch_pad_poll(XINPUT_STATE *state)
{
    SwitchPadState st;
    if (!state || !switch_pad_is_fresh())
        return ERROR_DEVICE_NOT_CONNECTED;
    EnterCriticalSection(&switch_pad_lock);
    st = switch_pad_latest;
    LeaveCriticalSection(&switch_pad_lock);
    switch_to_xinput(&st, state, (DWORD)InterlockedCompareExchange(&switch_pad_packet, 0, 0));
    return ERROR_SUCCESS;
}
#endif
