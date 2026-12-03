using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace CrewExpendable
{
    /// <summary>Keeps bodies and found gear out of the day's scrap numbers (what's been found, which the game uses to decide
    /// on extra monsters, and what's been collected, which sets the grade). They keep their value, and can be sold.
    /// Everyone's game keeps its own numbers, so everyone marks them.</summary>
    internal static class Uncounted
    {
        static readonly HashSet<GrabbableObject> items = new HashSet<GrabbableObject>();

        public static void Mark(GrabbableObject g)
        {
            if (g == null) return;
            items.RemoveWhere(i => i == null);
            items.Add(g);
            g.scrapPersistedThroughRounds = true; // what the game calls scrap that was already counted on an earlier day
        }

        [HarmonyPatch(typeof(GrabbableObject), "EquipItem")]
        internal static class EquipPatch
        {
            // the game adds an item's value to what's been found the first time it's held
            static void Prefix(GrabbableObject __instance) { if (items.Contains(__instance)) __instance.hasBeenHeld = true; }
        }

        const string GeneralImprovements = "ShaosilGaming.GeneralImprovements";

        /// <summary>When scrap values are sent out, GeneralImprovements makes the moon's total the value of all the scrap
        /// outside the ship, which includes ours. This takes ours off again, straight after. (The game's own total never
        /// includes ours, so without it there's nothing to do.)</summary>
        [HarmonyPatch(typeof(RoundManager), "SyncScrapValuesClientRpc")]
        internal static class TotalPatch
        {
            [HarmonyPriority(Priority.Last), HarmonyAfter(GeneralImprovements)]
            static void Postfix(RoundManager __instance, System.Reflection.MethodBase __originalMethod)
            {
                var patches = Harmony.GetPatchInfo(__originalMethod);
                if (patches == null || !patches.Postfixes.Any(p => p.owner == GeneralImprovements)) return;
                // the same scrap it counts
                int ours = items.Where(i => i != null && i.itemProperties != null && i.itemProperties.isScrap && i.itemProperties.minValue > 0
                    && !i.isInShipRoom && !i.isInElevator).Sum(i => i.scrapValue);
                __instance.totalScrapValueInLevel = Math.Max(0f, __instance.totalScrapValueInLevel - ours);
            }
        }
    }

    /// <summary>Host: puts the bodies and their gear in the building. Nothing here uses the moon's scrap list, its random
    /// numbers or its totals, and any moon with an interior works.</summary>
    internal static class Spawner
    {
        class Spot { public Vector3 At; public float Main, Fire, Far; public double Weight; }

        [HarmonyPatch(typeof(RoundManager), "GeneratedFloorPostProcessing")]
        internal static class LandingPatch
        {
            // after the interior, its scrap and its traps have been made
            [HarmonyPriority(Priority.Last)]
            static void Postfix() { Landing++; Warnings.Promised = null; FamilyLetters.Sold = false; Raise.NewLanding(); if (Net.IsHost) StartOfRound.Instance.StartCoroutine(Run()); }
        }

        static IEnumerator Run()
        {
            yield return new WaitForSeconds(2f);
            try { Place(); }
            catch (Exception e) { Plugin.Log.LogError($"Couldn't place bodies on this moon: {e}"); }
        }

        /// <summary>Goes up with each landing, so a note from an earlier one doesn't give hints about this one.</summary>
        internal static int Landing;

        internal static void Place()
        {
            var c = Plugin.C;
            var rm = RoundManager.Instance;
            var rng = new System.Random(StartOfRound.Instance.randomMapSeed ^ 0x43524557);
            var nodes = (rm.insideAINodes ?? new GameObject[0]).Where(n => n != null).Select(n => n.transform.position).ToList();
            int floor = Floor(nodes.Count);
            var level = StartOfRound.Instance.currentLevel;
            var (most, amount) = Moons.For(level);
            int want = GearTable.Bodies(rng, floor, c.SmallInterior.Value, c.LargeInterior.Value, most, c.SizeCurve.Value, c.Spread.Value, amount);
            Plugin.Log.LogInfo($"{StartOfRound.Instance.currentLevel?.PlanetName}: {floor} m2 of floor inside, risk {level.riskLevel}, {amount:0.##}x the usual number, at most {most}: {want} bodies wanted");
            if (nodes.Count == 0) return;
            var parts = RemnantsMod.Parts;
            bool gearByTheirs = parts.GearByTheirs && want > 0; // a moon set to no bodies gets no gear from this mod either
            // nothing to place, and nothing of Remnants' to add to
            if ((want == 0 || !parts.UsePlaces) && !gearByTheirs && !(parts.TheirBodies && c.RemnantsLetters.Value)) return;

            var spots = Spots(nodes);
            var all = spots.ToList();
            var theirs = new List<Vector3>();
            var placedByIt = RemnantsMod.Bodies().Select(b => b.NetworkObjectId).ToList(); // its own, already placed
#if DEBUG
            Charges.Clear();
#endif
            var deaths = Moons.Deaths(level);
            if (deaths.Count > 0) Plugin.Log.LogInfo("Kinds of body here, besides the plain one: " + string.Join(", ", deaths.Select(d => $"{StartOfRound.Instance.playerRagdolls[d.kind].name} {d.weight:0.###}")));
            var table = Table();
            var copies = new Dictionary<string, int>();
            var chances = new[] { c.One.Value, c.Two.Value, c.Three.Value, c.Four.Value };
            int bodies = 0, gear = 0, notes = 0;
            void AddGear(Spot s)
            {
                for (int n = GearTable.Pieces(rng, chances, s.Far, c.FarBonus.Value); n > 0; n--)
                {
                    var name = table.Draw(rng, i => c.MaxCopies.Value == 0 || !copies.TryGetValue(i, out var k) || k < c.MaxCopies.Value);
                    if (name == null) break;
                    if (!SpawnGear(rng, name, s)) continue;
                    copies.TryGetValue(name, out var had); copies[name] = had + 1; gear++;
                }
            }

            while (parts.UsePlaces && bodies + theirs.Count < want && spots.Count > 0)
            {
                var s = Pick(rng, spots);
                if (s == null) break;
                spots.RemoveAll(o => o == s || Vector3.Distance(o.At, s.At) < c.Spacing.Value);
                if (parts.TheirsHere(rng.NextDouble()))
                {
                    theirs.Add(s.At);
                    if (parts.OurGear) AddGear(s);
                    continue;
                }
                int lo = Math.Min(c.MinValue.Value, c.MaxValue.Value), hi = Math.Max(c.MinValue.Value, c.MaxValue.Value);
                var body = CrewBody.Spawn(s.At, GearTable.SeedWithKind(rng.Next(), GearTable.PickKind(rng, c.PlainChance.Value, deaths)), rng.Next(lo, hi + 1));
                bodies++;
                if (rng.NextDouble() < c.NoteChance.Value) { CrewNote.Spawn(Beside(rng, s.At), body, Landing); notes++; }
                if (parts.OurGear) AddGear(s);
            }

            // Remnants' bodies: the ones it placed by its gear, and any it's placing for us now
            RemnantsMod.Place(theirs);
            int near = 0;
            foreach (var b in RemnantsMod.Bodies().Where(RemnantsMod.OnMoon))
            {
                near++;
                var at = NavMesh.SamplePosition(b.transform.position, out var hit, 4f, NavMesh.AllAreas) ? hit.position : b.transform.position;
                if (c.RemnantsLetters.Value && rng.NextDouble() < c.NoteChance.Value) { CrewNote.Spawn(Beside(rng, at), null, Landing); notes++; }
                if (gearByTheirs && placedByIt.Contains(b.NetworkObjectId))
                    AddGear(new Spot { At = at, Far = all.Count == 0 ? 0.5f : all.OrderBy(o => (o.At - at).sqrMagnitude).First().Far });
            }
            if (RemnantsMod.Installed) Plugin.Log.LogInfo($"Remnants (bodies: {c.RemnantsBodies.Value}, gear: {c.RemnantsGear.Value}): {near} of its bodies here, {theirs.Count} of them where ours would be");
            Plugin.Log.LogInfo($"Placed {bodies} bodies with {notes} notes and {gear} pieces of gear: {string.Join(", ", copies.OrderBy(k => k.Key).Select(k => $"{k.Key} x{k.Value}"))}");
        }

        // ---------------- where ----------------
        /// <summary>How much floor there is to walk on inside (m2). Interiors are far below the moon's surface.</summary>
        internal static int Floor(int nodes)
        {
            var t = NavMesh.CalculateTriangulation();
            double floor = 0;
            for (int i = 0; i + 2 < t.indices.Length; i += 3)
            {
                Vector3 a = t.vertices[t.indices[i]], b = t.vertices[t.indices[i + 1]], c = t.vertices[t.indices[i + 2]];
                if (a.y < -80f && b.y < -80f && c.y < -80f) floor += Vector3.Cross(b - a, c - a).magnitude / 2f;
            }
            // a modded interior somewhere else: estimate it (there were 16 to 30 m2 for each point monsters walk between)
            return floor >= 100 ? (int)floor : nodes * 18;
        }

        /// <summary>Every place a body could be: walkable from the main entrance, with how far it is from each kind of exit.</summary>
        static List<Spot> Spots(List<Vector3> nodes)
        {
            var c = Plugin.C;
            var doors = Object.FindObjectsOfType<EntranceTeleport>().Where(d => d != null && !d.isEntranceToBuilding).ToList();
            Vector3 Door(EntranceTeleport d) => d.entrancePoint != null ? d.entrancePoint.position : d.transform.position;
            var main = doors.Where(d => d.entranceId == 0).Select(Door).ToList();
            var fire = doors.Where(d => d.entranceId != 0).Select(Door).ToList();
            if (main.Count == 0) Plugin.Log.LogWarning("No main entrance found inside; its distances don't count on this moon");
            if (main.Count == 0 && fire.Count > 0) main = fire; // still somewhere players can come from

            var spots = new List<Spot>();
            foreach (var n in nodes)
            {
                if (!NavMesh.SamplePosition(n, out var hit, 4f, NavMesh.AllAreas)) continue;
                float m = main.Count == 0 ? 0f : Walk(hit.position, main), f = fire.Count == 0 ? float.NaN : Walk(hit.position, fire);
                if (float.IsInfinity(m)) continue; // can't be reached
                if (main.Count > 0 && m < c.MinFromMain.Value || f < c.MinFromFire.Value) continue;
                spots.Add(new Spot { At = hit.position, Main = m, Fire = f });
            }
            if (spots.Count == 0) { Plugin.Log.LogWarning("Nowhere in this interior fits the distance settings; no bodies here"); return spots; }

            float furthest = Mathf.Max(0.01f, spots.Max(s => s.Main));
            var reachable = spots.Where(s => !float.IsNaN(s.Fire) && !float.IsInfinity(s.Fire)).ToList();
            float furthestFire = reachable.Count == 0 ? 0f : Mathf.Max(0.01f, reachable.Max(s => s.Fire));
            foreach (var s in spots)
            {
                s.Far = s.Main / furthest;
                float fire01 = float.IsInfinity(s.Fire) ? 1f : s.Fire / Mathf.Max(0.01f, furthestFire);
                s.Weight = Mathf.Lerp(c.NearMain.Value, c.FarMain.Value, s.Far) * (float.IsNaN(s.Fire) ? 1f : Mathf.Lerp(c.NearFire.Value, c.FarFire.Value, fire01));
            }
            return spots;
        }

        /// <summary>How far it is to walk to the nearest of these (infinity: there's no way).</summary>
        static float Walk(Vector3 from, List<Vector3> to)
        {
            float best = float.PositiveInfinity;
            var path = new NavMeshPath();
            foreach (var t in to)
            {
                if (!NavMesh.SamplePosition(t, out var end, 5f, NavMesh.AllAreas) || !NavMesh.CalculatePath(from, end.position, NavMesh.AllAreas, path)
                    || path.status != NavMeshPathStatus.PathComplete) continue;
                float d = 0f;
                var p = path.corners;
                for (int i = 1; i < p.Length; i++) d += Vector3.Distance(p[i - 1], p[i]);
                best = Mathf.Min(best, d);
            }
            // mines have an elevator instead of a walkable way to the main entrance: use the straight distance there
            if (float.IsInfinity(best) && Object.FindObjectOfType<MineshaftElevatorController>() != null) best = to.Min(t => Vector3.Distance(from, t));
            return best;
        }

        static Spot Pick(System.Random rng, List<Spot> spots)
        {
            double total = spots.Sum(s => s.Weight);
            if (total <= 0) return null; // every weight is 0
            double roll = rng.NextDouble() * total;
            foreach (var s in spots) if ((roll -= s.Weight) < 0) return s;
            return spots.Last(s => s.Weight > 0);
        }

        // ---------------- gear ----------------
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

        /// <summary>Within reach of a body, on the floor.</summary>
        static Vector3 Beside(System.Random rng, Vector3 body)
        {
            double turn = rng.NextDouble() * Math.PI * 2, away = 0.7 + rng.NextDouble() * 0.8;
            var at = body + new Vector3((float)(Math.Cos(turn) * away), 0f, (float)(Math.Sin(turn) * away));
            return NavMesh.SamplePosition(at, out var hit, 1.5f, NavMesh.AllAreas) ? hit.position : body;
        }

#if DEBUG
        /// <summary>For the self-test: put one piece of gear here.</summary>
        internal static bool TestGear(string name, Vector3 at) => SpawnGear(new System.Random(1), name, new Spot { At = at, Far = 0f });
#endif

        static bool SpawnGear(System.Random rng, string name, Spot s)
        {
            var c = Plugin.C;
            if (!Chosen.TryGetValue(GearTable.Norm(name), out var item) || item == null || item.spawnPrefab == null) return false;
            var at = Beside(rng, s.At);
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
