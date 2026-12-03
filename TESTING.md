# Testing Crew Expendable

These are our own automated checks in the game (a self-test driver that only exists in Debug builds), plus hand play only where a row says so. Every run was with **one player**, the host. Multiplayer hasn't been played by people yet. How a run works is in the [README](README.md#testing).

## Summary

| Date | Version | Other mods installed | Result |
|---|---|---|---|
| 2026-11-28 | 0.1.0, while being built | None (only LethalLib), or MoreCompany and Suit Tailor; Titan | 7 runs: 23/23, 15/18, 27/27, 40/41, 57/57, 48/50, 66/66. Fixed on the way: a kind of body made of loose pieces vanished (that kind was removed), letters couldn't be used twice (new items need a battery by default), and the test once grabbed a ladder instead of a body |
| 2026-11-28 | 0.1.0 | Mirage 1.29.1 (with its dependencies), MoreCompany, Suit Tailor; Titan | 65/66: a second body was raised at Mirage's limit on mimics. Fixed, then 72/72, and 77/77 with the Mirage settings |
| 2026-11-28 | 0.1.0 | Remnants 1.4.4, MoreCompany, Suit Tailor; Titan | 72/73. Every Remnants check passed (all 9 mixes of settings, letters, a pretend sale, raising). The failure was the order of the test's own steps; that was fixed but not run again |
| 2026-11-28 | 0.1.0 | Company R&D 0.5.2, MoreCompany, Suit Tailor; Titan | 81/81, then 83/83 after a change to how gear is chosen |
| 2026-11-28 | 0.1.0 | A copy of a whole modpack (171 plugins); Experimentation | 60/63. Found two real bugs: GeneralImprovements counted the bodies in the scrap total, and MoreCompany holster cosmetics caused physics errors on falling bodies. Both fixed, then 63/64. The one failure left: 7 UsualScrap items weren't in the game's item list, so they're skipped |
| 2026-11-29 | 0.1.1 | Without Mirage | 67/67 twice. The size of a letter in the game showed it was standing on its edge; fixed, then 68/68 with a check that every letter lies flat |
| 2026-12-01 | 0.1.2 | LethalConfig, Coroner, Company R&D 0.5.4, Pegasus in a Jar 0.1.1, Collider Fix 0.1.1, Firing & Team Wipe Patcher 0.1.1 | Smoke test: 6 of 6 steps, 0 errors, 0 exceptions. All 98 Crew Expendable settings were registered with LethalConfig. The full self-test wasn't run again |

## Every test run (24)

| Date | Mod version | Game | Players | Other mods installed | What was done | Result |
|---|---|---|---|---|---|---|
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | MoreCompany, Suit Tailor | Self-test on Experimentation: bodies, looks, gear, charge | 23/23. Pictures showed bodies away from their grab point; fixed |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | None (LethalLib only) | Self-test on Titan | 15/18: a body made of loose pieces vanished; that kind was removed |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | MoreCompany, Suit Tailor | Self-test on Titan, then measuring the interiors of 5 moons | 27/27 |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | MoreCompany, Suit Tailor | Self-test on Titan, with letters and lore | 40/41: a letter couldn't be used twice (new items need a battery by default); fixed |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | MoreCompany, Suit Tailor | Self-test on Titan, with mimics raising bodies | 57/57 |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | MoreCompany, Suit Tailor | Self-test on Titan, with the `LETTERS` terminal page | 48/50: the test grabbed a ladder instead of a body, so the terminal checks were skipped; test fixed |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | MoreCompany, Suit Tailor | Self-test on Titan, terminal letters and a pretend Mirage | 66/66 |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | Mirage 1.29.1 and what it needs, MaskFixes, MaskedInvisFix, MoreCompany, Suit Tailor | Self-test on Titan with the real Mirage | 65/66: a second body was raised at Mirage's limit on mimics; fixed |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | Same as above | Self-test on Titan with the real Mirage | 72/72 |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | Remnants 1.4.4, MoreCompany, Suit Tailor | Self-test on Titan with the Remnants settings | 72/73: every Remnants check passed; the failure was the test's own order (fixed, not run again) |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | Mirage 1.29.1 and the others above | Self-test on Titan with the Mirage settings | Stopped for low memory after landing, before any Mirage checks: no result |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | Same as above | Self-test on Titan with the Mirage settings | 77/77 |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | Company R&D 0.5.2, MoreCompany, Suit Tailor | Self-test on Titan with Company R&D's gear | 81/81 |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | Same as above | Self-test on Titan, after a change to how gear is chosen | 83/83 |
| 2026-11-28 | 0.1.0 (in development) | v81 | 1 | A copy of a whole modpack (171 plugins) | Self-test on Experimentation | 60/63: GeneralImprovements counted bodies in the scrap total, MoreCompany holster cosmetics caused physics errors, 7 UsualScrap items missing from the item list. The first two were fixed |
| 2026-11-28 | 0.1.0 | v81 | 1 | Same as above | Self-test on Experimentation, the release build | 63/64: only the 7 UsualScrap items, which are skipped |
| 2026-11-29 | 0.1.1 (before the version number changed) | v81 | 1 | Without Mirage (the rest not recorded) | Self-test, with pictures | 67/67 |
| 2026-11-29 | 0.1.1 (before the version number changed) | v81 | 1 | Without Mirage (the rest not recorded) | Self-test, to retake the letter picture | 67/67. A letter's size showed it standing on its edge; fixed |
| 2026-11-29 | 0.1.1 (before the version number changed) | v81 | 1 | Without Mirage (the rest not recorded) | Self-test, with a check that every letter lies flat | 68/68 |
| 2026-12-01 | 0.1.2 | v81 | 1 | LethalConfig, Coroner, Company R&D 0.5.4, Pegasus in a Jar 0.1.1, Collider Fix 0.1.1, Firing & Team Wipe Patcher 0.1.1 | Smoke test: menu, new save, land on Experimentation, die, take off, back in orbit; LethalConfig settings | 6/6 steps, 0 errors, 0 exceptions; 98 settings registered with LethalConfig |
| 2026-12-03 | 0.1.3 | v81 | 2 (two copies on one PC, LAN, automated) | Company R&D 0.5.5, Pegasus in a Jar 0.1.2, Collider Fix 0.1.2, Suit Tailor 0.2.1, LazyMoons 0.1.0, MoreCompany | Two-client LAN smoke test with all six of our mods | Pass, 0 host/client differences. 5 MoreCompany "Failed to find transform" errors on each side; fixed in 0.1.4 |
| 2026-12-03 | 0.1.4 (in development) | v81 | 1 | MoreCompany, Suit Tailor | Self-test on Experimentation, cosmetics fix (bones found before cosmetics go on) | 68/69 and 74/75: carrying checks failed (cosmetic physics joined the body's parts); fixed. 0 transform errors |
| 2026-12-03 | 0.1.4 (in development) | v81 | 1 | MoreCompany, Suit Tailor | Same, without the fix (baseline) | 75/75, 15 transform errors |
| 2026-12-03 | 0.1.4 | v81 | 1 | MoreCompany, Suit Tailor | Self-test twice, with cosmetics' own physics removed | 75/75 both times, 0 transform errors |
| 2026-12-03 | 0.1.4 | v81 | 1 | ModelReplacementAPI 2.4.20, TsuShi Bobby_Bearhug 0.1.0, More Suits 1.5.4 (`selftest.sh CE-MRAPI mrapi`) | Self-test with the new `ModelReplacerSuits` checks: the model-replacer suit (bobby_suit) is found, an ordinary suit isn't; off, none of 400 bodies wears it; on, some do | First 69/70 (ModelReplacementAPI's plugin object is gone by then, so its list wasn't found); fixed to find its class by name, then 72/72 |
