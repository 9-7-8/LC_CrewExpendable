# Crew Expendable

A Lethal Company mod (made for v81) that leaves the bodies of earlier crews, and what they were carrying, inside the moons' buildings. You're not the first crew sent here, and you won't be the last.

On [Thunderstore](https://thunderstore.io/c/lethal-company/p/9_7_8/CrewExpendable/). See [how it's been tested](#testing).

## What it adds

- **Bodies.** Up to 16 on a moon, with more in bigger buildings and on riskier moons. They can wear any suit, locked or not, so one might pass for a crewmate. Some are fresh, and some have already attracted flies. How they died can hint at which monsters live there. Carry them back and sell them like other scrap.
- **Their gear.** Up to 4 items by each body, from the store (modded items too), plus the shotgun, shells, kitchen knife and some weapons and tools from other mods. Expensive items are rarer. Batteries have 20% charge at most. The further a body is from the main entrance, the more gear it's likely to have, and the less charge. Bodies and gear are separate from the moon's scrap, and don't count in its totals.
- **Found letters.** Half the bodies have one nearby. Pick it up and click to read it. It says where the most valuable scrap is, or warns about a dangerous monster that hasn't come out yet. Letters you've read are kept on the ship's terminal (type `LETTERS`) and stay with your save.
- **Family letters.** Sell one of these bodies to the Company, and after the receipt their family or a friend writes to thank you. These letters never appear any other way.
- **Mimics.** A mimic that finds a body can raise it, even in your ship while it's landed. You have a few seconds to pick the body up, or to kill or stun the mimic. At most 3 are raised per landing.
- **Story.** Letters can also include some story. It builds on the game's own, and leaves the game's mysteries unsolved. You can turn all of it off, or just parts.

About warnings: the monster named is either already waiting in a vent, or will be the next one the game picks to come inside. No extra monsters are added, and the game's limits still apply, so it won't come if nothing more can spawn or you leave first.

## Pictures

An automatic test took these in the game (v81) with an extra light. The suits, mask, spider and buildings are the game's own.

![A dead crew member in a yellow suit, lying on a concrete floor](https://raw.githubusercontent.com/9-7-8/LC_CrewExpendable/main/docs/pictures/body.jpg)

*A body.*

![A blank sheet of paper lying flat on the floor, near someone's boots](https://raw.githubusercontent.com/9-7-8/LC_CrewExpendable/main/docs/pictures/letter.jpg)

*A letter beside a body. In 0.1.0, letters stand on their edge. This is fixed after 0.1.0.*

![A raised body in a green suit and a mask, with a Bunker Spider behind it](https://raw.githubusercontent.com/9-7-8/LC_CrewExpendable/main/docs/pictures/raised-body.jpg)

*A body raised by a mimic. The test raised this one, then held it still for the picture.*

## Settings

Almost everything can be changed, and the host's settings count for everyone:

| Section | What's there |
|---|---|
| Bodies | How many, how that changes with building size and risk, how far from the main entrance and fire exits they are, and what they're worth |
| Looks | Suits, flies, causes of death and which monsters cause them, and Suit Tailor and MoreCompany looks |
| Gear | The chances of 0 to 4 items, how distance changes them, prices, charge, and a blacklist or whitelist |
| Mimics | Whether mimics raise bodies, how often, how many, and whether they can in the ship |
| Found letters, Family letters, Lore | The chance of each kind of letter, saving them to the terminal, which monsters to warn about, and which story to use |
| Moons | How many bodies each moon gets, and the most it can have. Moons are added when you open a save, including modded ones |
| Mirage, Remnants | Which parts of each mod to use |

**How gear is chosen:** each item gets 1000 / price tickets, rounded down, with a minimum of 1. Items the store doesn't sell use 100 times their average sale value. You can set any item's price, and change the 1000. `MissingPrices` covers items with neither: shells count as $60, and Boom_Scraps' heavy guns as $2000.

## With other mods

[LethalLib](https://thunderstore.io/c/lethal-company/p/Evaisa/LethalLib/) is needed. The rest are optional:

- **MoreCompany:** bodies can wear its cosmetics.
- **Suit Tailor** (0.2.1 or later): bodies can wear its presets and the host's saved suits. Everyone is sent the suit's design, including its name. You can turn off saved suits.
- **Company R&D** (0.5.2 or later): its carried gear can be found too. By default, that's only gear you've unlocked.
- **Boom_Scraps, Wesley's enemy variants, SCP500B, TerrasScrap, PremiumScraps, ReindogAndFriends and Bozoros:** some of their weapons and tools can be found, as listed in `ExtraItems`. UsualScrap's are listed too, but most weren't in the game's item list in testing, and are skipped. Nearly all are as rare as the shotgun. Store items from any mod can be found too, if you use them while carrying them.
- **Mirage:** by default, Mirage decides how raised bodies look and sound, and no body is raised if that would go over its limit on mimics. The settings under Mirage can change this.
- **GeneralImprovements:** bodies and found gear are kept out of its scrap total, so they don't lower the grade.
- **Remnants** (made for 1.4.4): the settings under Remnants choose whose bodies and gear to use, in any mix. Remnants' bodies can also have letters and be raised. These settings can't turn off Remnants' gear if its own `Use legacy spawning` is on.

Everyone playing needs this mod, and should have the same version.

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

## Building

Building needs the game, a mod manager profile with BepInEx and LethalLib, and MoreCompany 1.14.0. Set the paths in `CrewExpendable.csproj` first. MoreCompany is only needed to build.

- `dotnet build -c Release src/CrewExpendable` builds the mod. It doesn't copy it into a profile.
- The test tools are described under [Testing](#testing).

## Licence

GPL-3.0, like Company R&D, Suit Tailor and LazyMoons.

No code from Mirage, Remnants or MoreCompany is included. With those mods, it uses what's already in your own installed copies. This is an unofficial fan mod, not connected to the game's developer.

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
