using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace CrewExpendable
{
    /// <summary>Letters found by bodies, kept on the ship's terminal (LETTERS) once someone has read them, like the game's
    /// own journal entries. The host keeps them with the save, and everyone has a copy. Families' thank-you letters
    /// are separate: they only ever show after a sale, and aren't kept here.</summary>
    internal static class LetterLog
    {
        public class Entry { public string Text, Moon; public int Day, Key; }
        const string SaveKey = "CrewExpendable.Letters";
        const int Most = 500;

        public static List<Entry> All = new List<Entry>();
        static bool synced;

        /// <summary>A new game or lobby: the host loads its letters, everyone else asks for them.</summary>
        public static void Begin()
        {
            All = new List<Entry>();
            synced = false;
            if (Net.IsHost) Load();
            else StartOfRound.Instance.StartCoroutine(AskUntilSynced());
        }

        static IEnumerator AskUntilSynced()
        {
            while (!synced && StartOfRound.Instance != null && !Net.IsHost)
            {
                Net.AskLog();
                yield return new WaitForSeconds(3f);
            }
        }

        internal static void Load()
        {
            All = new List<Entry>();
            try
            {
                var file = GameNetworkManager.Instance.currentSaveFileName;
                if (ES3.KeyExists(SaveKey, file))
                    All = JsonConvert.DeserializeObject<List<Entry>>(ES3.Load<string>(SaveKey, file)) ?? new List<Entry>();
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't load the letters saved on the terminal: {e.Message}"); }
            Words.StartUsed(All.Select(e => Words.Text.ByKey(e.Key)?.Id)); // the story on these isn't picked again until the rest has been
        }

        /// <summary>Host: someone has read this letter. "old" is one from a save, which may have been kept already.</summary>
        public static void Add(Entry e, bool old)
        {
            if (!Net.IsHost || !Plugin.C.KeepOnTerminal.Value || string.IsNullOrEmpty(e.Text)) return;
            if (All.Any(a => a.Text == e.Text && a.Day == e.Day && a.Moon == e.Moon || old && (a.Text == e.Text || e.Key != 0 && a.Key == e.Key))) return;
            Got(e);
            try { ES3.Save(SaveKey, JsonConvert.SerializeObject(All), GameNetworkManager.Instance.currentSaveFileName); }
            catch (Exception x) { Plugin.Log.LogWarning($"Couldn't save the letters on the terminal: {x.Message}"); }
            Net.SendLetter(e);
        }

        /// <summary>Everyone: a letter has just been added.</summary>
        public static void Got(Entry e)
        {
            All.Add(e);
            if (All.Count > Most) All.RemoveRange(0, All.Count - Most);
            HUDManager.Instance?.DisplayGlobalNotification("Letter saved to the terminal: LETTERS");
        }

        /// <summary>Other players: every letter the host has.</summary>
        public static void Sync(List<Entry> all) { All = all ?? new List<Entry>(); synced = true; }

        // ---------------- the terminal ----------------
        /// <summary>The page for "letters" (the list, newest first) or "letters 3" (one letter).</summary>
        internal static string Page(string which)
        {
            if (All.Count == 0) return "LETTERS\n\nNone yet. Crews leave letters by their bodies.\nRead one, and it's saved here.";
            if (which != "")
            {
                if (!int.TryParse(which, out int n) || n < 1 || n > All.Count) return $"There's no letter {which}. Type LETTERS for the list.";
                var e = All[n - 1];
                return $"LETTER {n}\nFound on {e.Moon}, day {e.Day}\n\n{e.Text}\n\nType LETTERS for the list.";
            }
            var sb = new StringBuilder("LETTERS\n\nType LETTERS and a number to read one.\n\n");
            for (int i = All.Count - 1; i >= 0; i--)
            {
                // the story comes last, and says more about a letter than its hint does
                var line = All[i].Text.Split(new[] { "\n\n" }, StringSplitOptions.None).Last().Split('\n')[0];
                if (line.Length > 32) line = line.Substring(0, 30).TrimEnd() + "...";
                sb.Append(i + 1).Append(". ").Append(All[i].Moon).Append(", day ").Append(All[i].Day).Append("\n   ").Append(line).Append("\n\n");
            }
            return sb.ToString().TrimEnd();
        }

        [HarmonyPatch(typeof(Terminal))]
        internal static class TerminalPatch
        {
            const int MaxTypedCharacters = 35;

            /// <summary>The terminal has loaded its pages: LETTERS goes on the help page.</summary>
            [HarmonyPostfix, HarmonyPatch(nameof(Terminal.Start))]
            static void AddToHelp(Terminal __instance)
            {
                var help = __instance.terminalNodes?.allKeywords?.FirstOrDefault(k => k != null && k.word == "help")?.specialKeywordResult;
                if (help == null || help.displayText.Contains(">LETTERS")) return;
                const string line = ">LETTERS\nLetters you've found by other crews' bodies.\n\n";
                int at = help.displayText.IndexOf("[numberOfItemsOnRoute]");
                help.displayText = at >= 0 ? help.displayText.Insert(at, line) : help.displayText.TrimEnd('\n') + "\n\n" + line;
            }

            /// <summary>What the player typed: LETTERS is answered here, as the game has no such word.</summary>
            [HarmonyPrefix, HarmonyPatch(nameof(Terminal.ParsePlayerSentence))]
            static bool Parse(Terminal __instance, ref TerminalNode __result)
            {
                var all = __instance.screenText?.text;
                if (all == null || __instance.textAdded <= 0 || all.Length < __instance.textAdded) return true;
                // a page waiting for an answer (such as "confirm or deny?") comes first
                if (__instance.currentNode != null && __instance.currentNode.overrideOptions) return true;
                var typed = all.Substring(all.Length - __instance.textAdded).Trim().ToLowerInvariant().Split(new[] { ' ' }, 2);
                if (typed[0] != "letters" && typed[0] != "letter") return true;
                __result = ScriptableObject.CreateInstance<TerminalNode>();
                __result.displayText = Page(typed.Length > 1 ? typed[1].Trim() : "") + "\n\n";
                __result.clearPreviousText = true;
                __result.maxCharactersToType = MaxTypedCharacters;
                return false;
            }
        }
    }
}
