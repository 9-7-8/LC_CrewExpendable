# Crew Expendable

![Lethal Company: tested on v81](https://img.shields.io/badge/Lethal%20Company-tested%20on%20v81-b3261e?style=flat-square&labelColor=1d1f24)
[![needs: BepInEx 5](https://img.shields.io/badge/needs-BepInEx%205-b3261e?style=flat-square&labelColor=1d1f24)](https://thunderstore.io/c/lethal-company/p/BepInEx/BepInExPack/)
[![needs: LethalLib](https://img.shields.io/badge/needs-LethalLib-b3261e?style=flat-square&labelColor=1d1f24)](https://thunderstore.io/c/lethal-company/p/Evaisa/LethalLib/)
![who needs it: everyone](https://img.shields.io/badge/who%20needs%20it-everyone-b3261e?style=flat-square&labelColor=1d1f24)
[![licence: GPL-3.0](https://img.shields.io/badge/licence-GPL--3.0-b3261e?style=flat-square&labelColor=1d1f24)](https://github.com/9-7-8/LC_CrewExpendable/blob/HEAD/LICENSE)

**You're not the first crew the Company sent here, and you won't be the last.** Crew Expendable fills the buildings of every Lethal Company moon with the **dead bodies of earlier crews**: their half-drained gear, the letters they left behind, and the families who want them home. Every landing becomes a little story, and a little more dangerous, on Lethal Company v81.

![A dead crew member in a yellow suit, lying on a concrete floor](https://raw.githubusercontent.com/9-7-8/LC_CrewExpendable/main/docs/pictures/body.jpg)

## Why it makes runs more fun

- **Was that your crewmate?** Bodies can wear **any suit in the game**, locked or not, so the shape on the floor ahead might be your friend... or a stranger who got here first. Some are fresh, some already have flies, and how they died can hint at what lives in the building.
- **Scavenge what they left.** 1 to 4 pieces of gear lie by every body: flashlights, walkie-talkies, shovels, and on a lucky day a shotgun or a jetpack. Batteries are nearly dead (20% at most), and the deeper you go, the less charge it has.
- **Letters that help you survive.** Half the bodies have a letter nearby. It either points you to the **most valuable scrap** in the building, or warns you about a **dangerous monster that hasn't come out yet**. The warnings are honest: that monster is already in a vent or is the next one coming inside. Read letters are saved on the ship's terminal (type `LETTERS`).
- **Bring them home.** Carry a body back to the ship and sell it to the Company. After the receipt, their husband, daughter, brother or friend writes to thank you.
- **Don't leave them near a mimic.** A Masked that finds a body can **raise it**, even inside your ship while it's landed. You have a few seconds to grab the body, or kill or stun the mimic.
- **More of the Company's world.** Optional lore in the letters makes the moons feel like a big, dangerous place where many crews came before you, and many of them failed.

![A body raised by a mimic: a green suit and a mask, with a Bunker Spider behind it](https://raw.githubusercontent.com/9-7-8/LC_CrewExpendable/main/docs/pictures/raised-body.jpg)

## Problems this solves

- **Lethal Company feels the same every run?** Bodies, gear and letters are different on every landing, on every moon, including modded moons.
- **Want more loot without breaking the economy?** Bodies and their gear are separate from the moon's scrap: they don't use its spawns or count in its scrap totals, and expensive gear is rare.
- **Want more immersion and lore** in Lethal Company, not just more items.
- **Want the Masked to be scarier?** Every body on the map is something a mimic can use.
- **Using Remnants or Mirage already?** Crew Expendable works alongside both (see below).

## Make it yours

Nearly everything is a setting, and the host's settings count for everyone (all of them show in LethalConfig's in-game menu, if you have it):

- how many bodies, with separate settings for **each moon, including modded moons**
- how far from the main entrance and fire exits they lie
- suits, flies, causes of death, and which monsters cause them
- gear chances, prices and battery charge, plus a **blacklist or whitelist**
- whether mimics can raise bodies, how often, how many, and whether they can in the ship
- both kinds of letter, and which kinds of lore to use (or none)

## Works with your other mods

All of these are optional:

| Mod | What you get |
|---|---|
| **MoreCompany** | Bodies can wear its cosmetics |
| **Suit Tailor** (0.2.1 or later) | Bodies can wear its presets and the host's saved suits |
| **Company R&D** (0.5.2 or later) | Its gear can be found on bodies (by default, only gear you've unlocked) |
| **Mirage** | Mirage decides how raised bodies look and sound, and its limit on mimics is respected |
| **Remnants** (made for 1.4.4) | Choose whose bodies and gear to use, in any mix; Remnants' bodies can have letters and be raised too |
| **GeneralImprovements** | Bodies are kept out of its scrap total, so they don't lower your grade |
| **Mods that use its API** | Other mods can make some gear more likely, like weapons, or leave some out |
| **Other item mods** | Store items from any mod can turn up, plus some weapons and tools from Boom_Scraps, PremiumScraps, TerrasScrap, ReindogAndFriends, Bozoros, SCP500B and Wesley's enemy variants |

**Everyone playing needs this mod, with the same version.** Multiplayer hasn't been played by people yet (see Testing), so please tell us how it goes.

## Links

- Source code and full test notes: [LC_CrewExpendable on GitHub](https://github.com/9-7-8/LC_CrewExpendable)
- Something broke? [Report it on GitHub](https://github.com/9-7-8/LC_CrewExpendable/issues) with your `LogOutput.log` (check it for anything private first).

## Making a video?

**We'd love to see our mods in YouTube videos!** If you use one, please [open an issue on GitHub](https://github.com/9-7-8/LC_CrewExpendable/issues/new) and leave us a comment with the link, so we can watch it.

## Licence

GPL-3.0. No code from Mirage, Remnants or MoreCompany is included. This is an unofficial fan mod, not connected to the game's developer.

## Testing

**Nobody has played it with other people yet: human multiplayer play hasn't been done.** So far there are only our own automated checks in the game, on Lethal Company v81, with one player (the host): a self-test that places bodies and gear, reads letters, does a pretend sale, has mimics raise bodies, and checks it with Mirage, Remnants, Company R&D, MoreCompany, Suit Tailor and a copy of a 171-plugin modpack. Versions 0.1.0 and 0.1.1 went through the full self-test; 0.1.2 (LethalConfig support) had a shorter smoke test. 0.1.3 is the same code as 0.1.2 without the test code. 0.2.0 passed the full self-test (79 of 79) with the most common mods (MoreCompany, LethalConfig, Lategame Upgrades, the reserved slots, Coroner and the rest of Modpack Builder's Core essentials), and its release build passed a two-copy LAN check with them.

On 2026-12-02 there were also two automated two-client LAN checks (two copies of the game on one PC, driven by a test plugin; not human play): 0.1.2 alone passed, with only the errors every session that day showed; in the combined pack of all our mods the client couldn't join because of another mod (the Diversity v81 Patch). Their logs are in [test-logs on GitHub](https://github.com/9-7-8/LC_CrewExpendable/tree/main/test-logs).

<details><summary>Every test run (35)</summary>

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
| 2026-12-04 | 0.1.4 + gear/door fixes (in development) | v81 | 2 (two copies on one PC, LAN, automated) | Blame Finder | Two-client LAN smoke test, gear check on both sides | Pass, 0 host/client differences, 1 exception on each side, none from Crew Expendable |
| 2026-12-05 | 0.1.4 + gear/door fixes (in development) | v81 | 1 | MoreCompany, Suit Tailor | Self-test on Experimentation, including a body carried through a door (and once without the fix, to show the check can fail) | 72/72 |
| 2026-12-05 | 0.1.4 + gear/door fixes (in development) | v81 | 2 (two copies on one PC, LAN, automated) | Blame Finder | Two-client LAN smoke test with 16 bodies | Pass, 0 host/client differences, 16 bodies on both sides; 1 exception on the host, none from Crew Expendable |
| 2026-12-06 | 0.2.0 | v81 | 1 | Modpack Builder's Core essentials (MoreCompany, LethalLib, ReservedItemSlotCore, ReservedFlashlightSlot, InputUtils, LethalLevelLoader, Lategame Upgrades, HookGenPatcher, LethalConfig, FixPluginTypesSerialization, Coroner, MonoDetour, CSync, Interactive Terminal API, Modpack Harmonizer 0.1.11), Suit Tailor 0.4.0, Blame Finder | Self-test on Experimentation | 77/79: both carrying checks failed, and the game's `PlayerControllerB.LateUpdate` threw 938 times. Both came from the test: the body lay by a pit and a wall and snagged on them, and the test turned on the helmet light with no flashlight in the pocket (the game then reads a missing flashlight's battery every frame). Test fixed |
| 2026-12-06 | 0.2.0 | v81 | 1 | Same as above | Self-test, the held body checked on open floor, the test's own light | 79/79, 0 `LateUpdate` errors; Blame Finder: 1 error (LethalLevelLoader at startup) |
| 2026-12-06 | 0.2.0 (release build) | v81 | 2 (two copies on one PC, LAN, automated) | Same as above | Two-client LAN smoke test: land, collect scrap, client dies, take off | Pass, 0 host/client differences, 5 bodies on both sides. Blame Finder: none from Crew Expendable (LethalLevelLoader at startup; the game's settings loader; the two copies sharing one save file; the game's own body of the dead client) |
| 2026-12-07 | 0.2.0 code + two-player letters check | v81 | 2 (two copies on one PC, LAN, automated) | Core essentials, Modpack Harmonizer 0.1.18, Blame Finder; Found letters `Chance` 1 so every body leaves one | `--ce-mp-notes` on Experimentation: both sides check they see the same letters; the host reads one, the client reads another; both check `LETTERS` (test-logs/2026-12-07-lan-notes-run1) | Host 9/9, client 8/8: both saw the same 10 letters, each player's letter showed on both terminals. The client's log had 2 "Only the server can reparent NetworkObjects" errors, one per letter picked up (fixed in 0.2.1) |
| 2026-12-07 | 0.2.1 build | v81 | 2 (two copies on one PC, LAN, automated) | Same as above | The same, with the fix and a live count of reparent errors (test-logs/2026-12-07-lan-notes-run2) | Host 7/10, client 7/9: the two letters read said exactly the same (two warnings about the same spider), so the terminal kept them once, as designed. The test now reads on to another letter in that case. 0 reparent errors |
| 2026-12-07 | 0.2.1 build | v81 | 2 (two copies on one PC, LAN, automated) | Same as above | The same, with the test fix (test-logs/2026-12-07-lan-notes-run3) | Pass: host 10/10, client 9/9, 0 reparent errors, 0 host/client differences; Blame Finder: none from Crew Expendable |
| 2026-12-07 | 0.2.1 build | v81 | 1 | Core essentials, Modpack Harmonizer 0.1.18, Blame Finder | Self-test on Experimentation (test-logs/2026-12-07-selftest-core-0.2.1) | 71/72: the one failure is the plain-profile check "works without MoreCompany and Suit Tailor" (MoreCompany is one of the Core essentials). Blame Finder: 1 error (LethalLevelLoader at startup) |
| 2026-12-09 | 0.2.2 build (one patch fewer) | v81 | 1 | Core essentials, Modpack Harmonizer 0.1.26, Suit Tailor 0.4.0, Blame Finder | Self-test on Experimentation: 79 of 79 pass, incl. bodies don't count as found or collected scrap; no Crew Expendable errors |

</details>
