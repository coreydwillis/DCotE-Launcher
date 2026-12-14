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

/* GetWaypointsInRange (0x5C00A0) is asked for the combat positions near a character. A level without an .AI3 file has
 * none, and a character can stand outside every zone. The check of the zone only writes a message in a debug build, and
 * the game then crashes. Answer with no positions, as the game does when none is near: the character goes straight to
 * its target. The result has 16 words of bits, then 8 (the bytes of a block) and 512 (the number of bits). */
static BYTE *waypoints_end;

static __declspec(naked) void no_waypoints(void)
{
    __asm {
        mov ebx, [esp + 1Ch]
        mov edi, ebx
        xor eax, eax
        mov ecx, 16
        rep stosd
        mov dword ptr [ebx + 40h], 8
        mov dword ptr [ebx + 44h], 200h
        jmp dword ptr [waypoints_end]
    }
}

static void patch_waypoints(BYTE *base, DWORD size)
{
    /* cmp edi, edx; jb; push 157h (the failed check) ... pop edi; pop esi; mov eax, ebx; pop ebx; add esp, 0Ch; ret 10h */
    static const BYTE zone_check[] = { 0x3B, 0xFA, 0x72, 0x17, 0x68, 0x57, 0x01, 0x00, 0x00 };
    static const BYTE end[] = { 0x5F, 0x5E, 0x8B, 0xC3, 0x5B, 0x83, 0xC4, 0x0C, 0xC2, 0x10, 0x00 };
    if (!cheat_check(base, size, 0x1C00E5, zone_check, sizeof(zone_check)) ||
        !cheat_check(base, size, 0x1C0120, end, sizeof(end)))
        return;
    waypoints_end = base + 0x1C0120;
    {
        BYTE jump[5] = { 0xE9 };
        DWORD rel = (DWORD)no_waypoints - ((DWORD)base + 0x1C00E9 + 5);
        memcpy(jump + 1, &rel, 4);
        write_code(base + 0x1C00E9, jump, 5);
    }
    logm("scripts: GetWaypointsInRange guard installed");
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
    patch_waypoints(base, size);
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
    if (known_game(nt))
        patch_script_fixes(base, nt->OptionalHeader.SizeOfImage);
}
