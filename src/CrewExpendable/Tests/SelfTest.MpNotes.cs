using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrewExpendable
{
    /// <summary>Two-player check of found letters (5ej, 2026-12-07; Debug builds only), run with --ce-mp-notes on both sides of
    /// a two-client LAN run that lands on a moon (modpack-builder/tools/smoketest/lan.py run ... --mb-lan-nodie --ce-mp-notes;
    /// set Found letters/Chance to 1 in the test profile so every body leaves one).
    /// Both sides check the letters can be seen (same number, each drawn with its paper material and a scan node). The host
    /// picks one up and reads it; the client checks it then shows on its terminal (LETTERS lists it, LETTERS 1 shows it). The
    /// client picks up another and reads it (its words come from the host); both check it's saved as letter 2 on their terminal.
    /// Results: BepInEx/CrewExpendable-mp.txt on each side.</summary>
    internal static partial class SelfTest
    {
        static int reparentErrors;
        static bool duplicate;
        static string MpPath => Path.Combine(Dir, "CrewExpendable-mp.txt");

        public static void StartMp(MonoBehaviour runner)
        {
            if (!Environment.GetCommandLineArgs().Contains("--ce-mp-notes")) return;
            File.WriteAllText(MpPath, $"RUNNING {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
            Application.logMessageReceived += (msg, stack, type) => { if (msg != null && msg.Contains("Only the server can reparent")) reparentErrors++; };
            runner.StartCoroutine(MpNotes()); // not Guard: its Finish ends the solo self-test
        }

        static void WriteMp(string status)
        {
            var head = $"{status} {DateTime.Now:yyyy-MM-dd HH:mm:ss}  side={(Net.IsHost ? "host" : "client")}  passed={passed} failed={failed}";
            File.WriteAllText(MpPath, head + "\n" + string.Join("\n", results) + "\n");
            Plugin.Log.LogInfo("[MPNOTES] " + head);
        }

        static bool Seen(CrewNote n) => n != null && n.mainObjectRenderer != null && n.mainObjectRenderer.enabled && n.mainObjectRenderer.sharedMaterial != null
            && n.gameObject.activeInHierarchy && n.GetComponentInChildren<ScanNodeProperties>(true)?.headerText == "Letter";

        static IEnumerator MpNotes()
        {
            var sor = StartOfRound.Instance;
            for (float t = 0; t < 1200; t += 0.5f)
            {
                sor = StartOfRound.Instance;
                if (sor != null && sor.localPlayerController != null && sor.shipHasLanded && !sor.inShipPhase && sor.currentLevel != null && sor.currentLevel.sceneName != "CompanyBuilding"
                    && sor.allPlayerScripts.Count(p => p != null && p.isPlayerControlled) >= 2 && Object.FindObjectsOfType<CrewNote>().Length >= 2) break;
                yield return new WaitForSecondsRealtime(0.5f);
            }
            yield return new WaitForSecondsRealtime(4f); // bodies and letters settle; the client's copies arrive
            var notes = Object.FindObjectsOfType<CrewNote>().Where(n => n.NetworkObject != null && n.NetworkObject.IsSpawned).OrderBy(n => n.NetworkObjectId).ToList();
            string side = Net.IsHost ? "host" : "client";
            Note($"{side}: {notes.Count} letters on {sor.currentLevel?.PlanetName}, ids {string.Join(",", notes.Select(n => n.NetworkObjectId))}");
            Check($"{side}: at least two letters", () => notes.Count >= 2 ? null : $"{notes.Count}");
            Check($"{side}: every letter can be seen (drawn, paper material, scan node)", () => notes.All(Seen) ? null : $"{notes.Count(n => !Seen(n))} can't");
            if (notes.Count < 2) { WriteMp("DONE"); yield break; }
            var me = sor.localPlayerController;
            var home = me.transform.position;
            if (Net.IsHost)
            {
                yield return ReadOne(notes[0], "host", 1);
                me.TeleportPlayer(home);
                // the client reads the second one: it comes back here as letter 2
                yield return Until(() => LetterLog.All.Count >= 2, 90f);
                Check("host: the letter the client read is saved here as letter 2", () => LetterLog.All.Count >= 2 && Typed("letters 2").Contains(LetterLog.All[1].Text) ? null : $"{LetterLog.All.Count} letters");
                Check("host: the client's letter is a different one from mine", () => LetterLog.All.Count >= 2 && LetterLog.All[1].Text != LetterLog.All[0].Text ? null : "the same text");
            }
            else
            {
                yield return Until(() => LetterLog.All.Count >= 1, 60f);
                Check("client: the host's letter is on my terminal (LETTERS lists it, LETTERS 1 shows it)", () =>
                    LetterLog.All.Count < 1 ? "nothing arrived" : !Typed("letters").Contains("1. ") ? "not listed" : !Typed("letters 1").Contains(LetterLog.All[0].Text) ? "not shown" : null);
                Note("client terminal: " + Typed("letters").Replace("\n", " / "));
                // two letters can say exactly the same (two crews warning of the same monster); the terminal keeps that
                // once, so read on until one with other words turns up
                for (int k = 1; k < Math.Min(notes.Count, 5); k++)
                {
                    yield return ReadOne(notes[k], "client", 2);
                    if (!duplicate) break;
                }
                me.TeleportPlayer(home);
            }
            yield return new WaitForSecondsRealtime(3f);
            Check($"{side}: no \"Only the server can reparent\" errors on this side", () => reparentErrors == 0 ? null : $"{reparentErrors}");
            Check($"{side}: LETTERS lists both", () => Typed("letters").Contains("1. ") && Typed("letters").Contains("2. ") ? null : Typed("letters").Replace("\n", " / "));
            WriteMp("DONE");
        }

        /// <summary>Walks to a letter, picks it up, reads it, checks it on this side's terminal, puts it down.</summary>
        static IEnumerator ReadOne(CrewNote note, string side, int number)
        {
            var p = StartOfRound.Instance.localPlayerController;
            p.TeleportPlayer(note.transform.position + new Vector3(0.6f, 0f, 0f));
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Grab(note);
            Check($"{side}: picked up a letter", () => p.currentlyHeldObjectServer == note ? null : "it wasn't");
            if (p.currentlyHeldObjectServer != note) yield break;
            yield return new WaitForSecondsRealtime(1f);
            note.UseItemOnClient(true);
            yield return Until(() => Paper.Note.Showing && Paper.Note.Words.Length > 10, 5f);
            var words = Paper.Note.Words;
            Check($"{side}: reading it shows its words", () => Paper.Note.Showing && words.Length > 10 && !words.StartsWith("(") ? null : $"'{words}'");
            Note($"{side} read: {words.Replace("\n", " / ")}");
            duplicate = LetterLog.All.Take(number - 1).Any(e => e.Text == words);
            if (duplicate) Note($"{side}: these words are already letter 1; the terminal keeps them once (as designed), so another letter is read");
            else yield return Until(() => LetterLog.All.Count >= number, 10f);
            if (!duplicate) Check($"{side}: it's saved on my terminal as letter {number}", () => LetterLog.All.Count >= number && LetterLog.All[number - 1].Text == words && Typed($"letters {number}").Contains(words) ? null : $"{LetterLog.All.Count} letters");
            note.UseItemOnClient(true);
            yield return new WaitForSecondsRealtime(0.5f);
            Check($"{side}: using it again puts it away", () => Paper.Note.Showing ? "still showing" : null);
            p.DiscardHeldObject();
            yield return new WaitForSecondsRealtime(1f);
        }
    }
}
