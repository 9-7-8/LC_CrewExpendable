using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace CrewExpendable
{
    /// <summary>Keeps bodies and found gear out of the day's scrap numbers (what's been found, which the game uses to decide
    /// on extra monsters, and what's been collected, which sets the grade). They keep their value, and can be sold.
    /// Everyone's game keeps its own numbers, so everyone marks them.</summary>
    internal static class Uncounted
    {
        static readonly HashSet<GrabbableObject> items = new HashSet<GrabbableObject>();

        public static void Mark(GrabbableObject g)
        {
            if (g == null) return;
            items.RemoveWhere(i => i == null);
            items.Add(g);
            g.scrapPersistedThroughRounds = true; // what the game calls scrap that was already counted on an earlier day
        }

        [HarmonyPatch(typeof(GrabbableObject), "EquipItem")]
        internal static class EquipPatch
        {
            // the game adds an item's value to what's been found the first time it's held
            static void Prefix(GrabbableObject __instance) { if (items.Contains(__instance)) __instance.hasBeenHeld = true; }
        }

        const string GeneralImprovements = "ShaosilGaming.GeneralImprovements";

        /// <summary>When scrap values are sent out, GeneralImprovements makes the moon's total the value of all the scrap
        /// outside the ship, which includes ours. This takes ours off again, straight after. (The game's own total never
        /// includes ours, so without it there's nothing to do.)</summary>
        [HarmonyPatch(typeof(RoundManager), "SyncScrapValuesClientRpc")]
        internal static class TotalPatch
        {
            [HarmonyPriority(Priority.Last), HarmonyAfter(GeneralImprovements)]
            static void Postfix(RoundManager __instance, System.Reflection.MethodBase __originalMethod)
            {
                var patches = Harmony.GetPatchInfo(__originalMethod);
                if (patches == null || !patches.Postfixes.Any(p => p.owner == GeneralImprovements)) return;
                // the same scrap it counts
                int ours = items.Where(i => i != null && i.itemProperties != null && i.itemProperties.isScrap && i.itemProperties.minValue > 0
                    && !i.isInShipRoom && !i.isInElevator).Sum(i => i.scrapValue);
                __instance.totalScrapValueInLevel = Math.Max(0f, __instance.totalScrapValueInLevel - ours);
            }
        }
    }
}
