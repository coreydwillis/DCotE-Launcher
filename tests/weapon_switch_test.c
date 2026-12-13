#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "../src/asi/weapon_switch.h"

/* Pass a GOG BAT and the expected file offset of its All Weapons switch. */
int main(int argc, char **argv)
{
    FILE *file;
    BYTE *bytes;
    DWORD size, at, expected;
    long length;

    if (argc != 3 || fopen_s(&file, argv[1], "rb") != 0)
        return 1;
    if (fseek(file, 0, SEEK_END) != 0 || (length = ftell(file)) <= 0 ||
        fseek(file, 0, SEEK_SET) != 0) {
        fclose(file);
        return 1;
    }
    size = (DWORD)length;
    bytes = malloc(size);
    if (!bytes || fread(bytes, 1, size, file) != size) {
        free(bytes);
        fclose(file);
        return 1;
    }
    fclose(file);

    expected = strtoul(argv[2], NULL, 10);
    if (!find_rebuilt_weapon_switch(bytes, size, &at) || at != expected || bytes[at] != 0)
        return 2;
    bytes[at] = 1;
    if (!find_rebuilt_weapon_switch(bytes, size, &at) || at != expected)
        return 3;
    bytes[at] = 2;
    if (find_rebuilt_weapon_switch(bytes, size, &at))
        return 4;
    bytes[expected] = 0;
    bytes[expected + 1] ^= 1;
    if (find_rebuilt_weapon_switch(bytes, size, &at))
        return 5;
    bytes[expected + 1] ^= 1;
    if (find_rebuilt_weapon_switch(bytes, size - 1, &at))
        return 6;

    free(bytes);
    puts("PASS known script offset, already-enabled switch, changed script and truncated archive");
    return 0;
}
