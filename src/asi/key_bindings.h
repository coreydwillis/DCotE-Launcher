#pragma once
/*
 * Finds the key table in the game's options file (Configuration.Data). Its position depends on what else the game
 * saved before it, so it is found by the actions' text ids, as GameOptions.cs does in the launcher.
 * Needs no game or Windows state, so tests/key_bindings_test.c can run it offline.
 */

/* a 17-byte record: u32 index, u8 device (0 mouse, 1 keyboard), u32 code, u32 trigger flags, u32 text id */
#define BIND_RECORD 17
#define BIND_MIN_KNOWN 9    /* fewer known actions in a row than this: not the table */

static DWORD bind_u32(const BYTE *b, DWORD at)
{
    DWORD v;
    memcpy(&v, b + at, sizeof(v));
    return v;
}

static int bind_is_record(const BYTE *b, DWORD size, DWORD at)
{
    DWORD text;

    if (at < 8 || at + BIND_RECORD > size || b[at + 4] > 2)
        return 0;
    text = bind_u32(b, at + 13);
    return text >= 100 && text < 2000 && bind_u32(b, at) < 256;
}

static int bind_is_known(DWORD text, const int (*known)[3], int count)
{
    int i;

    for (i = 0; i < count; i++)
        if ((DWORD)known[i][0] == text)
            return 1;
    return 0;
}

/* offset of the key table, or 0; known: {text id, ...} of the actions; *end: first byte after the table */
static DWORD find_key_table(const BYTE *b, DWORD size, const int (*known)[3], int count, DWORD *end)
{
    DWORD start, at;
    int hits;

    for (start = 8; start + BIND_RECORD <= size; start++) {
        if (!bind_is_record(b, size, start) || !bind_is_known(bind_u32(b, start + 13), known, count))
            continue;
        hits = 0;
        for (at = start; bind_is_record(b, size, at); at += BIND_RECORD)
            hits += bind_is_known(bind_u32(b, at + 13), known, count);
        if (hits >= BIND_MIN_KNOWN) {
            *end = at;
            return start;
        }
    }
    return 0;
}

/*
 * The launcher's Modern layout as the game's built-in default, as ModernLayout in GameOptions.cs: {text id, the game's
 * own key, the new key}. The game copies its table into the options at the start and when the player resets them;
 * saved bindings are loaded after that, so they are never changed here.
 */
static const int modern_keys[][3] = {
    { 401, 0x2D, 0x1F },    /* backwards: X -> S */
    { 418, 0x1F, 0x21 },    /* action: S -> F */
    { 595, 0x21, 0x2F },    /* look strafe: F -> V */
    { 586, 0x17, 0x0F },    /* inventory: I -> Tab */
    { 605, 0x2C, 0x2D },    /* hide/show weapon: Z -> X */
};
#define MODERN_KEYS ((int)(sizeof(modern_keys) / sizeof(modern_keys[0])))

/* changes a copy of the game's default table; 0 and no change when it isn't the one we know */
static int make_modern_defaults(BYTE *table, DWORD size)
{
    DWORD found[MODERN_KEYS], at;
    int i;

    for (i = 0; i < MODERN_KEYS; i++) {
        for (at = 0; at + BIND_RECORD <= size; at += BIND_RECORD)
            if (bind_u32(table, at + 13) == (DWORD)modern_keys[i][0])
                break;
        if (at + BIND_RECORD > size || table[at + 4] != 1 || bind_u32(table, at + 5) != (DWORD)modern_keys[i][1])
            return 0;
        found[i] = at;
    }
    for (i = 0; i < MODERN_KEYS; i++)
        memcpy(table + found[i] + 5, &modern_keys[i][2], 4);
    return 1;
}
