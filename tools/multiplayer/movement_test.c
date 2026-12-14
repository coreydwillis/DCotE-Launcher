#include "movement.c"

static Position local_input;
static int proxy_actor, applied, stock_calls, failures;
static int game_object, menu_object, initialized, level_requests;

static void *test_game(void)
{
    return &game_object;
}

static void __fastcall record_menu(void *menu, void *unused)
{
    (void)unused;
    if (menu != &menu_object) failures++;
    initialized++;
}

static void __fastcall record_level(void *game, void *unused, const char *level, int difficulty)
{
    (void)unused;
    if (game != &game_object || initialized != 1 || strcmp(level, "01_HOUSE") || difficulty != 0)
        failures++;
    level_requests++;
}

static Position test_input(int player_seat, uint32_t sequence)
{
    Position position = { 10.0f, 20.0f, 10.0f };
    if (player_seat == 1)
        position.x += (float)(sequence < 30 ? sequence : 30);
    else
        position.y += (float)(sequence < 30 ? sequence : 30);
    return position;
}

static void __fastcall record_proxy(void *actor, void *unused, const Position *point)
{
    Position expected;
    (void)unused;
    if (actor != &proxy_actor) failures++;
    if (point->z == 0.0f) {
        stock_calls++;
        return;
    }
    expected = test_input(3 - seat, link.remote_sequence);
    if (point->x != expected.x || point->y != expected.y || point->z != expected.z)
        failures++;
    applied++;
}

int main(int argc, char **argv)
{
    const Position marker = { PROXY_MARKER, PROXY_MARKER + 1, PROXY_MARKER + 2 };
    const Position ordinary = { 0 };
    int i;

    if (argc != 2 || strlen(argv[1]) != 1 || (argv[1][0] != '1' && argv[1][0] != '2'))
        return 2;
    if (mp_configure(&link, argv[1], getenv("DCOTE_MP_ADDRESS"), getenv("DCOTE_MP_CODE")) != 1)
        return 2;
    seat = link.seat;
    get_game = test_game;
    initialize_menu = record_menu;
    start_level = record_level;
    teleport = record_proxy;
    player = &local_input;
    trace = tmpfile();
    if (!trace || !mp_open(&link)) {
        fprintf(stderr, "Seat %d could not initialize the test.\n", seat);
        return 2;
    }
    enter_test_map(&menu_object, NULL);
    enter_test_map(&menu_object, NULL);
    if (failures || initialized != 2 || level_requests != 1) {
        fprintf(stderr, "Seat %d did not request 01 House exactly once after normal menu initialization.\n", seat);
        return 1;
    }
    update_proxy(&proxy_actor, NULL, &ordinary);
    for (i = 0; i < 100; i++) {
        Position expected = test_input(seat, link.next_sequence + 1);
        local_input = expected;
        update_proxy(&proxy_actor, NULL, &marker);
        if (memcmp(&expected, &local_input, sizeof(expected)) != 0)
            failures++;
        Sleep(15);
    }
    mp_close(&link);
    fclose(trace);
    if (failures || stock_calls != 1 || applied < 20) {
        fprintf(stderr, "Seat %d had %d errors, %d remote moves, and %d stock teleports.\n",
                seat, failures, applied, stock_calls);
        return 1;
    }
    printf("PASS seat %d requested 01 House once and received %d independent remote positions. Local input and stock teleport were preserved.\n",
           seat, applied);
    return 0;
}
