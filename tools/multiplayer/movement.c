/* Windows game adapter for the 01_HOUSE movement experiment. */
#include "movement_link.h"
#include <windows.h>
#include <shlobj.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>

#define PROXY_MARKER 987654.0f

typedef MpPosition Position;
typedef void (__fastcall *TeleportFn)(void *actor, void *unused, const Position *point);
typedef void (__fastcall *MenuInitFn)(void *menu, void *unused);
typedef void (__fastcall *StartLevelFn)(void *game, void *unused, const char *level, int difficulty);
typedef void *(__cdecl *GameFn)(void);

static TeleportFn teleport = (TeleportFn)0x005BD5F0;
static GameFn get_game = (GameFn)0x0040FED0;
static StartLevelFn start_level = (StartLevelFn)0x0040EB30;
static MenuInitFn initialize_menu = (MenuInitFn)0x00586E60;
static const volatile Position *player = (const volatile Position *)0x007AB350;
static MpLink link;
static int seat;
static DWORD last_log;
static FILE *trace;
static char profile_dir[MAX_PATH], trace_path[MAX_PATH];
static int started, proxy_ready;

static void __fastcall enter_test_map(void *menu, void *unused)
{
    initialize_menu(menu, unused);
    if (!started) {
        started = 1;
        if (!trace)
            trace = fopen(trace_path, "a");
        if (trace) {
            fprintf(trace, "Seat %d requested 01_HOUSE after main menu initialization\n", seat);
            fflush(trace);
        }
        // Use the normal level-start routine once the scene and menu resources exist.
        start_level(get_game(), NULL, "01_HOUSE", 0);
    }
}

static int replace_pointer(void *address, const void *value, size_t size)
{
    DWORD protect, ignored;
    if (!VirtualProtect(address, size, PAGE_EXECUTE_READWRITE, &protect))
        return 0;
    memcpy(address, value, size);
    FlushInstructionCache(GetCurrentProcess(), address, size);
    VirtualProtect(address, size, protect, &ignored);
    return 1;
}

/* Give the original game its own Documents folder for saves and Configuration.Data. */
static BOOL WINAPI isolated_documents(HWND window, LPSTR output, int folder, BOOL create)
{
    if ((folder & 0xff) != CSIDL_PERSONAL)
        return SHGetSpecialFolderPathA(window, output, folder, create);
    lstrcpyA(output, profile_dir);
    return TRUE;
}

static int isolate_documents(BYTE *base, IMAGE_NT_HEADERS *nt)
{
    DWORD directory = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT].VirtualAddress;
    IMAGE_IMPORT_DESCRIPTOR *module = (IMAGE_IMPORT_DESCRIPTOR *)(base + directory);
    void *replacement = isolated_documents;

    for (; module->Name; ++module) {
        IMAGE_THUNK_DATA *name, *entry;
        if (_stricmp((const char *)base + module->Name, "shell32.dll") != 0 || !module->OriginalFirstThunk)
            continue;
        name = (IMAGE_THUNK_DATA *)(base + module->OriginalFirstThunk);
        entry = (IMAGE_THUNK_DATA *)(base + module->FirstThunk);
        for (; name->u1.AddressOfData; ++name, ++entry) {
            if ((name->u1.Ordinal & IMAGE_ORDINAL_FLAG) == 0 &&
                strcmp((const char *)((IMAGE_IMPORT_BY_NAME *)(base + name->u1.AddressOfData))->Name,
                       "SHGetSpecialFolderPathA") == 0)
                return replace_pointer(&entry->u1.Function, &replacement, sizeof(replacement));
        }
    }
    return 0;
}

static void __fastcall update_proxy(void *actor, void *unused, const Position *point)
{
    Position newest, local;
    DWORD now;
    (void)unused;

    if (point->x != PROXY_MARKER || point->y != PROXY_MARKER + 1 || point->z != PROXY_MARKER + 2) {
        teleport(actor, NULL, point);
        return;
    }
    if (!trace) {
        trace = fopen(trace_path, "a");
    }
    if (!proxy_ready && trace) {
        fprintf(trace, "Seat %d entered the 01_HOUSE proxy script\n", seat);
        fflush(trace);
        proxy_ready = 1;
    }
    local = *player;
    now = GetTickCount();
    if (!mp_update(&link, local, now, &newest))
        return;
    teleport(actor, NULL, &newest);
    if (trace && now - last_log >= 250) {
        fprintf(trace, "local %lu %.2f %.2f %.2f | remote %lu %.2f %.2f %.2f\n",
                (unsigned long)link.next_sequence, local.x, local.y, local.z,
                (unsigned long)link.remote_sequence, newest.x, newest.y, newest.z);
        fflush(trace);
        last_log = now;
    }
}

BOOL WINAPI DllMain(HINSTANCE instance, DWORD reason, LPVOID reserved)
{
    BYTE *base = (BYTE *)GetModuleHandleA(NULL);
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    BYTE *site = (BYTE *)0x005B3926;
    MenuInitFn *menu_init = (MenuInitFn *)0x0069C8A8;
    MenuInitFn join = enter_test_map;
    const BYTE stock_call[] = { 0xe8, 0xc5, 0x9c, 0x00, 0x00 };
    BYTE replacement[5] = { 0xe8 };
    uint32_t displacement;

    (void)reserved;
    if (reason != DLL_PROCESS_ATTACH)
        return TRUE;
    DisableThreadLibraryCalls(instance);
    if (base != (BYTE *)0x00400000 || nt->FileHeader.TimeDateStamp != 0x43F60CAC ||
        memcmp(site, stock_call, sizeof(stock_call)) != 0 ||
        *menu_init != initialize_menu ||
        mp_configure(&link, getenv("DCOTE_MP_SEAT"), getenv("DCOTE_MP_ADDRESS"), getenv("DCOTE_MP_CODE")) != 1 ||
        GetEnvironmentVariableA("DCOTE_MP_PROFILE", profile_dir, sizeof(profile_dir)) >= sizeof(profile_dir) ||
        GetEnvironmentVariableA("DCOTE_MP_TRACE", trace_path, sizeof(trace_path)) >= sizeof(trace_path) ||
        !profile_dir[0] || !trace_path[0] || !isolate_documents(base, nt))
        return TRUE;

    seat = link.seat;
    displacement = (uint32_t)(uintptr_t)update_proxy - (uint32_t)(uintptr_t)(site + sizeof(replacement));
    memcpy(replacement + 1, &displacement, sizeof(displacement));
    if (replace_pointer(site, replacement, sizeof(replacement)))
        replace_pointer(menu_init, &join, sizeof(join));
    return TRUE;
}
