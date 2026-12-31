/* Unit tests for mp_ban_list.h, mp_coop_save.h, and mp_chat_filter.h. */
#include <assert.h>
#include <stdio.h>
#include <string.h>

#include "../src/multiplayer/mp_ban_list.h"
#include "../src/multiplayer/mp_chat_filter.h"
#include "../src/multiplayer/mp_coop_save.h"

static void test_ban_list(void)
{
    MpBanList list, loaded;
    char reason[128];
    const char *path = "/tmp/dcote_test_bans.txt";

    mp_ban_list_init(&list);
    assert(mp_ban_list_add(&list, "id123", "192.168.1.40", "Mallory") == 1);
    assert(mp_ban_list_add(&list, "", "10.0.0.5", "Alice") == 1);
    assert(mp_ban_list_add(&list, "", "", "Troll") == 1);
    /* Duplicate online entry is deduplicated */
    assert(mp_ban_list_add(&list, "", "", "troll") == 1);
    assert(list.count == 3);

    /* Online matching (empty address): by ID or case-insensitive name */
    assert(mp_ban_list_is_banned(&list, "id123", "Different", "") == 1);
    assert(mp_ban_list_is_banned(&list, "", "TROLL", "") == 1);
    assert(mp_ban_list_is_banned(&list, "", "Bob", "") == 0);

    /* LAN matching (non-empty address): by ID or exact address */
    assert(mp_ban_list_is_banned(&list, "", "Alice", "10.0.0.99") == 0);
    assert(mp_ban_list_is_banned(&list, "", "OtherName", "10.0.0.5") == 1);

    /* Room lock blocks new players only, allows rejoins */
    mp_ban_list_set_lock(&list, 1, "Waiting for friends");
    assert(mp_ban_list_check_join(&list, "", "Newcomer", "10.0.0.20", 0, reason, sizeof(reason)) == 0);
    assert(strstr(reason, "Waiting for friends") != NULL);
    assert(mp_ban_list_check_join(&list, "", "Returning", "10.0.0.20", 1, reason, sizeof(reason)) == 1);
    assert(mp_ban_list_check_join(&list, "", "Other", "10.0.0.5", 1, reason, sizeof(reason)) == 0);

    /* Save / load round-trip */
    assert(mp_ban_list_save(&list, path) == 1);
    mp_ban_list_init(&loaded);
    assert(mp_ban_list_load(&loaded, path) == 1);
    assert(loaded.count == 3);
    assert(mp_ban_list_is_banned(&loaded, "id123", "", "") == 1);
    assert(mp_ban_list_is_banned(&loaded, "", "", "10.0.0.5") == 1);
    assert(mp_ban_list_remove_by_name(&loaded, "TROLL") == 1);
    assert(mp_ban_list_is_banned(&loaded, "", "Troll", "") == 0);
    remove(path);

    /* Corrupt ban file must fail without clearing active bans */
    {
        FILE *cf = fopen(path, "wb");
        assert(cf != NULL);
        fputs("not-a-valid-ban-line\n", cf);
        fclose(cf);
        assert(mp_ban_list_load(&loaded, path) == 0);
        assert(loaded.count == 2);
        assert(mp_ban_list_is_banned(&loaded, "id123", "", "") == 1);
        remove(path);
    }

    mp_ban_list_clear(&loaded);
    assert(loaded.count == 0);
}

static void test_coop_save(void)
{
    MpCoopSaveData save, loaded;
    char path[256];
    const char *bad_path = "/tmp/dcote_test_bad.save";
    FILE *bf;

    assert(mp_coop_slot_path("/tmp", 0, path, sizeof(path)) == 0);
    assert(mp_coop_slot_path("/tmp", 4, path, sizeof(path)) == 0);
    assert(mp_coop_slot_path("/tmp", 2, path, sizeof(path)) == 1);

    mp_coop_save_init(&save, 2, "04_JAIL_BREAK");
    save.saved_at = 1767225600LL;
    save.difficulty = 3;
    save.friendly_fire = 1;
    save.coop_enemies = 1;
    assert(mp_coop_save_add_player(&save, "Corey") == 1);
    assert(mp_coop_save_add_player(&save, "Jack") == 1);
    /* Persistent facts stored */
    assert(mp_coop_save_set_fact(&save, 2, "01_HOUSE/HOUSE_BACKDOOR_01", 1) == 1);
    assert(mp_coop_save_set_fact(&save, 6, "HOUSESTUDYKEY", 1) == 1);
    assert(mp_coop_save_set_fact(&save, 4, "01_HOUSE/ratio", 1065353216) == 1); /* MP_W_FLOAT = 4 must be kept! */
    /* Transient runtime facts skipped */
    assert(mp_coop_save_set_fact(&save, MP_COOP_FACT_HURT, "01_HOUSE/1/0", 25) == 0);
    assert(mp_coop_save_set_fact(&save, MP_COOP_FACT_RAN, "01_HOUSE/Under/Collapse_Stairs.hfs", 1) == 0);
    assert(save.fact_count == 3);
    /* Updating existing fact keeps count stable */
    assert(mp_coop_save_set_fact(&save, 2, "01_HOUSE/HOUSE_BACKDOOR_01", 0) == 1);
    assert(save.fact_count == 3);

    assert(mp_coop_save_write(&save, path) == 1);
    assert(mp_coop_save_load(&loaded, path) == 1);
    assert(loaded.slot == 2);
    assert(loaded.saved_at == 1767225600LL);
    assert(strcmp(loaded.level, "04_JAIL_BREAK") == 0);
    assert(loaded.difficulty == 3);
    assert(loaded.friendly_fire == 1);
    assert(loaded.coop_enemies == 1);
    assert(loaded.player_count == 2);
    assert(strcmp(loaded.players[0], "Corey") == 0);
    assert(strcmp(loaded.players[1], "Jack") == 0);
    assert(loaded.fact_count == 3);
    assert(loaded.facts[0].type == 2 && loaded.facts[0].value == 0);
    assert(loaded.facts[1].type == 6 && strcmp(loaded.facts[1].key, "HOUSESTUDYKEY") == 0);
    assert(loaded.facts[2].type == 4 && loaded.facts[2].value == 1065353216);
    remove(path);

    /* Corrupt header rejected without clearing existing data */
    bf = fopen(bad_path, "wb");
    assert(bf != NULL);
    fputs("BADHEADER\nslot=1\nlevel=01_HOUSE\n", bf);
    fclose(bf);
    assert(mp_coop_save_load(&loaded, bad_path) == 0);
    assert(strcmp(loaded.level, "04_JAIL_BREAK") == 0);
    assert(loaded.fact_count == 3);
    remove(bad_path);

    /* Malformed fact line rejected without clearing existing data */
    bf = fopen(bad_path, "wb");
    assert(bf != NULL);
    fputs(MP_COOP_SAVE_HEADER "\nslot=1\nlevel=01_HOUSE\nfact=badline\n", bf);
    fclose(bf);
    assert(mp_coop_save_load(&loaded, bad_path) == 0);
    assert(strcmp(loaded.level, "04_JAIL_BREAK") == 0);
    assert(loaded.fact_count == 3);
    remove(bad_path);
}

static void test_chat_filter(void)
{
    static const char *const words[] = { "badword", "heck" };
    char buf[128];
    char long_in[200];
    size_t len;

    len = mp_chat_sanitize("  hello\t\tworld\x07!  ", buf, sizeof(buf));
    assert(len == strlen("hello world !"));
    assert(strcmp(buf, "hello world !") == 0);

    /* Clamps to MP_CHAT_MAX (96) */
    memset(long_in, 'a', sizeof(long_in) - 1);
    long_in[sizeof(long_in) - 1] = 0;
    len = mp_chat_sanitize(long_in, buf, sizeof(buf));
    assert(len == MP_CHAT_MAX);
    assert(buf[MP_CHAT_MAX] == 0);

    /* Whole-word matching only */
    assert(mp_chat_contains_blocked("what the heck!", words, 2) == 1);
    assert(mp_chat_contains_blocked("check this out", words, 2) == 0);
    assert(mp_chat_contains_blocked("BaDwOrD", words, 2) == 1);

    strcpy(buf, "Check this HECK and badword.");
    assert(mp_chat_mask_blocked(buf, words, 2) == 2);
    assert(strcmp(buf, "Check this **** and *******.") == 0);
}

int main(void)
{
    test_ban_list();
    test_coop_save();
    test_chat_filter();
    puts("mp_helpers_test: all passed");
    return 0;
}
