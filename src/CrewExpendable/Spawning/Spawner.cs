using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace CrewExpendable
{
    /// <summary>Host: puts the bodies and their gear in the building. Nothing here uses the moon's scrap list, its random
    /// numbers or its totals, and any moon with an interior works.</summary>
    internal static class Spawner
    {
        [HarmonyPatch(typeof(RoundManager), "GeneratedFloorPostProcessing")]
        internal static class LandingPatch
        {
            // after the interior, its scrap and its traps have been made
            [HarmonyPriority(Priority.Last)]
            static void Postfix() { Landing++; Warnings.Promised = null; FamilyLetters.Sold = false; Raise.NewLanding(); if (Net.IsHost) StartOfRound.Instance.StartCoroutine(Run());
#if DEBUG
                StartOfRound.Instance.StartCoroutine(GearCheck.Log(Landing)); // every player's game: what's by each body
#endif
            }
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
            int floor = Spots.Floor(nodes.Count);
            var level = StartOfRound.Instance.currentLevel;
            var (most, amount) = Moons.For(level);
            int want = GearTable.Bodies(rng, floor, c.SmallInterior.Value, c.LargeInterior.Value, most, c.SizeCurve.Value, c.Spread.Value, amount);
            Plugin.Log.LogInfo($"{StartOfRound.Instance.currentLevel?.PlanetName}: {floor} m2 of floor inside, risk {level.riskLevel}, {amount:0.##}x the usual number, at most {most}: {want} bodies wanted");
            if (nodes.Count == 0) return;
            var parts = RemnantsMod.Parts;
            bool gearByTheirs = parts.GearByTheirs && want > 0; // a moon set to no bodies gets no gear from this mod either
            // nothing to place, and nothing of Remnants' to add to
            if ((want == 0 || !parts.UsePlaces) && !gearByTheirs && !(parts.TheirBodies && c.RemnantsLetters.Value)) return;

            var spots = Spots.Find(nodes);
            var all = spots.ToList();
            var theirs = new List<Vector3>();
            var placedByIt = RemnantsMod.Bodies().Select(b => b.NetworkObjectId).ToList(); // its own, already placed
#if DEBUG
            GearSpawner.Charges.Clear();
            GearSpawner.PlacedBy.Clear();
#endif
            var deaths = Moons.Deaths(level);
            if (deaths.Count > 0) Plugin.Log.LogInfo("Kinds of body here, besides the plain one: " + string.Join(", ", deaths.Select(d => $"{StartOfRound.Instance.playerRagdolls[d.kind].name} {d.weight:0.###}")));
            var table = GearSpawner.Table();
            var copies = new Dictionary<string, int>();
            var chances = new[] { c.One.Value, c.Two.Value, c.Three.Value, c.Four.Value };
            int bodies = 0, notes = 0;
            var gear = new List<string>();
            var waiting = new List<GearSpawner.ByBody>();
            List<string> Draw(Spot s)
            {
                var names = new List<string>();
                for (int n = GearTable.Pieces(rng, chances, s.Far, c.FarBonus.Value); n > 0; n--)
                {
                    var name = table.Draw(rng, i => c.MaxCopies.Value == 0 || !copies.TryGetValue(i, out var k) || k < c.MaxCopies.Value);
                    if (name == null) break;
                    copies.TryGetValue(name, out var had); copies[name] = had + 1;
                    names.Add(name);
                }
                return names;
            }
            // by a body that's already lying still (Remnants'): put it down now
            void AddGear(Spot s)
            {
                var taken = new List<Vector3>();
                foreach (var name in Draw(s))
                {
                    var at = Spots.Beside(rng, s.At, null, taken);
                    if (GearSpawner.SpawnGear(rng, name, at, s.Far) != null) { gear.Add(name); taken.Add(at); }
                }
            }

            while (parts.UsePlaces && bodies + theirs.Count < want && spots.Count > 0)
            {
                var s = Spots.Pick(rng, spots);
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
                // its letter and gear go down once it has fallen and come to rest (PlaceBy)
                var by = new GearSpawner.ByBody { Body = body, Spot = s, Note = rng.NextDouble() < c.NoteChance.Value };
                if (parts.OurGear) by.Gear = Draw(s);
                if (by.Note || by.Gear.Count > 0) waiting.Add(by);
            }

            // Remnants' bodies: the ones it placed by its gear, and any it's placing for us now
            RemnantsMod.Place(theirs);
            int near = 0;
            foreach (var b in RemnantsMod.Bodies().Where(RemnantsMod.OnMoon))
            {
                near++;
                var at = NavMesh.SamplePosition(b.transform.position, out var hit, 4f, NavMesh.AllAreas) ? hit.position : b.transform.position;
                if (c.RemnantsLetters.Value && rng.NextDouble() < c.NoteChance.Value) { CrewNote.Spawn(Spots.Beside(rng, at), null, Landing); notes++; }
                if (gearByTheirs && placedByIt.Contains(b.NetworkObjectId))
                    AddGear(new Spot { At = at, Far = all.Count == 0 ? 0.5f : all.OrderBy(o => (o.At - at).sqrMagnitude).First().Far });
            }
            if (RemnantsMod.Installed) Plugin.Log.LogInfo($"Remnants (bodies: {c.RemnantsBodies.Value}, gear: {c.RemnantsGear.Value}): {near} of its bodies here, {theirs.Count} of them where ours would be");
            void Done(List<string> later, int laterNotes)
            {
                var kinds = gear.Concat(later).GroupBy(n => n).OrderBy(g => g.Key).Select(g => $"{g.Key} x{g.Count()}");
                Plugin.Log.LogInfo($"Placed {bodies} bodies with {notes + laterNotes} notes and {gear.Count + later.Count} pieces of gear: {string.Join(", ", kinds)}");
            }
            if (waiting.Count == 0) Done(new List<string>(), 0);
            else StartOfRound.Instance.StartCoroutine(GearSpawner.PlaceBy(waiting, new System.Random(rng.Next()), Landing, Done));
        }
    }
}
