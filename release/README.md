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

## What's been tested

This is a first release. It's been tested automatically on v81 with **one player**, mostly on Titan. That includes separate tests with MoreCompany and Suit Tailor, Company R&D, Mirage and Remnants, and one modpack with 171 plugins, on Experimentation.

**Not tested yet:**
- playing with other people, including how Mirage's voices sound on raised bodies
- selling a body at the counter (only a pretend sale)
- quitting and reloading a whole save, or losing the whole crew
- raising bodies in the ship
- modded moons, and mods that change mimics, other than Mirage
- landing normally with each mix of Remnants settings, and the end-of-day total with Remnants
- what the found weapons and tools from other mods do. Four of Boom_Scraps' five heavy guns could be picked up and used without errors (the fifth, its Rocket Launcher, has the same name as LethalThings', which was used instead), but nobody has checked that they work properly

**If something breaks,** please [report it on GitHub](https://github.com/9-7-8/LC_CrewExpendable/issues) and include your `LogOutput.log`. Check it for anything private first.

## Licence

GPL-3.0. The source code is [on GitHub](https://github.com/9-7-8/LC_CrewExpendable). No code from Mirage, Remnants or MoreCompany is included. This is an unofficial fan mod, not connected to the game's developer. Most of it was made with Claude, an AI.

## Making a video?

**We'd love to see our mods in YouTube videos!** If you use one, please [open an issue on GitHub](https://github.com/9-7-8/LC_CrewExpendable/issues/new) and leave us a comment with the link, so we can watch it.
