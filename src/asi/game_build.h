/* Which build of the game this is.
 *
 * GOG's and Steam's CoCMainWin32.exe are the same 1.0(A) build: same linker time, data, resources and imports. Steam's
 * copy protection adds a .bind section and keeps .text encrypted until its own check has passed, long after this DLL
 * was loaded. So with Steam's exe everything here waits for the first Windows call that the game's own startup code
 * makes (GetVersionExA at 0x47AE0C). By then the code is readable, and nothing of the game has run. */

#define GAME_TIMESTAMP 0x43F60CAC
#define GOG_IMAGE_SIZE 0x4E4FB0
#define GAME_CODE_SIZE 0x2264D5
#define GAME_CODE_SUM 0xDD485E17    /* FNV-1a of .text */

static BOOL same_code;              /* another edition, but .text is the GOG build's */

static BOOL known_game(const IMAGE_NT_HEADERS *nt)
{
    return nt->FileHeader.TimeDateStamp == GAME_TIMESTAMP && (nt->OptionalHeader.SizeOfImage == GOG_IMAGE_SIZE || same_code);
}

static const IMAGE_SECTION_HEADER *game_section(const IMAGE_NT_HEADERS *nt, const char *name)
{
    const IMAGE_SECTION_HEADER *s = IMAGE_FIRST_SECTION(nt);
    WORD i;

    for (i = 0; i < nt->FileHeader.NumberOfSections; i++, s++)
        if (strncmp((const char *)s->Name, name, sizeof(s->Name)) == 0)
            return s;
    return NULL;
}

/* The program starts in Steam's section, so the game's code can't be read or changed yet. */
static BOOL code_locked(const IMAGE_NT_HEADERS *nt)
{
    const IMAGE_SECTION_HEADER *s = game_section(nt, ".bind");

    return s && nt->OptionalHeader.AddressOfEntryPoint - s->VirtualAddress < s->Misc.VirtualSize;
}

static BOOL check_code(const BYTE *base, const IMAGE_NT_HEADERS *nt)
{
    const IMAGE_SECTION_HEADER *s = game_section(nt, ".text");
    DWORD sum = 0x811C9DC5, i;

    if (!s || nt->FileHeader.TimeDateStamp != GAME_TIMESTAMP || s->Misc.VirtualSize != GAME_CODE_SIZE)
        return FALSE;
    for (i = 0; i < GAME_CODE_SIZE; i++)
        sum = (sum ^ base[s->VirtualAddress + i]) * 0x01000193;
    return sum == GAME_CODE_SUM;
}
