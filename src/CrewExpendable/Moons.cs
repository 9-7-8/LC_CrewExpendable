using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;

namespace CrewExpendable
{
    /// <summary>What depends on the moon: its own settings, its risk level, and which monsters live there.</summary>
    internal static class Moons
    {
        class Own { public ConfigEntry<float> Amount; public ConfigEntry<int> Most; }
        static readonly Dictionary<string, Own> own = new Dictionary<string, Own>();

        /// <summary>Makes settings for every moon with an interior, including modded ones. Safe to call again: moons that
        /// have them already are skipped.</summary>
        public static void AddSettings()
        {
            var levels = StartOfRound.Instance?.levels;
            if (levels == null) return;
            var missing = levels.Where(l => l != null && l.spawnEnemiesAndScrap && !own.ContainsKey(Name(l))).ToList();
            if (missing.Count == 0) return;
            var file = Plugin.C.Config;
            bool save = file.SaveOnConfigSet;
            file.SaveOnConfigSet = false; // once at the end, not for every setting
            try
            {
                foreach (var l in missing)
                {
                    var name = Name(l);
                    if (name == "" || own.ContainsKey(name)) continue;
                    own[name] = new Own
                    {
                        Amount = file.Bind("Moons", name + " amount", 1f, new ConfigDescription($"How many bodies {name} gets, compared with usual. 0 = none, 2 = twice as many.", new AcceptableValueRange<float>(0f, 10f))),
                        Most = file.Bind("Moons", name + " most", -1, new ConfigDescription($"The most bodies on {name}. -1 = the usual MaxBodies.", new AcceptableValueRange<int>(-1, 64))),
                    };
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't make settings for every moon: {e.Message}"); }
            finally { file.SaveOnConfigSet = save; }
            LethalConfigSupport.TryRegister(file, null, Plugin.Log);   // the new per-moon settings
            if (save) file.Save();
        }

        static string Name(SelectableLevel l) => GearTable.SettingName(l.PlanetName);

        /// <summary>The most bodies this moon can have, and how many it gets compared with usual (its own setting times
        /// its risk).</summary>
        public static (int most, float amount) For(SelectableLevel level)
        {
            AddSettings(); // a mod may have added this moon later
            int most = Plugin.C.MaxBodies.Value;
            float amount = 1f + Plugin.C.RiskBonus.Value * GearTable.RiskStep(level.riskLevel);
            if (own.TryGetValue(Name(level), out var o))
            {
                if (o.Most.Value >= 0) most = o.Most.Value;
                amount *= o.Amount.Value;
            }
            return (most, amount);
        }

        /// <summary>How likely each kind of body is here, by its number: the share of the moon's spawns that go to monsters
        /// that leave that kind, plus OtherDeaths for every kind. Inside, outside and daytime monsters count separately.</summary>
        public static List<(int kind, double weight)> Deaths(SelectableLevel level)
        {
            var c = Plugin.C;
            var shares = new Dictionary<string, double>();
            foreach (var list in new[] { level.Enemies, level.OutsideEnemies, level.DaytimeEnemies })
            {
                var can = (list ?? new List<SpawnableEnemyWithRarity>()).Where(e => e?.enemyType != null && e.rarity > 0).ToList();
                double total = can.Sum(e => (double)e.rarity);
                foreach (var e in can)
                {
                    var name = GearTable.Norm(e.enemyType.enemyName);
                    shares.TryGetValue(name, out var had);
                    shares[name] = had + e.rarity / total;
                }
            }
            var leaves = GearTable.ReadPairs(c.DeathsByMonster.Value);
            var kinds = StartOfRound.Instance.playerRagdolls;
            return Looks.Unusual().Select(k =>
            {
                var kind = GearTable.Norm(kinds[k].name);
                // without matching, every kind is equally likely
                double w = !c.MatchMonsters.Value ? 1.0
                    : c.OtherDeaths.Value + leaves.Where(p => kind.Contains(p.value) && shares.ContainsKey(p.key)).Sum(p => shares[p.key]);
                return (k, w);
            }).ToList();
        }
    }
}
