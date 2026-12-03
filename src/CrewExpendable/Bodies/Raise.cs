using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CrewExpendable
{
    /// <summary>Mimics that are already walking around find bodies and raise them. The host watches for it, makes the new
    /// mimic and removes the body; everyone then puts the body's look on the mimic.</summary>
    internal static class Raise
    {
        /// <summary>How many have been raised since landing.</summary>
        internal static int Count;
        static readonly Dictionary<(ulong, ulong), float> again = new Dictionary<(ulong, ulong), float>(); // when this mimic can try this body again
        static readonly HashSet<ulong> rising = new HashSet<ulong>();

        public static void NewLanding() { Count = 0; again.Clear(); rising.Clear(); }

        /// <summary>Runs for as long as the ship scene does.</summary>
        public static IEnumerator Watch()
        {
            while (true)
            {
                yield return new WaitForSeconds(1f);
                if (!Net.IsHost || !Plugin.C.Raise.Value || Mirage.Installed && !Plugin.C.MirageRaise.Value || !Landed) continue;
                try { Look(); }
                catch (Exception e) { Plugin.Log.LogError($"Couldn't check for mimics near bodies: {e}"); }
            }
        }

        static bool Landed
        {
            get { var s = StartOfRound.Instance; return s != null && s.shipHasLanded && !s.shipIsLeaving && !s.inShipPhase; }
        }

        static void Look()
        {
            if (Count + rising.Count >= Plugin.C.RaiseMax.Value) return;
            if (!Room(rising.Count)) return;
            var mimics = RoundManager.Instance.SpawnedEnemies.OfType<MaskedPlayerEnemy>().Where(Able).ToList();
            if (mimics.Count == 0) return;
            foreach (var body in UnityEngine.Object.FindObjectsOfType<CrewBody>().Concat<NetworkBehaviour>(RemnantsMod.Bodies()))
            {
                if (!AnyCanRise(body) || rising.Contains(body.NetworkObjectId)) continue;
                foreach (var m in mimics)
                {
                    var pair = (m.NetworkObjectId, body.NetworkObjectId);
                    if (again.TryGetValue(pair, out var t) && Time.time < t || !Sees(m, body)) continue;
                    again[pair] = Time.time + 60f; // one try a minute, not one a second
                    if (Random.value >= Plugin.C.RaiseChance.Value) continue;
                    rising.Add(body.NetworkObjectId);
                    StartOfRound.Instance.StartCoroutine(Rise(m, body, body.NetworkObjectId));
                    if (Count + rising.Count >= Plugin.C.RaiseMax.Value || !Room(rising.Count)) return;
                    break;
                }
            }
        }

        /// <summary>Mirage sets the most mimics there can be. With it, nothing is raised if that would go over (counting any waiting in
        /// vents). Mimics the game spawns later are up to Mirage, so they can still come after one is raised.</summary>
        static bool Room(int onTheWay)
        {
            if (!Mirage.LimitsRaising) return true;
            var living = RoundManager.Instance.SpawnedEnemies.OfType<MaskedPlayerEnemy>().Where(m => m != null && !m.isEnemyDead).ToList();
            if (living.Count == 0) return true;
            var type = living[0].enemyType;
            int waiting = (RoundManager.Instance.allEnemyVents ?? new EnemyVent[0]).Count(v => v != null && v.occupied && Mirage.SameKind(v.enemyType, type));
            return living.Count + waiting + onTheWay < Mirage.Limit(type);
        }

        static bool Able(MaskedPlayerEnemy m) => m != null && m.IsSpawned && !m.isEnemyDead && !m.inKillAnimation && m.stunNormalizedTimer <= 0f
            && (Plugin.C.RaisedCanRaise.Value || m.GetComponent<RaisedLook>() == null);

        internal static bool CanRise(CrewBody b) => b != null && b.IsSpawned && b.Settled && !b.isHeld && !b.isHeldByEnemy && !b.OnCounter()
            && (Plugin.C.RaiseInShip.Value || !(b.isInShipRoom || b.isInElevator)) && Looks.CanRise(b.Look.Kind);

        // one of ours, or one of Remnants' (its BodySuitBehaviour)
        static bool AnyCanRise(NetworkBehaviour b) => b is CrewBody ours ? CanRise(ours) : RemnantsMod.CanRise(b);
        static Vector3 Middle(NetworkBehaviour b) => b is CrewBody ours ? ours.Middle : b.transform.position;

        static bool Sees(MaskedPlayerEnemy m, NetworkBehaviour b)
        {
            Vector3 from = m.transform.position, to = Middle(b);
            return Mathf.Abs(from.y - to.y) < 2.5f && Vector3.Distance(from, to) <= Plugin.C.RaiseDistance.Value
                && !Physics.Linecast(from + Vector3.up * 1.5f, to + Vector3.up * 0.3f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Host: after a moment, the body gets up, unless the mimic has died or someone has picked the body up.</summary>
        static IEnumerator Rise(MaskedPlayerEnemy by, NetworkBehaviour body, ulong id)
        {
            int landing = Spawner.Landing;
            yield return new WaitForSeconds(Plugin.C.RaiseDelay.Value);
            if (landing != Spawner.Landing) yield break; // NewLanding has already cleared it
            rising.Remove(id);
            if (!Landed || Count >= Plugin.C.RaiseMax.Value || !Room(0) || !Able(by) || !AnyCanRise(body)) yield break;
            try { Now(by, body); }
            catch (Exception e) { Plugin.Log.LogError($"Couldn't raise a body: {e}"); }
        }

        static void Now(MaskedPlayerEnemy by, NetworkBehaviour body)
        {
            var rm = RoundManager.Instance;
            var at = rm.GetNavMeshPosition(Middle(body), default, 5f);
            if (!rm.GotNavMeshPositionResult) { Plugin.Log.LogInfo("A body had nowhere to stand, so it stays down"); return; }
            NetworkObjectReference made = rm.SpawnEnemyGameObject(at, body.transform.eulerAngles.y, -1, by.enemyType);
            if (!made.TryGet(out var no)) { Plugin.Log.LogWarning("The game couldn't make a mimic"); return; }
            Count++;
            var look = body is CrewBody ours ? ours.Look.WithoutPose() : RemnantsMod.LookOf(body);
            bool outside = by.isOutside;
            Plugin.Log.LogInfo($"A mimic raised a body ({Count} of at most {Plugin.C.RaiseMax.Value} this landing)");
            Net.SendRaised(no.NetworkObjectId, look, outside, !Mirage.DecidesLook);
            body.NetworkObject.Despawn(true);
        }

        /// <summary>Everyone: give the new mimic the body's look, once it's here and has started. If Mirage decides how it
        /// looks (keep is false, from the host's settings), nothing about its look is touched.</summary>
        public static IEnumerator Apply(ulong id, BodyLook look, bool outside, bool keep)
        {
            MaskedPlayerEnemy m = null;
            for (float end = Time.time + 10f; m == null && Time.time < end;)
            {
                m = Net.Find<MaskedPlayerEnemy>(id);
                if (m == null) yield return null;
            }
            if (m == null) { Plugin.Log.LogWarning("A raised body never appeared here"); yield break; }
            yield return null; // its own Start has run
            yield return null;
            if (m == null) yield break;
            m.removedPowerLevel = true; // it never counted towards the moon's limits, so its death mustn't either (as for the game's own)
            var raised = m.gameObject.AddComponent<RaisedLook>(); // also marks it as raised
            if (keep)
            {
                m.allowSpawningWithoutPlayer = true;
                m.SetEnemyOutside(outside);
                raised.Look = look;
            }
            if (!Net.IsHost || !Mirage.Installed || Plugin.C.MirageVoices.Value) yield break;
            yield return new WaitForSeconds(0.5f); // after Mirage has chosen who it copies, and told everyone
            if (m != null) Mirage.Silence(m);
        }
    }

    /// <summary>Marks a raised body, and keeps it looking like itself if something else changes it. If Mirage decides how it
    /// looks, it has no Look and only marks it. (Mirage keeps its own record of whose voice to use, so clearing the
    /// game's doesn't stop it talking.)</summary>
    internal class RaisedLook : MonoBehaviour
    {
        public BodyLook Look;
        MaskedPlayerEnemy mimic;
        readonly Material[] mine = new Material[3];
        float next;

        Renderer[] Skins => new Renderer[] { mimic.rendererLOD0, mimic.rendererLOD1, mimic.rendererLOD2 };

        void LateUpdate()
        {
            if (Look == null || Time.time < next) return;
            next = Time.time + 0.25f;
            if (mimic == null) mimic = GetComponent<MaskedPlayerEnemy>();
            if (mimic == null) return;
            // with a player set, the game hides the mimic while that player's own body is lying around
            mimic.mimickingPlayer = null;
            mimic.allowSpawningWithoutPlayer = true;
            var skins = Skins;
            for (int i = 0; i < skins.Length; i++)
            {
                if (skins[i] == null || mine[i] != null && skins[i].sharedMaterial == mine[i]) continue;
                Looks.Paint(skins[i], Look);
                mine[i] = skins[i].sharedMaterial;
            }
            Cosmetics.WearMimic(mimic, Look.Cosmetics);
        }

#if DEBUG
        /// <summary>For the self-test: is it wearing the body's look?</summary>
        internal bool Right => mimic != null && mine.All(m => m != null) && Skins.Select((s, i) => s == null || s.sharedMaterial == mine[i]).All(ok => ok);
#endif
    }
}
