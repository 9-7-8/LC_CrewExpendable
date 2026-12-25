# Changelog

## 0.3.3

- Code clean-up; no change in behaviour.

## 0.3.2

- No more short freeze on the first landing with ModelReplacementAPI installed: its list of suits is found without searching every type of every loaded mod.
- Lighter while mimics are about: the Company's counter is looked for at most once a second instead of once per body per second, and a raised body's look is checked four times a second without making new lists.
- The settings file is written once at start-up instead of once per setting.

## 0.3.1

- Every shotgun a body carries now comes with 2 shells of its ammo (`ShotgunShells`), and ammo is never found on its own any more (it's useless without a gun).
- API: no `ammo` category any more, and shotgun ammo no longer counts as a weapon (the game marks it as one).

## 0.3.0

- New: a public API for other mods (`CrewExpendable.Api`): make whole categories of gear (weapons, flashlights, walkie-talkies, ammo, anything with a battery, or any item class) or single items more or less likely to be found by the bodies, or never found. Nothing changes unless another mod uses it.

## 0.2.2

- Smaller: one game patch fewer. Bodies and found gear are marked as already held when they appear, instead of patching every item pick-up. They still don't count toward the day's found scrap. No change in what you see.

## 0.2.1

- **Fix: no more "Only the server can reparent NetworkObjects" error when someone who isn't the host picks up a letter (or a body).** The pick-up always worked, but every player except the host got that error in their log each time. Letters and bodies now leave their parenting to the game on every player's game, the way the game's own items do.
- Checked with two copies of the game on one PC (automated, not people playing): both players see the same letters, both can pick them up and read them, and a letter either player reads shows up on both players' terminals (`LETTERS`).

## 0.2.0

- **Every body has gear now (new defaults).** Bodies used to have nothing beside them about half the time. The new defaults are 50% one piece, 30% two, 15% three and 5% four (`ChanceOfOne` 0.5, `ChanceOfTwo` 0.3, `ChanceOfThree` 0.15, `ChanceOfFour` 0.05), and `DistanceBonus` is 0, so how much gear a body has no longer depends on how far it is from the main entrance. **If you already have a settings file, it keeps your old values:** delete those five lines in the Gear section (or the whole file) to get the new ones.
- **Letters no longer point you to the apparatus.** The "best thing in here" hint used to be the apparatus most of the time, which every player already knows about. It now skips the apparatus, including modded ones (anything named "Apparatice" too), and names the most valuable other scrap.
- **Fix: gear and letters are easy to find next to their body.** They used to go down at the same moment as the body, which could then fall on top of them and hide them. Now they wait until the body has come to rest and are put on the floor beside it, clear of its arms and legs.
- **Fix: a body carried through a door comes along whole.** Its limbs used to stay behind on the other side, so it looked stretched and was laid flat when put down ("A body ended up 200 m away").
- No more "Bomb has no price or value" warning every landing with Lategame Upgrades: its Bomb is a contract item, not gear, so it's simply left out.

## 0.1.4

- **New setting: `ModelReplacerSuits`** (Looks, off by default). Bodies no longer wear suits that another mod turns into a different 3D model (ModelReplacementAPI), because a body is always the game's own body and showed only that suit's flat texture. Turn it on to allow them again.
- Fixed MoreCompany logging "Failed to find transform of type" errors when a body was given cosmetics. The cosmetics now go on the body's bones straight away.

## 0.1.3

- Test code is no longer included in the release build. No changes to how the mod plays.

## 0.1.2

- **New: LethalConfig support.** With LethalConfig installed, every setting shows in its in-game menu with the right control (sliders, dropdowns, checkboxes) and its description. Nothing changes without it, and no setting was renamed, so your settings file keeps working. Each moon's own settings appear once a game has started.

## 0.1.1

- **Fix:** letters on the ground lie flat instead of standing on their edge
- Pictures on the store page

## 0.1.0

First release, made for Lethal Company v81:

- Bodies of earlier crews, with gear, on moons with an interior
- Letters by the bodies, saved to the ship's terminal (`LETTERS`)
- Letters from families after you sell a body
- Mimics that raise bodies
- Optional lore
- Settings for nearly everything, including each moon
- Optional support for MoreCompany, Suit Tailor, Company R&D, Mirage, Remnants and GeneralImprovements

Multiplayer hasn't been tested yet. The store page lists what else hasn't.
