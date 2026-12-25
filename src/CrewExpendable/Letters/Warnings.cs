using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace CrewExpendable
{
    /// <summary>Host: a found letter's warning about a monster that will come in, and keeping it true.</summary>
    internal static class Warnings
    {
        /// <summary>The monster a note has promised. The next one to be picked for a vent becomes it.</summary>
        internal static EnemyType Promised;
        static bool picking;

        /// <summary>Names a dangerous monster that hasn't come out yet but will: one already waiting in a vent, or the next
        /// to be picked. Null if nothing more can come.</summary>
        internal static string Warn()
        {
            var rm = RoundManager.Instance;
            var level = rm.currentLevel;
            var vents = (rm.allEnemyVents ?? new EnemyVent[0]).Where(v => v != null).ToList();
            var safe = GearTable.Names(Plugin.C.NotDangerous.Value);
            bool Dangerous(EnemyType e) => e != null && !safe.Contains(GearTable.Norm(e.enemyName));
            bool NotOut(EnemyType e) => !rm.SpawnedEnemies.Any(s => s != null && Mirage.SameKind(s.enemyType, e))
                && (rm.firstTimeSpawningEnemies || e.numberSpawned <= vents.Count(v => v.occupied && v.enemyType == e));

            var waiting = vents.Where(v => v.occupied && Dangerous(v.enemyType) && NotOut(v.enemyType)).OrderBy(v => v.spawnTime).FirstOrDefault();
            if (waiting != null) return Words.Text.Warning(Words.Rng, waiting.enemyType.enemyName);
            if (Promised != null) return NotOut(Promised) ? Words.Text.Warning(Words.Rng, Promised.enemyName) : null; // one promise at a time, so it can be kept

            if (!rm.isSpawningEnemies && !rm.firstTimeSpawningEnemies || rm.cannotSpawnMoreInsideEnemies || vents.All(v => v.occupied)
                || level.maxEnemyPowerCount <= 0 || TimeOfDay.Instance.normalizedTimeOfDay > 0.7f) return null;
            var could = new List<SpawnableEnemyWithRarity>();
            for (int i = 0; i < level.Enemies.Count; i++)
            {
                var e = level.Enemies[i];
                if (e?.enemyType == null || e.rarity <= 0 || !Dangerous(e.enemyType) || !NotOut(e.enemyType)) continue;
                // by default Mirage decides how often mimics spawn, so a letter never picks one (it can still warn about one already in a vent)
                if (Mirage.PicksMimics && e.enemyType.enemyPrefab != null && e.enemyType.enemyPrefab.GetComponent<MaskedPlayerEnemy>() != null) continue;
                if (rm.enemyRushIndex != -1 && rm.enemyRushIndex != i) continue; // a day with only one kind
                if (!rm.InsideEnemyCannotBeSpawned(i, rm.currentEnemyPower)) could.Add(e);
            }
            if (could.Count == 0) return null;
            int roll = Words.Rng.Next(could.Sum(e => e.rarity));
            var pick = could.First(e => (roll -= e.rarity) < 0).enemyType;
            Promised = pick;
            Plugin.Log.LogInfo($"A note warns about {pick.enemyName}: the next monster picked to come in will be one");
            return Words.Text.Warning(Words.Rng, pick.enemyName);
        }

        /// <summary>The game is picking a monster for a vent: only during this call may the pick be changed, and once the
        /// promised monster is in a vent the promise is kept.</summary>
        [HarmonyPatch(typeof(RoundManager), nameof(RoundManager.AssignRandomEnemyToVent))]
        internal static class AssignPatch
        {
            static void Prefix() { picking = Promised != null; }
            static void Postfix(EnemyVent vent, bool __result) { if (__result && Promised != null && vent != null && vent.enemyType == Promised) Promised = null; }
            static void Finalizer() { picking = false; }
        }

        /// <summary>Only changes which monster is picked: the game's limits still apply, and its random numbers stay in step.</summary>
        [HarmonyPatch(typeof(RoundManager), nameof(RoundManager.GetRandomWeightedIndex))]
        internal static class PickPatch
        {
            static void Postfix(RoundManager __instance, int[] weights, ref int __result)
            {
                if (!picking || Promised == null) return;
                var all = __instance.currentLevel.Enemies;
                int i = all.FindIndex(e => e != null && e.enemyType == Promised);
                if (i >= 0 && weights != null && weights.Length == all.Count && !__instance.InsideEnemyCannotBeSpawned(i, __instance.currentEnemyPower)) __result = i;
            }
        }
    }
}
