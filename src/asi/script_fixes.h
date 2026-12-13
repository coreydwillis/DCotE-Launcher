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

static void init_script_fixes(void)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    static const BYTE lookup_and_read[] = {
        0xE8, 0x08, 0xAD, 0xFF, 0xFF, 0x8B, 0x80, 0x7C, 0x01, 0x00, 0x00
    };
    static const BYTE result_setup[] = { 0xB9, 0x54, 0xA5, 0x8A, 0x00, 0x8B, 0xE8, 0xE8 };
    DWORD size = nt->OptionalHeader.SizeOfImage;
    if (nt->FileHeader.TimeDateStamp != 0x43F60CAC || size != 0x4E4FB0 ||
        !cheat_check(base, size, 0x1B60E3, lookup_and_read, sizeof(lookup_and_read)) ||
        !cheat_check(base, size, 0x1B60F8, result_setup, sizeof(result_setup)))
        return;
    experience_float_zero = base + 0x1B60F8;
    put_call(base + 0x1B60E8, check_experience_float_actor, 1);
    logm("scripts: GetExperienceFloat guard installed");
}
