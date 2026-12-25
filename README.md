# Crew Expendable

![Lethal Company: tested on v81](https://img.shields.io/badge/Lethal%20Company-tested%20on%20v81-b3261e?style=flat-square&labelColor=1d1f24)
[![needs: BepInEx 5](https://img.shields.io/badge/needs-BepInEx%205-b3261e?style=flat-square&labelColor=1d1f24)](https://thunderstore.io/c/lethal-company/p/BepInEx/BepInExPack/)
[![needs: LethalLib](https://img.shields.io/badge/needs-LethalLib-b3261e?style=flat-square&labelColor=1d1f24)](https://thunderstore.io/c/lethal-company/p/Evaisa/LethalLib/)
![who needs it: everyone](https://img.shields.io/badge/who%20needs%20it-everyone-b3261e?style=flat-square&labelColor=1d1f24)
[![licence: GPL-3.0](https://img.shields.io/badge/licence-GPL--3.0-b3261e?style=flat-square&labelColor=1d1f24)](https://github.com/9-7-8/LC_CrewExpendable/blob/HEAD/LICENSE)

A Lethal Company mod that puts the dead bodies of earlier crews inside every moon's building, with the gear they
carried and the letters they left. Bodies can be sold, letters give true hints, and mimics can raise the dead.

![A dead crew member in a yellow suit, lying on a concrete floor](https://raw.githubusercontent.com/9-7-8/LC_CrewExpendable/main/docs/pictures/body.jpg)

## What you get

- **Bodies of earlier crews.** Up to 16 on a moon, more in big interiors and on riskier moons. They wear any suit in
  the game, locked or not. Some are fresh, some have flies, and how they died can hint at what lives in the building.
  Each can be carried out and sold for $5 to $20.
- **Their gear.** 1 to 4 pieces lie by every body: flashlights, walkie-talkies, shovels, and on a lucky day a shotgun
  with two shells or a jetpack. Cheap gear is common, expensive gear is rare. Batteries hold 20% at most.
- **Letters that help you survive.** Half the bodies have a letter nearby. It either points to the most valuable scrap
  in the building or warns about a dangerous monster that hasn't come out yet. The warnings are true: that monster is
  waiting in a vent or is the next one coming inside. Read letters are kept on the ship's terminal (type `LETTERS`).
- **Bring them home.** Sell a body to the Company and, after the receipt, their family writes to thank you.
- **Don't leave them near a mimic.** A Masked that finds a body can raise it as another Masked, in your ship too while
  it's landed. You have a few seconds to grab the body, or kill or stun the mimic.
- **Lore, if you want it.** Optional story in the letters, in three kinds you can switch off one by one: based on the
  game, this mod's own, and fan theories.
- **Fair to the economy.** Bodies and their gear don't use the moon's scrap spawns or count in its scrap totals.

## What it needs

- Lethal Company v81, [BepInEx 5](https://thunderstore.io/c/lethal-company/p/BepInEx/BepInExPack/) and
  [LethalLib](https://thunderstore.io/c/lethal-company/p/Evaisa/LethalLib/).
- **Everyone in the lobby needs it, at the same version.** Only the host's settings count.

Works with, all optional:

| Mod | What you get |
|---|---|
| MoreCompany | Bodies can wear its cosmetics |
| Suit Tailor (0.2.1 or later) | Bodies can wear its presets and the host's saved suits |
| Company R&D (0.5.2 or later) | Its gear can be found on bodies (by default, only gear you've unlocked) |
| Mirage | Mirage decides how raised bodies look and sound, and its limit on mimics is respected |
| Remnants (made for 1.4.4) | Choose whose bodies and gear to use, in any mix; Remnants' bodies can have letters and be raised too |
| GeneralImprovements | Bodies are kept out of its scrap total |
| LethalConfig | Every setting in the in-game menu |
| Other item mods | Store items from any mod can turn up, plus some weapons and tools from Boom_Scraps, PremiumScraps, TerrasScrap, ReindogAndFriends, Bozoros, SCP500B and Wesley's enemy variants |

## Settings

In `BepInEx/config/nine78.crewexpendable.cfg` or LethalConfig's menu. Nearly everything is a setting:

- how many bodies (`MaxBodies`, 16), with separate settings for each moon, modded moons included
- how far from the main entrance and fire exits they lie
- suits, cosmetics, flies, causes of death, and which monsters cause them
- gear chances, prices and battery charge (`MaxCharge`, 0.2), plus a blacklist or whitelist
- whether mimics raise bodies (`RaiseBodies`), how often, how many (`MaxRaised`, 3), and whether they can in the ship
- both kinds of letter, and which kinds of lore to use, or none

The full table is in [DEVELOPERS.md](DEVELOPERS.md#configuration).

## Install

Download the zip from the [releases page](https://github.com/9-7-8/LC_CrewExpendable/releases) and import it in your
mod manager (r2modman or Gale: import local mod), or copy the zip's `BepInEx` folder into the game folder.

## Known limits

- A raised body is an extra Masked on top of the moon's limits, capped by `MaxRaised`.
- A promised monster only comes through the game's own vents. If nothing more can spawn, or the crew leaves first, it
  never comes.
- When the whole crew dies, bodies in the ship are lost like any scrap.
- Some modded items in the gear list are skipped when their mod registers them outside the game's item list.

## Testing

**Nobody has played it with other people yet.** So far there are only our own automated checks in the game on v81: a
self-test that places bodies and gear, reads letters, does a pretend sale and has mimics raise bodies, run alone and with
Mirage, Remnants, Company R&D, MoreCompany, Suit Tailor and a 171-plugin modpack, plus checks with two copies of the game
over LAN. The last full self-test passed 83 of 83. The two newest builds changed no behaviour on purpose and have not
been run in the game. Every run is in [TESTING.md](TESTING.md).
[Help test it with two players](https://9-7-8.github.io/LC_CrewExpendable/test-logs/HOW-TO-TEST.html).

## Licence and credits

[GPL-3.0](https://github.com/9-7-8/LC_CrewExpendable/blob/HEAD/LICENSE), like the author's other mods (Company R&D, Suit Tailor, LazyMoons).

No code from Mirage (CC BY-NC-ND 4.0), Remnants (MIT) or MoreCompany is included; with those mods installed it calls into
the user's own installed copies. Models, sounds, icons and particles are the game's own, borrowed at run time, not
redistributed. Built with BepInEx, Harmony, LethalLib and Netcode for GameObjects. This is an unofficial fan mod, not
connected to the game's developer.

Developers: how it works, every setting, every patched game method, the public API and the test notes are in
[DEVELOPERS.md](DEVELOPERS.md) and [TESTING.md](TESTING.md).
