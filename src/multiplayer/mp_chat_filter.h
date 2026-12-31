/* MIT License - Copyright (c) 2026 Corey Willis
 * Clean-room chat message sanitizer and case-insensitive whole-word filter for DCotE multiplayer. */
#ifndef DCOTE_MP_CHAT_FILTER_H
#define DCOTE_MP_CHAT_FILTER_H

#include <ctype.h>
#include <stddef.h>
#include <string.h>

#define MP_CHAT_MAX 96

static int mp_chat_is_word_char(unsigned char c)
{
    return isalnum(c) != 0;
}

/* Sanitizes a chat line: replaces control characters with spaces, collapses runs of spaces,
 * trims leading/trailing whitespace, and clamps to MP_CHAT_MAX bytes (null-terminated). */
static size_t mp_chat_sanitize(const char *src, char *dst, size_t dst_cap)
{
    size_t out = 0;
    int pending_space = 0;
    const unsigned char *p = (const unsigned char *)src;
    if (!dst || dst_cap == 0)
        return 0;
    dst[0] = 0;
    if (!p)
        return 0;
    if (dst_cap > MP_CHAT_MAX + 1)
        dst_cap = MP_CHAT_MAX + 1;
    while (*p && out + 1 < dst_cap) {
        unsigned char c = *p++;
        if (c < 0x20 || c == 0x7F || isspace(c)) {
            if (out > 0)
                pending_space = 1;
            continue;
        }
        if (pending_space) {
            if (out + 2 >= dst_cap)
                break;
            dst[out++] = ' ';
            pending_space = 0;
        }
        dst[out++] = (char)c;
    }
    dst[out] = 0;
    return out;
}

/* Case-insensitive whole-word check against a list of blocked words.
 * Returns 1 if any blocked word appears as a standalone word in text. */
static int mp_chat_contains_blocked(const char *text, const char *const *words, int word_count)
{
    size_t n;
    int w;
    if (!text || !words || word_count <= 0)
        return 0;
    n = strlen(text);
    for (w = 0; w < word_count; w++) {
        size_t wlen, i;
        if (!words[w] || !words[w][0])
            continue;
        wlen = strlen(words[w]);
        if (wlen > n)
            continue;
        for (i = 0; i + wlen <= n; i++) {
            size_t j;
            int left_ok = (i == 0) || !mp_chat_is_word_char((unsigned char)text[i - 1]);
            int right_ok = (i + wlen == n) || !mp_chat_is_word_char((unsigned char)text[i + wlen]);
            if (!left_ok || !right_ok)
                continue;
            for (j = 0; j < wlen; j++) {
                if (tolower((unsigned char)text[i + j]) != tolower((unsigned char)words[w][j]))
                    break;
            }
            if (j == wlen)
                return 1;
        }
    }
    return 0;
}

/* Masks whole-word matches in-place with '*' and returns the number of masked words. */
static int mp_chat_mask_blocked(char *text, const char *const *words, int word_count)
{
    size_t n;
    int w, masked = 0;
    if (!text || !words || word_count <= 0)
        return 0;
    n = strlen(text);
    for (w = 0; w < word_count; w++) {
        size_t wlen, i;
        if (!words[w] || !words[w][0])
            continue;
        wlen = strlen(words[w]);
        if (wlen > n)
            continue;
        for (i = 0; i + wlen <= n; i++) {
            size_t j;
            int left_ok = (i == 0) || !mp_chat_is_word_char((unsigned char)text[i - 1]);
            int right_ok = (i + wlen == n) || !mp_chat_is_word_char((unsigned char)text[i + wlen]);
            if (!left_ok || !right_ok)
                continue;
            for (j = 0; j < wlen; j++) {
                if (tolower((unsigned char)text[i + j]) != tolower((unsigned char)words[w][j]))
                    break;
            }
            if (j == wlen) {
                memset(text + i, '*', wlen);
                masked++;
                i += wlen - 1;
            }
        }
    }
    return masked;
}

#endif /* DCOTE_MP_CHAT_FILTER_H */
