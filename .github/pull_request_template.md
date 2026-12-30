## Summary

What this changes and why.

Related issue:

## Testing

What you tested, and how. If the change affects the game, include the level or scene.

## Other Systems

For a fix: does the problem also exist on Windows, macOS, and Linux? Link the fix for each one, or say why it applies to one system only.

## Checklist

Leave a box empty if it doesn't apply.

- [ ] `build.ps1` succeeds, or the macOS and Linux tests pass for a change in `platforms/`
- [ ] `tests\e2e.ps1` passes, if the setup or installed files changed
- [ ] New or changed pages work in light and dark mode
- [ ] New or changed texts are updated in every language, and `tests\languages_test.ps1` passes
- [ ] `docs\` and `README.txt` match the change
- [ ] No game files or extracts from them are included
- [ ] Third-party code has a compatible license and is credited in `CREDITS.md` and `THIRD-PARTY.txt`
