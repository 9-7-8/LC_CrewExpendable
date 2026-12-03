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
        /// <summary>Puts a mimic by a body and checks that it raises it, with the same look, and that the moon's limits
        /// don't change. Then it does what Mirage does to a mimic, and checks that the look comes back.</summary>
        static IEnumerator Raising()
        {
            var c = Plugin.C; var rm = RoundManager.Instance; var sor = StartOfRound.Instance;
            c.Config.SaveOnConfigSet = false;
            c.RaiseChance.Value = 0f; // only when the test says so
            var type = Resources.FindObjectsOfTypeAll<EnemyType>().FirstOrDefault(e => e.enemyName == "Masked" && e.enemyPrefab != null);
            // the best one to check has a design and cosmetics
            var body = Object.FindObjectsOfType<CrewBody>().Where(Raise.CanRise)
                .OrderByDescending(b => (b.Look.Tailor != null ? 2 : 0) + (b.Look.Cosmetics?.Count > 0 ? 1 : 0)).FirstOrDefault();
            Check("raising: a body that can be raised, and a mimic", () => type != null && body != null ? null : $"mimic {type != null}, body {body != null}");
            if (type == null || body == null) yield break;
            Check("raising: not bodies without a head", () => Enumerable.Range(0, sor.playerRagdolls.Count).Any(k => Looks.Headless(sor.playerRagdolls[k]) && Looks.CanRise(k)) ? "one could be" : null);

            var player = sor.localPlayerController;
            sor.allowLocalPlayerDeath = false; // the test's player stands near mimics
            var spot = body.Middle;
            player.isInsideFactory = true;
            player.TeleportPlayer(spot + new Vector3(1.5f, 0f, 1.5f));
            yield return new WaitForSecondsRealtime(1f);
            float power = rm.currentEnemyPower;
            int before = rm.SpawnedEnemies.OfType<MaskedPlayerEnemy>().Count();
            NetworkObjectReference made = rm.SpawnEnemyGameObject(rm.GetNavMeshPosition(spot, default, 5f), 0f, -1, type);
            made.TryGet(out var no);
            var first = no.GetComponent<MaskedPlayerEnemy>();
            yield return new WaitForSecondsRealtime(2.5f);
            Check("raising: never when the chance is 0", () => Raise.Count == 0 && body != null && body.IsSpawned ? null : "it was raised");
            first.enabled = false; // so it stays where it is
            if (first.agent != null) first.agent.enabled = false;
            first.transform.position = rm.GetNavMeshPosition(spot, default, 5f);
            Raise.NewLanding();
            c.RaiseChance.Value = 1f; c.RaiseDelay.Value = 1f; c.RaiseMax.Value = 1;
            var look = body.Look;
            yield return Until(() => Raise.Count > 0, 15f);
            yield return new WaitForSecondsRealtime(2f);
            c.RaiseChance.Value = 0f;
            var up = Object.FindObjectsOfType<RaisedLook>().FirstOrDefault();
            Check("raising: a mimic raises a body it finds", () => Raise.Count == 1 && up != null ? null : $"{Raise.Count} raised; look {(up == null ? "missing" : "there")}");
            if (up == null) yield break;
            var m = up.GetComponent<MaskedPlayerEnemy>();
            Note($"raised: {look.Suit}{(look.Tailor != null ? " with a design" : "")}, {look.Cosmetics?.Count ?? 0} cosmetics");
            Check("raising: the body is gone, and there's one more mimic", () => body == null && rm.SpawnedEnemies.OfType<MaskedPlayerEnemy>().Count() == before + 2 ? null : $"body {(body == null ? "gone" : "still there")}, {rm.SpawnedEnemies.OfType<MaskedPlayerEnemy>().Count() - before} new mimics");
            Check("raising: no more than the limit", () => Raise.Count <= c.RaiseMax.Value ? null : $"{Raise.Count}");
            Check("raising: doesn't use up the moon's monster limit", () => Mathf.Approximately(rm.currentEnemyPower, power) && m.removedPowerLevel ? null : $"{power} -> {rm.currentEnemyPower}");
            Func<string> right = () => !up.Right ? "wrong suit" : m.mimickingPlayer != null ? "still copying a player" : Cosmetics.Worn(m.gameObject, false) != (look.Cosmetics?.Count ?? 0) ? $"{Cosmetics.Worn(m.gameObject, false)} cosmetics" : null;
            Check("raising: it looks like the body did", right);
            Check("raising: it can be seen, and knows it's inside", () => !m.enemyEnabled || !m.rendererLOD0.enabled ? "invisible" : m.isOutside ? "thinks it's outside" : null);

            // another mod changing its look (this run doesn't have Mirage, which would come first)
            m.mimickingPlayer = player;
            m.SetSuit(0);
            m.SetEnemyOutside(false);
            m.SetVisibilityOfMaskedEnemy();
            yield return new WaitForSecondsRealtime(1f);
            Check("raising: without Mirage, it keeps its look if something changes it", right);
            var mirage = m.GetComponents<Component>().Where(x => x != null && (x.GetType().Namespace ?? "").StartsWith("Mirage")).Select(x => x.GetType().Name).ToList();
            Note("Mirage on the raised body: " + (mirage.Count == 0 ? "not installed" : string.Join(", ", mirage)));

            if (first != null && first.IsSpawned) first.NetworkObject.Despawn(true); // it would be in the way
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Picture(m, "raised.png");
            float was = rm.currentEnemyPower;
            m.KillEnemyOnOwnerClient();
            yield return new WaitForSecondsRealtime(2f);
            Check("raising: it can be killed, and that doesn't change the moon's limit", () => m.isEnemyDead && Mathf.Approximately(rm.currentEnemyPower, was) ? null : $"dead {m.isEnemyDead}, {was} -> {rm.currentEnemyPower}");
            if (first != null && first.IsSpawned) first.NetworkObject.Despawn(true);
            rm.SpawnedEnemies.RemoveAll(e => e == null);
            yield return MirageFirst(type);
        }

        /// <summary>Keeps a mimic in one place.</summary>
        static void Hold(MaskedPlayerEnemy m, Vector3 at)
        {
            m.enabled = false;
            if (m.agent != null) m.agent.enabled = false;
            m.transform.position = at;
        }

        /// <summary>Acts as if Mirage is installed: its limit on mimics counts, and nothing it sets on one is changed.</summary>
        static IEnumerator MirageFirst(EnemyType type)
        {
            var c = Plugin.C; var rm = RoundManager.Instance; var player = StartOfRound.Instance.localPlayerController;
            var body = Object.FindObjectsOfType<CrewBody>().FirstOrDefault(Raise.CanRise);
            Check("with Mirage: another body to raise", () => body != null ? null : "none");
            if (body == null) yield break;
            var spot = rm.GetNavMeshPosition(body.Middle, default, 5f);
            player.TeleportPlayer(body.Middle + new Vector3(1.5f, 0f, 1.5f));
            NetworkObjectReference made = rm.SpawnEnemyGameObject(spot, 0f, -1, type);
            made.TryGet(out var no);
            var by = no.GetComponent<MaskedPlayerEnemy>();
            yield return new WaitForSecondsRealtime(1.5f);
            by.enabled = false;
            if (by.agent != null) by.agent.enabled = false;
            by.transform.position = spot;

            // like Mirage: its own copy of the type, with the limit, goes in the moon's list; mimics keep the original
            var list = rm.currentLevel.Enemies;
            var were = list.ToList();
            var copy = Object.Instantiate(type);
            list.RemoveAll(e => Mirage.SameKind(e?.enemyType, type));
            list.Add(new SpawnableEnemyWithRarity(copy, 1));
            var vents = rm.allEnemyVents.Select(v => (v, v.occupied)).ToList();
            foreach (var v in rm.allEnemyVents) if (Mirage.SameKind(v.enemyType, type)) v.occupied = false;
            int living = rm.SpawnedEnemies.OfType<MaskedPlayerEnemy>().Count(x => x != null && !x.isEnemyDead);
            Mirage.Pretend = true;
            Raise.NewLanding();
            copy.MaxCount = living;
            c.RaiseMax.Value = 3; c.RaiseChance.Value = 1f; c.RaiseDelay.Value = 1f;
            yield return new WaitForSecondsRealtime(5f);
            Check("with Mirage: none raised at its limit", () => Raise.Count == 0 ? null : $"{Raise.Count} raised");
            copy.MaxCount = living + 1;
            yield return Until(() => Raise.Count > 0, 10f);
            yield return new WaitForSecondsRealtime(3f);
            Check("with Mirage: raised up to its limit, and no further", () => Raise.Count == 1 ? null : $"{Raise.Count} raised");
            c.RaiseChance.Value = 0f;
            list.Clear(); list.AddRange(were);
            foreach (var (v, occupied) in vents) v.occupied = occupied;
            Object.Destroy(copy);

            var m = Object.FindObjectsOfType<RaisedLook>().Select(r => r.GetComponent<MaskedPlayerEnemy>()).FirstOrDefault(x => x != null && !x.isEnemyDead);
            if (m != null)
            {
                m.mimickingPlayer = player; // as Mirage does
                m.SetSuit(0);
                var suit = m.rendererLOD0.sharedMaterial;
                yield return new WaitForSecondsRealtime(1.5f);
                Check("with Mirage: the player and suit it chose are left alone", () => m.mimickingPlayer != player ? "the player was changed" : m.rendererLOD0.sharedMaterial != suit ? "the suit was changed"
                    : Cosmetics.Worn(m.gameObject, false) > 0 ? "it was given cosmetics" : m.GetComponent<RaisedLook>().Look != null ? "it has the body's look" : null);
                m.NetworkObject.Despawn(true);
            }
            Mirage.Pretend = false;
            if (by != null && by.IsSpawned) by.NetworkObject.Despawn(true);
            yield return null;
            rm.SpawnedEnemies.RemoveAll(e => e == null);
        }

        static IEnumerator Picture(MaskedPlayerEnemy m, string file)
        {
            var p = StartOfRound.Instance.localPlayerController;
            var rt = new RenderTexture(800, 600, 24);
            var camGo = new GameObject("CE.Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.CopyFrom(p.gameplayCamera);
            cam.targetTexture = rt; cam.fieldOfView = 60f; cam.enabled = true;
            var lightGo = Object.Instantiate(p.allHelmetLights[0].gameObject, camGo.transform, false);
            lightGo.transform.localPosition = Vector3.zero; lightGo.transform.localRotation = Quaternion.identity; lightGo.SetActive(true);
            var light = lightGo.GetComponent<Light>(); light.enabled = true; light.range = 20f; light.spotAngle = 110f;
            m.enabled = false;
            if (m.agent != null) m.agent.enabled = false;
            var target = m.transform.position + Vector3.up * 1.3f;
            var mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            var turns = new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 150f, -150f, 180f };
            Vector3 From(float turn, float far) => target + Quaternion.Euler(0f, turn, 0f) * m.transform.forward * far + Vector3.up * 0.3f;
            bool Clear(Vector3 at) => !Physics.Linecast(target, at, mask, QueryTriggerInteraction.Ignore) && !Physics.CheckSphere(at, 0.3f, mask, QueryTriggerInteraction.Ignore);
            var clear = new[] { 2f, 1.4f }.SelectMany(far => turns.Select(turn => From(turn, far))).Where(Clear).ToList();
            if (clear.Count == 0) Note(file + ": something may be in the way");
            camGo.transform.position = clear.Count > 0 ? clear[0] : From(0f, 2f);
            camGo.transform.rotation = Quaternion.LookRotation(target - camGo.transform.position);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return new WaitForEndOfFrame();
            var was = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = was;
            File.WriteAllBytes(Path.Combine(Dir, "CrewExpendable-looks", file), tex.EncodeToPNG());
            Object.Destroy(tex);
            cam.targetTexture = null;
            Object.Destroy(camGo); Object.Destroy(rt);
        }
    }
}
