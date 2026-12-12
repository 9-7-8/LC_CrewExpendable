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
    /// <summary>The checks are split by subject: SelfTest.Bodies, .Letters, .Raising and .OtherMods.
    /// Only runs when the game is started with --ce-selftest (tools/selftest.sh). It hosts a LAN game on a throwaway
    /// save, lands on Experimentation, checks the bodies and gear, takes a picture of each body, writes
    /// BepInEx/CrewExpendable-selftest.txt and quits. It can't judge how things look or test other players.</summary>
    internal static partial class SelfTest
    {
        const string SaveName = "CESelfTest";
        static readonly List<string> results = new List<string>(), errors = new List<string>();
        static int passed, failed;
        static bool done;

        static string Dir => BepInEx.Paths.BepInExRootPath;
        static string ResultsPath => Path.Combine(Dir, "CrewExpendable-selftest.txt");

        public static void Start(MonoBehaviour runner)
        {
            if (!Environment.GetCommandLineArgs().Contains("--ce-selftest")) return;
            Application.logMessageReceived += (msg, stack, type) =>
            {
                if ((type == LogType.Error || type == LogType.Exception) && errors.Count < 30 && (msg.Contains("Crew Expendable") || msg.Contains("CrewExpendable") || (stack ?? "").Contains("CrewExpendable.")))
                    errors.Add(msg.Split('\n')[0] + " | " + (stack ?? "").Split('\n').FirstOrDefault(l => l.Contains("CrewExpendable."))?.Trim());
            };
            File.WriteAllText(ResultsPath, "RUNNING\n");
            runner.StartCoroutine(Guard(Run()));
            runner.StartCoroutine(Watchdog());
        }

        /// <summary>A whole modpack, which takes much longer to load.</summary>
        static bool Pack => Environment.GetCommandLineArgs().Contains("--ce-pack");

        static IEnumerator Watchdog()
        {
            yield return new WaitForSecondsRealtime(Pack ? 1740f : 840f);
            if (!done) { Check($"finishes within {(Pack ? 29 : 14)} minutes", () => "still running"); Finish(); }
        }

        /// <summary>Runs the steps (and any inside them), so an error ends the test with a result instead of hanging.</summary>
        static IEnumerator Guard(IEnumerator first)
        {
            var stack = new Stack<IEnumerator>(); stack.Push(first);
            while (stack.Count > 0 && !done)
            {
                object cur = null; bool more;
                try { more = stack.Peek().MoveNext(); if (more) cur = stack.Peek().Current; }
                catch (Exception e) { Check("no errors in the test itself", () => e.ToString().Replace("\r", "").Replace("\n", " | ")); break; }
                if (!more) { stack.Pop(); continue; }
                if (cur is IEnumerator inner) { stack.Push(inner); continue; }
                yield return cur;
            }
            if (!done) Finish();
        }

        static void Check(string name, Func<string> test)
        {
            string problem;
            try { problem = test(); } catch (Exception e) { problem = e.GetBaseException().GetType().Name + ": " + e.GetBaseException().Message; }
            if (problem == null) passed++; else failed++;
            results.Add((problem == null ? "PASS  " : "FAIL  ") + name + (problem == null ? "" : "  (" + problem + ")"));
            Plugin.Log.LogInfo("[SELFTEST] " + results[results.Count - 1]);
        }
        static void Note(string s) { results.Add("NOTE  " + s); Plugin.Log.LogInfo("[SELFTEST] NOTE " + s); }

        static IEnumerator Until(Func<bool> ok, float seconds)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end && !ok();) yield return new WaitForSecondsRealtime(0.5f);
        }

        static void DeleteTestSave() { var f = Path.Combine(Application.persistentDataPath, SaveName); if (File.Exists(f)) File.Delete(f); }

        static IEnumerator Run()
        {
            PreInitSceneScript pre = null;
            yield return Until(() => (pre = Object.FindObjectOfType<PreInitSceneScript>()) != null, Pack ? 600f : 60f);
            if (pre == null) { Check("launch screen", () => "never appeared"); yield break; }
            yield return new WaitForSecondsRealtime(2f);
            pre.ChooseLaunchOption(false); // LAN
            MenuManager menu = null;
            yield return Until(() => (menu = Object.FindObjectOfType<MenuManager>()) != null && !menu.isInitScene && GameNetworkManager.Instance != null, Pack ? 240f : 60f);
            yield return new WaitForSecondsRealtime(3f);
            DeleteTestSave();
            GameNetworkManager.Instance.currentSaveFileName = SaveName;
            GameNetworkManager.Instance.lobbyHostSettings = new HostSettings("CE self-test", false);
            GameNetworkManager.Instance.StartHost();
            yield return Until(() => StartOfRound.Instance?.localPlayerController != null && StartOfRound.Instance.inShipPhase && TimeOfDay.Instance != null, Pack ? 300f : 90f);
            var sor = StartOfRound.Instance;
            Check("in the ship as host", () => sor?.localPlayerController != null && Net.IsHost ? null : "not in the ship");
            if (sor?.localPlayerController == null) yield break;
            yield return new WaitForSecondsRealtime(12f);
            sor.allowLocalPlayerDeath = false;
            Note("kinds of body: " + string.Join(", ", sor.playerRagdolls.Select((k, i) => $"{i} {k.name} (parts {k.GetComponentsInChildren<Rigidbody>(true).Length}, wears the suit {k.GetComponent<DeadBodyInfo>()?.setMaterialToPlayerSuit})")));

            // the gear table, from the game's real store
            var table = GearSpawner.Table();
            Note($"gear ({table.Total} tickets): " + string.Join(", ", table.Rows.Select(r => $"{r.Name} ${r.Price:0}={r.Tickets}")));
            Check("gear table: store gear, the extras, nothing else odd", () =>
            {
                var names = table.Rows.Select(r => GearTable.Norm(r.Name)).ToList();
                var missing = new[] { "shovel", "flashlight", "walkietalkie", "jetpack", "zapgun", "shotgun", "kitchenknife" }.Where(n => !names.Contains(n)).ToList();
                return missing.Count > 0 ? "missing " + string.Join(", ", missing) : names.Contains("body") ? "bodies count as gear" : names.Contains("ammo") ? "ammo can be found on its own" : null;
            });
            Check("gear table: every name has one item to place, and it's the store's if the store sells it", () =>
            {
                var sold = Object.FindObjectOfType<Terminal>().buyableItemsList.Where(i => i != null).ToList();
                return table.Rows.Select(r =>
                {
                    if (!GearSpawner.Chosen.TryGetValue(GearTable.Norm(r.Name), out var item) || item == null) return r.Name + " has none";
                    var same = sold.Where(i => i.itemName == r.Name).ToList();
                    return same.Count > 0 && !same.Contains(item) ? r.Name + " isn't the store's" : null;
                }).FirstOrDefault(x => x != null);
            });
            Check("gear table: with the same name, a usable item is chosen over one that isn't", () =>
            {
                // like Lategame Upgrades' Bomb: not usable, and first in the list, but with a price set so it could be chosen
                var all = sor.allItemsList.itemsList;
                var usable = all.First(i => i != null && i.itemName == "Shotgun");
                var fake = Object.Instantiate(usable);
                fake.spawnPrefab = CrewNote.Item.spawnPrefab.transform.Find("Sheet").gameObject; // nothing that can be used
                fake.creditsWorth = 5;
                all.Insert(0, fake);
                try { GearSpawner.Table(); return GearSpawner.Chosen["shotgun"] == usable ? null : "the fake one was chosen"; }
                finally { all.Remove(fake); Object.Destroy(fake); table = GearSpawner.Table(); }
            });
            Check("API: built-in categories", () =>
            {
                var bad = new[] { ("Shovel", "weapon"), ("Shotgun", "weapon"), ("Kitchen knife", "weapon"), ("Zap gun", "weapon"), ("Flashlight", "flashlight"), ("Pro-flashlight", "flashlight"), ("Walkie-talkie", "walkietalkie"), ("Jetpack", "jetpackitem") }
                    .Where(x => !Api.CategoriesOf(x.Item1).Contains(x.Item2)).Select(x => $"{x.Item1} not in {x.Item2} ({string.Join(",", Api.CategoriesOf(x.Item1))})").ToList();
                if (Api.CategoriesOf("Flashlight").Contains("weapon")) bad.Add("Flashlight is a weapon");
                
                return bad.Count == 0 ? null : string.Join("; ", bad);
            });
            Check("API: weapons x5, Jetpack x0, then cleared", () =>
            {
                var before = GearSpawner.Table().Rows.ToDictionary(r => r.Name, r => r.Tickets);
                try
                {
                    Api.SetCategoryWeight("SelfTest", "Weapons", 5f);
                    Api.SetItemWeight("SelfTest", "Jetpack", 0f);
                    Api.SetItemWeight("SelfTest", "Shovel", 2f); // with the category: x10
                    var w = GearSpawner.Table().Rows.ToDictionary(r => r.Name, r => r.Tickets);
                    Note("weighted: " + string.Join(", ", w.Select(kv => $"{kv.Key}={kv.Value}")) + " | chances: " + string.Join(", ", Api.Chances().Select(kv => $"{kv.Key} {kv.Value:P1}")));
                    if (w.ContainsKey("Jetpack")) return "Jetpack still there";
                    if (w["Shotgun"] != Math.Max(1, (int)Math.Round(before["Shotgun"] * 5.0))) return $"Shotgun {before["Shotgun"]} -> {w["Shotgun"]}, not x5";
                    if (w["Shovel"] != Math.Max(1, (int)Math.Round(before["Shovel"] * 10.0))) return $"Shovel {before["Shovel"]} -> {w["Shovel"]}, not x10";
                    if (w["Flashlight"] != before["Flashlight"]) return "Flashlight changed";
                }
                finally { Api.ClearWeights("SelfTest"); }
                var after = GearSpawner.Table().Rows.ToDictionary(r => r.Name, r => r.Tickets);
                return after.Count == before.Count && after.All(kv => before[kv.Key] == kv.Value) ? null : "not back to normal after ClearWeights";
            });
            Check("API: a mod's own category", () =>
            {
                try
                {
                    Api.AddToCategory("SelfTest lights", "Pro-flashlight");
                    Api.SetCategoryWeight("SelfTest", "SelfTest lights", 3f);
                    return Api.WeightOf("Pro-flashlight") == 3f && Api.WeightOf("Flashlight") == 1f ? null : $"Pro-flashlight x{Api.WeightOf("Pro-flashlight")}, Flashlight x{Api.WeightOf("Flashlight")}";
                }
                finally { Api.ClearWeights("SelfTest"); table = GearSpawner.Table(); }
            });
            Check("a shotgun comes with its shells", () =>
            {
                GearSpawner.ShellsPlaced.Clear();
                var at = sor.localPlayerController.transform.position + sor.localPlayerController.transform.forward * 2f;
                if (!GearSpawner.TestGear("Shotgun", at)) return "no shotgun placed";
                var shells = GearSpawner.ShellsPlaced.Where(p => p.shell != null).ToList();
                if (shells.Count != Plugin.C.ShotgunShells.Value) return $"{shells.Count} shells, not {Plugin.C.ShotgunShells.Value}";
                var bad = shells.Where(p => !(p.shell is GunAmmo a) || a.ammoType != p.gun.gunCompatibleAmmoID || Vector3.Distance(p.shell.transform.position, p.gun.transform.position) > 2f).Select(p => p.shell.itemProperties.itemName).ToList();
                foreach (var p in shells) { if (p.shell != null) p.shell.NetworkObject.Despawn(); }
                foreach (var p in shells.Select(x => x.gun).Distinct()) if (p != null) p.NetworkObject.Despawn();
                return bad.Count == 0 ? null : "wrong ammo or too far: " + string.Join(", ", bad);
            });
            Check("bodies are in no moon's scrap list", () =>
            {
                var on = sor.levels.Where(l => l?.spawnableScrap != null && l.spawnableScrap.Any(s => s?.spawnableItem == CrewBody.Item)).Select(l => l.PlanetName).ToList();
                return on.Count == 0 ? null : string.Join(", ", on);
            });

            Note($"MoreCompany: {(Cosmetics.Available ? Cosmetics.Count() + " cosmetics" : "not installed")}; Suit Tailor: {(Tailor.Available ? Tailor.Designs(false).Length + " presets, " + (Tailor.Designs(true).Length - Tailor.Designs(false).Length) + " saved" : "not usable")}");
            bool expectMods = Environment.GetCommandLineArgs().Contains("--ce-withmods");
            if (expectMods)
            {
                Check("MoreCompany is here, with cosmetics", () => Cosmetics.Available && Cosmetics.Count() > 0 ? null : "no");
                Check("Suit Tailor's suits can be used", () => Tailor.Available && Tailor.Designs(false).Length > 100 ? null : $"{Tailor.Designs(false).Length} presets");
            }
            else Check("works without MoreCompany and Suit Tailor", () => !Cosmetics.Available && !Tailor.Available && Cosmetics.Choose(new System.Random(1), 3).Count == 0 ? null : "one of them is installed");

            // land, making sure there are plenty to look at
            int small = Plugin.C.SmallInterior.Value, large = Plugin.C.LargeInterior.Value; float spread = Plugin.C.Spread.Value;
            Plugin.C.SmallInterior.Value = 0; Plugin.C.LargeInterior.Value = 1; Plugin.C.Spread.Value = 0f;
            var moonArg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith("--ce-moon="));
            string scene = moonArg != null ? moonArg.Substring(10) : "Level1Experimentation";
            int moon = Array.FindIndex(sor.levels, l => l.sceneName == scene);
            if (moon < 0) { Check("find the moon", () => "no " + scene + "; there are " + string.Join(", ", sor.levels.Select(l => l.sceneName))); yield break; }
            Note("moons and size multipliers: " + string.Join(", ", sor.levels.Select(l => $"{l.sceneName} {l.factorySizeMultiplier:0.##}")));
            if (sor.currentLevelID != moon)
            {
                sor.ChangeLevelServerRpc(moon, Object.FindObjectOfType<Terminal>().groupCredits);
                yield return new WaitForSecondsRealtime(12f);
            }
            sor.StartGameServerRpc();
            yield return Until(() => sor.shipHasLanded && RoundManager.Instance.dungeonCompletedGenerating, Pack ? 300f : 150f);
            Plugin.C.SmallInterior.Value = small; Plugin.C.LargeInterior.Value = large; Plugin.C.Spread.Value = spread;
            Check("land on " + scene, () => sor.shipHasLanded ? null : "didn't land");
            if (!sor.shipHasLanded) yield break;
            yield return new WaitForSecondsRealtime(18f); // bodies settle, and the game sends its scrap values

            var rm = RoundManager.Instance;
            var bodies = Object.FindObjectsOfType<CrewBody>().OrderBy(b => b.NetworkObjectId).ToList();
            Note($"interior size {rm.insideAINodes.Length}, {bodies.Count} bodies, moon's scrap total {rm.totalScrapValueInLevel}");
            Check("bodies: some, and no more than the maximum", () => bodies.Count >= 1 && bodies.Count <= Plugin.C.MaxBodies.Value ? null : $"{bodies.Count}");
            Check("bodies: every one has settled, with a look and a pose", () => Bad(bodies, b => b.Look?.Pose == null || b.Look.Pose.Any(float.IsNaN) ? "no pose" : null));
            Check("bodies: lying where they were put", () => Bad(bodies, b =>
            {
                var skin = b.GetComponentInChildren<SkinnedMeshRenderer>();
                if (skin == null || !skin.enabled) return "invisible";
                float off = Vector3.Distance(skin.bounds.center, b.transform.position);
                float middle = Vector3.Distance(new Vector3(b.Middle.x, 0f, b.Middle.z), new Vector3(b.transform.position.x, 0f, b.transform.position.z));
                return off > 2.5f ? $"{off:0.0} m from its item" : middle > 0.3f ? $"its middle is {middle:0.00} m from where you pick it up" : null;
            }));
            Check("bodies: frozen, and nothing ties them to a player", () => Bad(bodies, b => b.GetComponentInChildren<DeadBodyInfo>(true) != null ? "has DeadBodyInfo"
                : b.GetComponentsInChildren<Rigidbody>().Any(r => !r.isKinematic) ? "still moving"
                : b.GetComponentsInChildren<Transform>(true).Any(t => t.tag.StartsWith("PlayerRagdoll")) ? "tagged as a player's" : null));
            Check("bodies: the game's searches find them, and they're worth something", () => Bad(bodies, b => b.hideFlags != HideFlags.None || b.gameObject.hideFlags != HideFlags.None ? "hidden" : b.scrapValue <= 0 ? "worth nothing" : null));
            Check("no player counts as dead", () => sor.allPlayerScripts.Any(p => p.isPlayerDead || p.deadBody != null) ? "someone does" : null);
            Check("bodies aren't in the moon's scrap total", () =>
            {
                float scrap = Object.FindObjectsOfType<GrabbableObject>().Where(g => g.itemProperties.isScrap && g.isInFactory && !(g is CrewBody)).Sum(g => g.scrapValue);
                Note($"other scrap inside adds up to {scrap}");
                return rm.totalScrapValueInLevel <= scrap + 1f ? null : $"total {rm.totalScrapValueInLevel}, other scrap {scrap}";
            });
            if (expectMods)
            {
                var dressed = bodies.Where(b => b.Look?.Cosmetics?.Count > 0).ToList();
                Check("cosmetics: none can collide with anything", () => Bad(dressed, b => Cosmetics.Colliders(b.gameObject) == 0 ? null : $"{Cosmetics.Colliders(b.gameObject)} colliders"));
                Check("cosmetics: some bodies wear them, some don't", () => dressed.Count > 0 && dressed.Count < bodies.Count ? null : $"{dressed.Count} of {bodies.Count}");
                Check("cosmetics: every one chosen is on, and showing", () => Bad(dressed, b => { int on = Cosmetics.Worn(b.gameObject, false), shown = Cosmetics.Worn(b.gameObject, true); return on == b.Look.Cosmetics.Count && shown == on ? null : $"{b.Look.Cosmetics.Count} chosen, {on} on, {shown} showing"; }));
                Check("cosmetics: no hats on bodies without a head", () => Bad(bodies.Where(b => Looks.Headless(sor.playerRagdolls[b.Look.Kind])).ToList(), b => Cosmetics.Hats(b.gameObject) == 0 ? null : "has a hat") is string s && s != "no bodies to check" ? s : null);
                var tailored = bodies.Where(b => b.Look?.Tailor != null && Wears(b)).ToList();
                Check("Suit Tailor: some bodies wear a design, some don't", () => tailored.Count > 0 && bodies.Any(b => b.Look?.Tailor == null) ? null : $"{tailored.Count} of {bodies.Count}");
                Check("Suit Tailor: every one is painted, and different designs look different", () => Bad(tailored, b => Skin(b).sharedMaterial?.name?.StartsWith("SuitTailor") == true ? null : $"wears {Skin(b).sharedMaterial?.name}")
                    ?? (tailored.Select(b => b.Look.Tailor).Distinct().Count() > 1 && tailored.Select(b => Skin(b).sharedMaterial).Distinct().Count() == 1 ? "all the same material" : null));
            }
            Check("moons: every one with an interior has its own settings", () =>
            {
                var keys = Plugin.C.Config.Keys.Where(k => k.Section == "Moons").Select(k => k.Key).ToList();
                var without = sor.levels.Where(l => l.spawnEnemiesAndScrap && !(keys.Contains(GearTable.SettingName(l.PlanetName) + " amount") && keys.Contains(GearTable.SettingName(l.PlanetName) + " most"))).Select(l => l.PlanetName).ToList();
                return without.Count > 0 ? string.Join(", ", without) : keys.Any(k => k.Contains("Gordion")) ? "the Company has them" : null;
            });
            Note("risk: " + string.Join(", ", sor.levels.Select(l => $"{l.PlanetName} {l.riskLevel} ({Moons.For(l).amount:0.##}x)")));
            foreach (var l in sor.levels.Where(l => l.spawnEnemiesAndScrap))
                Note($"kinds of body on {l.PlanetName}: " + string.Join(", ", Moons.Deaths(l).OrderByDescending(d => d.weight).Select(d => $"{sor.playerRagdolls[d.kind].name.Replace("PlayerRagdoll", "").Replace(" Variant", "")} {d.weight:0.##}")));
            Check("kinds of body: every one in the settings is a real kind, and every monster is in the game", () =>
            {
                var names = Looks.Unusual().Select(k => GearTable.Norm(sor.playerRagdolls[k].name)).ToList();
                var monsters = new HashSet<string>(Resources.FindObjectsOfTypeAll<EnemyType>().Select(e => GearTable.Norm(e.enemyName)));
                var bad = GearTable.ReadPairs(Plugin.C.DeathsByMonster.Value).Where(x => !names.Any(n => n.Contains(x.value)) || !monsters.Contains(x.key)).ToList();
                return bad.Count == 0 ? null : string.Join(", ", bad);
            });
            Check("kinds of body: the one chosen for the moon is the one it has", () => Bad(bodies, b => b.Look == null || GearTable.KindInSeed(b.Look.Seed) == b.Look.Kind ? null : $"kind {b.Look.Kind}, chosen {GearTable.KindInSeed(b.Look.Seed)}"));
            Check("nobody wears the plain Tailored Suit", () => Bad(bodies, b => b.Look?.Suit == "Tailored Suit" ? "does" : null));
            Note("cosmetics and designs: " + string.Join("; ", bodies.Select((b, i) => $"#{i} {(b.Look?.Tailor != null ? "design" : "suit")}, {b.Look?.Cosmetics?.Count ?? 0} cosmetics")));
            Note("looks: " + string.Join("; ", bodies.Select(b => $"kind {b.Look?.Kind} in {b.Look?.Suit}, flies {b.Look?.Flies}")));
            Check("flies: only on the bodies that should have them", () => Bad(bodies, b => (b.Look.Flies > 0) == b.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Flies") ? null : $"flies {b.Look.Flies}"));

            var tableNames = new HashSet<string>(table.Rows.Select(r => r.Name));
            var gear = Object.FindObjectsOfType<GrabbableObject>().Where(g => !g.isInShipRoom && tableNames.Contains(g.itemProperties.itemName)
                && bodies.Any(b => Vector3.Distance(b.transform.position, g.transform.position) < 4f)).ToList();
            Note("gear by the bodies: " + (gear.Count == 0 ? "none this time" : string.Join(", ", gear.Select(g => g.itemProperties.itemName + (g.itemProperties.requiresBattery ? $" ({g.insertedBattery?.charge:P0})" : "")))));
            var put = GearSpawner.PlacedBy.Where(x => x.body != null && x.item != null && !x.item.isHeld && !x.body.isHeld).Select(x =>
            {
                var parts = x.body.PartPositions;
                return (name: x.item.itemProperties.itemName, away: Spots.Flat(x.item.transform.position - x.body.transform.position),
                    clear: parts.Count == 0 ? -1f : parts.Min(p => Spots.Flat(p - x.item.transform.position)), up: x.item.transform.position.y - x.body.transform.position.y);
            }).ToList();
            Note("letters and gear by bodies (away from the middle / clear of its parts / height, m): " + string.Join(", ", put.Select(p => $"{p.name} {p.away:0.00}/{p.clear:0.00}/{p.up:+0.00;-0.00}")));
            Check("letters and gear: put down by their bodies once they've come to rest", () => put.Count > 0 && GearSpawner.Busy == 0 ? null : $"{put.Count} put down, {GearSpawner.Busy} still waiting");
            Check("letters and gear: beside their body on its floor, not under it", () =>
            {
                var bad = put.Where(p => p.away < 0.5f || p.away > 2.1f || p.clear < 0.3f || Mathf.Abs(p.up) > 1f).Select(p => $"{p.name} {p.away:0.00}/{p.clear:0.00}/{p.up:+0.00}").ToList();
                return bad.Count == 0 ? null : string.Join(", ", bad);
            });
            Check("gear: battery never above the maximum", () =>
            {
                var bad = gear.Where(g => g.itemProperties.requiresBattery && CompanyRnDMod.HasCharge(g.itemProperties.itemName) && (g.insertedBattery == null || g.insertedBattery.charge > Plugin.C.MaxCharge.Value + 0.011f)).Select(g => g.itemProperties.itemName).ToList();
                return bad.Count == 0 ? null : string.Join(", ", bad);
            });

            Note("charges given: " + string.Join(", ", GearSpawner.Charges.Where(c => c.Key != null).Select(c => $"{c.Key.itemProperties.itemName} {c.Value:P1}, has {c.Key.insertedBattery?.charge:P1}")));
            Check("gear: has the charge it was given", () =>
            {
                var bad = GearSpawner.Charges.Where(c => c.Key != null && !c.Key.isBeingUsed && Mathf.Abs((c.Key.insertedBattery?.charge ?? -1f) - c.Value) > 0.011f).Select(c => $"{c.Key.itemProperties.itemName} {c.Value:P1} -> {c.Key.insertedBattery?.charge:P1}").ToList();
                return bad.Count == 0 ? null : string.Join(", ", bad);
            });
            Check("flies: really flying", () => Bad(bodies.Where(b => b.Look.Flies > 0).ToList(), b => b.GetComponentsInChildren<ParticleSystem>().Any(p => p.isPlaying) ? null : "not playing"));

            yield return Pictures(bodies.Take(12).ToList());
            yield return Carry(bodies.FirstOrDefault(b => b.Look.Kind == 0) ?? bodies[0]);

            yield return Notes();
            yield return Letters(bodies[0]);
            // the same body, after being saved and loaded
            var first = bodies.FirstOrDefault();
            Check("a saved body keeps its look", () =>
            {
                if (first == null) return "no body";
                var again = Looks.Choose(first.GetItemDataToSave());
                return again.Suit == first.Look.Suit && again.Kind == first.Look.Kind && again.Flies == first.Look.Flies && again.Tailor == first.Look.Tailor && (again.Cosmetics ?? new List<string>()).SequenceEqual(first.Look.Cosmetics ?? new List<string>()) ? null : "it changed";
            });
            if (Environment.GetCommandLineArgs().Contains("--ce-mrapi")) RealModelReplacers();
            if (Environment.GetCommandLineArgs().Contains("--ce-rnd")) yield return RealRnD();
            if (Pack) yield return RealPack();
            else if (Environment.GetCommandLineArgs().Contains("--ce-mirage")) yield return RealMirage();
            else if (Environment.GetCommandLineArgs().Contains("--ce-remnants")) yield return RealRemnants();
            else yield return Raising();
            Note("size: " + Size());
            if (Environment.GetCommandLineArgs().Contains("--ce-measure"))
                foreach (var m in new[] { "Level1Experimentation", "Level3Vow", "Level4March", "Level5Rend", "Level8Titan" })
                {
                    sor.EndGameServerRpc((int)sor.localPlayerController.playerClientId);
                    yield return Until(() => sor.inShipPhase, 90f);
                    if (!sor.inShipPhase) { Note("measuring stopped: couldn't take off"); break; }
                    yield return new WaitForSecondsRealtime(8f);
                    int id = Array.FindIndex(sor.levels, l => l.sceneName == m);
                    if (sor.currentLevelID != id)
                    {
                        sor.ChangeLevelServerRpc(id, Object.FindObjectOfType<Terminal>().groupCredits);
                        yield return new WaitForSecondsRealtime(12f);
                    }
                    sor.StartGameServerRpc();
                    yield return Until(() => sor.shipHasLanded && RoundManager.Instance.dungeonCompletedGenerating, 120f);
                    if (!sor.shipHasLanded) { Note("measuring stopped: couldn't land on " + m); break; }
                    yield return new WaitForSecondsRealtime(8f);
                    Note($"size: {Size()}; {Object.FindObjectsOfType<CrewBody>().Count(b => !b.isInShipRoom)} bodies placed");
                }
            Check("no Crew Expendable errors in the log", () => errors.Count == 0 ? null : $"{errors.Count}; first: {errors[0]}");
        }

        static void Finish()
        {
            if (done) return;
            done = true;
            try { DeleteTestSave(); } catch (Exception e) { results.Add("NOTE  couldn't delete the test save: " + e.Message); }
            results.Insert(0, (failed == 0 && passed > 0 ? "ALL PASSED" : $"{failed} FAILED") + $": {passed} passed, {failed} failed  ({DateTime.Now:yyyy-MM-dd HH:mm:ss}, {Plugin.Name} {Plugin.Version})");
            File.WriteAllLines(ResultsPath, results);
            Application.Quit();
        }
    }
}
