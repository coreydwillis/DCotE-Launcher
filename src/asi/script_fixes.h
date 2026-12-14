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

static void put_jump(BYTE *at, void *to)
{
    BYTE jump[5] = { 0xE9 };
    DWORD rel = (DWORD)to - ((DWORD)at + 5);
    memcpy(jump + 1, &rel, 4);
    write_code(at, jump, 5);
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
    put_jump(base + 0x1C00E9, no_waypoints);
    logm("scripts: GetWaypointsInRange guard installed");
}

/* Each character has a list of 8 attackers and one of 8 melee threats. The checks for a full list do nothing in the
 * release build, so a ninth attacker wrote before its list, and a ninth threat over the list's own count. Leave it out:
 * an attacker's place is free again a moment after its last attack, and the threats are counted anew each time. */
static BYTE *attacker_add, *threat_add;

/* 0x592971: eax is the first free place of the list, or -1 */
static __declspec(naked) void check_attackers(void)
{
    __asm {
        test eax, eax
        js full
        xorps xmm0, xmm0
        mov edi, eax
        jmp dword ptr [attacker_add]
    full:
        pop edi
        pop esi
        pop ebp
        pop ecx
        ret 8
    }
}

/* 0x592D4C: the list at esi has 7 threats or more */
static __declspec(naked) void check_threats(void)
{
    __asm {
        cmp dword ptr [esi + 0E0h], 8
        jae full
        jmp dword ptr [threat_add]
    full:
        pop esi
        ret 4
    }
}

static void patch_attackers(BYTE *base, DWORD size)
{
    /* xorps xmm0, xmm0; mov edi, eax; lea eax, [eax+eax*4]; lea eax, [esi+eax*4+18h] */
    static const BYTE attacker[] = { 0x0F, 0x57, 0xC0, 0x8B, 0xF8, 0x8D, 0x04, 0x80, 0x8D, 0x44, 0x86, 0x18 };
    /* cmp dword [esi+0E0h], 7; jb; push 3E2h */
    static const BYTE threat[] = {
        0x83, 0xBE, 0xE0, 0x00, 0x00, 0x00, 0x07, 0x72, 0x17, 0x68, 0xE2, 0x03, 0x00, 0x00
    };
    if (!cheat_check(base, size, 0x192971, attacker, sizeof(attacker)) ||
        !cheat_check(base, size, 0x192D43, threat, sizeof(threat)))
        return;
    attacker_add = base + 0x192976;
    threat_add = base + 0x192D63;
    put_jump(base + 0x192971, check_attackers);
    put_jump(base + 0x192D4C, check_threats);
    logm("scripts: attacker and threat list guards installed");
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
    patch_attackers(base, size);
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
