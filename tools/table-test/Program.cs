// dotnet run --project tools/table-test : checks the mod's own draw code (GearTable.cs) outside the game
using System;
using System.Linq;
using CrewExpendable;

int failed = 0;
void Check(string what, bool ok, string got = "") { Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {what}  {got}"); if (!ok) failed++; }

// the example in the design: 100 / price, rounded down, at least 1, in alphabetical order
var ex = new GearTable(new[] { ("Walkie Talkie", 10f), ("Shotgun", 100f), ("Airhorn", 5f), ("Shovel", 15f) }, 100f);
var exText = string.Join(", ", ex.Rows.Select(r => $"{r.Name} {r.Tickets}"));
Check("example table", exText == "Airhorn 20, Shotgun 1, Shovel 6, Walkie Talkie 10", exText);
Check("never below 1 ticket", GearTable.TicketsFor(90000f, 1000f) == 1);
Check("tiny prices can't overflow", GearTable.TicketsFor(0.0001f, 1000000f) == 1000000);
Check("no price, no row; same name once", new GearTable(new[] { ("Ammo", 0f), ("Shovel", 30f), ("shovel ", 40f) }, 1000f).Rows.Count == 1);
Check("an empty table draws nothing", new GearTable(new (string, float)[0], 1000f).Draw(new Random(1)) == null);

const int N = 400000;
var rng = new Random(978);
var counts = Enumerable.Range(0, N).Select(_ => ex.Draw(rng)).GroupBy(n => n).ToDictionary(g => g.Key, g => g.Count() / (double)N);
Check("draws match the tickets", ex.Rows.All(r => Math.Abs(counts[r.Name] - r.Tickets / (double)ex.Total) < 0.005), string.Join(", ", counts.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value:P1}")));
Check("items at their limit are never drawn", Enumerable.Range(0, 20000).All(_ => ex.Draw(rng, n => n != "Airhorn") != "Airhorn"));

var ch = new[] { 0.25f, 0.125f, 0.0625f, 0.03125f };
double[] Share(float far) { var c = new int[5]; for (int i = 0; i < N; i++) c[GearTable.Pieces(rng, ch, far, 0.5f)]++; return c.Select(x => x / (double)N).ToArray(); }
string P(double[] s) => string.Join(" / ", s.Select(x => x.ToString("P1")));
var mid = Share(0.5f); var near = Share(0f); var farS = Share(1f);
Check("middle: 53.1 / 25 / 12.5 / 6.25 / 3.1%", Math.Abs(mid[0] - 0.53125) < 0.005 && Enumerable.Range(0, 4).All(i => Math.Abs(mid[i + 1] - ch[i]) < 0.005), P(mid));
Check("entrance: half the chances", Enumerable.Range(0, 4).All(i => Math.Abs(near[i + 1] - ch[i] * 0.5) < 0.005), P(near));
Check("furthest: 1.5 times the chances", Enumerable.Range(0, 4).All(i => Math.Abs(farS[i + 1] - ch[i] * 1.5) < 0.005), P(farS));
Check("chances over 100% still work", Enumerable.Range(0, 5000).All(_ => GearTable.Pieces(rng, new[] { 1f, 1f, 1f, 1f }, 1f, 1f) is >= 1 and <= 4));

var c0 = Enumerable.Range(0, 50000).Select(_ => GearTable.Charge(rng, 0.2f, 0.25f, 0f)).ToList();
var c1 = Enumerable.Range(0, 50000).Select(_ => GearTable.Charge(rng, 0.2f, 0.25f, 1f)).ToList();
Check("charge: 0-20% at the entrance, 0-5% at the furthest point", c0.Min() >= 0 && c0.Max() <= 0.2f && c0.Max() > 0.19f && c1.Max() <= 0.0501f && c1.Average() < c0.Average(), $"{c0.Max():P1}, {c1.Max():P1}");

int[] B(int size) => Enumerable.Range(0, 20000).Select(_ => GearTable.Bodies(rng, size, 20, 200, 16, 1f, 0.25f)).ToArray();
Check("bodies: always 0-16, and more in bigger interiors", new[] { 0, 20, 60, 110, 160, 200, 999 }.Select(B).All(b => b.Min() >= 0 && b.Max() <= 16)
    && B(20).Average() < B(60).Average() && B(60).Average() < B(110).Average() && B(110).Average() < B(200).Average(), string.Join(", ", new[] { 20, 60, 110, 200 }.Select(x => $"{x}: {B(x).Average():0.0}")));
Check("bodies: a maximum of 0 means none", GearTable.Bodies(rng, 999, 20, 200, 0, 1f, 1f) == 0);

// ---- moons: risk, amounts and kinds of body
Check("risk levels", new[] { "D", "C", "b", "A", "S", "S+", " S++ " }.Select(GearTable.RiskStep).SequenceEqual(new[] { 0, 1, 2, 3, 4, 5, 6 }) && new[] { null, "", "Safe", "???", "Unknown" }.All(r => GearTable.RiskStep(r) == 0));
double Avg(int max, float amount) => Enumerable.Range(0, 20000).Average(_ => GearTable.Bodies(rng, 110, 20, 200, max, 1f, 0.25f, amount));
Check("riskier moons and higher amounts get more, 0 gets none", Avg(16, 1.5f) > Avg(16, 1f) * 1.3 && Avg(16, 0.5f) < Avg(16, 1f) * 0.7 && Avg(16, 0f) == 0, $"{Avg(16, 0.5f):0.0}, {Avg(16, 1f):0.0}, {Avg(16, 1.5f):0.0}");
Check("never more than the most, whatever the amount", Enumerable.Range(0, 20000).All(_ => GearTable.Bodies(rng, 999, 20, 200, 5, 1f, 1f, 10f) <= 5));
Check("setting names", GearTable.SettingName("8 Titan") == "8 Titan" && GearTable.SettingName(" [Bad]=\"moon's\"\\\n ") == "Badmoons" && GearTable.SettingName(null) == "", GearTable.SettingName(" [Bad]=\"moon's\"\\\n "));
var pairs = GearTable.ReadPairs("Girl=HeadBurst; Red Locust Bees = Electrocuted;bad;=x;a=b=c;Girl=Spring");
Check("reads which monster leaves which body", pairs.Count == 3 && pairs[1] == ("redlocustbees", "electrocuted") && pairs.Count(p => p.key == "girl") == 2, string.Join(", ", pairs));
var kindsHere = new System.Collections.Generic.List<(int kind, double weight)> { (1, 0.3), (2, 0.1), (3, 0.0) };
var got = Enumerable.Range(0, N).Select(_ => GearTable.PickKind(rng, 0.5, kindsHere)).GroupBy(k => k).ToDictionary(g => g.Key, g => g.Count() / (double)N);
Check("kinds of body follow their weights, half plain", Math.Abs(got[0] - 0.5) < 0.005 && Math.Abs(got[1] - 0.375) < 0.005 && Math.Abs(got[2] - 0.125) < 0.005 && !got.ContainsKey(3), string.Join(", ", got.OrderBy(k => k.Key).Select(k => $"{k.Key}: {k.Value:P1}")));
Check("no kinds, or no weight, means plain", GearTable.PickKind(rng, 0, new()) == 0 && Enumerable.Range(0, 1000).All(_ => GearTable.PickKind(rng, 0, new() { (4, 0.0) }) == 0));
Check("a saved body keeps its kind", Enumerable.Range(0, 15).All(k => Enumerable.Range(0, 2000).All(_ => { int r = rng.Next(), s = GearTable.SeedWithKind(r, k); return s >= 0 && GearTable.KindInSeed(s) == k; }))
    && GearTable.KindInSeed(GearTable.SeedWithKind(rng.Next(), 15)) == -1 && GearTable.KindInSeed(GearTable.SeedWithKind(rng.Next(), -1)) == -1);

// ---- with Remnants
var choices = new[] { From.Both, From.CrewExpendable, From.Remnants };
var combos = choices.SelectMany(b => choices.Select(g => (b, g, p: new Parts(true, b, g)))).ToList();
Check("Remnants: each setting turns off only the other mod's", combos.All(x => x.p.OurBodies == (x.b != From.Remnants) && x.p.TheirBodies == (x.b != From.CrewExpendable) && x.p.OurGear == (x.g != From.Remnants) && x.p.TheirGear == (x.g != From.CrewExpendable)));
Check("Remnants: its bodies always have somewhere to go", combos.Where(x => x.p.TheirBodies).All(x => x.p.TheirGear != x.p.WePlaceTheirs));
Check("Remnants: gear always has a body to go by", combos.Where(x => x.p.OurGear).All(x => x.p.UsePlaces || x.p.GearByTheirs) && combos.All(x => !(x.p.UsePlaces && x.p.GearByTheirs)));
double Theirs(Parts p) => Enumerable.Range(0, 1000).Average(i => p.TheirsHere(i / 1000.0) ? 1.0 : 0.0);
Check("Remnants: whose body goes in our places", combos.All(x => Math.Abs(Theirs(x.p) - (!x.p.WePlaceTheirs ? 0 : x.p.OurBodies ? 0.5 : 1)) < 0.01));
Check("Remnants: without it, the settings do nothing", choices.SelectMany(b => choices.Select(g => new Parts(false, b, g))).All(p => p.OurBodies && p.OurGear && !p.TheirBodies && !p.TheirGear && !p.GearByTheirs && !p.TheirsHere(0)));

var pr = GearTable.ReadPrices("Ammo=60; Jet-pack = 1500 ;bad;Zap=x;Neg=-5;;A=B=7");
Check("reads prices", pr.Count == 3 && pr["ammo"] == 60f && pr["jetpack"] == 1500f && pr["ab"] == 7f, string.Join(", ", pr.Select(k => $"{k.Key}={k.Value}")));
Check("reads lists", GearTable.Names(" Zap gun; ;PRO-flashlight").SetEquals(new[] { "zapgun", "proflashlight" }));
// ---- notes and letters (the mod's real text)
var words = System.Text.Json.JsonSerializer.Deserialize<LoreText>(System.IO.File.ReadAllText("src/CrewExpendable/Resources/lore.json"),
    new System.Text.Json.JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = true });
Func<string, bool> all = _ => true, none = _ => false;
var titan = new LoreText.Place { Moon = "Level8Titan", Fresh = false };
titan.Monsters.Add("Jester"); titan.Scrap.Add("Mug");
var usedIds = new System.Collections.Generic.HashSet<string>();
int fit = words.Notes.Count(n => LoreText.Fits(n, titan));
var firstRound = Enumerable.Range(0, fit).Select(_ => words.PickNote(rng, titan, all, usedIds)).ToList();
Check("lore: every note that fits comes up once before any repeats", firstRound.All(n => n != null) && firstRound.Select(n => n.Id).Distinct().Count() == fit, $"{fit} of {words.Notes.Count} fit");
Check("lore: only for this moon, its scrap, its monsters and this body", firstRound.All(n => n.Moon is null or "Level8Titan" && n.Scrap is null or "Mug" && n.Monster is null or "Jester" && n.Body == null)
    && firstRound.All(n => (n.Moon ?? "Level8Titan") == "Level8Titan" && (n.Scrap ?? "Mug") == "Mug" && (n.Monster ?? "Jester") == "Jester"));
Check("lore: then it starts again", words.PickNote(rng, titan, all, usedIds) != null);
Check("lore: off means none", words.PickNote(rng, titan, none, usedIds) == null);
Check("lore: one kind only", Enumerable.Range(0, 200).All(_ => words.PickNote(rng, titan, b => b == "canon", usedIds).Basis == "canon"));
Check("lore: saved notes can be found again", words.Notes.All(n => words.ByKey(LoreText.Key(n.Id)) == n) && words.ByKey(0) == null);
var plainOnly = words.PickLetters(rng, 6, 1.0, none);
Check("letters: plain when lore is off, all different, signed", plainOnly.Count == 6 && plainOnly.Distinct().Count() == 6 && plainOnly.All(l => words.Letters.Plain.Any(t => l.StartsWith(t + "\n\n- Their "))));
Check("letters: story when it's on, and never short of letters", words.PickLetters(rng, 10, 1.0, all).Select(l => l.Split("\n\n- ")[0]).Distinct().Count() == 10 && words.PickLetters(rng, 40, 0.6, all).Count == 40);
var signed = words.PickLetters(rng, 2000, 0.5, all).Select(l => l.Split("- Their ")[1]).Distinct().ToList();
Check("letters: all nine relations", signed.Count == 9, string.Join(", ", signed));
Check("warnings: a known monster and a modded one", words.Warning(rng, "Jester").Contains("music") && words.Warning(rng, "Odd Thing").Contains("Odd Thing"));
var way = LoreText.Where(42f, -13f, -11f);
Check("directions", way == "coming in the main entrance, about 40 m ahead, 15 m to the left, 10 m down" && LoreText.Where(1f, -1f, 1f) == "it's right by the main entrance", way);
Console.WriteLine(words.ScrapHint(rng, "Gold bar", way));
Console.WriteLine(failed == 0 ? "ALL PASSED" : $"{failed} FAILED");
return failed;
