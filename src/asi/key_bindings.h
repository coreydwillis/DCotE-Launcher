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
