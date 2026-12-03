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
            var table = new GearTable(items, Plugin.C.TicketScale.Value);
            Plugin.Log.LogInfo($"Gear table ({table.Rows.Count} items, {table.Total} tickets): " + string.Join(", ", table.Rows.Select(r => $"{r.Name} ${r.Price:0} = {r.Tickets}")));
            return table;
        }

        /// <summary>Which item each name in the table is. Mods can use the same name (Lategame Upgrades has a Bomb that isn't
        /// gear), so the one that's placed has to be the one that was priced.</summary>
        internal static readonly Dictionary<string, Item> Chosen = new Dictionary<string, Item>();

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
                if (Chosen.ContainsKey(key) || i.spawnPrefab == null || i == CrewBody.Item || i == CrewNote.Item || list.Contains(key) != (c.Mode.Value == ListMode.Whitelist)) continue;
                // the normal price, not today's sale; otherwise 100 times the average of what it sells for (the game scales values down)
                float price = prices.TryGetValue(key, out var p) ? p : rnd.TryGetValue(i.itemName, out var r) && r > 0 ? r : i.creditsWorth > 0 ? i.creditsWorth
                    : (i.minValue + i.maxValue) / 2f * RoundManager.Instance.scrapValueMultiplier * 100f;
                if (price <= 0f && missing.TryGetValue(key, out var m)) price = m;
                if (price <= 0f) { Plugin.Log.LogWarning($"{i.itemName} has no price or value, so it can't be found. Add one to MissingPrices, like {i.itemName}=60"); continue; }
                yield return (i, price);
            }
        }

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
        internal static bool TestGear(string name, Vector3 at) => SpawnGear(new System.Random(1), name, new Spot { At = at, Far = 0f });
#endif

        internal static bool SpawnGear(System.Random rng, string name, Spot s)
        {
            var c = Plugin.C;
            if (!Chosen.TryGetValue(GearTable.Norm(name), out var item) || item == null || item.spawnPrefab == null) return false;
            var at = Spots.Beside(rng, s.At);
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
                if (item.requiresBattery && CompanyRnDMod.HasCharge(item.itemName))
                    StartOfRound.Instance.StartCoroutine(SetCharge(g, GearTable.Charge(rng, c.MaxCharge.Value, c.FarCharge.Value, s.Far)));
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't place {name}: {e.Message}"); return false; }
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
