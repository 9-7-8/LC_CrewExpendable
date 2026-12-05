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
        /// <summary>With ModelReplacementAPI and a suit it replaces with another model (--ce-mrapi): bodies skip those suits
        /// unless ModelReplacerSuits is on.</summary>
        static void RealModelReplacers()
        {
            var c = Plugin.C;
            var suits = StartOfRound.Instance.unlockablesList.unlockables.Where(u => u != null && u.suitMaterial != null).Select(u => u.unlockableName).Distinct().ToList();
            var replaced = suits.Where(ModelReplacers.Replaces).ToList();
            Note("model-replacer suits: " + string.Join(", ", replaced) + "; " + ModelReplacers.State());
            Check("model replacers: ModelReplacementAPI's suits are found on the rack", () => replaced.Count > 0 ? null : "none of the " + suits.Count + " suits");
            Check("model replacers: an ordinary suit isn't one", () => suits.Any(s => !ModelReplacers.Replaces(s)) ? null : "every suit counts as one");
            if (replaced.Count == 0) return;
            bool was = c.ModelReplacerSuits.Value, locked = c.LockedSuits.Value;
            c.Config.SaveOnConfigSet = false;
            c.LockedSuits.Value = true;
            try
            {
                c.ModelReplacerSuits.Value = false;
                var off = Enumerable.Range(1, 400).Select(s => Looks.Choose(s * 7919).Suit).ToList();
                Check("model replacers: off (default), no body wears one", () => off.Any(replaced.Contains) ? "a body wore " + off.First(replaced.Contains) : null);
                c.ModelReplacerSuits.Value = true;
                var on = Enumerable.Range(1, 400).Select(s => Looks.Choose(s * 7919).Suit).ToList();
                Check("model replacers: on, bodies can wear them", () => on.Any(replaced.Contains) ? null : "none in 400 bodies");
            }
            finally { c.ModelReplacerSuits.Value = was; c.LockedSuits.Value = locked; }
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
                    yield return Until(() => GearSpawner.Busy == 0, 15f); // our bodies' letters and gear go down once they've come to rest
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
            yield return Until(() => GearSpawner.Busy == 0, 15f);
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
    }
}
