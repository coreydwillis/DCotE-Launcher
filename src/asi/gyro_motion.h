/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room motion sensor (gyro and accelerometer) helpers for DualShock 4 and DualSense pads.
 * Portable C, so the offsets and the math can be tested without a controller. Only these pads report motion:
 * Xbox and other XInput pads, and most third party pads, have no gyro.
 *
 * Axes as the pads report them (right handed): X to the right, Y up, Z toward the player.
 *   gyro[0] pitch rate, gyro[1] yaw rate, gyro[2] roll rate, raw signed 16-bit counts (about 16.4 counts per degree per second, a +-2000 dps range).
 *   accel[0..2] raw signed 16-bit counts (about 8192 per g).
 * Results of GyroMotion: yaw_deg is positive when the player turns right, pitch_deg positive when the player looks up,
 * roll_deg is positive when the right side of the pad goes down. */
#pragma once
#include <math.h>
#include <stdint.h>
#include <string.h>

#define GYRO_COUNTS_PER_DPS 16.4
#define GYRO_MAX_STEP_SECONDS 0.05

static inline int gyro_i16(const uint8_t *p)
{
    return (int)(int16_t)(uint16_t)((uint16_t)p[0] | ((uint16_t)p[1] << 8));
}

static inline void gyro_read_triplet(const uint8_t *p, int out[3])
{
    out[0] = gyro_i16(p);
    out[1] = gyro_i16(p + 2);
    out[2] = gyro_i16(p + 4);
}

/* DualShock 4: report 0x01 (USB) or the extended Bluetooth report 0x11. The basic Bluetooth report has no motion.
 * Gyro starts 12 bytes after the first stick byte, accelerometer 6 bytes later. Returns 1 when present. */
static inline int gyro_parse_ds4(const uint8_t *buf, int len, int is_bt, int gyro[3], int accel[3])
{
    int hdr;
    if (!buf || len < 10)
        return 0;
    if (buf[0] == 0x01 && !is_bt)
        hdr = 1;
    else if (buf[0] == 0x11)
        hdr = 3;
    else
        return 0;
    if (len < hdr + 24)
        return 0;
    gyro_read_triplet(buf + hdr + 12, gyro);
    gyro_read_triplet(buf + hdr + 18, accel);
    return 1;
}

/* DualSense: report 0x01 (USB) or 0x31 (Bluetooth). Gyro starts 15 bytes after the first stick byte, accelerometer 6 later.
 * The short Bluetooth 0x01 report has no motion. */
static inline int gyro_parse_dualsense(const uint8_t *buf, int len, int is_bt, int gyro[3], int accel[3])
{
    int hdr;
    if (!buf || len < 12)
        return 0;
    if (buf[0] == 0x01 && !is_bt && len >= 11)
        hdr = 1;
    else if (buf[0] == 0x31)
        hdr = 2;
    else
        return 0;
    if (len < hdr + 27)
        return 0;
    gyro_read_triplet(buf + hdr + 15, gyro);
    gyro_read_triplet(buf + hdr + 21, accel);
    return 1;
}

typedef struct {
    double bias[3];       /* gyro rate at rest in counts, learned while the pad is still */
    int bias_ready;
    int last_gyro[3];
    int have_last;
    int still_samples;
    double yaw_deg;       /* turned since the last take, positive right */
    double pitch_deg;     /* looked since the last take, positive up */
    double roll_deg;      /* smoothed sideways tilt of the pad, positive right side down */
    int have_roll;
    unsigned long samples;
} GyroMotion;

static inline void gyro_motion_reset(GyroMotion *m)
{
    memset(m, 0, sizeof(*m));
}

static inline double gyro_clampd(double v, double lo, double hi)
{
    return v < lo ? lo : (v > hi ? hi : v);
}

/* One report: dt is the seconds since the last one. */
static inline void gyro_motion_update(GyroMotion *m, const int gyro[3], const int accel[3], double dt)
{
    int i;
    double rate[3];
    int steady = 1;
    if (dt <= 0.0)
        return;
    if (dt > GYRO_MAX_STEP_SECONDS)
        dt = GYRO_MAX_STEP_SECONDS;
    if (!m->bias_ready) {
        for (i = 0; i < 3; i++)
            m->bias[i] = (double)gyro[i];
        m->bias_ready = 1;
    }
    if (m->have_last) {
        for (i = 0; i < 3; i++) {
            double g = (double)gyro[i];
            if (fabs(g - (double)m->last_gyro[i]) > 2.0 * GYRO_COUNTS_PER_DPS ||
                (fabs(g) > 6.0 * GYRO_COUNTS_PER_DPS && fabs(g - m->bias[i]) > 3.0 * GYRO_COUNTS_PER_DPS))
                steady = 0;
        }
    } else {
        steady = 0;
        m->have_last = 1;
    }
    for (i = 0; i < 3; i++)
        m->last_gyro[i] = gyro[i];
    if (steady) {
        if (m->still_samples < 1000)
            m->still_samples++;
    } else {
        m->still_samples = 0;
    }
    /* Re-learn resting bias whenever the pad is held steady, even if the first packet arrived mid-motion. */
    if (m->still_samples >= 12) {
        double gain = (m->samples < 120) ? 0.15 : 0.02;
        for (i = 0; i < 3; i++)
            m->bias[i] += ((double)gyro[i] - m->bias[i]) * gain;
    }
    for (i = 0; i < 3; i++) {
        rate[i] = ((double)gyro[i] - m->bias[i]) / GYRO_COUNTS_PER_DPS;
        if (fabs(rate[i]) < 0.8)
            rate[i] = 0.0;
    }
    m->pitch_deg += rate[0] * dt;
    m->yaw_deg -= rate[1] * dt;

    {
        double ax = (double)accel[0], ay = (double)accel[1], az = (double)accel[2];
        double mag = sqrt(ax * ax + ay * ay + az * az);
        if (mag > 2048.0) { /* ignore free fall and shakes */
            double roll = -asin(gyro_clampd(ax / mag, -1.0, 1.0)) * (180.0 / 3.14159265358979323846);
            if (!m->have_roll) {
                m->roll_deg = roll;
                m->have_roll = 1;
            } else {
                m->roll_deg += (roll - m->roll_deg) * 0.2;
            }
        }
    }
    m->samples++;
}

/* Returns the turn and look since the last call, and clears them. */
static inline void gyro_motion_take(GyroMotion *m, double *yaw_deg, double *pitch_deg)
{
    if (yaw_deg) *yaw_deg = m->yaw_deg;
    if (pitch_deg) *pitch_deg = m->pitch_deg;
    m->yaw_deg = 0.0;
    m->pitch_deg = 0.0;
}

/* Lean amount -1 (left) .. 1 (right) from the sideways tilt: nothing inside deadzone_deg, full at deadzone_deg plus
 * span_deg divided by sensitivity. */
static inline double gyro_lean_amount(double roll_deg, double sensitivity, int invert)
{
    const double deadzone_deg = 10.0, span_deg = 30.0;
    double a = fabs(roll_deg), amount;
    if (sensitivity < 0.25) sensitivity = 0.25;
    if (sensitivity > 4.0) sensitivity = 4.0;
    if (a <= deadzone_deg)
        return 0.0;
    amount = gyro_clampd((a - deadzone_deg) / (span_deg / sensitivity), 0.0, 1.0);
    if (roll_deg < 0.0)
        amount = -amount;
    return invert ? -amount : amount;
}

/* Gyro aim: mouse counts for a turn of deg degrees. The stick at full tilt and Look speed 1.00 turns 2000 counts for
 * 200 degrees, so ten counts a degree. */
#define GYRO_COUNTS_PER_DEGREE 10.0
