using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrewExpendable
{
    /// <summary>Host: the gear that can be found by bodies, and placing it with its charge.</summary>
    internal static class GearSpawner
    {
        /// <summary>Everything that can be found: what the store sells that does something when it's used, Company R&D's
        /// gear, and ExtraItems.</summary>
        public static GearTable Table()
        {
            var items = new List<(string, float)>();
            Chosen.Clear();
            foreach (var (item, price) in Found())
            {
                var key = GearTable.Norm(item.itemName);
                if (key == "" || Chosen.ContainsKey(key)) continue; // another item with this name came first
                Chosen[key] = item;
                items.Add((item.itemName, price));
            }
            var table = new GearTable(items, Plugin.C.TicketScale.Value, n => Api.WeightOf(Chosen[GearTable.Norm(n)]));
            Plugin.Log.LogInfo($"Gear table ({table.Rows.Count} items, {table.Total} tickets): " + string.Join(", ", table.Rows.Select(r => $"{r.Name} ${r.Price:0} = {r.Tickets}" + (r.Weight != 1f ? $" (x{r.Weight:0.##})" : ""))));
            var off = items.Select(i => i.Item1).Where(n => !table.Rows.Any(r => r.Name == n)).ToList();
            if (off.Count > 0) Plugin.Log.LogInfo("Left out by other mods (weight 0): " + string.Join(", ", off));
            Last = table;
            return table;
        }

        /// <summary>Which item each name in the table is. Mods can use the same name (Lategame Upgrades has a Bomb that isn't
        /// gear), so the one that's placed has to be the one that was priced.</summary>
        internal static readonly Dictionary<string, Item> Chosen = new Dictionary<string, Item>();

        /// <summary>The newest table (for Api.Chances).</summary>
        internal static GearTable Last;

        /// <summary>Names already reported as not being gear (once per game, not every landing).</summary>
        static readonly HashSet<string> NotGear = new HashSet<string>();

        /// <summary>Everything that can be found, with its price. If several have the same name, the first is used: the
        /// store's, then ones that do something when used, then ones with a price or value.</summary>
        static IEnumerable<(Item item, float price)> Found()
        {
            var c = Plugin.C;
            var all = StartOfRound.Instance.allItemsList.itemsList;
            var prices = GearTable.ReadPrices(c.Prices.Value);
            var missing = GearTable.ReadPrices(c.MissingPrices.Value);
            var list = GearTable.Names(c.List.Value);
            var extra = GearTable.Names(c.Extra.Value);
            var store = Object.FindObjectOfType<Terminal>()?.buyableItemsList ?? new Item[0];
            var rnd = CompanyRnDMod.Gear();
            foreach (var i in store.Where(i => i != null && UsedWhileCarried(i)).Concat(all.Where(i => i != null && (rnd.ContainsKey(i.itemName) || extra.Contains(GearTable.Norm(i.itemName))))
                .OrderByDescending(UsedWhileCarried).ThenByDescending(i => i.creditsWorth > 0 || i.maxValue > 0)))
            {
                var key = GearTable.Norm(i.itemName);
                if (IsAmmo(i)) continue; // only ever found with its gun (ShotgunShells)
                if (Chosen.ContainsKey(key) || i.spawnPrefab == null || i == CrewBody.Item || i == CrewNote.Item || list.Contains(key) != (c.Mode.Value == ListMode.Whitelist)) continue;
                // the normal price, not today's sale; otherwise 100 times the average of what it sells for (the game scales values down)
                float price = prices.TryGetValue(key, out var p) ? p : rnd.TryGetValue(i.itemName, out var r) && r > 0 ? r : i.creditsWorth > 0 ? i.creditsWorth
                    : (i.minValue + i.maxValue) / 2f * RoundManager.Instance.scrapValueMultiplier * 100f;
                if (price <= 0f && missing.TryGetValue(key, out var m)) price = m;
                if (price <= 0f)
                {
                    // an ExtraItems name that here only matches something that isn't gear (Lategame Upgrades' Bomb is a contract's
                    // bomb to defuse, not the throwable one ExtraItems means): it's simply not gear, so nothing needs pricing
                    if (!UsedWhileCarried(i)) { if (NotGear.Add(key)) Plugin.Log.LogInfo($"{i.itemName}: the only item called that here can't be used and has no price or value, so it isn't gear and can't be found"); continue; }
                    Plugin.Log.LogWarning($"{i.itemName} has no price or value, so it can't be found. Add one to MissingPrices, like {i.itemName}=60"); continue;
                }
                yield return (i, price);
            }
        }

        static bool IsAmmo(Item i) => i.spawnPrefab != null && i.spawnPrefab.GetComponent<GunAmmo>() != null;

        /// <summary>The item for this gun's ammo (GunAmmo.ammoType = ShotgunItem.gunCompatibleAmmoID), or null.</summary>
        static Item AmmoFor(ShotgunItem gun)
        {
            foreach (var i in StartOfRound.Instance.allItemsList.itemsList)
            {
                var a = i != null && i.spawnPrefab != null ? i.spawnPrefab.GetComponent<GunAmmo>() : null;
                if (a != null && a.ammoType == gun.gunCompatibleAmmoID) return i;
            }
            return null;
        }

        /// <summary>Host: ShotgunShells of the gun's own ammo, in a little row beside it (her ask 2026-12-12: "all shotguns always
        /// spawn with at least 2 shells").</summary>
        static void Shells(System.Random rng, ShotgunItem gun, Vector3 at)
        {
            int n = Plugin.C.ShotgunShells.Value;
            var ammo = n > 0 ? AmmoFor(gun) : null;
            if (ammo == null) return;
            var side = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * Vector3.forward;
            for (int k = 0; k < n; k++)
            {
                try
                {
                    var go = Object.Instantiate(ammo.spawnPrefab, at + side * (0.3f + 0.15f * k) + Vector3.up * 0.3f, Quaternion.identity, RoundManager.Instance.spawnedScrapContainer);
                    var g = go.GetComponent<GrabbableObject>();
                    g.fallTime = 0f;
                    go.GetComponent<NetworkObject>().Spawn();
                    if (ammo.isScrap) Uncounted.Mark(g);
#if DEBUG
                    ShellsPlaced.Add((gun, g));
#endif
                }
                catch (Exception e) { Plugin.Log.LogWarning($"Couldn't place a shell by a shotgun: {e.Message}"); }
            }
        }

#if DEBUG
        internal static readonly List<(ShotgunItem gun, GrabbableObject shell)> ShellsPlaced = new List<(ShotgunItem, GrabbableObject)>();
#endif

        /// <summary>Does it do something when you use it? (Its own code handles being used, so decorations don't count.)</summary>
        static bool UsedWhileCarried(Item i)
        {
            var g = i.spawnPrefab != null ? i.spawnPrefab.GetComponent<GrabbableObject>() : null;
            if (g == null) return false;
            var m = g.GetType().GetMethod("ItemActivate", new[] { typeof(bool), typeof(bool) });
            return m != null && m.DeclaringType != typeof(GrabbableObject) && m.DeclaringType != typeof(PhysicsProp);
        }

#if DEBUG
        /// <summary>For the self-test: put one piece of gear here.</summary>
        internal static bool TestGear(string name, Vector3 at) => SpawnGear(new System.Random(1), name, Spots.Beside(new System.Random(1), at), 0f) != null;
#endif

        /// <summary>One body's letter and gear, to be put down once it has come to rest.</summary>
        internal class ByBody { public CrewBody Body; public Spot Spot; public bool Note; public List<string> Gear = new List<string>(); }

        /// <summary>Host: waits for the bodies to come to rest, then puts each one's letter and gear on the floor beside it, clear of
        /// its arms and legs (put down earlier, a body could fall on top of them and hide them). Then tells done what was placed.</summary>
        internal static IEnumerator PlaceBy(List<ByBody> waiting, System.Random rng, int landing, Action<List<string>, int> done)
        {
            Busy++;
            try
            {
                // a body settles within about 6 seconds; one that's been picked up already won't
                for (float t = 0f; t < 12f && waiting.Any(w => w.Body != null && !w.Body.Settled && !w.Body.isHeld); t += 0.25f)
                    yield return new WaitForSeconds(0.25f);
                if (landing != Spawner.Landing || StartOfRound.Instance == null || StartOfRound.Instance.inShipPhase) yield break; // gone already
                var placed = new List<string>();
                int notes = 0;
                foreach (var w in waiting)
                {
                    try
                    {
                        bool resting = w.Body != null && w.Body.Settled && !w.Body.isHeld;
                        var at = resting ? w.Body.transform.position : w.Spot.At; // a resting body's item is on the floor under its middle
                        var parts = resting ? w.Body.PartPositions : new List<Vector3>();
                        var taken = new List<Vector3>();
                        if (w.Note)
                        {
                            var spot = Spots.Beside(rng, at, parts, taken);
                            var note = CrewNote.Spawn(spot, w.Body, landing); notes++; taken.Add(spot);
#if DEBUG
                            if (note != null) PlacedBy.Add((w.Body, note));
#endif
                        }
                        foreach (var name in w.Gear)
                        {
                            var spot = Spots.Beside(rng, at, parts, taken);
                            var g = SpawnGear(rng, name, spot, w.Spot.Far);
                            if (g == null) continue;
                            placed.Add(name); taken.Add(spot);
#if DEBUG
                            PlacedBy.Add((w.Body, g));
#endif
                        }
                    }
                    catch (Exception e) { Plugin.Log.LogWarning($"Couldn't put a body's letter or gear beside it: {e.Message}"); }
                }
                done(placed, notes);
            }
            finally { Busy--; }
        }

#if DEBUG
        /// <summary>For the tests: each letter and piece of gear put down by a body, with its body.</summary>
        internal static readonly List<(CrewBody body, GrabbableObject item)> PlacedBy = new List<(CrewBody, GrabbableObject)>();
#endif

        /// <summary>How many PlaceBy are still waiting for bodies to rest.</summary>
        internal static int Busy;

        /// <summary>Host: puts one piece of gear here (it drops to the floor), with its value and charge. Null if it couldn't.</summary>
        internal static GrabbableObject SpawnGear(System.Random rng, string name, Vector3 at, float far)
        {
            var c = Plugin.C;
            if (!Chosen.TryGetValue(GearTable.Norm(name), out var item) || item == null || item.spawnPrefab == null) return null;
            try
            {
                var go = Object.Instantiate(item.spawnPrefab, at + Vector3.up * 0.3f, Quaternion.identity, RoundManager.Instance.spawnedScrapContainer);
                var g = go.GetComponent<GrabbableObject>();
                g.fallTime = 0f;
                go.GetComponent<NetworkObject>().Spawn();
                if (item.isScrap)
                {
                    int value = Math.Max(1, (int)(rng.Next(item.minValue, Math.Max(item.minValue, item.maxValue) + 1) * RoundManager.Instance.scrapValueMultiplier));
                    g.SetScrapValue(value);
                    Uncounted.Mark(g);
                    Net.SendValue(g, value);
                }
                if (g is ShotgunItem gun) Shells(rng, gun, at);
                if (item.requiresBattery && CompanyRnDMod.HasCharge(item.itemName))
                    StartOfRound.Instance.StartCoroutine(SetCharge(g, GearTable.Charge(rng, c.MaxCharge.Value, c.FarCharge.Value, far)));
                return g;
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't place {name}: {e.Message}"); return null; }
        }

#if DEBUG
        /// <summary>For the self-test: the charge each item was given.</summary>
        internal static readonly Dictionary<GrabbableObject, float> Charges = new Dictionary<GrabbableObject, float>();
#endif

        /// <summary>Once the item has started up (which can set its battery), give it its charge, on every player's game.</summary>
        static IEnumerator SetCharge(GrabbableObject g, float charge)
        {
            yield return new WaitForSeconds(1f);
            if (g == null || !g.IsSpawned || g.isHeld) yield break;
            g.insertedBattery = new Battery(charge <= 0.01f, charge);
#if DEBUG
            Charges[g] = charge;
#endif
            g.SyncBatteryServerRpc(Mathf.RoundToInt(charge * 100f));
        }
    }
}
