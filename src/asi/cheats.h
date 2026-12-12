/* DCoTEPatch script offsets described by CoCFix (MIT, see CREDITS.md).
 * Level archives share three adjacent integer literals in generalprelevelsetup.
 * Offsets are for stock GOG archives. Rebuilt archives can move the shared weapon switch. */

#include "weapon_switch.h"

enum Cheat {
    CHEAT_GodMode = 1 << 0, CHEAT_InfiniteAmmo = 1 << 1,
    CHEAT_GiveAllWeapons = 1 << 2, CHEAT_DoubleEscapeTime = 1 << 3,
    CHEAT_UnlockDifficulty = 1 << 4, CHEAT_UnlockCinematics = 1 << 5,
    CHEAT_UnlockAllContent = 1 << 6, CHEAT_ExtendedEndMovie = 1 << 7,
    CHEAT_DebugMenu = 1 << 8, CHEAT_DevContinue = 1 << 9,
    CHEAT_StartInFlyMode = 1 << 10, CHEAT_ReachArm = 1 << 11,
    CHEAT_PickStartMap = 1 << 12, CHEAT_NoFilmEffects = 1 << 13
};

#define LEVEL_SWITCHES (CHEAT_UnlockDifficulty | CHEAT_UnlockCinematics | CHEAT_GiveAllWeapons)
#define SCRIPT_CHEATS (LEVEL_SWITCHES | CHEAT_DoubleEscapeTime | CHEAT_ExtendedEndMovie)

static unsigned cheats;
static const struct { const char *key; unsigned flag; } cheat_settings[] = {
#define CHEAT(key) { #key, CHEAT_##key }
    CHEAT(GodMode), CHEAT(InfiniteAmmo), CHEAT(GiveAllWeapons), CHEAT(DoubleEscapeTime),
    CHEAT(UnlockDifficulty), CHEAT(UnlockCinematics), CHEAT(UnlockAllContent), CHEAT(ExtendedEndMovie),
    CHEAT(DebugMenu), CHEAT(DevContinue), CHEAT(StartInFlyMode), CHEAT(ReachArm), CHEAT(PickStartMap),
    CHEAT(NoFilmEffects)
#undef CHEAT
};

typedef struct {
    const char *filename;
    DWORD size, level_switch, extra, extra_offset;
} CheatScript;

static const CheatScript cheat_scripts[] = {
    { "01_house.bat",                         611051,  594044 },
    { "02_streets_one.bat",                   850661,  833654 },
    { "03_streets_two.bat",                  1198150, 1181614 },
    { "04_jail_break.bat",                    787062,  770526 },
    { "05_streets_three.bat",                 823179,  806643 },
    { "06_refinery.bat",                     1405171, 1388635 },
    { "07_esoteric_order.bat",                991325,  974318 },
    { "08_boat.bat",                          754408,  737872 },
    { "09_reef.bat",                          552844,  536308 },
    { "10_air_filled_tunnels.bat",            959305,  942769, CHEAT_DoubleEscapeTime, 604310 },
    { "misc01_city_of_dreams_01.bat",         334490,  317954 },
    { "misc01_city_of_dreams_02.bat",         327649,  311113 },
    { "misc01_city_of_dreams_03.bat",         385172,  368636, CHEAT_ExtendedEndMovie, 3790 },
    { "misc02_jacks_office_cutscene.bat",     340639,  323632 },
    { "misc03_asylum_cutscene.bat",           322830,  305823 },
    { "misc03_asylum_cutscene_feds.bat",      374145,  357609 },
};

typedef struct {
    DWORD offset;
    unsigned length;
    BYTE bytes[4];
} CheatEdit;

typedef struct {
    unsigned count;
    CheatEdit edits[11]; /* Three switches, seven timers and the ending switch. */
} ScriptEdits;

static BOOL read_script_at(HANDLE file, DWORD offset, void *buffer, DWORD length)
{
    LARGE_INTEGER seek;
    DWORD got;
    seek.QuadPart = offset;
    return SetFilePointerEx(file, seek, NULL, FILE_BEGIN) &&
           ReadFile(file, buffer, length, &got, NULL) && got == length;
}

static void stage_script_edit(ScriptEdits *changes, DWORD offset, const void *bytes, unsigned length)
{
    CheatEdit *edit = &changes->edits[changes->count++];
    edit->offset = offset;
    edit->length = length;
    memcpy(edit->bytes, bytes, length);
}

static BOOL stage_script_switch(HANDLE file, ScriptEdits *changes, DWORD offset)
{
    static const BYTE zero_literal[] = { 2, 0, 0, 0, 0, 2 };
    static const BYTE enabled = 1;
    BYTE bytes[sizeof(zero_literal)];

    if (!read_script_at(file, offset - 1, bytes, sizeof(bytes)) ||
        memcmp(bytes, zero_literal, sizeof(bytes)))
        return FALSE;

    stage_script_edit(changes, offset, &enabled, 1);
    return TRUE;
}

/* Check all of an option's original bytes before any of its edits can reach the game,
 * including when the CRT splits an archive across multiple ReadFile calls. */
static void stage_script_cheats(HANDLE file, const CheatScript *script, ScriptEdits *changes)
{
    static const unsigned switches[] = { CHEAT_UnlockDifficulty, CHEAT_UnlockCinematics, CHEAT_GiveAllWeapons };
    static const float escape_times[] = { 22, 25, 20, 20, 20, 20, 35 };
    unsigned i, applied = 0, skipped = 0;
    DWORD at = script->extra_offset;

    for (i = 0; i < ARRAYSIZE(switches); i++) {
        if (!(cheats & switches[i]))
            continue;
        if (stage_script_switch(file, changes, script->level_switch + 5 * i))
            applied |= switches[i];
        else
            skipped |= switches[i];
    }
    if (cheats & script->extra & CHEAT_ExtendedEndMovie) {
        if (stage_script_switch(file, changes, at))
            applied |= CHEAT_ExtendedEndMovie;
        else
            skipped |= CHEAT_ExtendedEndMovie;
    }
    if (cheats & script->extra & CHEAT_DoubleEscapeTime) {
        BYTE code[66];
        if (read_script_at(file, at - 1, code, sizeof(code))) {
            for (i = 0; i < ARRAYSIZE(escape_times); i++) {
                BYTE *instruction = code + 10 * i;
                if (instruction[0] != 1 || instruction[5] != (i == 6 ? 2 : 3) ||
                    memcmp(instruction + 1, &escape_times[i], sizeof(float)))
                    break;
            }
            if (i == ARRAYSIZE(escape_times)) {
                for (i = 0; i < ARRAYSIZE(escape_times); i++) {
                    float doubled = escape_times[i] * 2;
                    stage_script_edit(changes, at + 10 * i, &doubled, sizeof(doubled));
                }
                applied |= CHEAT_DoubleEscapeTime;
            }
        }
        if (!(applied & CHEAT_DoubleEscapeTime))
            skipped |= CHEAT_DoubleEscapeTime;
    }
    for (i = 0; i < ARRAYSIZE(cheat_settings); i++) {
        if (applied & cheat_settings[i].flag)
            logm("cheats: %s ready for %s", cheat_settings[i].key, script->filename);
        if (skipped & cheat_settings[i].flag)
            logm("cheats: %s skipped for %s (script bytes differ)", cheat_settings[i].key, script->filename);
    }
}

static void stage_rebuilt_weapons(HANDLE file, const char *name, LONGLONG size, ScriptEdits *changes)
{
    static const BYTE enabled = 1;
    BYTE *archive;
    DWORD offset;
    BOOL found;

    /* The original level bundles are under 2 MiB. Bound reads of unknown mod files. */
    if (!(cheats & CHEAT_GiveAllWeapons) || size <= 0 || size > 64 * 1024 * 1024)
        return;
    archive = HeapAlloc(GetProcessHeap(), 0, (SIZE_T)size);
    if (!archive)
        return;
    found = read_script_at(file, 0, archive, (DWORD)size) &&
            find_rebuilt_weapon_switch(archive, (DWORD)size, &offset);
    if (found && archive[offset] != enabled)
        stage_script_edit(changes, offset, &enabled, sizeof(enabled));
    HeapFree(GetProcessHeap(), 0, archive);
    logm("cheats: GiveAllWeapons %s for %s", found ? "verified in rebuilt script" :
         "skipped (rebuilt script differs)", name);
}

static void apply_cheat_read(const ScriptEdits *changes, BYTE *bytes, DWORD offset, DWORD length)
{
    unsigned i;
    for (i = 0; i < changes->count; i++) {
        const CheatEdit *edit = &changes->edits[i];
        DWORD first = max(offset, edit->offset);
        DWORD end = min(offset + length, edit->offset + edit->length);
        if (first < end)
            memcpy(bytes + (first - offset), edit->bytes + (first - edit->offset), end - first);
    }
}

typedef BOOL (WINAPI *CheatReadFile)(HANDLE, LPVOID, DWORD, LPDWORD, LPOVERLAPPED);
typedef BOOL (WINAPI *CheatCloseHandle)(HANDLE);
static CheatReadFile real_cheat_read;
static CheatCloseHandle real_cheat_close;
static SRWLOCK cheat_files_lock = SRWLOCK_INIT;
static struct { HANDLE handle; ScriptEdits edits; } cheat_files[32];

static void track_cheat_script(HANDLE handle, const char *name, BOOL redirected)
{
    const char *base, *folder;
    unsigned i;

    if (!(cheats & SCRIPT_CHEATS) || !real_cheat_read || !real_cheat_close ||
        handle == INVALID_HANDLE_VALUE || !name)
        return;
    base = name + strlen(name);
    while (base > name && base[-1] != '\\' && base[-1] != '/')
        base--;
    if (base == name)
        return;
    folder = base - 1;
    while (folder > name && folder[-1] != '\\' && folder[-1] != '/')
        folder--;
    if (base - folder != sizeof("Scripts") || _strnicmp(folder, "Scripts", sizeof("Scripts") - 1))
        return;

    for (i = 0; i < ARRAYSIZE(cheat_scripts); i++) {
        const CheatScript *script = &cheat_scripts[i];
        unsigned slot;
        LARGE_INTEGER zero = { 0 };
        LARGE_INTEGER size;
        ScriptEdits edits = { 0 };
        if (!(cheats & (LEVEL_SWITCHES | script->extra)) || _stricmp(base, script->filename))
            continue;
        if (!GetFileSizeEx(handle, &size))
            return;
        if (!redirected && size.QuadPart == script->size) {
            stage_script_cheats(handle, script, &edits);
        } else {
            if (cheats & ((LEVEL_SWITCHES & ~CHEAT_GiveAllWeapons) | script->extra))
                logm("cheats: stock-only script changes skipped for %s (%s)", base,
                     redirected ? "mod replacement" : "size differs");
            stage_rebuilt_weapons(handle, base, size.QuadPart, &edits);
        }
        /* This is a newly opened synchronous handle. Restore its initial read
         * position before handing it to the CRT. */
        if (!SetFilePointerEx(handle, zero, NULL, FILE_BEGIN) || !edits.count)
            return;
        AcquireSRWLockExclusive(&cheat_files_lock);
        for (slot = 0; slot < ARRAYSIZE(cheat_files); slot++) {
            if (!cheat_files[slot].edits.count) {
                cheat_files[slot].handle = handle;
                cheat_files[slot].edits = edits;
                break;
            }
        }
        ReleaseSRWLockExclusive(&cheat_files_lock);
        if (slot == ARRAYSIZE(cheat_files))
            logm("cheats: could not track %s (too many open scripts)", base);
        return;
    }
}

static BOOL WINAPI hook_cheat_read(HANDLE handle, LPVOID buffer, DWORD count, LPDWORD got, LPOVERLAPPED ov)
{
    unsigned i;
    ScriptEdits edits = { 0 };
    LARGE_INTEGER zero = { 0 }, pos;
    BOOL ok;
    DWORD error;

    AcquireSRWLockShared(&cheat_files_lock);
    for (i = 0; i < ARRAYSIZE(cheat_files); i++) {
        if (cheat_files[i].edits.count && cheat_files[i].handle == handle) {
            edits = cheat_files[i].edits;
            break;
        }
    }
    ReleaseSRWLockShared(&cheat_files_lock);
    if (!edits.count || ov || !got || !SetFilePointerEx(handle, zero, &pos, FILE_CURRENT))
        return real_cheat_read(handle, buffer, count, got, ov);
    ok = real_cheat_read(handle, buffer, count, got, ov);
    error = GetLastError();
    if (ok && *got && pos.QuadPart >= 0 && pos.QuadPart <= MAXDWORD - *got)
        apply_cheat_read(&edits, (BYTE *)buffer, (DWORD)pos.QuadPart, *got);
    SetLastError(error);
    return ok;
}

static BOOL WINAPI hook_cheat_close(HANDLE handle)
{
    unsigned i;
    AcquireSRWLockExclusive(&cheat_files_lock);
    for (i = 0; i < ARRAYSIZE(cheat_files); i++) {
        if (cheat_files[i].edits.count && cheat_files[i].handle == handle) {
            cheat_files[i].edits.count = 0;
            break;
        }
    }
    ReleaseSRWLockExclusive(&cheat_files_lock);
    return real_cheat_close(handle);
}

/* Find a literal opening or closing tag without matching a commented-out example. */
static BYTE *cheat_xml_tag(BYTE *at, const BYTE *end, const char *tag)
{
    size_t len = strlen(tag);

    while ((at = (BYTE *)memchr(at, '<', end - at)) != NULL) {
        if (end - at >= 4 && !memcmp(at, "<!--", 4)) {
            for (at += 4; end - at >= 3 && memcmp(at, "-->", 3); at++)
                ;
            if (end - at < 3)
                return NULL;
            at += 3;
        } else {
            if ((size_t)(end - at) >= len && !memcmp(at, tag, len))
                return at;
            at++;
        }
    }
    return NULL;
}

static BYTE *cheat_xml_value(BYTE *start, BYTE *end, const char *tag, size_t *size)
{
    char open[40], close[40];
    BYTE *value, *next;

    sprintf_s(open, sizeof(open), "<%s>", tag);
    sprintf_s(close, sizeof(close), "</%s>", tag);
    value = cheat_xml_tag(start, end, open);
    if (!value)
        return NULL;
    value += strlen(open);
    next = (BYTE *)memchr(value, '<', end - value);
    if (!next || (size_t)(end - next) < strlen(close) || memcmp(next, close, strlen(close)))
        return NULL;
    *size = next - value;
    return value;
}

static void apply_cheat_xml(unsigned flag, BYTE *start, BYTE *end, const char *parent, const char *tag, char value)
{
    BYTE *at, *section;
    size_t width;
    DWORD old;

    if (!(cheats & flag))
        return;
    if (!start)
        goto skipped;
    if (parent) {
        char open[40], close[40];
        sprintf_s(open, sizeof(open), "<%s>", parent);
        sprintf_s(close, sizeof(close), "</%s>", parent);
        section = cheat_xml_tag(start, end, open);
        if (!section)
            goto skipped;
        start = section + strlen(open);
        end = cheat_xml_tag(start, end, close);
        if (!end)
            goto skipped;
    }
    at = cheat_xml_value(start, end, tag, &width);
    if (!at || !width || !VirtualProtect(at, width, PAGE_READWRITE, &old))
        goto skipped;

    memset(at, ' ', width);
    at[width - 1] = value;
    VirtualProtect(at, width, old, &old);
    logm("cheats: <%s> applied", tag);
    return;

skipped:
    logm("cheats: <%s> skipped (settings unavailable or tag changed)", tag);
}

/* VAs in the GOG executable, expressed relative to the image for relocated loads. */
static BOOL cheat_check(BYTE *base, DWORD image_size, DWORD rva, const void *expected, size_t size)
{
    return rva <= image_size && size <= image_size - rva && !memcmp(base + rva, expected, size);
}

static BYTE *film_effect_continue, *film_effect_skip;

/* Keep the original flags for the branch that follows the effect-type store. */
static __declspec(naked) void skip_film_overlay(void)
{
    __asm {
        pushfd
        cmp edx, 1
        jne store_type
        xor edx, edx
    store_type:
        popfd
        mov [esp+14h], edx
        je skip_call
        jmp dword ptr [film_effect_continue]
    skip_call:
        jmp dword ptr [film_effect_skip]
    }
}

static void apply_executable_cheats(BYTE *base, DWORD image_size)
{
    static const BYTE gog_present[] = { 0x53, 0x56, 0x57, 0x8B, 0xF1, 0x8B, 0x1E };
    static const BYTE ammo_old[] = { 0x89, 0x32, 0x75, 0x28 };
    static const BYTE ammo_new[] = { 0x90, 0x90, 0x75, 0x28 };
    static const char bonus_key[] = "AllContentUnlocked", black_key[] = "StartWithBlackScreen";
    BYTE *xml = NULL, *xml_end = NULL;
    DWORD length;

    if (mod_xmls[0].start + mod_xmls[0].range + 8 <= image_size) {
        BYTE *settings = base + mod_xmls[0].start;
        length = xml_length(settings, mod_xmls[0].range, mod_xmls[0].lead);
        if (length && xml_root_is((const char *)settings, length, mod_xmls[0].root)) {
            xml = settings;
            xml_end = settings + length;
        }
    }
    apply_cheat_xml(CHEAT_GodMode, xml, xml_end, NULL, "GodMode", '1');
    apply_cheat_xml(CHEAT_DebugMenu, xml, xml_end, NULL, "AllowDebugMenu", '1');
    apply_cheat_xml(CHEAT_DevContinue, xml, xml_end, NULL, "ReleaseMode", '0');
    apply_cheat_xml(CHEAT_ReachArm, xml, xml_end, NULL, "UseReachArm", '1');
    apply_cheat_xml(CHEAT_PickStartMap, xml, xml_end, "StartupLoading", "GameStartLevel", ' ');
    apply_cheat_xml(CHEAT_StartInFlyMode, xml, xml_end, "WindowsFlyMode", "StartInFlyMode", '1');

    if (cheats & (CHEAT_InfiniteAmmo | CHEAT_UnlockAllContent | CHEAT_NoFilmEffects)) {
        if (!cheat_check(base, image_size, 0x57040, gog_present, sizeof(gog_present))) {
            logm("cheats: executable patches skipped (unsupported game build)");
        } else {
            if (cheats & CHEAT_InfiniteAmmo) {
                if (cheat_check(base, image_size, 0x2A5A7, ammo_old, sizeof(ammo_old)))
                    write_code(base + 0x2A5A7, ammo_new, sizeof(ammo_new));
                logm("cheats: InfiniteAmmo %s", cheat_check(base, image_size, 0x2A5A7, ammo_new, sizeof(ammo_new))
                     ? "applied" : "skipped (game code differs or cannot be changed)");
            }
            if (cheats & CHEAT_NoFilmEffects) {
                static const BYTE film_old[] = { 0x89, 0x54, 0x24, 0x14, 0x74, 0x0F };
                BYTE film_new[6] = { 0xE9, 0, 0, 0, 0, 0x90 };
                const DWORD site = 0x204DE2;
                DWORD jump = (DWORD)(ULONG_PTR)skip_film_overlay - (DWORD)(ULONG_PTR)(base + site + 5);
                memcpy(film_new + 1, &jump, sizeof(jump));
                if (cheat_check(base, image_size, site, film_old, sizeof(film_old))) {
                    film_effect_continue = base + site + 6;
                    film_effect_skip = base + site + 6 + film_old[5];
                    write_code(base + site, film_new, sizeof(film_new));
                }
                logm("cheats: NoFilmEffects %s", cheat_check(base, image_size, site, film_new, sizeof(film_new))
                     ? "applied" : "skipped (game code differs or cannot be changed)");
            }
            if (cheats & CHEAT_UnlockAllContent) {
                BYTE old_push[5] = { 0x68 }, new_push[5] = { 0x68 };
                BYTE *key = base + 0x241478, *black = base + 0x2413C0;
                size_t width = 0;
                BYTE *v = xml ? cheat_xml_value(xml, xml_end, black_key, &width) : NULL;

                while (width && (*v == ' ' || *v == '\t')) { v++; width--; }
                while (width && (v[width - 1] == ' ' || v[width - 1] == '\t')) width--;
                memcpy(old_push + 1, &key, sizeof(key));
                memcpy(new_push + 1, &black, sizeof(black));
                if (width == 1 && *v == '1' &&
                    cheat_check(base, image_size, 0x241478, bonus_key, sizeof(bonus_key)) &&
                    cheat_check(base, image_size, 0x2413C0, black_key, sizeof(black_key)) &&
                    cheat_check(base, image_size, 0xAD496, old_push, sizeof(old_push)))
                    write_code(base + 0xAD496, new_push, sizeof(new_push));
                logm("cheats: UnlockAllContent %s", cheat_check(base, image_size, 0xAD496, new_push, sizeof(new_push))
                     ? "applied" : "skipped (game settings or code differ)");
            }
        }
    }
}

static void init_cheats(void)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    unsigned i;

    for (i = 0; i < ARRAYSIZE(cheat_settings); i++)
        if (GetPrivateProfileIntA("Cheats", cheat_settings[i].key, 0, ini_path) == 1)
            cheats |= cheat_settings[i].flag;
    if (!cheats)
        return;

    apply_executable_cheats(base, nt->OptionalHeader.SizeOfImage);
    if (cheats & SCRIPT_CHEATS) {
        real_cheat_close = (CheatCloseHandle)patch_iat("KERNEL32.dll", "CloseHandle", hook_cheat_close);
        if (real_cheat_close)
            real_cheat_read = (CheatReadFile)patch_iat("KERNEL32.dll", "ReadFile", hook_cheat_read);
        if (!real_cheat_read)
            logm("cheats: script changes unavailable (could not hook file reads)");
    }
}
