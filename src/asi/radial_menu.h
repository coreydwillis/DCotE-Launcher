/* MIT License - Copyright (c) 2026 Corey Willis
 * The optional weapon wheel: hold a chosen button, point the right stick at a weapon slot, let go to pick it.
 * Portable C with no Windows calls, so tests/radial_menu_test.c can run anywhere. */
#pragma once
#include <math.h>

#define RADIAL_SLOTS 8
#define RADIAL_DEADZONE 0.5   /* the stick must pass this far before a slot is chosen */

/* Which slot (0..7, clockwise from straight up) the right stick points at, or -1 when it is near the centre. x and y
 * are -1..1 with up positive. */
static inline int radial_slot(double x, double y)
{
    if (x * x + y * y < RADIAL_DEADZONE * RADIAL_DEADZONE)
        return -1;
    double turns = atan2(x, y) / (2.0 * 3.14159265358979323846); /* 0 up, positive clockwise */
    if (turns < 0.0) turns += 1.0;
    int slot = (int)(turns * RADIAL_SLOTS + 0.5);
    return slot % RADIAL_SLOTS;
}

/* The buttons that can open the wheel, in the order of [Pad] RadialButton (0 is off). Their XInput bits. */
static inline unsigned radial_button_mask(int choice)
{
    static const unsigned mask[13] = { 0, 0x1000, 0x2000, 0x4000, 0x8000, 0x0100, 0x0200, 0x0080, 0x0020,
                                       0x0001, 0x0002, 0x0004, 0x0008 };
    return choice >= 0 && choice < 13 ? mask[choice] : 0;
}

typedef struct {
    int open;      /* the button is held and the wheel is showing */
    int selected;  /* -1 or the slot the stick last pointed at while open */
} RadialMenu;

/* One update. held: the wheel's button is down. x, y: right stick. Returns the slot to switch to on the update where
 * the button is let go (0..7), or -1. */
static inline int radial_update(RadialMenu *r, int held, double x, double y)
{
    if (held) {
        if (!r->open) {
            r->open = 1;
            r->selected = -1;
        }
        int s = radial_slot(x, y);
        if (s >= 0)
            r->selected = s;
        return -1;
    }
    if (r->open) {
        int pick = r->selected;
        r->open = 0;
        r->selected = -1;
        return pick;
    }
    return -1;
}
