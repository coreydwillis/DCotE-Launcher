/* Offline test for src/asi/gyro_motion.h: report offsets for DualShock 4 and DualSense, bias, turn, look and lean. */
#include <stdio.h>
#include <string.h>
#include "../src/asi/gyro_motion.h"

static int fails;

static void check(int ok, const char *what)
{
    printf("%s  %s\n", ok ? "PASS" : "FAIL", what);
    fails += !ok;
}

static void put16(uint8_t *b, int at, int v)
{
    b[at] = (uint8_t)(v & 0xFF);
    b[at + 1] = (uint8_t)((v >> 8) & 0xFF);
}

static void sample(GyroMotion *m, int gx, int gy, int gz, int ax, int ay, int az, double dt)
{
    int g[3], a[3];
    g[0] = gx; g[1] = gy; g[2] = gz;
    a[0] = ax; a[1] = ay; a[2] = az;
    gyro_motion_update(m, g, a, dt);
}

int main(void)
{
    uint8_t r[80];
    int g[3], a[3], i;
    GyroMotion m;
    double yaw, pitch;

    /* DualShock 4 USB report 0x01: gyro at byte 13, accelerometer at byte 19 */
    memset(r, 0, sizeof(r));
    r[0] = 0x01;
    put16(r, 13, 1024); put16(r, 15, -2048); put16(r, 17, 300);
    put16(r, 19, -100); put16(r, 21, 8192); put16(r, 23, 7);
    check(gyro_parse_ds4(r, 64, 0, g, a) && g[0] == 1024 && g[1] == -2048 && g[2] == 300, "DS4 USB gyro");
    check(a[0] == -100 && a[1] == 8192 && a[2] == 7, "DS4 USB accelerometer");
    check(!gyro_parse_ds4(r, 64, 1, g, a), "DS4 basic Bluetooth 0x01 has no motion");
    check(!gyro_parse_ds4(r, 20, 0, g, a), "DS4 short report is rejected");

    /* DualShock 4 Bluetooth extended report 0x11: three header bytes */
    memset(r, 0, sizeof(r));
    r[0] = 0x11;
    put16(r, 15, -5); put16(r, 17, 6); put16(r, 19, 7);
    put16(r, 21, 8); put16(r, 23, -9); put16(r, 25, 10);
    check(gyro_parse_ds4(r, 78, 1, g, a) && g[0] == -5 && g[1] == 6 && g[2] == 7 && a[0] == 8 && a[1] == -9 && a[2] == 10,
          "DS4 Bluetooth extended motion");

    /* DualSense USB 0x01: gyro at byte 16, accelerometer at byte 22 */
    memset(r, 0, sizeof(r));
    r[0] = 0x01;
    put16(r, 16, 11); put16(r, 18, -12); put16(r, 20, 13);
    put16(r, 22, 14); put16(r, 24, 15); put16(r, 26, -16);
    check(gyro_parse_dualsense(r, 64, 0, g, a) && g[0] == 11 && g[1] == -12 && g[2] == 13 && a[0] == 14 && a[1] == 15 && a[2] == -16,
          "DualSense USB motion");
    check(!gyro_parse_dualsense(r, 10, 1, g, a), "DualSense basic Bluetooth report has no motion");

    /* DualSense Bluetooth 0x31: two header bytes */
    memset(r, 0, sizeof(r));
    r[0] = 0x31;
    put16(r, 17, 21); put16(r, 19, 22); put16(r, 21, 23);
    put16(r, 23, 24); put16(r, 25, 25); put16(r, 27, 26);
    check(gyro_parse_dualsense(r, 78, 1, g, a) && g[0] == 21 && g[2] == 23 && a[0] == 24 && a[2] == 26, "DualSense Bluetooth motion");

    /* A still pad with a constant offset adds no turn */
    gyro_motion_reset(&m);
    for (i = 0; i < 200; i++)
        sample(&m, 500, -300, 200, 0, 0, 8192, 0.004);
    gyro_motion_take(&m, &yaw, &pitch);
    check(fabs(yaw) < 0.01 && fabs(pitch) < 0.01, "rest offset is learned as bias");

    /* Turning right at 90 deg/s for one second: yaw about +90 (the pad reports negative yaw rate) */
    gyro_motion_reset(&m);
    sample(&m, 0, 0, 0, 0, 0, 8192, 0.004);
    for (i = 0; i < 250; i++)
        sample(&m, 0, (int)(-90.0 * GYRO_COUNTS_PER_DPS), 0, 0, 0, 8192, 0.004);
    gyro_motion_take(&m, &yaw, &pitch);
    check(yaw > 80.0 && yaw < 100.0, "turning right gives positive yaw");
    gyro_motion_take(&m, &yaw, &pitch);
    check(yaw == 0.0 && pitch == 0.0, "take clears the turn");

    /* Looking up */
    gyro_motion_reset(&m);
    sample(&m, 0, 0, 0, 0, 0, 8192, 0.004);
    for (i = 0; i < 250; i++)
        sample(&m, (int)(45.0 * GYRO_COUNTS_PER_DPS), 0, 0, 0, 0, 8192, 0.004);
    gyro_motion_take(&m, &yaw, &pitch);
    check(pitch > 40.0 && pitch < 50.0, "pitching up gives positive pitch");

    /* Tilt: right side down reads a negative X acceleration */
    gyro_motion_reset(&m);
    for (i = 0; i < 100; i++)
        sample(&m, 0, 0, 0, -4096, 0, 7094, 0.004); /* 30 degrees */
    check(m.roll_deg > 28.0 && m.roll_deg < 32.0, "right side down gives positive roll");
    for (i = 0; i < 100; i++)
        sample(&m, 0, 0, 0, 4096, 0, 7094, 0.004);
    check(m.roll_deg < -28.0 && m.roll_deg > -32.0, "left side down gives negative roll");

    /* Lean amount */
    check(gyro_lean_amount(5.0, 1.0, 0) == 0.0, "no lean inside the deadzone");
    check(gyro_lean_amount(40.0, 1.0, 0) > 0.99, "full lean right at 40 degrees");
    check(gyro_lean_amount(-25.0, 1.0, 0) < -0.4 && gyro_lean_amount(-25.0, 1.0, 0) > -0.6, "half lean left at 25 degrees");
    check(gyro_lean_amount(40.0, 1.0, 1) < -0.99, "invert flips the lean");
    check(gyro_lean_amount(20.0, 2.0, 0) > gyro_lean_amount(20.0, 1.0, 0), "more sensitivity leans further");

    /* Free fall is ignored: no accelerometer magnitude, roll unchanged */
    {
        double before = m.roll_deg;
        sample(&m, 0, 0, 0, 0, 0, 0, 0.004);
        check(m.roll_deg == before, "free fall keeps the last roll");
    }

    /* Moving on first packet, then held steady at a nonzero rest offset: bias re-learns and stops drifting */
    gyro_motion_reset(&m);
    sample(&m, 900, -800, 400, 0, 0, 8192, 0.004);
    for (i = 0; i < 200; i++)
        sample(&m, 25, -35, 10, 0, 0, 8192, 0.004);
    gyro_motion_take(&m, &yaw, &pitch);
    for (i = 0; i < 100; i++)
        sample(&m, 25, -35, 10, 0, 0, 8192, 0.004);
    gyro_motion_take(&m, &yaw, &pitch);
    check(fabs(yaw) < 0.01 && fabs(pitch) < 0.01, "bias re-learns after noisy first sample");

    /* Small handheld tremor (< 0.8 dps) adds zero drift */
    gyro_motion_reset(&m);
    sample(&m, 0, 0, 0, 0, 0, 8192, 0.004);
    for (i = 0; i < 100; i++)
        sample(&m, 8, -8, 0, 0, 0, 8192, 0.004); /* ~0.49 dps */
    gyro_motion_take(&m, &yaw, &pitch);
    check(yaw == 0.0 && pitch == 0.0, "small gyro tremor inside deadzone adds no drift");

    puts(fails ? "gyro_motion_test: FAILED" : "gyro_motion_test: all passed");
    return fails ? 1 : 0;
}
