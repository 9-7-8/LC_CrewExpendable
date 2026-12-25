# Crew Expendable

A BepInEx plugin for Lethal Company **v81** that places the bodies of earlier crews, with the gear they carried and letters
they left, inside the moons' interiors. This README is the developer document: what the mod does, how it is built, every
game method it patches, and how it has been tested.

- **Player-facing store page text (Thunderstore):** [release/README.md](release/README.md). Changelog: [release/CHANGELOG.md](release/CHANGELOG.md).
- **Thunderstore:** [9_7_8/CrewExpendable](https://thunderstore.io/c/lethal-company/p/9_7_8/CrewExpendable/)
- **Plugin:** GUID `nine78.crewexpendable`, name `Crew Expendable`, version 0.3.2 (`src/CrewExpendable/Plugin.cs`, `CrewExpendable.csproj`)
- **Hard dependency:** LethalLib (`evaisa.lethallib`; Thunderstore `Evaisa-LethalLib-1.2.0`). Everything else is optional.
- **Licence:** GPL-3.0. **Status:** no human multiplayer play yet; see [Testing](#testing).

## Contents

- [What it does](#what-it-does)
- [Configuration](#configuration)
- [How it works](#how-it-works)
- [Patched game methods](#patched-game-methods)
- [Other mods](#other-mods)
- [Public API (for other mods)](#public-api-for-other-mods)
- [Building](#building)
- [Testing](#testing)
- [Known limits](#known-limits)
- [Licence and credits](#licence-and-credits)

## What it does

| Feature | Summary |
|---|---|
| **Bodies** | Up to `MaxBodies` (16) per moon, scaled by the interior's walkable floor area and the moon's risk level. Each is a networked scrap item (`CrewBody`, a `PhysicsProp`) built from a copy of the game's player ragdoll **without** `DeadBodyInfo`, so the game never treats it as a real player's body. Any suit (locked or not, modded suits too), Suit Tailor designs, MoreCompany cosmetics, flies (the game's own `RandomFlyParticle` prefabs) and a cause of death (the game's own ragdoll variants, weighted by the moon's monsters). Worth `MinValue`-`MaxValue` ($5-20). |
| **Gear** | 1 to 4 items by each body by default (50% one, 30% two, 15% three, 5% four; each chance can be changed, and a body gets none only if the four leave room for it or the table runs out), drawn from a ticket table: every store item that does something when used, plus `ExtraItems`, plus Company R&D's carried gear. Tickets = `floor(TicketScale / price)`, minimum 1. `DistanceBonus` (off by default) can give more gear further from the main entrance; batteries get at most `MaxCharge` (20%), less further in. |
| **Bodies and gear are uncounted** | Not in the moon's scrap list, its random numbers or its totals: the day's "scrap found" and "collected" numbers (which drive extra spawns and the grade) leave them out. |
| **Found letters** | A `CrewNote` item by `Chance` (50%) of bodies. Text is written when first read: either the location of the most valuable scrap still inside (never the apparatus) (relative to the main entrance) or a warning about a dangerous monster that will come in, plus optional lore. Read letters are saved per save file and listed on the terminal (`LETTERS`, `LETTERS <n>`). |
| **True warnings** | A warning names a monster already waiting in a vent, or "promises" one: the next indoor monster the game picks for a vent is forced to that type, within the game's own limits (power level, max count, rush days). No monsters are added. |
| **Family letters** | After a real sale at the Company desk that included bodies, the host picks up to `MaxLetters` thank-you letters and every player sees them after the receipt animation. Never saved, never shown any other way. |
| **Mimics raise bodies** | A Masked within `Distance` (5 m) with line of sight may raise a body (`Chance` 50%, `Delay` 4 s, `MaxRaised` 3 per landing), in the ship too while landed. The body is despawned and a new Masked is spawned in its place with the body's look (or Mirage's, by default, when Mirage is installed). |
| **Lore** | Optional story in both kinds of letter, from the embedded `Resources/lore.json`, tagged by basis (canon, filling gaps, fan theory), each switchable. |

### Pictures

Taken in the game (v81) by the Debug self-test, with an extra light. The suits, mask, spider and buildings are the game's own.

![A dead crew member in a yellow suit, lying on a concrete floor](https://raw.githubusercontent.com/9-7-8/LC_CrewExpendable/main/docs/pictures/body.jpg)

*A body.*

![A blank sheet of paper lying flat on the floor, near someone's boots](https://raw.githubusercontent.com/9-7-8/LC_CrewExpendable/main/docs/pictures/letter.jpg)

*A letter beside a body. In 0.1.0, letters stood on their edge; fixed in 0.1.1.*

![A raised body in a green suit and a mask, with a Bunker Spider behind it](https://raw.githubusercontent.com/9-7-8/LC_CrewExpendable/main/docs/pictures/raised-body.jpg)

*A body raised by a mimic. The test raised this one, then held it still for the picture.*

## Configuration

`BepInEx/config/nine78.crewexpendable.cfg`. **Only the host's values are used**: the host decides everything and sends
the results (looks, poses, values, letter text) to the other players. The tables below are generated from the `Bind` calls
in `Config/Cfg.cs` (`Cfg`), 74 fixed settings.

#### [Bodies]

| Key | Type | Default | Range | Description (from the code) |
|---|---|---|---|---|
| `MaxBodies` | int | `16` | 0 to 64 | The most bodies on one moon, in the largest interiors. 0 = none. |
| `SmallInterior` | int | `1500` | 0 to 100000 | Interiors with this much floor (m2) or less get about 0 bodies. The log shows each interior's floor when you land. Measured in v81: Experimentation 2700, Vow 4900, March 5400, Rend 5600, Titan 6800-8200. |
| `LargeInterior` | int | `8000` | 1 to 100000 | Interiors with this much floor (m2) or more get about MaxBodies. |
| `SizeCurve` | float | `1` | 0.1 to 5 | How the number grows between those sizes. 1 = evenly, above 1 = fewer in medium interiors, below 1 = more. |
| `Spread` | float | `0.25` | 0 to 1 | How random the number is, as a share of MaxBodies. 0 = always the same for the same size. |
| `RiskBonus` | float | `0.1` | 0 to 2 | How many more bodies each risk level above D adds: 0.1 = 10% more each (C 10%, B 20%, up to S++ 60%), never above MaxBodies. 0 = risk doesn't matter. Each moon also has its own settings under Moons. |
| `Spacing` | float | `4` | 0 to 50 | Bodies are at least this far apart (m). |
| `MinFromMainEntrance` | float | `10` | 0 to 500 | Bodies are at least this far from the main entrance (m, walking). |
| `MinFromFireExits` | float | `5` | 0 to 500 | Bodies are at least this far from any fire exit (m, walking). |
| `WeightNearMainEntrance` | float | `1` | 0 to 100 | How likely spots nearest the main entrance are, compared with WeightFarFromMainEntrance. Spots in between are in between. |
| `WeightFarFromMainEntrance` | float | `1` | 0 to 100 | How likely spots furthest from the main entrance are. |
| `WeightNearFireExits` | float | `1` | 0 to 100 | How likely spots nearest a fire exit are (multiplied with the main entrance's weight). |
| `WeightFarFromFireExits` | float | `1` | 0 to 100 | How likely spots furthest from a fire exit are. |
| `MinValue` | int | `5` | 1 to 10000 | The least a body is worth. |
| `MaxValue` | int | `20` | 1 to 10000 | The most a body is worth. |

#### [Looks]

| Key | Type | Default | Range | Description (from the code) |
|---|---|---|---|---|
| `LockedSuits` | bool | `true` |  | Bodies can wear suits you haven't unlocked. |
| `BannedSuits` | string | (empty) |  | Suits bodies never wear, by name, separated by semicolons. |
| `ModelReplacerSuits` | bool | `false` |  | Bodies can wear suits that another mod turns into a different 3D model (ModelReplacementAPI). A body is always the game's own body, so it shows only that suit's flat texture. Found by reading ModelReplacementAPI's own list of suits (`ModelReplacement.ModelReplacementAPI.RegisteredModelReplacements`, by name; it isn't needed). |
| `SuitTailorChance` | float | `0.4` | 0 to 1 | With Suit Tailor (0.2.1 or later), the chance a body wears one of its suits instead of one from the game or a suit mod. |
| `SavedSuits` | bool | `true` |  | Suit Tailor suits can include the host's saved ones, not just presets. Players' games are sent the suit's name too. |
| `CosmeticsChance` | float | `0.6` | 0 to 1 | With MoreCompany, the chance a body wears cosmetics. MoreCompany's own setting for cosmetics on dead bodies still counts. |
| `MaxCosmetics` | int | `3` | 1 to 7 | The most cosmetics on one body. |
| `CausesOfDeath` | bool | `true` |  | Bodies can look burnt, electrocuted, scratched and so on (the game's own kinds of body). If false, they're always whole. |
| `PlainChance` | float | `0.5` | 0 to 1 | The chance a body is the plain kind, with nothing to show how they died. The rest are the other kinds. |
| `MatchMonsters` | bool | `true` |  | The other kinds match the moon's monsters: the more often a monster spawns there, the more bodies it leaves. If false, every kind is equally likely everywhere. |
| `OtherDeaths` | float | `0.02` | 0 to 1 | With MatchMonsters, the weight every kind has even if nothing on the moon causes it. Each monster's weight is its share of the moon's spawns (0 to 1). 0 = only kinds that moon's monsters cause. |
| `DeathsByMonster` | string | `Girl=HeadBurst; Spring=Spring; Red Locust Bees=Electrocuted; RadMech=Burnt; Clay Surgeon=SlicedInHalf; Bush Wolf=HeadGone; Feiopar=Scratched; Cadaver Bloom=Flowers; Cadaver Growths=Flowers` |  | Which kind of body each monster leaves, as Monster=Kind, separated by semicolons. Monsters use the game's own names, and modded ones can be added. Kinds: HeadBurst, Spring, Electrocuted, Burnt, SlicedInHalf, HeadGone, Scratched, Flowers. Other monsters leave plain bodies. |
| `FliesChance` | float | `0.5` | 0 to 1 | The chance that a body has attracted flies. The rest are fresh. |
| `HeavyFliesChance` | float | `0.35` | 0 to 1 | The chance that a body with flies has a lot of them. |

#### [Gear]

| Key | Type | Default | Range | Description (from the code) |
|---|---|---|---|---|
| `ChanceOfOne` | float | `0.5` | 0 to 1 | The chance a body has exactly 1 piece of gear (at a middling distance, if DistanceBonus is on). The four chances are separate shares; whatever the four leave over is the chance of none. The defaults add up to 1, so every body has gear. |
| `ChanceOfTwo` | float | `0.3` | 0 to 1 | The chance of 2. |
| `ChanceOfThree` | float | `0.15` | 0 to 1 | The chance of 3. |
| `ChanceOfFour` | float | `0.05` | 0 to 1 | The chance of 4. |
| `DistanceBonus` | float | `0` | 0 to 1 | How much distance from the main entrance changes those chances. 0 (default) = no change. 0.5 = half at the entrance, 1.5x at the furthest point (never more than certain in total). |
| `TicketScale` | float | `1000` | 1 to 1000000 | Each item gets TicketScale / price tickets in the draw, rounded down, and at least 1. Higher keeps the most expensive items further apart; lower gives all expensive items the same 1 ticket. |
| `MaxCopies` | int | `0` | 0 to 100 | The most of any one item on a moon (from this mod). 0 = no limit. |
| `MaxCharge` | float | `0.2` | 0 to 1 | The most battery charge found gear can have (0.2 = 20%). |
| `FarChargeShare` | float | `0.25` | 0 to 1 | At the furthest point from the main entrance, the most charge is this share of MaxCharge. 1 = distance doesn't matter. |
| `ListMode` | enum ListMode | `Blacklist` |  | Blacklist: the items in List never appear. Whitelist: only the items in List can. |
| `List` | string | (empty) |  | Item names separated by semicolons, used by ListMode. Spaces, capitals and punctuation don't matter. |
| `ExtraItems` | string | `Shotgun; Ammo; Kitchen knife; Fire Axe; Sledgehammer; Crowbar; Antique Sword; Sizable Scissors; Regal Scepter; Hand Hammer; Screw Wrench; Frying Pan; Empaleuse; Spooky shotgun; SCP-500; Padlock; Lighter; Scroll of Town Portal; Comically Large Spoon; Galvanized square steel; Bomb; Swag Baby; Hamster; Candy cane; Umbrella; Cane; Mailbox; Gumball Machine; ChainGun; Flame Thrower; Grenade Launcher; Nailgun; Rocket Launcher` |  | Items that count as gear though the store doesn't sell them, separated by semicolons. Ammo is the shotgun's shells. The rest come from other mods (UsualScrap, Boom_Scraps, Wesleys_Ememy_Variants, SCP500B, TerrasScrap, PremiumScraps, ReindogAndFriends and Bozoros); any you don't have are skipped. If two mods use the same name, only one of the items can be found. |
| `CompanyRnDGear` | enum RnDGear | `Unlocked` |  | With Company R&D (0.5.2 or later), which of its carried gear can be found. Unlocked: what CRD STORE sells now. All: gear you haven't unlocked yet too. Its price in CRD STORE is used for the draw, and also for the shotgun if it's included. List and Prices still count. |
| `Prices` | string | (empty) |  | Prices to use for the draw instead of the real ones, such as  Shovel=50; Jetpack=1500.  Anything without a store price uses 100 times what it usually sells for, unless it's listed here. |
| `MissingPrices` | string | `Ammo=60; ChainGun=2000; Flame Thrower=2000; Grenade Launcher=2000; Nailgun=2000; Rocket Launcher=2000` |  | Prices for items with no store price and no value, in the same form. Not used for anything that has either. |

#### [Mimics]

| Key | Type | Default | Range | Description (from the code) |
|---|---|---|---|---|
| `RaiseBodies` | bool | `true` |  | Mimics (Masked) that find a body can raise it as another mimic, which looks like the body did. Only bodies this mod added, never players'. With Mirage installed, see the settings under Mirage too. |
| `MaxRaised` | int | `3` | 0 to 64 | The most bodies raised after one landing. Raised bodies are extra monsters, on top of the moon's own limits. |
| `Chance` | float | `0.5` | 0 to 1 | The chance a mimic raises a body when it finds it. It can try the same body again after a minute. |
| `Distance` | float | `5` | 1 to 30 | How close a mimic has to be to find a body (m). It also has to see it. |
| `Delay` | float | `4` | 0 to 60 | How long after it's found a body gets up (seconds). Killing or stunning the mimic, or picking the body up, stops it. |
| `RaiseInShip` | bool | `true` |  | Mimics can raise bodies in the ship. Only ever while it's landed. |
| `RaisedCanRaise` | bool | `true` |  | Raised bodies can raise others, up to MaxRaised. |
| `RaiseDamagedBodies` | bool | `false` |  | Bodies that are missing a head, cut in half or too burnt to show a suit can be raised too. They look whole again once they're up. |

#### [Mirage]

| Key | Type | Default | Range | Description (from the code) |
|---|---|---|---|---|
| `RaiseBodies` | bool | `true` |  | Only matters with Mirage installed, like everything in this section. Mimics can raise bodies (RaiseBodies under Mimics has to be on too). If false, mimics are left entirely to Mirage. |
| `LooksFrom` | enum LookFrom | `Mirage` |  | Who decides how a raised body looks. Mirage: the same as any other mimic, as Mirage is set up. CrewExpendable: it keeps its own suit and cosmetics. |
| `Voices` | bool | `true` |  | Raised bodies can have the voices Mirage gives mimics. If false, raised bodies are silent; other mimics still talk. |
| `UseMiragesLimit` | bool | `true` |  | Nothing is raised if there would be more mimics than Mirage allows. Mirage can still spawn more itself later. If false, only MaxRaised under Mimics counts. |
| `LettersCanPickMimics` | bool | `false` |  | A found letter's warning can make the next monster a mimic, which changes how often they spawn. If false, that's left to Mirage, and letters only warn about mimics already waiting in a vent. |

#### [Remnants]

| Key | Type | Default | Range | Description (from the code) |
|---|---|---|---|---|
| `Bodies` | enum From | `Both` |  | Only matters with Remnants installed, like everything in this section. Whose bodies are used. If Remnants' bodies are used without its gear, they go where this mod's bodies would (its bodies normally go by its gear); with Both, half of those places get one of each mod's. |
| `Gear` | enum From | `Both` |  | Whose gear is found. Remnants' is scrap copies of store items; this mod's is the real items. This can't turn off Remnants' gear if its own 'Use legacy spawning' setting is on, as it's then part of the moon's normal scrap. |
| `LettersByTheirBodies` | bool | `true` |  | Remnants' bodies can have found letters near them too (with the same Chance). |
| `FamilyLettersForTheirBodies` | bool | `true` |  | Selling Remnants' bodies to the Company shows family letters too. |
| `MimicsRaiseTheirBodies` | bool | `true` |  | Mimics can raise Remnants' bodies too, with the same settings as this mod's. |

#### [Found letters]

| Key | Type | Default | Range | Description (from the code) |
|---|---|---|---|---|
| `Chance` | float | `0.5` | 0 to 1 | The chance a body has a letter on the ground near it, to pick up and read. 0 = none. |
| `SaveToTerminal` | bool | `true` |  | Letters found by bodies are saved to the ship's terminal once someone reads them (type LETTERS). They stay with the save. |
| `WarningChance` | float | `0.5` | 0 to 1 | The chance a found letter warns about a dangerous monster that will come in later, instead of saying where the most valuable scrap is. If one isn't possible, it uses the other. |
| `NotDangerous` | string | `Hoarding bug; Puffer; Lasso; Red pill` |  | Monsters found letters never warn about, by the game's own names, separated by semicolons. |

#### [Family letters]

| Key | Type | Default | Range | Description (from the code) |
|---|---|---|---|---|
| `Enabled` | bool | `true` |  | Selling a body this mod added to the Company shows a thank-you letter from their next of kin, after the receipt. They never appear any other way. |
| `MaxLetters` | int | `3` | 1 to 16 | The most letters after one sale. Each body gets one, up to this. |
| `LetterSeconds` | float | `9` | 2 to 60 | How long each letter stays on the screen. |

#### [Lore]

| Key | Type | Default | Range | Description (from the code) |
|---|---|---|---|---|
| `Enabled` | bool | `true` |  | Adds story to both kinds of letter. If false, found letters only have their hint, and family letters are plain thank-yous. |
| `Canon` | bool | `true` |  | Story based on what the game itself says. |
| `FillInTheGaps` | bool | `true` |  | This mod's own story about what the Company wants scrap for. The game never says. |
| `FanTheories` | bool | `true` |  | Fan theories, as rumours between workers. |
| `FoundLetterChance` | float | `0.75` | 0 to 1 | The chance a found letter also has some story after its hint. |
| `FamilyLetterChance` | float | `0.6` | 0 to 1 | The chance a family letter has some story in it instead of being a plain thank-you. |

#### [Moons] (made at run time)

`Moons.AddSettings()` binds two settings for every `SelectableLevel` with `spawnEnemiesAndScrap` in `StartOfRound.levels`,
modded moons included, the first time a lobby loads (and again when a moon appears later). The key is the moon's
`PlanetName` with characters a config key can't hold removed.

| Key | Type | Default | Range | Description (from the code) |
|---|---|---|---|---|
| `<Moon> amount` | float | `1` | 0 to 10 | How many bodies that moon gets, compared with usual. 0 = none, 2 = twice as many. |
| `<Moon> most` | int | `-1` | -1 to 64 | The most bodies on that moon. -1 = the usual MaxBodies. |

With LethalConfig installed, the 0.1.2 smoke test registered 98 settings (the 74 above plus the per-moon ones).

## How it works

### Source files (`src/CrewExpendable/`)

One class per file (a few small nested patch classes stay with the class they serve), grouped in folders by feature. Every
file uses the one namespace `CrewExpendable`.

| File | Job |
|---|---|
| `Plugin.cs` | `BaseUnityPlugin`: binds the config, registers LethalConfig items, registers the two items, runs `Harmony.PatchAll`, sets up the Remnants patches. In Debug builds only, also creates the self-test runner. |
| `Api.cs` | The public API: gear weights by category or item, set by other mods |
| **`Config/`** | |
| `Cfg.cs` | Every fixed setting (`Cfg`), and the `ListMode` and `RnDGear` choices. Only the host's settings count. |
| `LethalConfigSupport.cs` | Optional LethalConfig registration: sliders for ranged numbers, dropdowns for enums, checkboxes, text fields. Only touches LethalConfig types when it is installed. |
| **`Core/`** | |
| `Net.cs` | Named messages between host and clients (see [Networking](#networking)). |
| `StartPatch.cs` | The `StartOfRound.Start` patch: per-lobby setup. |
| `Findable.cs` | Clears LethalLib's `HideFlags` on spawned copies so the game's object searches, such as ship saving, find them. |
| **`Bodies/`** | |
| `BodyLook.cs` | What a body looks like (sent as JSON). |
| `CrewBody.cs` | The body item: model, settle/freeze, limp carrying, pose sync, save data. |
| `Looks.cs` | Host: chooses a look from a seed (suit, Suit Tailor design, kind of body, cosmetics, flies). Everyone: builds the model from `StartOfRound.playerRagdolls`, adds flies. |
| `Raise.cs` | Host: watches once a second for a Masked near a body, then raises it. Everyone: `Apply` puts the look on the new Masked. |
| `RaisedLook.cs` | Marks a raised body and keeps its look there. |
| **`Spawning/`** | |
| `Spawner.cs` | The landing patch, and placing bodies, letters and gear (host). |
| `Spots.cs` | Where bodies can go: the interior's floor area from the NavMesh, spots by walking distance from the main entrance and fire exits, picking one by weight, a place beside a body. |
| `GearSpawner.cs` | The gear that can be found (store, Company R&D, ExtraItems), and placing it with its charge. |
| `GearTable.cs` | Pure maths with no game types: ticket table, number of gear pieces, charge, number of bodies, risk step, seed packing. Compiled into `tools/table-test` as well. |
| `Moons.cs` | Per-moon settings, risk bonus, and the weight of each kind of body from the moon's spawn tables and `DeathsByMonster`. |
| `Uncounted.cs` | Keeps bodies and found gear out of the day's scrap numbers (marks them as already held, which the game only reads in EquipItem, so no patch there since 0.2.2; one patch for GeneralImprovements' total). |
| **`Letters/`** | |
| `CrewNote.cs` | The found-letter item (`CrewNote`): reading it, saving its lore. |
| `LetterHeight.cs` | The `FallToGround` patch that keeps letters on the floor. |
| `Words.cs` | A found letter's text: scrap hints and lore. Holds the random generator and lore filter the other letter classes share. |
| `Warnings.cs` | A found letter's warning about a monster, and the vent-pick patches that keep it true. |
| `FamilyLetters.cs` | The sale and receipt patches, and showing family letters after the receipt. |
| `Paper.cs` | The sheet of paper letters are shown on. |
| `LoreText.cs` | Loads and picks from `lore.json` (embedded as `CrewExpendable.lore.json`). Also compiled into `tools/table-test`. |
| `LetterLog.cs` | Read letters: saved with ES3 in the current save file under the key `CrewExpendable.Letters`, synced to clients, and the terminal patches for `LETTERS`. |
| **`Compat/`** | Optional integrations, each found by its BepInEx GUID and used by reflection or behind `NoInlining`, so none is needed. |
| `SuitTailor.cs` | Suit Tailor's designs (`Tailor`). |
| `Mirage.cs` | Mirage: who decides looks, voices and the mimic limit. |
| `CompanyRnD.cs` | Company R&D's carried gear (`CompanyRnDMod`). |
| `MoreCompany.cs` | MoreCompany cosmetics (`Cosmetics`). |
| `RemnantsMod.cs`, `Parts.cs` | Remnants integration and the pure logic of which mod's bodies and gear are used (`Parts` is also in `tools/table-test`). |
| **`Tests/`** | **Debug builds only** (`<Compile Remove="Tests\**">` in Release, plus `#if DEBUG` around the test hooks elsewhere). |
| `SelfTest.cs` | The in-game self-test's driver and results; its checks are in `SelfTest.Bodies.cs`, `SelfTest.Letters.cs`, `SelfTest.Raising.cs` and `SelfTest.OtherMods.cs` (one partial class). |
| `Runner.cs` | The object the self-test runs on. |

### Load

1. `Awake`: bind config, register with LethalConfig (if present), `CrewBody.Register()` and `CrewNote.Register()` build
   their prefabs in code (no asset bundle) and register them with LethalLib (`NetworkPrefabs.RegisterNetworkPrefab`,
   `Items.RegisterItem`). Both `Item`s are made with `requiresBattery = false` (new `Item`s default to having one).
   The letter gets `restingRotation = 0` so it lies flat.
2. `Harmony.PatchAll` applies the attribute patches below; `RemnantsMod.Setup` adds two manual prefixes if Remnants is loaded.

### Lobby (`StartOfRound.Start` postfix)

`Net.Init()` registers the named message handlers; `CrewBody.Borrow()` and `CrewNote.Borrow()` copy the icon, sounds and
carry settings from the game's own ragdoll item and the clipboard; `Raise.Watch()` starts; `LetterLog.Begin()` loads the
letter log (host) or asks the host for it (client); `Moons.AddSettings()` binds the per-moon settings.

### Landing (`RoundManager.GeneratedFloorPostProcessing` postfix, `Priority.Last`)

Runs after the interior, its scrap and its traps exist. Resets per-landing state (landing counter, the promised monster,
the raise count). On the host, waits 2 s, then `Spawner.Place()`:

1. Floor area = sum of NavMesh triangles below y = -80 (the interior); a modded interior elsewhere falls back to
   `insideAINodes.Count * 18` m2. The number of bodies comes from `GearTable.Bodies` (size curve between
   `SmallInterior` and `LargeInterior`, `Spread`, risk bonus, the moon's own settings).
2. Candidate spots are the inside AI nodes snapped to the NavMesh, with NavMesh path lengths to the main entrance and
   fire exits (straight-line distance in the mineshaft, where the elevator breaks the path). Spots too close to an
   entrance are dropped; the rest are weighted by the four `Weight*` settings and picked with `Spacing` between them.
3. Each body: `CrewBody.Spawn` with a seed that also packs the chosen kind of body (top 4 bits); a letter by `Chance`;
   gear by `GearTable.Pieces` and the ticket table. The letter and gear are chosen now but put down later
   (`GearSpawner.PlaceBy`): it waits (up to 12 s) for the bodies to fall and come to rest, then puts each piece on the floor
   0.8-1.4 m from where the body lies (`Spots.Beside`: on the NavMesh or a floor below, the same floor, no wall in between),
   at least 0.6 m from every one of the body's bones and 0.4 m from the other pieces. Before 0.1.5 they went down at the same
   time as the body, which could then fall on top of them and hide them. Scrap gear gets a value and is marked uncounted;
   battery gear gets its charge one second after spawning (`SyncBatteryServerRpc`). Gear is an ordinary networked item, so
   every player's game gets it from the host when it's spawned.
   An `ExtraItems` name that here only matches an item that can't be used and has no price or value (Lategame Upgrades' Bomb,
   a contract bomb) isn't gear: it's left out with one info line per game, instead of a warning every landing.
4. Remnants' bodies are placed or annotated according to `Parts` (see [Other mods](#other-mods)).

The random generator is seeded from `StartOfRound.randomMapSeed`, never the game's own `System.Random`s, so the moon's
scrap and enemy rolls are unchanged.

### Bodies: settle, freeze, sync

The host lets a new body fall as a ragdoll, then freezes it (kinematic rigidbodies, colliders off) and records the pose:
7 floats per bone (local position and rotation inside the item). The look and pose go to everyone in a `Look` message.
Clients ask (`Ask`) every 2 s until they have it, which also covers late joiners. Frozen bodies cannot jitter or end up
differently on different machines. Carried, a body hangs limp from one bone (local only); dropped, it falls locally and
the host sends the new resting pose. When the carrier goes through a door (the game moves player and item a long way at
once), the whole limp body is moved with them; before 0.1.5 its other bones stayed behind, and the body "ended up" about
200 m from its item when it was put down. Only the seed is saved (`GetItemDataToSave`); the host recomputes the look from it
on load, so a body keeps its kind of death even if loaded on another moon.

### Letters and warnings

- `CrewNote` text is written on first read on the host (`ReadAndKeep`), sent to the reader (`Note`), added to the log and
  broadcast (`Entry`). A letter from a save gets no new hint (the hint would be about another landing) and keeps its lore
  by key.
- Scrap hint: the most valuable scrap inside (not the apparatus or a modded apparatus, not bodies, not held, not in the ship), described relative to the way
  players face when they enter.
- Warning: a dangerous (not in `NotDangerous`) monster waiting in an occupied vent, else a promise: a type from the
  moon's indoor list that the game could still spawn (`InsideEnemyCannotBeSpawned`, rush day, power, before 70% of the
  day). While `AssignRandomEnemyToVent` runs, the `GetRandomWeightedIndex` postfix replaces the result with the promised
  type's index; the postfix on `AssignRandomEnemyToVent` clears the promise once a vent holds that type. The game's own
  random call still happens, so its sequence stays in step. With Mirage, mimics are never promised unless
  `LettersCanPickMimics` is on.

### Selling and family letters

`DepositItemsDesk.SellItemsOnServer` prefix sets a "real sale" flag on the host. The `HUDManager.DisplayCreditsEarning`
prefix records when the receipt opened; its postfix, on the host and only after a real sale, counts `CrewBody`s (and
Remnants' bodies if enabled) in `objectsSold`, picks letters and sends `Letters`. Every player waits for the 6.2 s receipt
animation to finish, then shows the letters one at a time for `LetterSeconds`.

### Raising

Host only, once a second while landed: for each able Masked (alive, not stunned, not in a kill animation) and each body
that can rise (settled, not held, not on the Company counter, a kind with a head and whole body unless
`RaiseDamagedBodies`), checks distance, height difference and a line of sight, rolls `Chance` at most once a minute per
pair, waits `Delay`, re-checks, then `RoundManager.SpawnEnemyGameObject` with the Masked's `EnemyType` at the body's
NavMesh position, despawns the body and sends `Raised`. Every player then sets `removedPowerLevel = true` on the new
Masked (raised bodies never count towards the moon's power), and, unless Mirage decides the look, sets
`allowSpawningWithoutPlayer`, inside/outside and the body's suit and cosmetics (`RaisedLook` re-applies them if something
changes them). With Mirage and `Voices = false`, the host calls Mirage's `MimicPlayer.ResetMimicPlayer()` by reflection.

### Networking

All traffic is Netcode for GameObjects **named messages** (`CustomMessagingManager`), JSON via Newtonsoft.Json, sent
`ReliableFragmentedSequenced`. Handlers ignore messages from anyone but the server where the host is the authority.

| Message | Direction | Content |
|---|---|---|
| `CrewExpendable.Ask` | client to host | a body's `NetworkObjectId`: send me its look |
| `CrewExpendable.Look` | host to clients | look, pose, value and resting position of a body |
| `CrewExpendable.Value` | host to clients | scrap value of a piece of found gear (and mark it uncounted) |
| `CrewExpendable.AskNote` | client to host | a letter's id: someone is reading it |
| `CrewExpendable.Note` | host to reader | the letter's text |
| `CrewExpendable.AskLog` | client to host | send me the letter log |
| `CrewExpendable.Log` | host to client | every saved letter |
| `CrewExpendable.Entry` | host to clients | one letter just added to the log |
| `CrewExpendable.Letters` | host to clients | family letters to show after the receipt, and for how long |
| `CrewExpendable.Raised` | host to clients | a new Masked's id, the body's look, outside or not, whether to keep the look |

The game's `SyncScrapValuesClientRpc` is deliberately **not** used for found gear: it resets the moon's scrap totals.
Bodies and letters are ordinary networked items otherwise (LethalLib network prefabs), so spawning, carrying and despawning
use the game's own sync. Like the game's own items, their `NetworkObject` has `AutoObjectParentSync` off (since 0.2.1): the game
parents items itself on every player's game (`GrabObjectClientRpc` moves a picked-up item under `spawnedScrapContainer` or the
ship), and with parent sync on, Netcode refused that on clients with "Only the server can reparent NetworkObjects".

**Host-only:** placing everything, choosing looks, letter text, promises, raising, sale detection, saving the letter log.
**Everyone:** building models from the look, uncounting, showing letters, applying a raised look.

### Saving

- Bodies: one int (seed and kind) through the game's `saveItemVariable`.
- Letters on the floor: one int (lore key); letters from a save get no new hint.
- Letter log: ES3 key `CrewExpendable.Letters` in the save file (JSON). Read on lobby start by the host.

### Assets

None shipped. Both items are built in code from the game's own objects at run time: the player ragdoll prefabs, the
ragdoll item's icon and sounds, the clipboard's icon and sounds, the game's fly particle prefabs. The only resource is the
embedded `lore.json`. The release package is the DLL plus `README.md`, `CHANGELOG.md`, `LICENSE`, `icon.png` and
`manifest.json`.

## Patched game methods

Generated from the built **Release** DLL (0.1.3) with a Mono.Cecil patch inventory tool and cross-checked against the
`[HarmonyPatch]` attributes and `harmony.Patch` calls in the source. All are Harmony patches; there are **no MonoMod hooks**
(`On.`/`IL.`/`Hook`) and **no transpilers**. 11 game methods, 14 patches.

| Game method | Patch | Can skip the original? | Patch class | Why |
|---|---|---|---|---|
| `StartOfRound::Start` | Postfix | No | `StartPatch` | Per-lobby setup: message handlers, borrow icons and sounds, start the raise watcher, load or request the letter log, per-moon settings. |
| `Terminal::Start` | Postfix | No | `LetterLog.TerminalPatch.AddToHelp` | Adds `>LETTERS` to the terminal's HELP page (once). |
| `Terminal::ParsePlayerSentence` | Prefix | **Yes**, only when the typed word is `letter`/`letters` and no confirm/deny page is waiting; then it returns its own `TerminalNode` | `LetterLog.TerminalPatch.Parse` | The `LETTERS` and `LETTERS <n>` terminal pages. Every other input goes to the game. |
| `RoundManager::SyncScrapValuesClientRpc` | Postfix (`Priority.Last`, `HarmonyAfter` GeneralImprovements) | No | `Uncounted.TotalPatch` | Only acts if GeneralImprovements has a postfix there (it recounts all scrap outside the ship): subtracts bodies' and found gear's value from `totalScrapValueInLevel` again. |
| `RoundManager::GeneratedFloorPostProcessing` | Postfix (`Priority.Last`) | No | `Spawner.LandingPatch` | Per-landing reset; on the host, starts placing bodies, letters and gear. |
| `RoundManager::AssignRandomEnemyToVent` | Prefix | No | `Warnings.AssignPatch` | Sets a flag while a vent is being assigned and a letter has promised a monster. |
| `RoundManager::AssignRandomEnemyToVent` | Postfix | No | `Warnings.AssignPatch` | Clears the promise once a vent got the promised type. |
| `RoundManager::AssignRandomEnemyToVent` | Finalizer | No (returns nothing, rethrows nothing) | `Warnings.AssignPatch` | Clears the flag even if the method throws. |
| `RoundManager::GetRandomWeightedIndex` | Postfix | No (overrides `__result`) | `Warnings.PickPatch` | Only during `AssignRandomEnemyToVent` with a promise: returns the promised monster's index if the game would allow it to spawn. The original's random draw still runs. |
| `DepositItemsDesk::SellItemsOnServer` | Prefix | No | `FamilyLetters.SalePatch` | Host: marks that a real sale happened, so family letters never follow a receipt shown for any other reason. |
| `HUDManager::DisplayCreditsEarning` | Prefix | No | `FamilyLetters.ReceiptPatch` | Records when the receipt opened, so letters show after it. |
| `HUDManager::DisplayCreditsEarning` | Postfix | No | `FamilyLetters.ReceiptPatch` | Host, after a real sale: counts bodies in `objectsSold`, picks family letters and sends them. |
| `GrabbableObject::FallToGround` | Postfix | No | `LetterHeight` | Letters only (`CrewNote`), not on the just-spawned call: adds the 4 cm the game adds for dropped items but not for spawned ones, so letters don't sink into the floor. |

**Other mods' methods** (patched at run time only when Remnants is loaded, via `harmony.Patch`; not in the attribute list,
so the inventory tool does not see them; unpatched again if any member is missing):

| Method | Patch | Can skip the original? | Why |
|---|---|---|---|
| `Remnants.Behaviours.SpawnRemnantItemsBehaviour::SpawnRemnantItems(RoundManager)` | Prefix | **Yes**, when `[Remnants] Gear = CrewExpendable` | Skips Remnants' gear, and clears its `BodySpawnPositions` so it puts no bodies by gear that wasn't placed. |
| `Remnants.Behaviours.SpawnBodiesBehaviour::SpawnBodiesOnPositions(List<Vector3>, bool)` | Prefix | **Yes**, when `[Remnants] Bodies = CrewExpendable` | Skips Remnants' bodies. Crew Expendable also calls this method itself to have Remnants place bodies at its own spots. |

**Reflection only (no patch):** Company R&D's `CompanyRnD.Api.GetCarriedGear`, `GetPrice`, `HasCharge`; Suit Tailor's
`SuitTailor.Api.GetDesigns`, `Paint`, `SuitName`; Mirage's `MimicPlayer.ResetMimicPlayer`; Remnants'
`BodySuitBehaviour.saveSuitIndex`. Other game methods called directly (not patched) include
`RoundManager.SpawnEnemyGameObject`, `GrabbableObject.SetScrapValue`, `GrabbableObject.SyncBatteryServerRpc`,
`RoundManager.InsideEnemyCannotBeSpawned` and `RoundManager.GetNavMeshPosition`.

## Other mods

All optional except LethalLib; all found by GUID through `BepInEx.Bootstrap.Chainloader` and used by reflection (or, for
MoreCompany, from a nested class that is only JIT-compiled when it is installed), so none is needed at run time.
Soft dependencies declared with `[BepInDependency]` set the load order.

| Mod (GUID) | What Crew Expendable does with it |
|---|---|
| LethalLib (`evaisa.lethallib`) | **Required.** Network prefabs and item registration. |
| LethalConfig (`ainavt.lc.lethalconfig`) | Every setting gets a control with its description; per-moon settings are added once a lobby has loaded. All marked restart-required. |
| MoreCompany (`me.swipez.melonloader.morecompany`) | Random cosmetics on bodies (`CosmeticRegistry`, `CosmeticApplication`), with colliders removed from them (some holsters made physics errors on falling bodies). Respects MoreCompany's own dead-body cosmetics setting. Referenced at build time only. |
| Suit Tailor (`nine78.suittailor`, 0.2.1+) | Its public `SuitTailor.Api`: the host's presets and (with `SavedSuits`) saved designs as share codes, painted on every player's game. Its own "Tailored Suit" is banned on bodies, as it shows each player's own design. |
| Company R&D (`nine78.companyrnd`, 0.5.2+) | Its public `CompanyRnD.Api`: carried gear and CRD STORE prices for the gear table (`CompanyRnDGear`), and whether an item's battery is real charge. |
| Mirage (`qwbarch.Mirage`) | Not patched. By default Mirage decides a raised body's look and voice, its `MaxCount` (read from the per-moon copy of the mimic `EnemyType` it makes) limits raising, and letters never promise a mimic. All five `[Mirage]` settings change this. |
| Remnants (`KawaiiBone.Remnants`, made for 1.4.4) | Two prefixes above, `SpawnBodiesOnPositions` called directly, its bodies (`BodySuitBehaviour`) eligible for letters, family letters and raising per `[Remnants]`. A different version with missing members logs a warning and both mods run unchanged. |
| ModelReplacementAPI (`meow.ModelReplacementAPI`) | Its private list of replaced suits (`ModelReplacement.ModelReplacementAPI.RegisteredModelReplacements`) is read the first time a body's look is chosen, so bodies skip those suits unless `ModelReplacerSuits` is on. The class is found with `Core/TypeFinder.cs` (each loaded assembly is asked for that one name; 0.3.2), not `AccessTools.TypeByName`, which lists every type of every loaded mod. Not a declared dependency. |
| GeneralImprovements (`ShaosilGaming.GeneralImprovements`) | `Uncounted.TotalPatch` removes our items from the total it recomputes. Not a declared dependency. |
| Mods adding store items or `ExtraItems` | Any store item whose class overrides `ItemActivate` joins the gear table; `ExtraItems` names are matched against `StartOfRound.allItemsList` (items registered outside it, such as UsualScrap's through DawnLib, are skipped). If two items share a name, the store's wins, then usable ones, then ones with a price or value. |

Everyone in a lobby needs the mod, at the same version (the named messages and the item prefabs must match).

## Public API (for other mods)

`CrewExpendable.Api` (public static class, since 0.3.0) lets another mod change how often each
piece of gear is found by the bodies. Use it as a soft dependency (`[BepInDependency("nine78.crewexpendable",
BepInDependency.DependencyFlags.SoftDependency)]`, and only touch the class when the plugin is loaded).

Every body draws its gear from one ticket table (cheaper gear has more tickets: `TicketScale / price`). A weight multiplies
an item's tickets: 2 makes it twice as likely against the rest, 0 leaves it out. It changes the mix, not how many pieces a
body has (that's `One`..`Four` and `FarBonus`). Weights from different mods, and an item's category and item weights,
multiply together. Changes apply from the next landing; only the host's weights count, since the host places the gear.

| Member | What it does |
|---|---|
| `SetCategoryWeight(owner, category, multiplier)` | Weights every item in a category. `owner` is your mod's name or GUID; the same owner and category again replaces it. 0 to 10000. |
| `SetItemWeight(owner, itemName, multiplier)` | Weights one item by `Item.itemName`. |
| `ClearWeights(owner)` | Removes all of one owner's weights. |
| `AddToCategory(category, itemName)` | Puts an item in a category (your own, or a built-in one, e.g. a modded weapon). |
| `CategoriesOf(itemName)` | The categories an item is in (after the host's first landing). |
| `WeightOf(itemName)` | The combined multiplier an item gets. |
| `Chances()` | Each item's share of the draws in the newest table (0 to 1). |
| `BuiltInCategories`, `Weapons`, `Flashlights`, `WalkieTalkies`, `Battery` | The built-in category names. |

Names are matched without case, spaces or punctuation, and a trailing "s" is ignored (`"Walkie-talkies"` = `"walkie talkie"`).
Ammo is never drawn on its own: each shotgun comes with `ShotgunShells` (2) of the ammo it takes (`GunAmmo.ammoType` =
`ShotgunItem.gunCompatibleAmmoID`), so ammo has no category. Built-in categories: **weapons** (`Item.isDefensiveWeapon` except ammo, which the game marks as one, or a `Shovel`, `KnifeItem`, `ShotgunItem`, `PatcherTool` (zap gun)
or `StunGrenadeItem`), **flashlights** (`FlashlightItem`), **walkietalkies** (`WalkieTalkie`), **battery**
(`Item.requiresBattery`). Every item is also in a category named after each of its item classes up to `GrabbableObject`
(`JetpackItem`, `Shovel`, a modded class...), so modded types can be weighted without a list.

```csharp
CrewExpendable.Api.SetCategoryWeight("MyMod", CrewExpendable.Api.Weapons, 3f); // weapons 3 times as likely
CrewExpendable.Api.SetItemWeight("MyMod", "Jetpack", 0f);                       // never a jetpack
```

The gear table in the log shows each weighted item as `(xN)`, and lists the items weight 0 left out.

## Building

Requirements: .NET SDK (the project targets `netstandard2.1`), the game installed, and a mod-manager profile with BepInEx
and LethalLib. Paths are MSBuild properties in `src/CrewExpendable/CrewExpendable.csproj`:

| Property | Default | Used for |
|---|---|---|
| `GameManaged` | `C:\Program Files (x86)\Steam\steamapps\common\Lethal Company\Lethal Company_Data\Managed` | `Assembly-CSharp` (publicized with `BepInEx.AssemblyPublicizer.MSBuild`), Unity, Netcode, Newtonsoft.Json |
| `Profile` | a Thunderstore Mod Manager profile | `BepInEx.dll`, `0Harmony.dll`, `LethalLib.dll` |
| `LethalConfigDll` | `LethalConfig.dll` in a profile; falls back to a second profile if the first is missing | LethalConfig types (soft dependency, not shipped) |
| `MoreCompanyDll` | MoreCompany 1.14.0 from the mod manager's cache, or a profile | MoreCompany types (build only) |

Any of them can be overridden on the command line or as environment variables, e.g. `dotnet build -c Release src/CrewExpendable -p:Profile=...`.

| Configuration | Contents | Used by |
|---|---|---|
| **Release** | What ships. `Tests/` is removed from compilation and every test hook is behind `#if DEBUG`. | `tools/package_release.py` |
| **Debug** | Release plus the in-game self-test (`Tests/`: `SelfTest`, the `Runner` object, `Mirage.Pretend` and the other test helpers). | `tools/selftest.sh` |

No debug symbols are produced (`DebugType none`, so no local paths end up in the DLL), and **the build never copies the
DLL into a profile**; only `tools/selftest.sh` copies a Debug build into the test profile it names.

**Packaging:** `python -I tools/package_release.py` checks that the version matches in the csproj, `Plugin.cs` and
`release/CHANGELOG.md`, builds Release, **decompiles the whole DLL with `ilspycmd` and refuses to package if any test-code
pattern is found** (`SelfTest`, `--ce-`, `Runner`, `Pretend`, the self-test helpers), checks the DLL is newer than every
source, writes `release/CrewExpendable-<version>.zip` (never overwrites an existing one), verifies the zip holds only the
six expected files, and scans it for private names. `python -I tools/package_release.py --check <dll>` runs only the
test-code check. The 0.1.3 Release DLL passes it.

Other tools: `tools/read_game.py` (reads store prices and values from the game files), `tools/check_lore.py`,
`tools/table-test`, `tools/make_icon.py`.

## Testing

**Nobody has played it with other people yet: human multiplayer play hasn't been done.** Every run below was our own
automated check in the game, on Lethal Company v81, on one Windows PC, with one player (the host), plus a separate smoke
test. They are not proof that it works in a real game with friends. 0.1.0 and 0.1.1 went through the full self-test;
0.1.2 only added LethalConfig support and was checked with the smoke test; 0.1.3 is the same code as 0.1.2 without the
test code. **0.2.0** passed the full self-test (79/79) with Modpack Builder's Core essentials, and its release build passed a
two-client LAN smoke test with them.

**0.3.2** (2026-12-24) was built and checked in code only: **not run in the game**. It changes no behaviour on purpose
(the ModelReplacementAPI lookup, the Company counter looked for at most once a second in `CrewBody.OnCounter`, no new
lists in `RaisedLook` and `Cosmetics.WearMimic`, one settings-file write at start-up). To check: the self-test
(`tools/selftest.sh`), with its `mrapi` profile for the model-replacer suit checks, and the counter checks (a body sold at
the Company lies flat and is not raised).

**Help test it with two players:** [how to test](https://9-7-8.github.io/LC_CrewExpendable/test-logs/HOW-TO-TEST.html)
gives the mods to install, who does what, and where to send the logs.

**Automated two-client LAN checks:** [test-logs/](test-logs/) holds runs where two copies of the game on one PC connect over
LAN, driven by a test plugin; each folder has a `summary.md`. They catch basic multiplayer errors; they are our own
automated checks, not human play, and don't count as a multiplayer test.

### How a self-test run works

1. `sh tools/selftest.sh [profile] [mods|mirage|remnants|rnd|pack|plain] [moon]` builds the mod in **Debug**, copies it
   into the named test profile and starts the game through Steam with `--ce-selftest` (plus flags for the chosen mix of
   mods). It refuses to start if the game is already running, or with less than 5.5 GB of memory free.
2. The driver (`src/CrewExpendable/Tests/SelfTest*.cs`) hosts a LAN game on a throwaway save and lands on a moon: Titan for most
   runs, Experimentation for the modpack runs.
3. It checks from inside the game: how many bodies were placed and where, their looks (saved and loaded again), their gear
   and charge, carrying them, found letters (written when read, saved to `LETTERS`, lying flat), a simulated sale at the
   counter followed by the family letter, mimics raising bodies and the limits on that, and that bodies and found gear stay
   out of the day's scrap totals. With other mods installed, it adds checks for them (MoreCompany cosmetics, Suit Tailor
   suits, Company R&D gear, Mirage's limit and settings, Remnants' settings). It also takes the pictures in `docs/pictures/`.
4. It writes every check, passed or failed, to `BepInEx/CrewExpendable-selftest.txt` in the profile and quits; the script
   prints that file.

Without the game: `dotnet run --project tools/table-test` checks the draws, letters and Remnants choices (it compiles
`GearTable.cs`, `LoreText.cs` and `Parts.cs` directly), and `python -I tools/check_lore.py` checks `lore.json` against the
game's own files (needs `pip install UnityPy` and the game installed). Mirage can record from the microphone while the game
is open, so test with Mirage in a test profile.

The 0.1.2 smoke test is a separate automated run: start the game, reach the main menu, start a new save, land on
Experimentation, die, let the ship take off, and be alive again in orbit (6 steps), then read the log for errors and
exceptions.

### Not tested

- playing with other people, including how Mirage's voices sound on raised bodies
- selling a body at the real counter (only a simulated sale)
- quitting and reloading a whole save, and losing the whole crew
- raising bodies in the ship
- modded moons, and mods other than Mirage that change mimics
- what the weapons and tools from other mods in `ExtraItems` do. Boom_Scraps' heavy guns could be picked up and used
  without errors (LethalThings' Rocket Launcher was used in place of theirs), but nobody has checked that they work properly
- landing normally with each mix of Remnants settings, and the end-of-day total with Remnants
- the LethalConfig menu itself, opened and changed by hand
- the 0.1.3 Release DLL in the game (0.2.0's Release DLL was run in the two-client LAN smoke test)

### Summary

| Date | Version | Other mods installed | Result |
|---|---|---|---|
| 2026-11-28 | 0.1.0, while being built | None (only LethalLib), or MoreCompany and Suit Tailor; Titan | 7 runs: 23/23, 15/18, 27/27, 40/41, 57/57, 48/50, 66/66. Fixed on the way: a kind of body made of loose pieces vanished (that kind was removed), letters couldn't be used twice (new items need a battery by default), and the test once grabbed a ladder instead of a body |
| 2026-11-28 | 0.1.0 | Mirage 1.29.1 (with its dependencies), MoreCompany, Suit Tailor; Titan | 65/66: a second body was raised at Mirage's limit on mimics. Fixed, then 72/72, and 77/77 with the Mirage settings |
| 2026-11-28 | 0.1.0 | Remnants 1.4.4, MoreCompany, Suit Tailor; Titan | 72/73. Every Remnants check passed (all 9 mixes of settings, letters, a pretend sale, raising). The failure was the order of the test's own steps; that was fixed but not run again |
| 2026-11-28 | 0.1.0 | Company R&D 0.5.2, MoreCompany, Suit Tailor; Titan | 81/81, then 83/83 after a change to how gear is chosen |
| 2026-11-28 | 0.1.0 | A copy of a whole modpack (171 plugins); Experimentation | 60/63. Found two real bugs: GeneralImprovements counted the bodies in the scrap total, and MoreCompany holster cosmetics caused physics errors on falling bodies. Both fixed, then 63/64. The one failure left: 7 UsualScrap items weren't in the game's item list, so they're skipped |
| 2026-11-29 | 0.1.1 | Without Mirage | 67/67 twice. The size of a letter in the game showed it was standing on its edge; fixed, then 68/68 with a check that every letter lies flat |
| 2026-12-01 | 0.1.2 | LethalConfig, Coroner, Company R&D 0.5.4, Pegasus in a Jar 0.1.1, Collider Fix 0.1.1, Firing & Team Wipe Patcher 0.1.1 | Smoke test: 6 of 6 steps, 0 errors, 0 exceptions. All 98 Crew Expendable settings were registered with LethalConfig. The full self-test wasn't run again |
| 2026-12-06 | 0.2.0 | Modpack Builder's Core essentials (MoreCompany, LethalLib, ReservedItemSlotCore, ReservedFlashlightSlot, InputUtils, LethalLevelLoader, Lategame Upgrades, HookGenPatcher, LethalConfig, FixPluginTypesSerialization, Coroner, MonoDetour, CSync, Interactive Terminal API, Modpack Harmonizer 0.1.11), Suit Tailor 0.4.0, Blame Finder; Experimentation | Self-test 79/79 after fixing two test faults (first run 77/79, see the full table), and a two-client LAN smoke test with the release build: 0 differences, no errors from Crew Expendable |

<details>
<summary>Every test run (35), copied from TESTING.md</summary>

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

</details>

Source: [TESTING.md](TESTING.md).

## Known limits

- **No human multiplayer test yet.** Client-side code paths (late join, look requests, letters on clients) have only run in
  the automated LAN checks.
- Everyone needs the mod; a client without it gets unknown network prefabs.
- Raised bodies are extra Masked on top of the moon's limits (capped by `MaxRaised`, and by Mirage's `MaxCount` when
  Mirage is installed). Masked spawned later by the game or Mirage can still exceed Mirage's limit after a raise.
- A promised monster is only forced through the game's own vent assignment; if nothing more can spawn, or the crew leaves
  first, it never comes.
- `ExtraItems` only works for items in `StartOfRound.allItemsList`; items registered elsewhere (UsualScrap through DawnLib)
  are skipped. Names that two mods share resolve to one item.
- Remnants support was written against 1.4.4; with `Use legacy spawning` on in Remnants, its gear is part of the moon's
  scrap and can't be turned off here.
- When the whole crew dies, bodies in the ship are lost like any scrap (from the game's code; not tested). Store gear,
  paper letters in the ship and the terminal's letter log are kept.
- Interiors that aren't below y = -80 fall back to an estimated floor area from the AI node count.

## Licence and credits

GPL-3.0 ([LICENSE](LICENSE)), like the author's other mods (Company R&D, Suit Tailor, LazyMoons).

No code from Mirage (CC BY-NC-ND 4.0), Remnants (MIT) or MoreCompany is included; with those mods installed it calls into
the user's own installed copies. Models, sounds, icons and particles are the game's own, borrowed at run time, not
redistributed. Built with BepInEx, Harmony, LethalLib and Netcode for GameObjects. This is an unofficial fan mod, not
connected to the game's developer.
