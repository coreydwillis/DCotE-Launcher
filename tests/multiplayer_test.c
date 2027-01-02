/* Tests of src/multiplayer without the game: the protocol over real UDP sockets on this computer, and the game logic
 * against a stand-in for the game's character registry.
 *   Windows: cl /nologo /W3 /WX tests\multiplayer_test.c ws2_32.lib && multiplayer_test.exe
 *   macOS, Linux: cc -Wall -Werror tests/multiplayer_test.c -lm -o multiplayer_test && ./multiplayer_test */
#include "../src/multiplayer/mp_game.h"
#ifdef _WIN32
#include <windows.h>
static void pause_ms(int ms) { Sleep(ms); }
#else
#include <sys/select.h>
#include <time.h>
static void pause_ms(int ms) { struct timespec t = { 0, ms * 1000000L }; nanosleep(&t, NULL); }
#endif

static int fails;
#define CHECK(c, what) do { if (c) printf("PASS  %s\n", what); else { printf("FAIL  %s (line %d)\n", what, __LINE__); fails++; } } while (0)

static int quiet;
static void say(const char *t) { if (!quiet) printf("      %s\n", t); }

static MpConfig config(int role, int port, const char *name)
{
    MpConfig c;
    memset(&c, 0, sizeof c);
    c.role = role;
    c.port = port;
    c.build = 1;
    snprintf(c.address, sizeof c.address, "127.0.0.1");
    snprintf(c.name, sizeof c.name, "%s", name);
    snprintf(c.level, sizeof c.level, "01_HOUSE");
    return c;
}

static MpState at(float x, float y, uint32_t time)
{
    MpState s;
    memset(&s, 0, sizeof s);
    s.pos.x = x;
    s.pos.y = y;
    s.pos.z = -1300;
    s.time = time;
    return s;
}

/* runs every network for a while, each with its own state */
static void run(MpNet **nets, MpState *states, int count, uint32_t *now, int steps)
{
    int k, i;
    for (k = 0; k < steps; k++) {
        *now += MP_STATE_MS;
        for (i = 0; i < count; i++) {
            if (states)
                states[i].time = *now;
            mp_update(nets[i], states ? &states[i] : NULL, *now);
        }
        pause_ms(2);
    }
}

static void test_network(void)
{
    static MpNet host, a, b, c, d;
    MpNet *nets[5] = { &host, &a, &b, &c, &d };
    MpState states[5], r;
    uint32_t now = 1000;
    MpConfig hc = config(MP_HOST, 39841, "Host");
    int i;

    CHECK(mp_open(&host, &hc, say), "the host opens its port");
    hc = config(MP_JOIN, 39841, "Ann");
    CHECK(mp_open(&a, &hc, say), "a player opens a socket");
    hc = config(MP_JOIN, 39841, "Bob");
    mp_open(&b, &hc, say);
    for (i = 0; i < 5; i++)
        states[i] = at((float)(i * 100), 0, now);
    run(nets, states, 3, &now, 10);
    CHECK(host.slot == 0 && a.slot == 1 && b.slot == 2, "the host gives each player a slot");
    CHECK(mp_players(&host) == 3 && mp_players(&a) == 3 && mp_players(&b) == 3, "everyone knows there are 3 players");
    CHECK(!strcmp(a.peers[2].name, "Bob") && !strcmp(b.peers[1].name, "Ann"), "the list of players has the names");

    /* states: each player sees the others where they are */
    states[0] = at(500, 50, now);
    states[1] = at(-200, 75, now);
    states[2] = at(10, 20, now);
    run(nets, states, 3, &now, 6);
    CHECK(mp_remote(&a, 0, now + 1000, &r) && fabsf(r.pos.x - 500) < 1 && fabsf(r.pos.y - 50) < 1, "a player sees the host's position");
    CHECK(mp_remote(&a, 2, now + 1000, &r) && fabsf(r.pos.x - 10) < 1, "the host passes on another player's position");
    CHECK(mp_remote(&host, 1, now + 1000, &r) && fabsf(r.pos.x + 200) < 1, "the host sees a player's position");
    CHECK(!mp_remote(&a, 1, now, &r), "no position is given for this player itself");

    /* a full game: MP_MAX_PLAYERS players, one more is refused */
    {
        static MpNet extra[MP_MAX_PLAYERS];
        MpNet *all[MP_MAX_PLAYERS + 1];
        MpState all_s[MP_MAX_PLAYERS + 1];
        all[0] = &host; all[1] = &a; all[2] = &b;
        for (i = 0; i < MP_MAX_PLAYERS + 1; i++)
            all_s[i] = at((float)(i * 100), 0, now);
        for (i = 3; i <= MP_MAX_PLAYERS; i++) {
            char nm[16];
            snprintf(nm, sizeof nm, "P%d", i);
            hc = config(MP_JOIN, 39841, nm);
            mp_open(&extra[i - 3], &hc, say);
            all[i] = &extra[i - 3];
        }
        run(all, all_s, MP_MAX_PLAYERS + 1, &now, 15);
        CHECK(extra[MP_MAX_PLAYERS - 4].slot == MP_MAX_PLAYERS - 1 && mp_players(&host) == MP_MAX_PLAYERS,
              "up to MP_MAX_PLAYERS players join");
        CHECK(extra[MP_MAX_PLAYERS - 3].slot < 0 && extra[MP_MAX_PLAYERS - 3].refused == REFUSE_FULL,
              "one player past MP_MAX_PLAYERS is told the game is full");
        for (i = 3; i <= MP_MAX_PLAYERS; i++)
            mp_close(&extra[i - 3]);
    }

    /* leaving, and going silent */
    run(nets, states, 3, &now, 25);
    CHECK(!host.peers[3].used && !a.peers[3].used, "a player who quits is gone for everyone");
    run(nets, states, 2, &now, (int)(MP_TIMEOUT_MS / MP_STATE_MS) + 25);
    CHECK(!host.peers[2].used && !a.peers[2].used, "a player who goes silent is gone after the time-out");
    CHECK(a.slot == 1, "the others stay");
    /* the host let a player go after a long pause (the game in the background): that player joins again */
    mp_forget(&host, 1, "test");
    host.last_roster = now - MP_ROSTER_MS;
    run(nets, states, 2, &now, 10);
    CHECK(a.slot >= 1 && host.peers[a.slot].used, "a player the host let go joins again");
    mp_close(&host);
    run(nets + 1, states + 1, 1, &now, 5);
    CHECK(a.slot < 0 && !a.peers[0].used, "when the host quits, the players know");
    mp_close(&a);
    mp_close(&b);
    (void)c;
    (void)d;

    hc = config(MP_HOST, 39842, "Host");
    mp_open(&host, &hc, say);
    hc = config(MP_JOIN, 39842, "Old");
    hc.build = 2;
    mp_open(&a, &hc, say);
    run(nets, NULL, 2, &now, 5);
    CHECK(a.refused == REFUSE_BUILD && a.slot < 0, "a different version of the game is refused");
    mp_close(&host);
    mp_close(&a);
}

/* a datagram if one is there, else -1 */
static int try_recv(mp_socket s, uint8_t *d, int n)
{
    fd_set set;
    struct timeval none = { 0, 0 };
    FD_ZERO(&set);
    FD_SET(s, &set);
    if (select((int)s + 1, &set, NULL, NULL, &none) <= 0)
        return -1;
    return (int)recv(s, (char *)d, n, 0);
}

/* PsyNet (#244): a stand-in for psynet-server's directory and relay (REGISTER3 and PSY2), on this computer */
typedef struct {
    mp_socket fd;
    struct { int used, listed; char code[MP_ROOM + 1], game[17]; struct sockaddr_in host;
             struct { int used; uint8_t id[MP_LINK_ID]; struct sockaddr_in from; } routes[16]; } rooms[8];
    int relayed, tamper;   /* tamper: flip a byte of the next sealed datagram to the host */
    uint8_t last_to_host[1400];
    int last_to_host_len;
} TestRelay;

static int relay_open(TestRelay *r, int port)
{
    struct sockaddr_in at;
#ifdef _WIN32
    u_long nonblocking = 1;
    WSADATA wsa;
    WSAStartup(MAKEWORD(2, 2), &wsa);   /* its own, before any game opens; WSACleanup when the test ends */
#endif
    memset(r, 0, sizeof *r);
    r->fd = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP);
    memset(&at, 0, sizeof at);
    at.sin_family = AF_INET;
    at.sin_addr.s_addr = htonl(0x7F000001u);   /* 127.0.0.1; macOS leaves INADDR_LOOPBACK out under _POSIX_C_SOURCE */
    at.sin_port = htons((uint16_t)port);
    if (r->fd == MP_NO_SOCKET || bind(r->fd, (struct sockaddr *)&at, sizeof at) != 0)
        return 0;
#ifdef _WIN32
    ioctlsocket(r->fd, FIONBIO, &nonblocking);
#else
    fcntl(r->fd, F_SETFL, fcntl(r->fd, F_GETFL, 0) | O_NONBLOCK);
#endif
    return 1;
}

static void relay_text(TestRelay *r, const struct sockaddr_in *to, const char *text)
{
    sendto(r->fd, text, (int)strlen(text), 0, (const struct sockaddr *)to, sizeof *to);
}

static void relay_pump(TestRelay *r)
{
    uint8_t d[1500];
    int k;
    for (k = 0; k < 256; k++) {
        struct sockaddr_in from;
#ifdef _WIN32
        int size = sizeof from;
#else
        socklen_t size = sizeof from;
#endif
        int got = (int)recvfrom(r->fd, (char *)d, sizeof d - 1, 0, (struct sockaddr *)&from, &size), i, j;
        if (got < 0)
            break;
        d[got] = 0;
        if (got >= 6 && !memcmp(d, "PSY2", 4) && got >= 6 + d[5] + MP_LINK_ID) {
            char code[MP_ROOM + 1];
            const uint8_t *id = d + 6 + d[5];
            snprintf(code, sizeof code, "%.*s", d[5], (const char *)d + 6);
            for (i = 0; i < 8 && !(r->rooms[i].used && !strcmp(r->rooms[i].code, code)); i++)
                ;
            if (i == 8) {
                if (d[4] == 'Q') {
                    char t[80];
                    snprintf(t, sizeof t, "PSYRELAY1|NOTFOUND|%s", code);
                    relay_text(r, &from, t);
                }
                continue;
            }
            if (mp_same_addr(&from, &r->rooms[i].host)) {
                for (j = 0; j < 16 && !(r->rooms[i].routes[j].used && !memcmp(r->rooms[i].routes[j].id, id, MP_LINK_ID)); j++)
                    ;
                if (j < 16 && (d[4] == 'K' || d[4] == 'D'))
                    sendto(r->fd, (const char *)d, got, 0, (struct sockaddr *)&r->rooms[i].routes[j].from, sizeof from);
            } else {
                for (j = 0; j < 16 && !(r->rooms[i].routes[j].used && !memcmp(r->rooms[i].routes[j].id, id, MP_LINK_ID)); j++)
                    ;
                if (j == 16 && d[4] == 'Q')
                    for (j = 0; j < 16 && r->rooms[i].routes[j].used; j++)
                        ;
                if (j == 16)
                    continue;
                if (!r->rooms[i].routes[j].used) {
                    r->rooms[i].routes[j].used = 1;
                    memcpy(r->rooms[i].routes[j].id, id, MP_LINK_ID);
                    r->rooms[i].routes[j].from = from;
                }
                if (!mp_same_addr(&from, &r->rooms[i].routes[j].from))
                    continue;
                if (d[4] == 'D') {
                    memcpy(r->last_to_host, d, (size_t)got);
                    r->last_to_host_len = got;
                    if (r->tamper) {
                        d[got - 1] ^= 1;
                        r->tamper = 0;
                    }
                }
                sendto(r->fd, (const char *)d, got, 0, (struct sockaddr *)&r->rooms[i].host, sizeof from);
            }
            r->relayed++;
        } else if (!strncmp((const char *)d, "PSYRELAY1|REGISTER3|", 20)) {
            char *f[16], *s = (char *)d;
            int n = 0;
            while (n < 16 && (f[n] = s) != NULL) {
                n++;
                s = strchr(s, '|');
                if (!s)
                    break;
                *s++ = 0;
            }
            if (n != 13) {
                relay_text(r, &from, "PSYRELAY1|INVALID_ROOM|?");
                continue;
            }
            for (i = 0; i < 8 && !(r->rooms[i].used && !strcmp(r->rooms[i].code, f[2])); i++)
                ;
            if (i < 8 && !mp_same_addr(&from, &r->rooms[i].host)) {
                char t[80];
                snprintf(t, sizeof t, "PSYRELAY1|TAKEN|%s", f[2]);
                relay_text(r, &from, t);
                continue;
            }
            if (i == 8)
                for (i = 0; i < 8 && r->rooms[i].used; i++)
                    ;
            if (i == 8)
                continue;
            if (!r->rooms[i].used) {
                memset(&r->rooms[i], 0, sizeof r->rooms[i]);
                r->rooms[i].used = 1;
                snprintf(r->rooms[i].code, sizeof r->rooms[i].code, "%s", f[2]);
                r->rooms[i].host = from;
            }
            r->rooms[i].listed = !strcmp(f[8], "1");
            snprintf(r->rooms[i].game, sizeof r->rooms[i].game, "%s", f[11]);
            {
                char t[80];
                snprintf(t, sizeof t, "PSYRELAY1|REGISTERED|%s|127.0.0.1|%u", f[2], ntohs(from.sin_port));
                relay_text(r, &from, t);
            }
        }
    }
}

static void run_relay(TestRelay *r, MpNet **nets, MpState *states, int count, uint32_t *now, int steps)
{
    int k;
    for (k = 0; k < steps; k++) {
        relay_pump(r);
        run(nets, states, count, now, 1);
        relay_pump(r);
    }
}

static MpConfig psynet_config(int role, int port, const char *name, const char *room)
{
    MpConfig c = config(role, port, name);
    c.address[0] = 0;
    snprintf(c.relay, sizeof c.relay, "127.0.0.1:39870");
    snprintf(c.room, sizeof c.room, "%s", room);
    c.listed = 1;
    return c;
}

static void test_psynet(void)
{
    static TestRelay relay;
    static MpNet host, a, b, other;
    MpNet *nets[4] = { &host, &a, &b, &other };
    MpState states[4], r;
    MpConfig c;
    uint32_t now = 500000;
    int i, before;

    /* sealing on its own: a key exchange between two routes, then genuine, repeated and changed datagrams */
    {
        static MpLink h, j;
        uint8_t sealed[200], plain[200];
        size_t len;
        CHECK(hydro_init() == 0, "libhydrogen starts");
        hydro_kx_keygen(&h.host_key);
        CHECK(hydro_kx_n_1(&j.keys, j.answer, NULL, h.host_key.pk) == 0 &&
              hydro_kx_n_2(&h.keys, j.answer, NULL, &h.host_key) == 0, "the joining player and the host agree on keys");
        h.ready = j.ready = 1;
        len = mp_seal(&j, 'G', (const uint8_t *)"hello", 5, sealed, sizeof sealed);
        CHECK(len == 6 + MP_SEAL_EXTRA && mp_unseal(&h, sealed, len, plain, sizeof plain) == 6 && plain[0] == 'G' &&
              !memcmp(plain + 1, "hello", 5), "a sealed datagram opens on the other side");
        CHECK(mp_unseal(&h, sealed, len, plain, sizeof plain) == 0, "the same datagram again is dropped");
        len = mp_seal(&j, 'G', (const uint8_t *)"again", 5, sealed, sizeof sealed);
        sealed[len - 1] ^= 1;
        CHECK(mp_unseal(&h, sealed, len, plain, sizeof plain) == 0, "a changed datagram is dropped");
        len = mp_seal(&h, 'G', (const uint8_t *)"back", 4, sealed, sizeof sealed);
        CHECK(mp_unseal(&j, sealed, len, plain, sizeof plain) == 5, "and the host's way back opens too");
    }

    CHECK(relay_open(&relay, 39870), "the stand-in PsyNet server opens");
    c = psynet_config(MP_HOST, 39871, "Host", "HOUSE-571");
    snprintf(c.server_name, sizeof c.server_name, "Corey's | house");
    CHECK(mp_open(&host, &c, say) && host.psynet, "the host opens with a room code");
    c = psynet_config(MP_JOIN, 39871, "Ann", "HOUSE-571");
    CHECK(mp_open(&a, &c, say) && a.psynet && mp_link_of(&a.host) == 0, "a player opens with the room code and no address");
    for (i = 0; i < 4; i++)
        states[i] = at((float)(i * 100 + 50), 0, now);
    run_relay(&relay, nets, states, 2, &now, 20);
    CHECK(host.registered && relay.rooms[0].used && !strcmp(relay.rooms[0].game, MP_GAME) && relay.rooms[0].listed,
          "the host's room is on the directory, as DCotE's and in the public list");
    CHECK(a.slot == 1 && mp_players(&host) == 2, "the player joins through the relay");
    states[0] = at(700, 70, now);
    states[1] = at(-300, 30, now);
    run_relay(&relay, nets, states, 2, &now, 8);
    CHECK(mp_remote(&a, 0, now + 1000, &r) && fabsf(r.pos.x - 700) < 1, "the player sees the host move through the relay");
    CHECK(mp_remote(&host, 1, now + 1000, &r) && fabsf(r.pos.x + 300) < 1, "and the host sees the player");
    CHECK(relay.relayed > 20, "the relay carried the game");

    /* the world table goes through too */
    mp_world_set(&host, MP_W_DEAD, "01_HOUSE/Cultist1", 1);
    run_relay(&relay, nets, states, 2, &now, 8);
    CHECK(mp_world_value(&a, MP_W_DEAD, "01_HOUSE/Cultist1", &before) && before == 1, "world facts reach the player");

    /* a changed datagram, and an old one sent again, change nothing */
    relay.tamper = 1;
    states[1] = at(-900, 30, now);
    run_relay(&relay, nets, states, 2, &now, 1);
    sendto(relay.fd, (const char *)relay.last_to_host, relay.last_to_host_len, 0, (struct sockaddr *)&relay.rooms[0].host,
           sizeof relay.rooms[0].host);
    run_relay(&relay, nets, states, 2, &now, 4);
    CHECK(host.peers[1].used && a.slot == 1, "a changed or repeated datagram doesn't break the game");

    /* a room the directory doesn't have */
    c = psynet_config(MP_JOIN, 39871, "Bob", "NOPE-1");
    mp_open(&b, &c, say);
    run_relay(&relay, nets, states, 3, &now, 6);
    CHECK(b.room_missing && b.slot < 0, "a player asking for a room that isn't there is told so, and waits");
    mp_close(&b);

    /* another host asks for the same code: it gets one with a number after it */
    c = psynet_config(MP_HOST, 39872, "Other", "HOUSE-571");
    mp_open(&other, &c, say);
    nets[2] = &other;
    run_relay(&relay, nets, states, 3, &now, 8);
    CHECK(other.registered && strncmp(other.cfg.room, "HOUSE-571-", 10) == 0 && strlen(other.cfg.room) == 13,
          "a code another game has is taken with a number after it");
    CHECK(a.slot == 1, "and the first room's player stays");
    mp_close(&other);

    /* the player leaves through the relay */
    mp_close(&a);
    run_relay(&relay, nets, states, 1, &now, 4);
    CHECK(!host.peers[1].used, "a player who quits through the relay is gone");

    /* routes that are only asked for can't fill a public room: they give way to new ones and go after 5 seconds */
    {
        uint8_t q[6 + 9 + MP_LINK_ID];
        int used = 0, opened_kept;
        memcpy(q, "PSY2Q", 5);
        q[5] = 9;
        memcpy(q + 6, host.cfg.room, 9);
        for (i = 0; i < MP_LINKS + 4; i++) {
            memset(q + 15, 0, MP_LINK_ID);
            q[15] = (uint8_t)(i + 1);
            mp_psynet_input(&host, q, sizeof q, now + (uint32_t)i);
        }
        for (i = 0; i < MP_LINKS; i++)
            used += host.links[i].used;
        CHECK(used == MP_LINKS,
              "routes that are only asked for take the free places");
        for (i = 0, used = 0; i < MP_LINKS; i++)
            used += host.links[i].used && host.links[i].id[0] == MP_LINKS + 4;
        CHECK(used == 1, "and when they are full, a new one takes the oldest unfinished place");
        host.peers[1].used = 1;   /* a player joined through route 3 */
        host.peers[1].addr = mp_link_addr(3);
        host.links[3].heard = now + 100;
        mp_psynet_update(&host, now + MP_PENDING_MS + 200);
        for (i = 0, used = 0; i < MP_LINKS; i++)
            used += host.links[i].used && !host.links[i].opened;
        opened_kept = host.links[3].used;
        CHECK(used == 0 && opened_kept, "unfinished routes are gone after 5 seconds, and a player's route stays");
    }
    mp_close(&host);
    mp_close_socket(relay.fd);
#ifdef _WIN32
    WSACleanup();
#endif
}

static void test_bad_datagrams(void)
{
    static MpNet host;
    MpConfig hc = config(MP_HOST, 39843, "Host");
    struct sockaddr_in to;
    mp_socket s;
    uint8_t d[600];
    uint32_t now = 5000;
    int k, i;
    mp_open(&host, &hc, say);
    s = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP);
    memset(&to, 0, sizeof to);
    to.sin_family = AF_INET;
    to.sin_port = htons(39843);
    to.sin_addr.s_addr = htonl(0x7F000001);
    srand(7);
    /* random bytes, and real headers with random bodies of every length */
    for (k = 0; k < 3000; k++) {
        size_t n = (size_t)(rand() % 120);
        for (i = 0; i < (int)n; i++)
            d[i] = (uint8_t)rand();
        if (k % 2 && n >= MP_HEADER) {
            memcpy(d, "DCMP", 4);
            d[4] = MP_VERSION;
            d[5] = (uint8_t)(1 + rand() % 8);
            memset(d + 8, 0, 4);
        }
        sendto(s, (const char *)d, (int)n, 0, (struct sockaddr *)&to, sizeof to);
        if (k % 50 == 0)
            mp_update(&host, NULL, now += 10);
    }
    pause_ms(20);
    mp_update(&host, NULL, now += 10);
    CHECK(mp_players(&host) <= MP_MAX_PLAYERS, "random datagrams don't break the host");
    /* a STATE with a number that isn't finite: dropped */
    {
        MpBuf b = { d, sizeof d, 0, 0 };
        uint32_t inf = 0x7F800000u;
        MpPeer *p = &host.peers[1];
        memset(p, 0, sizeof *p);
        p->used = 1;
        p->addr = to;
        mp_header(&host, &b, MSG_STATE, 1);
        mp_put32(&b, 1);
        mp_put32(&b, inf);
        for (i = 0; i < 5; i++)
            mp_putf(&b, 1);
        mp_put8(&b, 0);
        mp_putf(&b, 0);
        mp_putf(&b, 0);
        CHECK(b.at == MP_HEADER + mp_body(MSG_STATE), "a STATE has the length the reader expects");
        b.n = b.at;
        b.at = MP_HEADER;
        mp_host_read(&host, &b, MSG_STATE, 9, &to, now);
        CHECK(p->states == 0, "a position that isn't a finite number is dropped");
    }
    /* a player of another protocol version is told so */
    {
        uint8_t j[MP_HEADER + 64] = { 'D', 'C', 'M', 'P', MP_VERSION + 1, MSG_JOIN };
        int got, tries, refused = 0;
        while (try_recv(s, d, sizeof d) >= 0)
            ;   /* answers to the random datagrams above */
        sendto(s, (const char *)j, (int)sizeof j, 0, (struct sockaddr *)&to, sizeof to);
        for (tries = 0; tries < 50 && !refused; tries++) {
            pause_ms(5);
            mp_update(&host, NULL, now += 10);
            while (!refused && (got = try_recv(s, d, sizeof d)) >= 0)
                refused = got == MP_HEADER + 1 && d[5] == MSG_REFUSE && d[MP_HEADER] == REFUSE_BUILD;
        }
        CHECK(refused, "a player of another protocol version is refused");
    }
    /* the launcher's check: a PING is answered with a PONG and joins nobody; of another version, with a refusal */
    {
        uint8_t p[MP_HEADER] = { 'D', 'C', 'M', 'P', MP_VERSION, MSG_PING, 0xFF };
        int got, tries, pong = 0, players = mp_players(&host), version = 0;
        while (try_recv(s, d, sizeof d) >= 0)
            ;
        sendto(s, (const char *)p, (int)sizeof p, 0, (struct sockaddr *)&to, sizeof to);
        for (tries = 0; tries < 50 && !pong; tries++) {
            pause_ms(5);
            mp_update(&host, NULL, now += 10);
            while (!pong && (got = try_recv(s, d, sizeof d)) >= 0)
                pong = got == MP_HEADER + 1 + MP_LEVEL + 4 && d[4] == MP_VERSION && d[5] == MSG_PONG && d[MP_HEADER] == players &&
                       !memcmp(d + MP_HEADER + 1, "01_HOUSE", 9) && d[MP_HEADER + 1 + MP_LEVEL] == host.cfg.difficulty &&
                       d[MP_HEADER + 1 + MP_LEVEL + 3] == MP_MAX_PLAYERS;
        }
        CHECK(pong, "the host answers the launcher's check with its players, level and difficulty");
        CHECK(mp_players(&host) == players, "and the check doesn't join");
        p[4] = MP_VERSION + 1;
        sendto(s, (const char *)p, (int)sizeof p, 0, (struct sockaddr *)&to, sizeof to);
        for (tries = 0; tries < 50 && !version; tries++) {
            pause_ms(5);
            mp_update(&host, NULL, now += 10);
            while (!version && (got = try_recv(s, d, sizeof d)) >= 0)
                version = got == MP_HEADER + 1 && d[5] == MSG_REFUSE && d[MP_HEADER] == REFUSE_BUILD;
        }
        CHECK(version, "a check of another version is told the version differs");
    }
    mp_close_socket(s);
    mp_close(&host);
}

static void test_smoothing(void)
{
    static MpNet n;
    MpState s, r;
    memset(&n, 0, sizeof n);
    n.slot = 1;
    n.peers[0].used = 1;
    s = at(0, 0, 1000);
    mp_store_state(&n.peers[0], &s, 1, 5000);
    s = at(100, 0, 1050);
    s.vel.x = 2000;
    mp_store_state(&n.peers[0], &s, 2, 5050);
    mp_remote(&n, 0, 5050 + MP_DELAY_MS - 25, &r);
    CHECK(fabsf(r.pos.x - 50) < 1, "another player is shown between its two newest positions");
    mp_remote(&n, 0, 5050 + MP_DELAY_MS + 100, &r);
    CHECK(fabsf(r.pos.x - 300) < 1, "after the newest position it goes on in the same direction");
    mp_remote(&n, 0, 5050 + 5000, &r);
    CHECK(fabsf(r.pos.x - 500) < 1, "but no more than a fifth of a second");
    s = at(999, 0, 1020);
    mp_store_state(&n.peers[0], &s, 1, 5060);
    mp_remote(&n, 0, 5060 + 5000, &r);
    CHECK(fabsf(r.pos.x - 500) < 1, "a datagram that came late is dropped");

    /* over Wi-Fi states come in bursts, and the other computer's clock is another: shown at an even pace all the same */
    {
        static MpNet w;
        uint32_t sent, here = 70000, k2;
        float last = -1, worst = 0;
        int seq = 1, ok = 1;
        memset(&w, 0, sizeof w);
        w.slot = 1;
        w.peers[0].used = 1;
        for (sent = 123000; sent < 126000; sent += 50) {
            /* states come in twos, every 100 ms, the newer after 20 ms on the way. The speed sent is wrong on purpose:
             * nothing should have to be guessed past the newest state */
            if ((sent / 50) % 2 == 1) {
                uint32_t b;
                for (b = sent - 50; b <= sent; b += 50) {
                    s = at((float)(b - 123000) * 0.1f, 0, b);
                    s.vel.x = 50;
                    mp_store_state(&w.peers[0], &s, (uint32_t)seq++, here + (sent - 123000) + 20);
                }
            }
            for (k2 = 0; k2 < 50; k2 += 10) {
                uint32_t now2 = here + (sent - 123000) + k2;
                if (sent < 123500)
                    continue;
                mp_remote(&w, 0, now2, &r);
                if (last >= 0) {
                    float step = r.pos.x - last;
                    if (step < 0)
                        ok = 0;
                    if (fabsf(step - 1.0f) > worst)
                        worst = fabsf(step - 1.0f);
                }
                last = r.pos.x;
            }
        }
        CHECK(ok && worst < 0.6f, "states that come in bursts are shown at an even pace");
    }
    /* a player who stands isn't moved on past the newest state */
    {
        static MpNet w;
        memset(&w, 0, sizeof w);
        w.slot = 1;
        w.peers[0].used = 1;
        s = at(40, 40, 2000);
        s.vel.x = 3;   /* the little that a standing player's position changes */
        mp_store_state(&w.peers[0], &s, 1, 9000);
        mp_remote(&w, 0, 9000 + 2000, &r);
        CHECK(fabsf(r.pos.x - 40) < 0.01f, "a player who stands stays where its newest state is");
    }
}

/* ---- the game logic, with a stand-in for the game -------------------------------------------- */

#define MEM_BASE 0x008A0000u
#define MEM_SIZE 0x00020000u
#define BODY_BASE 0x00900000u
#define ACTOR_PTR 0x00910000u     /* character+0x168 points here; this holds the actor's address */
#define ACTOR_BASE 0x00920000u
static uint8_t mem[MEM_SIZE + 0x1000];
static uint8_t bodies[MPG_CHAR_COUNT][0x20];
static uint32_t actor_ptrs[MPG_CHAR_COUNT];
static uint8_t actors[MPG_CHAR_COUNT][0x60];
static int last_type;
/* death states, for the shared world: character+0x1A0 points to one, and its byte 0 is set once it is dead */
#define DEATH_BASE 0x00940000u
static uint8_t deaths[MPG_CHAR_COUNT][0x20];
/* the level's named objects (doors): the manager at MPG_DOBS, and its maps, nodes and objects here */
#define EXTRA_BASE 0x00950000u
static uint8_t dobs_mgr[16], extra[0x2000];
static MpVec view_dir = { 1, 0, 0 };
static int models, adds, activations, moves, teleports, started;
static float last_point[3];
static uint32_t menu_shown, input_paused, app_active = 1;
static int wakes;
/* the navigation meshes (#226): MPG_NAV_MESHES holds nav_list_at (0: none, nothing checked), which points to
 * nav_list (data at +0, count at +0xC); the data at NAV_DATA is nav_meshes */
#define NAV_LIST 0x00960000u
#define NAV_DATA 0x00960100u
static uint32_t nav_list_at, nav_list[4], nav_meshes[4];

static uint8_t *addr(uint32_t a)
{
    if (a == MPG_NAV_MESHES)
        return (uint8_t *)&nav_list_at;
    if (a >= NAV_LIST && a < NAV_LIST + sizeof nav_list)
        return (uint8_t *)nav_list + (a - NAV_LIST);
    if (a >= NAV_DATA && a < NAV_DATA + sizeof nav_meshes)
        return (uint8_t *)nav_meshes + (a - NAV_DATA);
    if (a == MPG_MENU_SHOWN)
        return (uint8_t *)&menu_shown;
    if (a == MPG_APP_ACTIVE)
        return (uint8_t *)&app_active;
    if (a == MPG_INPUT_PAUSED)
        return (uint8_t *)&input_paused;
    if (a >= BODY_BASE && a < BODY_BASE + MPG_CHAR_COUNT * 0x20)
        return &bodies[0][0] + (a - BODY_BASE);
    if (a >= ACTOR_PTR && a < ACTOR_PTR + MPG_CHAR_COUNT * 4)
        return (uint8_t *)actor_ptrs + (a - ACTOR_PTR);
    if (a >= ACTOR_BASE && a < ACTOR_BASE + MPG_CHAR_COUNT * 0x60)
        return &actors[0][0] + (a - ACTOR_BASE);
    if (a >= DEATH_BASE && a < DEATH_BASE + MPG_CHAR_COUNT * 0x20)
        return &deaths[0][0] + (a - DEATH_BASE);
    if (a >= MPG_DOBS && a < MPG_DOBS + sizeof dobs_mgr)
        return dobs_mgr + (a - MPG_DOBS);
    if (a >= EXTRA_BASE && a < EXTRA_BASE + sizeof extra)
        return extra + (a - EXTRA_BASE);
    if (a >= MEM_BASE && a < MEM_BASE + MEM_SIZE + 0x1000)
        return mem + (a - MEM_BASE);
    return mem + MEM_SIZE + 0xFF0;   /* anything else: a spare place */
}
static uint32_t g_rd32(uint32_t a) { uint32_t v; memcpy(&v, addr(a), 4); return v; }
static float g_rdf(uint32_t a) { float v; memcpy(&v, addr(a), 4); return v; }
static void g_wr32(uint32_t a, uint32_t v) { memcpy(addr(a), &v, 4); }
static void g_wrf(uint32_t a, float v) { memcpy(addr(a), &v, 4); }
static char last_model[32], last_added[32];
static void g_model(const char *name, int type, int variant)
{
    (void)variant;
    snprintf(last_model, sizeof last_model, "%s", name);
    models++;
    last_type = type;
    g_wr32(MPG_MODEL_COUNT, g_rd32(MPG_MODEL_COUNT) + 1);
}
static void g_set_pos(int index, float x, float y)
{
    uint32_t body = BODY_BASE + (uint32_t)index * 0x20;
    g_wrf(body + 0xC, x);
    g_wrf(body + 0x10, y);
    g_wrf(body + 0x14, -1300);
}
static void g_make(int index, int32_t id)
{
    uint32_t c = mpg_char(index);
    g_wr32(c, 1);
    g_wr32(c + MPG_CHAR_ID, (uint32_t)id);
    g_wr32(c + MPG_CHAR_BODY, BODY_BASE + (uint32_t)index * 0x20);
    g_wr32(c + MPG_CHAR_MOVER, 0x00700000u + (uint32_t)index);
    g_wr32(c + MPG_CHAR_ACTOR, ACTOR_PTR + (uint32_t)index * 4);
    g_wr32(ACTOR_PTR + (uint32_t)index * 4, ACTOR_BASE + (uint32_t)index * 0x60);
    g_wr32(ACTOR_BASE + (uint32_t)index * 0x60, 1);   /* on_navmesh */
    g_wrf(ACTOR_BASE + (uint32_t)index * 0x60 + MPG_ACTOR_YAW, 0.0f);
}
static float actor_yaw(int index) { return g_rdf(ACTOR_BASE + (uint32_t)index * 0x60 + MPG_ACTOR_TURN_TO); }
static int g_view(MpVec *d) { *d = view_dir; return 1; }
static int32_t g_add(const char *name, const char *script, const char *model)
{
    (void)model;
    snprintf(last_added, sizeof last_added, "%s", name);
    adds++;
    CHECK(script && strstr(script, "Stage1Hybrids"), "a character gets the level's stats-only startup script");
    g_make(10 + adds, 500 + adds);
    return 500 + adds;
}
static void g_activate(int32_t id) { (void)id; activations++; }
static void g_deactivate(int32_t id) { int i; for (i = 0; i < MPG_CHAR_COUNT; i++) if ((int32_t)g_rd32(mpg_char(i) + MPG_CHAR_ID) == id) g_wr32(mpg_char(i), 0); }
static void g_move(uint32_t mover, uint32_t point, int run) { (void)mover; (void)run; moves++; memcpy(last_point, addr(point), 12); }
static int undo_teleports;   /* the game puts a teleported character back where it was (#199) */
static void g_teleport(uint32_t mover, uint32_t point)
{
    teleports++;
    memcpy(last_point, addr(point), 12);
    if (undo_teleports)
        return;
    g_set_pos((int)(mover - 0x00700000u), last_point[0], last_point[1]);
}
static void g_wake(void) { wakes++; app_active = 1; }
static void g_start(const char *level)
{
    started += !strcmp(level, "01_HOUSE") ? 1 : 100;
    mpg_level_file("..\\Scripts\\01_house.bat");   /* the game opens the level's file */
}
static int difficulty_set;
static void g_difficulty(int level) { difficulty_set = level; }
static char notice_text[256];
static int notices;
static void g_notice(const char *text) { snprintf(notice_text, sizeof notice_text, "%s", text ? text : ""); notices++; }
static int failed;
static char fail_text[512];
static void g_fail(const char *text) { failed++; snprintf(fail_text, sizeof fail_text, "%s", text); }

static int kills;
static void g_name(int index, const char *name)
{
    uint32_t c = mpg_char(index);
    memcpy(addr(c + MPG_CHAR_NAME), name, strlen(name) + 1);
    g_wr32(c + MPG_CHAR_DEATH, DEATH_BASE + (uint32_t)index * 0x20);
}
static int g_dead(int index) { return deaths[index][0] != 0; }
static void g_kill(uint32_t c)
{
    uint32_t death = g_rd32(c + MPG_CHAR_DEATH);
    kills++;
    if (death >= DEATH_BASE && death < DEATH_BASE + MPG_CHAR_COUNT * 0x20)
        deaths[(death - DEATH_BASE) / 0x20][0] = 1;
}

static void test_game(void)
{
    static MpNet other;
    MpGameOps ops = { .rd32 = g_rd32, .rdf = g_rdf, .wrf = g_wrf, .point = MEM_BASE + MEM_SIZE, .create_model = g_model,
                      .add_character = g_add, .activate = g_activate, .deactivate = g_deactivate, .move_to = g_move,
                      .teleport = g_teleport, .start_level = g_start, .log = say, .wake = g_wake, .fail = g_fail, .view = g_view,
                      .notice = g_notice, .set_difficulty = g_difficulty };
    MpConfig hc = config(MP_HOST, 39844, "Host"), jc = config(MP_JOIN, 39844, "Guest");
    MpState s;
    uint32_t now = 10000;
    int k;

    memset(mem, 0, sizeof mem);
    hc.difficulty = 3;
    CHECK(mpg_begin(&ops, &hc), "a session starts");
    CHECK(mpg_pool_size(96, 0) == 96 + MPG_POOL_SPARE + MPG_POOL_PER_PLAYER * (MP_MAX_PLAYERS - 1) &&
          mpg_pool_size(10, 1) == 10 && mpg_pool_size(0, 0) == 0,
          "a level's animation pools get more places in a session, its lasting ones and unused ones don't");
    mpg_frame(now);
    now += 2000;
    mpg_frame(now);
    CHECK(!started, "no level starts before a menu is on the screen");
    menu_shown = 0x12345678u;
    mpg_frame(now);
    now += MPG_MENU_WAIT_MS / 2;
    mpg_frame(now);
    CHECK(!started, "nor while the main menu has been there for less than a second");
    now += MPG_MENU_WAIT_MS;
    mpg_frame(now);
    now += 100;
    mpg_frame(now);
    CHECK(!started, "the host waits at the main menu while nobody has joined");
    CHECK(strstr(notice_text, "Waiting for another player to join") && notices == 1,
          "and says so on the screen, once (#190)");
    CHECK(wakes == 0, "a game with the focus isn't woken");
    app_active = 0;
    mpg_frame(now);
    CHECK(wakes == 1 && app_active, "a game without the focus is told it has it");
    app_active = 0;
    now += 100;
    mpg_frame(now);
    CHECK(wakes == 1, "but at most once a second");
    now += 1000;
    mpg_frame(now);
    CHECK(wakes == 2, "and again after that");
    mp_open(&other, &jc, say);
    g_wr32(MPG_PLAYER_SLOT, 0);
    g_make(0, 1);
    g_set_pos(0, 0, 0);
    s = at(300, 0, now);
    for (k = 0; k < 40; k++) {
        now += 50;
        s.time = now;
        mp_update(&other, &s, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(started == 1, "and starts the session's level, once, when another player has joined");
    CHECK(difficulty_set == 3, "with the difficulty the host chose (#202)");
    CHECK(other.host_difficulty == 3, "which the host's welcome gives the joining player");
    CHECK(!notice_text[0] && notices == 2, "the text goes away when the level starts");
    menu_shown = 0;
    CHECK(adds == 1 && activations == 1 && models == 1, "the other player gets one character");
    CHECK(teleports >= 1 && fabsf(last_point[0] - 300) < 1, "it starts where that player is");
    CHECK(last_type == MPG_POLICE_TYPE, "a joining player is shown as a policeman");
    {
        MpState h;
        CHECK(mp_remote(&other, 0, now, &h) && fabsf(h.yaw - 1.5708f) < 0.01f && fabsf(h.pitch) < 0.01f,
              "the other player gets where the host looks, from its camera");
    }
    /* the other player stands and looks around: its character is told to turn there */
    s.yaw = 1.5f;
    s.pitch = -0.3f;
    for (k = 0; k < 20; k++) {
        now += 50;
        s.time = now;
        mp_update(&other, &s, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(fabsf(actor_yaw(11) - 1.5f) < 0.01f, "a standing character turns where its player looks");
    g_wrf(ACTOR_BASE + 11 * 0x60 + MPG_ACTOR_YAW, 3.0f);
    s.yaw = -3.0f;
    for (k = 0; k < 10; k++) {
        now += 50;
        s.time = now;
        mp_update(&other, &s, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(actor_yaw(11) > 3.0f, "it turns the short way round");
    s.yaw = 0.0f;
    /* the other player walks away: the character is told to walk after it */
    for (k = 0; k < 20; k++) {
        now += 50;
        s.pos.x += 7.5f;   /* 150 units a second */
        s.vel.x = 150;
        s.time = now;
        mp_update(&other, &s, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(moves >= 2, "the character walks after the other player, with a new order every MPG_REORDER_DIST");
    CHECK(actor_yaw(11) > 3.0f, "a walking character is left to face the way it walks");
    CHECK(last_point[0] > 300, "towards where that player is going");
    /* the other player stops near its character: the walk is ended once, with an order to where the character is (#185) */
    {
        int before;
        g_set_pos(11, s.pos.x - 20, s.pos.y);
        s.vel.x = 0;
        for (k = 0; k < 4; k++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
        before = moves;
        for (k = 0; k < 20; k++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
        CHECK(moves == before + 1 && fabsf(last_point[0] - (s.pos.x - 20)) < 1,
              "a character whose player stands near it is stopped once, where it is");
        before = moves;
        for (k = 0; k < 30; k++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
        CHECK(moves == before, "and gets no more orders while its player stands");
    }
    /* the other player is far away: teleport */
    k = teleports;
    s.pos.x += 5000;
    for (k = 0; k < 6; k++) {
        now += 50;
        s.time = now;
        mp_update(&other, &s, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(teleports >= 2, "a character far behind is teleported");
    /* a new level clears the characters, which come back */
    mpg_new_level();
    g_wr32(mpg_char(11), 0);
    for (k = 0; k < 50; k++) {
        now += 50;
        s.time = now;
        mp_update(&other, &s, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(adds == 2 && models == 2, "after a new level the other player gets a new character");
    /* the character stays where it is while the other player is 300 units away: it's stuck, and teleported */
    k = teleports;
    s.pos.x += 300;
    {
        int i;
        for (i = 0; i < 80; i++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
    }
    CHECK(teleports > k, "a character that can't get to the other player is teleported");
    /* the game cleared its models, and the character is gone: the model is made again */
    g_wr32(MPG_MODEL_COUNT, 0);
    g_wr32(mpg_char(10 + adds), 0);
    for (k = 0; k < 90; k++) {
        now += 50;
        s.time = now;
        mp_update(&other, &s, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(adds == 3 && models == 3, "when the level's models were cleared, the model is made again");
    /* no room for another model: no character, and no call to the game */
    g_wr32(MPG_MODEL_COUNT, MPG_MODEL_MAX);
    g_wr32(mpg_char(10 + adds), 0);
    mpg_new_level();
    for (k = 0; k < 90; k++) {
        now += 50;
        s.time = now;
        mp_update(&other, &s, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(models == 3 && adds == 3, "a level with 50 models gets no other model");
    /* the next level (#201): the game opens that level's file. The level has no character for other players yet, and
     * 01 House's startup script would crash the game there */
    g_wr32(MPG_MODEL_COUNT, 0);
    mpg_level_file("..\\Scripts\\misc02_jacks_office_cutscene.bat");
    mpg_new_level();
    for (k = 0; k < 90; k++) {
        now += 50;
        s.time = now;
        mp_update(&other, &s, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(adds == 3 && !strcmp(mpg.level_now, "MISC02_JACKS_OFFICE_CUTSCENE"),
          "in the next level, the other player gets no character made with 01 House's script (#201)");
    mpg_level_file("..\\Scripts\\02_streets_one.bat");
    mpg_new_level();
    for (k = 0; k < 90; k++) {
        now += 50;
        s.time = now;
        mp_update(&other, &s, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(adds == 3 && !strcmp(mpg.level_now, "02_STREETS_ONE"), "nor in the level after it");
    mpg_level_file("..\\Scripts\\01_house.bat");
    mpg_new_level();
    for (k = 0; k < 90; k++) {
        now += 50;
        s.time = now;
        mp_update(&other, &s, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(adds == 4 && !strcmp(mpg.level_now, "01_HOUSE"), "back in 01 House, it gets one again");
    g_wr32(mpg_char(10 + adds), 0);
    mpg_new_level();   /* a load that opens no level file: the same level */
    for (k = 0; k < 90; k++) {
        now += 50;
        s.time = now;
        mp_update(&other, &s, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(adds == 5 && !strcmp(mpg.level_now, "01_HOUSE"), "a new start of the level without its file keeps the level");
    /* the next level, together (#201): the other player went on to a level, and this game follows after a while */
    {
        int before = started;
        int32_t v;
        CHECK(mp_world_value(&mpg.net, MP_W_LEVEL, "02_STREETS_ONE", &v) && v == mpg.net.slot + 1,
              "a level this player went on to is shared");
        mp_world_set(&other, MP_W_LEVEL, "01_HOUSE", other.slot + 1);
        mp_world_set(&other, MP_W_LEVEL, "03_MARSH", other.slot + 1);
        for (k = 0; k < 100; k++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
        CHECK(mp_world_value(&mpg.net, MP_W_LEVEL, "03_MARSH", &v) && v == other.slot + 1 && started == before,
              "the other player's next level comes here, and this game doesn't go there at once");
        for (k = 0; k < 300; k++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(1);
            mpg_frame(now);
        }
        CHECK(started == before + 100, "after a while it goes there, once, and never back to a level it has been in");
        mpg_level_file("..\\Scripts\\01_house.bat");   /* the game didn't go there (as g_start does) */
        mpg_new_level();
        for (k = 0; k < 400; k++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(1);
            mpg_frame(now);
        }
        CHECK(started == before + 100 && adds > 5, "it isn't asked twice");
    }
    /* the other player goes down 01 House's hatch, and the game puts the character back upstairs after every teleport
     * (#199): no teleport ten times a second, the character is made again where its player is */
    {
        int before_tp, before_adds = adds, before_models = models;
        char first_name[32];
        MpVec at;
        for (k = 0; k < 20; k++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
        snprintf(first_name, sizeof first_name, "%s", last_added);
        undo_teleports = 1;
        before_tp = teleports;
        s.pos.x += 3000;
        for (k = 0; k < 90; k++) {   /* 4.5 s: two undone teleports, as in a cutscene's walk (#219) */
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
        CHECK(teleports - before_tp <= 3, "a teleport the game undoes isn't tried again ten times a second");
        CHECK(adds == before_adds, "two undone teleports don't make the character again");
        for (k = 0; k < 40; k++) {   /* the third one */
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
        CHECK(adds == before_adds && !(g_rd32(mpg_char(10 + before_adds)) & 0xFF),
              "after a third, the old character is taken out, and the new one waits a moment");
        for (k = 0; k < 60; k++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
        CHECK(adds == before_adds + 1 && models == before_models + 1 && strcmp(last_added, first_name) &&
              strstr(last_model, "_1") && strstr(last_added, "_1"),
              "then it is made again where its player is, with a model and a name of its own");
        for (k = 0; k < 200; k++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
        CHECK(adds <= before_adds + 1 + 2 && mpg.remote[1].remakes <= MPG_REMAKES,
              "while the game keeps undoing it, the character is made again at most every 10 seconds");
        undo_teleports = 0;
        for (k = 0; k < 60; k++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
        CHECK(mpg.remote[1].id >= 0 && mpg_position(mpg_find(mpg.remote[1].id), &at) && fabsf(at.x - s.pos.x) < 1 &&
              mpg.remote[1].tp_undone == 0, "once a teleport holds, the character is with its player again");
    }
    /* the ground under the other player's character is taken away (01 House's stairs fall / underground):
     * keep the character visible by placing it directly instead of deleting and remaking it in a loop */
    {
        int before_adds = adds;
        uint32_t c = mpg_find(mpg.remote[1].id), actor = g_rd32(g_rd32(c + MPG_CHAR_ACTOR));
        MpVec at;
        nav_meshes[0] = nav_meshes[1] = 0x1234;
        nav_list[0] = NAV_DATA;
        nav_list[3] = 2;
        nav_list_at = NAV_LIST;
        g_wr32(actor + MPG_ACTOR_MESH, 1);
        for (k = 0; k < 20; k++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
        CHECK(adds == before_adds && mpg_find(mpg.remote[1].id) == c && !mpg.remote[1].off_nav,
              "a character on a mesh the game has is left alone");
        nav_meshes[1] = 0;   /* 01 House's stairs fall / underground off-mesh */
        s.pos.x = 1299; s.pos.y = 2087; s.pos.z = -1190;
        for (k = 0; k < 10; k++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
        CHECK(adds == before_adds && mpg.remote[1].id >= 0 && mpg.remote[1].off_nav,
              "an off-mesh character switches to direct placement instead of being deleted");
        CHECK(mpg_position(c, &at) && fabsf(at.x - 1299.0f) < 1.0f && fabsf(at.z - (-1190.0f)) < 1.0f &&
              fabsf(g_rdf(actor + MPG_ACTOR_RENDER) - 1299.0f) < 1.0f &&
              fabsf(g_rdf(actor + MPG_ACTOR_RENDER + 8) - (-1190.0f - MPG_BODY_HEIGHT)) < 1.0f,
              "direct placement updates both body and render actor coordinates");
        /* back on a valid navigation mesh: probe restores normal AI movement */
        nav_meshes[1] = 0x1234;
        for (k = 0; k < 40; k++) {
            now += 50;
            s.time = now;
            mp_update(&other, &s, now);
            pause_ms(2);
            mpg_frame(now);
        }
        CHECK(adds == before_adds && !mpg.remote[1].off_nav, "returns to navigation mesh mode when ground exists again");
        nav_list_at = 0;
    }
    /* the other player quits */
    mp_close(&other);
    for (k = 0; k < 4; k++) {
        now += 50;
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(!(g_rd32(mpg_char(12)) & 0xFF), "a player who quits is taken out of the level");
    CHECK(strstr(notice_text, "Guest left the game.") != NULL, "and the host's screen says that player left");
    mpg.remote[0].id = -1;
    mpg.remote[0].model_made = 0;
    g_wr32(MPG_MODEL_COUNT, 0);
    mpg_spawn(0, s.pos, now);
    CHECK(last_type == MPG_JACK_TYPE, "the host is shown as Jack");
    mpg_end();
}

/* which level the game plays: from the level files it opens (#201) */
static void test_level_files(void)
{
    MpGameOps ops = { .rd32 = g_rd32, .rdf = g_rdf, .wrf = g_wrf, .point = MEM_BASE + MEM_SIZE, .log = say };
    MpConfig c = config(MP_HOST, 39852, "Host");
    char key[MP_KEY];
    memset(mem, 0, sizeof mem);
    CHECK(mpg_begin(&ops, &c), "a session starts");
    CHECK(!strcmp(mpg.level_now, "01_HOUSE"), "the game plays the session's level at first");
    mpg_level_file("..\\Scripts\\Common.bat");
    mpg_level_file("..\\Data\\02_streets_one.bat");
    mpg_level_file("C:\\Games\\MyScripts\\02_streets_one.bat");
    mpg_level_file("..\\Scripts\\02_streets_one.txt");
    mpg_level_file("..\\Scripts\\02_streets one.bat");
    mpg_level_file("..\\Scripts\\.bat");
    mpg_level_file("..\\Scripts\\Common.bat.txt");
    mpg_level_file(NULL);
    CHECK(mpg.level_files == 0, "only a level's file in a Scripts folder says which level loads");
    mpg_level_file("/home/a/Game/scripts/02_Streets_One.BAT");
    CHECK(mpg.level_files == 1 && !strcmp(mpg.level_next, "02_STREETS_ONE"), "in any case, with / or \\");
    mpg_level_begins();
    CHECK(!strcmp(mpg.level_now, "02_STREETS_ONE"), "the player in a level: the level is the one of the last level file");
    mpg_level_file("..\\Scripts\\03_a_level_whose_name_is_longer_than_any_the_game_has.bat");
    mpg_new_level();
    mpg_level_begins();
    CHECK(mpg.level_files == 2 && !mpg.level_now[0], "a level whose name is too long isn't known");
    mpg_level_file("..\\Scripts\\misc03_asylum_cutscene_feds.bat");
    mpg_level_begins();
    CHECK(!strcmp(mpg.level_now, "MISC03_ASYLUM_CUTSCENE_FEDS"), "the game's longest level name fits");
    mpg_end();
    /* a game that never says which level it opens: after the first level, the level isn't known */
    memset(mem, 0, sizeof mem);
    CHECK(mpg_begin(&ops, &c), "a session starts again");
    mpg_level_begins();
    CHECK(!strcmp(mpg.level_now, "01_HOUSE"), "the first level is the session's");
    g_wr32(MPG_PLAYER_SLOT, 0);
    g_make(3, 7);
    g_name(3, "Police2");
    CHECK(mpg_char_key(3, key, sizeof key) && !strcmp(key, "01_HOUSE/Police2"), "its characters have names in the world");
    mpg_new_level();
    mpg_level_begins();
    CHECK(!mpg.level_now[0], "a new level the game didn't name isn't the session's");
    CHECK(!mpg_char_key(3, key, sizeof key), "and none of its characters are shared");
    CHECK(mpg_startup_script(mpg.level_now) == NULL, "nor made for the other players");
    mpg_end();
}

static void test_session_file(void)
{
    const char *path = "multiplayer_test_session.txt";
    MpConfig c;
    char why[160] = "";
    FILE *f = fopen(path, "w");
    fprintf(f, "role=join\naddress=192.168.1.20\nport=40000\nname=Ann\nlevel=01_HOUSE\ncreated=%lld\n", (long long)time(NULL));
    fclose(f);
    CHECK(mpg_read_session(path, &c, why, sizeof why) == 1 && c.role == MP_JOIN && c.port == 40000 &&
          !strcmp(c.address, "192.168.1.20") && !strcmp(c.name, "Ann"), "the session file is read");
    CHECK(!fopen(path, "r"), "and deleted, so the next start is a normal game");
    CHECK(mpg_read_session(path, &c, why, sizeof why) == 0, "no file: no session");
    f = fopen(path, "w");
    fprintf(f, "role=host\ncreated=%lld\n", (long long)time(NULL) - 3600);
    fclose(f);
    CHECK(mpg_read_session(path, &c, why, sizeof why) == -1, "a file from an earlier start is left");
    f = fopen(path, "w");
    fprintf(f, "role=host\nlevel=..\\x\ncreated=%lld\n", (long long)time(NULL));
    fclose(f);
    CHECK(mpg_read_session(path, &c, why, sizeof why) == -1, "a level name with a path in it is refused");
}

/* a joining player waits at the main menu for the host, and with none says so and stops */
static void test_join_wait(void)
{
    static MpNet host;
    MpGameOps ops = { .rd32 = g_rd32, .rdf = g_rdf, .wrf = g_wrf, .point = MEM_BASE + MEM_SIZE, .create_model = g_model,
                      .add_character = g_add, .activate = g_activate, .deactivate = g_deactivate, .move_to = g_move,
                      .teleport = g_teleport, .start_level = g_start, .log = say, .wake = g_wake, .fail = g_fail, .view = g_view,
                      .notice = g_notice };
    MpConfig jc = config(MP_JOIN, 39850, "Guest"), hc = config(MP_HOST, 39851, "Host");
    uint32_t now = 50000, menu;
    int k;
    memset(mem, 0, sizeof mem);
    started = failed = 0;
    menu_shown = 0x12345678u;
    CHECK(mpg_begin(&ops, &jc), "a joining session starts with no host there");
    menu = now;
    for (k = 0; k < 290; k++)
        mpg_frame(now += 100);
    CHECK(!started && !failed && mpg.on, "it waits at the main menu while the host doesn't answer");
    CHECK(strstr(notice_text, "Joining the host at 127.0.0.1") != NULL, "and says on the screen that it's joining");
    while (now - menu <= MPG_GIVE_UP_MS + 1000)
        mpg_frame(now += 100);
    CHECK(!started && failed == 1 && !mpg.on, "after MPG_GIVE_UP_MS it gives up, and doesn't start the level alone");
    CHECK(strstr(fail_text, "no answer from the host at 127.0.0.1") != NULL, "and says the host didn't answer");
    CHECK(!notice_text[0], "the joining text goes away when it gives up");

    started = failed = 0;
    mp_open(&host, &hc, say);
    jc = config(MP_JOIN, 39851, "Guest");
    CHECK(mpg_begin(&ops, &jc), "a joining session starts with the host there");
    for (k = 0; k < 100 && !started; k++) {
        mp_update(&host, NULL, now);
        pause_ms(2);
        mpg_frame(now += 50);
    }
    CHECK(started == 1 && !failed && mpg.net.slot >= 1, "once the host has let it in, the level starts");
    CHECK(!notice_text[0], "the host who was there from the start isn't said to join");
    /* a third player joins and leaves while this one plays */
    {
        static MpNet third;
        MpConfig tc = config(MP_JOIN, 39851, "Third");
        mp_open(&third, &tc, say);
        for (k = 0; k < 20; k++) {
            mp_update(&host, NULL, now);
            mp_update(&third, NULL, now);
            pause_ms(2);
            mpg_frame(now += 50);
        }
        CHECK(third.slot >= 1 && strstr(notice_text, "Third joined the game.") != NULL,
              "a player who joins once the level has started is said on the screen");
        mp_close(&third);
        for (k = 0; k < 20; k++) {
            mp_update(&host, NULL, now);
            pause_ms(2);
            mpg_frame(now += 50);
        }
        CHECK(strstr(notice_text, "Third joined the game. Third left the game.") != NULL,
              "and one who leaves, after the line still there");
        for (k = 0; k < (int)(MPG_FLASH_MS / 50) + 2; k++) {
            mp_update(&host, NULL, now);
            pause_ms(1);
            mpg_frame(now += 50);
        }
        CHECK(!notice_text[0], "the lines go after MPG_FLASH_MS");
    }
    /* the host stops answering, then answers again */
    for (k = 0; k < (int)((MP_TIMEOUT_MS + 2500) / 50); k++)
        mpg_frame(now += 50);
    CHECK(mpg.host_lost && strstr(notice_text, "The host (Host) doesn't answer.") != NULL,
          "a host that stops answering is said on the screen, by name");
    for (k = 0; k < 40 && mpg.host_lost; k++) {
        mp_update(&host, NULL, now);
        pause_ms(2);
        mpg_frame(now += 50);
    }
    CHECK(!mpg.host_lost && mpg.net.slot >= 1 && !strcmp(notice_text, "The host answers again."),
          "when it answers again, that's said, and nobody is said to join or leave");
    mpg_end();
    mp_close(&host);
    menu_shown = 0;
}

/* the shared world in the game: a death in one game happens in the other */
static void test_world_game(void)
{
    static MpNet other;
    MpGameOps ops = { g_rd32, g_rdf, g_wrf, MEM_BASE + MEM_SIZE, g_model, g_add, g_activate, g_deactivate, g_move,
                      g_teleport, g_start, say, g_wake, g_fail, g_view, g_kill, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL };
    MpConfig hc = config(MP_HOST, 39846, "Host"), jc = config(MP_JOIN, 39846, "Guest");
    uint32_t now = 50000;
    int32_t v;
    int k;

    memset(mem, 0, sizeof mem);
    memset(deaths, 0, sizeof deaths);
    kills = 0;
    mpg_begin(&ops, &hc);
    mp_open(&other, &jc, say);
    g_wr32(MPG_PLAYER_SLOT, 0);
    g_make(0, 1);
    g_name(0, "Player");
    g_set_pos(0, 2658, -3275);
    g_make(5, 40);
    g_name(5, "Police2");
    g_make(6, 41);
    g_name(6, "Cultist1");
    g_make(7, 42);
    g_name(7, "MpPlayer1_0");
    for (k = 0; k < 10; k++) {
        now += 50;
        mp_update(&other, NULL, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(other.slot == 1 && kills == 0 && !g_dead(5), "nobody is killed while nobody has died");
    /* a character dies in the other game: it dies here */
    mp_world_set(&other, MP_W_DEAD, "01_HOUSE/Police2", 1);
    for (k = 0; k < 10; k++) {
        now += 50;
        mp_update(&other, NULL, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(g_dead(5) && kills == 1, "a character that died in another game is killed here");
    CHECK(!g_dead(6), "and only that one");
    /* a character dies here: it is dead in the other game's world */
    deaths[6][0] = 1;
    deaths[0][0] = 1;
    deaths[7][0] = 1;
    for (k = 0; k < 10; k++) {
        now += 50;
        mp_update(&other, NULL, now);
        pause_ms(2);
        mpg_frame(now);
    }
    CHECK(mp_world_value(&other, MP_W_DEAD, "01_HOUSE/Cultist1", &v) && v == 1, "a death here reaches the other game");
    CHECK(!mp_world_value(&other, MP_W_DEAD, "01_HOUSE/Player", &v) && !mp_world_value(&other, MP_W_DEAD, "01_HOUSE/MpPlayer1_0", &v),
          "the player and the characters for other players aren't shared");
    CHECK(kills == 1, "nobody is killed twice");
    mp_close(&other);
    mpg_end();
}

/* two doors, numbered 7 and 9, in maps laid out as MSVC's std::map */
#define HALL_DOOR (EXTRA_BASE + 0x1000)
#define BACK_DOOR (EXTRA_BASE + 0x1100)
#define AMMO_PICKUP (EXTRA_BASE + 0x1200)
#define MEDKIT_PICKUP (EXTRA_BASE + 0x1300)
static int door_moves;
static void g_node_name(uint32_t node, const char *name, uint32_t number, uint32_t head, uint32_t right)
{
    g_wr32(node, head);
    g_wr32(node + 8, right);
    g_wr32(node + 0xC + 0x14, (uint32_t)strlen(name));
    g_wr32(node + 0xC + 0x18, 15);
    memcpy(addr(node + 0xC + 4), name, strlen(name) + 1);
    g_wr32(node + 0x28, number);
}
static void g_doors(void)
{
    uint32_t idx = EXTRA_BASE, idx_head = EXTRA_BASE + 0x200, names = EXTRA_BASE + 0x100, name_head = EXTRA_BASE + 0x400;
    memset(dobs_mgr, 0, sizeof dobs_mgr);
    memset(extra, 0, sizeof extra);
    g_wr32(MPG_DOBS + 4, idx);
    g_wr32(MPG_DOBS + 0xC, names);
    /* number to object: 7 at the root, 9 on its right */
    g_wr32(idx + 4, idx_head);
    g_wr32(idx_head + 4, EXTRA_BASE + 0x300);
    extra[0x200 + 0x15] = 1;
    g_wr32(EXTRA_BASE + 0x300, idx_head);
    g_wr32(EXTRA_BASE + 0x308, EXTRA_BASE + 0x340);
    g_wr32(EXTRA_BASE + 0x30C, 7);
    g_wr32(EXTRA_BASE + 0x310, HALL_DOOR);
    g_wr32(EXTRA_BASE + 0x340, idx_head);
    g_wr32(EXTRA_BASE + 0x348, EXTRA_BASE + 0x380);
    g_wr32(EXTRA_BASE + 0x34C, 9);
    g_wr32(EXTRA_BASE + 0x350, BACK_DOOR);
    /* two pickups, 11 and 13, on the right of 9 */
    g_wr32(EXTRA_BASE + 0x380, idx_head);
    g_wr32(EXTRA_BASE + 0x388, EXTRA_BASE + 0x3C0);
    g_wr32(EXTRA_BASE + 0x38C, 11);
    g_wr32(EXTRA_BASE + 0x390, AMMO_PICKUP);
    g_wr32(EXTRA_BASE + 0x3C0, idx_head);
    g_wr32(EXTRA_BASE + 0x3C8, idx_head);
    g_wr32(EXTRA_BASE + 0x3CC, 13);
    g_wr32(EXTRA_BASE + 0x3D0, MEDKIT_PICKUP);
    /* name to number */
    g_wr32(names + 4, name_head);
    g_wr32(name_head + 4, EXTRA_BASE + 0x500);
    extra[0x400 + 0x2D] = 1;
    g_node_name(EXTRA_BASE + 0x500, "HALLWAY_DOOR_01", 7, name_head, EXTRA_BASE + 0x580);
    g_node_name(EXTRA_BASE + 0x580, "HOUSE_BACKDOOR_01", 9, name_head, EXTRA_BASE + 0x600);
    g_node_name(EXTRA_BASE + 0x600, "AMMO_BOX_01", 11, name_head, EXTRA_BASE + 0x680);
    g_node_name(EXTRA_BASE + 0x680, "MEDKIT_01", 13, name_head, name_head);
    g_wr32(AMMO_PICKUP + MPG_PICKUP_SHOWN, 1);
    g_wr32(MEDKIT_PICKUP + MPG_PICKUP_SHOWN, 1);
    g_wr32(HALL_DOOR, MPG_DOOR_VTABLE);
    g_wr32(BACK_DOOR, MPG_DOOR_VTABLE);
    g_wr32(HALL_DOOR + MPG_DOOR_STATE, 1);   /* open from the start */
    g_wr32(BACK_DOOR + MPG_DOOR_STATE, 0);
    g_wr32(HALL_DOOR + MPG_DOOR_LOCK_OBJECT, EXTRA_BASE + 0x230);
    g_wr32(BACK_DOOR + MPG_DOOR_LOCK_OBJECT, EXTRA_BASE + 0x260);
}
static void g_door(uint32_t door, int open) { door_moves++; g_wr32(door + MPG_DOOR_STATE, open ? 1u : 0u); }
static void g_lock(uint32_t door, int locked)
{
    g_wr32(g_rd32(door + MPG_DOOR_LOCK_OBJECT) + MPG_DOOR_LOCK_BYTE, (uint32_t)locked);
}

static int inventory_study, inventory_grants, hidden_keys, key_down, replayed, stairs;
static int g_inventory(const char *name, int change)
{
    if (strcmp(name, "HOUSESTUDYKEY"))
        return -1;
    if (change)
        inventory_study = change > 0;
    if (change > 0)
        inventory_grants++;
    return inventory_study;
}
static int hidden_pickups;
static uint32_t g_find(int type, const char *name)
{
    if (type != MPG_PICKUP)
        return 0;
    return !strcmp(name, "AMMO_BOX_01") ? AMMO_PICKUP : !strcmp(name, "MEDKIT_01") ? MEDKIT_PICKUP : 0;
}
static int g_hide(const char *name)
{
    uint32_t pickup = g_find(MPG_PICKUP, name);
    if (pickup) {
        hidden_pickups++;
        g_wr32(pickup + MPG_PICKUP_SHOWN, 0);
        return 1;
    }
    CHECK(!strcmp(name, "COPPER_STUDY_KEY"), "the shared key hides its named pickup");
    hidden_keys++;
    return 1;
}
static int g_barrier(const char *script)
{
    CHECK(strstr(script, "ClockScreamLock.hfs") != NULL || strstr(script, "SlamShoot.hfs") != NULL,
          "a barrier replays only its known story script");
    replayed++;
    return 1;
}
static int g_catchup_key(void) { return key_down; }
static void g_stairs(int type, const char *name)
{
    if (type == MPG_SCENE_STATIC && strstr(name, "NON_BROKEN_STAIR_"))
        stairs++;
}

static void frames(MpNet *other, uint32_t *now, int count)
{
    int k;
    for (k = 0; k < count; k++) {
        *now += 50;
        mp_update(other, NULL, *now);
        pause_ms(2);
        mpg_frame(*now);
    }
}

/* the shared world in the game: a door opened or closed in one game is opened or closed in the other */
static void test_world_doors(void)
{
    static MpNet other;
    MpGameOps ops = { g_rd32, g_rdf, g_wrf, MEM_BASE + MEM_SIZE, g_model, g_add, g_activate, g_deactivate, g_move,
                      g_teleport, g_start, say, g_wake, g_fail, g_view, g_kill, g_door,
                      g_lock, g_inventory, g_hide, NULL, NULL, NULL, NULL, g_find, NULL, NULL, NULL, NULL, NULL };
    MpConfig hc = config(MP_HOST, 39847, "Host"), jc = config(MP_JOIN, 39847, "Guest");
    uint32_t now = 90000;
    int32_t v;

    memset(mem, 0, sizeof mem);
    g_doors();
    door_moves = 0;
    mpg_begin(&ops, &hc);
    mp_open(&other, &jc, say);
    g_wr32(MPG_PLAYER_SLOT, 0);
    g_make(0, 1);
    g_name(0, "Player");
    g_set_pos(0, 2658, -3275);
    frames(&other, &now, 10);
    CHECK(mpg.door_count == 2, "the level's doors are found by name");
    CHECK(mp_world_value(&other, MP_W_DOOR, "01_HOUSE/HALLWAY_DOOR_01", &v) && v == 1, "a door open from the start is open in the world");
    CHECK(door_moves == 0, "no door is moved while nobody moves one");
    /* the other player opens the back door */
    mp_world_set(&other, MP_W_DOOR, "01_HOUSE/HOUSE_BACKDOOR_01", 1);
    frames(&other, &now, 10);
    CHECK(g_rd32(BACK_DOOR + MPG_DOOR_STATE) == 1 && door_moves == 1, "a door opened in another game opens here");
    frames(&other, &now, 30);
    CHECK(door_moves == 1 && mp_world_value(&other, MP_W_DOOR, "01_HOUSE/HOUSE_BACKDOOR_01", &v) && v == 1,
          "and isn't moved again, nor sent back changed");
    /* the player here closes the hallway door */
    g_wr32(HALL_DOOR + MPG_DOOR_STATE, 2);   /* on its way */
    frames(&other, &now, 4);
    g_wr32(HALL_DOOR + MPG_DOOR_STATE, 0);
    frames(&other, &now, 10);
    CHECK(mp_world_value(&other, MP_W_DOOR, "01_HOUSE/HALLWAY_DOOR_01", &v) && v == 0, "a door closed here is closed in the other game's world");
    CHECK(g_rd32(HALL_DOOR + MPG_DOOR_STATE) == 0 && door_moves == 1, "and stays closed here");
    /* and the other player opens it again */
    mp_world_set(&other, MP_W_DOOR, "01_HOUSE/HALLWAY_DOOR_01", 1);
    frames(&other, &now, 10);
    CHECK(g_rd32(HALL_DOOR + MPG_DOOR_STATE) == 1 && door_moves == 2, "a door can be opened again from the other side");
    mp_world_set(&other, MP_W_LOCK, "01_HOUSE/HALLWAY_DOOR_01", 1);
    frames(&other, &now, 10);
    CHECK(g_rd32(EXTRA_BASE + 0x238) == 1 && door_moves == 2, "a remote lock doesn't move the door");
    g_lock(HALL_DOOR, 0);
    frames(&other, &now, 10);
    CHECK(mp_world_value(&other, MP_W_LOCK, "01_HOUSE/HALLWAY_DOOR_01", &v) && v == 0, "a local unlock reaches the other player");
    mp_world_set(&other, MP_W_ITEM, "01_HOUSE/HOUSESTUDYKEY", 1);
    frames(&other, &now, 10);
    CHECK(inventory_study && inventory_grants == 1 && hidden_keys == 1, "one shared key is granted and its physical pickup is disabled");
    inventory_study = 0;
    frames(&other, &now, 10);
    CHECK(mp_world_value(&other, MP_W_SPENT, "01_HOUSE/HOUSESTUDYKEY", &v) && v == 1 &&
          inventory_grants == 1 && hidden_keys == 1, "a consumed key is shared and never granted again");
    CHECK(mpg.pickup_count == 2 && hidden_pickups == 0, "the level's pickups are found by name, and left while nobody takes one");
    /* the player here takes the ammunition */
    g_wr32(AMMO_PICKUP + MPG_PICKUP_SHOWN, 0);
    frames(&other, &now, 10);
    CHECK(mp_world_value(&other, MP_W_TAKEN, "01_HOUSE/AMMO_BOX_01", &v) && v == 1 && hidden_pickups == 0,
          "a pickup taken here is taken in the other game's world");
    /* the other player takes the medical kit */
    mp_world_set(&other, MP_W_TAKEN, "01_HOUSE/MEDKIT_01", 1);
    frames(&other, &now, 10);
    CHECK(hidden_pickups == 1 && g_rd32(MEDKIT_PICKUP + MPG_PICKUP_SHOWN) == 0, "a pickup taken in another game is gone here");
    /* a script shows it again here: it is taken away again, and nothing new is sent */
    g_wr32(MEDKIT_PICKUP + MPG_PICKUP_SHOWN, 1);
    frames(&other, &now, 10);
    CHECK(hidden_pickups == 2 && g_rd32(MEDKIT_PICKUP + MPG_PICKUP_SHOWN) == 0, "and stays gone");
    mp_close(&other);
    mpg_end();
}

/* script globals of the level, as D_SetGlobalInt keeps them; -1: not set up yet */
static int32_t globals[MPG_EVENT_COUNT];
static char played[8][96];
static int played_count;
static int g_global(const char *name, int32_t *value)
{
    size_t i;
    for (i = 0; i < MPG_EVENT_COUNT; i++)
        if (!strcmp(name, mpg_events[i].global)) {
            *value = globals[i] < 0 ? 0 : globals[i];
            return globals[i] >= 0;
        }
    return 0;
}
/* static physics turned off by an event's lift (#227) */
static char lifted[64];
static int lift_count;
static void g_lift(int type, const char *name)
{
    if (type == MPG_SCENE_STATIC) {
        snprintf(lifted, sizeof lifted, "%s", name);
        lift_count++;
    }
}
/* the stock script of an event: what it sets as it starts (the Yith door's turns it over) */
static int g_event_script(const char *script)
{
    size_t i;
    if (played_count < 8)
        snprintf(played[played_count++], sizeof played[0], "%s", script);
    for (i = 0; i < MPG_EVENT_COUNT; i++)
        if (mpg_events[i].script && !strcmp(script, mpg_events[i].script)) {
            globals[i] = mpg_events[i].once ? 1 : !globals[i];
            return 1;
        }
    CHECK(0, "only an event's own script is played");
    return 0;
}

/* A level's events (#200): one that starts here is shared once, one that started in another game is played here once,
 * in order, and the Yith door's switch follows whichever game turned it last */
static void test_world_events(void)
{
    static MpNet other;
    MpGameOps ops = { g_rd32, g_rdf, g_wrf, MEM_BASE + MEM_SIZE, g_model, g_add, g_activate, g_deactivate, g_move,
                      g_teleport, g_start, say, g_wake, g_fail, g_view, g_kill, g_door,
                      g_lock, NULL, g_hide, g_event_script, NULL, g_lift, NULL, g_find, NULL, g_global, NULL, NULL, NULL };
    MpConfig hc = config(MP_HOST, 39851, "Host"), jc = config(MP_JOIN, 39851, "Guest");
    uint32_t now = 95000;
    int32_t v;
    size_t i;

    memset(mem, 0, sizeof mem);
    memset(deaths, 0, sizeof deaths);
    g_doors();
    for (i = 0; i < MPG_EVENT_COUNT; i++)
        globals[i] = -1;
    played_count = 0;
    lift_count = 0;
    menu_shown = 0;
    input_paused = 0;
    mpg_begin(&ops, &hc);
    mp_open(&other, &jc, say);
    g_wr32(MPG_PLAYER_SLOT, 0);
    g_make(0, 1);
    g_wr32(mpg_char(0) + MPG_CHAR_DEATH, 0);
    g_name(0, "Player");
    g_set_pos(0, 2658, -3275);
    frames(&other, &now, 40);
    CHECK(played_count == 0 && !mp_world_value(&other, MP_W_INT, "01_HOUSE/Gun_Battle_Started", &v),
          "nothing is shared or played while the level's scripts haven't set the globals up");
    for (i = 0; i < MPG_EVENT_COUNT; i++)
        globals[i] = 0;
    frames(&other, &now, 10);
    CHECK(played_count == 0 && !mp_world_value(&other, MP_W_INT, "01_HOUSE/Gun_Battle_Started", &v),
          "nor while none of them has happened");
    /* the gun battle starts in the yard here */
    globals[0] = 1;
    frames(&other, &now, 10);
    CHECK(mp_world_value(&other, MP_W_INT, "01_HOUSE/Gun_Battle_Started", &v) && v == 1 && played_count == 0,
          "an event that starts here is shared, with this player's slot, and not played again here");
    /* the other player presses the autopsy room's button */
    mp_world_set(&other, MP_W_INT, "01_HOUSE/nElectrocuting", 2);
    frames(&other, &now, 10);
    CHECK(played_count == 1 && !strcmp(played[0], mpg_events[2].script), "an event of another game is played here");
    globals[2] = 0;   /* the script ends */
    frames(&other, &now, 20);
    CHECK(played_count == 1, "and played once");
    /* the other player puts the crystal in and opens the gate before this game has heard of either */
    mp_world_set(&other, MP_W_INT, "01_HOUSE/Yithian_Cutscene_Skip", 2);
    mp_world_set(&other, MP_W_INT, "01_HOUSE/Crystal_Inserted", 2);
    frames(&other, &now, 20);
    CHECK(played_count == 3 && !strcmp(played[1], mpg_events[4].script) && !strcmp(played[2], mpg_events[5].script),
          "the crystal goes in here before the gate opens");
    /* the Yith door: opened in the other game, then closed here */
    mp_world_set(&other, MP_W_INT, "01_HOUSE/Yith_Door_Status", 1);
    frames(&other, &now, 10);
    CHECK(played_count == 4 && globals[3] == 1, "a switch turned in another game is turned here");
    frames(&other, &now, 80);
    CHECK(played_count == 4, "and once");
    globals[3] = 0;
    frames(&other, &now, 10);
    CHECK(played_count == 4 && mp_world_value(&other, MP_W_INT, "01_HOUSE/Yith_Door_Status", &v) && v == 0,
          "a switch turned here goes to the others");
    /* the policeman's instructions play in the other game (#227) */
    CHECK(lift_count == 0, "no barrier is lifted before the policeman talks anywhere");
    mp_world_set(&other, MP_W_INT, "01_HOUSE/Disable_Police1Action", 2);
    frames(&other, &now, 10);
    CHECK(lift_count == 1 && !strcmp(lifted, "SP_TOP_STEPS_01") && played_count == 4,
          "the policeman's talk in another game lifts the top steps barrier here, with no cutscene");
    frames(&other, &now, 40);
    CHECK(lift_count == 1, "and lifts it once");
    globals[1] = 1;
    frames(&other, &now, 10);
    globals[1] = 0;
    frames(&other, &now, 10);
    CHECK(lift_count == 1 && played_count == 4, "the policeman talking here afterwards changes nothing");
    /* once the officer opened SP_TOP_STEPS_01, Corner_Cultist_Run trying to re-enable it is not shared */
    mpg_world_command(357, "scripts\\01_house\\corner_cultist_run.hfs", "SP_TOP_STEPS_01", 1, 0, now);
    frames(&other, &now, 15);
    CHECK(!mp_world_value(&other, MP_W_CMD, "01_HOUSE/357/SP_TOP_STEPS_01", &v) && lift_count == 2,
          "SP_TOP_STEPS_01 stays open after Corner_Cultist_Run tries to re-enable it");
    /* FMOD sound handles like Cultist1_Wheezing and Cultist1_Gargling are never shared */
    mpg_world_command(210, "scripts\\01_house\\under\\start_autopsy_anim.hfs", "Cultist1_Wheezing", 73138190, 0, now);
    mpg_world_command(210, "scripts\\01_house\\internal\\playgargleloud.hfs", "Cultist1_Gargling", 40370190, 0, now);
    frames(&other, &now, 10);
    CHECK(!mp_world_value(&other, MP_W_CMD, "01_HOUSE/210/Cultist1_Wheezing", &v) &&
          !mp_world_value(&other, MP_W_CMD, "01_HOUSE/210/Cultist1_Gargling", &v),
          "sound handle globals are kept local to each game");
    mp_close(&other);
    mpg_end();
}

/* what level scripts set to objects (#230): shared once the level's start is over, set in the other games */
static int vm_calls;
static uint32_t vm_id;
static char vm_name[MP_KEY];
static int vm_count;
static int32_t vm_numbers[4];
static int g_vm_call(uint32_t id, const char *name, int count, const int32_t *numbers)
{
    int k;
    vm_calls++;
    vm_id = id;
    snprintf(vm_name, sizeof vm_name, "%s", name);
    vm_count = count;
    for (k = 0; k < count && k < 4; k++)
        vm_numbers[k] = numbers[k];
    /* the game's handler runs the call: the dispatcher's hook sees it, as it does a level script's */
    mpg_world_command(id, NULL, name, numbers[0], count > 1 ? numbers[1] : 0, 0);
    return 1;
}

static void test_world_commands(void)
{
    static MpNet other;
    MpGameOps ops = { g_rd32, g_rdf, g_wrf, MEM_BASE + MEM_SIZE, g_model, g_add, g_activate, g_deactivate, g_move,
                      g_teleport, g_start, say, g_wake, g_fail, g_view, g_kill, g_door,
                      g_lock, NULL, g_hide, g_event_script, NULL, g_lift, NULL, g_find, NULL, NULL, NULL, NULL, NULL };
    MpConfig hc = config(MP_HOST, 39853, "Host"), jc = config(MP_JOIN, 39853, "Guest");
    uint32_t now = 125000;
    int32_t v;
    int k;
    const char *long_name = "*REMOVEINSTATIC*NOFOG_$PARENT_CULTIST_BLOOD_PUDDLE_AND_MORE_01";
    char key[MP_KEY];

    ops.vm_call = g_vm_call;
    memset(mem, 0, sizeof mem);
    memset(deaths, 0, sizeof deaths);
    g_doors();
    played_count = 0;
    vm_calls = 0;
    menu_shown = 0;
    input_paused = 0;
    mpg_begin(&ops, &hc);
    mp_open(&other, &jc, say);
    g_wr32(MPG_PLAYER_SLOT, 0);
    g_make(0, 1);
    g_wr32(mpg_char(0) + MPG_CHAR_DEATH, 0);
    g_name(0, "Player");
    g_set_pos(0, 2658, -3275);
    frames(&other, &now, 20);
    /* the level's start sets its triggers up */
    mpg_world_command(334, "scripts\\01_house\\house1.hfs", "JAIL_BATHROOM", 0, 0, now);
    mpg_world_command(357, "scripts\\01_house\\house1.hfs", "SP_TOP_STEPS_01", 0, 0, now);
    frames(&other, &now, 10);
    CHECK(!mp_world_value(&other, MP_W_CMD, "01_HOUSE/334/JAIL_BATHROOM", &v),
          "what a level's start sets isn't shared: every game's start sets it");
    mpg_world_command(612, "scripts\\01_house\\house1.hfs", "BUBBLES", 1, 0, now);
    frames(&other, &now, 170);
    CHECK(vm_calls == 0, "nothing is set here while the world has nothing");
    /* later, a script here turns the trigger on, and the fight puts the barrier up */
    mpg_world_command(334, "scripts\\01_house\\triggers\\bathroom.hfs", "JAIL_BATHROOM", 1, 0, now);
    mpg_world_command(357, "scripts\\01_house\\police\\police1\\police1start.hfs", "SP_TOP_STEPS_01", 1, 1, now);
    mpg_world_command(324, "scripts\\01_house\\house1.hfs", long_name, 1, 0, now);
    frames(&other, &now, 10);
    CHECK(mp_world_value(&other, MP_W_CMD, "01_HOUSE/334/JAIL_BATHROOM", &v) && v == 1,
          "a script's change after the level's start goes to the others");
    CHECK(mp_world_value(&other, MP_W_CMD, "01_HOUSE/357/SP_TOP_STEPS_01", &v) && v == 0x10001,
          "with both numbers of a two-number function");
    snprintf(key, sizeof key, "01_HOUSE/324/%s", long_name);
    CHECK(mp_world_value(&other, MP_W_CMD, key, &v) && v == 1, "an object with a long name is shared");
    CHECK(!mp_world_value(&other, MP_W_CMD, "01_HOUSE/612/BUBBLES", &v), "a function that isn't shared isn't");
    /* an event's script that this code played here (the game that played it first shared what it set) */
    mpg_run_script("01_HOUSE/Corner_Cultist_Run.hfs");
    mpg_world_command(357, "SCRIPTS\\01_HOUSE\\Corner_Cultist_Run.hfs", "SP_TOP_STEPS_01", 0, 0, now);
    frames(&other, &now, 10);
    CHECK(mp_world_value(&other, MP_W_CMD, "01_HOUSE/357/SP_TOP_STEPS_01", &v) && v == 0x10001,
          "what a script this code started sets isn't shared");
    CHECK(vm_calls == 1 && vm_id == 357 && !strcmp(vm_name, "SP_TOP_STEPS_01") && vm_count == 2 &&
          vm_numbers[0] == 1 && vm_numbers[1] == 1, "and the world's value is set here again");
    /* the other player's game lifts the barrier and turns an action node on */
    mp_world_set(&other, MP_W_CMD, "01_HOUSE/357/SP_TOP_STEPS_01", 0);
    mp_world_set(&other, MP_W_CMD, "01_HOUSE/478/HENRY_CURLED", 1);
    mp_world_set(&other, MP_W_CMD, "04_JAIL/478/HENRY_CURLED", 0);
    frames(&other, &now, 10);
    CHECK(vm_calls == 3, "another game's changes are set here");
    CHECK(vm_id == 478 && !strcmp(vm_name, "HENRY_CURLED") && vm_count == 1 && vm_numbers[0] == 1,
          "with the function, the object and its number");
    frames(&other, &now, 40);
    CHECK(vm_calls == 3, "once, and not another level's");
    CHECK(mp_world_value(&other, MP_W_CMD, "01_HOUSE/357/SP_TOP_STEPS_01", &v) && v == 0,
          "setting it here doesn't send it back");
    /* a light the level keeps flickering */
    for (k = 0; k < 7; k++) {
        mpg_world_command(497, "scripts\\01_house\\flicker.hfs", "HALL_LIGHT", k % 2 ? 0 : 1, 0, now);
        frames(&other, &now, 3);
    }
    frames(&other, &now, 20);
    CHECK(mp_world_value(&other, MP_W_CMD, "01_HOUSE/497/HALL_LIGHT", &v) && v == 0 && vm_calls == 3,
          "an object a level keeps turning over is kept to this game, and isn't set back from the world");
    mp_close(&other);
    mpg_end();
}

/* level scripts that a trigger starts in one game, played in every game (#231) */
static char mirror_ran[8][96];
static int mirror_ran_count;
static int g_mirror_script(const char *script)
{
    if (mirror_ran_count < 8)
        snprintf(mirror_ran[mirror_ran_count++], sizeof mirror_ran[0], "%s", script);
    return 1;
}

static void test_mirror_scripts(void)
{
    static MpNet other;
    MpGameOps ops = { g_rd32, g_rdf, g_wrf, MEM_BASE + MEM_SIZE, g_model, g_add, g_activate, g_deactivate, g_move,
                      g_teleport, g_start, say, g_wake, g_fail, g_view, g_kill, g_door,
                      g_lock, NULL, g_hide, g_mirror_script, NULL, g_lift, NULL, g_find, NULL, NULL, NULL, NULL, NULL };
    MpConfig hc = config(MP_HOST, 39857, "Host"), jc = config(MP_JOIN, 39857, "Guest");
    uint32_t now = 145000;
    const char *stairs = "gamescripts\\01_house\\under\\collapse_stairs.hfs",
               *window = "GAMESCRIPTS\\01_HOUSE\\Internal\\Speed_Timer.hfs";
    int32_t v;
    int row, sorted = 1, calls;
    size_t i;

    for (i = 1; i < MPG_MUTED_COUNT; i++)
        sorted &= mpg_muted[i - 1].id < mpg_muted[i].id;
    CHECK(sorted, "the player-only functions are sorted by number, for the search");
    ops.vm_call = g_vm_call;
    memset(mem, 0, sizeof mem);
    memset(deaths, 0, sizeof deaths);
    g_doors();
    mirror_ran_count = 0;
    vm_calls = 0;
    menu_shown = 0;
    input_paused = 0;
    mpg_begin(&ops, &hc);
    mp_open(&other, &jc, say);
    g_wr32(MPG_PLAYER_SLOT, 0);
    g_make(0, 1);
    g_wr32(mpg_char(0) + MPG_CHAR_DEATH, 0);
    g_name(0, "Player");
    g_set_pos(0, 2658, -3275);
    frames(&other, &now, 20);
    mpg_hook_script(stairs, now);
    frames(&other, &now, 10);
    CHECK(!mp_world_value(&other, MP_W_RAN, "01_HOUSE/01_HOUSE/Under/Collapse_Stairs.hfs", &v),
          "a trigger's script during the level's start isn't counted");
    frames(&other, &now, 170);
    /* the player walks into the trigger under the stairs here */
    mpg_hook_script(stairs, now);
    mpg_hook_script("gamescripts\\01_house\\shatter_window.hfs", now);
    frames(&other, &now, 10);
    CHECK(mp_world_value(&other, MP_W_RAN, "01_HOUSE/01_HOUSE/Under/Collapse_Stairs.hfs", &v) && v == 1,
          "a mirrored script that a trigger started here goes to the others");
    CHECK(!mp_world_value(&other, MP_W_RAN, "01_HOUSE/01_HOUSE/Shatter_Window.hfs", &v) && mirror_ran_count == 0,
          "one that isn't mirrored doesn't, and nothing is run here again");
    CHECK(mpg_vm_muted(434, stairs) < 0, "a script set off here keeps its player-only steps");
    /* the other player walks to the bedroom window, and its game sets the guard global as it goes */
    mp_world_set(&other, MP_W_RAN, "01_HOUSE/01_HOUSE/Internal/Speed_Timer.hfs", 1);
    mp_world_set(&other, MP_W_CMD, "01_HOUSE/210/Cultist2_Dead", 1);
    frames(&other, &now, 10);
    CHECK(mirror_ran_count == 1 && !strcmp(mirror_ran[0], "01_HOUSE/Internal/Speed_Timer.hfs"),
          "a mirrored script set off in another game is played here");
    CHECK(vm_calls == 0, "the world's globals wait while it starts: it reads them as the other game's did");
    row = mpg_vm_muted(434, window);
    CHECK(row >= 0 && mpg_muted[row].args == 3 && mpg_muted[row].real, "its walk to the window does nothing here, "
          "and gives a float to wait on");
    row = mpg_vm_muted(219, window);
    CHECK(row >= 0 && mpg_muted[row].args == 0, "nor does locking the player's moves");
    CHECK(mpg_vm_muted(210, window) < 0 && mpg_vm_muted(434, "gamescripts\\01_house\\house1.hfs") < 0,
          "what it sets in the level, and other scripts' player steps, are left");
    frames(&other, &now, 40);
    CHECK(vm_calls == 1 && vm_id == 210 && !strcmp(vm_name, "Cultist2_Dead"), "then the globals are set here");
    CHECK(mirror_ran_count == 1, "and the script is played once");
    /* both games set off the falling beam at once */
    mpg_hook_script("gamescripts\\01_house\\under\\collapse_beam.hfs", now);
    mp_world_set(&other, MP_W_RAN, "01_HOUSE/01_HOUSE/Under/Collapse_Beam.hfs", 1);
    frames(&other, &now, 20);
    CHECK(mirror_ran_count == 1 && mp_world_value(&other, MP_W_RAN, "01_HOUSE/01_HOUSE/Under/Collapse_Beam.hfs", &v) &&
          v == 1, "set off in two games at once, it plays once in each");
    /* the window again in the other game, then here */
    mp_world_set(&other, MP_W_RAN, "01_HOUSE/01_HOUSE/Internal/Speed_Timer.hfs", 2);
    frames(&other, &now, 20);
    CHECK(mirror_ran_count == 2, "each time another game sets it off, it is played here");
    mpg_hook_script(window, now);
    frames(&other, &now, 10);
    calls = mirror_ran_count;
    CHECK(mp_world_value(&other, MP_W_RAN, "01_HOUSE/01_HOUSE/Internal/Speed_Timer.hfs", &v) && v == 3 && calls == 2,
          "and set off here again it is counted and shared");
    CHECK(mpg_vm_muted(434, window) < 0, "with its player-only steps");
    mpg_new_level();
    CHECK(mpg_vm_muted(434, window) < 0, "a new level forgets what was played");
    mp_close(&other);
    mpg_end();
}

static void test_world_globals(void)
{
    static MpNet other;
    MpGameOps ops = { g_rd32, g_rdf, g_wrf, MEM_BASE + MEM_SIZE, g_model, g_add, g_activate, g_deactivate, g_move,
                      g_teleport, g_start, say, g_wake, g_fail, g_view, g_kill, g_door,
                      g_lock, NULL, g_hide, g_event_script, NULL, g_lift, NULL, g_find, NULL, NULL, NULL, NULL, NULL };
    MpConfig hc = config(MP_HOST, 39854, "Host"), jc = config(MP_JOIN, 39854, "Guest");
    uint32_t now = 125000;
    int32_t v;

    ops.vm_call = g_vm_call;
    memset(mem, 0, sizeof mem);
    memset(deaths, 0, sizeof deaths);
    g_doors();
    played_count = 0;
    vm_calls = 0;
    menu_shown = 0;
    input_paused = 0;
    mpg_begin(&ops, &hc);
    mp_open(&other, &jc, say);
    g_wr32(MPG_PLAYER_SLOT, 0);
    g_make(0, 1);
    g_wr32(mpg_char(0) + MPG_CHAR_DEATH, 0);
    g_name(0, "Player");
    g_set_pos(0, 2658, -3275);
    frames(&other, &now, 200);
    /* a script here kills the first cultist and plays its sound */
    mpg_world_command(210, "scripts\\01_house\\cultist1\\death.hfs", "Cultist1_Dead", 1, 1, now);
    mpg_world_command(210, "scripts\\01_house\\cultist1\\death.hfs", "Brain_Sound_Handle", 7, 7, now);
    mpg_world_command(210, "scripts\\01_house\\blackboard.hfs", "Current_Blackboard_Speech", 3, 3, now);
    mpg_world_command(414, "scripts\\01_house\\house1.hfs", "Clock_States", 2, 5, now);
    mpg_world_command(660, "scripts\\01_house\\house1.hfs", "P02_bMetBrian", 1, 1, now);
    frames(&other, &now, 10);
    CHECK(mp_world_value(&other, MP_W_CMD, "01_HOUSE/210/Cultist1_Dead", &v) && v == 1,
          "a world global a script sets goes to the others");
    CHECK(!mp_world_value(&other, MP_W_CMD, "01_HOUSE/210/Brain_Sound_Handle", &v) &&
          !mp_world_value(&other, MP_W_CMD, "01_HOUSE/210/Current_Blackboard_Speech", &v),
          "a player's own globals (sound handles, speech) stay in their game");
    CHECK(mp_world_value(&other, MP_W_CMD, "01_HOUSE/414/Clock_States[2]", &v) && v == 5,
          "an array entry is shared by its index");
    CHECK(mp_world_value(&other, MP_W_CMD, "*/660/P02_bMetBrian", &v) && v == 1,
          "a persistent global is shared for every level");
    /* the other player's game inserts the crystal and fills an array entry */
    mp_world_set(&other, MP_W_CMD, "01_HOUSE/210/Crystal_Inserted", 1);
    mp_world_set(&other, MP_W_CMD, "01_HOUSE/414/Clock_States[4]", 9);
    mp_world_set(&other, MP_W_CMD, "01_HOUSE/210/LoudMachineHandle", 3);
    frames(&other, &now, 10);
    CHECK(vm_calls == 2, "another game's world globals are set here, not its handles");
    CHECK(vm_id == 414 && !strcmp(vm_name, "Clock_States") && vm_count == 2 && vm_numbers[0] == 4 &&
          vm_numbers[1] == 9, "an entry is set with its array, index and number");
    /* the next level: the persistent global is set there too, the level's globals aren't */
    mp_world_set(&other, MP_W_CMD, "*/660/P04_OathsOfDagonTaken", 2);
    frames(&other, &now, 10);
    CHECK(vm_calls == 3 && vm_id == 660 && !strcmp(vm_name, "P04_OathsOfDagonTaken") && vm_numbers[0] == 2,
          "another game's persistent global is set here");
    mp_close(&other);
    mpg_end();
}

/* frames in which the other player is at s */
static void frames_seen(MpNet *other, MpState *s, uint32_t *now, int count)
{
    int k;
    for (k = 0; k < count; k++) {
        *now += 50;
        s->time = *now;
        mp_update(other, s, *now);
        pause_ms(2);
        mpg_frame(*now);
    }
}

static int hurts;
static float hurt_part;
static void g_hurt(float part) { hurts++; hurt_part = part; }

/* Friendly fire (#204): the other player's character here can't be killed; this player's hits on it go to that player,
 * whose own game takes them; off, it can't be hit */
static void test_friendly_fire(void)
{
    static MpNet other;
    MpGameOps ops = { .rd32 = g_rd32, .rdf = g_rdf, .wrf = g_wrf, .point = MEM_BASE + MEM_SIZE, .create_model = g_model,
                      .add_character = g_add, .activate = g_activate, .deactivate = g_deactivate, .move_to = g_move,
                      .teleport = g_teleport, .start_level = g_start, .log = say, .view = g_view,
                      .hurt_player = g_hurt };
    MpConfig hc = config(MP_HOST, 39871, "Host"), jc = config(MP_JOIN, 39871, "Guest");
    uint32_t now = 300000, c;
    MpState s;
    int32_t v;

    memset(mem, 0, sizeof mem);
    memset(deaths, 0, sizeof deaths);
    adds = models = hurts = 0;
    menu_shown = 0;
    input_paused = 0;
    hc.friendly_fire = 1;
    mpg_begin(&ops, &hc);
    mp_open(&other, &jc, say);
    g_wr32(MPG_PLAYER_SLOT, 0);
    g_make(0, 1);
    g_wr32(mpg_char(0) + MPG_CHAR_DEATH, 0);
    g_set_pos(0, 0, 0);
    s = at(300, 0, now);
    frames_seen(&other, &s, &now, 60);
    CHECK(other.host_friendly_fire == 1, "the host's welcome says friendly fire is on");
    c = mpg.remote[1].id >= 0 ? mpg_find(mpg.remote[1].id) : 0;
    CHECK(c && g_rdf(c + MPG_CHAR_HEALTH) == MPG_STANDIN_HEALTH && g_rdf(c + MPG_CHAR_HITTABLE) == 1.0f &&
          g_rdf(c + MPG_CHAR_AI_TARGET) == 0.0f,
          "the other player's character keeps so much health that nothing kills it, can be hit, and enemies leave it");
    if (!c)
        goto done;
    g_wrf(c + MPG_CHAR_FULL_HEALTH, 100.0f);
    g_wrf(c + MPG_CHAR_HEALTH, MPG_STANDIN_HEALTH - 25.0f);
    frames_seen(&other, &s, &now, 10);
    CHECK(mp_world_value(&other, MP_W_HURT, "01_HOUSE/1/0", &v) && v == 250 &&
          g_rdf(c + MPG_CHAR_HEALTH) == MPG_STANDIN_HEALTH,
          "a hit on it goes to that player, as a part of full health, and its health is put back");
    g_wrf(c + MPG_CHAR_HEALTH, MPG_STANDIN_HEALTH - 10.0f);
    frames_seen(&other, &s, &now, 10);
    CHECK(mp_world_value(&other, MP_W_HURT, "01_HOUSE/1/0", &v) && v == 350, "hits add up");
    g_wrf(c + MPG_CHAR_HEALTH, 100.0f);   /* its script sets its health again */
    frames_seen(&other, &s, &now, 10);
    CHECK(mp_world_value(&other, MP_W_HURT, "01_HOUSE/1/0", &v) && v == 350 &&
          g_rdf(c + MPG_CHAR_HEALTH) == MPG_STANDIN_HEALTH, "health its script sets again isn't a hit");
    /* the other player's shots */
    mp_world_set(&other, MP_W_HURT, "01_HOUSE/0/1", 100);
    frames_seen(&other, &s, &now, 10);
    CHECK(hurts == 1 && fabsf(hurt_part - 0.1f) < 1e-4f, "the other player's hit on this player's character hurts here");
    mp_world_set(&other, MP_W_HURT, "01_HOUSE/0/1", 300);
    frames_seen(&other, &s, &now, 10);
    CHECK(hurts == 2 && fabsf(hurt_part - 0.2f) < 1e-4f, "each new hit once");
    g_wr32(mpg_char(0) + MPG_CHAR_DEATH, DEATH_BASE);
    deaths[0][0] = 1;
    mp_world_set(&other, MP_W_HURT, "01_HOUSE/0/1", 400);
    frames_seen(&other, &s, &now, 10);
    CHECK(hurts == 2, "a dead player isn't hurt");
    deaths[0][0] = 0;
    frames_seen(&other, &s, &now, 10);
    CHECK(hurts == 2, "nor later by hits from while it was dead");
    /* off */
    mpg.net.cfg.friendly_fire = 0;
    frames_seen(&other, &s, &now, 4);
    g_wrf(c + MPG_CHAR_HEALTH, MPG_STANDIN_HEALTH - 25.0f);
    frames_seen(&other, &s, &now, 10);
    CHECK(g_rdf(c + MPG_CHAR_HITTABLE) == 0.0f && mp_world_value(&other, MP_W_HURT, "01_HOUSE/1/0", &v) && v == 350 &&
          g_rdf(c + MPG_CHAR_HEALTH) == MPG_STANDIN_HEALTH,
          "friendly fire off: the character can't be hit, and nothing is shared");
done:
    mp_close(&other);
    mpg_end();
}

/* co-op enemies (#203): the game's model table, active list and AddCharacter, as far as the second enemies need them */
static int c_adds, c_index = 20;
static char c_name[80], c_script[300], c_model[40];
static void c_model_make(const char *name, int type, int variant)
{
    uint32_t n = g_rd32(MPG_MODEL_COUNT), at = MPG_MODELS + n * MPG_MODEL_SIZE;
    memcpy(addr(at), name, strlen(name) + 1);
    g_wr32(at + MPG_MODEL_NAME, (uint32_t)type);
    g_wr32(at + MPG_MODEL_NAME + 4, (uint32_t)variant);
    g_wr32(MPG_MODEL_COUNT, n + 1);
    snprintf(last_model, sizeof last_model, "%s", name);
    last_type = type;
}
static int32_t c_add(const char *name, const char *script, const char *model)
{
    int index = c_index++;
    uint32_t c = mpg_char(index);
    c_adds++;
    snprintf(c_name, sizeof c_name, "%s", name);
    snprintf(c_script, sizeof c_script, "%s", script);
    snprintf(c_model, sizeof c_model, "%s", model);
    g_make(index, 700 + index);
    memcpy(addr(c + MPG_CHAR_NAME), name, strlen(name) + 1);
    g_wr32(c + MPG_CHAR_DEATH, 0);
    return 700 + index;
}
static void c_set_active(int index, int on)
{
    uint32_t n = g_rd32(MPG_ACTIVE_COUNT), i;
    for (i = 0; i < n; i++)
        if (g_rd32(MPG_ACTIVE_LIST + 4 * i) == (uint32_t)index) {
            if (!on) {
                g_wr32(MPG_ACTIVE_LIST + 4 * i, g_rd32(MPG_ACTIVE_LIST + 4 * (n - 1)));
                g_wr32(MPG_ACTIVE_COUNT, n - 1);
            }
            return;
        }
    if (on) {
        g_wr32(MPG_ACTIVE_LIST + 4 * n, (uint32_t)index);
        g_wr32(MPG_ACTIVE_COUNT, n + 1);
    }
}
static int c_activations, c_deactivations;
static void c_activate(int32_t id) { c_activations++; c_set_active(id - 700, 1); }
static void c_deactivate(int32_t id) { c_deactivations++; c_set_active(id - 700, 0); }
static int c_is_active(int index)
{
    uint32_t n = g_rd32(MPG_ACTIVE_COUNT), i;
    for (i = 0; i < n; i++)
        if (g_rd32(MPG_ACTIVE_LIST + 4 * i) == (uint32_t)index)
            return 1;
    return 0;
}
/* a character the level made: its name, whether it is an enemy */
static void c_level_char(int index, const char *name, float friendly, float target)
{
    uint32_t c = mpg_char(index);
    g_make(index, 700 + index);
    memcpy(addr(c + MPG_CHAR_NAME), name, strlen(name) + 1);
    g_wr32(c + MPG_CHAR_DEATH, 0);
    g_wrf(c + MPG_CHAR_FRIENDLY, friendly);
    g_wrf(c + MPG_CHAR_AI_TARGET, target);
}

static void test_coop_enemies(void)
{
    static MpNet other;
    MpGameOps ops = { .rd32 = g_rd32, .rdf = g_rdf, .wrf = g_wrf, .point = MEM_BASE + MEM_SIZE, .create_model = c_model_make,
                      .add_character = c_add, .activate = c_activate, .deactivate = c_deactivate, .move_to = g_move,
                      .teleport = g_teleport, .start_level = g_start, .log = say, .view = g_view };
    MpConfig hc = config(MP_HOST, 39873, "Host"), jc = config(MP_JOIN, 39873, "Guest");
    uint32_t now = 400000;
    int twin_index, type = 0, variant = 0;
    MpState s;

    memset(mem, 0, sizeof mem);
    memset(deaths, 0, sizeof deaths);
    c_adds = c_activations = c_deactivations = 0;
    c_index = 20;
    menu_shown = 0;
    input_paused = 0;
    hc.coop_enemies = 1;
    mpg_begin(&ops, &hc);
    mp_open(&other, &jc, say);
    g_wr32(MPG_PLAYER_SLOT, 0);
    g_make(0, 1);
    g_wr32(mpg_char(0) + MPG_CHAR_DEATH, 0);
    g_set_pos(0, 0, 0);
    s = at(300, 0, now);
    frames_seen(&other, &s, &now, 60);
    CHECK(other.host_coop_enemies == 1, "the host's welcome says each enemy comes twice");
    c_adds = 0;
    /* the level makes a model and three characters: an enemy, a friend, and one that enemies don't fight */
    c_model_make("HybridModel", 5, 1);
    c_level_char(5, "Hybrid1", 0.0f, 1.0f);
    c_level_char(6, "Mackey", 1.0f, 1.0f);
    c_level_char(7, "Corpse", 0.0f, 0.0f);
    g_set_pos(5, 500, 200);
    mpg_character_added(0, "Hybrid1", "07_ESOTERIC_ORDER/Hybrid1Startup.hfs", "HybridModel");
    mpg_character_added(0, "Mackey", "07_ESOTERIC_ORDER/MackeyStartup.hfs", "HybridModel");
    mpg_character_added(0, "Corpse", "07_ESOTERIC_ORDER/CorpseStartup.hfs", "HybridModel");
    mpg_character_added(1, "Player", "Player.hfs", "PlayerModel");
    frames_seen(&other, &s, &now, 10);
    CHECK(c_adds == 0, "nothing is made before a character's startup script has run");
    frames_seen(&other, &s, &now, 30);
    CHECK(c_adds == 1 && !strcmp(c_name, "Hybrid1+") && !strcmp(c_model, "HybridModel+") &&
          !strcmp(c_script, "07_ESOTERIC_ORDER/Hybrid1Startup.hfs") && !strcmp(last_model, "HybridModel+") &&
          mpg_model_kind("HybridModel+", &type, &variant) && type == 5 && variant == 1,
          "the enemy gets a second one, named with a +, of the same model type and variant, with its startup script");
    twin_index = c_index - 1;
    CHECK(!c_is_active(twin_index), "it waits while the first one isn't active");
    c_set_active(5, 1);
    frames_seen(&other, &s, &now, 2);
    CHECK(c_is_active(twin_index), "and is active once the first is");
    frames_seen(&other, &s, &now, 40);
    CHECK(fabsf(last_point[0] - (500 + MPG_TWIN_APART)) < 1 && fabsf(last_point[1] - 200) < 1,
          "then it is put beside the first one");
    c_set_active(5, 0);
    frames_seen(&other, &s, &now, 2);
    CHECK(!c_is_active(twin_index), "and stops when the first one does");
    frames_seen(&other, &s, &now, 20);
    CHECK(c_adds == 1, "friends, characters enemies don't fight, the player, and second ones get no second");
    /* a level that is full keeps room for the other players */
    g_wr32(MPG_MODEL_COUNT, MPG_MODEL_MAX - MP_MAX_PLAYERS);
    c_level_char(8, "Hybrid2", 0.0f, 1.0f);
    mpg_character_added(0, "Hybrid2", "07_ESOTERIC_ORDER/Hybrid2Startup.hfs", "HybridModel");
    frames_seen(&other, &s, &now, 40);
    CHECK(c_adds == 1, "no second enemy where it would take the other players' room for models");
    /* off */
    mpg.net.cfg.coop_enemies = 0;
    mpg_character_added(0, "Hybrid3", "x.hfs", "HybridModel");
    CHECK(mpg.added_count == 4, "with it off, nothing more is kept");
    mp_close(&other);
    mpg_end();
}

/* the game frees the level: its name map is empty, its doors aren't doors, they read closed and the pickups taken */
static void g_free_level(void)
{
    uint32_t name_head = EXTRA_BASE + 0x400;
    g_wr32(name_head + 4, name_head);
    g_wr32(HALL_DOOR, 0);
    g_wr32(HALL_DOOR + MPG_DOOR_STATE, 0);
    g_wr32(BACK_DOOR, 0);
    g_wr32(AMMO_PICKUP + MPG_PICKUP_SHOWN, 0);
    g_wr32(MEDKIT_PICKUP + MPG_PICKUP_SHOWN, 0);
}

/* The end of a level with the player still in it (#201, from a host's log): the game opens the next level's file and
 * frees this level while the player's character stays. Nothing of the freed level is shared, and the other player's
 * character isn't made again with 01 House's script until the next level is there. Driven through mpg_frame only. */
static void test_level_unload(void)
{
    static MpNet other;
    MpGameOps ops = { g_rd32, g_rdf, g_wrf, MEM_BASE + MEM_SIZE, g_model, g_add, g_activate, g_deactivate, g_move,
                      g_teleport, g_start, say, g_wake, g_fail, g_view, g_kill, g_door,
                      g_lock, NULL, g_hide, NULL, NULL, NULL, NULL, g_find, NULL, NULL, NULL, NULL, NULL };
    MpConfig hc = config(MP_HOST, 39861, "Host"), jc = config(MP_JOIN, 39861, "Guest");
    uint32_t now = 200000;
    MpState s;
    int32_t v;

    memset(mem, 0, sizeof mem);
    g_doors();
    adds = models = 0;
    mpg_begin(&ops, &hc);
    mp_open(&other, &jc, say);
    g_wr32(MPG_PLAYER_SLOT, 0);
    g_make(0, 1);
    g_name(0, "Player");
    g_set_pos(0, 2658, -3275);
    s = at(2700, -3275, now);
    frames_seen(&other, &s, &now, 80);
    CHECK(adds == 1 && mpg.door_count == 2 && mpg.pickup_count == 2, "in 01 House: the other player's character and the shared world");
    CHECK(mp_world_value(&other, MP_W_DOOR, "01_HOUSE/HALLWAY_DOOR_01", &v) && v == 1, "the hallway door is open in the world");

    /* 1. the game opens the next level's file, then frees 01 House: the player's character stays */
    mpg_level_file("..\\Scripts\\misc02_jacks_office_cutscene.bat");
    frames_seen(&other, &s, &now, 2);
    CHECK(mpg.unloading != 0, "the next level's file opened in a level: the level is going away");
    g_free_level();
    g_wr32(mpg_char(10 + adds), 0);   /* the other player's character is gone */
    g_wr32(MPG_MODEL_COUNT, 0);       /* and the level's models */
    frames_seen(&other, &s, &now, 60);
    CHECK(mp_world_value(&other, MP_W_DOOR, "01_HOUSE/HALLWAY_DOOR_01", &v) && v == 1,
          "a freed door that reads closed isn't shared as closed");
    CHECK(!mp_world_value(&other, MP_W_TAKEN, "01_HOUSE/AMMO_BOX_01", &v) && !mp_world_value(&other, MP_W_TAKEN, "01_HOUSE/MEDKIT_01", &v),
          "nor freed pickups as taken");
    CHECK(adds == 1 && models == 1, "and the other player's character isn't made again with 01 House's script");
    CHECK(mpg.unloading != 0 && mpg.door_count == 0, "while the next level isn't there, the player isn't in one");
    g_doors();   /* the next level's objects */
    frames_seen(&other, &s, &now, 60);
    CHECK(!mpg.unloading && !strcmp(mpg.level_now, "MISC02_JACKS_OFFICE_CUTSCENE"), "then the player is in the next level");
    CHECK(adds == 1, "which has no character for the other player yet");

    /* 2. the level is freed before the game opens a level file: a door that isn't a door any more */
    g_wr32(HALL_DOOR, 0);
    g_wr32(HALL_DOOR + MPG_DOOR_STATE, 0);
    frames_seen(&other, &s, &now, 4);
    CHECK(mpg.unloading != 0, "a freed door is the level going away");
    CHECK(mp_world_value(&other, MP_W_DOOR, "MISC02_JACKS_OFFICE_CUTSCENE/HALLWAY_DOOR_01", &v) && v == 1,
          "and isn't shared as closed");
    mpg_level_file("..\\Scripts\\01_house.bat");
    g_free_level();
    frames_seen(&other, &s, &now, 10);
    g_doors();
    frames_seen(&other, &s, &now, 80);
    CHECK(!mpg.unloading && !strcmp(mpg.level_now, "01_HOUSE") && adds == 2,
          "back in 01 House, the other player's character is made again");

    /* 3. four of the level's doors and pickups change at once, not by the world, and their objects stay: not shared */
    g_wr32(HALL_DOOR + MPG_DOOR_STATE, 0);
    g_wr32(BACK_DOOR + MPG_DOOR_STATE, 1);
    g_wr32(AMMO_PICKUP + MPG_PICKUP_SHOWN, 0);
    g_wr32(MEDKIT_PICKUP + MPG_PICKUP_SHOWN, 0);
    frames_seen(&other, &s, &now, 4);
    CHECK(mpg.unloading != 0, "everything changing at once is the level going away");
    CHECK(mp_world_value(&other, MP_W_DOOR, "01_HOUSE/HALLWAY_DOOR_01", &v) && v == 1 &&
          !mp_world_value(&other, MP_W_DOOR, "01_HOUSE/HOUSE_BACKDOOR_01", &v) &&
          !mp_world_value(&other, MP_W_TAKEN, "01_HOUSE/AMMO_BOX_01", &v), "and none of it is shared");
    frames_seen(&other, &s, &now, (int)(MPG_UNLOAD_MS / 50) + 20);
    CHECK(!mpg.unloading && !strcmp(mpg.level_now, "01_HOUSE"), "a level that didn't go away is played on");
    CHECK(adds == 2 && mpg.remote[1].id == 502, "with the other player's character it had");
    CHECK(mp_world_value(&other, MP_W_DOOR, "01_HOUSE/HALLWAY_DOOR_01", &v) && v == 1 &&
          !mp_world_value(&other, MP_W_TAKEN, "01_HOUSE/AMMO_BOX_01", &v), "and still nothing of it shared");
    mp_close(&other);
    mpg_end();
}

static int player_teleports;

static int g_teleport_player(uint32_t point)
{
    player_teleports++;
    memcpy(last_point, addr(point), 12);
    return 1;
}

static void test_catchup(void)
{
    MpVec here = { 10, 20, 20 };
    MpPeer *peer = &mpg.net.peers[0];
    uint32_t now = 4000;
    memset(&mpg, 0, sizeof mpg);
    mpg.ops = (MpGameOps){ .rd32 = g_rd32, .point = MEM_BASE + MEM_SIZE, .wrf = g_wrf,
                           .teleport = g_teleport, .teleport_player = g_teleport_player, .catchup_pressed = g_catchup_key,
                           .run_script = g_barrier, .scene_object = g_stairs };
    mpg.net.cfg = config(MP_JOIN, 39858, "Guest");
    mpg.net.slot = 1;
    mpg.level_since = 1;
    snprintf(mpg.level_now, sizeof mpg.level_now, "01_HOUSE");
    menu_shown = 0;
    input_paused = 0;
    g_make(0, 1);
    g_wr32(mpg_char(0) + MPG_CHAR_DEATH, 0);
    teleports = 0;
    player_teleports = 0;
    peer->used = 1;
    peer->states = 1;
    peer->came = now;
    peer->s[0].pos = (MpVec){ 400, 250, -600 };
    CHECK(!g_rd32(MPG_MENU_SHOWN) && !g_rd32(MPG_INPUT_PAUSED) && !g_rd32(mpg_char(0) + MPG_CHAR_DEATH),
          "catch-up starts in play");
    {
        MpVec target;
        CHECK(mpg_follow_position(0, now, 1, &target) && target.z == -600, "the host's snapshot can be used for catch-up");
    }
    key_down = 1;
    mpg_progress(mpg_char(0), here, now++);
    mpg_progress(mpg_char(0), here, now++);
    CHECK(player_teleports == 1 && last_point[2] == -600, "a guest's held key requests one player teleport to a fresh host position");
    key_down = 0;
    mpg_progress(mpg_char(0), here, now++);
    input_paused = 1;
    key_down = 1;
    mpg_progress(mpg_char(0), here, now++);
    input_paused = 0;
    mpg_progress(mpg_char(0), here, now++);
    CHECK(player_teleports == 1, "pressing catch-up in a paused game does not queue a teleport");
    key_down = 0;
    mpg_progress(mpg_char(0), here, now++);
    key_down = 1;
    mpg_progress(mpg_char(0), here, now + 2000);
    CHECK(player_teleports == 1, "a stale remote position cannot be used for catch-up");
    mp_world_put(&mpg.net, &mpg.net.world, MP_W_GATE, mpg_gates[1].key, 1, 1);
    mpg_progress(mpg_char(0), here, now++);
    mpg_progress(mpg_char(0), here, now++);
    CHECK(player_teleports == 2 && replayed == 1 && stairs == 10, "the hatch replays and moves the follower once, with all old stair collision removed");
    mp_world_put(&mpg.net, &mpg.net.world, MP_W_GATE, mpg_gates[0].key, 1, 2);
    mpg.ops.teleport_player = NULL;
    mpg_progress(mpg_char(0), here, now++);
    CHECK(player_teleports == 2 && replayed == 2 && !mpg.gate_done[0],
          "an unavailable player teleport leaves the gate catch-up pending");
    mpg.ops.teleport_player = g_teleport_player;
    mpg_progress(mpg_char(0), here, now++);
    mpg_progress(mpg_char(0), here, now++);
    CHECK(player_teleports == 3 && replayed == 2 && stairs == 10, "the first door replays once and only applies its own effects");
    CHECK(teleports == 0, "local-player catch-up never uses the AI mover, which requires a navigation actor");
}

static int world_has(MpNet *n, int type, const char *key, int32_t want)
{
    int32_t v;
    return mp_world_value(n, type, key, &v) && v == want;
}

/* the shared world: facts reach every player, again after a loss, and a late player gets them all */
static void test_world(void)
{
    static MpNet host, a, b;
    MpNet *nets[3] = { &host, &a, &b };
    uint32_t now = 1000;
    MpConfig hc = config(MP_HOST, 39851, "Host");
    char key[MP_KEY];
    int i, all;

    mp_open(&host, &hc, say);
    hc = config(MP_JOIN, 39851, "Ann");
    mp_open(&a, &hc, say);
    run(nets, NULL, 2, &now, 10);
    mp_world_set(&host, MP_W_DOOR, "01_HOUSE/FrontDoor", 1);
    mp_world_set(&a, MP_W_DEAD, "01_HOUSE/Police2", 1);
    CHECK(world_has(&a, MP_W_DEAD, "01_HOUSE/Police2", 1), "a player's own change counts for it straight away");
    run(nets, NULL, 2, &now, 6);
    CHECK(world_has(&a, MP_W_DOOR, "01_HOUSE/FrontDoor", 1), "a player gets a fact the host set");
    CHECK(world_has(&host, MP_W_DEAD, "01_HOUSE/Police2", 1), "the host gets a fact a player set");
    CHECK(a.mine.count == 0, "a player's change is its own no longer once its copy of the table has it");
    i = (int)host.world.seq;
    mp_world_set(&host, MP_W_DOOR, "01_HOUSE/FrontDoor", 1);
    mp_world_set(&a, MP_W_DEAD, "01_HOUSE/Police2", 1);
    run(nets, NULL, 2, &now, 4);
    CHECK((int)host.world.seq == i && a.mine.count == 0, "setting a fact to the value it has does nothing");

    /* many facts at once: more than a datagram holds */
    for (i = 0; i < 40; i++) {
        snprintf(key, sizeof key, "Global_%d", i);
        mp_world_set(&a, MP_W_INT, key, i * 3);
    }
    run(nets, NULL, 2, &now, 20);
    for (i = all = 0; i < 40; i++) {
        snprintf(key, sizeof key, "Global_%d", i);
        all += world_has(&host, MP_W_INT, key, i * 3);
    }
    CHECK(all == 40, "40 facts from a player all reach the host, 8 a datagram");

    /* a lost datagram: what the player doesn't answer for is sent again */
    mp_world_set(&host, MP_W_DOOR, "01_HOUSE/CellarDoor", 1);
    mp_update(&host, NULL, now += 10);      /* sent... */
    pause_ms(5);
    {
        uint8_t junk[600];
        while (recv(a.fd, (char *)junk, sizeof junk, 0) > 0)   /* ...and lost */
            ;
    }
    CHECK(!world_has(&a, MP_W_DOOR, "01_HOUSE/CellarDoor", 1), "(the datagram is lost)");
    run(nets, NULL, 2, &now, 8);
    CHECK(world_has(&a, MP_W_DOOR, "01_HOUSE/CellarDoor", 1), "a lost fact is sent again");

    /* last change wins, and a door can close again */
    mp_world_set(&a, MP_W_DOOR, "01_HOUSE/FrontDoor", 0);
    run(nets, NULL, 2, &now, 6);
    CHECK(world_has(&host, MP_W_DOOR, "01_HOUSE/FrontDoor", 0) && world_has(&a, MP_W_DOOR, "01_HOUSE/FrontDoor", 0),
          "a newer change replaces an older one everywhere");

    /* a player who joins late gets the whole table */
    hc = config(MP_JOIN, 39851, "Bob");
    mp_open(&b, &hc, say);
    run(nets, NULL, 3, &now, 20);
    CHECK(b.slot == 2 && world_has(&b, MP_W_DEAD, "01_HOUSE/Police2", 1) && world_has(&b, MP_W_INT, "Global_39", 117) &&
          world_has(&b, MP_W_DOOR, "01_HOUSE/CellarDoor", 1), "a player who joins late gets every fact");
    CHECK(b.world.seq == host.world.seq, "and the same table as the host");
    mp_close(&b);
    mp_close(&a);
    mp_close(&host);
}

/* The host's game stops for longer than the time-out (a long load or a hitch) while a player goes on. The player gives
 * the host up and asks to join again; the host, reading the player's waiting datagrams first, still has it and lets it
 * in to the same slot. Both copies of the table must still meet: the player starts its copy again, and the host must
 * send it from where the player now is, and take the player's changes numbered from 1 again. */
static void test_world_rejoin(void)
{
    static MpNet host, a;
    MpNet *nets[2] = { &host, &a };
    MpState states[2];
    uint32_t now = 1000;
    MpConfig hc = config(MP_HOST, 39861, "Host");
    int i, old_slot;

    states[0] = at(0, 0, now);
    states[1] = at(100, 0, now);
    mp_open(&host, &hc, say);
    hc = config(MP_JOIN, 39861, "Ann");
    mp_open(&a, &hc, say);
    run(nets, states, 2, &now, 10);
    for (i = 0; i < 12; i++) {
        char key[MP_KEY];
        snprintf(key, sizeof key, "01_HOUSE/Door%d", i);
        mp_world_set(&host, MP_W_DOOR, key, 1);
        snprintf(key, sizeof key, "01_HOUSE/Police%d", i);
        mp_world_set(&a, MP_W_DEAD, key, 1);
    }
    run(nets, states, 2, &now, 10);
    CHECK(world_has(&a, MP_W_DOOR, "01_HOUSE/Door11", 1) && world_has(&host, MP_W_DEAD, "01_HOUSE/Police11", 1),
          "(both copies of the table have each side's facts)");
    old_slot = a.slot;

    /* the host's game stands still for 6 seconds; the player's goes on */
    for (i = 0; i < 120; i++) {
        now += MP_STATE_MS;
        states[1].time = now;
        mp_update(&a, &states[1], now);
    }
    pause_ms(10);
    CHECK(a.slot < 0, "(the player gave the host up and asks to join again)");
    run(nets, states, 2, &now, 10);
    CHECK(a.slot == old_slot, "(the host let it in to the same slot)");

    mp_world_set(&host, MP_W_DOOR, "01_HOUSE/HallDoor", 1);
    mp_world_set(&a, MP_W_DEAD, "01_HOUSE/Cultist1", 1);
    run(nets, states, 2, &now, 20);
    CHECK(world_has(&a, MP_W_DOOR, "01_HOUSE/HallDoor", 1), "after the host's hitch, the player gets the host's new facts");
    CHECK(world_has(&a, MP_W_DOOR, "01_HOUSE/Door3", 1) && a.world.seq == host.world.seq,
          "and the whole table again");
    CHECK(world_has(&host, MP_W_DEAD, "01_HOUSE/Cultist1", 1), "and the host gets the player's new facts");
    CHECK(a.mine.count == 0, "and the player's changes are held by the table");
    mp_close(&a);
    mp_close(&host);
}

/* Catch-up for every player: the host goes to a guest too, and with more players each catch-up goes on to the next. */
static void test_catchup_any(void)
{
    MpVec here = { 10, 20, 20 };
    uint32_t now = 9000;
    int i;
    memset(&mpg, 0, sizeof mpg);
    mpg.ops = (MpGameOps){ .rd32 = g_rd32, .point = MEM_BASE + MEM_SIZE, .wrf = g_wrf,
                           .teleport = g_teleport, .teleport_player = g_teleport_player, .catchup_pressed = g_catchup_key };
    mpg.net.cfg = config(MP_HOST, 39859, "Host");
    mpg.net.slot = 0;
    mpg.level_since = 1;
    snprintf(mpg.level_now, sizeof mpg.level_now, "01_HOUSE");
    menu_shown = 0;
    input_paused = 0;
    key_down = 0;
    g_make(0, 1);
    g_wr32(mpg_char(0) + MPG_CHAR_DEATH, 0);
    player_teleports = 0;
    teleports = 0;
    for (i = 1; i <= 2; i++) {
        MpPeer *peer = &mpg.net.peers[i];
        peer->used = 1;
        peer->states = 1;
        peer->came = now;
        peer->s[0].pos = (MpVec){ 1000.0f * (float)i, 250, -600 };
    }
    key_down = 1;
    mpg_progress(mpg_char(0), here, now++);
    CHECK(player_teleports == 1 && last_point[0] == 1000, "the host catches up to the first guest");
    key_down = 0;
    mpg_progress(mpg_char(0), here, now++);
    key_down = 1;
    mpg_progress(mpg_char(0), here, now++);
    CHECK(player_teleports == 2 && last_point[0] == 2000, "and the next press goes on to the next guest");
    key_down = 0;
    mpg_progress(mpg_char(0), here, now++);
    key_down = 1;
    mpg_progress(mpg_char(0), here, now++);
    CHECK(player_teleports == 3 && last_point[0] == 1000, "and round to the first again");
    key_down = 0;
    mpg_progress(mpg_char(0), here, now++);
    mpg.net.peers[1].s[0].vel.z = -400.0f;   /* falling: not a place to go to */
    key_down = 1;
    mpg_progress(mpg_char(0), here, now++);
    CHECK(player_teleports == 4 && last_point[0] == 2000, "a falling player is passed over for one standing");
    key_down = 0;
    mpg_progress(mpg_char(0), here, now++);
    mpg.net.peers[2].came = now - 5000;      /* and a silent one */
    key_down = 1;
    mpg_progress(mpg_char(0), here, now++);
    CHECK(player_teleports == 4, "with nobody to go to, the player isn't moved");
    key_down = 0;
    CHECK(teleports == 0, "catch-up never uses the AI mover");
}

static void test_mods_policy(void)
{
    static MpNet host, modded, stock;
    MpNet *nets[3] = { &host, &modded, &stock };
    MpConfig hc = config(MP_HOST, 39871, "Host"), jc;
    uint32_t now = 1000;
    struct sockaddr_in to;
    mp_socket s;
    uint8_t p[MP_HEADER] = { 'D', 'C', 'M', 'P', MP_VERSION, MSG_PING, 0xFF }, d[128];
    int got, tries, ok = 0;

    hc.allow_mods = 0;
    hc.mode = MP_MODE_DEATHMATCH;
    mp_open(&host, &hc, say);
    /* PONG advertises allow_mods=0 and mode=MP_MODE_DEATHMATCH */
    s = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP);
    memset(&to, 0, sizeof to);
    to.sin_family = AF_INET;
    to.sin_port = htons(39871);
    to.sin_addr.s_addr = htonl(0x7F000001);
    sendto(s, (const char *)p, (int)sizeof p, 0, (struct sockaddr *)&to, sizeof to);
    for (tries = 0; tries < 50 && !ok; tries++) {
        pause_ms(5);
        mp_update(&host, NULL, now += 10);
        while (!ok && (got = try_recv(s, d, sizeof d)) >= 0)
            ok = got == MP_HEADER + 1 + MP_LEVEL + 4 && d[5] == MSG_PONG &&
                 (d[MP_HEADER + 1 + MP_LEVEL + 1] & 1) == 0 &&
                 d[MP_HEADER + 1 + MP_LEVEL + 2] == MP_MODE_DEATHMATCH &&
                 d[MP_HEADER + 1 + MP_LEVEL + 3] == MP_MAX_PLAYERS;
    }
    CHECK(ok, "PONG carries allow_mods=0, mode and max_players");
    mp_close_socket(s);

    jc = config(MP_JOIN, 39871, "Modded");
    jc.mods_active = 1;
    mp_open(&modded, &jc, say);
    jc = config(MP_JOIN, 39871, "Stock");
    jc.mods_active = 0;
    mp_open(&stock, &jc, say);
    run(nets, NULL, 3, &now, 10);
    CHECK(modded.slot < 0 && modded.refused == REFUSE_MODS, "host with mods off refuses a modded client");
    CHECK(stock.slot == 1 && stock.host_allow_mods == 0 && stock.host_mode == MP_MODE_DEATHMATCH,
          "host with mods off accepts an unmodded client and shares mode");
    mp_close(&host);
    mp_close(&modded);
    mp_close(&stock);

    /* host with allow_mods=1 accepts modded clients */
    hc.allow_mods = 1;
    hc.port = 39872;
    mp_open(&host, &hc, say);
    jc = config(MP_JOIN, 39872, "Modded");
    jc.mods_active = 1;
    mp_open(&modded, &jc, say);
    run(nets, NULL, 2, &now, 10);
    CHECK(modded.slot == 1 && modded.host_allow_mods == 1, "host with mods allowed accepts a modded client");
    mp_close(&host);
    mp_close(&modded);
}

static void setup_mode_host(int mode, int score_limit, int time_limit, int lives)
{
    int i;
    memset(&mpg, 0, sizeof mpg);
    mpg.on = 1;
    mpg.ops = (MpGameOps){ .rd32 = g_rd32, .rdf = g_rdf, .wrf = g_wrf, .point = MEM_BASE + MEM_SIZE,
                           .create_model = g_model, .add_character = g_add,
                           .activate = g_activate, .deactivate = g_deactivate, .teleport = g_teleport,
                           .hurt_player = g_hurt, .notice = g_notice };
    mpg.net.cfg = config(MP_HOST, 39875, "Host");
    mpg.net.cfg.mode = mode;
    mpg.net.cfg.score_limit = score_limit;
    mpg.net.cfg.time_limit = time_limit;
    mpg.net.cfg.lives = lives;
    mpg.net.slot = 0;
    mpg.net.peers[0].used = 1;
    snprintf(mpg.net.peers[0].name, MP_NAME, "Host");
    mpg.net.peers[1].used = 1;
    snprintf(mpg.net.peers[1].name, MP_NAME, "Guest");
    mpg.net.peers[1].states = 1;
    mpg.net.peers[1].s[0] = at(500, 0, 2000);
    mpg.net.peers[1].came = 2000;
    mpg.level_since = 1;
    snprintf(mpg.level_now, sizeof mpg.level_now, "01_HOUSE");
    for (i = 0; i < MP_MAX_PLAYERS; i++)
        mpg.remote[i].id = mpg.remote[i].ff_id = -1;
    g_make(0, 1);
    g_wr32(mpg_char(0) + MPG_CHAR_DEATH, MEM_BASE + 0x100);
    g_wr32(MEM_BASE + 0x100, 0);
}

static void test_modes(void)
{
    MpVec origin = { 100, 100, 0 };
    uint32_t now = 2000;

    /* 1. Deathmatch: PvP always hittable, kill reaches score limit and wins */
    setup_mode_host(MP_MODE_DEATHMATCH, 2, 300, 0);
    CHECK(mpg_can_hit(1) == 1, "Deathmatch always allows PvP damage");
    mpg_match_frame(mpg_char(0), origin, now);
    CHECK(mpg_match_get("phase", 0) == 1, "Deathmatch round starts active");
    mpg_match_set("kd/1", (1 << 8) | 1); /* slot 1 killed by slot 0 */
    mpg_match_frame(mpg_char(0), origin, now += 1000);
    CHECK(mpg_match_get("k/0", 0) == 1 && mpg_match_get("s/0", 0) == 1, "Deathmatch counts kills");
    mpg_match_set("kd/1", (2 << 8) | 1);
    mpg_match_frame(mpg_char(0), origin, now += 1000);
    CHECK(mpg_match_get("phase", 0) == 2 && mpg_match_get("win", 0) == 1, "Deathmatch ends when score limit is reached");
    CHECK(strstr(mpg.hud, "Host wins!") != NULL, "Deathmatch HUD announces the winner");

    /* 2. Team Deathmatch: enemy team hittable, teammate protected when FF off, team score wins */
    setup_mode_host(MP_MODE_TDM, 1, 300, 0);
    mpg.net.peers[2].used = 1;
    mpg.net.cfg.friendly_fire = 0;
    CHECK(mpg_can_hit(1) == 1 && mpg_can_hit(2) == 0, "TDM allows hitting enemies and protects teammates when FF is off");
    mpg_match_frame(mpg_char(0), origin, now = 2000);
    mpg_match_set("kd/1", (1 << 8) | 1);
    mpg_match_frame(mpg_char(0), origin, now += 1000);
    CHECK(mpg_match_get("ts/1", 0) == 1 && mpg_match_get("win", 0) == 101, "TDM scores for Team 1 and wins at limit");

    /* 3. Elimination: losing all lives eliminates player and awards win to survivor */
    setup_mode_host(MP_MODE_ELIMINATION, 0, 300, 2);
    mpg_match_frame(mpg_char(0), origin, now = 2000);
    mpg_match_set("kd/1", (1 << 8) | 1);
    mpg_match_frame(mpg_char(0), origin, now += 1000);
    CHECK(mpg_match_get("l/1", 0) == 1 && mpg_match_get("phase", 0) == 1, "Elimination decrements lives");
    mpg_match_set("kd/1", (2 << 8) | 1);
    mpg_match_frame(mpg_char(0), origin, now += 1000);
    CHECK(mpg_match_get("l/1", 0) == 0 && mpg_match_get("win", 0) == 1, "Elimination ends when one player remains");

    /* 4. Relic Keeper: standing at center picks up relic and scores over time */
    setup_mode_host(MP_MODE_RELIC_KEEPER, 2, 300, 0);
    mpg_match_frame(mpg_char(0), origin, now = 2000);
    mpg_match_frame(mpg_char(0), origin, now += 1000);
    CHECK(mpg_match_get("relic/0", 0) == 1, "Relic Keeper picks up relic at center");
    mpg_match_frame(mpg_char(0), origin, now += 1000);
    mpg_match_frame(mpg_char(0), origin, now += 1000);
    CHECK(mpg_match_get("win", 0) == 1, "Relic Keeper wins when score limit is reached");

    /* 5. Relic Hunt: Team 1 picks up Team 2 relic at base 2 and scores at base 1 */
    setup_mode_host(MP_MODE_RELIC_HUNT, 1, 300, 0);
    mpg_match_frame(mpg_char(0), origin, now = 2000);
    mpg_match_frame(mpg_char(0), mpg_anchor(2), now += 1000);
    CHECK(mpg_match_get("relic/2", 0) == 1, "Relic Hunt picks up opposing relic");
    mpg_match_frame(mpg_char(0), mpg_anchor(1), now += 1000);
    CHECK(mpg_match_get("ts/1", 0) == 1 && mpg_match_get("win", 0) == 101, "Relic Hunt captures at home base");

    /* 6. Zones: standing in zone A captures and scores */
    setup_mode_host(MP_MODE_ZONES, 2, 300, 0);
    mpg_match_frame(mpg_char(0), origin, now = 2000);
    mpg_match_frame(mpg_char(0), origin, now += 1000);
    CHECK(mpg_match_get("zone/0", 0) == 1 && mpg_match_get("ts/1", 0) >= 1, "Zones captures and ticks score");

    /* 7. Contagion: killing last human infects them and Deep Ones win */
    setup_mode_host(MP_MODE_CONTAGION, 0, 180, 0);
    mpg_match_frame(mpg_char(0), origin, now = 2000);
    mpg_match_set("kd/0", (1 << 8) | 2);
    mpg_match_frame(mpg_char(0), origin, now += 1000);
    CHECK(mpg_match_get("inf/0", 0) == 1 && mpg_match_get("win", 0) == 104, "Contagion infects humans and Deep Ones win");

    /* 8. Hunted: killing the marked player passes the mark */
    setup_mode_host(MP_MODE_HUNTED, 60, 300, 0);
    mpg_match_frame(mpg_char(0), origin, now = 2000);
    CHECK(mpg_match_get("hunted", 0) == 1, "Hunted starts with slot 0 marked");
    mpg_match_set("kd/0", (1 << 8) | 2);
    mpg_match_frame(mpg_char(0), origin, now += 1000);
    CHECK(mpg_match_get("hunted", 0) == 2, "Hunted passes the mark to the killer");

    /* 9. Tribute: kill drops gold and collecting it scores */
    setup_mode_host(MP_MODE_TRIBUTE, 1, 300, 0);
    mpg_match_frame(mpg_char(0), origin, now = 2000);
    mpg_match_set("kd/1", (1 << 8) | 1);
    mpg_match_frame(mpg_char(0), origin, now += 1000);
    CHECK(mpg_match_get("trib/n", 0) == 1, "Tribute drops a gold token on kill");
    mpg_match_frame(mpg_char(0), (MpVec){ 500, 0, 0 }, now += 1000);
    CHECK(mpg_match_get("s/0", 0) == 1 && mpg_match_get("win", 0) == 1, "Tribute awards score when collected");

    /* 10. Bloodthirst: drains health over time unless recently landed a hit */
    setup_mode_host(MP_MODE_BLOODTHIRST, 10, 300, 0);
    hurts = 0;
    mpg_match_frame(mpg_char(0), origin, now = 2000);
    mpg_match_frame(mpg_char(0), origin, now += 1000);
    mpg_match_frame(mpg_char(0), origin, now += 2000);
    CHECK(hurts >= 1, "Bloodthirst drains health while active");

    /* 11. Raid: attacker captures objective A after 5s hold (defender is away) */
    setup_mode_host(MP_MODE_RAID, 3, 300, 0);
    mpg.net.peers[1].s[0] = at(-900, -900, 2000);
    mpg_match_frame(mpg_char(0), origin, now = 2000);
    {
        int s;
        for (s = 0; s < 5; s++)
            mpg_match_frame(mpg_char(0), mpg_anchor(1), now += 1000);
    }
    CHECK(mpg_match_get("raid/obj", 0) == 1 && mpg_match_get("ts/1", 0) == 1, "Raid captures objective A and advances");

    /* 12. Escape from Innsmouth: empty HUD while roaming, extracts after 5s at exit */
    setup_mode_host(MP_MODE_ESCAPE, 0, 900, 1);
    mpg_match_frame(mpg_char(0), origin, now = 2000);
    CHECK(mpg.hud[0] == 0, "Escape from Innsmouth keeps HUD empty while roaming");
    mpg_match_frame(mpg_char(0), mpg_anchor(1), now += 1000);
    CHECK(mpg.extract_since != 0 && strstr(mpg.hud, "Extracting") != NULL, "Escape shows extraction countdown at exit");
    mpg_match_frame(mpg_char(0), mpg_anchor(1), now += 5500);
    CHECK(mpg.escape_extracted == 1 && mpg_match_get("ext/0", 0) == 1, "Escape completes extraction after 5 seconds");

    /* 13. #186 jumping flag skips vertical floor teleport */
    setup_mode_host(MP_MODE_COOP, 0, 0, 0);
    mpg.remote[1].id = 42;
    g_make(1, 42);
    g_set_pos(1, 100, 100);
    teleports = 0;
    {
        MpState js = at(100, 100, 5000);
        js.pos.z = 500;
        js.flags = MP_JUMPING;
        mpg_drive(1, &js, 5000);
        CHECK(teleports == 0, "jumping flag prevents mid-air vertical floor teleport (#186)");
    }
}

static void test_beacon(void)
{
    MpBeacon b;
    MpNet n;
    char text[256];
    int k;

    CHECK(mp_beacon_parse("DCOTELAN1|12|39741|2|8|deathmatch|02_STREETS_ONE|Ann|0|Night Arena", &b),
          "parses a valid 10-field LAN beacon");
    CHECK(b.version == 12 && b.port == 39741 && b.players == 2 && b.max_players == 8 &&
          !strcmp(b.mode, "deathmatch") && !strcmp(b.level, "02_STREETS_ONE") &&
          !strcmp(b.host, "Ann") && b.password == 0 && !strcmp(b.name, "Night Arena"),
          "extracts every field from a 10-field LAN beacon");

    CHECK(mp_beacon_parse("DCOTELAN1|12|39741|1|8|coop|01_HOUSE|Bo|1", &b),
          "parses a valid 9-field LAN beacon without room name");
    CHECK(b.password == 1 && b.name[0] == 0, "sets password flag and leaves empty room name");

    memset(&n, 0, sizeof n);
    n.cfg.role = MP_HOST;
    n.cfg.port = MP_PORT;
    n.cfg.mode = MP_MODE_TDM;
    snprintf(n.cfg.name, sizeof n.cfg.name, "Corey");
    snprintf(n.cfg.level, sizeof n.cfg.level, "06_REFINERY");
    snprintf(n.cfg.server_name, sizeof n.cfg.server_name, "Harbor Fight");
    n.peers[0].used = 1;
    k = mp_beacon_text(&n, text, sizeof text);
    CHECK(k > 0 && (size_t)k < sizeof text && mp_beacon_parse(text, &b),
          "mp_beacon_text round-trips through mp_beacon_parse");
    CHECK(b.version == MP_VERSION && b.port == MP_PORT && !strcmp(b.mode, "tdm") &&
          !strcmp(b.level, "06_REFINERY") && !strcmp(b.host, "Corey") && !strcmp(b.name, "Harbor Fight"),
          "round-tripped LAN beacon keeps host fields");

    CHECK(!mp_beacon_parse("PSYNET1|12|39741|1|8|coop|01_HOUSE|Ann|0|Room", &b), "rejects wrong beacon prefix");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|39741|1|8|coop|01_HOUSE|Ann", &b), "rejects too few fields");
    CHECK(!mp_beacon_parse("DCOTELAN1|xx|39741|1|8|coop|01_HOUSE|Ann|0|Room", &b), "rejects non-numeric version");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|0|1|8|coop|01_HOUSE|Ann|0|Room", &b), "rejects port 0");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|65536|1|8|coop|01_HOUSE|Ann|0|Room", &b), "rejects port > 65535");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|39741|1|0|coop|01_HOUSE|Ann|0|Room", &b), "rejects max_players 0");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|39741|9|8|coop|01_HOUSE|Ann|0|Room", &b), "rejects players > max_players");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|39741|1|8|coop|01_HOUSE||0|Room", &b), "rejects empty host name");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|39741|1|8|coop|01_HOUSE|Ann|2|Room", &b), "rejects bad password flag");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|39741|1|8|mode_name_that_is_way_too_long_here|01_HOUSE|Ann|0|Room", &b),
          "rejects overlong mode");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|39741|1|8|coop|level_name_that_is_way_too_long_here|Ann|0|Room", &b),
          "rejects overlong level");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|39741|1|8|coop|01_HOUSE|host_name_that_is_way_too_long_here|0|Room", &b),
          "rejects overlong host name");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|39741|1|8|coop|01_HOUSE|Ann|0|this_room_name_is_far_longer_than_forty_eight_characters", &b),
          "rejects overlong room name");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|39741|1|8|coop|01_HOUSE|Ann\n|0|Room", &b), "rejects newline control char");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|39741|1|8|coop|01_HOUSE|Ann|0|Room\x01", &b), "rejects low control char");
    CHECK(!mp_beacon_parse("DCOTELAN1|12|39741|1|8|coop|01_HOUSE|Ann|0|Room\x7f", &b), "rejects DEL control char");
}

static int test_coop_diff_set;
static char test_coop_started_level[64];
static uint32_t test_coop_rd32(uint32_t a) { (void)a; return 0; }
static void test_coop_set_diff(int d) { test_coop_diff_set = d; }
static void test_coop_start_level(const char *lv) { snprintf(test_coop_started_level, sizeof test_coop_started_level, "%s", lv ? lv : ""); }

static void test_coop_save_lifecycle(void)
{
    MpGameOps ops = { 0 };
    MpConfig cfg;
    char why[128], slot_path[256];
    FILE *f;
    int32_t v = 0;
    test_coop_diff_set = 0;
    test_coop_started_level[0] = 0;
    ops.rd32 = test_coop_rd32;
    ops.set_difficulty = test_coop_set_diff;
    ops.start_level = test_coop_start_level;
    remove("dcote_test_coop_slot_3.save");
    remove("dcote_test_session.ini");
    mp_coop_slot_path(".", 3, slot_path, sizeof slot_path);
    remove(slot_path);

    /* 1. Start a host co-op session with slot 3, set a fact + transient fact, save on mpg_end */
    f = fopen("dcote_test_session.ini", "wb");
    CHECK(f != NULL, "create temp session file");
    fprintf(f, "role=host\nport=39791\nname=Host\nlevel=01_HOUSE\nmode=coop\ndifficulty=3\nfriendly_fire=1\ncoop_enemies=1\ncoop_slot=3\ncreated=%lld\n", (long long)time(NULL));
    fclose(f);
    CHECK(mpg_read_session("dcote_test_session.ini", &cfg, why, sizeof why) == 1, "read session with coop_slot=3");
    CHECK(mpg_begin(&ops, &cfg) == 1, "begin host co-op session");
    snprintf(mpg.status_path, sizeof mpg.status_path, "dcote_test_status.txt");
    mpg_menu_ready();
    CHECK(mpg.coop_slot == 3 && mpg.coop_loaded == 1, "coop_slot=3 loaded lazily on menu ready");
    mp_world_set(&mpg.net, MP_W_INT, "TEST_PERSIST", 42);
    mp_world_set(&mpg.net, MP_W_LEVEL, "02_STREETS_ONE", 1);
    mpg_notice("Test notice");
    CHECK(strcmp(mpg.overlay.hud[0], "Test notice") == 0, "mpg_notice mirrors into overlay HUD");
    CHECK(mpg.overlay.feed_count >= 1, "mpg_notice pushes into overlay feed");
    mpg_end();

    /* 2. Resume slot 3 in a fresh session with different launcher defaults */
    f = fopen("dcote_test_session.ini", "wb");
    CHECK(f != NULL, "create second temp session file");
    fprintf(f, "role=host\nport=39792\nname=Host\nlevel=02_STREETS_ONE\nmode=coop\ndifficulty=1\nfriendly_fire=0\ncoop_enemies=0\ncoop_slot=3\ncreated=%lld\n", (long long)time(NULL));
    fclose(f);
    CHECK(mpg_read_session("dcote_test_session.ini", &cfg, why, sizeof why) == 1, "read resume session");
    CHECK(mpg_begin(&ops, &cfg) == 1, "begin resume session");
    snprintf(mpg.status_path, sizeof mpg.status_path, "dcote_test_status.txt");
    mpg_frame(100);
    CHECK(strcmp(mpg.net.cfg.level, "01_HOUSE") == 0, "resume restores saved level before start_level");
    CHECK(mpg.net.cfg.difficulty == 3 && mpg.net.cfg.friendly_fire == 1 && mpg.net.cfg.coop_enemies == 1, "resume restores host rules");
    CHECK(mp_world_value(&mpg.net, MP_W_INT, "TEST_PERSIST", &v) && v == 42, "resume restores persisted world fact");
    CHECK(!mp_world_value(&mpg.net, MP_W_LEVEL, "02_STREETS_ONE", &v), "resume skips transient MP_W_LEVEL");
    mpg_menu_ready();
    CHECK(test_coop_diff_set == 3, "resume applies restored difficulty to engine");
    CHECK(strcmp(test_coop_started_level, "01_HOUSE") == 0, "resume starts restored level");
    /* Verify post-transition checkpoint saves the new level name */
    snprintf(mpg.level_next, sizeof mpg.level_next, "02_STREETS_ONE");
    mpg.level_files++;
    mpg_level_begins();
    { MpCoopSaveData snap; CHECK(mp_coop_save_load(&snap, slot_path) && strcmp(snap.level, "02_STREETS_ONE") == 0, "level_begins saves new level name"); }
    mpg_end();
    /* 3. Verify invalid level name and semantically invalid facts are skipped on load */
    {
        MpCoopSaveData bad;
        mp_coop_save_init(&bad, 3, "NOT_A_LEVEL");
        mp_coop_save_set_fact(&bad, MP_W_LOCK, "BAD_LOCK", 99);
        mp_coop_save_set_fact(&bad, MP_W_ITEM, "BAD_ITEM", 2);
        mp_coop_save_set_fact(&bad, 99, "BAD_TYPE", 1);
        mp_coop_save_set_fact(&bad, MP_W_INT, "GOOD_FACT", 7);
        CHECK(mp_coop_save_write(&bad, slot_path) == 1, "write malformed test save");
    }
    f = fopen("dcote_test_session.ini", "wb");
    CHECK(f != NULL, "create third temp session file");
    fprintf(f, "role=host\nport=39793\nname=Host\nlevel=01_HOUSE\nmode=coop\ndifficulty=2\ncoop_slot=3\ncreated=%lld\n", (long long)time(NULL));
    fclose(f);
    CHECK(mpg_read_session("dcote_test_session.ini", &cfg, why, sizeof why) == 1, "read validation session");
    CHECK(mpg_begin(&ops, &cfg) == 1, "begin validation session");
    snprintf(mpg.status_path, sizeof mpg.status_path, "dcote_test_status.txt");
    mpg_frame(100);
    CHECK(strcmp(mpg.net.cfg.level, "01_HOUSE") == 0, "invalid saved level name is rejected");
    CHECK(!mp_world_value(&mpg.net, MP_W_LOCK, "BAD_LOCK", &v), "invalid MP_W_LOCK value skipped");
    CHECK(!mp_world_value(&mpg.net, MP_W_ITEM, "BAD_ITEM", &v), "invalid MP_W_ITEM value skipped");
    CHECK(!mp_world_value(&mpg.net, 99, "BAD_TYPE", &v), "out-of-range fact type skipped");
    CHECK(mp_world_value(&mpg.net, MP_W_INT, "GOOD_FACT", &v) && v == 7, "valid fact still restored");
    mpg_end();
    remove(slot_path);
    remove("dcote_test_status.txt");
}

static int test_rule_diff_seen;
static void test_rule_set_difficulty(int level) { test_rule_diff_seen = level; }

static void test_live_rule_sync(void)
{
    static MpNet host, join;
    MpNet *nets[2] = { &host, &join };
    MpGameOps ops;
    MpConfig hc = config(MP_HOST, 39794, "Host");
    MpConfig jc = config(MP_JOIN, 39794, "Join");
    uint32_t now = 2000;
    int32_t v = 0;

    memset(&ops, 0, sizeof ops);
    ops.rd32 = test_coop_rd32;
    ops.set_difficulty = test_rule_set_difficulty;
    test_rule_diff_seen = 0;

    /* 1. Host helper checks */
    CHECK(mpg_begin(&ops, &hc) == 1, "live rules: host begins");
    CHECK(mpg_rule_set_difficulty(4) == 1 && mpg.net.cfg.difficulty == 4 && test_rule_diff_seen == 4,
          "live rules: host sets difficulty");
    CHECK(mpg_rule_set_difficulty(0) == 0 && mpg_rule_set_difficulty(5) == 0,
          "live rules: out-of-range difficulty rejected");
    CHECK(mpg_rule_set_ff(1) == 1 && mpg.net.cfg.friendly_fire == 1, "live rules: host toggles friendly fire on");
    CHECK(mpg_rule_set_enemies(1) == 1 && mpg.net.cfg.coop_enemies == 1, "live rules: host toggles 2x enemies on");
    mpg_end();

    /* 2. Real UDP propagation using the actual mpg_rule_set_* setters + spoof rejection */
    CHECK(mp_open(&host, &hc, say), "live rules UDP: host opens");
    CHECK(mp_open(&join, &jc, say), "live rules UDP: joiner opens");
    run(nets, NULL, 2, &now, 10);
    CHECK(join.slot == 1, "live rules UDP: joiner connected");

    memset(&mpg, 0, sizeof mpg);
    mpg.on = 1;
    mpg.ops = ops;
    mpg.net = host;
    test_rule_diff_seen = 0;
    CHECK(mpg_rule_set_difficulty(4) == 1 && mpg.net.cfg.difficulty == 4 && test_rule_diff_seen == 4,
          "live rules UDP: host setter sets difficulty");
    CHECK(mpg_rule_set_ff(1) == 1 && mpg.net.cfg.friendly_fire == 1,
          "live rules UDP: host setter sets friendly fire");
    CHECK(mpg_rule_set_enemies(1) == 1 && mpg.net.cfg.coop_enemies == 1,
          "live rules UDP: host setter sets 2x enemies");
    host = mpg.net;
    memset(&mpg, 0, sizeof mpg);
    run(nets, NULL, 2, &now, 10);

    CHECK(mp_world_value(&join, MP_W_MATCH, "rule/diff", &v) && v == 4, "live rules UDP: joiner received rule/diff");
    CHECK(mp_world_value(&join, MP_W_MATCH, "rule/ff", &v) && v == 1, "live rules UDP: joiner received rule/ff");
    CHECK(mp_world_value(&join, MP_W_MATCH, "rule/enemies", &v) && v == 1, "live rules UDP: joiner received rule/enemies");

    /* Apply received rules through mpg_sync_rules_from_world */
    memset(&mpg, 0, sizeof mpg);
    mpg.on = 1;
    mpg.ops = ops;
    mpg.net = join;
    mpg.net.cfg.role = MP_JOIN;
    mpg.net.host_difficulty = 2;
    mpg.net.host_friendly_fire = 0;
    mpg.net.host_coop_enemies = 0;
    mp_ovl_init(&mpg.overlay);
    test_rule_diff_seen = 0;
    CHECK(mpg_rule_set_ff(0) == 0, "live rules UDP: joiner helper cannot change host rules");
    mpg_sync_rules_from_world(now);
    CHECK(mpg.net.host_difficulty == 4 && test_rule_diff_seen == 4, "live rules UDP: joiner applies difficulty update");
    CHECK(mpg.net.host_friendly_fire == 1, "live rules UDP: joiner applies friendly fire update");
    CHECK(mpg.net.host_coop_enemies == 1, "live rules UDP: joiner applies 2x enemies update");
    CHECK(mpg.overlay.feed_count >= 3, "live rules UDP: joiner receives feed notices");
    memset(&mpg, 0, sizeof mpg);

    /* Joiner tries to spoof rule/ff=0 over MSG_WORLD_SET; host must reject it */
    mp_world_set(&join, MP_W_MATCH, "rule/ff", 0);
    run(nets, NULL, 2, &now, 10);
    CHECK(mp_world_value(&host, MP_W_MATCH, "rule/ff", &v) && v == 1,
          "live rules UDP: host rejects spoofed rule/ff from joiner");

    mp_close(&join);
    mp_close(&host);
}

int main(void)
{
    test_session_file();
    test_smoothing();
    test_network();
    test_psynet();
    test_beacon();
    test_mods_policy();
    test_world();
    test_world_rejoin();
    quiet = 1;
    test_bad_datagrams();
    quiet = 0;
    test_game();
    test_world_game();
    test_world_doors();
    test_world_events();
    test_world_commands();
    test_world_globals();
    test_mirror_scripts();
    test_friendly_fire();
    test_coop_enemies();
    test_modes();
    test_catchup();
    test_catchup_any();
    test_join_wait();
    test_level_files();
    test_level_unload();
    test_coop_save_lifecycle();
    test_live_rule_sync();
    printf(fails ? "%d FAILED\n" : "all passed\n", fails);
    return fails != 0;
}
