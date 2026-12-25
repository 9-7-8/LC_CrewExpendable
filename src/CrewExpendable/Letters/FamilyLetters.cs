using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace CrewExpendable
{
    /// <summary>Family letters: after a body is sold to the Company, its next of kin write, once the receipt has gone.</summary>
    internal static class FamilyLetters
    {
        static float receiptAt = -100f;

        /// <summary>Host: something was just sold to the Company, and its receipt hasn't shown yet. Letters only ever
        /// follow a real sale, whatever else shows the receipt screen.</summary>
        internal static bool Sold;

        /// <summary>The Company's counter is selling what's on it: the next receipt is a real sale.</summary>
        [HarmonyPatch(typeof(DepositItemsDesk), nameof(DepositItemsDesk.SellItemsOnServer))]
        internal static class SalePatch
        {
            static void Prefix(DepositItemsDesk __instance) { if (__instance.IsServer) Sold = true; }
        }

        /// <summary>The receipt screen: it lists what was sold, and the letters wait until it has gone.</summary>
        [HarmonyPatch(typeof(HUDManager), nameof(HUDManager.DisplayCreditsEarning))]
        internal static class ReceiptPatch
        {
            static void Prefix() { receiptAt = Time.time; }

            static void Postfix(GrabbableObject[] objectsSold)
            {
                bool sale = Sold;
                Sold = false;
                if (!sale || !Net.IsHost || !Plugin.C.Letters.Value || objectsSold == null) return;
                int bodies = objectsSold.Count(g => g is CrewBody || Plugin.C.RemnantsFamily.Value && RemnantsMod.IsBody(g));
                if (bodies == 0) return;
                var letters = Words.Text.PickLetters(Words.Rng, Mathf.Min(bodies, Plugin.C.MaxLetters.Value), Plugin.C.LoreLetterChance.Value, Words.Allowed);
                Net.SendLetters(letters, Plugin.C.LetterSeconds.Value);
            }
        }

        /// <summary>Everyone: after the receipt has gone, show the letters one at a time.</summary>
        public static IEnumerator ShowLetters(List<string> letters, float seconds)
        {
            for (float end = Time.time + 20f; Time.time - receiptAt > 20f && Time.time < end;) yield return null; // the message can arrive first
            var anim = HUDManager.Instance?.moneyRewardsAnimator;
            // the receipt is one 6.2 s animation that stops on its last frame (hidden) and never goes back to the first state
            while (anim != null && Time.time - receiptAt < 15f)
            {
                var now = anim.GetCurrentAnimatorStateInfo(0);
                if (Time.time - receiptAt > 3f && !anim.IsInTransition(0) && (now.loop || now.normalizedTime >= 1f)) break;
                yield return null;
            }
            yield return new WaitForSeconds(0.5f);
            foreach (var l in letters)
            {
                Paper.Letter.Show(l);
                yield return new WaitForSeconds(seconds);
                Paper.Letter.Hide();
                yield return new WaitForSeconds(0.7f);
            }
        }
    }
}
