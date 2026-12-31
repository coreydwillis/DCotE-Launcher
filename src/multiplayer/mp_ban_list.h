/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room host ban list and room lock helper for DCotE multiplayer.
 * Mirrors the file format and LAN/online matching rules of Brain Tumbler's ban_list.h. */
#ifndef DCOTE_MP_BAN_LIST_H
#define DCOTE_MP_BAN_LIST_H

#include <ctype.h>
#include <stddef.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#ifdef _WIN32
#include <windows.h>
#endif

#define MP_BAN_MAX 256
#define MP_BAN_ID_MAX 33
#define MP_BAN_ADDR_MAX 48
#define MP_BAN_NAME_MAX 64
#define MP_LOCK_REASON_MAX 96

typedef struct {
    char id[MP_BAN_ID_MAX];
    char address[MP_BAN_ADDR_MAX];
    char name[MP_BAN_NAME_MAX];
} MpBanEntry;

typedef struct {
    MpBanEntry entries[MP_BAN_MAX];
    int count;
    int locked;
    char lock_reason[MP_LOCK_REASON_MAX];
} MpBanList;

static int mp_ban_same_ci(const char *a, const char *b)
{
    if (!a || !b)
        return 0;
    while (*a && *b) {
        if (tolower((unsigned char)*a) != tolower((unsigned char)*b))
            return 0;
        a++;
        b++;
    }
    return *a == 0 && *b == 0;
}

static void mp_ban_copy(char *dst, size_t dst_cap, const char *src)
{
    size_t i = 0;
    if (!dst || dst_cap == 0)
        return;
    if (!src) {
        dst[0] = 0;
        return;
    }
    while (src[i] && i + 1 < dst_cap) {
        unsigned char c = (unsigned char)src[i];
        dst[i] = (c < 0x20 || c == 0x7F) ? ' ' : (char)c;
        i++;
    }
    dst[i] = 0;
    while (i > 0 && dst[i - 1] == ' ')
        dst[--i] = 0;
}

static void mp_ban_list_init(MpBanList *list)
{
    if (!list)
        return;
    memset(list, 0, sizeof(*list));
}

static void mp_ban_list_clear(MpBanList *list)
{
    if (!list)
        return;
    list->count = 0;
}

static void mp_ban_list_set_lock(MpBanList *list, int locked, const char *reason)
{
    if (!list)
        return;
    list->locked = locked ? 1 : 0;
    if (list->locked && reason && reason[0])
        mp_ban_copy(list->lock_reason, sizeof(list->lock_reason), reason);
    else
        list->lock_reason[0] = 0;
}

static int mp_ban_list_add(MpBanList *list, const char *id, const char *address, const char *name)
{
    MpBanEntry e;
    int i;
    if (!list)
        return 0;
    memset(&e, 0, sizeof(e));
    mp_ban_copy(e.id, sizeof(e.id), id);
    mp_ban_copy(e.address, sizeof(e.address), address);
    mp_ban_copy(e.name, sizeof(e.name), name);
    if (!e.id[0] && !e.address[0] && !e.name[0])
        return 0;

    /* Remove duplicate matching entry before appending newest at the end */
    for (i = 0; i < list->count; ) {
        MpBanEntry *cur = &list->entries[i];
        int same = (e.id[0] && strcmp(cur->id, e.id) == 0) ||
                   (!e.id[0] && !cur->id[0] &&
                    mp_ban_same_ci(cur->name, e.name) &&
                    strcmp(cur->address, e.address) == 0);
        if (same) {
            memmove(&list->entries[i], &list->entries[i + 1],
                    (size_t)(list->count - i - 1) * sizeof(MpBanEntry));
            list->count--;
        } else {
            i++;
        }
    }

    if (list->count >= MP_BAN_MAX) {
        memmove(&list->entries[0], &list->entries[1],
                (size_t)(MP_BAN_MAX - 1) * sizeof(MpBanEntry));
        list->count = MP_BAN_MAX - 1;
    }
    list->entries[list->count++] = e;
    return 1;
}

static int mp_ban_list_remove_by_name(MpBanList *list, const char *name)
{
    int i, removed = 0;
    if (!list || !name || !name[0])
        return 0;
    for (i = 0; i < list->count; ) {
        if (mp_ban_same_ci(list->entries[i].name, name)) {
            memmove(&list->entries[i], &list->entries[i + 1],
                    (size_t)(list->count - i - 1) * sizeof(MpBanEntry));
            list->count--;
            removed++;
        } else {
            i++;
        }
    }
    return removed;
}

/* Online (empty address): match by ID or case-insensitive name.
 * LAN / direct IP (non-empty address): match by ID or exact address. */
static int mp_ban_list_is_banned(const MpBanList *list, const char *id, const char *name, const char *address)
{
    int i;
    if (!list)
        return 0;
    for (i = 0; i < list->count; i++) {
        const MpBanEntry *b = &list->entries[i];
        if (id && id[0] && b->id[0] && strcmp(b->id, id) == 0)
            return 1;
        if (address && address[0]) {
            if (b->address[0] && strcmp(b->address, address) == 0)
                return 1;
        } else {
            if (name && name[0] && b->name[0] && mp_ban_same_ci(b->name, name))
                return 1;
        }
    }
    return 0;
}

/* Returns 1 if join is allowed, 0 if refused (writes a clear message into reason_out). */
static int mp_ban_list_check_join(const MpBanList *list, const char *id, const char *name,
                                  const char *address, int is_rejoin, char *reason_out, size_t reason_cap)
{
    if (!list)
        return 1;
    if (mp_ban_list_is_banned(list, id, name, address)) {
        if (reason_out && reason_cap > 0)
            snprintf(reason_out, reason_cap, "You are banned from this room.");
        return 0;
    }
    if (list->locked && !is_rejoin) {
        if (reason_out && reason_cap > 0) {
            if (list->lock_reason[0])
                snprintf(reason_out, reason_cap, "This room is locked: %s", list->lock_reason);
            else
                snprintf(reason_out, reason_cap, "This room is locked by the host.");
        }
        return 0;
    }
    if (reason_out && reason_cap > 0)
        reason_out[0] = 0;
    return 1;
}

static int mp_ban_atomic_replace(const char *tmp_path, const char *final_path)
{
#ifdef _WIN32
    if (MoveFileExA(tmp_path, final_path, MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH))
        return 1;
    DeleteFileA(tmp_path);
    return 0;
#else
    if (rename(tmp_path, final_path) == 0)
        return 1;
    remove(tmp_path);
    return 0;
#endif
}

static int mp_ban_list_save(const MpBanList *list, const char *path)
{
    char tmp_path[520];
    FILE *f;
    int i;
    if (!list || !path || !path[0])
        return 0;
    if (snprintf(tmp_path, sizeof(tmp_path), "%s.tmp", path) >= (int)sizeof(tmp_path))
        return 0;
    f = fopen(tmp_path, "wb");
    if (!f)
        return 0;
    for (i = 0; i < list->count; i++) {
        const MpBanEntry *b = &list->entries[i];
        fprintf(f, "ban %s %s %s\n",
                b->id[0] ? b->id : "-",
                b->address[0] ? b->address : "-",
                b->name);
    }
    {
        int write_err = ferror(f);
        int close_err = fclose(f);
        if (write_err || close_err != 0) {
            remove(tmp_path);
            return 0;
        }
    }
    return mp_ban_atomic_replace(tmp_path, path);
}

static int mp_ban_list_load(MpBanList *list, const char *path)
{
    FILE *f;
    char line[256];
    MpBanList tmp;
    int read_err;
    if (!list || !path || !path[0])
        return 0;
    f = fopen(path, "rb");
    if (!f)
        return 0;
    mp_ban_list_init(&tmp);
    while (fgets(line, (int)sizeof(line), f)) {
        char id[MP_BAN_ID_MAX], addr[MP_BAN_ADDR_MAX], name[MP_BAN_NAME_MAX];
        char *p, *tok_end;
        size_t len;
        len = strlen(line);
        while (len > 0 && (line[len - 1] == '\n' || line[len - 1] == '\r'))
            line[--len] = 0;
        if (len == 0)
            continue;
        if (strncmp(line, "ban ", 4) != 0) {
            fclose(f);
            return 0;
        }
        p = line + 4;
        tok_end = strchr(p, ' ');
        if (!tok_end) {
            fclose(f);
            return 0;
        }
        *tok_end = 0;
        mp_ban_copy(id, sizeof(id), strcmp(p, "-") == 0 ? "" : p);
        p = tok_end + 1;
        tok_end = strchr(p, ' ');
        if (tok_end) {
            *tok_end = 0;
            mp_ban_copy(addr, sizeof(addr), strcmp(p, "-") == 0 ? "" : p);
            mp_ban_copy(name, sizeof(name), tok_end + 1);
        } else {
            mp_ban_copy(addr, sizeof(addr), strcmp(p, "-") == 0 ? "" : p);
            name[0] = 0;
        }
        if (!mp_ban_list_add(&tmp, id, addr, name)) {
            fclose(f);
            return 0;
        }
    }
    read_err = ferror(f);
    fclose(f);
    if (read_err)
        return 0;
    memcpy(list->entries, tmp.entries, sizeof(list->entries));
    list->count = tmp.count;
    return 1;
}

#endif /* DCOTE_MP_BAN_LIST_H */
