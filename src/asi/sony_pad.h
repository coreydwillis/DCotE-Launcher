/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room DualShock 4 / DualSense HID report parser and device matcher (USB and Bluetooth). */
#pragma once
#include <stdint.h>
#include <string.h>
#include "gyro_motion.h"
#include "touchpad_buttons.h"

typedef struct {
    int lx, ly, rx, ry;   /* -127..127 (up is negative, matching HID) */
    int lt, rt;           /* 0..255 */
    uint8_t dpad;         /* 0..7 clockwise from N, 8+ = neutral */
    uint32_t buttons;     /* bit 0..3=Square/Cross/Circle/Triangle, 4..11=L1/R1/L2/R2/Share/Options/L3/R3, 12..13=PS/Touch */
    int touch_active;     /* 1 when finger 0 is contacting the touchpad */
    int touch_id;         /* 7-bit contact ID for delta tracking across lifts */
    int touch_x, touch_y; /* 12-bit touchpad coordinates (0..1919 x 0..941/1079) */
    int motion_valid;     /* 1 when this report carried gyro and accelerometer data (see gyro_motion.h) */
    int gyro[3], accel[3];
} SonyPadState;

/* Standard button bit positions in SonyPadState.buttons */
#define SONY_BTN_SQUARE   (1u << 0)
#define SONY_BTN_CROSS    (1u << 1)
#define SONY_BTN_CIRCLE   (1u << 2)
#define SONY_BTN_TRIANGLE (1u << 3)
#define SONY_BTN_L1       (1u << 4)
#define SONY_BTN_R1       (1u << 5)
#define SONY_BTN_L2       (1u << 6)
#define SONY_BTN_R2       (1u << 7)
#define SONY_BTN_SHARE    (1u << 8)
#define SONY_BTN_OPTIONS  (1u << 9)
#define SONY_BTN_L3       (1u << 10)
#define SONY_BTN_R3       (1u << 11)
#define SONY_BTN_PS       (1u << 12)
#define SONY_BTN_TOUCH    (1u << 13)

static inline int sony_axis_norm(uint8_t v)
{
    int centered = (int)v - 128;
    return centered == -128 ? -127 : centered;
}

static inline char sony_tolower_ascii(char c)
{
    return (c >= 'A' && c <= 'Z') ? (char)(c + ('a' - 'A')) : c;
}

static inline int sony_contains_ci(const char *haystack, const char *needle)
{
    size_t i, j;
    if (!haystack || !needle || !needle[0])
        return 0;
    for (i = 0; haystack[i]; i++) {
        for (j = 0; needle[j]; j++) {
            if (!haystack[i + j] ||
                sony_tolower_ascii(haystack[i + j]) != sony_tolower_ascii(needle[j]))
                break;
        }
        if (!needle[j])
            return 1;
    }
    return 0;
}

static inline int sony_is_bluetooth_path(const char *path)
{
    if (!path)
        return 0;
    return sony_contains_ci(path, "vid&0002054c") ||
           sony_contains_ci(path, "bth") ||
           sony_contains_ci(path, "{00001124-0000-1000-8000-00805f9b34fb}");
}

/* Matches both USB (vid_054c) and native Windows Bluetooth (vid&0002054c) paths. */
static inline int sony_is_device_path(const char *path)
{
    if (!path || !sony_contains_ci(path, "054c"))
        return 0;
    return sony_contains_ci(path, "05c4") ||
           sony_contains_ci(path, "09cc") ||
           sony_contains_ci(path, "0ba0") ||
           sony_contains_ci(path, "0ce6") ||
           sony_contains_ci(path, "0df2");
}

static inline int sony_is_dualsense_path(const char *path)
{
    return path && (sony_contains_ci(path, "0ce6") || sony_contains_ci(path, "0df2"));
}

static inline const char *sony_controller_name(const char *path)
{
    int bt = sony_is_bluetooth_path(path);
    if (!path)
        return "PlayStation Controller";
    if (sony_contains_ci(path, "0df2"))
        return bt ? "DualSense Edge (Bluetooth)" : "DualSense Edge (USB)";
    if (sony_contains_ci(path, "0ce6"))
        return bt ? "DualSense (Bluetooth)" : "DualSense (USB)";
    if (sony_contains_ci(path, "09cc"))
        return bt ? "DualShock 4 v2 (Bluetooth)" : "DualShock 4 v2 (USB)";
    if (sony_contains_ci(path, "05c4"))
        return bt ? "DualShock 4 v1 (Bluetooth)" : "DualShock 4 v1 (USB)";
    if (sony_contains_ci(path, "0ba0"))
        return "DualShock 4 (Wireless Adapter)";
    return bt ? "PlayStation Controller (Bluetooth)" : "PlayStation Controller (USB)";
}

static inline uint32_t sony_pack_buttons(uint8_t b0, uint8_t b1, uint8_t b2)
{
    uint32_t out = 0;
    out |= (uint32_t)((b0 >> 4) & 0x0F);        /* Square, Cross, Circle, Triangle */
    out |= (uint32_t)b1 << 4;                   /* L1, R1, L2, R2, Share/Create, Options, L3, R3 */
    out |= (uint32_t)(b2 & 0x03) << 12;         /* PS, Touchpad */
    return out;
}

/* Decodes one 4-byte Sony capacitive touchpad finger record (DS4 and DualSense).
 * Byte 0 bit 7 is 0 when active, 1 when inactive; bits 0..6 are contact ID.
 * Bytes 1..3 pack 12-bit X (low byte + low nibble) and 12-bit Y (high nibble + high byte). */
static inline void sony_decode_touch(const uint8_t *tp, int *active, int *id, int *x, int *y)
{
    if (!tp)
        return;
    *active = (tp[0] & 0x80) == 0 ? 1 : 0;
    *id = (int)(tp[0] & 0x7F);
    *x = (int)tp[1] | ((int)(tp[2] & 0x0F) << 8);
    *y = ((int)(tp[2] >> 4) & 0x0F) | ((int)tp[3] << 4);
}

static inline int sony_parse_ds4_ex(const uint8_t *buf, int len, int is_bt, SonyPadState *out)
{
    const uint8_t *p = NULL;
    int hdr = 0;
    if (!buf || !out || len < 10)
        return 0;
    if (buf[0] == 0x01 && len >= 10) {
        p = buf + 1;
        hdr = 1;
    } else if (buf[0] == 0x11 && len >= 12) {
        p = buf + 3;
        hdr = 3;
    } else {
        return 0;
    }
    memset(out, 0, sizeof(*out));
    out->lx = sony_axis_norm(p[0]);
    out->ly = sony_axis_norm(p[1]);
    out->rx = sony_axis_norm(p[2]);
    out->ry = sony_axis_norm(p[3]);
    out->dpad = (uint8_t)(p[4] & 0x0F);
    out->buttons = sony_pack_buttons(p[4], p[5], p[6]);
    out->lt = p[7];
    out->rt = p[8];
    /* DS4 finger 0 starts at p[34] (USB 0x01 buf[35], BT extended 0x11 buf[37]).
     * BT basic 0x01 reports are 10 bytes zero-padded to InputReportByteLength and carry no touch data. */
    if ((!is_bt || buf[0] == 0x11) && len >= hdr + 38)
        sony_decode_touch(p + 34, &out->touch_active, &out->touch_id, &out->touch_x, &out->touch_y);
    out->motion_valid = gyro_parse_ds4(buf, len, is_bt, out->gyro, out->accel);
    return 1;
}

static inline int sony_parse_ds4(const uint8_t *buf, int len, SonyPadState *out)
{
    return sony_parse_ds4_ex(buf, len, 0, out);
}

static inline int sony_parse_dualsense_ex(const uint8_t *buf, int len, int is_bt, SonyPadState *out)
{
    const uint8_t *p = NULL;
    int hdr = 0;
    if (!buf || !out || len < 10)
        return 0;
    if (buf[0] == 0x01 && len >= 10) {
        p = buf + 1;
        hdr = 1;
        if (is_bt || len == 10) {
            /* DualSense over Bluetooth basic HID report 0x01 uses DS4 button/trigger offsets. */
            memset(out, 0, sizeof(*out));
            out->lx = sony_axis_norm(p[0]);
            out->ly = sony_axis_norm(p[1]);
            out->rx = sony_axis_norm(p[2]);
            out->ry = sony_axis_norm(p[3]);
            out->dpad = (uint8_t)(p[4] & 0x0F);
            out->buttons = sony_pack_buttons(p[4], p[5], p[6]);
            out->lt = p[7];
            out->rt = p[8];
            return 1;
        }
        if (len < 11)
            return 0;
    } else if (buf[0] == 0x31 && len >= 12) {
        p = buf + 2;
        hdr = 2;
    } else {
        return 0;
    }
    memset(out, 0, sizeof(*out));
    out->lx = sony_axis_norm(p[0]);
    out->ly = sony_axis_norm(p[1]);
    out->rx = sony_axis_norm(p[2]);
    out->ry = sony_axis_norm(p[3]);
    out->lt = p[4];
    out->rt = p[5];
    out->dpad = (uint8_t)(p[7] & 0x0F);
    out->buttons = sony_pack_buttons(p[7], p[8], p[9]);
    /* DualSense finger 0 starts at p[32] (USB buf[33], BT buf[34]). */
    if (len >= hdr + 36)
        sony_decode_touch(p + 32, &out->touch_active, &out->touch_id, &out->touch_x, &out->touch_y);
    out->motion_valid = gyro_parse_dualsense(buf, len, is_bt, out->gyro, out->accel);
    return 1;
}

static inline int sony_parse_dualsense(const uint8_t *buf, int len, SonyPadState *out)
{
    return sony_parse_dualsense_ex(buf, len, 0, out);
}

#ifdef _WIN32
#include <setupapi.h>

typedef void (WINAPI *SonyHidGuid_t)(GUID *guid);
typedef HDEVINFO (WINAPI *SonyGetClassDevsA_t)(const GUID *, PCSTR, HWND, DWORD);
typedef BOOL (WINAPI *SonyEnumInterfaces_t)(HDEVINFO, PSP_DEVINFO_DATA, const GUID *, DWORD, PSP_DEVICE_INTERFACE_DATA);
typedef BOOL (WINAPI *SonyGetInterfaceDetailA_t)(HDEVINFO, PSP_DEVICE_INTERFACE_DATA, PSP_DEVICE_INTERFACE_DETAIL_DATA_A, DWORD, PDWORD, PSP_DEVINFO_DATA);
typedef BOOL (WINAPI *SonyDestroyDevInfo_t)(HDEVINFO);

static CRITICAL_SECTION sony_pad_lock;
static volatile LONG sony_pad_lock_init;
static volatile LONG sony_pad_connected;
static volatile LONG sony_pad_packet;
static volatile LONG sony_pad_stop;
static HANDLE sony_pad_thread;
static SonyPadState sony_pad_latest;
static char sony_pad_name[64];
static int sony_touch_prev_active;
static int sony_touch_prev_id;
static int sony_touch_prev_x;
static int sony_touch_prev_y;
static LONG sony_touch_dx;
static LONG sony_touch_dy;
static int sony_touch_click;
static TouchpadButtons sony_touch_buttons;
static volatile LONG sony_touch_mask; /* XINPUT_GAMEPAD_* bits a held touchpad half gives (touchpad buttons mode) */
static GyroMotion sony_motion;
static LARGE_INTEGER sony_motion_prev;
static volatile LONG sony_motion_seen; /* 1 once this pad has sent motion data */

static void sony_motion_update(const SonyPadState *st)
{
    LARGE_INTEGER now, freq;
    if (!st->motion_valid)
        return;
    QueryPerformanceCounter(&now);
    QueryPerformanceFrequency(&freq);
    if (sony_motion_prev.QuadPart != 0 && freq.QuadPart > 0)
        gyro_motion_update(&sony_motion, st->gyro, st->accel, (double)(now.QuadPart - sony_motion_prev.QuadPart) / (double)freq.QuadPart);
    sony_motion_prev = now;
    if (!sony_motion_seen) {
        InterlockedExchange(&sony_motion_seen, 1);
        pad_log("sony_pad: motion sensors available (gyro=%d,%d,%d accel=%d,%d,%d)",
                st->gyro[0], st->gyro[1], st->gyro[2], st->accel[0], st->accel[1], st->accel[2]);
    }
}

static void sony_touch_update(const SonyPadState *st)
{
    if (st->touch_active) {
        if (sony_touch_prev_active && sony_touch_prev_id == st->touch_id) {
            int dx = st->touch_x - sony_touch_prev_x;
            int dy = st->touch_y - sony_touch_prev_y;
            if (dx >= -400 && dx <= 400 && dy >= -400 && dy <= 400) {
                sony_touch_dx += dx;
                sony_touch_dy += dy;
            }
        }
        sony_touch_prev_active = 1;
        sony_touch_prev_id = st->touch_id;
        sony_touch_prev_x = st->touch_x;
        sony_touch_prev_y = st->touch_y;
    } else {
        sony_touch_prev_active = 0;
    }
    sony_touch_click = (st->buttons & SONY_BTN_TOUCH) ? 1 : 0;
    if (cfg.pad_touchpad == 1) {
        int side = touchpad_buttons_update(&sony_touch_buttons, sony_touch_click, st->touch_active, st->touch_x);
        InterlockedExchange(&sony_touch_mask, (LONG)touchpad_side_mask(side, cfg.pad_touchpad_left, cfg.pad_touchpad_right));
    } else {
        touchpad_buttons_reset(&sony_touch_buttons);
        InterlockedExchange(&sony_touch_mask, 0);
    }
}

static short sony_to_xinput_axis(int v, int invert)
{
    int s = invert ? -v : v;
    int scaled = s * 258;
    if (scaled > 32767) return 32767;
    if (scaled < -32767) return -32767;
    return (short)scaled;
}

static void sony_to_xinput(const SonyPadState *in, XINPUT_STATE *out, DWORD packet)
{
    WORD b = 0;
    memset(out, 0, sizeof(*out));
    out->dwPacketNumber = packet;
    switch (in->dpad) {
        case 0: b |= XINPUT_GAMEPAD_DPAD_UP; break;
        case 1: b |= XINPUT_GAMEPAD_DPAD_UP | XINPUT_GAMEPAD_DPAD_RIGHT; break;
        case 2: b |= XINPUT_GAMEPAD_DPAD_RIGHT; break;
        case 3: b |= XINPUT_GAMEPAD_DPAD_DOWN | XINPUT_GAMEPAD_DPAD_RIGHT; break;
        case 4: b |= XINPUT_GAMEPAD_DPAD_DOWN; break;
        case 5: b |= XINPUT_GAMEPAD_DPAD_DOWN | XINPUT_GAMEPAD_DPAD_LEFT; break;
        case 6: b |= XINPUT_GAMEPAD_DPAD_LEFT; break;
        case 7: b |= XINPUT_GAMEPAD_DPAD_UP | XINPUT_GAMEPAD_DPAD_LEFT; break;
        default: break;
    }
    if (in->buttons & SONY_BTN_CROSS)    b |= XINPUT_GAMEPAD_A;
    if (in->buttons & SONY_BTN_CIRCLE)   b |= XINPUT_GAMEPAD_B;
    if (in->buttons & SONY_BTN_SQUARE)   b |= XINPUT_GAMEPAD_X;
    if (in->buttons & SONY_BTN_TRIANGLE) b |= XINPUT_GAMEPAD_Y;
    if (in->buttons & SONY_BTN_L1)       b |= XINPUT_GAMEPAD_LEFT_SHOULDER;
    if (in->buttons & SONY_BTN_R1)       b |= XINPUT_GAMEPAD_RIGHT_SHOULDER;
    if (in->buttons & SONY_BTN_SHARE)    b |= XINPUT_GAMEPAD_BACK;
    if (in->buttons & SONY_BTN_OPTIONS)  b |= XINPUT_GAMEPAD_START;
    if (in->buttons & SONY_BTN_L3)       b |= XINPUT_GAMEPAD_LEFT_THUMB;
    if (in->buttons & SONY_BTN_R3)       b |= XINPUT_GAMEPAD_RIGHT_THUMB;
    b |= (WORD)InterlockedCompareExchange(&sony_touch_mask, 0, 0);
    out->Gamepad.wButtons = b;
    out->Gamepad.bLeftTrigger = (BYTE)(in->lt > 255 ? 255 : (in->lt < 0 ? 0 : in->lt));
    out->Gamepad.bRightTrigger = (BYTE)(in->rt > 255 ? 255 : (in->rt < 0 ? 0 : in->rt));
    out->Gamepad.sThumbLX = sony_to_xinput_axis(in->lx, 0);
    out->Gamepad.sThumbLY = sony_to_xinput_axis(in->ly, 1);
    out->Gamepad.sThumbRX = sony_to_xinput_axis(in->rx, 0);
    out->Gamepad.sThumbRY = sony_to_xinput_axis(in->ry, 1);
}

typedef BOOLEAN (WINAPI *SonyGetPreparsed_t)(HANDLE, void **);
typedef BOOLEAN (WINAPI *SonyFreePreparsed_t)(void *);
typedef LONG (WINAPI *SonyGetCaps_t)(void *, void *);

static HANDLE sony_open_first(char *out_path, size_t out_path_sz, int *out_dualsense, DWORD *out_input_len)
{
    static int resolved;
    static SonyHidGuid_t get_guid;
    static SonyGetPreparsed_t get_preparsed;
    static SonyFreePreparsed_t free_preparsed;
    static SonyGetCaps_t get_caps;
    static SonyGetClassDevsA_t get_devs;
    static SonyEnumInterfaces_t enum_if;
    static SonyGetInterfaceDetailA_t get_detail;
    static SonyDestroyDevInfo_t destroy_devs;
    if (!resolved) {
        HMODULE hid = LoadLibraryA("hid.dll");
        HMODULE hidparse = LoadLibraryA("hidparse.dll");
        HMODULE setup = LoadLibraryA("setupapi.dll");
        if (hid) {
            get_guid = (SonyHidGuid_t)GetProcAddress(hid, "HidD_GetHidGuid");
            get_preparsed = (SonyGetPreparsed_t)GetProcAddress(hid, "HidD_GetPreparsedData");
            free_preparsed = (SonyFreePreparsed_t)GetProcAddress(hid, "HidD_FreePreparsedData");
        }
        if (hidparse)
            get_caps = (SonyGetCaps_t)GetProcAddress(hidparse, "HidP_GetCaps");
        if (setup) {
            get_devs = (SonyGetClassDevsA_t)GetProcAddress(setup, "SetupDiGetClassDevsA");
            enum_if = (SonyEnumInterfaces_t)GetProcAddress(setup, "SetupDiEnumDeviceInterfaces");
            get_detail = (SonyGetInterfaceDetailA_t)GetProcAddress(setup, "SetupDiGetDeviceInterfaceDetailA");
            destroy_devs = (SonyDestroyDevInfo_t)GetProcAddress(setup, "SetupDiDestroyDeviceInfoList");
        }
        resolved = 1;
    }
    if (!get_guid || !get_devs || !enum_if || !get_detail || !destroy_devs)
        return INVALID_HANDLE_VALUE;

    GUID guid;
    get_guid(&guid);
    HDEVINFO devs = get_devs(&guid, NULL, NULL, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
    if (devs == INVALID_HANDLE_VALUE)
        return INVALID_HANDLE_VALUE;

    HANDLE result = INVALID_HANDLE_VALUE;
    HANDLE fallback = INVALID_HANDLE_VALUE;
    char fallback_path[MAX_PATH] = "";
    DWORD fallback_input_len = 0;
    SP_DEVICE_INTERFACE_DATA ifdata;
    memset(&ifdata, 0, sizeof(ifdata));
    ifdata.cbSize = sizeof(ifdata);
    for (DWORD i = 0; enum_if(devs, NULL, &guid, i, &ifdata); i++) {
        DWORD needed = 0;
        get_detail(devs, &ifdata, NULL, 0, &needed, NULL);
        if (needed == 0 || needed > 2048)
            continue;
        BYTE buf[2048];
        PSP_DEVICE_INTERFACE_DETAIL_DATA_A detail = (PSP_DEVICE_INTERFACE_DETAIL_DATA_A)buf;
        detail->cbSize = sizeof(SP_DEVICE_INTERFACE_DETAIL_DATA_A);
        if (!get_detail(devs, &ifdata, detail, needed, NULL, NULL))
            continue;
        if (!sony_is_device_path(detail->DevicePath))
            continue;
        HANDLE h = CreateFileA(detail->DevicePath, GENERIC_READ | GENERIC_WRITE,
                               FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, NULL);
        if (h == INVALID_HANDLE_VALUE)
            h = CreateFileA(detail->DevicePath, GENERIC_READ,
                            FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, NULL);
        if (h == INVALID_HANDLE_VALUE)
            continue;
        int is_gamepad = 0;
        DWORD input_len = 0;
        if (get_preparsed && free_preparsed && get_caps) {
            void *ppd = NULL;
            if (get_preparsed(h, &ppd) && ppd) {
                USHORT caps[32];
                memset(caps, 0, sizeof(caps));
                if (get_caps(ppd, caps) == 0x00110000L /* HIDP_STATUS_SUCCESS */) {
                    input_len = caps[2]; /* HIDP_CAPS.InputReportByteLength */
                    if (caps[1] == 0x01 /* UsagePage: Generic Desktop */ &&
                        (caps[0] == 0x05 /* Game Pad */ || caps[0] == 0x04 /* Joystick */))
                        is_gamepad = 1;
                }
                free_preparsed(ppd);
            }
        }
        if (is_gamepad || !get_preparsed || !get_caps) {
            if (out_path && out_path_sz > 0)
                snprintf(out_path, out_path_sz, "%s", detail->DevicePath);
            if (out_dualsense)
                *out_dualsense = sony_is_dualsense_path(detail->DevicePath);
            if (out_input_len)
                *out_input_len = input_len;
            result = h;
            break;
        }
        if (fallback == INVALID_HANDLE_VALUE) {
            fallback = h;
            fallback_input_len = input_len;
            snprintf(fallback_path, sizeof(fallback_path), "%s", detail->DevicePath);
        } else {
            CloseHandle(h);
        }
    }
    if (result == INVALID_HANDLE_VALUE && fallback != INVALID_HANDLE_VALUE) {
        if (out_path && out_path_sz > 0)
            snprintf(out_path, out_path_sz, "%s", fallback_path);
        if (out_dualsense)
            *out_dualsense = sony_is_dualsense_path(fallback_path);
        if (out_input_len)
            *out_input_len = fallback_input_len;
        result = fallback;
    } else if (fallback != INVALID_HANDLE_VALUE && fallback != result) {
        CloseHandle(fallback);
    }
    destroy_devs(devs);
    return result;
}

static void sony_reset_latest(void)
{
    memset(&sony_pad_latest, 0, sizeof(sony_pad_latest));
    sony_pad_latest.dpad = 8; /* Neutral (0..7 are compass directions; 0 is UP!) */
    sony_touch_prev_active = 0;
    sony_touch_dx = 0;
    sony_touch_dy = 0;
    sony_touch_click = 0;
    touchpad_buttons_reset(&sony_touch_buttons);
    InterlockedExchange(&sony_touch_mask, 0);
    gyro_motion_reset(&sony_motion);
    sony_motion_prev.QuadPart = 0;
    InterlockedExchange(&sony_motion_seen, 0);
}

typedef BOOLEAN (WINAPI *SonyGetFeature_t)(HANDLE, PVOID, ULONG);

static void sony_enable_bt_extended(HANDLE h, int is_ds, const char *name)
{
    static int resolved;
    static SonyGetFeature_t get_feature;
    if (!resolved) {
        HMODULE hid = LoadLibraryA("hid.dll");
        if (hid)
            get_feature = (SonyGetFeature_t)GetProcAddress(hid, "HidD_GetFeature");
        resolved = 1;
    }
    if (!get_feature)
        return;
    BYTE feat[64];
    memset(feat, 0, sizeof(feat));
    /* Reading calibration feature report 0x02 (DS4) or 0x05 (DualSense) switches
     * Bluetooth controllers from basic 0x01 mode into extended 0x11/0x31 mode with touchpad. */
    feat[0] = is_ds ? 0x05 : 0x02;
    ULONG len = is_ds ? 41 : 37;
    BOOLEAN ok = get_feature(h, feat, len);
    pad_log("sony_pad: HidD_GetFeature(0x%02X, len=%lu) on %s -> %d",
            (unsigned)feat[0], (unsigned long)len, name, ok ? 1 : 0);
}

static DWORD WINAPI sony_pad_reader(LPVOID param)
{
    (void)param;
    HANDLE ev = CreateEventA(NULL, TRUE, FALSE, NULL);
    while (!InterlockedCompareExchange(&sony_pad_stop, 0, 0)) {
        char path[MAX_PATH] = "";
        int is_ds = 0;
        DWORD input_len = 0;
        HANDLE h = sony_open_first(path, sizeof(path), &is_ds, &input_len);
        if (h == INVALID_HANDLE_VALUE) {
            InterlockedExchange(&sony_pad_connected, 0);
            Sleep(1000);
            continue;
        }
        const char *name = sony_controller_name(path);
        int is_bt = sony_is_bluetooth_path(path);
        EnterCriticalSection(&sony_pad_lock);
        sony_reset_latest();
        snprintf(sony_pad_name, sizeof(sony_pad_name), "%s", name);
        LeaveCriticalSection(&sony_pad_lock);
        if (is_bt)
            sony_enable_bt_extended(h, is_ds, name);
        /* Do NOT mark connected until at least one valid HID report is parsed, so a
         * paired-but-powered-off Bluetooth controller never injects phantom input. */
        BYTE report[1024];
        DWORD read_len = (input_len > 0 && input_len <= sizeof(report)) ? input_len : sizeof(report);
        logm("sony_pad: opened %s (bt=%d, in_len=%lu, read_len=%lu, %s)",
             name, is_bt, (unsigned long)input_len, (unsigned long)read_len, path);
        pad_log("sony_pad: opened %s (bt=%d, in_len=%lu, read_len=%lu, path=%s)",
                name, is_bt, (unsigned long)input_len, (unsigned long)read_len, path);

        int logged_first = 0;
        int announced_connected = 0;
        uint32_t prev_btn = 0;
        uint8_t prev_dpad = 8;
        int prev_lt = 0, prev_rt = 0;
        DWORD last_valid_ms = GetTickCount();
        while (!InterlockedCompareExchange(&sony_pad_stop, 0, 0)) {
            DWORD read = 0;
            OVERLAPPED ov;
            memset(&ov, 0, sizeof(ov));
            ov.hEvent = ev;
            if (ev)
                ResetEvent(ev);
            BOOL ok_io = ReadFile(h, report, read_len, &read, ev ? &ov : NULL);
            if (!ok_io) {
                DWORD err = GetLastError();
                if (err == ERROR_IO_PENDING && ev) {
                    DWORD w = WaitForSingleObject(ev, 2000);
                    if (w == WAIT_TIMEOUT) {
                        CancelIo(h);
                        GetOverlappedResult(h, &ov, &read, TRUE);
                        if (GetTickCount() - last_valid_ms >= 3000) {
                            pad_log("sony_pad: read timeout (>3000ms without reports), closing %s", name);
                            break;
                        }
                        continue;
                    }
                    if (!GetOverlappedResult(h, &ov, &read, FALSE) || read == 0) {
                        DWORD err2 = GetLastError();
                        logm("sony_pad: ReadFile ended (err=%lu, read=%lu)", (unsigned long)err2, (unsigned long)read);
                        pad_log("sony_pad: ReadFile ended (err=%lu, read=%lu)", (unsigned long)err2, (unsigned long)read);
                        break;
                    }
                } else {
                    logm("sony_pad: ReadFile ended (err=%lu, read=%lu)", (unsigned long)err, (unsigned long)read);
                    pad_log("sony_pad: ReadFile ended (err=%lu, read=%lu)", (unsigned long)err, (unsigned long)read);
                    break;
                }
            } else if (read == 0) {
                break;
            }
            SonyPadState st;
            memset(&st, 0, sizeof(st));
            st.dpad = 8;
            int ok = is_ds ? sony_parse_dualsense_ex(report, (int)read, is_bt, &st)
                           : sony_parse_ds4_ex(report, (int)read, is_bt, &st);
            if (!logged_first) {
                logged_first = 1;
                logm("sony_pad: first report id=0x%02X len=%lu parsed=%d",
                     (unsigned)report[0], (unsigned long)read, ok);
                pad_log("sony_pad: first report id=0x%02X len=%lu parsed=%d (lx=%d ly=%d rx=%d ry=%d dpad=%u btn=0x%04X lt=%d rt=%d)",
                        (unsigned)report[0], (unsigned long)read, ok,
                        st.lx, st.ly, st.rx, st.ry, (unsigned)st.dpad, (unsigned)st.buttons, st.lt, st.rt);
            }
            if (ok) {
                last_valid_ms = GetTickCount();
                EnterCriticalSection(&sony_pad_lock);
                sony_pad_latest = st;
                sony_touch_update(&st);
                sony_motion_update(&st);
                LeaveCriticalSection(&sony_pad_lock);
                InterlockedIncrement(&sony_pad_packet);
                if (!announced_connected) {
                    announced_connected = 1;
                    InterlockedExchange(&sony_pad_connected, 1);
                    if (pad_index < 0)
                        pad_index = 0;
                    logm("sony_pad: active %s", name);
                    pad_log("sony_pad: active %s (now reporting to game)", name);
                }
                if (st.buttons != prev_btn || st.dpad != prev_dpad ||
                    abs(st.lt - prev_lt) >= 24 || abs(st.rt - prev_rt) >= 24) {
                    prev_btn = st.buttons;
                    prev_dpad = st.dpad;
                    prev_lt = st.lt;
                    prev_rt = st.rt;
                    pad_log("sony_pad: state id=0x%02X btn=0x%04X dpad=%u L=(%d,%d) R=(%d,%d) trig=(%d,%d) touch=%d",
                            (unsigned)report[0], (unsigned)st.buttons, (unsigned)st.dpad,
                            st.lx, st.ly, st.rx, st.ry, st.lt, st.rt, st.touch_active);
                }
            }
        }
        CloseHandle(h);
        EnterCriticalSection(&sony_pad_lock);
        sony_reset_latest();
        LeaveCriticalSection(&sony_pad_lock);
        InterlockedExchange(&sony_pad_connected, 0);
        if (announced_connected) {
            logm("sony_pad: disconnected %s", name);
            pad_log("sony_pad: disconnected %s", name);
        }
        Sleep(500);
    }
    if (ev)
        CloseHandle(ev);
    return 0;
}

static void sony_pad_init(void)
{
    if (InterlockedCompareExchange(&sony_pad_lock_init, 1, 0) == 0) {
        InitializeCriticalSection(&sony_pad_lock);
        sony_reset_latest();
    }
    if (!sony_pad_thread) {
        InterlockedExchange(&sony_pad_stop, 0);
        sony_pad_thread = CreateThread(NULL, 0, sony_pad_reader, NULL, 0, NULL);
    }
}

static int sony_pad_take_touch(LONG *out_dx, LONG *out_dy, int *out_click)
{
    if (!InterlockedCompareExchange(&sony_pad_connected, 0, 0) ||
        !InterlockedCompareExchange(&sony_pad_lock_init, 0, 0))
        return 0;
    EnterCriticalSection(&sony_pad_lock);
    LONG dx = sony_touch_dx;
    LONG dy = sony_touch_dy;
    int click = sony_touch_click;
    sony_touch_dx = 0;
    sony_touch_dy = 0;
    LeaveCriticalSection(&sony_pad_lock);
    if (out_dx) *out_dx = dx;
    if (out_dy) *out_dy = dy;
    if (out_click) *out_click = click;
    return (dx != 0 || dy != 0 || click != 0) ? 1 : 0;
}

/* Motion since the last call (turn right and look up in degrees, and the sideways tilt). Returns 0 when no pad that
 * has motion sensors (DualShock 4, DualSense) is connected. */
static int sony_pad_take_motion(double *yaw_deg, double *pitch_deg, double *roll_deg)
{
    if (!InterlockedCompareExchange(&sony_pad_connected, 0, 0) ||
        !InterlockedCompareExchange(&sony_pad_lock_init, 0, 0) ||
        !InterlockedCompareExchange(&sony_motion_seen, 0, 0))
        return 0;
    EnterCriticalSection(&sony_pad_lock);
    gyro_motion_take(&sony_motion, yaw_deg, pitch_deg);
    if (roll_deg) *roll_deg = sony_motion.have_roll ? sony_motion.roll_deg : 0.0;
    LeaveCriticalSection(&sony_pad_lock);
    return 1;
}

static DWORD sony_pad_poll(XINPUT_STATE *state)
{
    if (!state || !InterlockedCompareExchange(&sony_pad_connected, 0, 0))
        return ERROR_DEVICE_NOT_CONNECTED;
    SonyPadState st;
    EnterCriticalSection(&sony_pad_lock);
    st = sony_pad_latest;
    LeaveCriticalSection(&sony_pad_lock);
    sony_to_xinput(&st, state, (DWORD)InterlockedCompareExchange(&sony_pad_packet, 0, 0));
    return ERROR_SUCCESS;
}
#endif
