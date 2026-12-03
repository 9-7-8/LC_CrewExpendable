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
    /// <summary>Only runs when the game is started with --ce-selftest (tools/selftest.sh). It hosts a LAN game on a throwaway
    /// save, lands on Experimentation, checks the bodies and gear, takes a picture of each body, writes
    /// BepInEx/CrewExpendable-selftest.txt and quits. It can't judge how things look or test other players.</summary>
    internal static class SelfTest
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
                var missing = new[] { "shovel", "flashlight", "walkietalkie", "jetpack", "zapgun", "shotgun", "ammo", "kitchenknife" }.Where(n => !names.Contains(n)).ToList();
                return missing.Count > 0 ? "missing " + string.Join(", ", missing) : names.Contains("body") ? "bodies count as gear" : null;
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
            yield return new WaitForSecondsRealtime(2f);
            Note($"held: its middle is {Vector3.Distance(b.Middle, cam.position):0.00} m from your eyes, {cam.InverseTransformPoint(b.Middle):F2} in view (right, up, ahead)");
            Check("a carried body hangs limp", () => b.HangingLimp ? null : "it's stiff");
            Check("a carried body stays in your hands", () => Vector3.Distance(b.Middle, b.transform.position) < 1f ? null : $"{Vector3.Distance(b.Middle, b.transform.position):0.0} m away");
            p.allHelmetLights[0].enabled = true; // to see by
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "held-first-person.png"));
            yield return new WaitForSecondsRealtime(1f);
            Check("totals: picking a body up doesn't count as finding scrap", () => b.scrapValue > 0 && RoundManager.Instance.valueOfFoundScrapItems == found ? null : $"{found} -> {RoundManager.Instance.valueOfFoundScrapItems}, body worth {b.scrapValue}");
            p.SetItemInElevator(true, true, b); // what the game does when it's carried aboard
            int aboard = RoundManager.Instance.scrapCollectedInLevel;
            p.SetItemInElevator(false, false, b);
            Check("totals: bringing a body aboard doesn't count as collecting scrap", () => aboard == collected && RoundManager.Instance.scrapCollectedInLevel == collected ? null : $"{collected} -> {aboard} -> {RoundManager.Instance.scrapCollectedInLevel}");
            p.DiscardHeldObject();
            yield return new WaitForSecondsRealtime(6f);
            cam.rotation = Quaternion.LookRotation(b.Middle - cam.position);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "put-down.png"));
            yield return new WaitForSecondsRealtime(1f);
            p.allHelmetLights[0].enabled = false;
            Check("a body that's been put down settles and freezes", () => b.HangingLimp || b.GetComponentsInChildren<Rigidbody>().Length == 0 || b.GetComponentsInChildren<Rigidbody>().Any(r => !r.isKinematic) ? "still moving, or not with its item" : null);
            Check("a body can be put down, and stays with what you pick up", () =>
            {
                if (b.isHeld) return "still held";
                float off = Vector3.Distance(b.Middle, b.transform.position);
                return off > 1f ? $"it's {off:0.0} m away" : b.Look.Pose == null ? "lost its pose" : null;
            });
        }

        /// <summary>A picture of a letter on the floor, from its own camera. The lamp is dimmed because it's so close.</summary>
        static IEnumerator LetterPicture(CrewNote note, string path)
        {
            var p = StartOfRound.Instance.localPlayerController;
            var rt = new RenderTexture(1200, 900, 24);
            var go = new GameObject("CE.LetterCamera");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(p.gameplayCamera); cam.targetTexture = rt; cam.fieldOfView = 45f; cam.nearClipPlane = 0.02f;
            var lamp = Object.Instantiate(p.allHelmetLights[0].gameObject, go.transform, false);
            lamp.transform.localPosition = new Vector3(0.1f, 0.15f, 0f); lamp.transform.localRotation = Quaternion.identity; lamp.SetActive(true);
            var l = lamp.GetComponent<Light>(); l.enabled = true; l.range = 20f; l.spotAngle = 110f;
            foreach (var part in lamp.GetComponents<Component>()) part?.GetType().GetProperty("affectsVolumetric")?.SetValue(part, false);
            var target = note.mainObjectRenderer != null ? note.mainObjectRenderer.bounds.center : note.transform.position;
            // the first side with nothing in the way
            var offset = Vector3.up * 0.9f;
            for (int a = 0; a < 360; a += 30)
            {
                var o = Quaternion.Euler(0f, a, 0f) * Vector3.forward * 0.75f + Vector3.up * 0.75f;
                if (Physics.Linecast(target + Vector3.up * 0.08f, target + o, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                offset = o; break;
            }
            l.intensity *= Mathf.Min(1f, offset.sqrMagnitude / (2.2f * 2.2f));
            go.transform.position = target + offset;
            go.transform.rotation = Quaternion.LookRotation(-offset);
            p.isInsideFactory = true; p.isInElevator = false; p.isInHangarShipRoom = false;
            p.TeleportPlayer(target + new Vector3(offset.x, 0f, offset.z).normalized * 1.8f);
            Note($"letter picture: the letter is at {target:F2}, its size is {note.mainObjectRenderer?.bounds.size.ToString("F2")}, and the camera is {offset:F2} away");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return new WaitForEndOfFrame();
            var was = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = was;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex); cam.targetTexture = null; Object.Destroy(go); Object.Destroy(rt);
        }

        /// <summary>Reads a note as a player does, and checks that what notes say is true.</summary>
        static IEnumerator Notes()
        {
            var dir = Path.Combine(Dir, "CrewExpendable-looks");
            var rm = RoundManager.Instance; var c = Plugin.C;
            var notes = Object.FindObjectsOfType<CrewNote>().ToList();
            Note($"{notes.Count} notes");
            Check("notes: some bodies left one", () => notes.Count > 0 ? null : "none");
            if (notes.Count == 0) yield break;
            Check("notes: not scrap, and can be seen", () => notes.Any(n => n.itemProperties.isScrap || n.mainObjectRenderer.sharedMaterial == null) ? "one is scrap or has no material" : null);

            // they should lie flat on the floor, not stand on their edge or sink into it
            string Lying(CrewNote n)
            {
                var b = n.mainObjectRenderer.bounds;
                float? up = Physics.Raycast(b.center + Vector3.up * 0.3f, Vector3.down, out var floor, 3f, 268437760) ? b.min.y - floor.point.y : (float?)null;
                return $"tilt {Vector3.Angle(n.mainObjectRenderer.transform.up, Vector3.up):0}, {b.size.y * 100f:0.0} cm tall, {(up == null ? "no floor found" : $"{up.Value * 100f:0.0} cm up")}|{(Vector3.Angle(n.mainObjectRenderer.transform.up, Vector3.up) < 5f && b.size.y < 0.03f && up != null && up > -0.005f && up < 0.03f ? "ok" : "bad")}";
            }
            foreach (var n in notes.Take(6)) Note("letter: " + Lying(n));
            Check("letters lie flat on the floor", () => { var bad = notes.Select(Lying).Where(x => x.EndsWith("bad")).ToList(); return bad.Count == 0 ? null : $"{bad.Count} of {notes.Count} don't, such as: {bad[0]}"; });
            for (int n = 0; n < Mathf.Min(4, notes.Count); n++) yield return LetterPicture(notes[n], Path.Combine(dir, $"letter-on-floor-{n}.png"));

            var p = StartOfRound.Instance.localPlayerController;
            var note = notes[0];
            p.TeleportPlayer(note.transform.position + new Vector3(0.6f, 0f, 0f));
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Grab(note);
            Check("a note can be picked up", () => p.currentlyHeldObjectServer == note ? null : "it wasn't");
            if (p.currentlyHeldObjectServer == note)
            {
                yield return new WaitForSecondsRealtime(1.5f);
                Check("terminal: empty until a letter is read", () => LetterLog.All.Count == 0 && Typed("letters").Contains("None yet") ? null : $"{LetterLog.All.Count} letters");
                note.UseItemOnClient(true);
                yield return new WaitForSecondsRealtime(0.5f);
                var first = Paper.Note.Words;
                Check("using a note shows it", () => Paper.Note.Showing && first.Length > 10 ? null : "nothing on the screen");
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "note.png"));
                yield return new WaitForSecondsRealtime(1f);
                note.UseItemOnClient(true);
                yield return new WaitForSecondsRealtime(1f);
                Check("terminal: reading a letter saves it", () => LetterLog.All.Count == 1 && LetterLog.All[0].Text == first ? null : $"{LetterLog.All.Count} letters");
                Check("terminal: LETTERS lists it, and LETTERS 1 shows it", () => !Typed("letters").Contains("1. ") ? "not listed" : !Typed("letters 1").Contains(first) ? "not shown" : !Typed("letters 9").Contains("no letter 9") ? "a number that isn't there" : null);
                Note("terminal: " + Typed("letters").Replace("\n", " / "));
                note.UseItemOnClient(true); // read it a second time
                yield return new WaitForSecondsRealtime(0.5f);
                Check("terminal: reading it again doesn't save it twice", () => LetterLog.All.Count == 1 ? null : $"{LetterLog.All.Count} letters");
                note.UseItemOnClient(true);
                yield return new WaitForSecondsRealtime(0.5f);
                LetterLog.Load();
                Check("terminal: it's still there after loading the save", () => LetterLog.All.Count == 1 && LetterLog.All[0].Text == first ? null : $"{LetterLog.All.Count} letters");
                Check("using it again puts it away", () => Paper.Note.Showing ? "still showing" : null);
                Check("a note always says the same thing", () => note.Read() == first ? null : "it changed");
                p.DiscardHeldObject();
                yield return new WaitForSecondsRealtime(1f);
            }
            Check("notes and bodies have no battery", () => CrewNote.Item.requiresBattery || CrewBody.Item.requiresBattery ? "one does" : null);
            foreach (var n in notes) Note("note says: " + n.Read().Replace("\n", " / "));

            // with lore off, a note has only its hint
            float warn = c.WarningChance.Value; bool lore = c.Lore.Value;
            c.Config.SaveOnConfigSet = false;
            c.Lore.Value = false; c.WarningChance.Value = 0f;
            int key = 0; var hint = Words.WriteNote(true, true, false, ref key);
            Note("a scrap hint: " + hint);
            Check("a scrap hint, and no story when lore is off", () => key == 0 && !hint.Contains("\n\n") && hint.Contains("main entrance") ? null : hint);

            // a warning, then the game's own pick for a vent
            // (leaving out monsters already waiting in vents, so it has to make a promise)
            var full = rm.allEnemyVents.Where(v => v.occupied).ToList();
            foreach (var v in full) v.occupied = false;
            Warnings.Promised = null;
            c.WarningChance.Value = 1f;
            key = 0; var warning = Words.WriteNote(true, true, false, ref key);
            var promised = Warnings.Promised;
            Note($"a warning: {warning.Replace("\n", " / ")} (promised: {(promised == null ? "nothing, or already in a vent" : promised.enemyName)})");
            foreach (var v in full) v.occupied = true;
            c.Lore.Value = lore; c.WarningChance.Value = warn;
            Check("a warning made a promise", () => promised != null ? null : "no (nothing more can come in?)");
            var vent = rm.allEnemyVents.FirstOrDefault(v => !v.occupied);
            if (promised != null && vent != null)
            {
                bool ok = rm.AssignRandomEnemyToVent(vent, rm.timeScript.currentDayTime + 5000f);
                Check("the next monster picked is the one the note warned about", () => ok && vent.enemyType == promised && Warnings.Promised == null ? null : $"picked {(ok ? vent.enemyType?.enemyName : "nothing")}");
            }
        }

        /// <summary>Looks at an item and picks it up with the game's own grab. Other items are moved out of the way of the
        /// game's check for a moment, so one lying in front isn't picked up instead.</summary>
        static IEnumerator Grab(GrabbableObject g)
        {
            var p = StartOfRound.Instance.localPlayerController;
            if (p.currentlyHeldObjectServer != null && p.currentlyHeldObjectServer != g)
            {
                p.DiscardHeldObject();
                yield return new WaitForSecondsRealtime(1.5f);
            }
            var off = Object.FindObjectsOfType<GrabbableObject>().Where(o => o != g)
                .SelectMany(o => o.GetComponentsInChildren<Collider>()).Where(c => c.enabled).ToList();
            foreach (var c in off) c.enabled = false;
            var cam = p.gameplayCamera.transform;
            var was = cam.rotation;
            cam.rotation = Quaternion.LookRotation(g.transform.TransformPoint(g.GetComponent<BoxCollider>().center) - cam.position);
            p.BeginGrabObject();
            cam.rotation = was;
            foreach (var c in off) if (c != null) c.enabled = true;
            yield return Until(() => p.currentlyHeldObjectServer == g, 5f);
        }

        /// <summary>What the terminal answers when this is typed.</summary>
        static string Typed(string what)
        {
            var t = Object.FindObjectOfType<Terminal>();
            var was = (t.screenText.text, t.textAdded, t.currentNode, t.modifyingText);
            try
            {
                t.modifyingText = true; // so the game doesn't react to the text changing
                t.currentNode = null;
                t.screenText.text = "\n" + what;
                t.textAdded = what.Length;
                return t.ParsePlayerSentence()?.displayText ?? "";
            }
            finally { t.modifyingText = true; t.screenText.text = was.Item1; (_, t.textAdded, t.currentNode, t.modifyingText) = was; }
        }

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

        /// <summary>With the real Mirage: its limit counts, it decides how a raised body looks, and letters never pick a
        /// mimic. It can't check voices, which need recordings of a person talking.</summary>
        static IEnumerator RealMirage()
        {
            var c = Plugin.C; var rm = RoundManager.Instance; var sor = StartOfRound.Instance; var player = sor.localPlayerController;
            c.Config.SaveOnConfigSet = false;
            c.RaiseChance.Value = 0f;
            sor.allowLocalPlayerDeath = false;
            Check("Mirage is really here", () => !Mirage.Pretend && Mirage.Installed ? null : "no");
            if (!Mirage.Installed) yield break;

            // ---- letters
            var enemies = rm.currentLevel.Enemies;
            int at = enemies.FindIndex(e => e?.enemyType?.enemyPrefab != null && e.enemyType.enemyPrefab.GetComponent<MaskedPlayerEnemy>() != null);
            Check("Mirage: mimics can spawn on this moon", () => at >= 0 && enemies[at].rarity > 0 ? null : at < 0 ? "not in its list" : "rarity 0");
            if (at < 0) yield break;
            var type = enemies[at].enemyType;
            Note($"Mirage: at most {type.MaxCount} mimics, rarity {enemies[at].rarity}; {rm.SpawnedEnemies.OfType<MaskedPlayerEnemy>().Count()} here now");
            string banned = c.NotDangerous.Value; float warn = c.WarningChance.Value; bool lore = c.Lore.Value;
            var vents = rm.allEnemyVents.Select(v => (v, v.occupied, v.enemyType)).ToList();
            foreach (var v in rm.allEnemyVents) v.occupied = false;
            int spawned = type.numberSpawned; float power = rm.currentEnemyPower; bool full = rm.cannotSpawnMoreInsideEnemies;
            type.numberSpawned = 0; rm.currentEnemyPower = 0f; rm.cannotSpawnMoreInsideEnemies = false;
            // a mimic is the only monster a letter is allowed to warn about, and the game could spawn one
            c.NotDangerous.Value = string.Join("; ", enemies.Where(e => e?.enemyType != null && e.enemyType != type).Select(e => e.enemyType.enemyName));
            c.Lore.Value = false; c.WarningChance.Value = 1f;
            Warnings.Promised = null;
            bool could = !rm.InsideEnemyCannotBeSpawned(at, rm.currentEnemyPower) && rm.enemyRushIndex == -1 && !rm.SpawnedEnemies.Any(e => e != null && e.enemyType == type);
            int key = 0; var said = Words.WriteNote(true, true, false, ref key);
            Check("Mirage: (the game could have spawned a mimic, so the next check means something)", () => could ? null : "it couldn't");
            Check("Mirage: a letter never makes the next monster a mimic", () => Warnings.Promised == null && said.Contains("main entrance") ? null : $"promised {Warnings.Promised?.enemyName}: {said}");
            c.MirageLetters.Value = true;
            key = 0; said = Words.WriteNote(true, true, false, ref key);
            Check("Mirage settings: LettersCanPickMimics lets a letter pick one", () => Mirage.SameKind(Warnings.Promised, type) && said.Contains("mask") ? null : $"promised {Warnings.Promised?.enemyName ?? "nothing"}: {said}");
            c.MirageLetters.Value = false; Warnings.Promised = null;
            rm.allEnemyVents[0].occupied = true; rm.allEnemyVents[0].enemyType = type; type.numberSpawned = 1;
            key = 0; said = Words.WriteNote(true, true, false, ref key);
            Check("Mirage: a letter can warn about a mimic already in a vent", () => Warnings.Promised == null && said.Contains("mask") ? null : said);
            foreach (var (v, occupied, enemy) in vents) { v.occupied = occupied; v.enemyType = enemy; }
            type.numberSpawned = spawned; rm.currentEnemyPower = power; rm.cannotSpawnMoreInsideEnemies = full;
            c.NotDangerous.Value = banned; c.Lore.Value = lore; c.WarningChance.Value = warn;

            // ---- raising
            var bodies = Object.FindObjectsOfType<CrewBody>().Where(Raise.CanRise).OrderByDescending(b => b.Look.Tailor != null).ToList();
            Check("Mirage: three bodies that can be raised", () => bodies.Count >= 3 ? null : $"{bodies.Count}");
            if (bodies.Count < 3) yield break;
            CrewBody one = bodies[0], two = bodies.Skip(1).OrderByDescending(b => Vector3.Distance(b.Middle, one.Middle)).First();
            var three = bodies.Where(b => b != one && b != two).OrderByDescending(b => Mathf.Min(Vector3.Distance(b.Middle, one.Middle), Vector3.Distance(b.Middle, two.Middle))).First();
            c.RaisedCanRaise.Value = false; // only the test's own mimic
            var look = one.Look;
            player.isInsideFactory = true;
            player.TeleportPlayer(one.Middle + new Vector3(1.5f, 0f, 1.5f));
            yield return new WaitForSecondsRealtime(1f);
            var spot = rm.GetNavMeshPosition(one.Middle, default, 5f);
            NetworkObjectReference made = rm.SpawnEnemyGameObject(spot, 0f, -1, type);
            made.TryGet(out var no);
            var by = no.GetComponent<MaskedPlayerEnemy>();
            yield return new WaitForSecondsRealtime(2.5f);
            Hold(by, spot);
            foreach (var v in rm.allEnemyVents) if (Mirage.SameKind(v.enemyType, type)) v.occupied = false;
            Note($"Mirage: the mimic's own type is {(by.enemyType == type ? "the same as" : "not")} the moon's; its own limit is {by.enemyType.MaxCount}");
            int living = rm.SpawnedEnemies.OfType<MaskedPlayerEnemy>().Count(x => x != null && !x.isEnemyDead);
            Note($"Mirage: {living} living before raising, limit {type.MaxCount}");
            Check("Mirage: its limit leaves room for exactly one more", () => living + 1 == type.MaxCount ? null : $"{living} living, limit {type.MaxCount}");
            float before = rm.currentEnemyPower;
            Raise.NewLanding();
            c.RaiseMax.Value = 10; c.RaiseDelay.Value = 1f; c.RaiseChance.Value = 1f;
            yield return Until(() => Raise.Count > 0, 15f);
            yield return new WaitForSecondsRealtime(3f);
            var m = Object.FindObjectsOfType<RaisedLook>().Select(r => r.GetComponent<MaskedPlayerEnemy>()).FirstOrDefault(x => x != null && !x.isEnemyDead);
            Check("Mirage: a mimic raises a body", () => Raise.Count == 1 && m != null && one == null ? null : $"{Raise.Count} raised, body {(one == null ? "gone" : "still there")}");
            if (m == null) yield break;
            Hold(m, m.transform.position);

            var parts = m.GetComponents<Component>().Where(x => x != null && (x.GetType().FullName ?? "").StartsWith("Mirage")).ToList();
            Note("Mirage on the raised body: " + string.Join(", ", parts.Select(x => x.GetType().Name)));
            var mimicPlayer = parts.FirstOrDefault(x => x.GetType().Name == "MimicPlayer");
            var chosen = mimicPlayer == null ? null : HarmonyLib.AccessTools.Field(mimicPlayer.GetType(), "mimickingPlayer")?.GetValue(mimicPlayer);
            Check("Mirage: it chose who the raised body copies, and that's still set", () => chosen as Object == player && m.mimickingPlayer == player ? null : $"Mirage has {chosen ?? "nobody"}, the game has {(m.mimickingPlayer == null ? "nobody" : m.mimickingPlayer.playerUsername)}");
            var want = sor.unlockablesList.unlockables[player.currentSuitID].suitMaterial;
            Note($"the body wore {look.Suit}{(look.Tailor != null ? " with a design" : "")}; the raised body wears {m.rendererLOD0.sharedMaterial?.name}");
            Check("Mirage: it wears the suit Mirage gave it, not the body's", () => new Renderer[] { m.rendererLOD0, m.rendererLOD1, m.rendererLOD2 }.All(r => r.sharedMaterial != null && r.sharedMaterial.mainTexture == want.mainTexture && r.sharedMaterial.name.StartsWith(want.name)) ? null : m.rendererLOD0.sharedMaterial?.name ?? "none");
            Check("Mirage: the same cosmetics as any other mimic", () => Cosmetics.Worn(m.gameObject, false) == Cosmetics.Worn(by.gameObject, false) && m.GetComponent<RaisedLook>().Look == null ? null : $"{Cosmetics.Worn(m.gameObject, false)}, others have {Cosmetics.Worn(by.gameObject, false)}");
            Check("Mirage: it can be seen, and knows it's inside", () => !m.enemyEnabled || !m.rendererLOD0.enabled ? "invisible" : m.isOutside ? "thinks it's outside" : null);
            Check("Mirage: doesn't use up the moon's monster limit", () => Mathf.Approximately(rm.currentEnemyPower, before) && m.removedPowerLevel ? null : $"{before} -> {rm.currentEnemyPower}");
            yield return Picture(m, "raised-mirage.png");

            var vent = rm.allEnemyVents[0];
            var had = (vent.occupied, vent.enemyType, type.numberSpawned);
            c.WarningChance.Value = 1f; c.Lore.Value = false; Warnings.Promised = null;
            c.NotDangerous.Value = string.Join("; ", enemies.Where(e => e?.enemyType != null && e.enemyType != type).Select(e => e.enemyType.enemyName));
            vent.occupied = true; vent.enemyType = type; type.numberSpawned = 1;
            key = 0; said = Words.WriteNote(true, true, false, ref key);
            (vent.occupied, vent.enemyType, type.numberSpawned) = had;
            c.NotDangerous.Value = banned; c.Lore.Value = lore; c.WarningChance.Value = warn;
            Check("Mirage: a letter never says a mimic isn't out yet when one is", () => said.Contains("mask") ? said : null);

            // at the limit, then one dies
            spot = rm.GetNavMeshPosition(two.Middle, default, 5f);
            player.TeleportPlayer(two.Middle + new Vector3(1.5f, 0f, 1.5f));
            Hold(by, spot);
            yield return new WaitForSecondsRealtime(6f);
            Check("Mirage: no more are raised at its limit", () => Raise.Count == 1 && two != null ? null : $"{Raise.Count} raised, limit {Mirage.Limit(by.enemyType)}");
            int until = Raise.Count;
            var twoLook = two != null ? two.Look : null;
            c.MirageLook.Value = LookFrom.CrewExpendable; c.MirageVoices.Value = false;
            m.KillEnemyOnOwnerClient();
            yield return Until(() => Raise.Count > until, 10f);
            Check("Mirage: once one dies, another can be raised", () => m.isEnemyDead && until == 1 && Raise.Count == 2 ? null : $"dead {m.isEnemyDead}, {Raise.Count} raised");
            yield return new WaitForSecondsRealtime(3f);
            var own = Object.FindObjectsOfType<RaisedLook>().FirstOrDefault(r => r.Look != null);
            var second = own != null ? own.GetComponent<MaskedPlayerEnemy>() : null;
            Check("Mirage settings: LooksFrom CrewExpendable keeps the body's own look", () => second != null && twoLook != null && own.Right && own.Look.Suit == twoLook.Suit && own.Look.Tailor == twoLook.Tailor && second.mimickingPlayer == null
                && Cosmetics.Worn(second.gameObject, false) == (twoLook.Cosmetics?.Count ?? 0) ? null : second == null ? "none has its own look" : $"right {own.Right}, copying {(second.mimickingPlayer == null ? "nobody" : "a player")}, {Cosmetics.Worn(second.gameObject, false)} cosmetics");
            Object Copied(MaskedPlayerEnemy x) { var part = x == null ? null : Mirage.Copier(x); return part == null ? null : HarmonyLib.AccessTools.Field(part.GetType(), "mimickingPlayer")?.GetValue(part) as Object; }
            Check("Mirage settings: Voices off stops only raised bodies' voices", () => second != null && Mirage.Copier(second) != null && Copied(second) == null && Copied(by) != null ? null : $"raised: {(Copied(second) == null ? "silent" : "can talk")}, the other mimic: {(Copied(by) == null ? "silent" : "can talk")}");
            if (second != null) { Hold(second, second.transform.position); yield return Picture(second, "raised-mirage-own-look.png"); }
            c.MirageLook.Value = LookFrom.Mirage; c.MirageVoices.Value = true;

            // at the limit again
            int so = Raise.Count;
            player.TeleportPlayer(three.Middle + new Vector3(1.5f, 0f, 1.5f));
            Hold(by, rm.GetNavMeshPosition(three.Middle, default, 5f));
            c.MirageLimit.Value = false; c.MirageRaise.Value = false;
            yield return new WaitForSecondsRealtime(5f);
            Check("Mirage settings: RaiseBodies off raises none", () => Raise.Count == so ? null : $"{Raise.Count - so} raised");
            c.MirageRaise.Value = true;
            yield return Until(() => Raise.Count > so, 10f);
            Check("Mirage settings: UseMiragesLimit off can go past its limit", () => Raise.Count == so + 1 ? null : $"{Raise.Count - so} raised");
            c.MirageLimit.Value = true;
            c.RaiseChance.Value = 0f;
        }

        /// <summary>With a whole modpack: every item in ExtraItems is there and can be placed, the heavy guns can be held
        /// and used without errors, and a mimic can still raise a body. It can't judge how the guns look or feel.</summary>
        static IEnumerator RealPack()
        {
            var c = Plugin.C; var rm = RoundManager.Instance; var sor = StartOfRound.Instance; var p = sor.localPlayerController;
            c.Config.SaveOnConfigSet = false;
            c.RaiseChance.Value = 0f;
            sor.allowLocalPlayerDeath = false;
            Note($"{BepInEx.Bootstrap.Chainloader.PluginInfos.Count} plugins, {sor.allItemsList.itemsList.Count} items, {sor.levels.Length} moons");
            var rows = GearSpawner.Table().Rows;
            var wanted = c.Extra.Value.Split(';').Select(n => n.Trim()).Where(n => n != "").ToList();
            var there = new List<string>(); var missing = new List<string>();
            foreach (var n in wanted)
            {
                var row = rows.FirstOrDefault(r => GearTable.Norm(r.Name) == GearTable.Norm(n));
                if (row == null) { missing.Add(n); continue; }
                there.Add(row.Name);
                var item = GearSpawner.Chosen[GearTable.Norm(n)];
                Note($"extra item: {row.Name} ${row.Price:0} = {row.Tickets}, {item.spawnPrefab.GetComponent<GrabbableObject>()?.GetType().FullName}");
            }
            foreach (var n in missing) // where is it, if it's anywhere?
            {
                var loaded = Resources.FindObjectsOfTypeAll<Item>().Where(i => i != null && GearTable.Norm(i.itemName) == GearTable.Norm(n)).ToList();
                Note($"missing {n}: {loaded.Count} loaded ({string.Join("; ", loaded.Select(i => $"{i.name}, prefab {(i.spawnPrefab != null ? i.spawnPrefab.name : "none")}, value {i.minValue}-{i.maxValue}, in the game's list {sor.allItemsList.itemsList.Contains(i)}"))})");
            }
            Check("pack: every extra item is there", () => missing.Count == 0 ? null : "missing: " + string.Join(", ", missing));
            Check("pack: the Bomb is the one that can be used", () => GearSpawner.Chosen.TryGetValue("bomb", out var bomb) && bomb.spawnPrefab.GetComponent<GrabbableObject>().GetType() != typeof(PhysicsProp) ? null : "it isn't");

            var problems = new List<string>();
            Application.LogCallback listen = (msg, stack, type) => { if (type == LogType.Exception) problems.Add(msg.Split('\n')[0] + " | " + (stack ?? "").Split('\n').FirstOrDefault()?.Trim()); };
            var at = rm.insideAINodes.Select(n => n.transform.position).OrderBy(n => Vector3.Distance(n, p.transform.position)).First();
            p.isInsideFactory = true;
            p.TeleportPlayer(at + new Vector3(0.6f, 0f, 0f));
            yield return new WaitForSecondsRealtime(1.5f);
            var guns = new[] { "chaingun", "flamethrower", "grenadelauncher", "nailgun", "rocketlauncher" };
            var bad = new List<string>();
            foreach (var name in there)
            {
                var had = new HashSet<GrabbableObject>(Object.FindObjectsOfType<GrabbableObject>());
                problems.Clear();
                Application.logMessageReceived += listen;
                bool ok = GearSpawner.TestGear(name, at);
                yield return new WaitForSecondsRealtime(1.5f);
                var made = Object.FindObjectsOfType<GrabbableObject>().FirstOrDefault(g => !had.Contains(g) && g.itemProperties == GearSpawner.Chosen[GearTable.Norm(name)]);
                if (!ok || made == null || !made.IsSpawned) bad.Add(name + " wasn't placed");
                else if (problems.Count > 0) bad.Add($"{name}: {problems[0]}");
                if (made != null && guns.Contains(GearTable.Norm(name)))
                {
                    problems.Clear();
                    p.TeleportPlayer(made.transform.position + new Vector3(0.6f, 0f, 0f));
                    yield return new WaitForSecondsRealtime(1f);
                    yield return Grab(made);
                    bool held = p.currentlyHeldObjectServer == made;
                    if (held)
                    {
                        yield return new WaitForSecondsRealtime(1.5f);
                        made.UseItemOnClient(true);
                        yield return new WaitForSecondsRealtime(1f);
                        if (made != null && made.isHeld) made.UseItemOnClient(false);
                        yield return new WaitForSecondsRealtime(1f);
                        if (p.currentlyHeldObjectServer != null) p.DiscardHeldObject();
                        yield return new WaitForSecondsRealtime(1f);
                    }
                    Note($"heavy gun: {name}: {(held ? "picked up and used" : "COULDN'T BE PICKED UP")}, {(problems.Count == 0 ? "no errors" : problems.Count + " errors, first: " + problems[0])}");
                }
                Application.logMessageReceived -= listen;
                if (made != null && made.IsSpawned) made.NetworkObject.Despawn(true);
                yield return null;
            }
            Check($"pack: all {there.Count} extra items there can be placed without errors", () => bad.Count == 0 ? null : string.Join("; ", bad));

            // a mimic raises a body with everything else loaded; here Mirage decides how it looks
            var body = Object.FindObjectsOfType<CrewBody>().FirstOrDefault(Raise.CanRise);
            var type = Resources.FindObjectsOfTypeAll<EnemyType>().FirstOrDefault(e => e.enemyName == "Masked" && e.enemyPrefab != null);
            Check("pack: a body that can be raised, and a mimic", () => body != null && type != null ? null : "no");
            if (body == null || type == null) yield break;
            c.MirageLimit.Value = false; // other mimics may already be about
            var spot = rm.GetNavMeshPosition(body.Middle, default, 5f);
            p.TeleportPlayer(body.Middle + new Vector3(1.5f, 0f, 1.5f));
            yield return new WaitForSecondsRealtime(1f);
            NetworkObjectReference madeMimic = rm.SpawnEnemyGameObject(spot, 0f, -1, type);
            madeMimic.TryGet(out var no);
            var by = no.GetComponent<MaskedPlayerEnemy>();
            yield return new WaitForSecondsRealtime(2f);
            Hold(by, spot);
            Raise.NewLanding();
            c.RaiseMax.Value = 1; c.RaiseDelay.Value = 1f; c.RaiseChance.Value = 1f;
            yield return Until(() => Raise.Count > 0, 20f);
            c.RaiseChance.Value = 0f;
            yield return new WaitForSecondsRealtime(3f);
            var up = Object.FindObjectsOfType<RaisedLook>().Select(r => r.GetComponent<MaskedPlayerEnemy>()).FirstOrDefault(x => x != null && !x.isEnemyDead);
            Check("pack: a mimic raises a body, and it can be seen", () => Raise.Count == 1 && body == null && up != null && up.enemyEnabled && up.rendererLOD0.enabled ? null
                : $"{Raise.Count} raised, body {(body == null ? "gone" : "still there")}, mimic {(up == null ? "missing" : up.enemyEnabled ? "visible" : "invisible")}");
            if (up != null) { Hold(up, up.transform.position); yield return Picture(up, "raised-pack.png"); }
        }

        /// <summary>With the real Company R&D: which gear can be found, its prices, and that only battery guns get charge.</summary>
        static IEnumerator RealRnD()
        {
            var c = Plugin.C;
            c.Config.SaveOnConfigSet = false;
            Check("Company R&D is really here, and shares its gear", () => CompanyRnDMod.Available ? null : "no");
            if (!CompanyRnDMod.Available) yield break;
            // unlock two in the test's own save: one whose bar is its cooldown, and a battery gun
            var asm = BepInEx.Bootstrap.Chainloader.PluginInfos["nine78.companyrnd"].Instance.GetType().Assembly;
            var save = HarmonyLib.AccessTools.Field(asm.GetType("CompanyRnD.Store"), "S").GetValue(null);
            void Unlock(string id)
            {
                var progress = HarmonyLib.AccessTools.Method(save.GetType(), "Progress").Invoke(save, new object[] { id });
                HarmonyLib.AccessTools.Field(progress.GetType(), "Unlocked").SetValue(progress, true);
            }
            c.RnDGear.Value = RnDGear.Unlocked;
            int before = CompanyRnDMod.Gear().Count;
            Unlock("scare"); Unlock("arc");
            var unlocked = CompanyRnDMod.Gear();
            Note("Company R&D, unlocked: " + string.Join(", ", unlocked.Select(g => $"{g.Key} ${g.Value}")));
            Check("Company R&D: unlocking gear adds it", () => unlocked.Count == before + 2 && unlocked.ContainsKey("Scare Horn") && unlocked.ContainsKey("Arc Rifle") ? null : $"{before} -> {unlocked.Count}");
            var rows = GearSpawner.Table().Rows;
            Check("Company R&D: unlocked gear is in the table at its price", () => rows.Any(r => r.Name == "Scare Horn" && r.Price == unlocked["Scare Horn"]) && rows.Any(r => r.Name == "Arc Rifle" && r.Price == unlocked["Arc Rifle"]) ? null : "missing, or the wrong price");
            Check("Company R&D: nothing locked is in the table", () => rows.Any(r => r.Name == "Freeze Ray") ? "the Freeze Ray is" : null);
            c.RnDGear.Value = RnDGear.All;
            var everything = CompanyRnDMod.Gear();
            Note("Company R&D, all: " + string.Join(", ", everything.Select(g => $"{g.Key} ${g.Value}")));
            var items = StartOfRound.Instance.allItemsList.itemsList;
            Check("Company R&D: All adds locked gear, and it's all real items with prices", () => everything.Count <= unlocked.Count || !everything.ContainsKey("Freeze Ray") ? "no more than Unlocked"
                : everything.Where(g => g.Value <= 0 || !items.Any(i => i != null && i.itemName == g.Key && i.spawnPrefab != null)).Select(g => g.Key).FirstOrDefault());
            Check("Company R&D: the shotgun uses its price there", () => GearSpawner.Table().Rows.First(r => r.Name == "Shotgun").Price == everything["Shotgun"] ? null : $"${GearSpawner.Table().Rows.First(r => r.Name == "Shotgun").Price}, not ${everything["Shotgun"]}");
            c.RnDGear.Value = RnDGear.None;
            Check("Company R&D: None leaves it all out", () => GearSpawner.Table().Rows.Any(r => r.Name == "Scare Horn" || r.Name == "Arc Rifle") ? "some is still there" : null);
            c.RnDGear.Value = RnDGear.Unlocked;
            GearSpawner.Table(); // so it knows which items to place

            var at = RoundManager.Instance.insideAINodes[0].transform.position;
            var had = new HashSet<GrabbableObject>(Object.FindObjectsOfType<GrabbableObject>());
            bool placed = GearSpawner.TestGear("Scare Horn", at) & GearSpawner.TestGear("Arc Rifle", at);
            yield return new WaitForSecondsRealtime(3f);
            var made = Object.FindObjectsOfType<GrabbableObject>().Where(g => !had.Contains(g)).ToList();
            var horn = made.FirstOrDefault(g => g.itemProperties.itemName == "Scare Horn");
            var gun = made.FirstOrDefault(g => g.itemProperties.itemName == "Arc Rifle");
            Check("Company R&D: its gear can be placed", () => placed && horn != null && gun != null ? null : "it wasn't");
            Check("Company R&D: a battery gun gets the charge it was given", () => gun != null && GearSpawner.Charges.TryGetValue(gun, out var given) && Mathf.Abs(gun.insertedBattery.charge - given) <= 0.011f && given <= c.MaxCharge.Value ? null : $"{gun?.insertedBattery?.charge:P1}");
            Check("Company R&D: gear without real charge is left alone", () => horn != null && !GearSpawner.Charges.ContainsKey(horn) ? null : "it was given charge");
            foreach (var g in new[] { horn, gun }) if (g != null && g.IsSpawned) g.NetworkObject.Despawn(true);
        }

        /// <summary>With the real Remnants: tries all 9 mixes of the Bodies and Gear settings, then its bodies' letters,
        /// family letters and raising.</summary>
        static IEnumerator RealRemnants()
        {
            var c = Plugin.C; var rm = RoundManager.Instance; var sor = StartOfRound.Instance; var player = sor.localPlayerController;
            c.Config.SaveOnConfigSet = false;
            c.RaiseChance.Value = 0f;
            sor.allowLocalPlayerDeath = false;
            Check("Remnants is really here, and is the version the settings work with", () => RemnantsMod.Installed ? null : "no");
            if (!RemnantsMod.Installed) yield break;
            c.NoteChance.Value = 1f; c.Extra.Value = ""; // every body has a letter; only store gear, so scrap copies can be told apart
            c.One.Value = 1f; c.Two.Value = c.Three.Value = c.Four.Value = 0f; c.FarBonus.Value = 0f; // and exactly one piece of gear
            c.SmallInterior.Value = 0; c.LargeInterior.Value = 1; c.Spread.Value = 0f;
            var store = new HashSet<string>(Object.FindObjectOfType<Terminal>().buyableItemsList.Where(i => i != null).Select(i => i.itemName));
            var nodes = rm.insideAINodes.Select(n => n.transform.position).ToList();

            foreach (From bodies in Enum.GetValues(typeof(From)))
                foreach (From gear in Enum.GetValues(typeof(From)))
                {
                    foreach (var b in Object.FindObjectsOfType<CrewBody>().Where(b => b.IsSpawned)) b.NetworkObject.Despawn(true);
                    foreach (var n in Object.FindObjectsOfType<CrewNote>().Where(n => n.IsSpawned)) n.NetworkObject.Despawn(true);
                    foreach (var b in RemnantsMod.Bodies()) b.NetworkObject.Despawn(true);
                    yield return null;
                    c.RemnantsBodies.Value = bodies; c.RemnantsGear.Value = gear;
                    var parts = RemnantsMod.Parts;
                    var before = new HashSet<GrabbableObject>(Object.FindObjectsOfType<GrabbableObject>());
                    Exception error = null;
                    try
                    {
                        RemnantsMod.TheirGearStep();                                                                // what Remnants does on landing:
                        if (parts.TheirGear) RemnantsMod.Place(new List<Vector3> { nodes[0], nodes[nodes.Count / 2] }); // its gear, then bodies by some of it
                        Spawner.Place();
                    }
                    catch (Exception e) { error = e; }
                    yield return new WaitForSecondsRealtime(1f);
                    int our = Object.FindObjectsOfType<CrewBody>().Length, their = RemnantsMod.Bodies().Count, letters = Object.FindObjectsOfType<CrewNote>().Length;
                    var made = Object.FindObjectsOfType<GrabbableObject>().Where(g => !before.Contains(g) && g.itemProperties != null && store.Contains(g.itemProperties.itemName)).ToList();
                    int ourGear = made.Count(g => !g.itemProperties.isScrap), theirGear = made.Count(g => g.itemProperties.isScrap);
                    int wantGear = !parts.OurGear ? 0 : parts.GearByTheirs ? their : parts.WePlaceTheirs ? our + their : our;
                    Note($"Remnants, bodies {bodies}, gear {gear}: {our} of our bodies, {their} of theirs; {ourGear} of our gear, {theirGear} of theirs; {letters} letters");
                    Check($"Remnants: bodies {bodies}, gear {gear}", () => error != null ? error.Message
                        : our > 0 != parts.OurBodies ? $"{our} of our bodies" : their > 0 != parts.TheirBodies ? $"{their} of its bodies"
                        : theirGear > 0 != parts.TheirGear ? $"{theirGear} of its gear" : ourGear != wantGear ? $"{ourGear} of our gear, not {wantGear}"
                        : letters != our + their ? $"{letters} letters for {our + their} bodies" : null);
                }

            // letters by its bodies can be turned off
            foreach (var n in Object.FindObjectsOfType<CrewNote>().Where(n => n.IsSpawned)) n.NetworkObject.Despawn(true);
            yield return null;
            c.RemnantsBodies.Value = From.Remnants; c.RemnantsGear.Value = From.Remnants; c.RemnantsLetters.Value = false;
            RemnantsMod.Place(new List<Vector3> { nodes[0] });
            Spawner.Place();
            yield return null;
            Check("Remnants: LettersByTheirBodies off leaves none", () => RemnantsMod.Bodies().Count > 0 && Object.FindObjectsOfType<CrewNote>().Length == 0 ? null : $"{Object.FindObjectsOfType<CrewNote>().Length} letters, {RemnantsMod.Bodies().Count} bodies");
            c.RemnantsLetters.Value = true;

            // family letters
            var sold = RemnantsMod.Bodies().Select(b => b.GetComponent<GrabbableObject>()).FirstOrDefault(g => g != null);
            Check("Remnants: one of its bodies can be sold", () => sold != null ? null : "none can be picked up");
            if (sold != null)
            {
                var credits = Object.FindObjectOfType<Terminal>().groupCredits;
                c.RemnantsFamily.Value = false; FamilyLetters.Sold = true;
                HUDManager.Instance.DisplayCreditsEarning(1, new[] { sold }, credits);
                yield return Until(() => Paper.Letter.Showing, 11f);
                Check("Remnants: FamilyLettersForTheirBodies off shows none", () => Paper.Letter.Showing ? "there was one" : null);
                c.RemnantsFamily.Value = true; FamilyLetters.Sold = true;
                HUDManager.Instance.DisplayCreditsEarning(1, new[] { sold }, credits);
                yield return Until(() => Paper.Letter.Showing, 12f);
                Check("Remnants: selling its body shows a family letter", () => Paper.Letter.Showing ? null : "no letter");
                yield return Until(() => !Paper.Letter.Showing, 15f);
            }

            // raising
            var spot = rm.GetNavMeshPosition(nodes[nodes.Count / 3], default, 5f);
            player.isInsideFactory = true;
            player.TeleportPlayer(spot + new Vector3(1.5f, 0f, 1.5f));
            foreach (var b in RemnantsMod.Bodies()) b.NetworkObject.Despawn(true);
            NetworkBehaviour plain = null;
            for (int i = 0; i < 25 && plain == null; i++) // its kinds of body are random, and only the plain one can be raised
            {
                RemnantsMod.Place(new List<Vector3> { spot });
                yield return null;
                plain = RemnantsMod.Bodies().FirstOrDefault(RemnantsMod.CanRise);
                foreach (var b in RemnantsMod.Bodies().Where(b => b != plain)) b.NetworkObject.Despawn(true);
            }
            Check("Remnants: one of its plain bodies can be raised", () => plain != null ? null : "none came up in 25 tries");
            if (plain == null) yield break;
            yield return new WaitForSecondsRealtime(4f); // it settles
            c.RemnantsRaise.Value = false;
            Check("Remnants: MimicsRaiseTheirBodies off stops that", () => RemnantsMod.CanRise(plain) ? "it could still be raised" : null);
            c.RemnantsRaise.Value = true;
            var suit = RemnantsMod.LookOf(plain).Suit;
            var type = Resources.FindObjectsOfTypeAll<EnemyType>().First(e => e.enemyName == "Masked" && e.enemyPrefab != null);
            var near = rm.GetNavMeshPosition(plain.transform.position, default, 5f);
            NetworkObjectReference madeMimic = rm.SpawnEnemyGameObject(near, 0f, -1, type);
            madeMimic.TryGet(out var no);
            var by = no.GetComponent<MaskedPlayerEnemy>();
            yield return new WaitForSecondsRealtime(1.5f);
            Hold(by, near);
            Raise.NewLanding();
            c.RaiseMax.Value = 1; c.RaiseDelay.Value = 1f; c.RaiseChance.Value = 1f;
            yield return Until(() => Raise.Count > 0, 12f);
            c.RaiseChance.Value = 0f;
            yield return new WaitForSecondsRealtime(2f);
            var up = Object.FindObjectsOfType<RaisedLook>().FirstOrDefault();
            Check("Remnants: a mimic raises its body, in the same suit", () => Raise.Count == 1 && plain == null && up != null && up.Right && up.Look.Suit == suit ? null
                : $"{Raise.Count} raised, body {(plain == null ? "gone" : "still there")}, suit {(up == null ? "none" : up.Look?.Suit)}, not {suit}");
            if (up != null) { Hold(up.GetComponent<MaskedPlayerEnemy>(), up.transform.position); yield return Picture(up.GetComponent<MaskedPlayerEnemy>(), "raised-remnants.png"); }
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

        /// <summary>Shows the receipt as selling does, for one body, and checks that a letter comes after it. It doesn't
        /// sell anything or change the credits.</summary>
        static IEnumerator Letters(CrewBody b)
        {
            var dir = Path.Combine(Dir, "CrewExpendable-looks");
            var hud = HUDManager.Instance;
            var credits = Object.FindObjectOfType<Terminal>().groupCredits;
            hud.DisplayCreditsEarning(b.scrapValue, new GrabbableObject[] { b }, credits);
            yield return new WaitForSecondsRealtime(12f);
            Check("letters: none unless something was sold to the Company", () => Paper.Letter.Showing ? "there was one" : null);
            FamilyLetters.Sold = true; // what selling at the counter does
            hud.DisplayCreditsEarning(b.scrapValue, new GrabbableObject[] { b }, credits);
            float start = Time.realtimeSinceStartup;
            yield return new WaitForSecondsRealtime(2f);
            Check("letters: not while the receipt is showing", () => Paper.Letter.Showing ? "it's showing already" : null);
            yield return Until(() => Paper.Letter.Showing, 45f);
            Note($"the letter came {Time.realtimeSinceStartup - start:0.0} s after the receipt: {Paper.Letter.Words.Replace("\n", " / ")}");
            float came = Time.realtimeSinceStartup - start;
            Check("letters: soon after the receipt goes", () => came > 6f && came < 10f ? null : $"after {came:0.0} s");
            Check("letters: one after the receipt, signed", () => Paper.Letter.Showing && Paper.Letter.Words.Contains("- Their ") ? null : "no letter");
            yield return new WaitForSecondsRealtime(0.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "letter.png"));
            yield return Until(() => !Paper.Letter.Showing, 15f);
            Check("letters: it goes away", () => Paper.Letter.Showing ? "still showing" : null);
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
