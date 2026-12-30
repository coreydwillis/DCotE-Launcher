/* A stand-in player for testing the multiplayer preview against a real game: it joins a host with the shared
 * network code (src/multiplayer/mp_net.h) and walks a path in 01 House, back and forth, so the host's log shows
 * whether that player's character follows.
 * Usage: multiplayer_bot [host address] [seconds] [name]. Build: cl /W3 tests\multiplayer_bot.c ws2_32.lib */
#define _CRT_SECURE_NO_WARNINGS
#include "../src/multiplayer/mp_net.h"
#include <stdlib.h>
#ifdef _WIN32
#pragma comment(lib, "ws2_32.lib")
static uint32_t now_ms(void) { return GetTickCount(); }
static void nap(int ms) { Sleep(ms); }
#else
#include <time.h>
static uint32_t now_ms(void) { struct timespec t; clock_gettime(CLOCK_MONOTONIC, &t); return (uint32_t)(t.tv_sec * 1000 + t.tv_nsec / 1000000); }
static void nap(int ms) { struct timespec t = { ms / 1000, (ms % 1000) * 1000000L }; nanosleep(&t, NULL); }
#endif

#define MPG_BUILD 0x43F60CACu   /* as mp_game.h */

/* the way from the start of 01 House to the street, as the level's opening walks it */
static const MpVec path[] = { { 2658, -3275, -1218 }, { 2663, -3426, -1226 }, { 1057, -3644, -1133 }, { 176, -3838, -1226 } };
#define POINTS (int)(sizeof path / sizeof path[0])
#define SPEED 200.0f   /* units a second: walking */

static void say(const char *text) { printf("bot: %s\n", text); fflush(stdout); }

int main(int argc, char **argv)
{
    MpNet net;
    MpConfig cfg;
    uint32_t start, last_print = 0;
    int seconds = argc > 2 ? atoi(argv[2]) : 60, leg = 0, dir = 1;
    float along = 0, yaw = 0;
    uint32_t stand_until = 0;
    /* A fact of this bot's game to share in 01 House: dead:name, door:name=0 or 1,
     * lock:name=0 or 1, item:name, or spent:name. */
    const char *fact = argc > 4 ? argv[4] : NULL;
    MpVec here = path[0];
#ifdef _WIN32
    WSADATA wsa;
    WSAStartup(MAKEWORD(2, 2), &wsa);
#endif
    memset(&cfg, 0, sizeof cfg);
    cfg.role = MP_JOIN;
    cfg.port = MP_PORT;
    cfg.build = MPG_BUILD;
    snprintf(cfg.address, sizeof cfg.address, "%s", argc > 1 ? argv[1] : "127.0.0.1");
    snprintf(cfg.name, sizeof cfg.name, "%s", argc > 3 ? argv[3] : "Bot");
    snprintf(cfg.level, sizeof cfg.level, "01_HOUSE");
    if (!mp_open(&net, &cfg, say))
        return 1;
    start = now_ms();
    while (now_ms() - start < (uint32_t)seconds * 1000u) {
        uint32_t now = now_ms();
        MpState s;
        memset(&s, 0, sizeof s);
        if (net.slot >= 0 && fact && now - start > 3000) {
            char key[MP_KEY], name[MP_KEY - 9];   /* "01_HOUSE/" and the name fit in a key */
            int open = 1;
            if (sscanf(fact, "lock:%38[^=]=%d", name, &open) >= 1) {
                snprintf(key, sizeof key, "01_HOUSE/%s", name);
                printf("bot: %s %s here\n", key, open ? "locked" : "unlocked");
                mp_world_set(&net, MP_W_LOCK, key, open != 0);
            } else if (!strncmp(fact, "item:", 5) || !strncmp(fact, "spent:", 6)) {
                int spent = fact[0] == 's';
                snprintf(key, sizeof key, "01_HOUSE/%s", fact + (spent ? 6 : 5));
                printf("bot: %s %s here\n", key, spent ? "spent" : "picked up");
                mp_world_set(&net, spent ? MP_W_SPENT : MP_W_ITEM, key, 1);
            } else if (sscanf(fact, "door:%38[^=]=%d", name, &open) >= 1) {
                snprintf(key, sizeof key, "01_HOUSE/%s", name);
                printf("bot: %s %s here\n", key, open ? "opened" : "closed");
                mp_world_set(&net, MP_W_DOOR, key, open);
            } else {
                snprintf(key, sizeof key, "01_HOUSE/%s", strncmp(fact, "dead:", 5) ? fact : fact + 5);
                printf("bot: %s died here\n", key);
                mp_world_set(&net, MP_W_DEAD, key, 1);
            }
            fact = NULL;
        }
        if (net.slot >= 0) {
            /* walk along the path, and back at its ends */
            const MpVec a = path[leg], b = path[leg + dir];
            float dx = b.x - a.x, dy = b.y - a.y, dz = b.z - a.z, len = sqrtf(dx * dx + dy * dy + dz * dz);
            if (now < stand_until) {
                /* standing at a corner: looks around, a quarter turn a second, and up and down */
                yaw += 1.57f * MP_STATE_MS / 1000.0f;
                if (yaw > 3.14159265f)
                    yaw -= 6.28318531f;
                s.yaw = yaw;
                s.pitch = 0.4f * sinf((float)now / 700.0f);
                s.time = now;
                s.pos = here;
                mp_update(&net, &s, now);
                nap(MP_STATE_MS);
                continue;
            }
            along += SPEED * MP_STATE_MS / 1000.0f;
            yaw = atan2f(dx, dy);
            s.yaw = yaw;
            if (along >= len) {
                stand_until = now + 4000;
                along = 0;
                leg += dir;
                if (leg + dir < 0 || leg + dir >= POINTS)
                    dir = -dir;
                here = path[leg];
            } else {
                here.x = a.x + dx * along / len;
                here.y = a.y + dy * along / len;
                here.z = a.z + dz * along / len;
                s.vel.x = dx / len * SPEED;
                s.vel.y = dy / len * SPEED;
            }
            s.time = now;
            s.pos = here;
            if (now - last_print >= 5000) {
                last_print = now;
                printf("bot: player %d of %d, at %.0f %.0f %.0f, looking at %.0f degrees\n", net.slot, mp_players(&net),
                       here.x, here.y, here.z, yaw * 57.2958f);
                fflush(stdout);
            }
        }
        mp_update(&net, net.slot >= 0 ? &s : NULL, now);
        if (net.refused)
            return 2;
        nap(MP_STATE_MS);
    }
    mp_close(&net);
    return 0;
}
