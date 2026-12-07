using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrewExpendable
{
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
            // like the game's own items: the game parents items itself on every player's game (ship, scrap container), so
            // Netcode must not sync parents. Left on, a player's game refused the game's reparenting when they picked one up
            // ("Only the server can reparent NetworkObjects", 5ej LAN run 2026-12-07)
            prefab.GetComponent<Unity.Netcode.NetworkObject>().AutoObjectParentSync = false;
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
}
