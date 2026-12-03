using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace CrewExpendable
{
    /// <summary>Crew Expendable: the bodies of earlier crews, and what they were carrying, on the moons.
    /// The host decides everything and tells the other players.</summary>
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency("ainavt.lc.lethalconfig", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("evaisa.lethallib")]
    [BepInDependency("me.swipez.melonloader.morecompany", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("nine78.suittailor", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("KawaiiBone.Remnants", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("qwbarch.Mirage", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("nine78.companyrnd", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "nine78.crewexpendable", Name = "Crew Expendable", Version = "0.1.3";
        internal static ManualLogSource Log;
        internal static Cfg C;

        void Awake()
        {
            Log = Logger;
            C = new Cfg(Config);
            LethalConfigSupport.TryRegister(Config, "Dead earlier crews, with their gear and letters, on the moons. Per-moon settings appear once a game has started.", Logger);
            CrewBody.Register();
            CrewNote.Register();
            var harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);
            RemnantsMod.Setup(harmony);
#if DEBUG // the self-test is only in Debug builds (tools/selftest.sh); release builds have no test code
            var runner = new UnityEngine.GameObject("CrewExpendable.Runner");
            DontDestroyOnLoad(runner);
            runner.hideFlags = UnityEngine.HideFlags.HideAndDontSave;
            SelfTest.Start(runner.AddComponent<Runner>()); // only with --ce-selftest
#endif
            Log.LogInfo($"{Name} {Version} loaded");
        }
    }

#if DEBUG
    internal class Runner : UnityEngine.MonoBehaviour { }
#endif

    internal enum ListMode { Blacklist, Whitelist }

    internal enum RnDGear { None, Unlocked, All }

    /// <summary>Only the host's settings count.</summary>
    internal class Cfg
    {
        public ConfigEntry<int> MaxBodies, SmallInterior, LargeInterior, MinValue, MaxValue, MaxCopies, MaxCosmetics;
        public ConfigEntry<float> SizeCurve, Spread, Spacing, MinFromMain, MinFromFire, NearMain, FarMain, NearFire, FarFire;
        public ConfigEntry<float> FliesChance, HeavyFliesChance, TailorChance, CosmeticsChance;
        public ConfigEntry<float> One, Two, Three, Four, FarBonus, TicketScale, MaxCharge, FarCharge;
        public ConfigEntry<float> NoteChance, WarningChance, LetterSeconds, LoreNoteChance, LoreLetterChance;
        public ConfigEntry<int> MaxLetters, RaiseMax;
        public ConfigEntry<bool> Raise, RaiseInShip, RaisedCanRaise, RaiseAnyBody, KeepOnTerminal;
        public ConfigEntry<float> RaiseChance, RaiseDistance, RaiseDelay;
        public ConfigEntry<float> RiskBonus, PlainChance, OtherDeaths;
        public ConfigEntry<RnDGear> RnDGear;
        public ConfigEntry<bool> MatchMonsters;
        public ConfigEntry<LookFrom> MirageLook;
        public ConfigEntry<bool> MirageRaise, MirageVoices, MirageLimit, MirageLetters;
        public ConfigEntry<From> RemnantsBodies, RemnantsGear;
        public ConfigEntry<bool> RemnantsLetters, RemnantsFamily, RemnantsRaise;
        public ConfigEntry<string> DeathsByMonster;
        public ConfigEntry<bool> Letters, Lore, LoreCanon, LoreGap, LoreTheory;
        public ConfigEntry<string> NotDangerous;
        public ConfigEntry<bool> LockedSuits, Variants, SavedSuits;
        public ConfigEntry<string> BannedSuits, List, Extra, Prices, MissingPrices;
        public ConfigEntry<ListMode> Mode;

        public readonly ConfigFile Config;

        public Cfg(ConfigFile c)
        {
            Config = c;
            ConfigEntry<float> F(string s, string k, float v, float lo, float hi, string d) => c.Bind(s, k, v, new ConfigDescription(d, new AcceptableValueRange<float>(lo, hi)));
            ConfigEntry<int> I(string s, string k, int v, int lo, int hi, string d) => c.Bind(s, k, v, new ConfigDescription(d, new AcceptableValueRange<int>(lo, hi)));

            const string B = "Bodies";
            MaxBodies = I(B, "MaxBodies", 16, 0, 64, "The most bodies on one moon, in the largest interiors. 0 = none.");
            SmallInterior = I(B, "SmallInterior", 1500, 0, 100000, "Interiors with this much floor (m2) or less get about 0 bodies. The log shows each interior's floor when you land. Measured in v81: Experimentation 2700, Vow 4900, March 5400, Rend 5600, Titan 6800-8200.");
            LargeInterior = I(B, "LargeInterior", 8000, 1, 100000, "Interiors with this much floor (m2) or more get about MaxBodies.");
            SizeCurve = F(B, "SizeCurve", 1f, 0.1f, 5f, "How the number grows between those sizes. 1 = evenly, above 1 = fewer in medium interiors, below 1 = more.");
            Spread = F(B, "Spread", 0.25f, 0f, 1f, "How random the number is, as a share of MaxBodies. 0 = always the same for the same size.");
            RiskBonus = F(B, "RiskBonus", 0.1f, 0f, 2f, "How many more bodies each risk level above D adds: 0.1 = 10% more each (C 10%, B 20%, up to S++ 60%), never above MaxBodies. 0 = risk doesn't matter. Each moon also has its own settings under Moons.");
            Spacing = F(B, "Spacing", 4f, 0f, 50f, "Bodies are at least this far apart (m).");
            MinFromMain = F(B, "MinFromMainEntrance", 10f, 0f, 500f, "Bodies are at least this far from the main entrance (m, walking).");
            MinFromFire = F(B, "MinFromFireExits", 5f, 0f, 500f, "Bodies are at least this far from any fire exit (m, walking).");
            NearMain = F(B, "WeightNearMainEntrance", 1f, 0f, 100f, "How likely spots nearest the main entrance are, compared with WeightFarFromMainEntrance. Spots in between are in between.");
            FarMain = F(B, "WeightFarFromMainEntrance", 1f, 0f, 100f, "How likely spots furthest from the main entrance are.");
            NearFire = F(B, "WeightNearFireExits", 1f, 0f, 100f, "How likely spots nearest a fire exit are (multiplied with the main entrance's weight).");
            FarFire = F(B, "WeightFarFromFireExits", 1f, 0f, 100f, "How likely spots furthest from a fire exit are.");
            MinValue = I(B, "MinValue", 5, 1, 10000, "The least a body is worth.");
            MaxValue = I(B, "MaxValue", 20, 1, 10000, "The most a body is worth.");

            const string L = "Looks";
            LockedSuits = c.Bind(L, "LockedSuits", true, "Bodies can wear suits you haven't unlocked.");
            BannedSuits = c.Bind(L, "BannedSuits", "", "Suits bodies never wear, by name, separated by semicolons.");
            TailorChance = F(L, "SuitTailorChance", 0.4f, 0f, 1f, "With Suit Tailor (0.2.1 or later), the chance a body wears one of its suits instead of one from the game or a suit mod.");
            SavedSuits = c.Bind(L, "SavedSuits", true, "Suit Tailor suits can include the host's saved ones, not just presets. Players' games are sent the suit's name too.");
            CosmeticsChance = F(L, "CosmeticsChance", 0.6f, 0f, 1f, "With MoreCompany, the chance a body wears cosmetics. MoreCompany's own setting for cosmetics on dead bodies still counts.");
            MaxCosmetics = I(L, "MaxCosmetics", 3, 1, 7, "The most cosmetics on one body.");
            Variants = c.Bind(L, "CausesOfDeath", true, "Bodies can look burnt, electrocuted, scratched and so on (the game's own kinds of body). If false, they're always whole.");
            PlainChance = F(L, "PlainChance", 0.5f, 0f, 1f, "The chance a body is the plain kind, with nothing to show how they died. The rest are the other kinds.");
            MatchMonsters = c.Bind(L, "MatchMonsters", true, "The other kinds match the moon's monsters: the more often a monster spawns there, the more bodies it leaves. If false, every kind is equally likely everywhere.");
            OtherDeaths = F(L, "OtherDeaths", 0.02f, 0f, 1f, "With MatchMonsters, the weight every kind has even if nothing on the moon causes it. Each monster's weight is its share of the moon's spawns (0 to 1). 0 = only kinds that moon's monsters cause.");
            DeathsByMonster = c.Bind(L, "DeathsByMonster", "Girl=HeadBurst; Spring=Spring; Red Locust Bees=Electrocuted; RadMech=Burnt; Clay Surgeon=SlicedInHalf; Bush Wolf=HeadGone; Feiopar=Scratched; Cadaver Bloom=Flowers; Cadaver Growths=Flowers", "Which kind of body each monster leaves, as Monster=Kind, separated by semicolons. Monsters use the game's own names, and modded ones can be added. Kinds: HeadBurst, Spring, Electrocuted, Burnt, SlicedInHalf, HeadGone, Scratched, Flowers. Other monsters leave plain bodies.");
            FliesChance = F(L, "FliesChance", 0.5f, 0f, 1f, "The chance that a body has attracted flies. The rest are fresh.");
            HeavyFliesChance = F(L, "HeavyFliesChance", 0.35f, 0f, 1f, "The chance that a body with flies has a lot of them.");

            const string G = "Gear";
            One = F(G, "ChanceOfOne", 0.25f, 0f, 1f, "The chance a body has 1 piece of gear, at a middling distance. Whatever is left over is the chance of none.");
            Two = F(G, "ChanceOfTwo", 0.125f, 0f, 1f, "The chance of 2.");
            Three = F(G, "ChanceOfThree", 0.0625f, 0f, 1f, "The chance of 3.");
            Four = F(G, "ChanceOfFour", 0.03125f, 0f, 1f, "The chance of 4.");
            FarBonus = F(G, "DistanceBonus", 0.5f, 0f, 1f, "How much distance from the main entrance changes those chances. 0.5 = half at the entrance, 1.5x at the furthest point. 0 = no change.");
            TicketScale = F(G, "TicketScale", 1000f, 1f, 1000000f, "Each item gets TicketScale / price tickets in the draw, rounded down, and at least 1. Higher keeps the most expensive items further apart; lower gives all expensive items the same 1 ticket.");
            MaxCopies = I(G, "MaxCopies", 0, 0, 100, "The most of any one item on a moon (from this mod). 0 = no limit.");
            MaxCharge = F(G, "MaxCharge", 0.2f, 0f, 1f, "The most battery charge found gear can have (0.2 = 20%).");
            FarCharge = F(G, "FarChargeShare", 0.25f, 0f, 1f, "At the furthest point from the main entrance, the most charge is this share of MaxCharge. 1 = distance doesn't matter.");
            Mode = c.Bind(G, "ListMode", ListMode.Blacklist, "Blacklist: the items in List never appear. Whitelist: only the items in List can.");
            List = c.Bind(G, "List", "", "Item names separated by semicolons, used by ListMode. Spaces, capitals and punctuation don't matter.");
            Extra = c.Bind(G, "ExtraItems", "Shotgun; Ammo; Kitchen knife; Fire Axe; Sledgehammer; Crowbar; Antique Sword; Sizable Scissors; Regal Scepter; Hand Hammer; Screw Wrench; Frying Pan; Empaleuse; Spooky shotgun; SCP-500; Padlock; Lighter; Scroll of Town Portal; Comically Large Spoon; Galvanized square steel; Bomb; Swag Baby; Hamster; Candy cane; Umbrella; Cane; Mailbox; Gumball Machine; ChainGun; Flame Thrower; Grenade Launcher; Nailgun; Rocket Launcher", "Items that count as gear though the store doesn't sell them, separated by semicolons. Ammo is the shotgun's shells. The rest come from other mods (UsualScrap, Boom_Scraps, Wesleys_Ememy_Variants, SCP500B, TerrasScrap, PremiumScraps, ReindogAndFriends and Bozoros); any you don't have are skipped. If two mods use the same name, only one of the items can be found.");
            RnDGear = c.Bind(G, "CompanyRnDGear", CrewExpendable.RnDGear.Unlocked, "With Company R&D (0.5.2 or later), which of its carried gear can be found. Unlocked: what CRD STORE sells now. All: gear you haven't unlocked yet too. Its price in CRD STORE is used for the draw, and also for the shotgun if it's included. List and Prices still count.");
            Prices = c.Bind(G, "Prices", "", "Prices to use for the draw instead of the real ones, such as  Shovel=50; Jetpack=1500.  Anything without a store price uses 100 times what it usually sells for, unless it's listed here.");
            MissingPrices = c.Bind(G, "MissingPrices", "Ammo=60; ChainGun=2000; Flame Thrower=2000; Grenade Launcher=2000; Nailgun=2000; Rocket Launcher=2000", "Prices for items with no store price and no value, in the same form. Not used for anything that has either.");

            const string M = "Mimics";
            Raise = c.Bind(M, "RaiseBodies", true, "Mimics (Masked) that find a body can raise it as another mimic, which looks like the body did. Only bodies this mod added, never players'. With Mirage installed, see the settings under Mirage too.");
            RaiseMax = I(M, "MaxRaised", 3, 0, 64, "The most bodies raised after one landing. Raised bodies are extra monsters, on top of the moon's own limits.");
            RaiseChance = F(M, "Chance", 0.5f, 0f, 1f, "The chance a mimic raises a body when it finds it. It can try the same body again after a minute.");
            RaiseDistance = F(M, "Distance", 5f, 1f, 30f, "How close a mimic has to be to find a body (m). It also has to see it.");
            RaiseDelay = F(M, "Delay", 4f, 0f, 60f, "How long after it's found a body gets up (seconds). Killing or stunning the mimic, or picking the body up, stops it.");
            RaiseInShip = c.Bind(M, "RaiseInShip", true, "Mimics can raise bodies in the ship. Only ever while it's landed.");
            RaisedCanRaise = c.Bind(M, "RaisedCanRaise", true, "Raised bodies can raise others, up to MaxRaised.");
            RaiseAnyBody = c.Bind(M, "RaiseDamagedBodies", false, "Bodies that are missing a head, cut in half or too burnt to show a suit can be raised too. They look whole again once they're up.");

            const string X = "Mirage";
            MirageRaise = c.Bind(X, "RaiseBodies", true, "Only matters with Mirage installed, like everything in this section. Mimics can raise bodies (RaiseBodies under Mimics has to be on too). If false, mimics are left entirely to Mirage.");
            MirageLook = c.Bind(X, "LooksFrom", LookFrom.Mirage, "Who decides how a raised body looks. Mirage: the same as any other mimic, as Mirage is set up. CrewExpendable: it keeps its own suit and cosmetics.");
            MirageVoices = c.Bind(X, "Voices", true, "Raised bodies can have the voices Mirage gives mimics. If false, raised bodies are silent; other mimics still talk.");
            MirageLimit = c.Bind(X, "UseMiragesLimit", true, "Nothing is raised if there would be more mimics than Mirage allows. Mirage can still spawn more itself later. If false, only MaxRaised under Mimics counts.");
            MirageLetters = c.Bind(X, "LettersCanPickMimics", false, "A found letter's warning can make the next monster a mimic, which changes how often they spawn. If false, that's left to Mirage, and letters only warn about mimics already waiting in a vent.");

            const string Y = "Remnants";
            RemnantsBodies = c.Bind(Y, "Bodies", From.Both, "Only matters with Remnants installed, like everything in this section. Whose bodies are used. If Remnants' bodies are used without its gear, they go where this mod's bodies would (its bodies normally go by its gear); with Both, half of those places get one of each mod's.");
            RemnantsGear = c.Bind(Y, "Gear", From.Both, "Whose gear is found. Remnants' is scrap copies of store items; this mod's is the real items. This can't turn off Remnants' gear if its own 'Use legacy spawning' setting is on, as it's then part of the moon's normal scrap.");
            RemnantsLetters = c.Bind(Y, "LettersByTheirBodies", true, "Remnants' bodies can have found letters near them too (with the same Chance).");
            RemnantsFamily = c.Bind(Y, "FamilyLettersForTheirBodies", true, "Selling Remnants' bodies to the Company shows family letters too.");
            RemnantsRaise = c.Bind(Y, "MimicsRaiseTheirBodies", true, "Mimics can raise Remnants' bodies too, with the same settings as this mod's.");

            const string N = "Found letters";
            NoteChance = F(N, "Chance", 0.5f, 0f, 1f, "The chance a body has a letter on the ground near it, to pick up and read. 0 = none.");
            KeepOnTerminal = c.Bind(N, "SaveToTerminal", true, "Letters found by bodies are saved to the ship's terminal once someone reads them (type LETTERS). They stay with the save.");
            WarningChance = F(N, "WarningChance", 0.5f, 0f, 1f, "The chance a found letter warns about a dangerous monster that will come in later, instead of saying where the most valuable scrap is. If one isn't possible, it uses the other.");
            NotDangerous = c.Bind(N, "NotDangerous", "Hoarding bug; Puffer; Lasso; Red pill", "Monsters found letters never warn about, by the game's own names, separated by semicolons.");

            const string K = "Family letters";
            Letters = c.Bind(K, "Enabled", true, "Selling a body this mod added to the Company shows a thank-you letter from their next of kin, after the receipt. They never appear any other way.");
            MaxLetters = I(K, "MaxLetters", 3, 1, 16, "The most letters after one sale. Each body gets one, up to this.");
            LetterSeconds = F(K, "LetterSeconds", 9f, 2f, 60f, "How long each letter stays on the screen.");

            const string O = "Lore";
            Lore = c.Bind(O, "Enabled", true, "Adds story to both kinds of letter. If false, found letters only have their hint, and family letters are plain thank-yous.");
            LoreCanon = c.Bind(O, "Canon", true, "Story based on what the game itself says.");
            LoreGap = c.Bind(O, "FillInTheGaps", true, "This mod's own story about what the Company wants scrap for. The game never says.");
            LoreTheory = c.Bind(O, "FanTheories", true, "Fan theories, as rumours between workers.");
            LoreNoteChance = F(O, "FoundLetterChance", 0.75f, 0f, 1f, "The chance a found letter also has some story after its hint.");
            LoreLetterChance = F(O, "FamilyLetterChance", 0.6f, 0f, 1f, "The chance a family letter has some story in it instead of being a plain thank-you.");
        }
    }
}
