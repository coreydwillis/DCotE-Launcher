/*
 * Call of Cthulhu: Dark Corners of the Earth - HD Patch: CoCHD.asi
 * Loaded by the Ultimate ASI Loader (Engine\dinput8.dll) from Engine\scripts\, next to
 * the launcher's own resolution and UI fixes. Settings: Engine\scripts\CoCHD.ini, read at game start.
 *
 * 1. Resolution: the game reads ScreenWidth/ScreenHeight/RefreshRate with SHGetValueA from
 *    HKCU\...\Call Of Cthulhu DCoTE\Settings. With [Display] Resolution=auto these reads return
 *    the monitor's own resolution, so the game always matches the screen, however it is started
 *    (launcher, GOG Galaxy, the exe). UI draw hooks remap menus, text, and the cursor into a centred 4:3 band
 *    before the game packs pixel coordinates into 16-bit vertices. Automatic mode uses the monitor's
 *    full resolution. An explicit WxH in the ini is used as is.
 *
 * 2. Display mode: [Display] Mode = fullscreen | borderless | windowed. The device is always
 *    windowed: the game resets the device on every focus change without releasing its
 *    D3DPOOL_DEFAULT resources, so an exclusive device crashes on Alt+Tab (Reset fails with
 *    D3DERR_INVALIDCALL). "fullscreen" is a borderless window covering the monitor, which is
 *    switched to 60 Hz at its own resolution for as long as the game runs (temporary mode,
 *    Windows restores it when the game ends); borderless keeps the desktop refresh rate. Resets
 *    that would change nothing are answered without touching the device. The window is pinned
 *    (the game shrinks it to the back buffer otherwise), Direct3D scales the back buffer up.
 *    Unsupported MSAA levels are dropped instead of letting device creation fail.
 *
 * 3. 60 fps by default: higher rates are available. Fullscreen at 60 Hz
 *    paces through vsync; everything else goes through a precise frame limiter (high
 *    resolution waitable timer + short spin) before Present.
 *
 * 4. Anisotropic filtering: [Display] Anisotropy=N turns linear minification into anisotropic.
 *
 * 5. Mouse look. DirectInput runs the mouse in exclusive mode, so the counts are raw (no
 *    Windows acceleration). The player view (CoCRotationController, "RotateSpeed" 400) then
 *    turns per frame by
 *        counts / 65535 * slider (0.2 .. 2.0) * 400 * (frame time * 60)   radians
 *    which is ~0.35 deg per count at the default slider: made for 400 DPI mice. With a modern
 *    mouse even the lowest slider step is far too fast and the steps are coarse. The frame
 *    time factor also makes the same hand movement turn more or less depending on the frame
 *    rate. Fixes (code patched in memory by signature, the exe stays untouched):
 *      a) frame time factor -> 1.0: every count turns the view by the same angle, always
 *      b) the four look-direction scales (1/65535) point to own values:
 *         [Mouse] Mode=sens  -> 0.022 deg x [Mouse] Sens per count, the Counter-Strike scale (slider ignored)
 *         [Mouse] Mode=cm360 -> exact centimetres per 360 deg at [Mouse] DPI (slider ignored)
 *         [Mouse] Mode=scale -> [Mouse] Scale x the game's own slider
 *
 * 6. Gamepad. The PC version only knows keyboard and mouse (the Xbox pad code was not ported).
 *    An XInput pad is read in the game's own DirectInput polls and turned into the keys and
 *    mouse buttons the player has bound (Documents\Bethesda\Call of Cthulhu\Options\
 *    Configuration.Data, re-read when it changes), so key bindings apply to the pad as well.
 *    In play the left stick walks, the right stick turns the view (degrees per second, through
 *    the same look scale as the mouse); in menus both sticks move the menu cursor, A clicks,
 *    B / Start go back. "In play" = the player's look controller ran within the last 300 ms.
 *
 * 7. Save names. A save is a folder "<chapter> <date> <time>" in Documents\Bethesda\Call of Cthulhu,
 *    the time from GetTimeFormatA in the user's long time format. With a 12-hour format
 *    ("h:mm:ss tt") saves are not overwritten once every slot is full; with "H:mm:ss" they are.
 *    [Game] SaveTime24h=1 answers that one call with "H:mm:ss", whatever Windows is set to.
 *    Save names are also limited to 63 characters (HfeStorage eMaxNameSize); the 24-hour time
 *    keeps them 3 characters shorter. With [Debug] Log=1 every folder and file the game creates
 *    or deletes under Documents\Bethesda is logged, so a failed overwrite shows up in the log.
 *
 * 8. Mod packs. When <game>\mods exists (the launcher's Mods tab writes the ticked DCoTE-mods packs
 *    into it), a file the game opens as "..\X" is read from <game>\mods\X if that is there, and
 *    mods\Settings\<name>.xml replaces one of the settings XMLs built into the exe (weapons, inventory,
 *    AI, ...), written into memory before the game starts. Same layout as sucklead's DCoTEHook.
 *
 * Diagnostics: [Debug] Log=1 writes Engine\scripts\CoCHD.log.
 *
 * Build (x86): see build.ps1
 */
#include <winsock2.h>  /* before windows.h, for the multiplayer preview */
#include <windows.h>
#include <mmsystem.h>
#include <d3d9.h>
#include <d3dcompiler.h>  /* types only; D3DCompile is loaded from the system DLL */
#include <xinput.h>
#include <setupapi.h>
#include <hidsdi.h>
#include <shlobj.h>
#include <intrin.h>
#include <dbghelp.h>
#include <stdio.h>
#include <stdlib.h>
#include <math.h>
#include "sony_pad.h"
#include "game_build.h"

/* DirectInput's mouse state (dinput.h is not needed for anything else) */
typedef struct { LONG lX, lY, lZ; BYTE rgbButtons[4]; } DIMOUSESTATE;

/* ---- settings ------------------------------------------------------------------------------ */

enum { MODE_FULLSCREEN, MODE_BORDERLESS, MODE_WINDOWED };
enum { MOUSE_OFF, MOUSE_CM360, MOUSE_SCALE, MOUSE_SENS };

static struct {
    BOOL res_auto;
    DWORD width, height;      /* used when not auto */
    int mode;
    DWORD refresh;            /* 0 = auto */
    BOOL vsync, pillarbox_videos;
    int fps;                  /* frame limit, 0 = off */
    int anisotropy;
    int mouse;
    double cm360, dpi, scale, yratio, sens;
    BOOL fix_frametime;
    BOOL pad;
    double pad_look, pad_deadzone, pad_curve, pad_cursor;
    BOOL pad_invert, pad_analog, pad_rumble, pad_lean;
    double rumble_strength;
    BOOL game_gamma;          /* apply the game's gamma ramp ourselves (windowed devices ignore it) */
    BOOL save_time_24h;       /* save names always with a 24-hour time (12-hour breaks overwriting) */
    BOOL allow_legal_skip, save_notice_placement;
    int loading_time;         /* seconds a loading screen with hints stays up; 0 = as in the game, -1 = until a button */
    BOOL xbox_lighting, xbox_brightness, single_core, lamp_glow;
    int character_lighting; /* 0 follows the preset, 1 PC, 2 Xbox */
    UINT character_specular;
    double fov_scale, cursor_scale;
    BOOL log, audio_headphones, audio_surround, audio_trace, crash_report, crash_dump;
} cfg;
static BOOL czech_dub;

/* film grain on/off ([Display] FilmGrain), read by the naked grain_wrap */
static volatile LONG grain_on = 1;
/* [Debug] PostEffectsOff: bit n skips post-effect type n (experiments, see post_effect_wrap) */
static volatile LONG post_effects_off;

static HMODULE self;
static volatile LONG di_counts_x, di_counts_y, di_polls, di_keys, di_fail; /* diagnostics */
static char ini_path[MAX_PATH], log_path[MAX_PATH];
static FILE *log_file;

static void logm(const char *fmt, ...)
{
    va_list ap;

    if (!log_file)
        return;
    va_start(ap, fmt);
    vfprintf(log_file, fmt, ap);
    va_end(ap);
    fputc('\n', log_file);
    fflush(log_file);
}

static double ini_double(const char *sec, const char *key, double def)
{
    char buf[64];

    GetPrivateProfileStringA(sec, key, "", buf, sizeof(buf), ini_path);
    return buf[0] ? atof(buf) : def;
}

static void load_accessibility(void);

static void load_settings(void)
{
    char buf[64], *slash;

    GetModuleFileNameA(self, ini_path, MAX_PATH);
    slash = strrchr(ini_path, '\\');
    lstrcpyA(log_path, ini_path);
    lstrcpyA(slash ? slash + 1 : ini_path, "CoCHD.ini");
    slash = strrchr(log_path, '\\');
    lstrcpyA(slash ? slash + 1 : log_path, "CoCHD.log");

    GetPrivateProfileStringA("Display", "Resolution", "auto", buf, sizeof(buf), ini_path);
    cfg.res_auto = lstrcmpiA(buf, "auto") == 0;
    if (!cfg.res_auto && sscanf(buf, "%lux%lu", &cfg.width, &cfg.height) != 2)
        cfg.res_auto = TRUE;
    GetPrivateProfileStringA("Display", "Mode", "fullscreen", buf, sizeof(buf), ini_path);
    cfg.mode = lstrcmpiA(buf, "borderless") == 0 ? MODE_BORDERLESS : lstrcmpiA(buf, "windowed") == 0 ? MODE_WINDOWED : MODE_FULLSCREEN;
    GetPrivateProfileStringA("Display", "RefreshRate", "auto", buf, sizeof(buf), ini_path);
    cfg.refresh = lstrcmpiA(buf, "auto") == 0 ? 0 : (DWORD)atoi(buf);
    cfg.vsync = GetPrivateProfileIntA("Display", "VSync", 1, ini_path) != 0;
    cfg.pillarbox_videos = GetPrivateProfileIntA("Display", "PillarboxVideos", 1, ini_path) != 0;
    cfg.fps = GetPrivateProfileIntA("Display", "FPSLimit", 60, ini_path);
    if (cfg.fps <= 0)
        cfg.fps = 60;
    cfg.fps = min(cfg.fps, 240);
    cfg.anisotropy = GetPrivateProfileIntA("Display", "Anisotropy", 16, ini_path);
    grain_on = GetPrivateProfileIntA("Display", "FilmGrain", 1, ini_path) != 0;
    cfg.game_gamma = GetPrivateProfileIntA("Display", "GameGamma", 1, ini_path) != 0;

    GetPrivateProfileStringA("Enhancements", "Lighting", "PC", buf, sizeof(buf), ini_path);
    cfg.xbox_lighting = lstrcmpiA(buf, "Xbox") == 0;
    GetPrivateProfileStringA("Enhancements", "CharacterLighting", "Follow", buf, sizeof(buf), ini_path);
    cfg.character_lighting = lstrcmpiA(buf, "Xbox") == 0 ? 2 : lstrcmpiA(buf, "PC") == 0 ? 1 : 0;
    cfg.character_specular = GetPrivateProfileIntA("Enhancements", "CharacterSpecular", 100, ini_path);
    if (cfg.character_specular > 100)
        cfg.character_specular = 100;
    GetPrivateProfileStringA("Enhancements", "Brightness", "PC", buf, sizeof(buf), ini_path);
    cfg.xbox_brightness = lstrcmpiA(buf, "Xbox") == 0;
    cfg.single_core = GetPrivateProfileIntA("Enhancements", "SingleCore", 0, ini_path) != 0;
    cfg.lamp_glow = GetPrivateProfileIntA("Enhancements", "LampGlow", 1, ini_path) != 0;
    cfg.fov_scale = ini_double("Enhancements", "FovScale", 1.0);
    if (!(cfg.fov_scale >= 0.50 && cfg.fov_scale <= 1.60))
        cfg.fov_scale = 1.0;
    cfg.cursor_scale = ini_double("Enhancements", "CursorScale", 0.0);
    if (!(cfg.cursor_scale >= 1.0 && cfg.cursor_scale <= 8.0))
        cfg.cursor_scale = 0.0;

    GetPrivateProfileStringA("Mouse", "Mode", "sens", buf, sizeof(buf), ini_path);
    cfg.mouse = lstrcmpiA(buf, "off") == 0 ? MOUSE_OFF : lstrcmpiA(buf, "scale") == 0 ? MOUSE_SCALE :
                lstrcmpiA(buf, "cm360") == 0 ? MOUSE_CM360 : MOUSE_SENS;
    cfg.sens = ini_double("Mouse", "Sens", 2.0);
    cfg.cm360 = ini_double("Mouse", "Cm360", 30.0);
    cfg.dpi = ini_double("Mouse", "DPI", 1600.0);
    cfg.scale = ini_double("Mouse", "Scale", 0.25);
    cfg.yratio = ini_double("Mouse", "YRatio", 1.0);
    cfg.fix_frametime = GetPrivateProfileIntA("Mouse", "FrameIndependent", 1, ini_path) != 0;
    if (cfg.sens <= 0) cfg.sens = 2.0;
    if (cfg.cm360 <= 0.5) cfg.cm360 = 30.0;
    if (cfg.dpi < 50) cfg.dpi = 1600.0;
    if (cfg.scale <= 0) cfg.scale = 1.0;
    if (cfg.yratio <= 0) cfg.yratio = 1.0;

    cfg.save_time_24h = GetPrivateProfileIntA("Game", "SaveTime24h", 1, ini_path) != 0;
    cfg.allow_legal_skip = GetPrivateProfileIntA("Game", "AllowLegalSkip", 1, ini_path) != 0;
    cfg.loading_time = (int)GetPrivateProfileIntA("Game", "LoadingScreenTime", 10, ini_path);
    cfg.loading_time = max(-1, min(cfg.loading_time, 60));
    cfg.save_notice_placement = GetPrivateProfileIntA("Game", "SaveNoticePlacement", 1, ini_path) != 0;

    cfg.pad = GetPrivateProfileIntA("Pad", "Enabled", 1, ini_path) != 0;
    cfg.pad_look = ini_double("Pad", "LookSpeed", 200.0);
    cfg.pad_deadzone = ini_double("Pad", "Deadzone", 0.24);
    cfg.pad_curve = ini_double("Pad", "Curve", 2.0);
    cfg.pad_cursor = ini_double("Pad", "CursorSpeed", 0.0);
    cfg.pad_invert = GetPrivateProfileIntA("Pad", "InvertY", 0, ini_path) != 0;
    cfg.pad_rumble = GetPrivateProfileIntA("Pad", "Rumble", 1, ini_path) != 0;
    cfg.pad_lean = GetPrivateProfileIntA("Pad", "AnalogLean", 0, ini_path) != 0;
    cfg.rumble_strength = ini_double("Pad", "RumbleStrength", 1.0);
    if (!(cfg.rumble_strength >= 0.0 && cfg.rumble_strength <= 2.0))
        cfg.rumble_strength = 1.0;
    cfg.pad_analog = GetPrivateProfileIntA("Pad", "AnalogWalk", 1, ini_path) != 0;
    if (cfg.pad_look <= 0) cfg.pad_look = 200.0;
    if (cfg.pad_deadzone < 0.05 || cfg.pad_deadzone > 0.6) cfg.pad_deadzone = 0.24;
    if (cfg.pad_curve < 1.0 || cfg.pad_curve > 4.0) cfg.pad_curve = 2.0;

    cfg.log = GetPrivateProfileIntA("Debug", "Log", 0, ini_path) != 0;
    cfg.audio_headphones = GetPrivateProfileIntA("Audio", "Headphones", 0, ini_path) == 1;
    cfg.audio_surround = !cfg.audio_headphones && GetPrivateProfileIntA("Audio", "Surround", 0, ini_path) == 1;
    czech_dub = GetPrivateProfileIntA("Audio", "CzechDub", 0, ini_path) == 1;
    cfg.audio_trace = GetPrivateProfileIntA("Debug", "AudioTrace", 0, ini_path) != 0;
    cfg.crash_report = GetPrivateProfileIntA("Debug", "CrashReport", 1, ini_path) != 0;
    cfg.crash_dump = GetPrivateProfileIntA("Debug", "CrashDump", 0, ini_path) != 0;
    GetPrivateProfileStringA("Debug", "PostEffectsOff", "0", buf, sizeof(buf), ini_path);
    post_effects_off = (LONG)strtoul(buf, NULL, 0);
    load_accessibility();
}

/* ---- helpers ------------------------------------------------------------------------------- */

static void write_code(void *at, const void *bytes, SIZE_T n)
{
    DWORD old;

    if (VirtualProtect(at, n, PAGE_EXECUTE_READWRITE, &old)) {
        memcpy(at, bytes, n);
        VirtualProtect(at, n, old, &old);
        FlushInstructionCache(GetCurrentProcess(), at, n);
    }
}

static void *patch_vtable(void *obj, int slot, void *hook)
{
    void **vtbl = *(void ***)obj;
    void *orig = vtbl[slot];

    if (orig == hook)
        return NULL;
    write_code(&vtbl[slot], &hook, sizeof(hook));
    return orig;
}

#include "xbox_lighting.h"
#include "multiplayer.h"

/* Replace an import of the game exe; returns the original function or NULL. */
static void *patch_iat(const char *dll, const char *name, void *hook)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    IMAGE_DATA_DIRECTORY dir = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT];
    IMAGE_IMPORT_DESCRIPTOR *imp;

    if (!dir.VirtualAddress)
        return NULL;
    for (imp = (IMAGE_IMPORT_DESCRIPTOR *)(base + dir.VirtualAddress); imp->Name; imp++) {
        IMAGE_THUNK_DATA *names, *funcs;

        if (lstrcmpiA((char *)(base + imp->Name), dll) != 0)
            continue;
        names = (IMAGE_THUNK_DATA *)(base + (imp->OriginalFirstThunk ? imp->OriginalFirstThunk : imp->FirstThunk));
        funcs = (IMAGE_THUNK_DATA *)(base + imp->FirstThunk);
        for (; names->u1.AddressOfData; names++, funcs++) {
            IMAGE_IMPORT_BY_NAME *ibn;
            void *orig;

            if (IMAGE_SNAP_BY_ORDINAL(names->u1.Ordinal))
                continue;
            ibn = (IMAGE_IMPORT_BY_NAME *)(base + names->u1.AddressOfData);
            if (lstrcmpA((char *)ibn->Name, name) != 0)
                continue;
            orig = (void *)funcs->u1.Function;
            write_code(&funcs->u1.Function, &hook, sizeof(hook));
            return orig;
        }
    }
    return NULL;
}

static BYTE *code_range(DWORD *size)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);

    *size = nt->OptionalHeader.SizeOfCode;
    return base + nt->OptionalHeader.BaseOfCode;
}

/* Byte pattern search; '?' in the mask = any byte. Returns the n-th match (0-based) or NULL. */
static BYTE *find(const char *pat, const char *mask, int nth)
{
    DWORD size, i, j, len = (DWORD)strlen(mask);
    BYTE *code = code_range(&size);

    for (i = 0; i + len <= size; i++) {
        for (j = 0; j < len; j++)
            if (mask[j] != '?' && code[i + j] != (BYTE)pat[j])
                break;
        if (j == len && nth-- == 0)
            return code + i;
    }
    return NULL;
}

static BYTE *call_target(BYTE *call)
{
    return call + 5 + *(LONG *)(call + 1);
}

/* singleton getters end with "mov eax, imm32; ret": the object's address */
static BYTE *singleton(BYTE *getter)
{
    int i;

    for (i = 0; i < 64; i++)
        if (getter[i] == 0xB8 && getter[i + 5] == 0xC3)
            return *(BYTE **)(getter + i + 1);
    return NULL;
}

/* ---- display mode selection ---------------------------------------------------------------- */

static DWORD mon_w, mon_h, mon_hz;   /* desktop mode of the primary monitor */
static DWORD game_w, game_h, game_hz;
#define WINDOWED_STYLE (WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX | WS_VISIBLE)

/* Window mode with Resolution=auto: the largest size in the monitor's shape that fits with its title bar */
static void fit_window(void)
{
    RECT work, frame = { 0, 0, 0, 0 };
    LONG w, h;

    if (!SystemParametersInfoA(SPI_GETWORKAREA, 0, &work, 0) || !AdjustWindowRect(&frame, WINDOWED_STYLE, FALSE))
        return;
    w = work.right - work.left - (frame.right - frame.left);
    h = work.bottom - work.top - (frame.bottom - frame.top);
    if (w < 640 || h < 480 || !mon_w || !mon_h)
        return;
    if ((LONGLONG)w * mon_h > (LONGLONG)h * mon_w)
        w = MulDiv(h, mon_w, mon_h);
    else
        h = MulDiv(w, mon_h, mon_w);
    if (w < 640 || h < 480)
        return;
    game_w = w & ~7;
    game_h = h & ~1;
}

static BOOL mode_exists(DWORD w, DWORD h, DWORD hz)
{
    DEVMODEA dm;
    DWORD i;

    for (i = 0; ZeroMemory(&dm, sizeof(dm)), dm.dmSize = sizeof(dm), EnumDisplaySettingsA(NULL, i, &dm); i++)
        if (dm.dmPelsWidth == w && dm.dmPelsHeight == h && (!hz || dm.dmDisplayFrequency == hz) && dm.dmBitsPerPel == 32)
            return TRUE;
    return FALSE;
}

static void choose_mode(void)
{
    DEVMODEA dm;
    DWORD i;

    ZeroMemory(&dm, sizeof(dm));
    dm.dmSize = sizeof(dm);
    EnumDisplaySettingsA(NULL, ENUM_CURRENT_SETTINGS, &dm);
    mon_w = dm.dmPelsWidth;
    mon_h = dm.dmPelsHeight;
    mon_hz = dm.dmDisplayFrequency;

    if (!cfg.res_auto) {
        game_w = cfg.width;
        game_h = cfg.height;
    } else {
        game_w = mon_w;
        game_h = mon_h;
        if (cfg.mode == MODE_WINDOWED)
            fit_window();
    }

    /*
     * Fullscreen: the monitor keeps its resolution and runs at 60 Hz while the game is in front
     * (else a multiple of 60, paced by the limiter). The device itself is windowed, because the
     * game cannot recover a lost exclusive device (Alt+Tab: Reset fails, the game crashes).
     */
    game_hz = 0;
    if (cfg.mode == MODE_FULLSCREEN) {
        static const DWORD prefer[] = { 60, 120, 180, 240, 0 };
        if (cfg.refresh && mode_exists(mon_w, mon_h, cfg.refresh))
            game_hz = cfg.refresh;
        /* above 60 fps the monitor has to keep up: its own rate, or the lowest one that does */
        if (!game_hz && (cfg.fps > 60)) {
            DEVMODEA dm;
            DWORD m;
            if (mon_hz + 1 >= (DWORD)cfg.fps)
                game_hz = mon_hz;
            ZeroMemory(&dm, sizeof(dm));
            dm.dmSize = sizeof(dm);
            for (m = 0; mon_hz + 1 < (DWORD)cfg.fps && EnumDisplaySettingsA(NULL, m, &dm); m++)
                if (dm.dmPelsWidth == mon_w && dm.dmPelsHeight == mon_h && dm.dmDisplayFrequency + 1 >= (DWORD)cfg.fps &&
                    (!game_hz || dm.dmDisplayFrequency < game_hz))
                    game_hz = dm.dmDisplayFrequency;
            if (!game_hz)
                game_hz = mon_hz;
        }
        for (i = 0; !game_hz && prefer[i]; i++)
            if (mode_exists(mon_w, mon_h, prefer[i]))
                game_hz = prefer[i];
        if (!game_hz)
            game_hz = mon_hz;
    }
    logm("monitor %lux%lu@%lu -> game %lux%lu, display %luHz (%s)", mon_w, mon_h, mon_hz, game_w, game_h, game_hz,
         cfg.mode == MODE_FULLSCREEN ? "fullscreen" : cfg.mode == MODE_BORDERLESS ? "borderless" : "windowed");
}

/* GUI coordinates are laid out for the full back buffer. Map them into a centred 4:3 band before
 * the game's own UI renderer packs the coordinates. */
#define GUI_RECT_FN 0x4E1210
#define GUI_TEXT_FN 0x4E0A50
static float ui_scale = 1.0f, ui_offset, ui_width;
static DWORD ui_backbuffer_w, ui_backbuffer_h;
static float ui_rect_pack_scale = 10.0f;
static BOOL ui_rect_pack_hooked;
static volatile LONG ui_in_text;
typedef void (__cdecl *GuiDrawRect_t)(void *, float *, float *, void *, void *, void *);
/* Fastcall with a dummy EDX slot preserves the original thiscall ABI in C. */
typedef void (__fastcall *GuiDrawText_t)(void *, void *, void *, unsigned, float, float, void *, void *);
typedef HRESULT (STDMETHODCALLTYPE *SetVertexShaderConstantF_t)(IDirect3DDevice9 *, UINT, const float *, UINT);
static GuiDrawRect_t real_GuiDrawRect;
static GuiDrawText_t real_GuiDrawText;
static SetVertexShaderConstantF_t real_SetVertexShaderConstantF;

/* The mouse cursor is drawn as a small pre-transformed D3D9 quad, outside the GUI-coordinate hooks. */
typedef HRESULT (STDMETHODCALLTYPE *SetFVF_t)(IDirect3DDevice9 *, DWORD);
typedef HRESULT (STDMETHODCALLTYPE *SetVertexShader_t)(IDirect3DDevice9 *, IDirect3DVertexShader9 *);
typedef HRESULT (STDMETHODCALLTYPE *SetStreamSource_t)(IDirect3DDevice9 *, UINT, IDirect3DVertexBuffer9 *, UINT, UINT);
typedef HRESULT (STDMETHODCALLTYPE *DrawPrimitive_t)(IDirect3DDevice9 *, D3DPRIMITIVETYPE, UINT, UINT);
typedef HRESULT (STDMETHODCALLTYPE *DrawPrimitiveUP_t)(IDirect3DDevice9 *, D3DPRIMITIVETYPE, UINT, const void *, UINT);
static SetFVF_t real_SetFVF;
static SetVertexShader_t real_SetVertexShader;
static SetStreamSource_t real_SetStreamSource;
static DrawPrimitive_t real_DrawPrimitive;
static DrawPrimitiveUP_t real_DrawPrimitiveUP;
static DWORD ui_fvf;
static IDirect3DVertexShader9 *ui_vertex_shader;
static IDirect3DVertexBuffer9 *ui_stream0;
static UINT ui_stream0_offset, ui_stream0_stride;
static IDirect3DBaseTexture9 *ui_texture0;

/* CoCFix's Camera::SetProjection site: only replace the game's own 4:3-ish aspect constant. */
#define CAMERA_SET_PROJECTION 0x4347C0
static const DWORD game_aspect_bits = 0x3FA9ACA5;
typedef void (__fastcall *SetProjection_t)(void *, void *, float, float);
static SetProjection_t real_SetProjection;

/* The player camera calls this wrapper after choosing and interpolating the current FOV. */
#define PLAYER_SET_PROJECTION 0x4352C0
typedef void (__fastcall *SetPlayerProjection_t)(void *, void *, float);
static SetPlayerProjection_t real_SetPlayerProjection;

static float ui_map_x(float x)
{
    return x * ui_scale + ui_offset;
}

static void ui_set_backbuffer(DWORD width, DWORD height)
{
    float band, max_axis;
    if (!width) width = game_w;
    if (!height) height = game_h;
    if (!width || !height) return;
    ui_backbuffer_w = width;
    ui_backbuffer_h = height;
    ui_width = (float)width;
    max_axis = (float)(width > height ? width : height);
    ui_rect_pack_scale = 10.0f;
    /* Leave room for rectangles that extend past the viewport. */
    while (max_axis * ui_rect_pack_scale > 30000.0f)
        ui_rect_pack_scale *= 0.5f;
    band = (float)height * (4.0f / 3.0f);
    if (band >= ui_width - 1.0f) {
        ui_scale = 1.0f;
        ui_offset = 0.0f;
    } else {
        ui_scale = band / ui_width;
        ui_offset = (ui_width - band) * 0.5f;
    }
}

static void ui_record_backbuffer(IDirect3DDevice9 *dev, const D3DPRESENT_PARAMETERS *pp)
{
    IDirect3DSurface9 *surface = NULL;
    D3DSURFACE_DESC desc;
    DWORD width = pp->BackBufferWidth, height = pp->BackBufferHeight;
    if (SUCCEEDED(IDirect3DDevice9_GetBackBuffer(dev, 0, 0, D3DBACKBUFFER_TYPE_MONO, &surface))) {
        if (SUCCEEDED(IDirect3DSurface9_GetDesc(surface, &desc))) {
            width = desc.Width;
            height = desc.Height;
        }
        IDirect3DSurface9_Release(surface);
    }
    ui_set_backbuffer(width, height);
    ui_fvf = 0;
    ui_vertex_shader = NULL;
    ui_texture0 = NULL;
    ui_stream0 = NULL;
    logm("UI back buffer: %lux%lu, band %.1f..%.1f, rect packing %.3f (%s)",
         ui_backbuffer_w, ui_backbuffer_h, ui_offset, ui_width - ui_offset,
         ui_rect_pack_hooked ? ui_rect_pack_scale : 10.0f,
         ui_rect_pack_hooked ? "adjustable" : "stock");
}

/* A checked x86 detour with a trampoline for the original function. */
static void *install_detour(DWORD address, const BYTE *expected, SIZE_T length, void *hook)
{
    BYTE *target = (BYTE *)address, *trampoline;
    BYTE patch[16];
    DWORD rel;

    if (!length || length > sizeof(patch) || IsBadReadPtr(target, length) || memcmp(target, expected, length) != 0) {
        logm("detour: %08lx bytes do not match, skipped", address);
        return NULL;
    }
    trampoline = (BYTE *)VirtualAlloc(NULL, length + 5, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
    if (!trampoline) {
        logm("detour: %08lx trampoline allocation failed", address);
        return NULL;
    }
    memcpy(trampoline, target, length);
    trampoline[length] = 0xE9;
    rel = address + (DWORD)length - ((DWORD)trampoline + (DWORD)length + 5);
    memcpy(trampoline + length + 1, &rel, 4);
    memset(patch, 0x90, length);
    patch[0] = 0xE9;
    rel = (DWORD)hook - (address + 5);
    memcpy(patch + 1, &rel, 4);
    write_code(target, patch, length);
    return trampoline;
}

static void __cdecl Hook_GuiDrawRect(void *renderer, float *screen, float *uv, void *a4, void *a5, void *a6)
{
    static LONG logged;
    float mapped[4];
    if (screen && ui_scale < 0.9999f && !(screen[0] <= 1.0f && screen[2] >= ui_width - 1.0f)) {
        mapped[0] = ui_map_x(screen[0]); mapped[1] = screen[1];
        mapped[2] = ui_map_x(screen[2]); mapped[3] = screen[3];
        if (InterlockedCompareExchange(&logged, 1, 0) == 0)
            logm("UI rect sample: %.1f..%.1f -> %.1f..%.1f at %lux%lu",
                 screen[0], screen[2], mapped[0], mapped[2], ui_backbuffer_w, ui_backbuffer_h);
        real_GuiDrawRect(renderer, mapped, uv, a4, a5, a6);
        return;
    }
    real_GuiDrawRect(renderer, screen, uv, a4, a5, a6);
}

static void __fastcall Hook_GuiDrawText(void *self, void *edx, void *renderer, unsigned id, float x, float y, void *a5, void *a6)
{
    static LONG logged;
    if (ui_scale < 0.9999f) {
        LONG was_in_text = InterlockedExchange(&ui_in_text, 1);
        if (InterlockedCompareExchange(&logged, 1, 0) == 0)
            logm("UI text sample: x %.1f -> %.1f at %lux%lu", x, ui_map_x(x), ui_backbuffer_w, ui_backbuffer_h);
        real_GuiDrawText(self, NULL, renderer, id, ui_map_x(x), y, a5, a6);
        InterlockedExchange(&ui_in_text, was_in_text);
    } else {
        real_GuiDrawText(self, NULL, renderer, id, x, y, a5, a6);
    }
    (void)edx;
}

static HRESULT STDMETHODCALLTYPE Hook_SetVertexShaderConstantF(IDirect3DDevice9 *dev, UINT start, const float *data, UINT count)
{
    if (data && InterlockedCompareExchange(&ui_in_text, 0, 0) && ui_scale < 0.9999f && start == 95 && count == 1) {
        float mapped[4];
        memcpy(mapped, data, sizeof(mapped));
        mapped[0] *= ui_scale;
        return real_SetVertexShaderConstantF(dev, start, mapped, count);
    }
    return real_SetVertexShaderConstantF(dev, start, data, count);
}

static BOOL called_from_game(DWORD caller)
{
    return caller >= 0x401000 && caller < 0x628000;
}

static UINT primitive_vertices(D3DPRIMITIVETYPE type, UINT primitives)
{
    switch (type) {
    case D3DPT_TRIANGLELIST: return primitives * 3;
    case D3DPT_TRIANGLESTRIP: case D3DPT_TRIANGLEFAN: return primitives + 2;
    case D3DPT_LINELIST: return primitives * 2;
    case D3DPT_LINESTRIP: return primitives + 1;
    default: return primitives;
    }
}

enum { RHW_UNCHANGED, RHW_CURSOR, RHW_VIDEO };

static BOOL ui_is_video_texture(IDirect3DBaseTexture9 *texture)
{
    D3DSURFACE_DESC desc;
    if (!texture || IDirect3DBaseTexture9_GetType(texture) != D3DRTYPE_TEXTURE ||
        FAILED(IDirect3DTexture9_GetLevelDesc((IDirect3DTexture9 *)texture, 0, &desc)) ||
        (desc.Usage & D3DUSAGE_RENDERTARGET))
        return FALSE;
    return (desc.Usage & D3DUSAGE_DYNAMIC) != 0 || desc.Width * 3 == desc.Height * 4;
}

static int map_cursor_vertices(float *vertices, UINT stride, UINT count)
{
    static LONG logged_cursor, logged_video;
    float min_x = 1.0e9f, max_x = -1.0e9f, min_y = 1.0e9f;
    float cursor_scale = ui_backbuffer_h > 720 ? (float)ui_backbuffer_h / 720.0f : 1.0f;
    float dx;
    UINT i;
    if (!vertices || !count || count > 8 || stride < 16 || stride > 64 || !ui_backbuffer_w || !ui_backbuffer_h)
        return RHW_UNCHANGED;
    if (cfg.cursor_scale > 0.0)
        cursor_scale = (float)cfg.cursor_scale;
    for (i = 0; i < count; i++) {
        float *p = (float *)((BYTE *)vertices + i * stride);
        if (p[0] < min_x) min_x = p[0];
        if (p[0] > max_x) max_x = p[0];
        if (p[1] < min_y) min_y = p[1];
    }
    if (max_x - min_x > ui_width * 0.5f) {
        if (!cfg.pillarbox_videos || ui_offset <= 0.0f || !ui_is_video_texture(ui_texture0))
            return RHW_UNCHANGED; /* full-screen fades and backdrops keep covering the screen */
        for (i = 0; i < count; i++) {
            float *p = (float *)((BYTE *)vertices + i * stride);
            p[0] = ui_map_x(p[0]);
        }
        if (InterlockedCompareExchange(&logged_video, 1, 0) == 0)
            logm("video quad pillarboxed in %lux%lu buffer, band %.0f..%.0f",
                 ui_backbuffer_w, ui_backbuffer_h, ui_offset, ui_width - ui_offset);
        return RHW_VIDEO;
    }
    if (cursor_scale > 8.0f) cursor_scale = 8.0f;
    if (ui_scale >= 0.9999f && cursor_scale <= 1.001f)
        return RHW_UNCHANGED;
    dx = ui_map_x(min_x) - min_x;
    for (i = 0; i < count; i++) {
        float *p = (float *)((BYTE *)vertices + i * stride);
        p[0] = min_x + (p[0] - min_x) * cursor_scale + dx;
        p[1] = min_y + (p[1] - min_y) * cursor_scale;
    }
    if (InterlockedCompareExchange(&logged_cursor, 1, 0) == 0)
        logm("cursor quad mapped at %lux%lu scale %.3f offset %.1f",
             ui_backbuffer_w, ui_backbuffer_h, cursor_scale, dx);
    return RHW_CURSOR;
}

static HRESULT STDMETHODCALLTYPE Hook_SetFVF(IDirect3DDevice9 *dev, DWORD fvf)
{
    ui_fvf = fvf;
    return real_SetFVF(dev, fvf);
}

static HRESULT STDMETHODCALLTYPE Hook_SetVertexShader(IDirect3DDevice9 *dev, IDirect3DVertexShader9 *shader)
{
    ui_vertex_shader = shader;
    return real_SetVertexShader(dev, shader);
}

static HRESULT STDMETHODCALLTYPE Hook_SetStreamSource(IDirect3DDevice9 *dev, UINT stream, IDirect3DVertexBuffer9 *buffer,
                                                       UINT offset, UINT stride)
{
    if (stream == 0) {
        ui_stream0 = buffer;
        ui_stream0_offset = offset;
        ui_stream0_stride = stride;
    }
    return real_SetStreamSource(dev, stream, buffer, offset, stride);
}

typedef HRESULT (STDMETHODCALLTYPE *SetTexture_t)(IDirect3DDevice9 *, DWORD, IDirect3DBaseTexture9 *);
static SetTexture_t real_SetTexture;

static HRESULT STDMETHODCALLTYPE Hook_SetTexture(IDirect3DDevice9 *dev, DWORD stage, IDirect3DBaseTexture9 *texture)
{
    if (stage == 0)
        ui_texture0 = texture;
    return real_SetTexture(dev, stage, texture);
}

static void ui_clear_video_bars(IDirect3DDevice9 *dev)
{
    D3DRECT bars[2];
    LONG left = (LONG)ui_offset;
    LONG right = (LONG)(ui_width - ui_offset);
    bars[0].x1 = 0; bars[0].y1 = 0; bars[0].x2 = left; bars[0].y2 = (LONG)ui_backbuffer_h;
    bars[1].x1 = right; bars[1].y1 = 0; bars[1].x2 = (LONG)ui_backbuffer_w; bars[1].y2 = (LONG)ui_backbuffer_h;
    IDirect3DDevice9_Clear(dev, 2, bars, D3DCLEAR_TARGET, D3DCOLOR_XRGB(0, 0, 0), 1.0f, 0);
}

static HRESULT STDMETHODCALLTYPE Hook_DrawPrimitive(IDirect3DDevice9 *dev, D3DPRIMITIVETYPE type, UINT start, UINT count)
{
    UINT n = primitive_vertices(type, count), bytes;
    void *vertices = NULL;
    BYTE saved[8 * 64];
    int mapped = RHW_UNCHANGED;
    HRESULT hr;
    if (called_from_game((DWORD)_ReturnAddress()) && !ui_vertex_shader && ui_stream0 && ui_stream0_stride >= 16 && ui_stream0_stride <= 64 &&
        (ui_fvf & D3DFVF_POSITION_MASK) == D3DFVF_XYZRHW && n > 0 && n <= 8) {
        bytes = n * ui_stream0_stride;
        if (SUCCEEDED(IDirect3DVertexBuffer9_Lock(ui_stream0, ui_stream0_offset + start * ui_stream0_stride,
                                                   bytes, &vertices, 0))) {
            memcpy(saved, vertices, bytes);
            mapped = map_cursor_vertices((float *)vertices, ui_stream0_stride, n);
            IDirect3DVertexBuffer9_Unlock(ui_stream0);
        }
    }
    if (mapped == RHW_VIDEO)
        ui_clear_video_bars(dev);
    hr = real_DrawPrimitive(dev, type, start, count);
    if (mapped != RHW_UNCHANGED && SUCCEEDED(IDirect3DVertexBuffer9_Lock(ui_stream0, ui_stream0_offset + start * ui_stream0_stride,
                                                                         bytes, &vertices, 0))) {
        memcpy(vertices, saved, bytes);
        IDirect3DVertexBuffer9_Unlock(ui_stream0);
    }
    return hr;
}

static HRESULT STDMETHODCALLTYPE Hook_DrawPrimitiveUP(IDirect3DDevice9 *dev, D3DPRIMITIVETYPE type, UINT count,
                                                       const void *data, UINT stride)
{
    UINT n = primitive_vertices(type, count), bytes;
    BYTE mapped[8 * 64];
    HRESULT hr;
    if (called_from_game((DWORD)_ReturnAddress()) && !ui_vertex_shader && data && stride >= 16 && stride <= 64 &&
        (ui_fvf & D3DFVF_POSITION_MASK) == D3DFVF_XYZRHW && n > 0 && n <= 8) {
        bytes = n * stride;
        memcpy(mapped, data, bytes);
        {
            int kind = map_cursor_vertices((float *)mapped, stride, n);
            if (kind != RHW_UNCHANGED) {
                if (kind == RHW_VIDEO)
                    ui_clear_video_bars(dev);
                hr = real_DrawPrimitiveUP(dev, type, count, mapped, stride);
                ui_stream0 = NULL;
                return hr;
            }
        }
    }
    hr = real_DrawPrimitiveUP(dev, type, count, data, stride);
    ui_stream0 = NULL;
    return hr;
}

static void __fastcall Hook_SetProjection(void *self, void *edx, float fov, float aspect)
{
    static LONG logged;
    DWORD bits;
    memcpy(&bits, &aspect, sizeof(bits));
    if (bits == game_aspect_bits && (ui_backbuffer_w || game_w) && (ui_backbuffer_h || game_h)) {
        aspect = (float)(ui_backbuffer_w ? ui_backbuffer_w : game_w) /
                 (float)(ui_backbuffer_h ? ui_backbuffer_h : game_h);
        if (InterlockedCompareExchange(&logged, 1, 0) == 0)
            logm("camera aspect corrected to %.4f", aspect);
    }
    real_SetProjection(self, NULL, fov, aspect);
    (void)edx;
}

static void patch_camera_aspect(void)
{
    static const BYTE prologue[18] = {
        0xF3,0x0F,0x10,0x44,0x24,0x04, 0xF3,0x0F,0x10,0x4C,0x24,0x08,
        0x83,0xEC,0x0C,0x56,0x8B,0xF1
    };
    if (IsBadReadPtr((void *)CAMERA_SET_PROJECTION, sizeof(prologue)) ||
        memcmp((void *)CAMERA_SET_PROJECTION, prologue, sizeof(prologue)) != 0) {
        logm("camera aspect hook: signature mismatch, skipped");
        return;
    }
    real_SetProjection = (SetProjection_t)install_detour(CAMERA_SET_PROJECTION, prologue, 6, Hook_SetProjection);
    logm("camera aspect hook: %s", real_SetProjection ? "installed" : "FAILED");
}

static void __fastcall Hook_SetPlayerProjection(void *camera, void *edx, float fov)
{
    static LONG logged;
    float scaled = fov * (float)cfg.fov_scale;

    /* Wide in-game camera effects can exceed the perspective limit at 160%. */
    if (scaled > 179.0f)
        scaled = 179.0f;

    /* Keep the displayed angle on the camera as well as in its projection matrix.
     * The game reuses it to rebuild projection when the far clip distance changes.
     * Movement interpolation keeps its own unscaled angle and passes it here. */
    real_SetPlayerProjection(camera, edx, scaled);
    if (InterlockedCompareExchange(&logged, 1, 0) == 0)
        logm("player camera FOV: %.2f -> %.2f (scale %.3f)", fov, scaled, cfg.fov_scale);
}

static void patch_player_fov(void)
{
    static const BYTE wrapper[] = {
        0x8B,0x44,0x24,0x04, 0x68,0xA5,0xAC,0xA9,0x3F, 0x50,
        0xE8,0xF1,0xF4,0xFF,0xFF, 0xC2,0x04,0x00
    };
    const BYTE *target = (const BYTE *)PLAYER_SET_PROJECTION;

    if (cfg.fov_scale == 1.0)
        return;
    if (IsBadReadPtr(target, sizeof(wrapper)) || memcmp(target, wrapper, sizeof(wrapper)) != 0) {
        logm("player camera FOV hook: signature mismatch, skipped");
        return;
    }
    /* Copy only the first two instructions. The relative call stays at its original address. */
    real_SetPlayerProjection = (SetPlayerProjection_t)install_detour(PLAYER_SET_PROJECTION, wrapper, 9, Hook_SetPlayerProjection);
    logm("player camera FOV hook: %s", real_SetPlayerProjection ? "installed" : "FAILED");
}

/* GuiDrawRect stores x/y in SHORTs and computes c95.xy as 1/(size * packing scale).
 * Redirect all three reads together. The shared game constant also serves glyphs,
 * which use a separate vertex cache, so leave that constant and the UV scale alone. */
static BOOL patch_ui_rect_packing(void)
{
    static const struct {
        BYTE *at;
        BYTE bytes[8];
        UINT operand;
    } sites[] = {
        { (BYTE *)0x4E129A, { 0xF3, 0x0F, 0x10, 0x05, 0x70, 0xAC, 0x68, 0x00 }, 4 },
        { (BYTE *)0x4E1438, { 0xD9, 0x05, 0x70, 0xAC, 0x68, 0x00 }, 2 },
        { (BYTE *)0x4E145C, { 0xD9, 0x05, 0x70, 0xAC, 0x68, 0x00 }, 2 }
    };
    BYTE *first = sites[0].at;
    SIZE_T size = sites[2].at + 6 - first;
    const float *scale = &ui_rect_pack_scale;
    DWORD old;
    UINT i;

    if (IsBadReadPtr(first, size))
        return FALSE;
    for (i = 0; i < ARRAYSIZE(sites); i++)
        if (memcmp(sites[i].at, sites[i].bytes, sites[i].operand + 4) != 0)
            return FALSE;
    if (!VirtualProtect(first, size, PAGE_EXECUTE_READWRITE, &old))
        return FALSE;
    for (i = 0; i < ARRAYSIZE(sites); i++)
        memcpy(sites[i].at + sites[i].operand, &scale, sizeof(scale));
    VirtualProtect(first, size, old, &old);
    FlushInstructionCache(GetCurrentProcess(), first, size);
    return TRUE;
}

static void patch_ui_layout(void)
{
    static const BYTE rect_prologue[8] = { 0x83, 0xEC, 0x1C, 0x53, 0x8B, 0x5C, 0x24, 0x28 };
    static const BYTE text_prologue[7] = { 0x8B, 0x44, 0x24, 0x08, 0x83, 0xEC, 0x14 };
    ui_set_backbuffer(game_w, game_h);
    real_GuiDrawRect = (GuiDrawRect_t)install_detour(GUI_RECT_FN, rect_prologue, sizeof(rect_prologue), Hook_GuiDrawRect);
    ui_rect_pack_hooked = real_GuiDrawRect && patch_ui_rect_packing();
    real_GuiDrawText = (GuiDrawText_t)install_detour(GUI_TEXT_FN, text_prologue, sizeof(text_prologue), Hook_GuiDrawText);
    logm("UI 4:3 remap: %lux%lu scale %.4f offset %.1f, rect %s, text %s",
         game_w, game_h, ui_scale, ui_offset, real_GuiDrawRect ? "ok" : "FAILED", real_GuiDrawText ? "ok" : "FAILED");
}

typedef void (__fastcall *OpenSaveNotice_t)(void *, void *, int);
static OpenSaveNotice_t open_save_notice;

/* CoCFix moves transient save notices below the slots they would cover. */
static void __fastcall Hook_OpenSaveNotice(void *dialog, void *unused, int config)
{
    BYTE *fields = (BYTE *)dialog;
    int text_id = *(int *)(fields + 0xAFC);
    if (text_id == 0xF94 || text_id == 0xF95 || text_id == 0xF9D || text_id == 0xFA1) {
        BYTE *menu = *(BYTE **)0x6C8590;
        float top = 0.80f;
        if (menu && !IsBadReadPtr(menu + 0x240, 0x1C)) {
            float below = *(float *)(menu + 0x258) + 0.04f;
            float header = *(float *)(menu + 0x240);
            if (below > 0.85f)
                top = header >= 0.14f && header <= 1.0f ? header - 0.12f : 0.85f;
            else if (below > top)
                top = below;
        }
        *(float *)(fields + 0x8D8) = top;
    }
    open_save_notice(dialog, unused, config);
}

static void patch_save_notice(void)
{
    static const BYTE entry[] = { 0x81,0xEC,0x0C,0x02,0x00,0x00 };
    if (IsBadReadPtr((void *)0x6C8590, sizeof(void *)))
        return;
    open_save_notice = (OpenSaveNotice_t)install_detour(0x41F5D0, entry, sizeof(entry), Hook_OpenSaveNotice);
}

/* fullscreen mode: switch the monitor to game_hz at game start (on) and back at exit (off) - never in between, a mode change loses the device */
static void set_display_refresh(BOOL on)
{
    static BOOL active;
    DEVMODEA dm;
    LONG r;

    if (cfg.mode != MODE_FULLSCREEN || !game_hz || game_hz == mon_hz || on == active)
        return;
    if (on) {
        ZeroMemory(&dm, sizeof(dm));
        dm.dmSize = sizeof(dm);
        dm.dmPelsWidth = mon_w;
        dm.dmPelsHeight = mon_h;
        dm.dmDisplayFrequency = game_hz;
        dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY;
        /* CDS_FULLSCREEN: temporary, Windows restores the desktop mode when the game ends */
        r = ChangeDisplaySettingsExA(NULL, &dm, NULL, CDS_FULLSCREEN, NULL);
    } else {
        r = ChangeDisplaySettingsExA(NULL, NULL, NULL, 0, NULL);
    }
    active = on && r == DISP_CHANGE_SUCCESSFUL;
    logm("display refresh %s -> %ld", on ? "game" : "desktop", r);
}

/* ---- registry: resolution the game asks for ------------------------------------------------ */

typedef LSTATUS (WINAPI *SHGetValueA_t)(HKEY, LPCSTR, LPCSTR, DWORD *, void *, DWORD *);
static SHGetValueA_t real_SHGetValueA;

static LSTATUS WINAPI Hook_SHGetValueA(HKEY key, LPCSTR sub, LPCSTR value, DWORD *type, void *data, DWORD *size)
{
    LSTATUS r = real_SHGetValueA(key, sub, value, type, data, size);
    DWORD v;

    if (!sub || !value || !data || !strstr(sub, "Call Of Cthulhu DCoTE"))
        return r;
    if (lstrcmpiA(value, "ScreenWidth") == 0)
        v = game_w;
    else if (lstrcmpiA(value, "ScreenHeight") == 0)
        v = game_h;
    else if (lstrcmpiA(value, "RefreshRate") == 0 && game_hz)
        v = game_hz;
    else
        return r;
    *(DWORD *)data = v;
    if (type)
        *type = REG_DWORD;
    if (size)
        *size = sizeof(DWORD);
    logm("registry %s -> %lu", value, v);
    return ERROR_SUCCESS;
}

/* ---- save names: 24-hour time --------------------------------------------------------------- */

typedef int (WINAPI *GetTimeFormatA_t)(LCID, DWORD, const SYSTEMTIME *, LPCSTR, LPSTR, int);
static GetTimeFormatA_t real_GetTimeFormatA;

/* The exe calls GetTimeFormatA only to build a save's name (user default format, no flags). */
static int WINAPI Hook_GetTimeFormatA(LCID lcid, DWORD flags, const SYSTEMTIME *t, LPCSTR fmt, LPSTR out, int size)
{
    int r;

    if (fmt || (flags & (TIME_NOMINUTESORSECONDS | TIME_NOSECONDS)))
        return real_GetTimeFormatA(lcid, flags, t, fmt, out, size);
    r = real_GetTimeFormatA(lcid, 0, t, "H:mm:ss", out, size);
    logm("save time %s", r && out && size ? out : "(failed)");
    return r;
}

/* [Debug] Log=1: trace what the game creates and deletes in its save folder (overwrites delete the old save) */
typedef BOOL (WINAPI *PathOp_t)(LPCSTR);
typedef BOOL (WINAPI *CreateDirectoryA_t)(LPCSTR, LPSECURITY_ATTRIBUTES);
static PathOp_t real_RemoveDirectoryA, real_DeleteFileA;
static CreateDirectoryA_t real_CreateDirectoryA;

static BOOL is_save_path(LPCSTR path)
{
    return path && strstr(path, "Bethesda") != NULL;
}

/* the game reads GetLastError after these, so logging must not change it */
static void log_save_op(const char *what, LPCSTR path, BOOL ok, DWORD err)
{
    const char *name = strrchr(path, '\\');

    logm("save: %s \"%s\" (name %d chars) -> %s (%lu)", what, path, lstrlenA(name ? name + 1 : path),
         ok ? "ok" : err == ERROR_ALREADY_EXISTS ? "exists" : "FAILED", ok ? 0 : err);
    SetLastError(err);
}

static BOOL WINAPI Hook_RemoveDirectoryA(LPCSTR path)
{
    BOOL r = real_RemoveDirectoryA(path);
    if (is_save_path(path))
        log_save_op("remove dir", path, r, GetLastError());
    return r;
}

static BOOL WINAPI Hook_DeleteFileA(LPCSTR path)
{
    BOOL r = real_DeleteFileA(path);
    if (is_save_path(path))
        log_save_op("delete", path, r, GetLastError());
    return r;
}

static BOOL WINAPI Hook_CreateDirectoryA(LPCSTR path, LPSECURITY_ATTRIBUTES sa)
{
    BOOL r = real_CreateDirectoryA(path, sa);
    if (is_save_path(path))
        log_save_op("create dir", path, r, GetLastError());
    return r;
}

/* ---- frame limiter ------------------------------------------------------------------------- */

static LARGE_INTEGER qpc_freq;
static LONGLONG next_frame;
static HANDLE wait_timer;
static BOOL limiter_on;
static LONGLONG last_present;
static double frame_ms_max;  /* longest frame since the last log line (diagnostics) */

static void frame_stats(void)
{
    LARGE_INTEGER now;

    QueryPerformanceCounter(&now);
    if (last_present) {
        double ms = (double)(now.QuadPart - last_present) * 1000.0 / (double)qpc_freq.QuadPart;
        if (ms > frame_ms_max)
            frame_ms_max = ms;
    }
    last_present = now.QuadPart;
}

static void limit_frame(void)
{
    LARGE_INTEGER now;
    LONGLONG period;

    if (!limiter_on || cfg.fps <= 0)
        return;
    period = qpc_freq.QuadPart / cfg.fps;
    QueryPerformanceCounter(&now);
    if (next_frame == 0 || now.QuadPart - next_frame > period * 2) {
        /* first frame or a long stall (loading): restart the schedule instead of catching up */
        next_frame = now.QuadPart + period;
        return;
    }
    for (;;) {
        LONGLONG left;
        double ms;

        QueryPerformanceCounter(&now);
        left = next_frame - now.QuadPart;
        if (left <= 0)
            break;
        ms = (double)left * 1000.0 / (double)qpc_freq.QuadPart;
        if (ms > 2.0 && wait_timer) {
            LARGE_INTEGER due;
            due.QuadPart = -(LONGLONG)((ms - 1.2) * 10000.0);
            if (SetWaitableTimer(wait_timer, &due, 0, NULL, NULL, FALSE))
                WaitForSingleObject(wait_timer, 50);
        } else {
            YieldProcessor();
        }
    }
    next_frame += period;
}

/* ---- mouse look ---------------------------------------------------------------------------- */

static float look_mul_pitch = 1.0f / 65535.0f, look_mul_yaw = 1.0f / 65535.0f;
static BYTE *settings_obj;   /* game settings: int mouse slider at +0x14 (0..10) */
static BYTE *config_obj;     /* game config: float RotateSpeed at +0x1A0, movement speeds from +0x5B8 */
static BOOL frametime_fixed;
static BYTE *frametime_site;  /* the patched "fmul [60.0]" and its original bytes */
static BYTE frametime_orig[6];

/* the player rotation controller (pitch +0x2C, yaw +0x34 in radians), captured on its update:
   tells "in play" from menus/cutscenes (gamepad) and measures the view (diagnostics) */
static void *orig_look_update;
static BYTE *volatile look_ctrl;
static volatile DWORD last_look_tick;
static double yaw_sum, pitch_sum;
static float last_yaw, last_pitch;

static __declspec(naked) void look_update_wrapper(void)
{
    __asm {
        mov look_ctrl, ecx
        push ecx
        call GetTickCount
        mov last_look_tick, eax
        pop ecx
        jmp orig_look_update
    }
}

/* the game's timers (the look code uses no. 8): 20 bytes each from +0x0C, delta at +0, paused flag at +0x0C;
   menus and the pause screen stop it, while the look controller itself keeps being updated */
static BYTE *timers_obj;
/* diagnostics: distance the player walked (player object 0x7AB310 of the GOG exe, position at +0x40) */
static double walk_dist, walk_dx, walk_dy, walk_last_x, walk_last_y;
static int walk_frames;
#define LOOK_TIMER(t) (timers_obj + 0x0C + 8 * 20 + (t))

static BOOL in_play(void)
{
    if (!look_ctrl || GetTickCount() - last_look_tick >= 300)
        return FALSE;
    return !timers_obj || !*LOOK_TIMER(0x0C);
}

/* a menu is really open: the game paused (pause menu, inventory, journal) or no player view for 2 s (main menu,
   loading); a short gap of the look controller in play is neither play nor menu, so no button changes meaning */
static BOOL menu_open(void)
{
    if (timers_obj && *LOOK_TIMER(0x0C))
        return TRUE;
    return !look_ctrl || GetTickCount() - last_look_tick >= 2000;
}

static void track_look(void)
{
    BYTE *c = look_ctrl;
    float yaw, pitch;
    double d;

    if (!c)
        return;
    yaw = *(float *)(c + 0x34);
    pitch = *(float *)(c + 0x2C);
    d = yaw - last_yaw;
    while (d > 3.14159265) d -= 6.2831853;
    while (d < -3.14159265) d += 6.2831853;
    if (fabs(d) < 3.0)
        yaw_sum += d;
    pitch_sum += pitch - last_pitch;
    last_yaw = yaw;
    last_pitch = pitch;
}

/* in-game slider (0.2 .. 2.0) x RotateSpeed: radians per (counts x look scale) */
static double look_base(void)
{
    double slider = 1.0, rot = 400.0;

    if (settings_obj) {
        slider = *(int *)(settings_obj + 0x14) * 0.1;
        slider = (slider < 0 ? 0 : slider > 1 ? 1 : slider) * 2.0;
    }
    if (config_obj && *(float *)(config_obj + 0x1A0) > 0)
        rot = *(float *)(config_obj + 0x1A0);
    return slider * rot;
}

static void update_mouse(void)
{
    double base, target, mul;

    if (cfg.mouse == MOUSE_SCALE) {
        mul = cfg.scale / 65535.0;
    } else if ((cfg.mouse == MOUSE_CM360 || cfg.mouse == MOUSE_SENS) && settings_obj && config_obj) {
        /* game: rad per count = mul * slider * RotateSpeed. Wanted: sens -> 0.022 deg x sens per count
           (the Quake/Source/Counter-Strike scale, so a player's usual number feels the same);
           cm360 -> 2pi per (cm360 / 2.54 * dpi) counts */
        base = look_base();
        if (base <= 0 || *(float *)(config_obj + 0x1A0) <= 0)
            return;
        target = cfg.mouse == MOUSE_SENS ? cfg.sens * 0.022 * 3.141592653589793 / 180.0
                                         : 6.283185307179586 / (cfg.cm360 / 2.54 * cfg.dpi);
        mul = target / base;
    } else {
        return;
    }
    look_mul_yaw = (float)mul;
    look_mul_pitch = (float)(mul * cfg.yratio);
}

/* route the controller's virtual update through look_update_wrapper */
static void hook_look_vtable(BYTE *fn)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    IMAGE_SECTION_HEADER *sec = IMAGE_FIRST_SECTION(nt);
    void *wrapper = (void *)look_update_wrapper;
    int s;

    for (s = 0; s < nt->FileHeader.NumberOfSections; s++, sec++) {
        BYTE **p = (BYTE **)(base + sec->VirtualAddress), **end = (BYTE **)(base + sec->VirtualAddress + sec->Misc.VirtualSize);
        if (sec->Characteristics & IMAGE_SCN_MEM_EXECUTE)
            continue;
        for (; p < end; p++) {
            if (*p == fn) {
                orig_look_update = fn;
                write_code(p, &wrapper, sizeof(wrapper));
                logm("look controller vtable slot %p", (void *)p);
                return;
            }
        }
    }
}

static void patch_mouse(void)
{
    BYTE *p, *site;
    float *orig_scale = NULL;
    int i, n = 0;
    static const BYTE fld1[6] = { 0xDD, 0xD8, 0xD9, 0xE8, 0x90, 0x90 }; /* fstp st(0); fld1; nop; nop */

    /* player look: push 8; call timers; mov ecx,eax; call delta; fmul [60.0]; fstp [esp+8]; call config; movss xmm0,[eax+1A0] */
    p = find("\x6A\x08\xE8????\x8B\xC8\xE8????\xD8\x0D????\xD9\x5C\x24\x08\xE8????\xF3\x0F\x10\x80\xA0\x01\x00\x00",
             "xxx????xxx????xx????xxxxx????xxxxxxxx", 0);
    if (p) {
        config_obj = singleton(call_target(p + 24));
        timers_obj = singleton(call_target(p + 2));
        if (cfg.mouse != MOUSE_OFF && cfg.fix_frametime && *(float *)*(float **)(p + 16) == 60.0f) {
            frametime_site = p + 14;
            memcpy(frametime_orig, p + 14, 6);
            write_code(p + 14, fld1, sizeof(fld1));
            frametime_fixed = TRUE;
        }
        /* the function starts with: sub esp,..; push esi; push edi; mov esi,ecx; call settings */
        for (i = 0; i < 0x100; i++) {
            BYTE *q = p - i;
            if (q[0] == 0x83 && q[1] == 0xEC && q[5] == 0x8B && q[6] == 0xF1 && q[7] == 0xE8) {
                settings_obj = singleton(call_target(q + 7));
                if (log_file || cfg.pad)
                    hook_look_vtable(q);
                break;
            }
        }
    }
    logm("look code %p: frame time fix %s, config %p, settings %p", (void *)p, frametime_fixed ? "on" : "off",
         (void *)config_obj, (void *)settings_obj);

    if (cfg.mouse == MOUSE_OFF)
        return;
    /*
     * input value -> option value: fild [esp+50]; jge; fadd [2^32]; fmul [scale]; push ecx; fstp [esp]; call options; mov ecx,eax; call setter
     * Look directions (+14..+20) use 1/65535. (The walk directions use 1/32767, but scaling those does not change
     * the speed - the movement code normalises the direction; the pad scales the speed itself, see set_walk_speed.)
     */
    for (i = 0; i < 32 && (site = find("\xDB\x44\x24\x50\x7D\x06\xD8\x05????\xD8\x0D????\x51\xD9\x1C\x24\xE8????\x8B\xC8\xE8",
                                       "xxxxxxxx????xx????xxxxx????xxx", i)) != NULL; i++) {
        float **ref = (float **)(site + 14);
        BYTE *setter = call_target(site + 29);
        int j, field = -1;
        float *target = NULL;
        BOOL look = fabs(**ref * 65535.0f - 1.0f) < 1e-4f;

        if (!look)
            continue;
        if (!orig_scale)
            orig_scale = *ref;
        if (*ref != orig_scale)
            continue;
        /* the setter stores into the options object: movss [ecx+XX], xmm0 */
        for (j = 0; j < 48; j++)
            if (setter[j] == 0xF3 && setter[j + 1] == 0x0F && setter[j + 2] == 0x11 && (setter[j + 3] & 0xC7) == 0x41) {
                field = setter[j + 4];
                break;
            }
        target = field == 0x14 || field == 0x18 ? &look_mul_pitch : field == 0x1C || field == 0x20 ? &look_mul_yaw : NULL;
        if (!target)
            continue;
        write_code(ref, &target, sizeof(target));
        logm("input scale site %p -> field +%02X", (void *)site, field);
        n++;
    }
    update_mouse();
    logm("mouse: mode %d, sens %.2f, %d input scale sites patched", cfg.mouse, cfg.sens, n);
}

/* ---- gamepad (XInput -> the player's own key bindings) ------------------------------------- */

typedef DWORD (WINAPI *XInputGetState_t)(DWORD, XINPUT_STATE *);
static XInputGetState_t xinput_get;
static int pad_index = -1;

#include "pad_rumble.h"
static DWORD pad_retry, pad_last_read;
static XINPUT_STATE pad_state;
static WORD pad_prev_buttons;
static BYTE pad_kbd[256];        /* DirectInput key codes the pad holds */
static BYTE pad_btn[4];          /* mouse buttons the pad holds */
static int pad_wheel;            /* wheel steps to deliver */
static double pad_dx, pad_dy;    /* mouse counts to deliver (fractions kept) */
static LARGE_INTEGER pad_last_mouse;
static int weapon_slot = -1;
static int pulse_text;           /* a key pressed for a short moment (weapon slots) */
static DWORD pulse_until;

/* text id of an action -> its binding (device 0 mouse / 1 keyboard, code); from Configuration.Data */
#define MAX_TEXT 700
static signed char bind_dev[MAX_TEXT];
static int bind_code[MAX_TEXT];
static char options_path[MAX_PATH];
static FILETIME options_time;
static DWORD options_check;

/* the game's own defaults, for actions the file does not list (or no file yet) */
static const int default_binds[][3] = {
    { 400, 1, 0x11 }, { 401, 1, 0x2D }, { 402, 1, 0x1E }, { 403, 1, 0x20 }, { 410, 1, 0x2E }, { 408, 1, 0x39 },
    { 526, 1, 0x2A }, { 596, 1, 0x2A }, { 416, 1, 0x10 }, { 417, 1, 0x12 }, { 595, 1, 0x21 }, { 418, 1, 0x1F },
    { 586, 1, 0x17 }, { 585, 1, 0x23 }, { 566, 1, 0x0E }, { 411, 0, 7 }, { 412, 0, 7 }, { 413, 0, 6 }, { 510, 0, 6 },
    { 424, 1, 0x13 }, { 605, 1, 0x2C }, { 600, 1, 0x02 }, { 601, 1, 0x03 }, { 599, 1, 0x04 }, { 597, 1, 0x05 },
    { 598, 1, 0x06 }, { 603, 1, 0x07 }, { 602, 1, 0x08 }, { 604, 1, 0x09 },
};
/* weapon slots 1..8 */
static const int weapon_texts[8] = { 600, 601, 599, 597, 598, 603, 602, 604 };

enum {
    T_FWD = 400, T_BACK = 401, T_LEFT = 402, T_RIGHT = 403, T_JUMP = 408, T_CROUCH = 410, T_AIM = 411,
    T_FIRE = 413, T_LEANL = 416, T_LEANR = 417, T_ACTION = 418, T_RELOAD = 424, T_SNEAK = 526, T_SKIP = 566,
    T_HEAL = 585, T_INVENTORY = 586, T_LOOK = 595, T_WEAPON = 605,
};

/*
 * Button layout in play, close to what current first-person games use: A action, B crouch, X reload, Y jump, LT aim,
 * RT fire, LB quick heal, RB next weapon, View inventory, Start pause, right stick click sneak, d-pad up skip scene,
 * down weapon, left/right lean. (The Xbox version had X jump, Y reload, Black inventory and Back skip.) Actions
 * follow the player's key bindings.
 */
static const struct { WORD button; int text; } pad_buttons[] = {
    { XINPUT_GAMEPAD_A, T_ACTION }, { XINPUT_GAMEPAD_B, T_CROUCH }, { XINPUT_GAMEPAD_X, T_RELOAD },
    { XINPUT_GAMEPAD_Y, T_JUMP }, { XINPUT_GAMEPAD_LEFT_SHOULDER, T_HEAL }, { XINPUT_GAMEPAD_BACK, T_INVENTORY },
    { XINPUT_GAMEPAD_RIGHT_THUMB, T_SNEAK }, { XINPUT_GAMEPAD_DPAD_UP, T_SKIP },
    { XINPUT_GAMEPAD_DPAD_DOWN, T_WEAPON }, { XINPUT_GAMEPAD_DPAD_LEFT, T_LEANL }, { XINPUT_GAMEPAD_DPAD_RIGHT, T_LEANR },
};

#include "key_bindings.h"

static BOOL modern_defaults;     /* the game's built-in keys are the Modern layout */

/* a new player starts with the Modern layout; DllMain, before the game copies the table */
static void patch_default_keys(void)
{
    enum { TABLE_RVA = 0x242298, TABLE_SIZE = 29 * BIND_RECORD };
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    BYTE table[TABLE_SIZE];
    DWORD old;

    if (nt->OptionalHeader.SizeOfImage >= TABLE_RVA + TABLE_SIZE) {
        memcpy(table, base + TABLE_RVA, sizeof(table));
        if (make_modern_defaults(table, sizeof(table)) &&
            VirtualProtect(base + TABLE_RVA, sizeof(table), PAGE_READWRITE, &old)) {
            memcpy(base + TABLE_RVA, table, sizeof(table));
            VirtualProtect(base + TABLE_RVA, sizeof(table), old, &old);
            modern_defaults = TRUE;
        }
    }
    logm("default keys: %s", modern_defaults ? "Modern" : "the game's own (unknown table)");
}

static void load_bindings(void)
{
    WIN32_FILE_ATTRIBUTE_DATA a;
    HANDLE f;
    BYTE *b;
    DWORD size, got = 0, at, end = 0;
    int i, n = 0;
    const int known = (int)(sizeof(default_binds) / sizeof(default_binds[0]));

    if (!options_path[0]) {
        for (i = 0; i < known; i++) {
            bind_dev[default_binds[i][0]] = (signed char)default_binds[i][1];
            bind_code[default_binds[i][0]] = default_binds[i][2];
        }
        for (i = 0; modern_defaults && i < MODERN_KEYS; i++)
            bind_code[modern_keys[i][0]] = modern_keys[i][2];
        static const char file[] = "\\Bethesda\\Call of Cthulhu\\Options\\Configuration.Data";

        if (FAILED(SHGetFolderPathA(NULL, CSIDL_PERSONAL, NULL, 0, options_path)) ||
            strlen(options_path) + sizeof(file) > sizeof(options_path)) {
            options_path[0] = 0;
            return;
        }
        lstrcatA(options_path, file);
    }
    if (!GetFileAttributesExA(options_path, GetFileExInfoStandard, &a) || CompareFileTime(&a.ftLastWriteTime, &options_time) == 0)
        return;
    f = CreateFileA(options_path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_EXISTING, 0, NULL);
    if (f == INVALID_HANDLE_VALUE)
        return;   /* tried again at the next check */
    options_time = a.ftLastWriteTime;
    size = GetFileSize(f, NULL);
    b = size > 8 && size < 65536 ? (BYTE *)malloc(size) : NULL;
    if (b && ReadFile(f, b, size, &got, NULL) && got == size && *(DWORD *)b == size && *(DWORD *)(b + 4) == 0x87654321) {
        for (at = find_key_table(b, size, default_binds, known, &end); at && at < end; at += BIND_RECORD) {
            int text = (int)bind_u32(b, at + 13);
            if (text < MAX_TEXT && b[at + 4] <= 1) {
                bind_dev[text] = (signed char)b[at + 4];
                bind_code[text] = (int)bind_u32(b, at + 5);
                n += bind_is_known(text, default_binds, known);
            }
        }
    }
    free(b);
    CloseHandle(f);
    logm(n ? "pad: %d of %d key bindings read" : "pad: no key bindings found, %d of %d read; using the ones before", n, known);
}

static void hold(int text)
{
    int code;

    if (text <= 0 || text >= MAX_TEXT)
        return;
    code = bind_code[text];
    if (bind_dev[text] == 1 && code > 0 && code < 256)
        pad_kbd[code] = 0x80;
    else if (bind_dev[text] == 0 && code >= 6 && code <= 9)
        pad_btn[code - 6] = 0x80;
}

/* wheel bindings are single steps: only on the press */
static void press_edge(int text)
{
    if (text > 0 && text < MAX_TEXT && bind_dev[text] == 0 && (bind_code[text] == 2 || bind_code[text] == 5))
        pad_wheel += bind_code[text] == 5 ? 120 : -120;
    else
        hold(text);
}

static double stick(SHORT v)
{
    return v < 0 ? v / 32768.0 : v / 32767.0;
}

/* magnitude after the dead zone and response curve, 0..1, with the direction in *nx/*ny */
static double shape(double x, double y, double *nx, double *ny)
{
    double m = sqrt(x * x + y * y), f;

    if (m < cfg.pad_deadzone) {
        *nx = *ny = 0;
        return 0;
    }
    *nx = x / m;
    *ny = y / m;
    f = (m > 1 ? 1 : m - cfg.pad_deadzone) / (1 - cfg.pad_deadzone);
    return pow(f > 1 ? 1 : f, cfg.pad_curve);
}

/*
 * Walking speed. The player's movement (0x54D4D0 in the GOG exe) asks 0x53F5C0 for the speed: config MoveSpeedWalk
 * (+0x5BC, 380), MoveSpeedRun (+0x5C0, 560), crawl (+0x5B8, 180, blended towards walk/run) or +0x5C4, and multiplies
 * the normalised direction with it - a key is always full speed. While the pad walks, these four are scaled by the
 * stick's tilt (like on the Xbox); otherwise they hold the game's values. A value the game reloads is taken over.
 */
#define SPEED_FIELDS 4
static float speed_orig[SPEED_FIELDS], speed_set[SPEED_FIELDS];
static BOOL speed_scaled;

static void set_walk_speed(double k)
{
    float *s;
    int i;

    if (!config_obj)
        return;
    s = (float *)(config_obj + 0x5B8);
    if (k >= 0.999) {
        if (speed_scaled)
            for (i = 0; i < SPEED_FIELDS; i++)
                if (s[i] == speed_set[i])
                    s[i] = speed_orig[i];
        speed_scaled = FALSE;
        return;
    }
    for (i = 0; i < SPEED_FIELDS; i++) {
        if (!speed_scaled || s[i] != speed_set[i])
            speed_orig[i] = s[i];
        if (!(speed_orig[i] > 0 && speed_orig[i] < 100000))
            continue;
        speed_set[i] = (float)(speed_orig[i] * k);
        s[i] = speed_set[i];
    }
    speed_scaled = TRUE;
}

/*
 * Walking direction. The movement code reads forwards/backwards (options +04/+08) and the two strafe getters, each
 * 0..1; a key gives 1, so stick + keys alone only know 8 directions. While the pad walks, the getters' non-zero
 * values are replaced by the stick's share of that axis (the bigger axis 1, the other one tan of the angle):
 * any direction, like on the Xbox. Near the axes the stick snaps straight (PAD_SNAP), so walking straight ahead
 * does not need a perfectly straight push.
 */
#define PAD_SNAP 0.27   /* tan(15 deg) */
static void *orig_options_getter, *orig_strafe_a, *orig_strafe_b;
static volatile LONG pad_dir_on;
static float pad_dir_x = 1, pad_dir_y = 1;
static BOOL walk_dir_patched;

static __declspec(naked) void fwd_wrap(void)
{
    __asm {
        call dword ptr [orig_options_getter]
        movss xmm0, dword ptr [eax + 4]
        cmp pad_dir_on, 0
        je fwd_done
        xorps xmm1, xmm1
        comiss xmm0, xmm1
        jbe fwd_done
        movss xmm0, pad_dir_y
    fwd_done:
        ret
    }
}

static __declspec(naked) void back_wrap(void)
{
    __asm {
        call dword ptr [orig_options_getter]
        movss xmm0, dword ptr [eax + 8]
        cmp pad_dir_on, 0
        je back_done
        xorps xmm1, xmm1
        comiss xmm0, xmm1
        jbe back_done
        movss xmm0, pad_dir_y
    back_done:
        ret
    }
}

/* the strafe getters are thiscall and return on the FPU stack */
static __declspec(naked) void strafe_a_wrap(void)
{
    __asm {
        call dword ptr [orig_strafe_a]
        cmp pad_dir_on, 0
        je sa_done
        fldz
        fcomip st, st(1)
        jae sa_done
        fstp st(0)
        fld pad_dir_x
    sa_done:
        ret
    }
}

static __declspec(naked) void strafe_b_wrap(void)
{
    __asm {
        call dword ptr [orig_strafe_b]
        cmp pad_dir_on, 0
        je sb_done
        fldz
        fcomip st, st(1)
        jae sb_done
        fstp st(0)
        fld pad_dir_x
    sb_done:
        ret
    }
}

static void put_call(BYTE *at, void *to, int nops)
{
    BYTE code[16];
    int i;

    code[0] = 0xE8;
    *(LONG *)(code + 1) = (LONG)((BYTE *)to - (at + 5));
    for (i = 0; i < nops; i++)
        code[5 + i] = 0x90;
    write_code(at, code, 5 + nops);
}

#include "lamp_glow.h"
#include "accessibility.h"

/* player movement (0x54D4D0 in the GOG exe): call options; movss xmm0,[eax+4]; movss [esp+0C],xmm0; call options;
   movss xmm0,[eax+8]; movss [esp+14],xmm0; call options; mov ecx,eax; call strafe; fstp [esp+20]; ...; fstp [esp+1C] */
static void patch_walk_direction(void)
{
    BYTE *p = find("\xE8????\xF3\x0F\x10\x40\x04\xF3\x0F\x11\x44\x24\x0C\xE8????\xF3\x0F\x10\x40\x08\xF3\x0F\x11\x44\x24\x14"
                   "\xE8????\x8B\xC8\xE8????\xD9\x5C\x24\x20\xE8????\x8B\xC8\xE8????\xD9\x5C\x24\x1C",
                   "x????xxxxxxxxxxxx????xxxxxxxxxxxx????xxx????xxxxx????xxx????xxxx", 0);

    if (!p || call_target(p) != call_target(p + 16) || call_target(p) != call_target(p + 32))
        return;
    orig_options_getter = call_target(p);
    orig_strafe_a = call_target(p + 39);
    orig_strafe_b = call_target(p + 55);
    put_call(p, (void *)fwd_wrap, 5);
    put_call(p + 16, (void *)back_wrap, 5);
    put_call(p + 39, (void *)strafe_a_wrap, 0);
    put_call(p + 55, (void *)strafe_b_wrap, 0);
    walk_dir_patched = TRUE;
}

/*
 * Film grain. A post-effect (0x466040 in the GOG exe, the one with the 64x64 noise texture that 0x45FF60 refills
 * with rand() every frame) lays the noise over the picture: texture factor alpha (fader + 1) x 5 and a second pass
 * with fader x 43 + 5, the fader rising in some scenes. Its draw call is routed through grain_wrap; with
 * FilmGrain=0 the draw is skipped and reported as done. Switchable while the game runs (ini reload with Log=1).
 */
static void *orig_grain_draw;
static BOOL grain_patched;

static __declspec(naked) void grain_wrap(void)
{
    __asm {
        cmp grain_on, 0
        je grain_skip
        jmp dword ptr [orig_grain_draw]
    grain_skip:
        xor eax, eax        /* as when the noise texture is missing: nothing drawn */
        ret 0x14
    }
}

/* push ecx; push esi; fldcw [esp+28]; push edx; push edi; mov ecx,ebx; call draw; pop edi..ecx; ret 0C */
static void patch_film_grain(void)
{
    BYTE *p = find("\x51\x56\xD9\x6C\x24\x28\x52\x57\x8B\xCB\xE8????\x5F\x5E\x5B\x59\xC2\x0C\x00",
                   "xxxxxxxxxxx????xxxxxxx", 0);
    BYTE *target;

    if (!p)
        return;
    target = call_target(p + 10);
    /* the draw function starts with sub esp,26Ch */
    if (target[0] != 0x81 || target[1] != 0xEC || *(DWORD *)(target + 2) != 0x26C)
        return;
    orig_grain_draw = target;
    put_call(p + 10, (void *)grain_wrap, 0);
    grain_patched = TRUE;
}

/*
 * Post-effects (experiments, Log=1 only). The scene's post-effect manager renders every effect through vtable
 * slot 3 (thiscall, 3 args, ret 0Ch). The 15 effect classes of the GOG exe (factory 0x45BB60, types 0..14) are
 * routed through one wrapper that records which types are active and skips those set in [Debug] PostEffectsOff.
 */
static const DWORD post_effect_vtables[15] = {
    0x632350, 0x632338, 0x632320, 0x632308, 0x631FA8, 0x63228C, 0x6321F8, 0x6321C8,
    0x63217C, 0x632118, 0x632274, 0x63208C, 0x6320F0, 0x6320BC, 0x632064 };
static const DWORD post_effect_render[15] = {
    0x46BDE0, 0x46BC80, 0x46B950, 0x46B890, 0x464720, 0x46B5E0, 0x4699F0, 0x469260,
    0x468F10, 0x466AC0, 0x46A580, 0x466040, 0x4667B0, 0x466340, 0x4656B0 };
static void *post_effect_orig[15];
static volatile LONG post_effects_seen;

static void *__cdecl post_effect_lookup(void *self_)
{
    DWORD vt = *(DWORD *)self_;
    int i;

    for (i = 0; i < 15; i++)
        if (post_effect_vtables[i] == vt) {
            post_effects_seen |= 1 << i;
            return (post_effects_off & (1 << i)) ? NULL : post_effect_orig[i];
        }
    return NULL;
}

static __declspec(naked) void post_effect_wrap(void)
{
    __asm {
        push ecx
        push ecx
        call post_effect_lookup
        add esp, 4
        pop ecx
        test eax, eax
        jz pe_skip
        jmp eax
    pe_skip:
        xor eax, eax        /* what an effect returns when it has nothing to draw */
        ret 0x0C
    }
}

static void hook_post_effects(void)
{
    void *wrap = (void *)post_effect_wrap;
    int i;

    for (i = 0; i < 15; i++)
        if (IsBadReadPtr((void *)post_effect_vtables[i], 16) || ((DWORD *)post_effect_vtables[i])[3] != post_effect_render[i])
            return; /* not the GOG build */
    for (i = 0; i < 15; i++) {
        post_effect_orig[i] = (void *)post_effect_render[i];
        write_code(&((void **)post_effect_vtables[i])[3], &wrap, sizeof(wrap));
    }
    logm("post-effects: 15 types hooked (debug)");
}

/* menus: d-pad as arrow keys (repeat timing) and whether A means Enter (after the d-pad) or a click */
static WORD menu_dpad;
static DWORD menu_pulse_end, menu_next_pulse;
static BOOL menu_keys;

typedef float (__fastcall *LeanSmoother_t)(void *, void *, float);
static BOOL lean_hook, lean_mode;
static float lean_amount;

/* The game still animates the lean. Supply the stick's magnitude to its
 * smoother only when it received a lean action in the matching direction. */
static float __fastcall Hook_LeanSmoother(void *self_, void *unused, float dt)
{
    float *target = (float *)((BYTE *)self_ + 0x18);
    if (cfg.pad && cfg.pad_lean && lean_mode && *target * lean_amount > 0.0f) {
        *target = lean_amount;
        *(float *)((BYTE *)self_ + 0x90) = lean_amount;
    }
    return ((LeanSmoother_t)0x616F70)(self_, unused, dt);
}

static void patch_pad_lean(void)
{
    static const BYTE call[] = { 0xE8,0xA6,0x8C,0x0D,0x00 };
    BYTE *site = (BYTE *)0x53E2C5;
    if (!IsBadReadPtr(site, sizeof(call)) && memcmp(site, call, sizeof(call)) == 0) {
        put_call(site, Hook_LeanSmoother, 0);
        lean_hook = TRUE;
    }
}

static BOOL view_inventory;      /* View opened the inventory, so it closes it too */
static DWORD view_pressed;

static void pad_compute(void)
{
    double speed = 1;
    LONG dir_on = 0;
    const XINPUT_GAMEPAD *g = &pad_state.Gamepad;
    WORD now_buttons = g->wButtons, pressed = now_buttons & ~pad_prev_buttons;
    DWORD now = GetTickCount();
    double lx = stick(g->sThumbLX), ly = stick(g->sThumbLY);
    int i;

    memset(pad_kbd, 0, sizeof(pad_kbd));
    memset(pad_btn, 0, sizeof(pad_btn));
    if (now_buttons & XINPUT_GAMEPAD_START)
        pad_kbd[0x01] = 0x80; /* Esc: pause menu / back */
    lean_amount = 0.0f;
    if (!cfg.pad_lean || !in_play())
        lean_mode = FALSE;
    if (in_play()) {
        double m;
        if (cfg.pad_lean && lean_hook && (pressed & XINPUT_GAMEPAD_LEFT_THUMB))
            lean_mode = !lean_mode;
        if (lean_mode) {
            double horizontal = fabs(lx);
            if (horizontal > cfg.pad_deadzone) {
                double tilt = (horizontal - cfg.pad_deadzone) / (1.0 - cfg.pad_deadzone);
                lean_amount = (float)(lx < 0 ? -tilt : tilt);
                hold(lx < 0 ? T_LEANL : T_LEANR);
            }
            lx = 0.0;
        }
        m = sqrt(lx * lx + ly * ly);
        if (m >= cfg.pad_deadzone) {
            /* walking speed follows the tilt (linear after the dead zone); the circle is stretched to a
               square so a full diagonal is as fast as two keys, like on the keyboard */
            double f = ((m > 1 ? 1 : m) - cfg.pad_deadzone) / (1 - cfg.pad_deadzone);
            double nx = lx / m, ny = ly / m, big = fabs(nx) > fabs(ny) ? fabs(nx) : fabs(ny);
            double fx = fabs(nx) / big * f, fy = fabs(ny) / big * f;
            double on = cfg.pad_analog ? 0.08 : 0.25;  /* keys only: no accidental walking at the edge of the dead zone */
            /* straight ahead / sideways within 15 degrees */
            if (fx < fy * PAD_SNAP)
                fx = 0;
            else if (fy < fx * PAD_SNAP)
                fy = 0;
            if (fy > on)
                hold(ly > 0 ? T_FWD : T_BACK);
            if (fx > on)
                hold(lx > 0 ? T_RIGHT : T_LEFT);
            if (cfg.pad_analog && walk_dir_patched && (fx > on || fy > on)) {
                big = fx > fy ? fx : fy;
                pad_dir_x = (float)(fx / big);
                pad_dir_y = (float)(fy / big);
                dir_on = 1;
            }
            /* slowest creep about a quarter of the walking speed, full tilt the game's own speed */
            if (cfg.pad_analog && (fx > on || fy > on))
                speed = 0.2 + 0.8 * (f > 1 ? 1 : f);
        }
        for (i = 0; i < (int)(sizeof(pad_buttons) / sizeof(pad_buttons[0])); i++) {
            if (pressed & pad_buttons[i].button)
                press_edge(pad_buttons[i].text);
            else if (now_buttons & pad_buttons[i].button)
                hold(pad_buttons[i].text);
        }
        if (pressed & XINPUT_GAMEPAD_BACK) {
            view_inventory = TRUE;
            view_pressed = now;
        } else if (now - view_pressed > 1000)
            view_inventory = FALSE;
        if (g->bLeftTrigger > 90)
            hold(T_AIM);
        if (g->bRightTrigger > 90)
            hold(T_FIRE);
        if (pressed & XINPUT_GAMEPAD_RIGHT_SHOULDER) {
            /* next weapon: the next slot key (empty slots are simply skipped by the game) */
            weapon_slot = (weapon_slot + 1) % 8;
            pulse_text = weapon_texts[weapon_slot];
            pulse_until = now + 120;
        }
        if (pulse_text && now < pulse_until)
            hold(pulse_text);
    } else if (menu_open()) {
        /*
         * Menus: the d-pad works like the arrow keys (selects the entries, as the keyboard does), the sticks move
         * the pointer (pad_mouse). A confirms what was used last: Enter after the d-pad, a click after the
         * pointer. Start (above) goes back - B stays crouch only, so it can never open the menu.
         */
        static const struct { WORD button; BYTE dik; } arrows[4] = {
            { XINPUT_GAMEPAD_DPAD_UP, 0xC8 }, { XINPUT_GAMEPAD_DPAD_DOWN, 0xD0 },
            { XINPUT_GAMEPAD_DPAD_LEFT, 0xCB }, { XINPUT_GAMEPAD_DPAD_RIGHT, 0xCD } };
        WORD dpad = now_buttons & (XINPUT_GAMEPAD_DPAD_UP | XINPUT_GAMEPAD_DPAD_DOWN | XINPUT_GAMEPAD_DPAD_LEFT |
                                   XINPUT_GAMEPAD_DPAD_RIGHT);

        if (dpad) {
            /* one key press per step: on press, then repeated while held (400 ms, then every 120 ms) */
            if (dpad != menu_dpad) {
                menu_dpad = dpad;
                menu_pulse_end = now + 60;
                menu_next_pulse = now + 400;
            } else if ((LONG)(now - menu_next_pulse) >= 0) {
                menu_pulse_end = now + 60;
                menu_next_pulse = now + 120;
            }
            if ((LONG)(menu_pulse_end - now) > 0)
                for (i = 0; i < 4; i++)
                    if (dpad & arrows[i].button)
                        pad_kbd[arrows[i].dik] = 0x80;
            menu_keys = TRUE;
        } else
            menu_dpad = 0;
        if (view_inventory && (pressed & XINPUT_GAMEPAD_BACK))
            press_edge(T_INVENTORY);
        else if (view_inventory && (now_buttons & XINPUT_GAMEPAD_BACK))
            hold(T_INVENTORY);
        if (now_buttons & XINPUT_GAMEPAD_A) {
            if (menu_keys)
                pad_kbd[0x1C] = 0x80;   /* Enter */
            else
                pad_btn[0] = 0x80;
        }
    } else
        menu_dpad = 0;
    set_walk_speed(speed);
    pad_dir_on = dir_on;
    if (pressed && log_file)
        logm("pad buttons %04x (%s)", pressed, in_play() ? "play" : "menu");
    pad_prev_buttons = now_buttons;
}

/* ---- PlayStation controllers (HID, see sony_pad.h) ------------------------------------------------- */

/*
 * A watcher thread looks for a DualShock 4 / DualSense every two seconds (enumerating HID devices takes too long
 * for the game thread) and starts a reader thread for it; the reader keeps the latest state as an XINPUT_STATE.
 * pad_get() offers it as slot 4 after the four XInput slots, so an Xbox pad (or Steam's / DS4Windows' virtual
 * one) wins when both are there.
 */
static CRITICAL_SECTION sony_lock;
static volatile LONG sony_alive, sony_have;
static XINPUT_STATE sony_state;
static BOOL sony_ds;
static USHORT sony_pid;

static DWORD WINAPI sony_reader(LPVOID param)
{
    HANDLE h = (HANDLE)param;
    BYTE buf[512];
    DWORD n;
    XINPUT_GAMEPAD g;

    while (ReadFile(h, buf, sizeof(buf), &n, NULL)) {
        if (!sony_parse(buf, n, sony_ds, &g))
            continue;
        EnterCriticalSection(&sony_lock);
        sony_state.Gamepad = g;
        sony_state.dwPacketNumber++;
        sony_have = 1;
        LeaveCriticalSection(&sony_lock);
    }
    CloseHandle(h);
    sony_have = 0;
    sony_alive = 0;
    return 0;
}

static BOOL sony_open(void)
{
    GUID guid;
    HDEVINFO set;
    SP_DEVICE_INTERFACE_DATA ifd;
    DWORD i;
    BOOL found = FALSE;

    HidD_GetHidGuid(&guid);
    set = SetupDiGetClassDevsA(&guid, NULL, NULL, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
    if (set == INVALID_HANDLE_VALUE)
        return FALSE;
    ifd.cbSize = sizeof(ifd);
    for (i = 0; !found && SetupDiEnumDeviceInterfaces(set, NULL, &guid, i, &ifd); i++) {
        union { SP_DEVICE_INTERFACE_DETAIL_DATA_A d; BYTE raw[1024]; } det;
        HIDD_ATTRIBUTES at;
        HANDLE h, t;
        BOOL ds = FALSE, ok;

        det.d.cbSize = sizeof(det.d);
        if (!SetupDiGetDeviceInterfaceDetailA(set, &ifd, &det.d, sizeof(det), NULL, NULL))
            continue;
        /* no access rights needed to read the vendor and product ids */
        h = CreateFileA(det.d.DevicePath, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_EXISTING, 0, NULL);
        if (h == INVALID_HANDLE_VALUE)
            continue;
        at.Size = sizeof(at);
        ok = HidD_GetAttributes(h, &at) && at.VendorID == SONY_VID && sony_pid_known(at.ProductID, &ds);
        CloseHandle(h);
        if (!ok)
            continue;
        h = CreateFileA(det.d.DevicePath, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL,
                        OPEN_EXISTING, 0, NULL);
        if (h == INVALID_HANDLE_VALUE)
            h = CreateFileA(det.d.DevicePath, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_EXISTING, 0, NULL);
        if (h == INVALID_HANDLE_VALUE) {
            logm("PlayStation controller %04x found but not readable (%lu)", at.ProductID, GetLastError());
            continue;
        }
        sony_ds = ds;
        sony_pid = at.ProductID;
        sony_have = 0;
        sony_alive = 1;
        t = CreateThread(NULL, 0, sony_reader, h, 0, NULL);
        if (!t) {
            CloseHandle(h);
            sony_alive = 0;
            continue;
        }
        CloseHandle(t);
        logm("PlayStation controller found: %s (%04x)", ds ? "DualSense" : "DualShock 4", at.ProductID);
        found = TRUE;
    }
    SetupDiDestroyDeviceInfoList(set);
    return found;
}

static DWORD WINAPI sony_watcher(LPVOID unused)
{
    (void)unused;
    for (;;) {
        if (!sony_alive)
            sony_open();
        Sleep(2000);
    }
}

/* slots 0..3: XInput, slot 4: the PlayStation controller */
#define PAD_SLOTS 5
static DWORD pad_get(DWORD slot, XINPUT_STATE *st)
{
    if (slot < 4)
        return xinput_get ? xinput_get(slot, st) : ERROR_DEVICE_NOT_CONNECTED;
    if (!sony_alive || !sony_have)
        return ERROR_DEVICE_NOT_CONNECTED;
    EnterCriticalSection(&sony_lock);
    *st = sony_state;
    LeaveCriticalSection(&sony_lock);
    return ERROR_SUCCESS;
}

static void pad_read(void)
{
    DWORD now = GetTickCount();

    if (pad_last_read && now - pad_last_read < 4)
        return;
    pad_last_read = now;
    if (now - options_check > 2000) {
        options_check = now;
        load_bindings();
    }
    if (pad_index < 0) {
        int i;
        /* looking at empty XInput slots is slow: only every two seconds */
        if ((LONG)(now - pad_retry) < 0)
            return;
        pad_retry = now + 2000;
        for (i = 0; i < PAD_SLOTS; i++)
            if (pad_get(i, &pad_state) == ERROR_SUCCESS) {
                pad_index = i;
                pad_prev_buttons = pad_state.Gamepad.wButtons;
                logm("pad %d connected%s", i, i == 4 ? " (PlayStation controller)" : "");
                break;
            }
        if (pad_index < 0)
            return;
    }
    if (pad_get(pad_index, &pad_state) != ERROR_SUCCESS) {
        logm("pad %d disconnected", pad_index);
        pad_index = -1;
        lean_mode = FALSE;
        lean_amount = 0.0f;
        set_walk_speed(1);
        pad_dir_on = 0;
        memset(pad_kbd, 0, sizeof(pad_kbd));
        memset(pad_btn, 0, sizeof(pad_btn));
        return;
    }
    pad_compute();
}

/* sticks -> mouse counts: view turn (degrees per second) in play, menu cursor (pixels per second) otherwise */
/* the game's own Invert mouse option (0x41CB20); it turns the stick's counts around as well */
static BOOL game_inverts_mouse(void)
{
    return settings_obj && *(int *)(settings_obj + 0x1C) == 1;
}

static void pad_mouse(DIMOUSESTATE *m)
{
    LARGE_INTEGER now;
    double dt, nx, ny, f, rad_per_count, lx, ly, rx, ry;
    int ix, iy, i;

    QueryPerformanceCounter(&now);
    dt = pad_last_mouse.QuadPart ? (double)(now.QuadPart - pad_last_mouse.QuadPart) / (double)qpc_freq.QuadPart : 0;
    pad_last_mouse = now;
    if (dt > 0.1)
        dt = 0.1;
    if (pad_index < 0)
        return;
    lx = stick(pad_state.Gamepad.sThumbLX);
    ly = stick(pad_state.Gamepad.sThumbLY);
    rx = stick(pad_state.Gamepad.sThumbRX);
    ry = stick(pad_state.Gamepad.sThumbRY);
    if (in_play()) {
        f = shape(rx, ry, &nx, &ny);
        if (f > 0) {
            double rad = cfg.pad_look * 3.141592653589793 / 180.0 * f * dt;
            rad_per_count = look_mul_yaw * look_base();
            if (rad_per_count > 0) {
                pad_dx += rad * nx / rad_per_count;
                /* stick up = look up = negative mouse Y, the other way round when the game inverts the mouse */
                pad_dy += rad * (cfg.pad_invert != game_inverts_mouse() ? ny : -ny) / (look_mul_pitch * look_base());
            }
        }
    } else if (menu_open()) {
        /* menu cursor: both sticks, full tilt crosses the screen height in about a second */
        double speed = cfg.pad_cursor > 0 ? cfg.pad_cursor : (game_h ? game_h : 1080) * 0.9;
        double sx = fabs(lx) > fabs(rx) ? lx : rx, sy = fabs(ly) > fabs(ry) ? ly : ry;
        f = shape(sx, sy, &nx, &ny);
        pad_dx += speed * f * nx * dt;
        pad_dy -= speed * f * ny * dt;
        if (f > 0 || m->lX || m->lY)
            menu_keys = FALSE; /* the pointer was moved: A clicks again */
    }
    ix = (int)pad_dx;
    iy = (int)pad_dy;
    pad_dx -= ix;
    pad_dy -= iy;
    m->lX += ix;
    m->lY += iy;
    m->lZ += pad_wheel;
    pad_wheel = 0;
    for (i = 0; i < 4; i++)
        m->rgbButtons[i] |= pad_btn[i];
}

/* ---- Direct3D 9 ---------------------------------------------------------------------------- */

typedef IDirect3D9 *(WINAPI *Direct3DCreate9_t)(UINT);
typedef HRESULT (STDMETHODCALLTYPE *CreateDevice_t)(IDirect3D9 *, UINT, D3DDEVTYPE, HWND, DWORD, D3DPRESENT_PARAMETERS *, IDirect3DDevice9 **);
typedef HRESULT (STDMETHODCALLTYPE *Reset_t)(IDirect3DDevice9 *, D3DPRESENT_PARAMETERS *);
typedef HRESULT (STDMETHODCALLTYPE *Present_t)(IDirect3DDevice9 *, const RECT *, const RECT *, HWND, const RGNDATA *);
typedef HRESULT (STDMETHODCALLTYPE *SetSamplerState_t)(IDirect3DDevice9 *, DWORD, D3DSAMPLERSTATETYPE, DWORD);

static Direct3DCreate9_t real_Direct3DCreate9;
static CreateDevice_t real_CreateDevice;
static Reset_t real_Reset;
static Present_t real_Present;
static SetSamplerState_t real_SetSamplerState;
typedef void (STDMETHODCALLTYPE *SetGammaRamp_t)(IDirect3DDevice9 *, UINT, DWORD, const D3DGAMMARAMP *);
static SetGammaRamp_t real_SetGammaRamp;
static volatile LONG gamma_calls;

/*
 * Gamma ramp. The game sets its brightness option and its screen flashes (lightning, shocks) as a gamma ramp
 * (IDirect3DDevice9::SetGammaRamp). Only an exclusive fullscreen device shows it; the patch always uses a windowed
 * one (the Alt+Tab crash), where Windows ignores it. So the ramp is applied here, as the graphics card would: before
 * Present the back buffer is copied and drawn back through a 256-entry lookup texture by a small pixel shader
 * (compiled with the system's d3dcompiler_47.dll). An identity ramp costs nothing. [Display] GameGamma=0 turns it off.
 */
static D3DGAMMARAMP game_ramp;
static volatile LONG ramp_dirty, ramp_identity = 1;
static IDirect3DTexture9 *gamma_copy, *gamma_lut;
static IDirect3DPixelShader9 *gamma_ps;
static IDirect3DStateBlock9 *gamma_state;
static IDirect3DStateBlock9 *notice_state;   /* draw_notice's, also D3DPOOL_DEFAULT */
static UINT gamma_w, gamma_h;
static D3DFORMAT gamma_fmt;
static BOOL gamma_failed;

static const char gamma_hlsl[] =
    "sampler img : register(s0);\n"
    "sampler lut : register(s1);\n"
    "float4 main(float2 uv : TEXCOORD0) : COLOR {\n"
    "    float3 c = tex2D(img, uv).rgb * (255.0 / 256.0) + 0.5 / 256.0;\n"
    "    return float4(tex2D(lut, float2(c.r, 0.5)).r, tex2D(lut, float2(c.g, 0.5)).g, tex2D(lut, float2(c.b, 0.5)).b, 1);\n"
    "}\n";

/* CoCFix's Xbox brightness curve. Match only the eleven PC slider ramps so
 * coloured or temporary effects such as lightning retain their own ramps. */
static void gamma_remap_brightness(D3DGAMMARAMP *ramp)
{
    static BYTE pc[11][256], xbox[11][256];
    static BOOL ready;
    int notch, i, best = -1, best_error = 513;
    if (!ready) {
        for (notch = 0; notch <= 10; notch++) {
            for (i = 0; i < 256; i++) {
                pc[notch][i] = (BYTE)(255.0 * pow(i / 255.0, 1.0 / (0.5 + notch * 0.10)));
                xbox[notch][i] = (BYTE)(255.0 * pow(i / 255.0, 1.0 / (0.5 + notch * 0.07)));
            }
        }
        ready = TRUE;
    }
    for (i = 0; i < 256; i++)
        if (ramp->red[i] != ramp->green[i] || ramp->red[i] != ramp->blue[i])
            return;
    for (notch = 0; notch <= 10; notch++) {
        int error = 0;
        for (i = 0; i < 256; i++) {
            int delta = abs((ramp->red[i] >> 8) - pc[notch][i]);
            if (delta > 2)
                break;
            error += delta;
        }
        if (i == 256 && error < best_error) {
            best_error = error;
            best = notch;
        }
    }
    if (best < 0)
        return;
    for (i = 0; i < 256; i++) {
        WORD v = (WORD)(xbox[best][i] << 8);
        ramp->red[i] = ramp->green[i] = ramp->blue[i] = v;
    }
}

/* the game sets a gamma ramp (brightness option, flashes) - keep it */
static void STDMETHODCALLTYPE Hook_SetGammaRamp(IDirect3DDevice9 *dev, UINT chain, DWORD flags, const D3DGAMMARAMP *r)
{
    static WORD last[5];
    WORD now[5];
    int i;
    LONG identity = 1;

    gamma_calls++;
    if (chain == 0 && r) {
        game_ramp = *r;
        if (cfg.xbox_brightness)
            gamma_remap_brightness(&game_ramp);
        for (i = 0; i < 256 && identity; i++)
            if ((game_ramp.red[i] >> 8) != i || (game_ramp.green[i] >> 8) != i || (game_ramp.blue[i] >> 8) != i)
                identity = 0;
        ramp_identity = identity;
        ramp_dirty = 1;
        if (log_file) {
            for (i = 0; i < 5; i++)
                now[i] = r->red[i == 4 ? 255 : i * 64];
            if (memcmp(now, last, sizeof(now))) {
                memcpy(last, now, sizeof(now));
                logm("gamma ramp: red 0/64/128/192/255 -> %u %u %u %u %u (green 128 %u, blue 128 %u)", now[0] >> 8, now[1] >> 8,
                     now[2] >> 8, now[3] >> 8, now[4] >> 8, r->green[128] >> 8, r->blue[128] >> 8);
            }
        }
    }
    real_SetGammaRamp(dev, chain, flags, r);
}

/* D3DPOOL_DEFAULT things and the state block must go before a real Reset */
static void gamma_release_default(void)
{
    if (gamma_copy)
        IDirect3DTexture9_Release(gamma_copy);
    if (gamma_state)
        IDirect3DStateBlock9_Release(gamma_state);
    gamma_copy = NULL;
    gamma_state = NULL;
    if (notice_state)
        IDirect3DStateBlock9_Release(notice_state);
    notice_state = NULL;
}

static BOOL gamma_fail(const char *what, HRESULT hr)
{
    logm("gamma ramp emulation off: %s failed (%08lx)", what, (DWORD)hr);
    gamma_failed = TRUE;
    return FALSE;
}

static BOOL gamma_setup(IDirect3DDevice9 *dev, const D3DSURFACE_DESC *bd)
{
    HRESULT hr;

    if (!gamma_ps) {
        typedef HRESULT (WINAPI *D3DCompile_t)(LPCVOID, SIZE_T, LPCSTR, const D3D_SHADER_MACRO *, ID3DInclude *, LPCSTR,
                                               LPCSTR, UINT, UINT, ID3DBlob **, ID3DBlob **);
        HMODULE dc = LoadLibraryA("d3dcompiler_47.dll");
        D3DCompile_t compile = dc ? (D3DCompile_t)GetProcAddress(dc, "D3DCompile") : NULL;
        ID3DBlob *code = NULL, *err = NULL;

        if (!compile)
            return gamma_fail("loading d3dcompiler_47.dll", E_FAIL);
        hr = compile(gamma_hlsl, sizeof(gamma_hlsl) - 1, "gamma", NULL, NULL, "main", "ps_2_0", 0, 0, &code, &err);
        if (err)
            err->lpVtbl->Release(err);
        if (FAILED(hr))
            return gamma_fail("compiling the shader", hr);
        hr = IDirect3DDevice9_CreatePixelShader(dev, (const DWORD *)code->lpVtbl->GetBufferPointer(code), &gamma_ps);
        code->lpVtbl->Release(code);
        if (FAILED(hr))
            return gamma_fail("CreatePixelShader", hr);
        logm("gamma ramp emulation ready");
    }
    if (!gamma_lut) {
        hr = IDirect3DDevice9_CreateTexture(dev, 256, 1, 1, 0, D3DFMT_A8R8G8B8, D3DPOOL_MANAGED, &gamma_lut, NULL);
        if (FAILED(hr))
            return gamma_fail("lookup texture", hr);
        ramp_dirty = 1;
    }
    if (ramp_dirty) {
        D3DLOCKED_RECT lr;
        int i;

        ramp_dirty = 0;
        if (SUCCEEDED(IDirect3DTexture9_LockRect(gamma_lut, 0, &lr, NULL, 0))) {
            for (i = 0; i < 256; i++)
                ((DWORD *)lr.pBits)[i] = 0xFF000000 | (DWORD)(game_ramp.red[i] >> 8) << 16 |
                                         (DWORD)(game_ramp.green[i] >> 8) << 8 | (DWORD)(game_ramp.blue[i] >> 8);
            IDirect3DTexture9_UnlockRect(gamma_lut, 0);
        }
    }
    if (gamma_copy && (gamma_w != bd->Width || gamma_h != bd->Height || gamma_fmt != bd->Format))
        gamma_release_default();
    if (!gamma_copy) {
        hr = IDirect3DDevice9_CreateTexture(dev, bd->Width, bd->Height, 1, D3DUSAGE_RENDERTARGET, bd->Format,
                                            D3DPOOL_DEFAULT, &gamma_copy, NULL);
        if (FAILED(hr))
            return gamma_fail("copy texture", hr);
        gamma_w = bd->Width;
        gamma_h = bd->Height;
        gamma_fmt = bd->Format;
    }
    if (!gamma_state) {
        hr = IDirect3DDevice9_CreateStateBlock(dev, D3DSBT_ALL, &gamma_state);
        if (FAILED(hr))
            return gamma_fail("CreateStateBlock", hr);
    }
    return TRUE;
}

static void apply_gamma(IDirect3DDevice9 *dev)
{
    IDirect3DSurface9 *bb = NULL, *copy = NULL, *old_rt = NULL, *old_ds = NULL;
    D3DSURFACE_DESC bd;
    D3DVIEWPORT9 vp;
    struct { float x, y, z, rhw, u, v; } quad[4];
    int i;

    if (!cfg.game_gamma || ramp_identity || gamma_failed)
        return;
    if (FAILED(IDirect3DDevice9_GetBackBuffer(dev, 0, 0, D3DBACKBUFFER_TYPE_MONO, &bb)))
        return;
    IDirect3DSurface9_GetDesc(bb, &bd);
    if (!gamma_setup(dev, &bd) || FAILED(IDirect3DTexture9_GetSurfaceLevel(gamma_copy, 0, &copy))) {
        IDirect3DSurface9_Release(bb);
        return;
    }
    if (SUCCEEDED(IDirect3DDevice9_StretchRect(dev, bb, NULL, copy, NULL, D3DTEXF_NONE))) {
        IDirect3DStateBlock9_Capture(gamma_state);
        IDirect3DDevice9_GetRenderTarget(dev, 0, &old_rt);
        IDirect3DDevice9_GetDepthStencilSurface(dev, &old_ds);
        IDirect3DDevice9_SetRenderTarget(dev, 0, bb);
        IDirect3DDevice9_SetDepthStencilSurface(dev, NULL);
        vp.X = vp.Y = 0;
        vp.Width = bd.Width;
        vp.Height = bd.Height;
        vp.MinZ = 0;
        vp.MaxZ = 1;
        IDirect3DDevice9_SetViewport(dev, &vp);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_ZENABLE, D3DZB_FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_ZWRITEENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_ALPHABLENDENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_ALPHATESTENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_STENCILENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_SCISSORTESTENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_FOGENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_CULLMODE, D3DCULL_NONE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_COLORWRITEENABLE, 0xF);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_SRGBWRITEENABLE, FALSE);
        IDirect3DDevice9_SetRenderState(dev, D3DRS_FILLMODE, D3DFILL_SOLID);
        IDirect3DDevice9_SetVertexShader(dev, NULL);
        IDirect3DDevice9_SetPixelShader(dev, gamma_ps);
        IDirect3DDevice9_SetFVF(dev, D3DFVF_XYZRHW | D3DFVF_TEX1);
        IDirect3DDevice9_SetTexture(dev, 0, (IDirect3DBaseTexture9 *)gamma_copy);
        IDirect3DDevice9_SetTexture(dev, 1, (IDirect3DBaseTexture9 *)gamma_lut);
        for (i = 0; i < 2; i++) {
            IDirect3DDevice9_SetSamplerState(dev, i, D3DSAMP_MINFILTER, D3DTEXF_POINT);
            IDirect3DDevice9_SetSamplerState(dev, i, D3DSAMP_MAGFILTER, D3DTEXF_POINT);
            IDirect3DDevice9_SetSamplerState(dev, i, D3DSAMP_MIPFILTER, D3DTEXF_NONE);
            IDirect3DDevice9_SetSamplerState(dev, i, D3DSAMP_ADDRESSU, D3DTADDRESS_CLAMP);
            IDirect3DDevice9_SetSamplerState(dev, i, D3DSAMP_ADDRESSV, D3DTADDRESS_CLAMP);
            IDirect3DDevice9_SetSamplerState(dev, i, D3DSAMP_SRGBTEXTURE, FALSE);
        }
        for (i = 0; i < 4; i++) {
            quad[i].x = (i & 1 ? (float)bd.Width : 0.0f) - 0.5f;
            quad[i].y = (i & 2 ? (float)bd.Height : 0.0f) - 0.5f;
            quad[i].z = 0.0f;
            quad[i].rhw = 1.0f;
            quad[i].u = i & 1 ? 1.0f : 0.0f;
            quad[i].v = i & 2 ? 1.0f : 0.0f;
        }
        if (SUCCEEDED(IDirect3DDevice9_BeginScene(dev))) {
            IDirect3DDevice9_DrawPrimitiveUP(dev, D3DPT_TRIANGLESTRIP, 2, quad, sizeof(quad[0]));
            IDirect3DDevice9_EndScene(dev);
        }
        IDirect3DDevice9_SetRenderTarget(dev, 0, old_rt);
        IDirect3DDevice9_SetDepthStencilSurface(dev, old_ds);
        IDirect3DStateBlock9_Apply(gamma_state);
        if (old_rt)
            IDirect3DSurface9_Release(old_rt);
        if (old_ds)
            IDirect3DSurface9_Release(old_ds);
    }
    IDirect3DSurface9_Release(copy);
    IDirect3DSurface9_Release(bb);
}

/*
 * Multiplayer notice (#190): a line of text that the session wants on the screen, such as "Waiting for another player
 * to join" on the host's main menu (mp_notice). GDI draws it once into a texture, white on a dark panel, and each
 * frame before Present a quad with that texture goes over the bottom of the back buffer, after the gamma ramp.
 */
static IDirect3DTexture9 *notice_tex;
static char notice_drawn[200];
static UINT notice_for_w, notice_for_h, notice_tw, notice_th, notice_pw, notice_ph;
static BOOL notice_failed;

static UINT notice_pow2(UINT n)
{
    UINT p = 1;
    while (p < n)
        p <<= 1;
    return p;
}

/* the text into notice_tex, for a back buffer of w x h */
static BOOL notice_make(IDirect3DDevice9 *dev, UINT w, UINT h)
{
    BITMAPINFO bi;
    HDC dc;
    HFONT font, old_font;
    HBITMAP bmp, old_bmp;
    DWORD *bits = NULL;
    RECT r;
    D3DLOCKED_RECT lr;
    int font_h = (int)h / 28, pad, x, y;
    UINT tw, th;
    BOOL ok = FALSE;

    if (notice_tex)
        IDirect3DTexture9_Release(notice_tex);
    notice_tex = NULL;
    if (font_h < 14)
        font_h = 14;
    pad = font_h / 2;
    dc = CreateCompatibleDC(NULL);
    if (!dc)
        return FALSE;
    font = CreateFontA(-font_h, 0, 0, 0, FW_SEMIBOLD, FALSE, FALSE, FALSE, DEFAULT_CHARSET, OUT_DEFAULT_PRECIS,
                       CLIP_DEFAULT_PRECIS, ANTIALIASED_QUALITY, DEFAULT_PITCH | FF_SWISS, "Segoe UI");
    old_font = (HFONT)SelectObject(dc, font);
    r.left = r.top = 0;
    r.right = (LONG)(w * 3 / 4);
    r.bottom = 0;
    DrawTextA(dc, notice_drawn, -1, &r, DT_CALCRECT | DT_CENTER | DT_WORDBREAK | DT_NOPREFIX);
    tw = (UINT)(r.right - r.left) + 2 * (UINT)pad;
    th = (UINT)(r.bottom - r.top) + 2 * (UINT)pad;
    if (tw > w)
        tw = w;
    if (th > h / 2)
        th = h / 2;
    ZeroMemory(&bi, sizeof bi);
    bi.bmiHeader.biSize = sizeof bi.bmiHeader;
    bi.bmiHeader.biWidth = (LONG)tw;
    bi.bmiHeader.biHeight = -(LONG)th;   /* top-down */
    bi.bmiHeader.biPlanes = 1;
    bi.bmiHeader.biBitCount = 32;
    bi.bmiHeader.biCompression = BI_RGB;
    bmp = CreateDIBSection(dc, &bi, DIB_RGB_COLORS, (void **)&bits, NULL, 0);
    if (bmp && bits) {
        old_bmp = (HBITMAP)SelectObject(dc, bmp);
        ZeroMemory(bits, (SIZE_T)tw * th * 4);
        SetBkMode(dc, TRANSPARENT);
        SetTextColor(dc, RGB(255, 255, 255));
        r.left = pad;
        r.top = pad;
        r.right = (LONG)tw - pad;
        r.bottom = (LONG)th - pad;
        DrawTextA(dc, notice_drawn, -1, &r, DT_CENTER | DT_WORDBREAK | DT_NOPREFIX);
        GdiFlush();
        notice_pw = notice_pow2(tw);
        notice_ph = notice_pow2(th);
        if (SUCCEEDED(IDirect3DDevice9_CreateTexture(dev, notice_pw, notice_ph, 1, 0, D3DFMT_A8R8G8B8, D3DPOOL_MANAGED,
                                                     &notice_tex, NULL)) &&
            SUCCEEDED(IDirect3DTexture9_LockRect(notice_tex, 0, &lr, NULL, 0))) {
            for (y = 0; y < (int)notice_ph; y++) {
                DWORD *row = (DWORD *)((BYTE *)lr.pBits + y * lr.Pitch);
                for (x = 0; x < (int)notice_pw; x++) {
                    /* the panel is black at 160 of 255; the text's coverage (GDI's grey) blends white over it */
                    DWORD c = 0, cov, a, v;
                    if (x < (int)tw && y < (int)th) {
                        DWORD p = bits[y * (int)tw + x];
                        cov = (p >> 16 & 0xFF) > (p & 0xFF) ? p >> 16 & 0xFF : p & 0xFF;
                        if ((p >> 8 & 0xFF) > cov)
                            cov = p >> 8 & 0xFF;
                        a = cov + (255 - cov) * 160 / 255;
                        v = a ? cov * 255 / a : 0;
                        c = a << 24 | v << 16 | v << 8 | v;
                    }
                    row[x] = c;
                }
            }
            IDirect3DTexture9_UnlockRect(notice_tex, 0);
            notice_tw = tw;
            notice_th = th;
            ok = TRUE;
        }
        SelectObject(dc, old_bmp);
    }
    if (bmp)
        DeleteObject(bmp);
    SelectObject(dc, old_font);
    DeleteObject(font);
    DeleteDC(dc);
    if (!ok && notice_tex) {
        IDirect3DTexture9_Release(notice_tex);
        notice_tex = NULL;
    }
    return ok;
}

static void draw_notice(IDirect3DDevice9 *dev)
{
    IDirect3DSurface9 *bb = NULL, *old_rt = NULL, *old_ds = NULL;
    D3DSURFACE_DESC bd;
    D3DVIEWPORT9 vp;
    struct { float x, y, z, rhw, u, v; } quad[4];
    float left, top;
    int i;

    if (!mp_notice_text[0] || notice_failed)
        return;
    if (FAILED(IDirect3DDevice9_GetBackBuffer(dev, 0, 0, D3DBACKBUFFER_TYPE_MONO, &bb)))
        return;
    IDirect3DSurface9_GetDesc(bb, &bd);
    if (!notice_tex || strcmp(notice_drawn, mp_notice_text) || notice_for_w != bd.Width || notice_for_h != bd.Height) {
        lstrcpynA(notice_drawn, mp_notice_text, sizeof notice_drawn);
        notice_for_w = bd.Width;
        notice_for_h = bd.Height;
        if (!notice_make(dev, bd.Width, bd.Height)) {
            logm("multiplayer notice off: its texture couldn't be made");
            notice_failed = TRUE;
            IDirect3DSurface9_Release(bb);
            return;
        }
    }
    if (!notice_state && FAILED(IDirect3DDevice9_CreateStateBlock(dev, D3DSBT_ALL, &notice_state))) {
        notice_failed = TRUE;
        IDirect3DSurface9_Release(bb);
        return;
    }
    IDirect3DStateBlock9_Capture(notice_state);
    IDirect3DDevice9_GetRenderTarget(dev, 0, &old_rt);
    IDirect3DDevice9_GetDepthStencilSurface(dev, &old_ds);
    IDirect3DDevice9_SetRenderTarget(dev, 0, bb);
    IDirect3DDevice9_SetDepthStencilSurface(dev, NULL);
    vp.X = vp.Y = 0;
    vp.Width = bd.Width;
    vp.Height = bd.Height;
    vp.MinZ = 0;
    vp.MaxZ = 1;
    IDirect3DDevice9_SetViewport(dev, &vp);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ZENABLE, D3DZB_FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ZWRITEENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ALPHABLENDENABLE, TRUE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_SEPARATEALPHABLENDENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_BLENDOP, D3DBLENDOP_ADD);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_SRCBLEND, D3DBLEND_SRCALPHA);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_DESTBLEND, D3DBLEND_INVSRCALPHA);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_ALPHATESTENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_STENCILENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_SCISSORTESTENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_FOGENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_LIGHTING, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_CULLMODE, D3DCULL_NONE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_COLORWRITEENABLE, 0xF);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_SRGBWRITEENABLE, FALSE);
    IDirect3DDevice9_SetRenderState(dev, D3DRS_FILLMODE, D3DFILL_SOLID);
    IDirect3DDevice9_SetVertexShader(dev, NULL);
    IDirect3DDevice9_SetPixelShader(dev, NULL);
    IDirect3DDevice9_SetFVF(dev, D3DFVF_XYZRHW | D3DFVF_TEX1);
    IDirect3DDevice9_SetTexture(dev, 0, (IDirect3DBaseTexture9 *)notice_tex);
    IDirect3DDevice9_SetTexture(dev, 1, NULL);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_COLOROP, D3DTOP_SELECTARG1);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_COLORARG1, D3DTA_TEXTURE);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_ALPHAOP, D3DTOP_SELECTARG1);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_ALPHAARG1, D3DTA_TEXTURE);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_TEXCOORDINDEX, 0);
    IDirect3DDevice9_SetTextureStageState(dev, 0, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_DISABLE);
    IDirect3DDevice9_SetTextureStageState(dev, 1, D3DTSS_COLOROP, D3DTOP_DISABLE);
    IDirect3DDevice9_SetTextureStageState(dev, 1, D3DTSS_ALPHAOP, D3DTOP_DISABLE);
    IDirect3DDevice9_SetSamplerState(dev, 0, D3DSAMP_MINFILTER, D3DTEXF_POINT);
    IDirect3DDevice9_SetSamplerState(dev, 0, D3DSAMP_MAGFILTER, D3DTEXF_POINT);
    IDirect3DDevice9_SetSamplerState(dev, 0, D3DSAMP_MIPFILTER, D3DTEXF_NONE);
    IDirect3DDevice9_SetSamplerState(dev, 0, D3DSAMP_ADDRESSU, D3DTADDRESS_CLAMP);
    IDirect3DDevice9_SetSamplerState(dev, 0, D3DSAMP_ADDRESSV, D3DTADDRESS_CLAMP);
    IDirect3DDevice9_SetSamplerState(dev, 0, D3DSAMP_SRGBTEXTURE, FALSE);
    /* centred, a little above the bottom of the screen, below the menu's items */
    left = (float)((bd.Width - notice_tw) / 2);
    top = (float)bd.Height - (float)notice_th - (float)bd.Height / 14.0f;
    for (i = 0; i < 4; i++) {
        quad[i].x = left + (i & 1 ? (float)notice_tw : 0.0f) - 0.5f;
        quad[i].y = top + (i & 2 ? (float)notice_th : 0.0f) - 0.5f;
        quad[i].z = 0.0f;
        quad[i].rhw = 1.0f;
        quad[i].u = i & 1 ? (float)notice_tw / (float)notice_pw : 0.0f;
        quad[i].v = i & 2 ? (float)notice_th / (float)notice_ph : 0.0f;
    }
    if (SUCCEEDED(IDirect3DDevice9_BeginScene(dev))) {
        IDirect3DDevice9_DrawPrimitiveUP(dev, D3DPT_TRIANGLESTRIP, 2, quad, sizeof(quad[0]));
        IDirect3DDevice9_EndScene(dev);
    }
    IDirect3DDevice9_SetRenderTarget(dev, 0, old_rt);
    IDirect3DDevice9_SetDepthStencilSurface(dev, old_ds);
    IDirect3DStateBlock9_Apply(notice_state);
    if (old_rt)
        IDirect3DSurface9_Release(old_rt);
    if (old_ds)
        IDirect3DSurface9_Release(old_ds);
    IDirect3DSurface9_Release(bb);
}

static IDirect3D9 *d3d;
static UINT d3d_adapter;
static D3DDEVTYPE d3d_type;
static D3DCAPS9 caps;
static HWND game_window;
static int max_aniso;
static DWORD frames, last_report;
static D3DPRESENT_PARAMETERS current_pp;   /* what the device runs with */

static WNDPROC real_wndproc;
static RECT window_rect;     /* where the window is kept */
static DWORD window_style;

static BOOL window_dragged;  /* Window mode: the player is moving the window */
static void update_limiter(void);

static LRESULT CALLBACK Hook_WndProc(HWND w, UINT msg, WPARAM wp, LPARAM lp)
{
    if (msg == WM_DISPLAYCHANGE)
        update_limiter();
    if (msg == WM_ENTERSIZEMOVE)
        window_dragged = cfg.mode == MODE_WINDOWED;
    else if (msg == WM_EXITSIZEMOVE && window_dragged) {
        window_dragged = FALSE;
        if (!IsIconic(w))
            GetWindowRect(w, &window_rect);
    }
    if ((msg == WM_ACTIVATEAPP && !wp) || msg == WM_DESTROY)
        rumble_frame(FALSE);
    /* in a multiplayer session the game goes on in the background: without focus it would pause and stop drawing
     * frames (0x406910 clears its active flag at 0x6C8074), so the others would lose this player */
    if (msg == WM_ACTIVATEAPP && !wp && mpg.on)
        wp = 1;
    if (msg == WM_WINDOWPOSCHANGING && window_rect.right > window_rect.left) {
        WINDOWPOS *pos = (WINDOWPOS *)lp;
        /* minimising (Alt+Tab away) and dragging in Window mode stay allowed; any other move or resize is pinned */
        if (!IsIconic(w) && pos->x > -30000 && (pos->flags & (SWP_NOMOVE | SWP_NOSIZE)) != (SWP_NOMOVE | SWP_NOSIZE)) {
            pos->cx = window_rect.right - window_rect.left;
            pos->cy = window_rect.bottom - window_rect.top;
            if (window_dragged)
                pos->flags &= ~SWP_NOSIZE;
            else {
                pos->x = window_rect.left;
                pos->y = window_rect.top;
                pos->flags &= ~(SWP_NOMOVE | SWP_NOSIZE);
            }
        }
    } else if (msg == WM_STYLECHANGING && wp == (WPARAM)GWL_STYLE && window_style) {
        ((STYLESTRUCT *)lp)->styleNew = window_style | (((STYLESTRUCT *)lp)->styleNew & (WS_MINIMIZE | WS_VISIBLE | WS_DISABLED));
    }
    return CallWindowProcA(real_wndproc, w, msg, wp, lp);
}

static void place_window(HWND w, UINT bw, UINT bh)
{
    MONITORINFO mi;
    RECT r;
    DWORD style;

    if (!w)
        return;
    mi.cbSize = sizeof(mi);
    if (!GetMonitorInfoA(MonitorFromWindow(w, MONITOR_DEFAULTTOPRIMARY), &mi))
        return;
    if (cfg.mode != MODE_WINDOWED) {
        style = WS_POPUP | WS_VISIBLE;
        r = mi.rcMonitor;
    } else {
        static int placed_w, placed_h;
        int dx, dy;
        style = WINDOWED_STYLE;
        r.left = r.top = 0;
        r.right = bw;
        r.bottom = bh;
        AdjustWindowRect(&r, style, FALSE);
        dx = mi.rcWork.left + ((mi.rcWork.right - mi.rcWork.left) - (r.right - r.left)) / 2;
        dy = mi.rcWork.top + ((mi.rcWork.bottom - mi.rcWork.top) - (r.bottom - r.top)) / 2;
        /* a window larger than the screen keeps its title bar in reach */
        if (dx < mi.rcWork.left) dx = mi.rcWork.left;
        if (dy < mi.rcWork.top) dy = mi.rcWork.top;
        if (placed_w == r.right - r.left && placed_h == r.bottom - r.top) {
            /* the game resets its device on every focus change: stay where the player put the window */
            dx = window_rect.left;
            dy = window_rect.top;
        }
        placed_w = r.right - r.left;
        placed_h = r.bottom - r.top;
        OffsetRect(&r, dx - r.left, dy - r.top);
    }
    window_rect = r;
    window_style = style;
    /* the game resizes its window to the back buffer after device creation: keep ours */
    if (!real_wndproc)
        real_wndproc = (WNDPROC)SetWindowLongPtrA(w, GWLP_WNDPROC, (LONG_PTR)Hook_WndProc);
    SetWindowLongA(w, GWL_STYLE, (LONG)style);
    SetWindowLongA(w, GWL_EXSTYLE, GetWindowLongA(w, GWL_EXSTYLE) & ~(WS_EX_TOPMOST | WS_EX_WINDOWEDGE | WS_EX_CLIENTEDGE));
    SetWindowPos(w, HWND_NOTOPMOST, r.left, r.top, r.right - r.left, r.bottom - r.top, SWP_FRAMECHANGED | SWP_SHOWWINDOW);
}

/* vsync alone holds 60 fps only while the monitor really runs at 60 Hz (59 = 59.94): the switch can fail, and
   the rate can change later */
static void update_limiter(void)
{
    DEVMODEA dm;
    BOOL was = limiter_on;

    ZeroMemory(&dm, sizeof(dm));
    dm.dmSize = sizeof(dm);
    if (!EnumDisplaySettingsA(NULL, ENUM_CURRENT_SETTINGS, &dm))
        dm.dmDisplayFrequency = 0;
    limiter_on = !(cfg.mode == MODE_FULLSCREEN && cfg.vsync && cfg.fps > 0 &&
                   ((int)dm.dmDisplayFrequency == cfg.fps || (int)dm.dmDisplayFrequency == cfg.fps - 1));
    if (limiter_on != was)
        next_frame = 0;
    logm("monitor at %lu Hz, limiter %s", dm.dmDisplayFrequency, limiter_on ? "on" : "off (vsync)");
}

static void adjust_params(D3DPRESENT_PARAMETERS *pp)
{
    DWORD interval = D3DPRESENT_INTERVAL_IMMEDIATE;

    logm("present params in: %ux%u fmt %d windowed %d refresh %u interval %08lx msaa %d/%lu swap %d",
         pp->BackBufferWidth, pp->BackBufferHeight, pp->BackBufferFormat, pp->Windowed, pp->FullScreen_RefreshRateInHz,
         pp->PresentationInterval, pp->MultiSampleType, pp->MultiSampleQuality, pp->SwapEffect);

    if (pp->MultiSampleType != D3DMULTISAMPLE_NONE && d3d &&
        FAILED(IDirect3D9_CheckDeviceMultiSampleType(d3d, d3d_adapter, d3d_type,
                                                     pp->BackBufferFormat == D3DFMT_UNKNOWN ? D3DFMT_X8R8G8B8 : pp->BackBufferFormat,
                                                     TRUE, pp->MultiSampleType, NULL))) {
        logm("MSAA %d not supported - off", pp->MultiSampleType);
        pp->MultiSampleType = D3DMULTISAMPLE_NONE;
        pp->MultiSampleQuality = 0;
    }

    /* always a windowed device: an exclusive one is lost on Alt+Tab and the game cannot reset it */
    pp->Windowed = TRUE;
    pp->FullScreen_RefreshRateInHz = 0;
    if (cfg.vsync)
        interval = D3DPRESENT_INTERVAL_ONE;
    update_limiter();
    pp->PresentationInterval = interval;
    logm("present params out: windowed %d refresh %u interval %08lx", pp->Windowed,
         pp->FullScreen_RefreshRateInHz, pp->PresentationInterval);
}

static HRESULT STDMETHODCALLTYPE Hook_SetSamplerState(IDirect3DDevice9 *dev, DWORD s, D3DSAMPLERSTATETYPE type, DWORD value)
{
    if (type == D3DSAMP_MINFILTER && value == D3DTEXF_LINEAR && max_aniso > 1) {
        real_SetSamplerState(dev, s, D3DSAMP_MAXANISOTROPY, (DWORD)max_aniso);
        value = D3DTEXF_ANISOTROPIC;
    }
    return real_SetSamplerState(dev, s, type, value);
}

/* diagnostics (Log=1 only): pick up FPSLimit / FrameIndependent / mouse / pad changes of the ini while playing */
static void debug_reload(void)
{
    static FILETIME last;
    WIN32_FILE_ATTRIBUTE_DATA a;
    static const BYTE fld1[6] = { 0xDD, 0xD8, 0xD9, 0xE8, 0x90, 0x90 };

    if (!GetFileAttributesExA(ini_path, GetFileExInfoStandard, &a) || CompareFileTime(&a.ftLastWriteTime, &last) == 0)
        return;
    if (last.dwLowDateTime || last.dwHighDateTime) {
        load_settings();
        if (!cfg.pad || !cfg.pad_analog) {
            /* the pad no longer walks: give speed and direction back to the keys */
            set_walk_speed(1);
            pad_dir_on = 0;
        }
        if (!cfg.pad) {
            memset(pad_kbd, 0, sizeof(pad_kbd));
            memset(pad_btn, 0, sizeof(pad_btn));
        }
        if (cfg.pad && cfg.pad_analog && !walk_dir_patched)
            patch_walk_direction();
        if (frametime_site)
            write_code(frametime_site, cfg.fix_frametime ? fld1 : frametime_orig, 6);
        next_frame = 0;
        update_limiter();
        logm("ini reloaded: FPSLimit %d, FrameIndependent %d, mouse mode %d, sens %.2f, pad look %.0f",
             cfg.fps, cfg.fix_frametime, cfg.mouse, cfg.sens, cfg.pad_look);
    }
    last = a.ftLastWriteTime;
}

static HRESULT STDMETHODCALLTYPE Hook_Present(IDirect3DDevice9 *dev, const RECT *src, const RECT *dst, HWND wnd, const RGNDATA *dirty)
{
    HRESULT hr;
    DWORD now;

    corona_frame++;
    apply_gamma(dev);
    draw_notice(dev);
    limit_frame();
    hr = real_Present(dev, src, dst, wnd, dirty);
    mp_frame();
    rumble_frame(game_window && GetForegroundWindow() == game_window);
    update_mouse();
    if (!log_file)
        return hr;
    frame_stats();
    if (!IsBadReadPtr((void *)0x7AB350, 12)) {
        double x = ((float *)0x7AB350)[0], y = ((float *)0x7AB350)[1], d = sqrt((x - walk_last_x) * (x - walk_last_x) + (y - walk_last_y) * (y - walk_last_y));
        if (d > 0.01 && d < 100) {
            walk_dist += d;
            walk_dx += x - walk_last_x;
            walk_dy += y - walk_last_y;
            walk_frames++;
        }
        walk_last_x = x;
        walk_last_y = y;
    }
    track_look();
    frames++;
    now = GetTickCount();
    {
        /* with Log=1 ini changes apply within a quarter second (experiments compare frames side by side) */
        static DWORD last_ini_check;
        if (now - last_ini_check >= 250) {
            last_ini_check = now;
            debug_reload();
        }
    }
    if (now - last_report >= 5000) {
        logm("%.1f fps (longest frame %.1f ms), slider %d, mouse mul %.4g, view turned yaw %.2f deg pitch %.2f deg (%s)",
             frames * 1000.0 / (now - last_report), frame_ms_max, settings_obj ? *(int *)(settings_obj + 0x14) : -1,
             look_mul_yaw, yaw_sum * 57.29578, pitch_sum * 57.29578, in_play() ? "play" : "menu");
        logm("  input: %ld mouse polls, counts x %ld y %ld, %ld key-down samples, %ld failed polls, pad %d, look timer paused %d delta %.4f",
             di_polls, di_counts_x, di_counts_y, di_keys, di_fail, pad_index, timers_obj ? *LOOK_TIMER(0x0C) : -1,
             timers_obj ? *(float *)LOOK_TIMER(0) : -1.0f);
        logm("  walked %.1f units in %d frames (%.2f per frame), heading %.1f deg, view yaw %.1f deg, walk speed %.0f",
             walk_dist, walk_frames, walk_frames ? walk_dist / walk_frames : 0.0, atan2(walk_dy, walk_dx) * 57.29578,
             look_ctrl ? *(float *)(look_ctrl + 0x34) * 57.29578 : 0.0, config_obj ? *(float *)(config_obj + 0x5BC) : 0.0f);
        walk_dist = walk_dx = walk_dy = 0;
        logm("  post-effects active %04lx, skipped %04lx, gamma ramp calls %ld", post_effects_seen,
             post_effects_seen & post_effects_off, gamma_calls);
        report_lamp_glow();
        post_effects_seen = 0;
        gamma_calls = 0;
        walk_frames = 0;
        di_polls = di_counts_x = di_counts_y = di_keys = di_fail = 0;
        frames = 0;
        frame_ms_max = 0;
        yaw_sum = pitch_sum = 0;
        last_report = now;
    }
    return hr;
}

static HRESULT STDMETHODCALLTYPE Hook_Reset(IDirect3DDevice9 *dev, D3DPRESENT_PARAMETERS *pp)
{
    HRESULT hr;

    adjust_params(pp);
    /*
     * The game resets on every focus change, without releasing its D3DPOOL_DEFAULT resources, so
     * a real Reset fails (D3DERR_INVALIDCALL) and the game crashes - the original Alt+Tab crash.
     * A windowed device is not lost by focus changes: when nothing changes, there is nothing to reset.
     */
    if (IDirect3DDevice9_TestCooperativeLevel(dev) == D3D_OK && pp->BackBufferWidth == current_pp.BackBufferWidth &&
        pp->BackBufferHeight == current_pp.BackBufferHeight && pp->BackBufferFormat == current_pp.BackBufferFormat &&
        pp->MultiSampleType == current_pp.MultiSampleType && pp->Windowed == current_pp.Windowed &&
        pp->PresentationInterval == current_pp.PresentationInterval) {
        logm("Reset skipped (device not lost, nothing changed)");
        place_window(game_window, pp->BackBufferWidth, pp->BackBufferHeight);
        next_frame = 0;
        return D3D_OK;
    }
    gamma_release_default();
    hr = real_Reset(dev, pp);
    logm("Reset -> %08lx", (DWORD)hr);
    if (SUCCEEDED(hr)) {
        current_pp = *pp;
        corona_draw_error = D3D_OK;
        ui_record_backbuffer(dev, pp);
        place_window(game_window, pp->BackBufferWidth, pp->BackBufferHeight);
    }
    next_frame = 0;
    return hr;
}

static HRESULT STDMETHODCALLTYPE Hook_CreateDevice(IDirect3D9 *self_, UINT adapter, D3DDEVTYPE type, HWND focus, DWORD flags,
                                                   D3DPRESENT_PARAMETERS *pp, IDirect3DDevice9 **out)
{
    HRESULT hr;

    d3d_adapter = adapter;
    d3d_type = type;
    IDirect3D9_GetDeviceCaps(self_, adapter, type, &caps);
    max_aniso = cfg.anisotropy > (int)caps.MaxAnisotropy ? (int)caps.MaxAnisotropy : cfg.anisotropy;
    game_window = pp->hDeviceWindow ? pp->hDeviceWindow : focus;
    set_display_refresh(TRUE);
    adjust_params(pp);
    hr = real_CreateDevice(self_, adapter, type, focus, flags, pp, out);
    logm("CreateDevice adapter %u flags %08lx -> %08lx, anisotropy %d", adapter, flags, (DWORD)hr, max_aniso);
    if (FAILED(hr))
        return hr;
    current_pp = *pp;
    ui_record_backbuffer(*out, pp);
    place_window(game_window, pp->BackBufferWidth, pp->BackBufferHeight);
    if (!real_Present) {
        real_Present = (Present_t)patch_vtable(*out, 17, Hook_Present);
        real_Reset = (Reset_t)patch_vtable(*out, 16, Hook_Reset);
        if (max_aniso > 1)
            real_SetSamplerState = (SetSamplerState_t)patch_vtable(*out, 69, Hook_SetSamplerState);
        if (cfg.game_gamma || log_file)
            real_SetGammaRamp = (SetGammaRamp_t)patch_vtable(*out, 21, Hook_SetGammaRamp);
        real_SetVertexShaderConstantF = (SetVertexShaderConstantF_t)patch_vtable(*out, 94, Hook_SetVertexShaderConstantF);
        real_SetFVF = (SetFVF_t)patch_vtable(*out, 89, Hook_SetFVF);
        real_SetVertexShader = (SetVertexShader_t)patch_vtable(*out, 92, Hook_SetVertexShader);
        real_SetStreamSource = (SetStreamSource_t)patch_vtable(*out, 100, Hook_SetStreamSource);
        real_SetTexture = (SetTexture_t)patch_vtable(*out, 65, Hook_SetTexture);
        real_DrawPrimitive = (DrawPrimitive_t)patch_vtable(*out, 81, Hook_DrawPrimitive);
        real_DrawPrimitiveUP = (DrawPrimitiveUP_t)patch_vtable(*out, 83, Hook_DrawPrimitiveUP);
        logm("UI text scale hook %s", real_SetVertexShaderConstantF ? "installed" : "FAILED");
        logm("UI 2D hooks %s", real_SetFVF && real_SetVertexShader && real_SetStreamSource && real_SetTexture &&
             real_DrawPrimitive && real_DrawPrimitiveUP ? "installed" : "FAILED");
        if (cfg.xbox_lighting || cfg.character_lighting == 2)
            lighting_install(*out);
    }
    return hr;
}

static IDirect3D9 *WINAPI Hook_Direct3DCreate9(UINT sdk)
{
    IDirect3D9 *r = real_Direct3DCreate9(sdk);

    if (r && !real_CreateDevice)
        real_CreateDevice = (CreateDevice_t)patch_vtable(r, 16, Hook_CreateDevice);
    d3d = r;
    return r;
}

/* ---- DirectInput: the gamepad joins the game's own keyboard and mouse polls ---------------- */

typedef HRESULT (WINAPI *DirectInput8Create_t)(HINSTANCE, DWORD, REFIID, void **, void *);
typedef HRESULT (STDMETHODCALLTYPE *DICreateDevice_t)(void *, REFGUID, void **, void *);
typedef HRESULT (STDMETHODCALLTYPE *DIAcquire_t)(void *);
typedef HRESULT (STDMETHODCALLTYPE *DIGetDeviceState_t)(void *, DWORD, void *);
static DirectInput8Create_t real_DirectInput8Create;
static DICreateDevice_t real_DICreateDevice;
static DIAcquire_t real_DIAcquire;
static DIGetDeviceState_t real_DIGetDeviceState;

static HRESULT STDMETHODCALLTYPE Hook_DIAcquire(void *dev)
{
    HRESULT hr = real_DIAcquire(dev);
    static int logged;
    if (FAILED(hr) && logged++ < 20)
        logm("DirectInput Acquire -> %08lx", (DWORD)hr);
    return hr;
}

static HRESULT STDMETHODCALLTYPE Hook_DIGetDeviceState(void *dev, DWORD size, void *data)
{
    HRESULT hr = real_DIGetDeviceState(dev, size, data);

    /* a failed poll means the game is not in front: no pad input either */
    if (FAILED(hr)) {
        di_fail++;
        return hr;
    }
    if (size == sizeof(DIMOUSESTATE) || size == 20 /* DIMOUSESTATE2 */) {
        if (cfg.pad) {
            pad_read();
            pad_mouse((DIMOUSESTATE *)data);
        }
        di_polls++;
        di_counts_x += ((LONG *)data)[0];
        di_counts_y += ((LONG *)data)[1];
    } else if (size == 256) {
        int i;
        if (cfg.pad) {
            pad_read();
            for (i = 0; i < 256; i++)
                ((BYTE *)data)[i] |= pad_kbd[i];
        }
        for (i = 0; i < 256; i++)
            if (((BYTE *)data)[i] & 0x80)
                di_keys++;
    }
    return hr;
}

static HRESULT STDMETHODCALLTYPE Hook_DICreateDevice(void *self_, REFGUID guid, void **dev, void *outer)
{
    HRESULT hr = real_DICreateDevice(self_, guid, dev, outer);
    /* keyboard and mouse share one device vtable: hooking it once covers both */
    if (SUCCEEDED(hr) && !real_DIGetDeviceState) {
        real_DIAcquire = (DIAcquire_t)patch_vtable(*dev, 7, Hook_DIAcquire);
        real_DIGetDeviceState = (DIGetDeviceState_t)patch_vtable(*dev, 9, Hook_DIGetDeviceState);
    }
    return hr;
}

static HRESULT WINAPI Hook_DirectInput8Create(HINSTANCE inst, DWORD ver, REFIID iid, void **out, void *outer)
{
    HRESULT hr = real_DirectInput8Create(inst, ver, iid, out, outer);
    if (SUCCEEDED(hr) && !real_DICreateDevice)
        real_DICreateDevice = (DICreateDevice_t)patch_vtable(*out, 3, Hook_DICreateDevice);
    return hr;
}

/* ---- FMOD Ex (optional surround, diagnostics, and mod pack sounds) -------------------------- */

static BOOL mod_path(LPCSTR path, char *out, size_t n);
static volatile LONG mods_redirects;

typedef int (WINAPI *FMOD_System_Init_t)(void *, int, unsigned, void *);
typedef int (WINAPI *FMOD_Get1_t)(void *, int *);
typedef int (WINAPI *FMOD_GetSoftwareFormat_t)(void *, int *, int *, int *, int *, int *, int *);
typedef int (WINAPI *FMOD_GetHardwareChannels_t)(void *, int *, int *, int *);
typedef int (WINAPI *FMOD_CreateSound_t)(void *, const char *, unsigned, void *, void **);
typedef int (WINAPI *FMOD_PlaySound_t)(void *, int, void *, int, void **);
typedef int (WINAPI *FMOD_Channel_Stop_t)(void *);
static FMOD_System_Init_t real_FMOD_System_Init;
static FMOD_CreateSound_t real_FMOD_CreateSound;
static FMOD_PlaySound_t real_FMOD_PlaySound;
static FMOD_Channel_Stop_t real_FMOD_Channel_Stop;
static unsigned sound_modes_seen;

/* Adapted from CoCFix (Peter Lockett, MIT). Only change the verified main
 * mixer call. A rejected or non-six-channel configuration retries in stereo. */
static int init_audio_profile(void *sys, int channels, unsigned flags, void *extra, HMODULE fm,
                         FMOD_GetSoftwareFormat_t format, const void *caller)
{
    static const BYTE site[] = { 0xA1,0x20,0x49,0x6F,0x00,0x6A,0x00,0x68,0x00,0x09,0x00,0x00,
                                 0x6A,0x20,0x50,0xE8,0xB5,0x10,0x00,0x00 };
    static const BYTE reload[] = { 0x8B,0x0D,0x20,0x49,0x6F,0x00 };
    static const BYTE thunk[] = { 0xFF,0x25,0x68,0x83,0x62,0x00 };
    typedef int (WINAPI *SetMode)(void *, int);
    typedef int (WINAPI *GetVersion)(void *, unsigned *);
    typedef int (WINAPI *CloseAudio)(void *);
    SetMode set_mode;
    GetVersion get_version;
    CloseAudio close_audio;
    unsigned version = 0;
    int code, output_channels = 0;
    const char *stage;

    if (caller != (const void *)0x438567)
        return real_FMOD_System_Init(sys, channels, flags, extra);
    if (!fm || !sys || IsBadReadPtr((void *)0x438553, sizeof(site)) ||
        IsBadReadPtr((void *)0x43857F, sizeof(reload)) || IsBadReadPtr((void *)0x43961C, sizeof(thunk)) ||
        IsBadReadPtr((void *)0x6F4920, sizeof(void *)) ||
        memcmp((void *)0x438553, site, sizeof(site)) || memcmp((void *)0x43857F, reload, sizeof(reload)) ||
        memcmp((void *)0x43961C, thunk, sizeof(thunk)) || *(void **)0x6F4920 != sys ||
        GetProcAddress(fm, "FMOD_System_Init") != (FARPROC)real_FMOD_System_Init) {
        logm("audio: unrecognized mixer call; using game default");
        return real_FMOD_System_Init(sys, channels, flags, extra);
    }
    set_mode = (SetMode)GetProcAddress(fm, "FMOD_System_SetSpeakerMode");
    get_version = (GetVersion)GetProcAddress(fm, "FMOD_System_GetVersion");
    close_audio = (CloseAudio)GetProcAddress(fm, "FMOD_System_Close");
    if (!set_mode || !get_version || (cfg.audio_surround && (!format || !close_audio)) ||
        get_version(sys, &version) || version != 0x00040105) {
        logm("audio: unrecognized FMOD API; using game default");
        return real_FMOD_System_Init(sys, channels, flags, extra);
    }
    if (cfg.audio_headphones) {
        code = set_mode(sys, 2); /* FMOD_SPEAKERMODE_STEREO */
        if (code)
            logm("audio: headphone stereo mode rejected (%d); using game default", code);
        else
            logm("audio: stereo requested for headphones");
        return real_FMOD_System_Init(sys, channels, flags, extra);
    }

    code = set_mode(sys, 4); /* FMOD_SPEAKERMODE_5POINT1 */
    if (code) {
        logm("audio: 5.1 mode rejected (%d); using game default", code);
        return real_FMOD_System_Init(sys, channels, flags, extra);
    }
    stage = "initialize";
    code = real_FMOD_System_Init(sys, channels, flags, extra);
    if (!code) {
        int close_result;
        stage = "verify six output channels";
        code = format(sys, NULL, NULL, &output_channels, NULL, NULL, NULL);
        if (!code && output_channels == 6) {
            logm("audio: 5.1 active (six FMOD mixer channels)");
            return 0;
        }
        close_result = close_audio(sys);
        if (close_result) {
            logm("audio: could not close initialized mixer for stereo fallback (%d)", close_result);
            return 0;
        }
    }
    logm("audio: 5.1 fallback at %s (%d, %d output channels)", stage, code, output_channels);
    code = set_mode(sys, 2); /* FMOD_SPEAKERMODE_STEREO */
    if (code)
        logm("audio: could not select stereo (%d); retrying initialization", code);
    return real_FMOD_System_Init(sys, channels, flags, extra);
}

static int WINAPI Hook_FMOD_System_Init(void *sys, int channels, unsigned flags, void *extra)
{
    HMODULE fm = GetModuleHandleA("fmodex.dll");
    FMOD_Get1_t speaker = fm ? (FMOD_Get1_t)GetProcAddress(fm, "FMOD_System_GetSpeakerMode") : NULL;
    FMOD_Get1_t output = fm ? (FMOD_Get1_t)GetProcAddress(fm, "FMOD_System_GetOutput") : NULL;
    FMOD_GetSoftwareFormat_t fmt = fm ? (FMOD_GetSoftwareFormat_t)GetProcAddress(fm, "FMOD_System_GetSoftwareFormat") : NULL;
    FMOD_GetHardwareChannels_t hw = fm ? (FMOD_GetHardwareChannels_t)GetProcAddress(fm, "FMOD_System_GetHardwareChannels") : NULL;
    int sm = -1, out = -1, rate = 0, f = 0, och = 0, ich = 0, res = 0, bits = 0, h2 = 0, h3 = 0, ht = 0;
    int r = (cfg.audio_headphones || cfg.audio_surround)
        ? init_audio_profile(sys, channels, flags, extra, fm, fmt, _ReturnAddress())
        : real_FMOD_System_Init(sys, channels, flags, extra);

    if (!log_file)
        return r;
    if (!r && speaker) speaker(sys, &sm);
    if (!r && output) output(sys, &out);
    if (!r && fmt) fmt(sys, &rate, &f, &och, &ich, &res, &bits);
    if (!r && hw) hw(sys, &h2, &h3, &ht);
    logm("FMOD init(%d channels, flags %x) -> %d: output %d, speaker mode %d, %d Hz, %d out channels, hw voices 2d %d 3d %d",
         channels, flags, r, out, sm, rate, och, h2, h3);
    return r;
}

static int WINAPI Hook_FMOD_CreateSound(void *sys, const char *name, unsigned mode, void *info, void **sound)
{
    char mod[MAX_PATH];
    const char *source = name;
    BOOL from_memory = (mode & (0x800 | 0x1000)) != 0;
    int r;
    if ((mode & ~sound_modes_seen) && log_file) {
        sound_modes_seen |= mode;
        logm("FMOD sound mode %08x (%s)", mode, name && !from_memory ? name : "-");
    }
    if (name && !from_memory && mod_path(name, mod, sizeof(mod))) {
        if (InterlockedIncrement(&mods_redirects) <= 200)
            logm("mods: %s", mod);
        source = mod;
    }
    r = real_FMOD_CreateSound(sys, source, mode, info, sound);
    if (cfg.audio_trace)
        logm("audio: load sound=%p result=%d mode=%08x source=%s", !r && sound ? *sound : NULL, r, mode,
             from_memory ? "(memory/raw)" : source ? source : "-");
    return r;
}

static int WINAPI Hook_FMOD_PlaySound(void *sys, int index, void *sound, int paused, void **channel)
{
    int r = real_FMOD_PlaySound(sys, index, sound, paused, channel);
    if (cfg.audio_trace)
        logm("audio: play sound=%p channel=%p index=%d paused=%d result=%d",
             sound, !r && channel ? *channel : NULL, index, paused, r);
    return r;
}

static int WINAPI Hook_FMOD_Channel_Stop(void *channel)
{
    int r = real_FMOD_Channel_Stop(channel);
    if (cfg.audio_trace)
        logm("audio: stop channel=%p result=%d", channel, r);
    return r;
}

/* ---- mod packs ------------------------------------------------------------------------------
 * The launcher's Mods tab (DCoTE-mods mod packs) writes the enabled packs into <game>\mods, laid out
 * like the game folder, the way sucklead's DCoTEHook (MIT, github.com/sucklead/DCoTEHook) does it:
 *   - the game opens its files with paths relative to Engine ("..\Scripts\01_house.bat"); when
 *     <game>\mods has the same file, that one is opened instead (CreateFileA, GetFileAttributesA and
 *     FMOD's sound names);
 *   - mods\Settings\<name>.xml replaces one of the settings XMLs built into CoCMainWin32.exe. They are
 *     written into the exe's memory here, before the game runs (the ranges are DCoTEHook's). The game
 *     keeps each XML's length in the 4 bytes after it, so a replacement may not be longer than the
 *     original; a shorter one is padded with spaces. */

static char mods_dir[MAX_PATH]; /* "<game>\mods\" */
static char czech_audio_dir[MAX_PATH];
static BOOL mods_on;
static volatile LONG mods_redirects;

typedef HANDLE (WINAPI *CreateFileA_t)(LPCSTR, DWORD, DWORD, LPSECURITY_ATTRIBUTES, DWORD, DWORD, HANDLE);
typedef HANDLE (WINAPI *CreateFileW_t)(LPCWSTR, DWORD, DWORD, LPSECURITY_ATTRIBUTES, DWORD, DWORD, HANDLE);
typedef DWORD (WINAPI *GetFileAttributesA_t)(LPCSTR);
static CreateFileA_t real_CreateFileA;
static CreateFileW_t real_CreateFileW;
static wchar_t mods_root_w[MAX_PATH];
static GetFileAttributesA_t real_GetFileAttributesA;
static BOOL script_cheats_on;
static void track_cheat_script(HANDLE handle, const char *name, BOOL redirected);

static BOOL file_below(const char *dir, const char *rel, char *out, size_t n)
{
    DWORD a;
    char *c;

    if (!dir[0] || _snprintf(out, n, "%s%s", dir, rel) < 0)
        return FALSE;
    out[n - 1] = 0;
    for (c = out; *c; c++)
        if (*c == '/') *c = '\\';
    a = real_GetFileAttributesA ? real_GetFileAttributesA(out) : GetFileAttributesA(out);
    return a != INVALID_FILE_ATTRIBUTES && !(a & FILE_ATTRIBUTE_DIRECTORY);
}

/* The file to use for <game>\X: a mod's first, then the Czech dub's. */
static BOOL overlay_file(const char *rel, char *out, size_t n)
{
    size_t len = strlen(rel);
    return file_below(mods_dir, rel, out, n) ||
           (czech_audio_dir[0] && !_strnicmp(rel, "Pc Sound", 8) &&
            (rel[8] == '\\' || rel[8] == '/') && len > 12 &&
            !_stricmp(rel + len - 4, ".ogg") && !strstr(rel, "..") &&
            file_below(czech_audio_dir, rel, out, n));
}

/* <game>\mods\X for a game path "..\X", if that file exists. */
static BOOL mod_path(LPCSTR path, char *out, size_t n)
{
    if (!mods_on || !path || path[0] != '.' || path[1] != '.' || (path[2] != '\\' && path[2] != '/'))
        return FALSE;
    return overlay_file(path + 3, out, n);
}

static HANDLE WINAPI Hook_CreateFileA(LPCSTR name, DWORD access, DWORD share, LPSECURITY_ATTRIBUTES sa,
                                      DWORD disposition, DWORD flags, HANDLE tmpl)
{
    char mod[MAX_PATH];
    HANDLE file;
    size_t len;
    BOOL redirected = !(access & (GENERIC_WRITE | GENERIC_ALL)) && disposition == OPEN_EXISTING &&
                      mod_path(name, mod, sizeof(mod));

    if (!(access & (GENERIC_WRITE | GENERIC_ALL)) && disposition == OPEN_EXISTING)
        mpg_level_file(name);   /* in a multiplayer session: which level loads (#201) */
    if (redirected) {
        if (InterlockedIncrement(&mods_redirects) <= 200)
            logm("mods: %s", mod);
    } else {
        static volatile LONG seen;
        if (log_file && InterlockedIncrement(&seen) <= 40)
            logm("open: %s", name ? name : "-");
    }
    file = real_CreateFileA(redirected ? mod : name, access, share, sa, disposition, flags, tmpl);
    if (script_cheats_on && (access & GENERIC_READ) && !(access & (GENERIC_WRITE | GENERIC_ALL)) &&
        disposition == OPEN_EXISTING && !(flags & FILE_FLAG_OVERLAPPED)) {
        DWORD error = GetLastError();
        track_cheat_script(file, name, redirected);
        SetLastError(error);
    }
    if (lighting_pixel_file != TLS_OUT_OF_INDEXES && name && (len = strlen(name)) > 4 &&
        !_stricmp(name + len - 4, ".pso")) {
        DWORD error = GetLastError();
        wchar_t wide[MAX_PATH];
        if (MultiByteToWideChar(CP_ACP, 0, name, -1, wide, ARRAYSIZE(wide)))
            lighting_note_file(wide, !redirected && file != INVALID_HANDLE_VALUE && disposition == OPEN_EXISTING);
        else
            lighting_take_pixel_file();
        SetLastError(error);
    }
    return file;
}

static HANDLE WINAPI Hook_CreateFileW(LPCWSTR name, DWORD access, DWORD share, LPSECURITY_ATTRIBUTES sa,
                                      DWORD disposition, DWORD flags, HANDLE tmpl)
{
    wchar_t mod[MAX_PATH];
    BOOL redirected = FALSE;
    HANDLE file;
    DWORD error;
    static const wchar_t shader_dir[] = L"Resources\\PC\\SHADERS\\";
    if (mods_root_w[0] && name && !(access & (GENERIC_WRITE | GENERIC_ALL)) && disposition == OPEN_EXISTING &&
        name[0] == L'.' && name[1] == L'.' && name[2] == L'\\' &&
        !_wcsnicmp(name + 3, shader_dir, ARRAYSIZE(shader_dir) - 1)) {
        const wchar_t *base = name + 3 + ARRAYSIZE(shader_dir) - 1;
        const wchar_t *ext = wcsrchr(base, L'.');
        if (ext && !wcspbrk(base, L"\\/:") && (!lstrcmpiW(ext, L".vso") || !lstrcmpiW(ext, L".pso")) &&
            wcslen(mods_root_w) + wcslen(name + 3) < ARRAYSIZE(mod)) {
            DWORD attrs;
            swprintf_s(mod, ARRAYSIZE(mod), L"%ls%ls", mods_root_w, name + 3);
            attrs = GetFileAttributesW(mod);
            redirected = attrs != INVALID_FILE_ATTRIBUTES && !(attrs & FILE_ATTRIBUTE_DIRECTORY);
        }
    }
    file = real_CreateFileW(redirected ? mod : name, access, share, sa, disposition, flags, tmpl);
    error = GetLastError();
    lighting_note_file(name, !redirected && file != INVALID_HANDLE_VALUE && disposition == OPEN_EXISTING);
    SetLastError(error);
    return file;
}

static DWORD WINAPI Hook_GetFileAttributesA(LPCSTR name)
{
    char mod[MAX_PATH];

    return real_GetFileAttributesA(mod_path(name, mod, sizeof(mod)) ? mod : name);
}

/* The script store (CoCScriptStore.cpp) sizes its buffer for a level's .bat from FindFirstFileA's nFileSizeLow,
 * then reads the file it opens: without this, a mods bundle larger than the game's was cut to the game's size, and
 * the scripts at its end (the general ones) were read from past the buffer, so adding anything to a level crashed
 * it. A single file (no wildcards) is looked up in mods like CreateFileA; a listing is left alone. */
typedef HANDLE (WINAPI *FindFirstFileA_t)(LPCSTR, LPWIN32_FIND_DATAA);
static FindFirstFileA_t real_FindFirstFileA;

static HANDLE WINAPI Hook_FindFirstFileA(LPCSTR name, LPWIN32_FIND_DATAA fd)
{
    char mod[MAX_PATH];

    if (name && !strpbrk(name, "*?") && mod_path(name, mod, sizeof(mod)))
        return real_FindFirstFileA(mod, fd);
    return real_FindFirstFileA(name, fd);
}

/* Menu pictures (MainMenu\*.tga, *.dds) are loaded with D3DXCreateTextureFromFile(Ex)A, which opens the file
 * inside d3dx9_28.dll: the CreateFileA hook above (the exe's own imports) never sees it, so map the path here. */
typedef long (WINAPI *D3DXFromFileA_t)(void *, LPCSTR, void **);
typedef long (WINAPI *D3DXFromFileExA_t)(void *, LPCSTR, UINT, UINT, UINT, DWORD, DWORD, DWORD, DWORD, DWORD,
                                          DWORD, void *, void *, void **);
static D3DXFromFileA_t real_D3DXFromFileA;
static D3DXFromFileExA_t real_D3DXFromFileExA;

/* Menu pictures may come as "..\X" or as a plain relative path ("MainMenu/EngagingScreens/x.dds"): try
 * mods\X for both, with '/' read as '\'. Logs the first pictures it sees, to find the names the game uses. */
static BOOL mod_picture(LPCSTR name, char *buf, size_t n)
{
    if (mod_path(name, buf, n))
        return TRUE;
    if (!mods_on || !name || !name[0] || name[0] == '.' || name[0] == '\\' || name[0] == '/' || name[1] == ':')
        return FALSE;
    return overlay_file(name, buf, n);
}

static LPCSTR mod_or(LPCSTR name, char *buf, size_t n)
{
    {
        static volatile LONG seen;
        if (log_file && InterlockedIncrement(&seen) <= 60)
            logm("picture: %s", name ? name : "-");
    }
    if (!mod_picture(name, buf, n))
        return name;
    if (InterlockedIncrement(&mods_redirects) <= 200)
        logm("mods: %s", buf);
    return buf;
}

static long WINAPI Hook_D3DXFromFileA(void *dev, LPCSTR file, void **tex)
{
    char mod[MAX_PATH];
    return real_D3DXFromFileA(dev, mod_or(file, mod, sizeof(mod)), tex);
}

static long WINAPI Hook_D3DXFromFileExA(void *dev, LPCSTR file, UINT w, UINT h, UINT mips, DWORD usage, DWORD fmt,
                                        DWORD pool, DWORD filter, DWORD mipfilter, DWORD key, void *info, void *pal,
                                        void **tex)
{
    char mod[MAX_PATH];
    return real_D3DXFromFileExA(dev, mod_or(file, mod, sizeof(mod)), w, h, mips, usage, fmt, pool, filter, mipfilter,
                                key, info, pal, tex);
}

static const struct {
    const char *name, *root;
    DWORD start, range, lead; /* relative to the image base; lead: bytes of the text before start */
} mod_xmls[] = {
    {"settings", "DCoTESettings", 2369008, 19290, 0},
    {"LanguageRemap", "LangRemap", 2395928, 635, 0},
    {"Weapons", "WeaponAndDamageData", 2396568, 4011, 0},
    {"SoundData", "SoundData", 2400584, 1341, 0},
    {"PoolSizes", "PoolSizes", 2401936, 17414, 0},
    {"MythosRanking", "MythosRanking", 2419360, 4349, 0},
    {"MusicData", "SoundData", 2423720, 16560, 0},
    {"MemoryLayout", "MemoryLayout", 2440288, 26121, 0},
    {"Materials", "Materials", 2466416, 16939, 0},
    {"Levels", "LevelSettings", 2483360, 34233, 0},
    {"Journal", "Journal", 2517600, 501, 0},
    {"Inventory", "Inventory", 2518112, 11938, 0},
    {"DebugUser", "DebugSettings", 2530056, 75, 0},
    {"DebugScripts", "DebugScripts", 2530136, 7462, 0},
    {"DebugCulling", "DebugCulling", 2537608, 223, 0},
    {"Cinematics", "Cinematics", 2537840, 669, 0},
    {"Category0", "Category", 2538520, 4814, 0},
    {"Category1", "Category", 2543344, 18968, 0},
    {"Category2", "Category", 2562320, 14614, 0},
    {"BonusItem", "BonusItems", 2576944, 1280, 0},
    {"BloodSettings", "BloodData", 2578232, 109, 0},
    {"AnimSettings", "Anim_Settings", 2578352, 17246, 0},
    {"AITacticsSettings", "Tactics_Settings", 2595608, 4880, 0},
    {"AISpeedSettings", "AI_Speed_Settings", 2600496, 18476, 0},
    {"AICharacterTypeSettings", "AI_Settings", 2620320, 40721, 1344},
};

/* The length of the game's own text at p, checked against the length the game stores after it. */
static DWORD xml_length(const BYTE *p, DWORD range, DWORD lead)
{
    DWORD z = 0, l;

    while (z < range + 8 && p[z])
        z++;
    for (l = z + 1; l-- > 0 && l + 4 >= z;)
        if (*(const DWORD *)(p + ((l + lead + 3) & ~3u) - lead) == l + lead)
            return l;
    return 0;
}

/* Whether the first element of the text (after comments) is <root. */
static BOOL xml_root_is(const char *t, DWORD n, const char *root)
{
    DWORD i = 0, k = (DWORD)strlen(root);

    while (i + 4 <= n) {
        if (t[i] == '<' && t[i + 1] == '!' && t[i + 2] == '-' && t[i + 3] == '-') {
            for (i += 4; i + 3 <= n && !(t[i] == '-' && t[i + 1] == '-' && t[i + 2] == '>'); i++)
                ;
            i += 3;
        } else if (t[i] == '<') {
            return i + 1 + k <= n && memcmp(t + i + 1, root, k) == 0;
        } else {
            i++;
        }
    }
    return FALSE;
}

/* Whether the game's own parser (0x421C50) can read the text. It reads a line into 1024 bytes, without a check, and stops
 * at the first line without any character. The text between two tags goes into 256 bytes, without line ends and comments
 * but with spaces, and 128 characters of it before a tag stop the game (int 3 at 0x421C06). A tag's name goes into 128
 * bytes. The same as SettingsXml.Problem in ModPacks.cs and xml_safe in DCoTE Recomp. */
static BOOL xml_safe(const char *t, DWORD len)
{
    DWORD i, line = 0, text = 0, tag = 0;
    BOOL in_tag = FALSE, comment = FALSE;

    for (i = 0; i < len && t[i]; i++) {
        char ch = t[i];

        if (ch == '\n') {
            if (i == line)
                return FALSE;
            line = i + 1;
            continue;
        }
        if (i - line >= 1022)
            return FALSE;
        if (ch == '\r')
            continue;
        if (comment) {
            if (ch == '-' && i + 1 < len && t[i + 1] == '>') {
                comment = in_tag = FALSE;
                i++;
            }
        } else if (in_tag) {
            if (ch == '>') {
                in_tag = FALSE;
                text = 0;
            } else if (ch == '!' && !tag) {
                comment = TRUE;
            } else if (!(ch == '/' && !tag) && ++tag >= 128) {
                return FALSE;
            }
        } else if (ch == '<') {
            if (text >= 128)
                return FALSE;
            in_tag = TRUE;
            tag = 0;
        } else if (++text >= 256) {
            return FALSE;
        }
    }
    return TRUE;
}

/* Make the text as long as the game's own (len) with a comment, in lines, and give empty lines a space. Spaces alone would
 * count as text (xml_safe). */
static BOOL xml_fit(char *t, DWORD size, DWORD len)
{
    DWORD i, line = 0;

    while (size && strchr(" \t\r\n", t[size - 1]))
        size--;
    for (i = size; i < len; i++)
        t[i] = (i - size) % 100 == 99 && i + 4 < len ? '\n' : ' ';
    if (len >= size + 7) {
        memcpy(t + size, "<!--", 4);
        memcpy(t + len - 3, "-->", 3);
    }
    for (i = 0; i < len; i++) {
        if (t[i] == '\n' && i == line) {
            if (!i) {
                t[i] = ' ';
                continue;
            }
            t[i - 1] = ' ';   /* "a\n\n" becomes "a \n" */
            line = i + 1;
        } else if (t[i] == '\n') {
            line = i + 1;
        }
    }
    return xml_safe(t, len);
}

static void import_mod_xmls(void)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    int i;

    for (i = 0; i < (int)(sizeof(mod_xmls) / sizeof(mod_xmls[0])); i++) {
        char path[MAX_PATH], *buf;
        BYTE *at = base + mod_xmls[i].start;
        DWORD len, size, got = 0, old;
        HANDLE f;

        _snprintf(path, sizeof(path), "%sSettings\\%s.xml", mods_dir, mod_xmls[i].name);
        path[sizeof(path) - 1] = 0;
        f = CreateFileA(path, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, 0, NULL);
        if (f == INVALID_HANDLE_VALUE)
            continue;
        if (mod_xmls[i].start + mod_xmls[i].range + 8 > nt->OptionalHeader.SizeOfImage ||
            !(len = xml_length(at, mod_xmls[i].range, mod_xmls[i].lead)) ||
            !xml_root_is((const char *)at, len, mod_xmls[i].root)) {
            logm("mods: %s.xml skipped: this CoCMainWin32.exe is not the version the settings ranges are for", mod_xmls[i].name);
            CloseHandle(f);
            continue;
        }
        size = GetFileSize(f, NULL);
        buf = size <= len ? (char *)malloc(len) : NULL;
        if (buf && (!ReadFile(f, buf, size, &got, NULL) || got != size)) {
            free(buf);
            buf = NULL;
        }
        CloseHandle(f);
        if (!buf) {
            logm("mods: %s.xml skipped: %lu bytes, the game has room for %lu", mod_xmls[i].name, size, len);
            continue;
        }
        if (!xml_root_is(buf, size, mod_xmls[i].root)) {
            logm("mods: %s.xml skipped: it does not start with <%s>", mod_xmls[i].name, mod_xmls[i].root);
            free(buf);
            continue;
        }
        if (!xml_fit(buf, size, len)) {
            logm("mods: %s.xml skipped: it would crash the game (a line of more than 1022 characters, or 128 or more between two tags)", mod_xmls[i].name);
            free(buf);
            continue;
        }
        if (VirtualProtect(at, len, PAGE_READWRITE, &old)) {
            memcpy(at, buf, len);
            VirtualProtect(at, len, old, &old);
            logm("mods: %s.xml loaded (%lu of %lu bytes)", mod_xmls[i].name, size, len);
        }
        free(buf);
    }
}

/* Apply after the mod XML import so a modified intro list is respected. */
static void patch_legal_skip(void)
{
    static const char original[] = "<VideoNoSkip>legal.xmv</VideoNoSkip>";
    static const char skippable[] = "<Video>legal.xmv</Video>";
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    BYTE *settings = base + mod_xmls[0].start, *match = NULL;
    DWORD length, i;
    char replacement[sizeof(original) - 1];

    if (mod_xmls[0].start + mod_xmls[0].range + 8 > nt->OptionalHeader.SizeOfImage ||
        !(length = xml_length(settings, mod_xmls[0].range, 0)) ||
        !xml_root_is((const char *)settings, length, mod_xmls[0].root))
        return;
    for (i = 0; i + sizeof(replacement) <= length; i++) {
        if (memcmp(settings + i, original, sizeof(replacement))) continue;
        if (match) return;
        match = settings + i;
    }
    if (match) {
        memset(replacement, ' ', sizeof(replacement));
        memcpy(replacement, skippable, sizeof(skippable) - 1);
        write_code(match, replacement, sizeof(replacement));
        logm("intro: legal video can be skipped");
    }
}

static void init_mods(void)
{
    char *slash;
    DWORD a;

    /* <game>\Engine\CoCMainWin32.exe -> <game>\mods\ */
    GetModuleFileNameA(NULL, mods_dir, MAX_PATH - 8);
    if (!(slash = strrchr(mods_dir, '\\')))
        return;
    *slash = 0;
    if (!(slash = strrchr(mods_dir, '\\')))
        return;
    lstrcpyA(slash + 1, "mods\\");
    a = GetFileAttributesA(mods_dir);
    if (a == INVALID_FILE_ATTRIBUTES || !(a & FILE_ATTRIBUTE_DIRECTORY))
        return;
    mods_on = TRUE;
    logm("mods: %s", mods_dir);
    if (czech_dub) {
        char marker[MAX_PATH];
        int length = _snprintf(czech_audio_dir, ARRAYSIZE(czech_audio_dir), "%s.VoicePacks\\Czech\\", mods_dir);
        if (length < 0 || length >= ARRAYSIZE(czech_audio_dir) ||
            !file_below(czech_audio_dir, ".imported", marker, sizeof(marker)))
            czech_audio_dir[0] = 0;
        logm("Czech dubbing: %s", czech_audio_dir[0] ? "active" : "pack unavailable");
    }
    import_mod_xmls();
    real_GetFileAttributesA = (GetFileAttributesA_t)patch_iat("KERNEL32.dll", "GetFileAttributesA", Hook_GetFileAttributesA);
    real_FindFirstFileA = (FindFirstFileA_t)patch_iat("KERNEL32.dll", "FindFirstFileA", Hook_FindFirstFileA);
    if (!real_FindFirstFileA)
        logm("mods: FindFirstFileA not hooked, a mods script bundle larger than the game's is cut short");
    real_D3DXFromFileA = (D3DXFromFileA_t)patch_iat("d3dx9_28.dll", "D3DXCreateTextureFromFileA", Hook_D3DXFromFileA);
    real_D3DXFromFileExA = (D3DXFromFileExA_t)patch_iat("d3dx9_28.dll", "D3DXCreateTextureFromFileExA", Hook_D3DXFromFileExA);
    if (!real_D3DXFromFileA || !real_D3DXFromFileExA)
        logm("mods: a D3DX texture loader was not hooked, menu pictures in mods are not used");
}

#include "cheats.h"
#include "body_fade.h"
#include "script_fixes.h"
#include "loading_screens.h"
#include "frame_rate.h"

static void init_file_tracking(void)
{
    if (cfg.xbox_lighting || cfg.character_lighting == 2)
        lighting_pixel_file = TlsAlloc();
    script_cheats_on = real_cheat_read != NULL;
    if (mods_on || script_cheats_on || lighting_pixel_file != TLS_OUT_OF_INDEXES) {
        real_CreateFileA = (CreateFileA_t)patch_iat("KERNEL32.dll", "CreateFileA", Hook_CreateFileA);
        if (!real_CreateFileA && mods_on)
            logm("mods: CreateFileA not hooked, mod files are not used");
        if (!real_CreateFileA && script_cheats_on)
            logm("cheats: script changes unavailable (could not hook file opens)");
    }
    if (mods_on) {
        DWORD n = GetModuleFileNameW(NULL, mods_root_w, ARRAYSIZE(mods_root_w));
        wchar_t *slash = n && n < ARRAYSIZE(mods_root_w) ? wcsrchr(mods_root_w, L'\\') : NULL;
        if (slash) {
            *slash = 0;
            slash = wcsrchr(mods_root_w, L'\\');
        }
        if (slash && (size_t)(slash - mods_root_w) + ARRAYSIZE(L"\\mods\\") <= ARRAYSIZE(mods_root_w))
            wcscpy(slash, L"\\mods\\");
        else
            mods_root_w[0] = 0;
    }
    if (mods_root_w[0] || lighting_pixel_file != TLS_OUT_OF_INDEXES)
        real_CreateFileW = (CreateFileW_t)patch_iat("KERNEL32.dll", "CreateFileW", Hook_CreateFileW);
    if (lighting_pixel_file != TLS_OUT_OF_INDEXES) {
        logm("Xbox lighting: pixel shader filenames tracked via CreateFileA=%d CreateFileW=%d",
             real_CreateFileA != NULL, real_CreateFileW != NULL);
    } else if (cfg.xbox_lighting || cfg.character_lighting == 2) {
        logm("Xbox lighting: filename tracking unavailable; keeping PC pixel shaders");
    }
}

/* ---- script trace and crash report (only with [Debug] Log=1) ------------------------------------
 * The game's scripts start with Print("<name>.hfs"); the game sends its debug text to OutputDebugStringA.
 * Keep the last lines, log them, and when the game crashes, write the crash address and those lines,
 * so a crash can be traced to the script that was running. */

#define TRACE_LINES 48
static char trace_ring[TRACE_LINES][160];
static volatile LONG trace_next, trace_logged;
static CRITICAL_SECTION trace_lock;
typedef void (WINAPI *OutputDebugStringA_t)(LPCSTR);
typedef LPTOP_LEVEL_EXCEPTION_FILTER (WINAPI *SetUnhandledExceptionFilter_t)(LPTOP_LEVEL_EXCEPTION_FILTER);
static OutputDebugStringA_t real_OutputDebugStringA;
static SetUnhandledExceptionFilter_t real_SetUnhandledExceptionFilter;
static LPTOP_LEVEL_EXCEPTION_FILTER game_filter;
typedef BOOL (WINAPI *MiniDumpWriteDump_t)(HANDLE, DWORD, HANDLE, MINIDUMP_TYPE,
                                          PMINIDUMP_EXCEPTION_INFORMATION, PMINIDUMP_USER_STREAM_INFORMATION,
                                          PMINIDUMP_CALLBACK_INFORMATION);
static MiniDumpWriteDump_t write_minidump;

static void write_crash_files(EXCEPTION_POINTERS *ep)
{
    wchar_t folder[MAX_PATH], filename[MAX_PATH], *slash;
    SYSTEMTIME t;
    MEMORYSTATUSEX mem = { sizeof(MEMORYSTATUSEX) };
    DWORD pid = GetCurrentProcessId(), used;
    DWORD n = GetModuleFileNameW(NULL, folder, ARRAYSIZE(folder));
    HANDLE file;
    char text[640];
    int len;

    if (!n || n >= ARRAYSIZE(folder) || !(slash = wcsrchr(folder, L'\\')) ||
        (size_t)(slash - folder) + 80 >= ARRAYSIZE(folder))
        return;
    wcscpy(slash, L"\\crashes");
    if (!CreateDirectoryW(folder, NULL) && GetLastError() != ERROR_ALREADY_EXISTS)
        return;
    GetLocalTime(&t);
    swprintf_s(filename, ARRAYSIZE(filename), L"%ls\\crash-%04u%02u%02u-%02u%02u%02u-%lu.txt", folder,
               t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond, pid);
    file = CreateFileW(filename, GENERIC_WRITE, FILE_SHARE_READ, NULL, CREATE_NEW, 0, NULL);
    if (file != INVALID_HANDLE_VALUE) {
        GlobalMemoryStatusEx(&mem);
        len = _snprintf_s(text, sizeof(text), _TRUNCATE,
            "CoCHD 0.6.10\r\nException %08lX at %p, thread %lu\r\n"
            "Backbuffer %lux%lu, display mode %d, MSAA %u, refresh %lu Hz, Xbox lighting %d\r\n"
            "Free virtual address space: %llu MiB\r\nVerbose game log: %s\r\n",
            ep->ExceptionRecord->ExceptionCode, ep->ExceptionRecord->ExceptionAddress, GetCurrentThreadId(),
            ui_backbuffer_w, ui_backbuffer_h, cfg.mode, (unsigned)current_pp.MultiSampleType, game_hz, cfg.xbox_lighting,
            mem.ullAvailVirtual / (1024 * 1024), log_file ? "scripts\\CoCHD.log" : "disabled");
        if (len > 0)
            WriteFile(file, text, (DWORD)len, &used, NULL);
        CloseHandle(file);
    }
    if (write_minidump) {
        MINIDUMP_EXCEPTION_INFORMATION ex = { GetCurrentThreadId(), ep, FALSE };
        wcscpy(wcsrchr(filename, L'.'), L".dmp");
        file = CreateFileW(filename, GENERIC_WRITE, 0, NULL, CREATE_NEW, 0, NULL);
        if (file != INVALID_HANDLE_VALUE) {
            BOOL ok = write_minidump(GetCurrentProcess(), pid, file, MiniDumpNormal, &ex, NULL, NULL);
            CloseHandle(file);
            if (!ok) DeleteFileW(filename);
        }
    }
}

static void WINAPI Hook_OutputDebugStringA(LPCSTR s)
{
    if (s && s[0]) {
        size_t n;
        char *d;
        EnterCriticalSection(&trace_lock);
        d = trace_ring[trace_next++ % TRACE_LINES];
        lstrcpynA(d, s, sizeof(trace_ring[0]));
        for (n = lstrlenA(d); n > 0 && (d[n - 1] == '\n' || d[n - 1] == '\r'); n--)
            d[n - 1] = 0;
        if (InterlockedIncrement(&trace_logged) <= 20000)
            logm("debug: %s", d);
        LeaveCriticalSection(&trace_lock);
    }
    if (real_OutputDebugStringA)
        real_OutputDebugStringA(s);
}

/* The registers, and the values on the stack that point into the game's code: return addresses, oldest last.
   They name the functions that led to the crash (the crash address alone is often a shared helper, such as the
   C library's string compare). Some are leftovers rather than calls: read them as candidates. */
static void crash_stack(const CONTEXT *c)
{
    char *base = (char *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    char *lo = base + 0x1000, *hi = base + nt->OptionalHeader.SizeOfImage;
    const DWORD *sp = (const DWORD *)(ULONG_PTR)c->Esp;
    char line[256];
    int n = 0, len = 0, i;
    logm("CRASH: eax %08lX ebx %08lX ecx %08lX edx %08lX esi %08lX edi %08lX ebp %08lX esp %08lX",
         c->Eax, c->Ebx, c->Ecx, c->Edx, c->Esi, c->Edi, c->Ebp, c->Esp);
    line[0] = 0;
    __try {
        for (i = 0; i < 512 && n < 24; i++) {
            char *v = (char *)(ULONG_PTR)sp[i];
            if (v >= lo && v < hi) {
                len += _snprintf(line + len, sizeof(line) - len, " +%lX", (unsigned long)(v - base));
                if (++n % 8 == 0) {
                    logm("CRASH: stack%s", line);
                    len = 0;
                    line[0] = 0;
                }
            }
        }
    } __except (EXCEPTION_EXECUTE_HANDLER) {
    }
    if (len)
        logm("CRASH: stack%s", line);
}

static LONG WINAPI crash_filter(EXCEPTION_POINTERS *ep)
{
    static volatile LONG once;
    if (InterlockedIncrement(&once) == 1 && ep && ep->ExceptionRecord) {
        EXCEPTION_RECORD *r = ep->ExceptionRecord;
        HMODULE m = NULL;
        char mod[MAX_PATH] = "?";
        LONG i, first;
        set_display_refresh(FALSE);
        if (cfg.crash_report)
            write_crash_files(ep);
        GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                           (LPCSTR)r->ExceptionAddress, &m);
        if (m)
            GetModuleFileNameA(m, mod, sizeof(mod));
        logm("CRASH: exception %08lX at %p (%s+%lX)", r->ExceptionCode, r->ExceptionAddress,
             strrchr(mod, '\\') ? strrchr(mod, '\\') + 1 : mod, m ? (unsigned long)((char *)r->ExceptionAddress - (char *)m) : 0UL);
        if (r->ExceptionCode == EXCEPTION_ACCESS_VIOLATION && r->NumberParameters >= 2)
            logm("CRASH: %s address %p", r->ExceptionInformation[0] ? "writing" : "reading", (void *)r->ExceptionInformation[1]);
        if (ep->ContextRecord)
            crash_stack(ep->ContextRecord);
        logm("CRASH: last debug lines, oldest first:");
        first = trace_next > TRACE_LINES ? trace_next - TRACE_LINES : 0;
        for (i = first; i < trace_next; i++)
            logm("  %s", trace_ring[i % TRACE_LINES]);
    }
    return game_filter ? game_filter(ep) : EXCEPTION_CONTINUE_SEARCH;
}

/* the game may set its own filter: keep ours first and call theirs after */
static LPTOP_LEVEL_EXCEPTION_FILTER WINAPI Hook_SetUnhandledExceptionFilter(LPTOP_LEVEL_EXCEPTION_FILTER f)
{
    LPTOP_LEVEL_EXCEPTION_FILTER prev = game_filter;
    if (f != crash_filter)
        game_filter = f;
    return prev;
}

static void init_trace(void)
{
    if (cfg.log) {
        InitializeCriticalSection(&trace_lock);
        real_OutputDebugStringA = (OutputDebugStringA_t)patch_iat("KERNEL32.dll", "OutputDebugStringA", Hook_OutputDebugStringA);
    }
    if (cfg.crash_report && cfg.crash_dump) {
        HMODULE dbg = LoadLibraryExW(L"dbghelp.dll", NULL, LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (dbg) write_minidump = (MiniDumpWriteDump_t)GetProcAddress(dbg, "MiniDumpWriteDump");
    }
    SetUnhandledExceptionFilter(crash_filter);
    real_SetUnhandledExceptionFilter = (SetUnhandledExceptionFilter_t)patch_iat("KERNEL32.dll", "SetUnhandledExceptionFilter",
                                                                                Hook_SetUnhandledExceptionFilter);
    logm("trace: debug text %s, crash report on", real_OutputDebugStringA ? "logged" : "not hooked");
}

/* ---- entry --------------------------------------------------------------------------------- */

/* The launcher checks that the fixes run in the game it started (#184): an event named Local\CoCHD.<what>.<process id>,
 * "loaded" when Windows loads this DLL and "started" once start_fixes is done. It stays until the game exits. */
static void mark_running(const char *what)
{
    char name[64];
    sprintf(name, "Local\\CoCHD.%s.%lu", what, (unsigned long)GetCurrentProcessId());
    if (!CreateEventA(NULL, TRUE, TRUE, name))
        logm("launcher marker %s: error %lu", name, (unsigned long)GetLastError());
}

/* Everything that reads or changes the game's code or imports. */
static void start_fixes(void)
{
    init_mods();
    if (cfg.allow_legal_skip)
        patch_legal_skip();
    init_cheats();
    init_frame_rate();
    init_body_fade();
    init_script_fixes();
    if (cfg.loading_time)
        patch_loading_screens();
    init_file_tracking();
    choose_mode();
    patch_default_keys();
    patch_ui_layout();
    if (cfg.save_notice_placement)
        patch_save_notice();
    patch_camera_aspect();
    patch_player_fov();
    real_SHGetValueA = (SHGetValueA_t)patch_iat("SHLWAPI.dll", "SHGetValueA", Hook_SHGetValueA);
    real_Direct3DCreate9 = (Direct3DCreate9_t)patch_iat("d3d9.dll", "Direct3DCreate9", Hook_Direct3DCreate9);
    if (cfg.save_time_24h)
        real_GetTimeFormatA = (GetTimeFormatA_t)patch_iat("KERNEL32.dll", "GetTimeFormatA", Hook_GetTimeFormatA);
    if (cfg.log || cfg.crash_report)
        init_trace();
    if (cfg.log) {
        real_RemoveDirectoryA = (PathOp_t)patch_iat("KERNEL32.dll", "RemoveDirectoryA", Hook_RemoveDirectoryA);
        real_DeleteFileA = (PathOp_t)patch_iat("KERNEL32.dll", "DeleteFileA", Hook_DeleteFileA);
        real_CreateDirectoryA = (CreateDirectoryA_t)patch_iat("KERNEL32.dll", "CreateDirectoryA", Hook_CreateDirectoryA);
    }
    if (cfg.pad) {
        HMODULE x = LoadLibraryA("xinput1_4.dll");
        if (!x) x = LoadLibraryA("xinput1_3.dll");
        if (!x) x = LoadLibraryA("xinput9_1_0.dll");
        xinput_get = x ? (XInputGetState_t)GetProcAddress(x, "XInputGetState") : NULL;
        if (xinput_get)
            rumble_install(x);
        {
            HANDLE t;
            InitializeCriticalSection(&sony_lock);
            t = CreateThread(NULL, 0, sony_watcher, NULL, 0, NULL);
            if (t)
                CloseHandle(t);
        }
    }
    if (cfg.log || cfg.pad)
        real_DirectInput8Create = (DirectInput8Create_t)patch_iat("DINPUT8.dll", "DirectInput8Create", Hook_DirectInput8Create);
    if (cfg.log || cfg.audio_headphones || cfg.audio_surround)
        real_FMOD_System_Init = (FMOD_System_Init_t)patch_iat("fmodex.dll", "FMOD_System_Init", Hook_FMOD_System_Init);
    if (cfg.log || mods_on)
        real_FMOD_CreateSound = (FMOD_CreateSound_t)patch_iat("fmodex.dll", "FMOD_System_CreateSound", Hook_FMOD_CreateSound);
    if (cfg.log && cfg.audio_trace) {
        real_FMOD_PlaySound = (FMOD_PlaySound_t)patch_iat("fmodex.dll", "FMOD_System_PlaySound", Hook_FMOD_PlaySound);
        real_FMOD_Channel_Stop = (FMOD_Channel_Stop_t)patch_iat("fmodex.dll", "FMOD_Channel_Stop", Hook_FMOD_Channel_Stop);
        logm("audio: trace hooks load=%d play=%d stop=%d", real_FMOD_CreateSound != NULL,
             real_FMOD_PlaySound != NULL, real_FMOD_Channel_Stop != NULL);
    }
    logm("hooks: SHGetValueA %p, Direct3DCreate9 %p, DirectInput8Create %p, XInput %p, GetTimeFormatA %p",
         (void *)real_SHGetValueA, (void *)real_Direct3DCreate9, (void *)real_DirectInput8Create, (void *)xinput_get,
         (void *)real_GetTimeFormatA);
    patch_mouse();
    if (cfg.pad && cfg.pad_analog)
        patch_walk_direction();
    if (cfg.pad)
        patch_pad_lean();
    logm("walk direction %s", walk_dir_patched ? "analog" : "8-way");
    patch_film_grain();
    if (cfg.lamp_glow)
        patch_lamp_glow();
    if (accessibility_changed() || cfg.log)
        patch_accessibility();
    if (cfg.log)
        hook_post_effects();
    logm("film grain %s (%s)", grain_on ? "on" : "off", grain_patched ? "switchable" : "draw call not found");
    mp_start();
    if (mpg.on && !real_CreateFileA) {
        /* a multiplayer session needs to know which level the game loads (#201) */
        real_CreateFileA = (CreateFileA_t)patch_iat("KERNEL32.dll", "CreateFileA", Hook_CreateFileA);
        if (!real_CreateFileA)
            mpg_say("the game's file opens aren't seen: after the first level, the other players have no characters");
    }
    mark_running("started");
}

/* Steam's exe: see game_build.h. The first call from the game's own code starts the fixes. */
static volatile LONG code_waiting;
typedef BOOL (WINAPI *GetVersionExA_t)(LPOSVERSIONINFOA);
typedef void (WINAPI *GetStartupInfoA_t)(LPSTARTUPINFOA);
static GetVersionExA_t real_GetVersionExA;
static GetStartupInfoA_t real_GetStartupInfoA;

static void code_ready(DWORD caller)
{
    const BYTE *base = (const BYTE *)GetModuleHandleA(NULL);
    const IMAGE_NT_HEADERS *nt = (const IMAGE_NT_HEADERS *)(base + ((const IMAGE_DOS_HEADER *)base)->e_lfanew);
    const IMAGE_SECTION_HEADER *text = game_section(nt, ".text");

    if (!text || caller - (DWORD)base - text->VirtualAddress >= text->Misc.VirtualSize || !InterlockedExchange(&code_waiting, 0))
        return;
    same_code = check_code(base, nt);
    logm("Steam: the game has started, its code is %s", same_code ? "the same as GOG 1.0(A)" : "a build this version doesn't know");
    start_fixes();
}

static BOOL WINAPI Hook_GetVersionExA(LPOSVERSIONINFOA info)
{
    code_ready((DWORD)_ReturnAddress());
    return real_GetVersionExA(info);
}

static void WINAPI Hook_GetStartupInfoA(LPSTARTUPINFOA info)
{
    code_ready((DWORD)_ReturnAddress());
    real_GetStartupInfoA(info);
}

static void wait_for_code(void)
{
    code_waiting = 1;
    real_GetVersionExA = (GetVersionExA_t)patch_iat("KERNEL32.dll", "GetVersionExA", Hook_GetVersionExA);
    real_GetStartupInfoA = (GetStartupInfoA_t)patch_iat("KERNEL32.dll", "GetStartupInfoA", Hook_GetStartupInfoA);
    logm("Steam: waiting for the game to start (%s)", real_GetVersionExA && real_GetStartupInfoA ? "ready" : "imports not found");
}

BOOL WINAPI DllMain(HINSTANCE inst, DWORD reason, LPVOID reserved)
{
    if (reason == DLL_PROCESS_ATTACH) {
        typedef HANDLE (WINAPI *CreateWaitableTimerExW_t)(LPSECURITY_ATTRIBUTES, LPCWSTR, DWORD, DWORD);
        CreateWaitableTimerExW_t cwt;

        self = inst;
        DisableThreadLibraryCalls(inst);
        {
            /* the game's code and COM objects point into this DLL from now on: never unload it */
            HMODULE pinned;
            GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_PIN | GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS, (LPCSTR)DllMain, &pinned);
        }
        mark_running("loaded");
        load_settings();
        if (cfg.log)
            log_file = fopen(log_path, "w");
        logm("CoCHD.asi 0.6.10 - %s", ini_path);
        if (cfg.single_core) {
            DWORD_PTR process_mask, system_mask;
            BOOL applied = GetProcessAffinityMask(GetCurrentProcess(), &process_mask, &system_mask) &&
                           process_mask && SetProcessAffinityMask(GetCurrentProcess(), process_mask & (~process_mask + 1));
            logm("single CPU core: %s", applied ? "active" : "unavailable");
        }
        SetProcessDPIAware();
        timeBeginPeriod(1);
        QueryPerformanceFrequency(&qpc_freq);
        cwt = (CreateWaitableTimerExW_t)GetProcAddress(GetModuleHandleA("kernel32.dll"), "CreateWaitableTimerExW");
        if (cwt)
            wait_timer = cwt(NULL, NULL, 0x2 /* CREATE_WAITABLE_TIMER_HIGH_RESOLUTION */, TIMER_ALL_ACCESS);
        if (!wait_timer)
            wait_timer = CreateWaitableTimerA(NULL, TRUE, NULL);

        {
            const BYTE *base = (const BYTE *)GetModuleHandleA(NULL);
            if (code_locked((const IMAGE_NT_HEADERS *)(base + ((const IMAGE_DOS_HEADER *)base)->e_lfanew)))
                wait_for_code();
            else
                start_fixes();
        }
    } else if (reason == DLL_PROCESS_DETACH) {
        if (!reserved)
            rumble_frame(FALSE);
        set_display_refresh(FALSE);
        set_walk_speed(1);
        mp_quit();
        if (log_file)
            fclose(log_file);
    }
    return TRUE;
}
