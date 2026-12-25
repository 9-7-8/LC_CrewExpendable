using System;
using System.Linq;
using BepInEx.Bootstrap;
using UnityEngine;

namespace CrewExpendable
{
    /// <summary>With Mirage installed, its mimic code comes first unless the settings under Mirage say otherwise: raised
    /// bodies get the look, voice and player it chooses, its limit on mimics counts, and letters never change how often
    /// mimics spawn. Nothing here patches it, and the only thing it's asked to do is stop a raised body's voice.</summary>
    internal static class Mirage
    {
        internal const string Id = "qwbarch.Mirage";
        static bool Present => Chainloader.PluginInfos.ContainsKey(Id);
#if DEBUG
        /// <summary>For the self-test: act as if it's installed.</summary>
        internal static bool Pretend;
        public static bool Installed => Pretend || Present;
        static bool WarnIfMissing => Present && !Pretend; // a pretend Mirage has none of its parts
#else
        public static bool Installed => Present;
        static bool WarnIfMissing => Present;
#endif
        /// <summary>Does Mirage decide how raised bodies look?</summary>
        public static bool DecidesLook => Installed && Plugin.C.MirageLook.Value == LookFrom.Mirage;
        public static bool LimitsRaising => Installed && Plugin.C.MirageLimit.Value;
        public static bool PicksMimics => Installed && !Plugin.C.MirageLetters.Value;

        /// <summary>The part of Mirage that copies a player, on this mimic.</summary>
        internal static Component Copier(MaskedPlayerEnemy m) =>
            m.GetComponents<Component>().FirstOrDefault(x => x != null && x.GetType().Name == "MimicPlayer" && (x.GetType().FullName ?? "").StartsWith("Mirage."));

        /// <summary>Host: stop this mimic talking, with Mirage's own way to stop copying a player. It tells everyone, and
        /// the mimic's look stays.</summary>
        public static void Silence(MaskedPlayerEnemy m)
        {
            var copier = Copier(m);
            var stop = copier?.GetType().GetMethod("ResetMimicPlayer", Type.EmptyTypes);
            if (stop == null) { if (WarnIfMissing) Plugin.Log.LogWarning("Couldn't find how to stop Mirage's voice on a raised body"); return; }
            try { stop.Invoke(copier, null); }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't stop Mirage's voice on a raised body: {(e.InnerException ?? e).Message}"); }
        }

        /// <summary>Is this the same kind of monster? Mirage puts its own copy of the mimic's type (with its own limit) in
        /// each moon's list, but mimics themselves keep the original, so the types can't be compared directly.</summary>
        public static bool SameKind(EnemyType a, EnemyType b) =>
            a != null && b != null && (a == b || a.enemyPrefab != null && a.enemyPrefab == b.enemyPrefab);

        /// <summary>The most mimics Mirage allows: from the type in the moons' lists, not the one mimics have.</summary>
        public static int Limit(EnemyType mimic)
        {
            var here = StartOfRound.Instance.currentLevel;
            var entry = new[] { here }.Concat(StartOfRound.Instance.levels).Where(l => l?.Enemies != null)
                .SelectMany(l => l.Enemies).FirstOrDefault(e => SameKind(e?.enemyType, mimic));
            return (entry?.enemyType ?? mimic).MaxCount;
        }
    }
}
