/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room DualShock 4 / DualSense HID report parser (USB and Bluetooth). */
#pragma once
#include <stdint.h>
#include <string.h>

typedef struct {
    int lx, ly, rx, ry;
    int lt, rt;
    uint32_t buttons;
} SonyPadState;

static inline int sony_axis_norm(uint8_t v)
{
    int centered = (int)v - 128;
    return centered == -128 ? -127 : centered;
}

static inline int sony_parse_ds4(const uint8_t *buf, int len, SonyPadState *out)
{
    if (!buf || !out || len < 10) return 0;
    const uint8_t *p = NULL;
    if (buf[0] == 0x01 && len >= 10) p = buf + 1;
    else if (buf[0] == 0x11 && len >= 12) p = buf + 3;
    else return 0;
    memset(out, 0, sizeof(*out));
    out->lx = sony_axis_norm(p[0]);
    out->ly = sony_axis_norm(p[1]);
    out->rx = sony_axis_norm(p[2]);
    out->ry = sony_axis_norm(p[3]);
    out->buttons = (uint32_t)p[4] | ((uint32_t)p[5] << 8) | ((uint32_t)(p[6] & 0x03) << 16);
    out->lt = p[7];
    out->rt = p[8];
    return 1;
}

static inline int sony_parse_dualsense(const uint8_t *buf, int len, SonyPadState *out)
{
    if (!buf || !out || len < 11) return 0;
    const uint8_t *p = NULL;
    if (buf[0] == 0x01 && len >= 11) p = buf + 1;
    else if (buf[0] == 0x31 && len >= 12) p = buf + 2;
    else return 0;
    memset(out, 0, sizeof(*out));
    out->lx = sony_axis_norm(p[0]);
    out->ly = sony_axis_norm(p[1]);
    out->rx = sony_axis_norm(p[2]);
    out->ry = sony_axis_norm(p[3]);
    out->lt = p[4];
    out->rt = p[5];
    out->buttons = (uint32_t)p[7] | ((uint32_t)p[8] << 8) | ((uint32_t)(p[9] & 0x03) << 16);
    return 1;
}
