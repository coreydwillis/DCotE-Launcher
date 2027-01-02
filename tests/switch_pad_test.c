/* MIT License - Copyright (c) 2026 Corey Willis
 * Portable unit tests for Nintendo Switch Pro Controller HID parsing (src/asi/switch_pad.h). */
#include <assert.h>
#include <stdio.h>
#include <string.h>

#define SWITCH_PAD_PORTABLE_ONLY
#include "../src/asi/switch_pad.h"

static void pack_stick12(uint8_t *dst, int x, int y)
{
    dst[0] = (uint8_t)(x & 0xFF);
    dst[1] = (uint8_t)(((x >> 8) & 0x0F) | ((y & 0x0F) << 4));
    dst[2] = (uint8_t)((y >> 4) & 0xFF);
}

static void test_device_match(void)
{
    assert(switch_is_device_path("\\\\?\\hid#vid_057e&pid_2009#6&1234&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}") == 1);
    assert(switch_is_device_path("\\\\?\\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002057e_pid&2009#8&abcd") == 1);
    assert(switch_is_bluetooth_path("\\\\?\\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002057e_pid&2009#8&abcd") == 1);
    assert(switch_is_bluetooth_path("\\\\?\\hid#vid_057e&pid_2009#6&1234&0&0000") == 0);
    assert(switch_is_device_path("\\\\?\\hid#vid_054c&pid_0ce6#6&1234") == 0);
    assert(switch_is_device_path("\\?\\hid#vid_057e&pid_2006#6&1234") == 1);
    assert(switch_is_device_path("\\?\\hid#vid_057e&pid_2007#6&1234") == 1);
    assert(switch_is_device_path("\\?\\hid#vid_057e&pid_200e#6&1234") == 1);
    assert(switch_is_device_path("\\?\\hid#vid_057e&pid_2017#6&1234") == 1);
    assert(switch_is_device_path("\\?\\hid#vid_057e&pid_2019#6&1234") == 1);
    assert(strcmp(switch_device_base_name("\\?\\hid#vid_057e&pid_2009#6&1234"), "Switch Pro") == 0);
    assert(strcmp(switch_device_base_name("\\?\\hid#vid_057e&pid_200e#6&1234"), "Joy-Con Grip") == 0);
    assert(strcmp(switch_device_base_name("\\?\\hid#vid_057e&pid_2017#6&1234"), "Nintendo SNES") == 0);
    assert(strcmp(switch_device_base_name("\\?\\hid#vid_057e&pid_2019#6&1234"), "Nintendo N64") == 0);
    assert(switch_is_device_path("\\\\?\\hid#vid_057e&pid_9999#6&2009&0&0000") == 0);
    assert(switch_is_device_path(NULL) == 0);
}

static void test_report_0x30(void)
{
    uint8_t buf[49];
    SwitchPadState st;
    memset(buf, 0, sizeof(buf));
    buf[0] = 0x30;
    buf[3] = 0x04 | 0x80; /* B + ZR */
    buf[4] = 0x01 | 0x02 | 0x04; /* Minus + Plus + R3 */
    buf[5] = 0x02 | 0x40 | 0x80; /* D-pad Up + L + ZL */
    pack_stick12(buf + 6, 3500, 3500); /* right, up */
    pack_stick12(buf + 9, 2048, 2048); /* centered */
    /* IMU sample 0: accel=(0, 0, 4096), gyro=(100, -50, 200) */
    buf[13] = 0; buf[14] = 0;
    buf[15] = 0; buf[16] = 0;
    buf[17] = 0x00; buf[18] = 0x10;
    buf[19] = 100; buf[20] = 0;
    buf[21] = (uint8_t)(-50 & 0xFF); buf[22] = (uint8_t)((-50 >> 8) & 0xFF);
    buf[23] = 200; buf[24] = 0;

    assert(switch_parse_report(buf, sizeof(buf), &st) == 1);
    assert((st.buttons & SW_BTN_B) && (st.buttons & SW_BTN_ZR));
    assert((st.buttons & SW_BTN_MINUS) && (st.buttons & SW_BTN_PLUS) && (st.buttons & SW_BTN_R3));
    assert((st.buttons & SW_BTN_DUP) && (st.buttons & SW_BTN_L) && (st.buttons & SW_BTN_ZL));
    assert(!(st.buttons & SW_BTN_A));
    assert(st.lx > 30000);
    assert(st.ly < -30000); /* up is negative in HID */
    assert(st.rx == 0 && st.ry == 0);
    assert(st.motion_valid == 1);
    assert(st.accel[2] == 4096);
    assert(st.gyro[0] == 100 && st.gyro[1] == -50 && st.gyro[2] == 200);
}

static void test_report_0x3f(void)
{
    uint8_t buf[12];
    SwitchPadState st;
    memset(buf, 0, sizeof(buf));
    buf[0] = 0x3F;
    buf[1] = 0x01 | 0x08 | 0x20; /* B + X + R */
    buf[2] = 0x02; /* Plus */
    buf[3] = 2; /* hat right */
    buf[4] = 0x00; buf[5] = 0x80; /* center 32768 */
    buf[6] = 0x00; buf[7] = 0x80;
    buf[8] = 0xFF; buf[9] = 0xFF; /* full right */
    buf[10] = 0x00; buf[11] = 0x00; /* full up */

    assert(switch_parse_report(buf, sizeof(buf), &st) == 1);
    assert((st.buttons & SW_BTN_B) && (st.buttons & SW_BTN_X) && (st.buttons & SW_BTN_R));
    assert(st.buttons & SW_BTN_PLUS);
    assert(st.buttons & SW_BTN_DRIGHT);
    assert(st.lx == 0 && st.ly == 0);
    assert(st.rx == 32767 && st.ry == -32767);
    assert(st.motion_valid == 0);
}

static void test_invalid(void)
{
    uint8_t buf[4] = { 0x30, 0, 0, 0 };
    SwitchPadState st;
    assert(switch_parse_report(buf, sizeof(buf), &st) == 0);
    buf[0] = 0x99;
    assert(switch_parse_report(buf, sizeof(buf), &st) == 0);
    assert(switch_parse_report(NULL, 49, &st) == 0);
}

static void test_usage(void)
{
    assert(switch_is_gamepad_usage(0x01u, 0x04u) == 1); /* Joystick */
    assert(switch_is_gamepad_usage(0x01u, 0x05u) == 1); /* Gamepad */
    assert(switch_is_gamepad_usage(0x01u, 0x02u) == 0); /* Mouse */
    assert(switch_is_gamepad_usage(0x01u, 0x06u) == 0); /* Keyboard */
    assert(switch_is_gamepad_usage(0xFF00u, 0x05u) == 0); /* Vendor page */
}

int main(void)
{
    test_device_match();
    test_report_0x30();
    test_report_0x3f();
    test_invalid();
    test_usage();
    puts("switch_pad_test: all passed");
    return 0;
}
