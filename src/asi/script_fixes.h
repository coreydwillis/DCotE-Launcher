/* GetExperienceFloat assumes the character lookup succeeded. If the actor or
 * its experience state is missing, use the VM's existing zero-value path. */
static BYTE *experience_float_zero;

static __declspec(naked) void check_experience_float_actor(void)
{
    __asm {
        test eax, eax
        jz missing
        mov eax, [eax + 17Ch]
        test eax, eax
        jz missing
        ret
    missing:
        add esp, 4
        jmp dword ptr [experience_float_zero]
    }
}

/* SetVisibility (0x5BBEA0) looks up its character the same way. Without it, return 0 to the script, as the function
 * does for a character that isn't active. */
static BYTE *visibility_set, *visibility_zero;

static __declspec(naked) void check_visibility_actor(void)
{
    __asm {
        add esp, 4
        test eax, eax
        jz missing
        cmp byte ptr [eax + 41h], 0
        jz missing
        jmp dword ptr [visibility_set]
    missing:
        jmp dword ptr [visibility_zero]
    }
}

static void patch_script_fixes(BYTE *base, DWORD size)
{
    static const BYTE lookup_and_read[] = {
        0xE8, 0x08, 0xAD, 0xFF, 0xFF, 0x8B, 0x80, 0x7C, 0x01, 0x00, 0x00
    };
    static const BYTE result_setup[] = { 0xB9, 0x54, 0xA5, 0x8A, 0x00, 0x8B, 0xE8, 0xE8 };
    static const BYTE visibility_check[] = {
        0xE8, 0xD2, 0x4E, 0xFF, 0xFF, 0x80, 0x78, 0x41, 0x00, 0x75, 0x15, 0xB9, 0x54, 0xA5, 0x8A, 0x00
    };
    if (!cheat_check(base, size, 0x1B60E3, lookup_and_read, sizeof(lookup_and_read)) ||
        !cheat_check(base, size, 0x1B60F8, result_setup, sizeof(result_setup)))
        return;
    experience_float_zero = base + 0x1B60F8;
    put_call(base + 0x1B60E8, check_experience_float_actor, 1);
    logm("scripts: GetExperienceFloat guard installed");
    if (cheat_check(base, size, 0x1BBF19, visibility_check, sizeof(visibility_check))) {
        visibility_set = base + 0x1BBF39;
        visibility_zero = base + 0x1BBF24;
        put_call(base + 0x1BBF1E, check_visibility_actor, 1);
        logm("scripts: SetVisibility guard installed");
    }
}

static void init_script_fixes(void)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    if (nt->FileHeader.TimeDateStamp == 0x43F60CAC && nt->OptionalHeader.SizeOfImage == 0x4E4FB0)
        patch_script_fixes(base, nt->OptionalHeader.SizeOfImage);
}
