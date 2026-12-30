/* Game event rumble adapted from CoCFix by Peter Lockett (MIT).
 * Retain motor values, never a pointer to game memory for a later frame. */
typedef DWORD (WINAPI *XInputSetState_t)(DWORD, XINPUT_VIBRATION *);
typedef void (__fastcall *SetMotor_t)(void *, void *, DWORD);
static XInputSetState_t xinput_set;
static SetMotor_t rumble_right, rumble_left;
static SRWLOCK rumble_lock = SRWLOCK_INIT;
static struct {
    const void *source;
    XINPUT_VIBRATION motors;
    DWORD written;
} rumble_sources[32];

static void rumble_record(const XINPUT_VIBRATION *motors, DWORD caller)
{
    UINT i, slot = 0;
    DWORD now = GetTickCount();
    if (!cfg.pad_rumble || (caller >= 0x4CC900 && caller < 0x4CCD00) ||
        (caller >= 0x475700 && caller < 0x475900))
        return;
    AcquireSRWLockExclusive(&rumble_lock);
    for (i = 0; i < ARRAYSIZE(rumble_sources); i++) {
        if (rumble_sources[i].source == motors) { slot = i; break; }
        if (!rumble_sources[i].source || now - rumble_sources[i].written > now - rumble_sources[slot].written)
            slot = i;
    }
    rumble_sources[slot].source = motors;
    rumble_sources[slot].motors = *motors;
    rumble_sources[slot].written = now;
    ReleaseSRWLockExclusive(&rumble_lock);
}

static void __fastcall Hook_RumbleRight(void *motors, void *unused, DWORD value)
{
    rumble_right(motors, unused, value);
    rumble_record((const XINPUT_VIBRATION *)motors, (DWORD)_ReturnAddress());
}

static void __fastcall Hook_RumbleLeft(void *motors, void *unused, DWORD value)
{
    rumble_left(motors, unused, value);
    rumble_record((const XINPUT_VIBRATION *)motors, (DWORD)_ReturnAddress());
}

static void rumble_install(HMODULE xinput)
{
    static const BYTE set_right[] = { 0x66,0x8B,0x44,0x24,0x04,0x66,0x89,0x41,0x02 };
    static const BYTE set_left[] = { 0x66,0x8B,0x44,0x24,0x04,0x66,0x89,0x01 };
    xinput_set = (XInputSetState_t)GetProcAddress(xinput, "XInputSetState");
    if (!xinput_set)
        return;
    rumble_right = (SetMotor_t)install_detour(0x4CD870, set_right, sizeof(set_right), Hook_RumbleRight);
    rumble_left = (SetMotor_t)install_detour(0x4CD880, set_left, sizeof(set_left), Hook_RumbleLeft);
    logm("XInput rumble: %s", rumble_right && rumble_left ? "available" : "game setters differ");
}

static void rumble_frame(BOOL focused)
{
    static int last_pad = -1;
    static XINPUT_VIBRATION last;
    XINPUT_VIBRATION value = { 0, 0 }, stop = { 0, 0 };
    int slot = cfg.pad && cfg.pad_rumble && focused && pad_index >= 0 && pad_index < 4 ? pad_index : -1;
    if (!xinput_set || !rumble_right || !rumble_left)
        return;
    AcquireSRWLockExclusive(&rumble_lock);
    if (slot >= 0) {
        UINT i;
        DWORD now = GetTickCount();
        double left, right;
        for (i = 0; i < ARRAYSIZE(rumble_sources); i++) {
            if (!rumble_sources[i].source || now - rumble_sources[i].written > 2000)
                continue;
            if (rumble_sources[i].motors.wLeftMotorSpeed > value.wLeftMotorSpeed)
                value.wLeftMotorSpeed = rumble_sources[i].motors.wLeftMotorSpeed;
            if (rumble_sources[i].motors.wRightMotorSpeed > value.wRightMotorSpeed)
                value.wRightMotorSpeed = rumble_sources[i].motors.wRightMotorSpeed;
        }
        left = value.wLeftMotorSpeed * cfg.rumble_strength;
        right = value.wRightMotorSpeed * cfg.rumble_strength;
        value.wLeftMotorSpeed = left > 65535.0 ? 65535 : (WORD)left;
        value.wRightMotorSpeed = right > 65535.0 ? 65535 : (WORD)right;
    } else {
        ZeroMemory(rumble_sources, sizeof(rumble_sources));
    }
    if (last_pad >= 0 && last_pad != slot)
        xinput_set((DWORD)last_pad, &stop);
    if (slot >= 0 && (slot != last_pad || value.wLeftMotorSpeed != last.wLeftMotorSpeed ||
        value.wRightMotorSpeed != last.wRightMotorSpeed))
        xinput_set((DWORD)slot, &value);
    last_pad = slot;
    last = value;
    ReleaseSRWLockExclusive(&rumble_lock);
}
