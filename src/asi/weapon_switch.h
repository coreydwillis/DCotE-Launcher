/* Stock GOG GeneralPreLevelSetup, which Studio normally copies verbatim into rebuilt bundles. */
static BOOL find_rebuilt_weapon_switch(const BYTE *archive, DWORD size, DWORD *weapon_offset)
{
    static const char name[] = "scripts\\general\\generalprelevelsetup.hfs";
    enum { script_size = 5011, first_switch = 1802, weapons = first_switch + 10 };
    DWORD count, at = sizeof(DWORD), found = 0, i;

    if (size < sizeof(count))
        return FALSE;
    memcpy(&count, archive, sizeof(count));
    if (count > (size - at) / (sizeof(DWORD) + 1))
        return FALSE;
    for (i = 0; i < count; i++) {
        DWORD length, j;
        ULONGLONG hash = 14695981039346656037ULL;
        const BYTE *entry;

        if (size - at < sizeof(length))
            return FALSE;
        memcpy(&length, archive + at, sizeof(length));
        at += sizeof(length);
        if (!length || length > size - at)
            return FALSE;
        entry = archive + at;
        if (length >= sizeof(name) && !_strnicmp((const char *)entry, name, sizeof(name))) {
            if (found || length != script_size ||
                entry[first_switch] > 1 || entry[first_switch + 5] > 1 || entry[weapons] > 1)
                return FALSE;
            /* Check the whole entry, allowing only the three known switches to differ. */
            for (j = 0; j < length; j++) {
                BYTE b = (j == first_switch || j == first_switch + 5 || j == weapons) ? 0 : entry[j];
                hash = (hash ^ b) * 1099511628211ULL;
            }
            if (hash != 0x71208522355A7EE8ULL)
                return FALSE;
            found = at + weapons;
        }
        at += length;
    }
    if (!found || at != size)
        return FALSE;
    *weapon_offset = found;
    return TRUE;
}
