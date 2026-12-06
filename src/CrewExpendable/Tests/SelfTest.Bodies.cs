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
        static SkinnedMeshRenderer Skin(CrewBody b) => b.GetComponentInChildren<SkinnedMeshRenderer>();
        /// <summary>Is it a kind of body that shows its suit?</summary>
        static bool Wears(CrewBody b) => StartOfRound.Instance.playerRagdolls[b.Look.Kind].GetComponent<DeadBodyInfo>()?.setMaterialToPlayerSuit == true;

        /// <summary>Three ways to measure the interior, to choose between.</summary>
        static string Size()
        {
            var rm = RoundManager.Instance;
            var rooms = rm.dungeonGenerator?.Generator?.CurrentDungeon?.AllTiles?.Count ?? -1;
            int floor = Spots.Floor(rm.insideAINodes?.Length ?? 0);
            return $"{StartOfRound.Instance.currentLevel.sceneName} (size multiplier {StartOfRound.Instance.currentLevel.factorySizeMultiplier:0.##}, interior type {rm.currentDungeonType}): {rm.insideAINodes?.Length} points, {rooms} rooms, {floor} m2 of floor";
        }

        static string Bad(List<CrewBody> bodies, Func<CrewBody, string> test)
        {
            if (bodies.Count == 0) return "no bodies to check";
            var bad = bodies.Select((b, i) => (i, p: test(b))).Where(x => x.p != null).Select(x => $"#{x.i} {x.p}").ToList();
            return bad.Count == 0 ? null : string.Join("; ", bad);
        }

        /// <summary>A lit picture of each body (BepInEx/CrewExpendable-looks), for a person to look at.</summary>
        static IEnumerator Pictures(List<CrewBody> bodies)
        {
            var dir = Path.Combine(Dir, "CrewExpendable-looks");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            var p = StartOfRound.Instance.localPlayerController;
            var rt = new RenderTexture(800, 600, 24);
            var camGo = new GameObject("CE.Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.CopyFrom(p.gameplayCamera);
            cam.targetTexture = rt; cam.fieldOfView = 60f; cam.enabled = true;
            // a copy of the game's own light, so it works with its lighting
            var lightGo = Object.Instantiate(p.allHelmetLights[0].gameObject, camGo.transform, false);
            lightGo.transform.localPosition = Vector3.zero; lightGo.transform.localRotation = Quaternion.identity; lightGo.SetActive(true);
            var light = lightGo.GetComponent<Light>(); light.enabled = true; light.range = 20f; light.spotAngle = 110f;
            int saved = 0;
            for (int i = 0; i < bodies.Count; i++)
            {
                var b = bodies[i];
                if (b == null || b.GetComponentInChildren<SkinnedMeshRenderer>() == null) continue; // already reported
                // the player goes along (off to the side), so the game shows that part of the building
                p.isInsideFactory = true; p.isInElevator = false; p.isInHangarShipRoom = false;
                var target = b.Middle;
                camGo.transform.position = target + new Vector3(1.1f, 1.9f, 1.1f);
                p.TeleportPlayer(b.transform.position + new Vector3(1.6f, 0f, 1.6f)); // behind the camera
                camGo.transform.rotation = Quaternion.LookRotation(target - camGo.transform.position);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return new WaitForEndOfFrame();
                var was = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                RenderTexture.active = was;
                File.WriteAllBytes(Path.Combine(dir, $"{i:00}-kind{b.Look?.Kind}-flies{b.Look?.Flies}{(b.Look?.Tailor != null ? "-design" : "")}-cosmetics{b.Look?.Cosmetics?.Count ?? 0}.png"), tex.EncodeToPNG());
                Object.Destroy(tex);
                saved++;
            }
            cam.targetTexture = null;
            Object.Destroy(camGo); Object.Destroy(rt);
            Check("a picture of each body", () => saved == bodies.Count && saved > 0 ? null : $"{saved} of {bodies.Count}");
        }

        /// <summary>Picks a body up with the game's own grab, takes pictures from the player's view, and puts it down again.</summary>
        static IEnumerator Carry(CrewBody b)
        {
            var dir = Path.Combine(Dir, "CrewExpendable-looks");
            var p = StartOfRound.Instance.localPlayerController;
            p.TeleportPlayer(b.transform.position + new Vector3(0.9f, 0f, 0f));
            yield return new WaitForSecondsRealtime(1.5f);
            var cam = p.gameplayCamera.transform;
            int found = RoundManager.Instance.valueOfFoundScrapItems, collected = RoundManager.Instance.scrapCollectedInLevel;
            yield return Grab(b);
            Check("a body can be picked up", () => p.currentlyHeldObjectServer == b ? null : $"holding {p.currentlyHeldObjectServer?.itemProperties?.itemName ?? "nothing"}");
            if (p.currentlyHeldObjectServer != b) yield break;
            // carry it to the open floor just inside the main entrance, so the checks below don't depend on where the body
            // happened to lie (on 2026-12-06 one lay by a pit and a wall, and hung snagged on them, 1.3 m from the hands)
            var inDoor = Object.FindObjectsOfType<EntranceTeleport>().FirstOrDefault(d => !d.isEntranceToBuilding && d.entranceId == 0 && d.entrancePoint != null);
            if (inDoor != null) { p.isInsideFactory = true; p.TeleportPlayer(inDoor.entrancePoint.position); }
            else Note("no main entrance found inside: the body is checked where it lay");
            yield return new WaitForSecondsRealtime(2f);
            Note($"held: its middle is {Vector3.Distance(b.Middle, cam.position):0.00} m from your eyes, {cam.InverseTransformPoint(b.Middle):F2} in view (right, up, ahead)");
            Check("a carried body hangs limp", () => b.HangingLimp ? null : "it's stiff");
            Check("a carried body stays in your hands", () => Vector3.Distance(b.Middle, b.transform.position) < 1f ? null : $"{Vector3.Distance(b.Middle, b.transform.position):0.0} m away");
            // a light of our own to see by: turning on the player's helmet light with no flashlight in the pocket makes the
            // game's PlayerControllerB.LateUpdate throw every frame (it reads the pocketed flashlight's battery)
            var lightGo = Object.Instantiate(p.allHelmetLights[0].gameObject, cam, false);
            lightGo.transform.localPosition = Vector3.zero; lightGo.transform.localRotation = Quaternion.identity; lightGo.SetActive(true);
            lightGo.GetComponent<Light>().enabled = true;
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "held-first-person.png"));
            yield return new WaitForSecondsRealtime(1f);
            Check("totals: picking a body up doesn't count as finding scrap", () => b.scrapValue > 0 && RoundManager.Instance.valueOfFoundScrapItems == found ? null : $"{found} -> {RoundManager.Instance.valueOfFoundScrapItems}, body worth {b.scrapValue}");
            p.SetItemInElevator(true, true, b); // what the game does when it's carried aboard
            int aboard = RoundManager.Instance.scrapCollectedInLevel;
            p.SetItemInElevator(false, false, b);
            Check("totals: bringing a body aboard doesn't count as collecting scrap", () => aboard == collected && RoundManager.Instance.scrapCollectedInLevel == collected ? null : $"{collected} -> {aboard} -> {RoundManager.Instance.scrapCollectedInLevel}");
            // through the main entrance and back, as a door moves you (the friends' 2026-12-04 game: a body carried out ended up 193 m away)
            var inside = p.transform.position;
            var outDoor = Object.FindObjectsOfType<EntranceTeleport>().FirstOrDefault(d => d.isEntranceToBuilding && d.entranceId == 0 && d.entrancePoint != null);
            if (outDoor != null)
            {
                p.isInsideFactory = false; p.TeleportPlayer(outDoor.entrancePoint.position);
                yield return new WaitForSecondsRealtime(2f);
                float outside = Vector3.Distance(b.Middle, b.transform.position);
                p.isInsideFactory = true; p.TeleportPlayer(inside);
                yield return new WaitForSecondsRealtime(2f);
                float back = Vector3.Distance(b.Middle, b.transform.position);
                Check("a carried body comes along through a door, and back", () => outside < 1.5f && back < 1.5f ? null : $"{outside:0.0} m from your hands outside, {back:0.0} m back inside");
                // the same without the fix, to show the check above can fail (the body is then left behind, and laid flat when put down)
                CrewBody.NoDoorFix = true;
                p.isInsideFactory = false; p.TeleportPlayer(outDoor.entrancePoint.position);
                yield return new WaitForSecondsRealtime(2f);
                float without = Vector3.Distance(b.Middle, b.transform.position);
                p.isInsideFactory = true; p.TeleportPlayer(inside);
                yield return new WaitForSecondsRealtime(1f);
                CrewBody.NoDoorFix = false;
                Check("without the fix, the door check fails (the body is left behind)", () => without >= 1.5f ? null : $"only {without:0.0} m from your hands");
                Note($"through the door: with the fix {outside:0.00} m, without it {without:0.0} m from your hands");
            }
            else Note("no main entrance found outside: the door check was skipped");
            p.DiscardHeldObject();
            yield return new WaitForSecondsRealtime(6f);
            cam.rotation = Quaternion.LookRotation(b.Middle - cam.position);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "put-down.png"));
            yield return new WaitForSecondsRealtime(1f);
            Object.Destroy(lightGo);
            Check("a body that's been put down settles and freezes", () => b.HangingLimp || b.GetComponentsInChildren<Rigidbody>().Length == 0 || b.GetComponentsInChildren<Rigidbody>().Any(r => !r.isKinematic) ? "still moving, or not with its item" : null);
            Check("a body can be put down, and stays with what you pick up", () =>
            {
                if (b.isHeld) return "still held";
                float off = Vector3.Distance(b.Middle, b.transform.position);
                return off > 1f ? $"it's {off:0.0} m away" : b.Look.Pose == null ? "lost its pose" : null;
            });
        }
    }
}
