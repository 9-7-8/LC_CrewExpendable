using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CrewExpendable
{
    /// <summary>Host: writes the notes and letters. A note is written the first time someone reads it, so what it says is
    /// true then, and it stays the same afterwards.</summary>
    internal static class Words
    {
        static LoreText text;
        static readonly System.Random rng = new System.Random();
        static readonly HashSet<string> used = new HashSet<string>();

        public static LoreText Text
        {
            get
            {
                if (text != null) return text;
                using (var s = typeof(Words).Assembly.GetManifestResourceStream("CrewExpendable.lore.json"))
                using (var r = new StreamReader(s))
                    return text = JsonConvert.DeserializeObject<LoreText>(r.ReadToEnd());
            }
        }

        /// <summary>The story notes this save has had already.</summary>
        public static void StartUsed(IEnumerable<string> ids)
        {
            used.Clear();
            foreach (var id in ids) if (id != null) used.Add(id);
        }

        static bool Allowed(string basis)
        {
            var c = Plugin.C;
            return c.Lore.Value && (basis == "canon" ? c.LoreCanon.Value : basis == "gap" ? c.LoreGap.Value : c.LoreTheory.Value);
        }

        // ---------------- notes ----------------
        /// <summary>Writes a note. "key" is its lore, for saving (0: none). "old" ones come from a save, so they get no new
        /// lore. Without a hint, a new one always has some.</summary>
        public static string WriteNote(bool fresh, bool hints, bool old, ref int key)
        {
            var parts = new List<string>();
            if (hints)
            {
                string hint = null;
                if (rng.NextDouble() < Plugin.C.WarningChance.Value) hint = Warn();
                hint = hint ?? ScrapHint() ?? Warn();
                if (hint != null) parts.Add(hint);
            }
            LoreText.Note lore = null;
            if (key != 0) lore = Text.ByKey(key); // from a save
            else if (!old && (parts.Count == 0 || rng.NextDouble() < Plugin.C.LoreNoteChance.Value)) lore = Text.PickNote(rng, Here(fresh), Allowed, used);
            if (lore != null && Allowed(lore.Basis)) { parts.Add(lore.Text); key = LoreText.Key(lore.Id); }
            if (parts.Count == 0) parts.Add("(The rest is too smudged to read.)");
            return string.Join("\n\n", parts);
        }

        static LoreText.Place Here(bool fresh)
        {
            var level = StartOfRound.Instance.currentLevel;
            return new LoreText.Place
            {
                Moon = level.sceneName, Fresh = fresh,
                Scrap = new HashSet<string>(Inside().Select(g => g.itemProperties.itemName)),
                Monsters = new HashSet<string>(level.Enemies.Concat(level.OutsideEnemies).Where(e => e?.enemyType != null && e.rarity > 0).Select(e => e.enemyType.enemyName)),
            };
        }

        /// <summary>Scrap still lying in the building.</summary>
        static List<GrabbableObject> Inside()
        {
            var nodes = (RoundManager.Instance.insideAINodes ?? new GameObject[0]).Where(n => n != null).Select(n => n.transform.position).ToList();
            return Object.FindObjectsOfType<GrabbableObject>().Where(g => g != null && g.itemProperties != null && g.itemProperties.isScrap && !(g is CrewBody) && !RemnantsMod.IsBody(g)
                && !(g is RagdollGrabbableObject) && !g.isHeld && !g.isHeldByEnemy && !g.isInShipRoom && !g.isInElevator && !g.deactivated && g.scrapValue > 0
                && nodes.Any(n => (n - g.transform.position).sqrMagnitude < 900f)).ToList();
        }

        static string ScrapHint()
        {
            var best = Inside().OrderByDescending(g => g.scrapValue).FirstOrDefault();
            if (best == null) return null;
            var door = Object.FindObjectsOfType<EntranceTeleport>().FirstOrDefault(d => d != null && !d.isEntranceToBuilding && d.entranceId == 0);
            if (door == null) return null;
            // the way players face when they come in
            var at = door.entrancePoint != null ? door.entrancePoint : door.transform;
            var off = Quaternion.Inverse(Quaternion.Euler(0f, at.eulerAngles.y, 0f)) * (best.transform.position - at.position);
            return Text.ScrapHint(rng, best.itemProperties.itemName, LoreText.Where(off.z, off.x, off.y));
        }

        // ---------------- warnings ----------------
        /// <summary>The monster a note has promised. The next one to be picked for a vent becomes it.</summary>
        internal static EnemyType Promised;
        static bool picking;

        /// <summary>Names a dangerous monster that hasn't come out yet but will: one already waiting in a vent, or the next
        /// to be picked. Null if nothing more can come.</summary>
        static string Warn()
        {
            var rm = RoundManager.Instance;
            var level = rm.currentLevel;
            var vents = (rm.allEnemyVents ?? new EnemyVent[0]).Where(v => v != null).ToList();
            var safe = GearTable.Names(Plugin.C.NotDangerous.Value);
            bool Dangerous(EnemyType e) => e != null && !safe.Contains(GearTable.Norm(e.enemyName));
            bool NotOut(EnemyType e) => !rm.SpawnedEnemies.Any(s => s != null && Mirage.SameKind(s.enemyType, e))
                && (rm.firstTimeSpawningEnemies || e.numberSpawned <= vents.Count(v => v.occupied && v.enemyType == e));

            var waiting = vents.Where(v => v.occupied && Dangerous(v.enemyType) && NotOut(v.enemyType)).OrderBy(v => v.spawnTime).FirstOrDefault();
            if (waiting != null) return Text.Warning(rng, waiting.enemyType.enemyName);
            if (Promised != null) return NotOut(Promised) ? Text.Warning(rng, Promised.enemyName) : null; // one promise at a time, so it can be kept

            if (!rm.isSpawningEnemies && !rm.firstTimeSpawningEnemies || rm.cannotSpawnMoreInsideEnemies || vents.All(v => v.occupied)
                || level.maxEnemyPowerCount <= 0 || TimeOfDay.Instance.normalizedTimeOfDay > 0.7f) return null;
            var could = new List<SpawnableEnemyWithRarity>();
            for (int i = 0; i < level.Enemies.Count; i++)
            {
                var e = level.Enemies[i];
                if (e?.enemyType == null || e.rarity <= 0 || !Dangerous(e.enemyType) || !NotOut(e.enemyType)) continue;
                // by default Mirage decides how often mimics spawn, so a letter never picks one (it can still warn about one already in a vent)
                if (Mirage.PicksMimics && e.enemyType.enemyPrefab != null && e.enemyType.enemyPrefab.GetComponent<MaskedPlayerEnemy>() != null) continue;
                if (rm.enemyRushIndex != -1 && rm.enemyRushIndex != i) continue; // a day with only one kind
                if (!rm.InsideEnemyCannotBeSpawned(i, rm.currentEnemyPower)) could.Add(e);
            }
            if (could.Count == 0) return null;
            int roll = rng.Next(could.Sum(e => e.rarity));
            var pick = could.First(e => (roll -= e.rarity) < 0).enemyType;
            Promised = pick;
            Plugin.Log.LogInfo($"A note warns about {pick.enemyName}: the next monster picked to come in will be one");
            return Text.Warning(rng, pick.enemyName);
        }

        [HarmonyPatch(typeof(RoundManager), "AssignRandomEnemyToVent")]
        internal static class AssignPatch
        {
            static void Prefix() { picking = Promised != null; }
            static void Postfix(EnemyVent vent, bool __result) { if (__result && Promised != null && vent != null && vent.enemyType == Promised) Promised = null; }
            static void Finalizer() { picking = false; }
        }

        /// <summary>Only changes which monster is picked: the game's limits still apply, and its random numbers stay in step.</summary>
        [HarmonyPatch(typeof(RoundManager), "GetRandomWeightedIndex")]
        internal static class PickPatch
        {
            static void Postfix(RoundManager __instance, int[] weights, ref int __result)
            {
                if (!picking || Promised == null) return;
                var all = __instance.currentLevel.Enemies;
                int i = all.FindIndex(e => e != null && e.enemyType == Promised);
                if (i >= 0 && weights != null && weights.Length == all.Count && !__instance.InsideEnemyCannotBeSpawned(i, __instance.currentEnemyPower)) __result = i;
            }
        }

        // ---------------- letters ----------------
        static float receiptAt = -100f;

        /// <summary>Host: something was just sold to the Company, and its receipt hasn't shown yet. Letters only ever
        /// follow a real sale, whatever else shows the receipt screen.</summary>
        internal static bool Sold;

        [HarmonyPatch(typeof(DepositItemsDesk), "SellItemsOnServer")]
        internal static class SalePatch
        {
            static void Prefix(DepositItemsDesk __instance) { if (__instance.IsServer) Sold = true; }
        }

        [HarmonyPatch(typeof(HUDManager), "DisplayCreditsEarning")]
        internal static class ReceiptPatch
        {
            static void Prefix() { receiptAt = Time.time; }

            static void Postfix(GrabbableObject[] objectsSold)
            {
                bool sale = Sold;
                Sold = false;
                if (!sale || !Net.IsHost || !Plugin.C.Letters.Value || objectsSold == null) return;
                int bodies = objectsSold.Count(g => g is CrewBody || Plugin.C.RemnantsFamily.Value && RemnantsMod.IsBody(g));
                if (bodies == 0) return;
                var letters = Text.PickLetters(rng, Mathf.Min(bodies, Plugin.C.MaxLetters.Value), Plugin.C.LoreLetterChance.Value, Allowed);
                Net.SendLetters(letters, Plugin.C.LetterSeconds.Value);
            }
        }

        /// <summary>Everyone: after the receipt has gone, show the letters one at a time.</summary>
        public static IEnumerator ShowLetters(List<string> letters, float seconds)
        {
            for (float end = Time.time + 20f; Time.time - receiptAt > 20f && Time.time < end;) yield return null; // the message can arrive first
            var anim = HUDManager.Instance?.moneyRewardsAnimator;
            // the receipt is one 6.2 s animation that stops on its last frame (hidden) and never goes back to the first state
            while (anim != null && Time.time - receiptAt < 15f)
            {
                var now = anim.GetCurrentAnimatorStateInfo(0);
                if (Time.time - receiptAt > 3f && !anim.IsInTransition(0) && (now.loop || now.normalizedTime >= 1f)) break;
                yield return null;
            }
            yield return new WaitForSeconds(0.5f);
            foreach (var l in letters)
            {
                Paper.Letter.Show(l);
                yield return new WaitForSeconds(seconds);
                Paper.Letter.Hide();
                yield return new WaitForSeconds(0.7f);
            }
        }
    }

    /// <summary>A sheet of paper on the screen. It doesn't take the mouse or stop you moving.</summary>
    internal class Paper
    {
        public static readonly Paper Note = new Paper(new Vector2(0.5f, 0.5f), new Color(0.80f, 0.76f, 0.64f, 0.96f));
        public static readonly Paper Letter = new Paper(new Vector2(0.5f, 0.62f), new Color(0.90f, 0.89f, 0.84f, 0.96f));

        readonly Vector2 place; readonly Color colour;
        GameObject root; RectTransform sheet; TextMeshProUGUI words;
        Paper(Vector2 place, Color colour) { this.place = place; this.colour = colour; }

#if DEBUG // what the self-test reads
        public bool Showing => root != null && root.activeSelf;
        public string Words => words != null ? words.text : "";
#endif
        public void Hide() { if (root != null) root.SetActive(false); }

        public void Show(string text)
        {
            if (root == null) Make();
            words.text = text;
            root.SetActive(true);
            sheet.sizeDelta = new Vector2(560f, Mathf.Min(700f, words.GetPreferredValues(text, 480f, 0f).y + 80f));
        }

        void Make()
        {
            root = new GameObject("CrewExpendable.Paper");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 20;
            var scale = root.AddComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scale.referenceResolution = new Vector2(1920f, 1080f); scale.matchWidthOrHeight = 1f;

            var paper = new GameObject("Sheet").AddComponent<Image>();
            paper.color = colour; paper.raycastTarget = false;
            sheet = paper.rectTransform;
            sheet.SetParent(root.transform, false);
            sheet.anchorMin = sheet.anchorMax = place; sheet.pivot = new Vector2(0.5f, 0.5f);

            words = new GameObject("Words").AddComponent<TextMeshProUGUI>();
            words.rectTransform.SetParent(sheet, false);
            words.rectTransform.anchorMin = Vector2.zero; words.rectTransform.anchorMax = Vector2.one;
            words.rectTransform.offsetMin = new Vector2(40f, 40f); words.rectTransform.offsetMax = new Vector2(-40f, -40f);
            var font = HUDManager.Instance?.tipsPanelBody?.font;
            if (font != null) words.font = font;
            words.fontSize = 26f; words.color = new Color(0.12f, 0.10f, 0.09f);
            words.richText = false; // modded item names could have tags in them
            words.raycastTarget = false; words.alignment = TextAlignmentOptions.TopLeft;
        }
    }

    /// <summary>A letter left by a body ("note" in the code): hold it and use it to read it, which also keeps it on the
    /// ship's terminal. You keep the paper, so you can show it to someone. It isn't scrap. Saved ones keep their lore, but not
    /// their hint, which was about that day.</summary>
    internal class CrewNote : PhysicsProp
    {
        public static Item Item;
        public CrewBody Body;       // host: whose it was
        public int Landing = -1;    // host: the landing it was placed on
        string text;                // host: once it's been read
        string moon; int day;       // host: where and when it was found
        int lore;
        bool old;                   // host: from a save
        bool reading;

        public static void Register()
        {
            var prefab = LethalLib.Modules.NetworkPrefabs.CreateNetworkPrefab("CrewExpendable_Note");
            int props = LayerMask.NameToLayer("Props"); if (props >= 0) prefab.layer = props;
            prefab.tag = "PhysicsProp";
            var box = prefab.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.05f, 0f); box.size = new Vector3(0.35f, 0.12f, 0.45f);

            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var sheet = new GameObject("Sheet");
            sheet.transform.SetParent(prefab.transform, false);
            sheet.transform.localScale = new Vector3(0.2f, 0.004f, 0.28f);
            sheet.layer = prefab.layer;
            sheet.AddComponent<MeshFilter>().sharedMesh = cube.GetComponent<MeshFilter>().sharedMesh;
            var r = sheet.AddComponent<MeshRenderer>();
            Object.DestroyImmediate(cube);

            var scan = new GameObject("ScanNode");
            scan.transform.SetParent(prefab.transform, false);
            int scanLayer = LayerMask.NameToLayer("ScanNode"); if (scanLayer >= 0) scan.layer = scanLayer;
            var sc = scan.AddComponent<BoxCollider>(); sc.isTrigger = true; sc.size = Vector3.one * 0.4f;
            var node = scan.AddComponent<ScanNodeProperties>();
            node.headerText = "Letter"; node.subText = ""; node.nodeType = 0; node.minRange = 1; node.maxRange = 8; node.requiresLineOfSight = true;
            var audio = prefab.AddComponent<AudioSource>();
            audio.playOnAwake = false; audio.spatialBlend = 1f; audio.rolloffMode = AudioRolloffMode.Linear; audio.maxDistance = 12f;

            Item = ScriptableObject.CreateInstance<Item>();
            Item.name = "CrewExpendable_NoteItem"; Item.itemName = "Letter"; Item.spawnPrefab = prefab;
            Item.weight = 1f; Item.isScrap = false; Item.canBeGrabbedBeforeGameStart = true; Item.itemSpawnsOnGround = true;
            Item.saveItemVariable = true; Item.syncUseFunction = false;
            Item.requiresBattery = false; // new items have one unless told otherwise, and an empty one stops the note being used twice
            Item.positionOffset = new Vector3(0f, 0.08f, 0.05f);
            Item.restingRotation = Vector3.zero; // flat on the floor. The game's default is 90 degrees, which stood them on their edge (2026-11-29)
            Item.verticalOffset = -0.03f;        // 1 cm up, with the 4 cm the game adds when a player drops something (and LetterHeight adds otherwise)
            Item.toolTips = new[] { "Read letter : [LMB]" };
            Item.meshVariants = new Mesh[0]; Item.materialVariants = new Material[0]; Item.clinkAudios = new AudioClip[0];
            Item.spawnPositionTypes = new List<ItemGroup>();

            var note = prefab.AddComponent<CrewNote>();
            note.grabbable = true; note.grabbableToEnemies = false; note.itemProperties = Item; note.mainObjectRenderer = r;
            prefab.AddComponent<Findable>();
            LethalLib.Modules.NetworkPrefabs.RegisterNetworkPrefab(prefab);
            LethalLib.Modules.Items.RegisterItem(Item);
        }

        /// <summary>Once the game's items exist: borrow the clipboard's icon and sounds, and a material that suits the game.</summary>
        public static void Borrow()
        {
            var sor = StartOfRound.Instance;
            var items = sor?.allItemsList?.itemsList;
            var like = items?.FirstOrDefault(i => i != null && GearTable.Norm(i.itemName) == "clipboard") ?? items?.FirstOrDefault(i => i != null && i.itemIcon != null && i.grabSFX != null);
            if (like != null) { Item.itemIcon = like.itemIcon; Item.grabSFX = like.grabSFX; Item.dropSFX = like.dropSFX; Item.pocketSFX = like.pocketSFX; }
            var r = Item.spawnPrefab.GetComponentInChildren<MeshRenderer>(true);
            var lit = sor?.playerRagdolls?.FirstOrDefault()?.GetComponentInChildren<SkinnedMeshRenderer>(true)?.sharedMaterial;
            if (r.sharedMaterial != null || lit == null) return;
            var m = new Material(lit.shader) { name = "CrewExpendable.Note", color = new Color(0.80f, 0.76f, 0.64f) };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            r.sharedMaterial = m;
        }

        /// <summary>Host: leave a note by a body.</summary>
        public static CrewNote Spawn(Vector3 at, CrewBody body, int landing)
        {
            var go = Instantiate(Item.spawnPrefab, at + Vector3.up * 0.3f, Quaternion.identity, RoundManager.Instance.spawnedScrapContainer);
            var n = go.GetComponent<CrewNote>();
            n.Body = body; n.Landing = landing; n.fallTime = 0f;
            n.Found();
            go.GetComponent<Unity.Netcode.NetworkObject>().Spawn();
            return n;
        }

        void Found() { moon = StartOfRound.Instance.currentLevel.PlanetName; day = StartOfRound.Instance.gameStats.daysSpent; }

        public override int GetItemDataToSave()
        {
            if (Net.IsHost && !old) Read(); // one nobody has read yet still needs something to say after loading
            return lore;
        }
        public override void LoadItemSaveData(int saveData) { lore = saveData; old = true; }

        /// <summary>Host: someone is reading it, so it also goes on the terminal.</summary>
        public string ReadAndKeep()
        {
            var says = Read();
            if (text == null || text.StartsWith("(")) return says; // nothing on it to keep
            if (moon == null) Found(); // from a save
            LetterLog.Add(new LetterLog.Entry { Text = text, Moon = moon, Day = day, Key = lore }, old);
            return says;
        }

        /// <summary>Host: what it says.</summary>
        public string Read()
        {
            if (text != null) return text;
            var sor = StartOfRound.Instance;
            bool here = Landing == Spawner.Landing && !sor.inShipPhase && sor.shipHasLanded;
            try { text = Words.WriteNote(Body != null && Body.Look != null && Body.Look.Flies == 0, here, old, ref lore); }
            catch (Exception e) { Plugin.Log.LogError($"Couldn't write a note: {e}"); return "(It's too smudged to read.)"; }
            return text;
        }

        public override void ItemActivate(bool used, bool buttonDown = true)
        {
            base.ItemActivate(used, buttonDown);
            if (!IsOwner || !buttonDown) return;
            if (reading) { Close(); return; }
            reading = true;
            if (Net.IsHost) Open(ReadAndKeep()); else Net.AskNote(NetworkObjectId);
        }

        /// <summary>The player reading it: here's what it says.</summary>
        public void Open(string says) { if (reading && isHeld && !isPocketed && IsOwner) Paper.Note.Show(says); }

        void Close()
        {
            if (!reading) return;
            reading = false;
            Paper.Note.Hide();
        }

        public override void Update()
        {
            base.Update();
            if (reading && (!isHeld || isPocketed || playerHeldBy == null || playerHeldBy.isPlayerDead)) Close();
        }

        public override void PocketItem() { Close(); base.PocketItem(); }
        public override void DiscardItem() { Close(); base.DiscardItem(); }
        public override void OnDestroy() { Close(); base.OnDestroy(); }
    }

    /// <summary>The game adds 4 cm when a player drops an item (GetItemFloorPosition), but not when one falls after it spawns
    /// (FallToGround), so letters get it here. Otherwise they'd be under the floor.</summary>
    [HarmonyPatch(typeof(GrabbableObject), "FallToGround")]
    internal static class LetterHeight
    {
        static void Postfix(GrabbableObject __instance, bool justSpawned)
        {
            // when it has just spawned, the game only waits here, then calls this again
            if (justSpawned || !(__instance is CrewNote)) return;
            // the game's own ray (and the same layers): with no floor under it, it stays where it is
            if (!Physics.Raycast(__instance.transform.position, Vector3.down, 80f, 268437760)) return;
            var parent = __instance.transform.parent;
            __instance.targetFloorPosition += parent != null ? parent.InverseTransformVector(Vector3.up * 0.04f) : Vector3.up * 0.04f;
        }
    }
}
