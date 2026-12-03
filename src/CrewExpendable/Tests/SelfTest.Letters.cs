using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrewExpendable
{
    internal static partial class SelfTest
    {
        /// <summary>A picture of a letter on the floor, from its own camera. The lamp is dimmed because it's so close.</summary>
        static IEnumerator LetterPicture(CrewNote note, string path)
        {
            var p = StartOfRound.Instance.localPlayerController;
            var rt = new RenderTexture(1200, 900, 24);
            var go = new GameObject("CE.LetterCamera");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(p.gameplayCamera); cam.targetTexture = rt; cam.fieldOfView = 45f; cam.nearClipPlane = 0.02f;
            var lamp = Object.Instantiate(p.allHelmetLights[0].gameObject, go.transform, false);
            lamp.transform.localPosition = new Vector3(0.1f, 0.15f, 0f); lamp.transform.localRotation = Quaternion.identity; lamp.SetActive(true);
            var l = lamp.GetComponent<Light>(); l.enabled = true; l.range = 20f; l.spotAngle = 110f;
            foreach (var part in lamp.GetComponents<Component>()) part?.GetType().GetProperty("affectsVolumetric")?.SetValue(part, false);
            var target = note.mainObjectRenderer != null ? note.mainObjectRenderer.bounds.center : note.transform.position;
            // the first side with nothing in the way
            var offset = Vector3.up * 0.9f;
            for (int a = 0; a < 360; a += 30)
            {
                var o = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 0.75f + Vector3.up * 0.75f;
                if (Physics.Linecast(target + Vector3.up * 0.08f, target + o, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                offset = o; break;
            }
            l.intensity *= Mathf.Min(1f, offset.sqrMagnitude / (2.2f * 2.2f));
            go.transform.position = target + offset;
            go.transform.rotation = Quaternion.LookRotation(-offset);
            p.isInsideFactory = true; p.isInElevator = false; p.isInHangarShipRoom = false;
            p.TeleportPlayer(target + new Vector3(offset.x, 0f, offset.z).normalized * 1.8f);
            Note($"letter picture: the letter is at {target:F2}, its size is {note.mainObjectRenderer?.bounds.size.ToString("F2")}, and the camera is {offset:F2} away");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return new WaitForEndOfFrame();
            var was = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = was;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex); cam.targetTexture = null; Object.Destroy(go); Object.Destroy(rt);
        }

        /// <summary>Reads a note as a player does, and checks that what notes say is true.</summary>
        static IEnumerator Notes()
        {
            var dir = Path.Combine(Dir, "CrewExpendable-looks");
            var rm = RoundManager.Instance; var c = Plugin.C;
            var notes = Object.FindObjectsOfType<CrewNote>().ToList();
            Note($"{notes.Count} notes");
            Check("notes: some bodies left one", () => notes.Count > 0 ? null : "none");
            if (notes.Count == 0) yield break;
            Check("notes: not scrap, and can be seen", () => notes.Any(n => n.itemProperties.isScrap || n.mainObjectRenderer.sharedMaterial == null) ? "one is scrap or has no material" : null);

            // they should lie flat on the floor, not stand on their edge or sink into it
            string Lying(CrewNote n)
            {
                var b = n.mainObjectRenderer.bounds;
                float? up = Physics.Raycast(b.center + Vector3.up * 0.3f, Vector3.down, out var floor, 3f, 268437760) ? b.min.y - floor.point.y : (float?)null;
                return $"tilt {Vector3.Angle(n.mainObjectRenderer.transform.up, Vector3.up):0}, {b.size.y * 100f:0.0} cm tall, {(up == null ? "no floor found" : $"{up.Value * 100f:0.0} cm up")}|{(Vector3.Angle(n.mainObjectRenderer.transform.up, Vector3.up) < 5f && b.size.y < 0.03f && up != null && up > -0.005f && up < 0.03f ? "ok" : "bad")}";
            }
            foreach (var n in notes.Take(6)) Note("letter: " + Lying(n));
            Check("letters lie flat on the floor", () => { var bad = notes.Select(Lying).Where(x => x.EndsWith("bad")).ToList(); return bad.Count == 0 ? null : $"{bad.Count} of {notes.Count} don't, such as: {bad[0]}"; });
            for (int n = 0; n < Mathf.Min(4, notes.Count); n++) yield return LetterPicture(notes[n], Path.Combine(dir, $"letter-on-floor-{n}.png"));

            var p = StartOfRound.Instance.localPlayerController;
            var note = notes[0];
            p.TeleportPlayer(note.transform.position + new Vector3(0.6f, 0f, 0f));
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Grab(note);
            Check("a note can be picked up", () => p.currentlyHeldObjectServer == note ? null : "it wasn't");
            if (p.currentlyHeldObjectServer == note)
            {
                yield return new WaitForSecondsRealtime(1.5f);
                Check("terminal: empty until a letter is read", () => LetterLog.All.Count == 0 && Typed("letters").Contains("None yet") ? null : $"{LetterLog.All.Count} letters");
                note.UseItemOnClient(true);
                yield return new WaitForSecondsRealtime(0.5f);
                var first = Paper.Note.Words;
                Check("using a note shows it", () => Paper.Note.Showing && first.Length > 10 ? null : "nothing on the screen");
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "note.png"));
                yield return new WaitForSecondsRealtime(1f);
                note.UseItemOnClient(true);
                yield return new WaitForSecondsRealtime(1f);
                Check("terminal: reading a letter saves it", () => LetterLog.All.Count == 1 && LetterLog.All[0].Text == first ? null : $"{LetterLog.All.Count} letters");
                Check("terminal: LETTERS lists it, and LETTERS 1 shows it", () => !Typed("letters").Contains("1. ") ? "not listed" : !Typed("letters 1").Contains(first) ? "not shown" : !Typed("letters 9").Contains("no letter 9") ? "a number that isn't there" : null);
                Note("terminal: " + Typed("letters").Replace("\n", " / "));
                note.UseItemOnClient(true); // read it a second time
                yield return new WaitForSecondsRealtime(0.5f);
                Check("terminal: reading it again doesn't save it twice", () => LetterLog.All.Count == 1 ? null : $"{LetterLog.All.Count} letters");
                note.UseItemOnClient(true);
                yield return new WaitForSecondsRealtime(0.5f);
                LetterLog.Load();
                Check("terminal: it's still there after loading the save", () => LetterLog.All.Count == 1 && LetterLog.All[0].Text == first ? null : $"{LetterLog.All.Count} letters");
                Check("using it again puts it away", () => Paper.Note.Showing ? "still showing" : null);
                Check("a note always says the same thing", () => note.Read() == first ? null : "it changed");
                p.DiscardHeldObject();
                yield return new WaitForSecondsRealtime(1f);
            }
            Check("notes and bodies have no battery", () => CrewNote.Item.requiresBattery || CrewBody.Item.requiresBattery ? "one does" : null);
            foreach (var n in notes) Note("note says: " + n.Read().Replace("\n", " / "));

            // with lore off, a note has only its hint
            float warn = c.WarningChance.Value; bool lore = c.Lore.Value;
            c.Config.SaveOnConfigSet = false;
            c.Lore.Value = false; c.WarningChance.Value = 0f;
            int key = 0; var hint = Words.WriteNote(true, true, false, ref key);
            Note("a scrap hint: " + hint);
            Check("a scrap hint, and no story when lore is off", () => key == 0 && !hint.Contains("\n\n") && hint.Contains("main entrance") ? null : hint);

            // a warning, then the game's own pick for a vent
            // (leaving out monsters already waiting in vents, so it has to make a promise)
            var full = rm.allEnemyVents.Where(v => v.occupied).ToList();
            foreach (var v in full) v.occupied = false;
            Warnings.Promised = null;
            c.WarningChance.Value = 1f;
            key = 0; var warning = Words.WriteNote(true, true, false, ref key);
            var promised = Warnings.Promised;
            Note($"a warning: {warning.Replace("\n", " / ")} (promised: {(promised == null ? "nothing, or already in a vent" : promised.enemyName)})");
            foreach (var v in full) v.occupied = true;
            c.Lore.Value = lore; c.WarningChance.Value = warn;
            Check("a warning made a promise", () => promised != null ? null : "no (nothing more can come in?)");
            var vent = rm.allEnemyVents.FirstOrDefault(v => !v.occupied);
            if (promised != null && vent != null)
            {
                bool ok = rm.AssignRandomEnemyToVent(vent, rm.timeScript.currentDayTime + 5000f);
                Check("the next monster picked is the one the note warned about", () => ok && vent.enemyType == promised && Warnings.Promised == null ? null : $"picked {(ok ? vent.enemyType?.enemyName : "nothing")}");
            }
        }

        /// <summary>Looks at an item and picks it up with the game's own grab. Other items are moved out of the way of the
        /// game's check for a moment, so one lying in front isn't picked up instead.</summary>
        static IEnumerator Grab(GrabbableObject g)
        {
            var p = StartOfRound.Instance.localPlayerController;
            if (p.currentlyHeldObjectServer != null && p.currentlyHeldObjectServer != g)
            {
                p.DiscardHeldObject();
                yield return new WaitForSecondsRealtime(1.5f);
            }
            var off = Object.FindObjectsOfType<GrabbableObject>().Where(o => o != g)
                .SelectMany(o => o.GetComponentsInChildren<Collider>()).Where(c => c.enabled).ToList();
            foreach (var c in off) c.enabled = false;
            var cam = p.gameplayCamera.transform;
            var was = cam.rotation;
            cam.rotation = Quaternion.LookRotation(g.transform.TransformPoint(g.GetComponent<BoxCollider>().center) - cam.position);
            p.BeginGrabObject();
            cam.rotation = was;
            foreach (var c in off) if (c != null) c.enabled = true;
            yield return Until(() => p.currentlyHeldObjectServer == g, 5f);
        }

        /// <summary>What the terminal answers when this is typed.</summary>
        static string Typed(string what)
        {
            var t = Object.FindObjectOfType<Terminal>();
            var was = (t.screenText.text, t.textAdded, t.currentNode, t.modifyingText);
            try
            {
                t.modifyingText = true; // so the game doesn't react to the text changing
                t.currentNode = null;
                t.screenText.text = "\n" + what;
                t.textAdded = what.Length;
                return t.ParsePlayerSentence()?.displayText ?? "";
            }
            finally { t.modifyingText = true; t.screenText.text = was.Item1; (_, t.textAdded, t.currentNode, t.modifyingText) = was; }
        }

        /// <summary>Shows the receipt as selling does, for one body, and checks that a letter comes after it. It doesn't
        /// sell anything or change the credits.</summary>
        static IEnumerator Letters(CrewBody b)
        {
            var dir = Path.Combine(Dir, "CrewExpendable-looks");
            var hud = HUDManager.Instance;
            var credits = Object.FindObjectOfType<Terminal>().groupCredits;
            hud.DisplayCreditsEarning(b.scrapValue, new GrabbableObject[] { b }, credits);
            yield return new WaitForSecondsRealtime(12f);
            Check("letters: none unless something was sold to the Company", () => Paper.Letter.Showing ? "there was one" : null);
            FamilyLetters.Sold = true; // what selling at the counter does
            hud.DisplayCreditsEarning(b.scrapValue, new GrabbableObject[] { b }, credits);
            float start = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(2f);
            Check("letters: not while the receipt is showing", () => Paper.Letter.Showing ? "it's showing already" : null);
            yield return Until(() => Paper.Letter.Showing, 45f);
            Note($"the letter came {Time.realtimeSinceStartup - start:0.0} s after the receipt: {Paper.Letter.Words.Replace("\n", " / ")}");
            float came = Time.realtimeSinceStartup - start;
            Check("letters: soon after the receipt goes", () => came > 6f && came < 10f ? null : $"after {came:0.0} s");
            Check("letters: one after the receipt, signed", () => Paper.Letter.Showing && Paper.Letter.Words.Contains("- Their ") ? null : "no letter");
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "letter.png"));
            yield return Until(() => !Paper.Letter.Showing, 15f);
            Check("letters: it goes away", () => Paper.Letter.Showing ? "still showing" : null);
        }
    }
}
