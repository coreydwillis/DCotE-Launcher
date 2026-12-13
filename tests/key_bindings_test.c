/* Offline test for src/asi/key_bindings.h. With a path, also reads that Configuration.Data (read only). */
#include <windows.h>
#include <stdio.h>
#include <string.h>
#include "../src/asi/key_bindings.h"

static const int known[][3] = {
    { 400 }, { 401 }, { 402 }, { 403 }, { 410 }, { 408 }, { 526 }, { 596 }, { 416 }, { 417 }, { 595 }, { 418 },
};
#define KNOWN (int)(sizeof(known) / sizeof(known[0]))
static int fails;

static void check(int ok, const char *what, DWORD at)
{
    printf("%s  %s (0x%lX)\n", ok ? "PASS" : "FAIL", what, at);
    fails += !ok;
}

static void put(BYTE *b, DWORD at, DWORD v) { memcpy(b + at, &v, 4); }

/* an options file whose key table starts at `at` */
static DWORD build(BYTE *b, DWORD at, int records)
{
    int i;

    memset(b, 0, 1024);
    for (i = 0; i < records; i++, at += BIND_RECORD) {
        put(b, at, i);
        b[at + 4] = 1;
        put(b, at + 5, 0x40 + i);
        put(b, at + 13, known[i][0]);
    }
    return at;
}

int main(int argc, char **argv)
{
    static const DWORD starts[] = { 0x16A, 0x17A, 0x1AA, 0x1AB };
    static BYTE b[65536];
    DWORD at, end, size;
    int i;

    for (i = 0; i < 4; i++) {
        size = build(b, starts[i], KNOWN);
        end = 0;
        at = find_key_table(b, size, known, KNOWN, &end);
        check(at == starts[i] && end == size, "table found", starts[i]);
        check(bind_u32(b, at + 11 * BIND_RECORD + 5) == 0x4B, "Action's key read", starts[i]);
    }
    size = build(b, 0x16A, 5);
    check(!find_key_table(b, size, known, KNOWN, &end), "too few actions are not a table", 0x16A);
    memset(b, 0xFF, 1024);
    check(!find_key_table(b, 1024, known, KNOWN, &end), "junk is not a table", 0);
    check(!find_key_table(b, 4, known, KNOWN, &end), "a tiny file is safe", 0);

    if (argc > 1) {
        FILE *f = fopen(argv[1], "rb");
        if (!f)
            return 1;
        size = (DWORD)fread(b, 1, sizeof(b), f);
        fclose(f);
        end = 0;
        at = find_key_table(b, size, known, KNOWN, &end);
        check(at != 0, "table found in the given file", at);
        for (; at && at < end; at += BIND_RECORD)
            if (bind_is_known(bind_u32(b, at + 13), known, KNOWN))
                printf("      action %lu: device %d, code 0x%02lX\n", bind_u32(b, at + 13), b[at + 4], bind_u32(b, at + 5));
    }
    printf("== %s\n", fails ? "FAILED" : "ALL PASSED");
    return fails;
}
