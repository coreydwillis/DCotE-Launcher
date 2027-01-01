/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room chat slash-command parser and history ring buffer for DCotE multiplayer. */
#ifndef DCOTE_MP_COMMANDS_H
#define DCOTE_MP_COMMANDS_H

#include <ctype.h>
#include <stddef.h>
#include <stdio.h>
#include <string.h>

#include "mp_chat_filter.h"

#define MP_CMD_ARG_MAX (MP_CHAT_MAX + 1)
#define MP_CMD_HISTORY_MAX 16

typedef enum {
    MP_CMD_CHAT = 0,
    MP_CMD_HELP,
    MP_CMD_PLAYERS,
    MP_CMD_TP,
    MP_CMD_LEAVE,
    MP_CMD_KICK,
    MP_CMD_BAN,
    MP_CMD_UNBAN,
    MP_CMD_LOCK,
    MP_CMD_DIFFICULTY,
    MP_CMD_FF,
    MP_CMD_ENEMIES,
    MP_CMD_MODE,
    MP_CMD_MAP,
    MP_CMD_SAVE,
    MP_CMD_UNKNOWN,
    MP_CMD_HOST_ONLY,
    MP_CMD_BAD_ARG
} MpCmdKind;

typedef struct {
    MpCmdKind kind;
    char cmd[24];
    char arg[MP_CMD_ARG_MAX];
    char error[96];
} MpParsedCmd;

typedef struct {
    char lines[MP_CMD_HISTORY_MAX][MP_CHAT_MAX + 1];
    int count;
    int cursor; /* -1 when not browsing history */
} MpChatHistory;

static int mp_cmd_eq_ci(const char *a, const char *b)
{
    while (*a && *b) {
        if (tolower((unsigned char)*a) != tolower((unsigned char)*b))
            return 0;
        a++;
        b++;
    }
    return *a == 0 && *b == 0;
}

/* Parses a sanitized chat line. Lines not starting with '/' are MP_CMD_CHAT.
 * Host-only commands return MP_CMD_HOST_ONLY when is_host == 0. */
static MpParsedCmd mp_cmd_parse(const char *raw, int is_host)
{
    MpParsedCmd out;
    char clean[MP_CHAT_MAX + 1];
    const char *sp;
    size_t clen;
    int needs_host = 0, needs_arg = 0;

    memset(&out, 0, sizeof(out));
    mp_chat_sanitize(raw, clean, sizeof(clean));
    if (!clean[0]) {
        out.kind = MP_CMD_UNKNOWN;
        return out;
    }
    if (clean[0] != '/') {
        out.kind = MP_CMD_CHAT;
        strncpy(out.arg, clean, sizeof(out.arg) - 1);
        return out;
    }

    sp = strchr(clean + 1, ' ');
    clen = sp ? (size_t)(sp - (clean + 1)) : strlen(clean + 1);
    if (clen >= sizeof(out.cmd))
        clen = sizeof(out.cmd) - 1;
    memcpy(out.cmd, clean + 1, clen);
    out.cmd[clen] = 0;
    if (sp) {
        while (*sp == ' ')
            sp++;
        strncpy(out.arg, sp, sizeof(out.arg) - 1);
    }

    if (mp_cmd_eq_ci(out.cmd, "help"))            out.kind = MP_CMD_HELP;
    else if (mp_cmd_eq_ci(out.cmd, "players"))    out.kind = MP_CMD_PLAYERS;
    else if (mp_cmd_eq_ci(out.cmd, "tp"))         { out.kind = MP_CMD_TP; needs_arg = 1; }
    else if (mp_cmd_eq_ci(out.cmd, "leave"))      out.kind = MP_CMD_LEAVE;
    else if (mp_cmd_eq_ci(out.cmd, "kick"))       { out.kind = MP_CMD_KICK; needs_host = 1; needs_arg = 1; }
    else if (mp_cmd_eq_ci(out.cmd, "ban"))        { out.kind = MP_CMD_BAN; needs_host = 1; needs_arg = 1; }
    else if (mp_cmd_eq_ci(out.cmd, "unban"))      { out.kind = MP_CMD_UNBAN; needs_host = 1; needs_arg = 1; }
    else if (mp_cmd_eq_ci(out.cmd, "lock"))       { out.kind = MP_CMD_LOCK; needs_host = 1; needs_arg = 1; }
    else if (mp_cmd_eq_ci(out.cmd, "difficulty")) { out.kind = MP_CMD_DIFFICULTY; needs_host = 1; needs_arg = 1; }
    else if (mp_cmd_eq_ci(out.cmd, "ff"))         { out.kind = MP_CMD_FF; needs_host = 1; needs_arg = 1; }
    else if (mp_cmd_eq_ci(out.cmd, "enemies"))    { out.kind = MP_CMD_ENEMIES; needs_host = 1; needs_arg = 1; }
    else if (mp_cmd_eq_ci(out.cmd, "mode"))       { out.kind = MP_CMD_MODE; needs_host = 1; needs_arg = 1; }
    else if (mp_cmd_eq_ci(out.cmd, "map"))        { out.kind = MP_CMD_MAP; needs_host = 1; needs_arg = 1; }
    else if (mp_cmd_eq_ci(out.cmd, "save"))       { out.kind = MP_CMD_SAVE; needs_host = 1; }
    else {
        out.kind = MP_CMD_UNKNOWN;
        snprintf(out.error, sizeof(out.error), "Unknown command: /%s", out.cmd);
        return out;
    }

    if (needs_host && !is_host) {
        out.kind = MP_CMD_HOST_ONLY;
        snprintf(out.error, sizeof(out.error), "/%s can only be used by the host.", out.cmd);
        return out;
    }
    if (needs_arg && !out.arg[0]) {
        out.kind = MP_CMD_BAD_ARG;
        snprintf(out.error, sizeof(out.error), "Usage: /%s <value>", out.cmd);
        return out;
    }
    if (out.kind == MP_CMD_DIFFICULTY) {
        if (!mp_cmd_eq_ci(out.arg, "1") && !mp_cmd_eq_ci(out.arg, "2") &&
            !mp_cmd_eq_ci(out.arg, "3") && !mp_cmd_eq_ci(out.arg, "4") &&
            !mp_cmd_eq_ci(out.arg, "easy") && !mp_cmd_eq_ci(out.arg, "normal") &&
            !mp_cmd_eq_ci(out.arg, "hard") && !mp_cmd_eq_ci(out.arg, "mythos")) {
            out.kind = MP_CMD_BAD_ARG;
            snprintf(out.error, sizeof(out.error), "Usage: /difficulty 1-4|easy|normal|hard|mythos");
            return out;
        }
    }
    if (out.kind == MP_CMD_LOCK || out.kind == MP_CMD_FF || out.kind == MP_CMD_ENEMIES) {
        if (!mp_cmd_eq_ci(out.arg, "on") && !mp_cmd_eq_ci(out.arg, "off")) {
            out.kind = MP_CMD_BAD_ARG;
            snprintf(out.error, sizeof(out.error), "Usage: /%s on|off", out.cmd);
            return out;
        }
    }
    return out;
}

static void mp_history_init(MpChatHistory *h)
{
    if (!h)
        return;
    memset(h, 0, sizeof(*h));
    h->cursor = -1;
}

static void mp_history_push(MpChatHistory *h, const char *line)
{
    char clean[MP_CHAT_MAX + 1];
    if (!h || !mp_chat_sanitize(line, clean, sizeof(clean)))
        return;
    if (h->count > 0 && strcmp(h->lines[h->count - 1], clean) == 0) {
        h->cursor = -1;
        return;
    }
    if (h->count >= MP_CMD_HISTORY_MAX) {
        memmove(h->lines[0], h->lines[1],
                (size_t)(MP_CMD_HISTORY_MAX - 1) * sizeof(h->lines[0]));
        h->count = MP_CMD_HISTORY_MAX - 1;
    }
    strcpy(h->lines[h->count++], clean);
    h->cursor = -1;
}

/* direction: +1 for older (Up), -1 for newer (Down). Returns NULL when back at empty prompt. */
static const char *mp_history_step(MpChatHistory *h, int direction)
{
    if (!h || h->count <= 0)
        return NULL;
    if (direction > 0) {
        if (h->cursor < 0)
            h->cursor = h->count - 1;
        else if (h->cursor > 0)
            h->cursor--;
        return h->lines[h->cursor];
    }
    if (direction < 0 && h->cursor >= 0) {
        if (h->cursor + 1 < h->count) {
            h->cursor++;
            return h->lines[h->cursor];
        }
        h->cursor = -1;
    }
    return NULL;
}

#endif /* DCOTE_MP_COMMANDS_H */
