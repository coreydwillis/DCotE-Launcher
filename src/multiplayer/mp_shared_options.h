/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room metadata registry of DCotE multiplayer options: host-authoritative rules vs local-only settings.
 * Standalone helper mirroring Brain Tumbler's shared_options.h / profile_settings_sync.h; bounds are checked against mp_net.h in tests.
 * Portable C (C99/C11) with no platform dependencies. */
#ifndef DCOTE_MP_SHARED_OPTIONS_H
#define DCOTE_MP_SHARED_OPTIONS_H

#include <stddef.h>
#include <string.h>

typedef enum {
    MP_OPT_HOST = 0,  /* Authoritative: host sends via welcome/state; guests follow it. */
    MP_OPT_LOCAL = 1  /* Local-only: each player keeps their own value. */
} MpOptionScope;

typedef struct {
    const char *key;      /* Session file / prefs key (e.g. "difficulty"). */
    const char *label;    /* Human-readable name. */
    const char *command;  /* Slash command in chat, or "" when none. */
    const char *help;     /* Short description. */
    MpOptionScope scope;
    int min_value;
    int max_value;
    int default_value;
} MpSharedOption;

static inline const MpSharedOption *mp_shared_options_table(size_t *count)
{
    static const MpSharedOption kOptions[] = {
        /* Host-authoritative rules */
        { "difficulty",    "Difficulty",        "/difficulty", "Game difficulty for everyone (0=each game, 1=easy, 2=normal, 3=hard, 4=mythos).", MP_OPT_HOST, 0, 4, 0 },
        { "friendly_fire", "Friendly Fire",     "/ff",         "Allow players' shots to hurt each other (0=off, 1=on).",                         MP_OPT_HOST, 0, 1, 0 },
        { "coop_enemies",  "Twice the Enemies", "/enemies",    "Spawn a second copy of each enemy in co-op (0=off, 1=on).",                      MP_OPT_HOST, 0, 1, 0 },
        { "allow_mods",    "Allow Mods",        "",            "Allow players with active mod packs to join (0=off, 1=on).",                      MP_OPT_HOST, 0, 1, 0 },
        { "mode",          "Game Mode",         "/mode",       "Session mode id (co-op, FFA, TDM, arcade modes).",                               MP_OPT_HOST, 0, 13, 0 },
        { "score_limit",   "Score Limit",       "",            "Match score limit (0=no limit).",                                                MP_OPT_HOST, 0, 999, 0 },
        { "time_limit",    "Time Limit",        "",            "Match time limit in seconds (0=no limit).",                                      MP_OPT_HOST, 0, 65535, 0 },
        { "lives",         "Lives",             "",            "Lives per player in elimination modes (0=unlimited).",                           MP_OPT_HOST, 0, 99, 0 },
        { "weapon_set",    "Weapon Set",        "",            "Starting weapon set index (0=default).",                                         MP_OPT_HOST, 0, 6, 0 },

        /* Local-only settings */
        { "name",          "Player Name",       "",            "Display name shown to other players.",                                           MP_OPT_LOCAL, 0, 0, 0 },
        { "port",          "UDP Port",          "",            "Local UDP port (1024 to 65535).",                                                MP_OPT_LOCAL, 1024, 65535, 39741 },
        { "coop_slot",     "Co-op Save Slot",   "/save",       "Host co-op save slot (0=off, 1 to 3).",                                         MP_OPT_LOCAL, 0, 3, 0 },
        { "mods_active",   "Mods Active",       "",            "Whether this player's launcher has mods enabled (0=no, 1=yes).",                 MP_OPT_LOCAL, 0, 1, 0 },
        { "listed",        "Public Listing",    "",            "List this room in the PsyNet public directory (0=private, 1=listed).",           MP_OPT_LOCAL, 0, 1, 0 }
    };
    if (count)
        *count = sizeof(kOptions) / sizeof(kOptions[0]);
    return kOptions;
}

static inline const MpSharedOption *mp_shared_option_find(const char *key)
{
    size_t i, n = 0;
    const MpSharedOption *tbl = mp_shared_options_table(&n);
    if (!key || !key[0])
        return NULL;
    for (i = 0; i < n; i++) {
        if (strcmp(tbl[i].key, key) == 0)
            return &tbl[i];
    }
    return NULL;
}

static inline const MpSharedOption *mp_shared_option_by_command(const char *cmd)
{
    size_t i, n = 0;
    const MpSharedOption *tbl = mp_shared_options_table(&n);
    if (!cmd || !cmd[0])
        return NULL;
    for (i = 0; i < n; i++) {
        if (tbl[i].command[0] && strcmp(tbl[i].command, cmd) == 0)
            return &tbl[i];
    }
    return NULL;
}

static inline int mp_shared_option_is_host(const char *key)
{
    const MpSharedOption *opt = mp_shared_option_find(key);
    return opt && opt->scope == MP_OPT_HOST;
}

static inline int mp_shared_option_validate(const char *key, int value)
{
    const MpSharedOption *opt = mp_shared_option_find(key);
    if (!opt)
        return 0;
    if (opt->min_value == 0 && opt->max_value == 0)
        return 1; /* string option */
    return value >= opt->min_value && value <= opt->max_value;
}

static inline int mp_shared_option_clamp(const char *key, int value)
{
    const MpSharedOption *opt = mp_shared_option_find(key);
    if (!opt)
        return 0;
    if (opt->min_value == 0 && opt->max_value == 0)
        return value;
    if (value < opt->min_value)
        return opt->min_value;
    if (value > opt->max_value)
        return opt->max_value;
    return value;
}

#endif /* DCOTE_MP_SHARED_OPTIONS_H */
