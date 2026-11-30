# Crew Expendable

A Lethal Company mod (made for v81) that leaves the bodies of earlier crews, and what they were carrying, inside the moons' buildings. You're not the first crew sent here, and you won't be the last.

On [Thunderstore](https://thunderstore.io/c/lethal-company/p/9_7_8/CrewExpendable/). See [what hasn't been tested](#not-tested-yet).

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

## Not tested yet

So far it has only been tested automatically with one player on v81, mostly on Titan, and with one modpack (171 plugins) on Experimentation. Not tested:

- playing with other people
- selling a body at the counter (only a pretend sale)
- quitting and reloading a whole save, and losing the whole crew
- raising bodies in the ship
- modded moons, and other mods that change mimics
- what the items from other mods in `ExtraItems` do. 23 of the 30 could be placed. Boom_Scraps' heavy guns could also be picked up and used without errors (LethalThings' Rocket Launcher was used in place of theirs), but nobody has checked that they work properly
- how Mirage's voices sound on raised bodies
- landing normally with each mix of Remnants settings, and the end-of-day total with Remnants

## Building and testing

Building needs the game, a mod manager profile with BepInEx and LethalLib, and MoreCompany 1.14.0. Set the paths in `CrewExpendable.csproj` first. MoreCompany is only needed to build.

- `dotnet build -c Release src/CrewExpendable` builds the mod. It doesn't copy it into a profile.
- `dotnet run --project tools/table-test` checks the draws, letters and Remnants choices without the game.
- `python -I tools/check_lore.py` checks the text in `lore.json` against the game's own files, without changing them. It needs `pip install UnityPy`, and the game installed.
- `sh tools/selftest.sh [profile] [mods|mirage|remnants|rnd|pack|plain] [moon]` starts the game, hosts a LAN game on a throwaway save, runs its checks and quits. It copies the mod into that profile, so use one made for testing. Mirage can record from your microphone while the game is open.

## Licence

GPL-3.0, like Company R&D, Suit Tailor and LazyMoons.

No code from Mirage, Remnants or MoreCompany is included. With those mods, it uses what's already in your own installed copies. This is an unofficial fan mod, not connected to the game's developer.
