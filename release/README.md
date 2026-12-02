# Crew Expendable

![Lethal Company: tested on v81](https://img.shields.io/badge/Lethal%20Company-tested%20on%20v81-b3261e?style=flat-square&labelColor=1d1f24)
[![needs: BepInEx 5](https://img.shields.io/badge/needs-BepInEx%205-b3261e?style=flat-square&labelColor=1d1f24)](https://thunderstore.io/c/lethal-company/p/BepInEx/BepInExPack/)
[![needs: LethalLib](https://img.shields.io/badge/needs-LethalLib-b3261e?style=flat-square&labelColor=1d1f24)](https://thunderstore.io/c/lethal-company/p/Evaisa/LethalLib/)
![who needs it: everyone](https://img.shields.io/badge/who%20needs%20it-everyone-b3261e?style=flat-square&labelColor=1d1f24)
[![licence: GPL-3.0](https://img.shields.io/badge/licence-GPL--3.0-b3261e?style=flat-square&labelColor=1d1f24)](https://github.com/9-7-8/LC_CrewExpendable/blob/HEAD/LICENSE)

**You're not the first crew sent here.** Find the **dead bodies of earlier crews** inside the moons' buildings, along with their gear and the letters they left behind. Bring them home, or leave them for the mimics.

## What you'll find

- **Bodies:** up to 16 on a moon, with more in bigger buildings and on riskier moons. They can wear **any suit**, so one might pass for a crewmate. Some are fresh, and some have already attracted flies. How they died can hint at the monsters that live there. Carry them back and sell them.
- **Their gear:** up to 4 items by each body, from the store (modded items too), plus the shotgun, shells, kitchen knife and some items from other mods. Expensive gear is rarer. Batteries have 20% charge at most. Further from the main entrance, you'll find more gear, with less charge.
- **Letters on the ground:** half the bodies have one nearby. Each says where the **most valuable scrap** is, or warns about a **dangerous monster that hasn't come out yet**. Letters you've read are saved to the ship's terminal (type `LETTERS`).
- **Letters from their families:** sell a body to the Company, and after the receipt, a family member or friend writes to thank you.
- **Mimics:** a mimic (Masked) that finds a body can **raise it**, even in your ship while it's landed. You have a few seconds to pick up the body, or kill or stun the mimic. At most 3 rise after each landing.
- **Lore:** some letters add to the game's story. The game's mysteries stay unsolved, so anything the game doesn't say is a worker's guess or this mod's own idea. You can turn it all off, or only parts of it.

Bodies and gear are separate from the moon's scrap. They don't use its spawns or count in its scrap totals.

**Warnings are honest:** the monster named is already waiting in a vent, or will be the next one the game picks to come inside. No extra monsters are added. The game's limits still apply, so it won't come if nothing more can spawn or you leave first.

## Make it yours

Almost everything can be changed, and the host's settings count for everyone:

- how many bodies there are, with separate settings for **each moon, including modded moons**
- how far bodies are from the main entrance and fire exits
- suits, flies and causes of death, including which monsters cause them
- chances, prices and battery charge for gear, and a **blacklist or whitelist**
- whether mimics can raise bodies, how often, how many, and whether they can in the ship
- both kinds of letter, and which kinds of lore to use

**How gear is chosen:** each item gets 1000 / price tickets, rounded down, and at least 1. Items the store doesn't sell use 100 times their average sale value. Items with no price or value can be given a price.

## With other mods

All of these are optional:

| Mod | What happens |
|---|---|
| **MoreCompany** | Bodies can wear its cosmetics |
| **Suit Tailor** (0.2.1 or later) | Bodies can wear its presets and the host's saved suits. Everyone is sent the suit's design, including its name. You can turn off saved suits |
| **Company R&D** (0.5.2 or later) | Its carried gear can be found. By default, that's only gear you've unlocked |
| **Mirage** | Mirage decides how raised bodies look and sound, and nothing is raised if that would go over its limit on mimics. You can change which mod does what |
| **Remnants** (made for 1.4.4) | Choose whose bodies and gear to use, in any mix. Its bodies can also have letters and be raised. These settings can't turn off Remnants' gear if its own `Use legacy spawning` is on |
| **GeneralImprovements** | Bodies are kept out of its scrap total, so they don't lower your grade |
| **Other item mods** | Store items can be found if you use them while carrying them. Some weapons and tools from Boom_Scraps, PremiumScraps, TerrasScrap, ReindogAndFriends, Bozoros, SCP500B and Wesley's enemy variants can be found too, as listed in `ExtraItems`. UsualScrap's are listed as well, but most weren't found in our test and may not appear |

**Everyone playing needs this mod, and should have the same version.**

## Testing

Crew Expendable has only been tested by automatic tests in the game, on Lethal Company v81, on one Windows PC, with **one player** (the host). **Multiplayer hasn't been tested.** Versions 0.1.0 and 0.1.1 went through the full self-test below. 0.1.2 only added LethalConfig support, and was checked with a shorter smoke test.

### How a test run works

1. `sh tools/selftest.sh [profile] [mods|mirage|remnants|rnd|pack|plain] [moon]` copies the current build into a test profile in the mod manager and starts the game through Steam with `--ce-selftest`. It won't start if the game is already open, or with less than 5.5 GB of memory free.
2. The mod's own test driver (`src/CrewExpendable/SelfTest.cs`) hosts a LAN game on a throwaway save and lands on a moon: Titan for most runs, Experimentation for the modpack runs.
3. It checks, from inside the game: how many bodies were placed and where, their looks (saved and loaded again), their gear and its battery charge, carrying them, found letters (written when read, saved to the `LETTERS` terminal page, lying flat), a pretend sale at the counter followed by the family letter, mimics raising bodies and the limits on that, and that bodies and found gear stay out of the day's scrap totals. With other mods installed, it adds checks for them (MoreCompany cosmetics, Suit Tailor suits, Company R&D's gear, Mirage's limit and settings, Remnants' settings). It takes pictures too: the ones on this page.
4. It writes every check, passed or failed, to `BepInEx/CrewExpendable-selftest.txt` in the profile, and quits. The script prints that file.

Without the game, `dotnet run --project tools/table-test` checks the draws, letters and Remnants choices, and `python -I tools/check_lore.py` checks the text in `lore.json` against the game's own files (it needs `pip install UnityPy`, and the game installed). Mirage can record from your microphone while the game is open, so use a test profile.

The smoke test for 0.1.2 is a separate automated run: start the game, reach the main menu, start a new save, land on Experimentation, die, let the ship take off, and be alive again in orbit (6 steps). It then reads the log for errors and exceptions.

### Runs

| Date | Version | Other mods installed | Result |
|---|---|---|---|
| 2026-11-28 | 0.1.0, while being built | None (only LethalLib), or MoreCompany and Suit Tailor; Titan | 7 runs: 23/23, 15/18, 27/27, 40/41, 57/57, 48/50, 66/66. Fixed on the way: a kind of body made of loose pieces vanished (that kind was removed), letters couldn't be used twice (new items need a battery by default), and the test once grabbed a ladder instead of a body |
| 2026-11-28 | 0.1.0 | Mirage 1.29.1 (with its dependencies), MoreCompany, Suit Tailor; Titan | 65/66: a second body was raised at Mirage's limit on mimics. Fixed, then 72/72, and 77/77 with the Mirage settings |
| 2026-11-28 | 0.1.0 | Remnants 1.4.4, MoreCompany, Suit Tailor; Titan | 72/73. Every Remnants check passed (all 9 mixes of settings, letters, a pretend sale, raising). The failure was the order of the test's own steps; that was fixed but not run again |
| 2026-11-28 | 0.1.0 | Company R&D 0.5.2, MoreCompany, Suit Tailor; Titan | 81/81, then 83/83 after a change to how gear is chosen |
| 2026-11-28 | 0.1.0 | A copy of a whole modpack (171 plugins); Experimentation | 60/63. Found two real bugs: GeneralImprovements counted the bodies in the scrap total, and MoreCompany holster cosmetics caused physics errors on falling bodies. Both fixed, then 63/64. The one failure left: 7 UsualScrap items weren't in the game's item list, so they're skipped |
| 2026-11-29 | 0.1.1 | Without Mirage | 67/67 twice. The size of a letter in the game showed it was standing on its edge; fixed, then 68/68 with a check that every letter lies flat |
| 2026-12-01 | 0.1.2 | LethalConfig, Coroner, Company R&D 0.5.4, Pegasus in a Jar 0.1.1, Collider Fix 0.1.1, Firing & Team Wipe Patcher 0.1.1 | Smoke test: 6 of 6 steps, 0 errors, 0 exceptions. All 98 Crew Expendable settings were registered with LethalConfig. The full self-test wasn't run again |

### Not tested

- playing with other people, including how Mirage's voices sound on raised bodies
- selling a body at the real counter (only a pretend sale)
- quitting and reloading a whole save, and losing the whole crew
- raising bodies in the ship
- modded moons, and mods other than Mirage that change mimics
- what the weapons and tools from other mods in `ExtraItems` do. Boom_Scraps' heavy guns could be picked up and used without errors (LethalThings' Rocket Launcher was used in place of theirs), but nobody has checked that they work properly
- landing normally with each mix of Remnants settings, and the end-of-day total with Remnants
- the LethalConfig menu itself, opened and changed by hand

**If something breaks,** please [report it on GitHub](https://github.com/9-7-8/LC_CrewExpendable/issues) and include your `LogOutput.log`. Check it for anything private first.

## Licence

GPL-3.0. The source code is [on GitHub](https://github.com/9-7-8/LC_CrewExpendable). No code from Mirage, Remnants or MoreCompany is included. This is an unofficial fan mod, not connected to the game's developer. Most of it was made with Claude, an AI.

## Making a video?

**We'd love to see our mods in YouTube videos!** If you use one, please [open an issue on GitHub](https://github.com/9-7-8/LC_CrewExpendable/issues/new) and leave us a comment with the link, so we can watch it.

<details>
<summary>Every test run (20)</summary>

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

</details>
