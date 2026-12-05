using System.Collections;
using System.Linq;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrewExpendable
{
    /// <summary>Debug builds only: 30 seconds after landing, every player's game logs what lies by each body ([GEARCHECK] lines),
    /// so a two-player run can compare what the host put down with what the other player's game has. The host also logs which
    /// letter and gear it put by which body.</summary>
    internal static class GearCheck
    {
        static int landings;

        // the interior is finished on every player's game (GeneratedFloorPostProcessing, where bodies are placed, is the host's only)
        [HarmonyPatch(typeof(RoundManager), "FinishGeneratingLevel")]
        static class Landed { static void Postfix() { landings++; StartOfRound.Instance.StartCoroutine(Log(landings)); } }

        internal static IEnumerator Log(int landing)
        {
            yield return new WaitForSeconds(40f);
            if (landing != landings || StartOfRound.Instance == null || StartOfRound.Instance.inShipPhase) yield break;
            var side = NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer ? "host" : "client";
            var items = Object.FindObjectsOfType<GrabbableObject>().Where(g => g != null && !(g is CrewBody) && !g.isHeld && !g.isInShipRoom).ToList();
            var bodies = Object.FindObjectsOfType<CrewBody>().Where(b => b != null && !b.isHeld && !b.isInShipRoom).OrderBy(b => b.NetworkObjectId).ToList();
            Plugin.Log.LogInfo($"[GEARCHECK] {side}: {bodies.Count} bodies, {items.Count} other items on the floor");
            foreach (var b in bodies)
            {
                var at = b.transform.position;
                var parts = b.PartPositions;
                var near = items.Select(g => (g, d: Spots.Flat(g.transform.position - at), up: g.transform.position.y - at.y))
                    .Where(x => x.d < 2.5f && Mathf.Abs(x.up) < 2f).OrderBy(x => x.d).ToList();
                string Clear(GrabbableObject g) => parts.Count == 0 ? "?" : parts.Min(p => Spots.Flat(p - g.transform.position)).ToString("0.00");
                Plugin.Log.LogInfo($"[GEARCHECK] {side} body #{b.NetworkObjectId} at {at}, pose {(b.Look?.Pose != null ? "yes" : "no")}: "
                    + (near.Count == 0 ? "nothing within 2.5 m" : $"nearest {near[0].g.itemProperties.itemName} #{near[0].g.NetworkObjectId} {near[0].d:0.00} m; within 2.5 m: "
                    + string.Join(", ", near.Select(x => $"{x.g.itemProperties.itemName} #{x.g.NetworkObjectId} {x.d:0.00} m (height {x.up:+0.00;-0.00}, clear of its parts {Clear(x.g)} m, shown {Shown(x.g)})"))));
            }
            if (side != "host") yield break;
            foreach (var (body, item) in GearSpawner.PlacedBy)
            {
                if (body == null || item == null) { Plugin.Log.LogInfo("[GEARCHECK] host put: (gone since)"); continue; }
                var parts = body.PartPositions;
                Plugin.Log.LogInfo($"[GEARCHECK] host put {item.itemProperties.itemName} #{item.NetworkObjectId} by body #{body.NetworkObjectId}: {Spots.Flat(item.transform.position - body.transform.position):0.00} m away"
                    + $", clear of its parts {(parts.Count == 0 ? "?" : parts.Min(p => Spots.Flat(p - item.transform.position)).ToString("0.00"))} m, height {item.transform.position.y - body.transform.position.y:+0.00;-0.00}");
            }
        }

        /// <summary>Does it have a renderer that's switched on?</summary>
        static string Shown(GrabbableObject g) => g.GetComponentsInChildren<Renderer>().Any(r => r.enabled && r.gameObject.activeInHierarchy) ? "yes" : "no";
    }
}
