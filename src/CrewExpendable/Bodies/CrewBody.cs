using System.Collections;
using System.Collections.Generic;
using System.Linq;
using LethalLib.Modules;
using Unity.Netcode;
using UnityEngine;
using NetworkPrefabs = LethalLib.Modules.NetworkPrefabs;

namespace CrewExpendable
{
    /// <summary>A body from an earlier crew. The game's own bodies each belong to a player, so this is our own item: it
    /// copies a game body's model and joints, but not DeadBodyInfo, so the game never takes it for a real player's.
    ///
    /// The host lets it fall and settle, freezes it, and sends everyone exactly how it landed. Frozen bodies don't move or
    /// collide, so they can't shake or end up different for different players. While one is carried it hangs limp by one part, as
    /// the game's own do (only on each player's screen). When it's put down it settles and freezes again.</summary>
    internal class CrewBody : PhysicsProp
    {
        public const string ItemName = "Body";
        public static Item Item;
        static readonly int Seeds = int.MaxValue;

        public BodyLook Look;
        int seed = -1;              // saved with the ship; the host works the look out from it again
        GameObject model;
        Transform[] parts;
        Rigidbody holdBy;           // the part it's carried by
        bool limp, dropping;
        float askAgain;

        // ---------------- the item ----------------
        public static void Register()
        {
            var prefab = NetworkPrefabs.CreateNetworkPrefab("CrewExpendable_Body");
            // like the game's own items: the game parents items itself on every player's game (ship, scrap container), so
            // Netcode must not sync parents. Left on, a player's game refused the game's reparenting when they picked one up
            // ("Only the server can reparent NetworkObjects", 5ej LAN run 2026-12-07)
            prefab.GetComponent<Unity.Netcode.NetworkObject>().AutoObjectParentSync = false;
            int props = LayerMask.NameToLayer("Props");
            if (props >= 0) prefab.layer = props;
            prefab.tag = "PhysicsProp";
            var box = prefab.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.15f, 0f); box.size = new Vector3(0.9f, 0.5f, 0.9f);
            // the game needs a renderer on every item; the body's own model is added later
            prefab.AddComponent<MeshFilter>();
            var blank = prefab.AddComponent<MeshRenderer>();

            var scan = new GameObject("ScanNode");
            scan.transform.SetParent(prefab.transform, false);
            int scanLayer = LayerMask.NameToLayer("ScanNode"); if (scanLayer >= 0) scan.layer = scanLayer;
            var sc = scan.AddComponent<BoxCollider>(); sc.isTrigger = true; sc.size = Vector3.one * 0.6f;
            var node = scan.AddComponent<ScanNodeProperties>();
            node.headerText = ItemName; node.subText = "Value: "; node.nodeType = 2; node.minRange = 1; node.maxRange = 13; node.requiresLineOfSight = true;
            var audio = prefab.AddComponent<AudioSource>();
            audio.playOnAwake = false; audio.spatialBlend = 1f; audio.rolloffMode = AudioRolloffMode.Linear; audio.maxDistance = 25f;

            Item = ScriptableObject.CreateInstance<Item>();
            Item.name = "CrewExpendable_BodyItem";
            Item.itemName = ItemName;
            Item.spawnPrefab = prefab;
            Item.isScrap = true;            // so the ship keeps it and the Company buys it. It's never in a moon's scrap list.
            Item.minValue = 5; Item.maxValue = 20;
            Item.weight = 1.8f;
            Item.twoHanded = Item.twoHandedAnimation = true;
            Item.grabAnim = "HoldLung";
            Item.canBeGrabbedBeforeGameStart = true;
            Item.itemSpawnsOnGround = true;
            Item.saveItemVariable = true;
            Item.requiresBattery = false;   // new items have one unless told otherwise
            Item.positionOffset = new Vector3(0f, 0.1f, 0.25f);
            Item.toolTips = new string[0];
            Item.meshVariants = new Mesh[0]; Item.materialVariants = new Material[0]; Item.clinkAudios = new AudioClip[0];
            Item.spawnPositionTypes = new List<ItemGroup>();

            var body = prefab.AddComponent<CrewBody>();
            body.grabbable = true; body.grabbableToEnemies = false; // monsters expect a real player's body
            body.itemProperties = Item; body.mainObjectRenderer = blank;
            prefab.AddComponent<Findable>();
            NetworkPrefabs.RegisterNetworkPrefab(prefab);
            Items.RegisterItem(Item);
        }

        /// <summary>Once the game's items exist: borrow the real body's icon and sounds.</summary>
        public static void Borrow()
        {
            var real = StartOfRound.Instance?.ragdollGrabbableObjectPrefab?.GetComponent<GrabbableObject>()?.itemProperties;
            if (real == null) return;
            Item.itemIcon = real.itemIcon; Item.grabSFX = real.grabSFX; Item.dropSFX = real.dropSFX; Item.pocketSFX = real.pocketSFX;
            // carried just like the real ones
            Item.positionOffset = real.positionOffset; Item.rotationOffset = real.rotationOffset; Item.weight = real.weight;
            Item.twoHanded = real.twoHanded; Item.twoHandedAnimation = real.twoHandedAnimation;
            Item.grabAnim = real.grabAnim; Item.grabAnimationTime = real.grabAnimationTime;
        }

        /// <summary>Host: make a body.</summary>
        public static CrewBody Spawn(Vector3 at, int seed, int value)
        {
            var go = Instantiate(Item.spawnPrefab, at + Vector3.up * 0.3f, Quaternion.Euler(0f, seed % 360, 0f), RoundManager.Instance.spawnedScrapContainer);
            var b = go.GetComponent<CrewBody>();
            b.seed = seed;
            b.fallTime = 0f;
            go.GetComponent<NetworkObject>().Spawn();
            b.SetScrapValue(value);
            return b;
        }

        // ---------------- saving ----------------
        public override int GetItemDataToSave() => seed;
        public override void LoadItemSaveData(int saveData) { seed = saveData; }

        // ---------------- look and pose ----------------
        public override void Start()
        {
            base.Start();
            Uncounted.Mark(this);
            if (!Net.IsHost) return;
            if (seed < 0) seed = Random.Range(0, Seeds);
            Look = Looks.Choose(seed);
            StartCoroutine(Settle());
        }

        public override void Update()
        {
            base.Update();
            if (Look != null || Net.IsHost || !IsSpawned || Time.time < askAgain) return;
            askAgain = Time.time + 2f; // until the host has it ready
            Net.Ask(NetworkObjectId);
        }

        /// <summary>Host: let the body fall, freeze it where it lands and tell everyone.</summary>
        IEnumerator Settle()
        {
            yield return new WaitForSeconds(1f); // the item itself has reached the floor
            if (!Build(physics: true)) yield break;
            var bodies = model.GetComponentsInChildren<Rigidbody>();
            for (float t = 0f; t < 4f && model != null; t += Time.deltaTime)
            {
                // it's still if every part has nearly stopped; give it at least a second
                if (t > 1f && bodies.All(b => b == null || b.velocity.sqrMagnitude < 0.0004f)) break;
                if (isHeld) break; // someone picked it up already
                yield return null;
            }
            if (this == null) yield break;
            if (model == null || parts.Any(p => p == null))
            {
                // something took it (or part of it) away while it fell: lay out a new one
                Plugin.Log.LogWarning($"A body (kind {Look.Kind}) disappeared while it fell; laid out a new one");
                if (!Build(physics: false)) yield break;
                Look.Pose = ReadPose();
                Net.SendLook(this);
                yield break;
            }
            if (isHeld || limp) // picked up before it settled: it settles when it's put down
            {
                Look.Pose = ReadPose();
                Net.SendLook(this);
                yield break;
            }
            Rest();
        }

        // ---------------- carrying ----------------
        public override void LateUpdate()
        {
            base.LateUpdate(); // puts the item in the player's hands
            if (model == null || holdBy == null) return;
            if (isHeld)
            {
                if (!limp) GoLimp();
                MatchHolder();
                // carried through a door (the game moves the player and the item a long way at once): the rest of the body comes
                // too, or its parts would stay behind, stretched across the gap
                var jump = transform.position - holdBy.transform.position;
                if (jump.sqrMagnitude > 9f
#if DEBUG
                    && !NoDoorFix
#endif
                    )
                {
                    model.transform.position += jump;
                    foreach (var r in model.GetComponentsInChildren<Rigidbody>(true)) if (!r.isKinematic) r.velocity = r.angularVelocity = Vector3.zero;
                }
                holdBy.position = transform.position; holdBy.rotation = transform.rotation;
                holdBy.transform.SetPositionAndRotation(transform.position, transform.rotation);
            }
            else if (limp && !dropping) StartCoroutine(Drop());
        }

        void GoLimp()
        {
            limp = true;
            MatchHolder();
            // bring the whole body along, so nothing stretches
            model.transform.position += transform.position - holdBy.transform.position;
            foreach (var r in model.GetComponentsInChildren<Rigidbody>(true))
            {
                r.isKinematic = r == holdBy;
                if (r.isKinematic) continue;
                r.velocity = r.angularVelocity = Vector3.zero;
                r.maxDepenetrationVelocity = 0.3f;
                r.WakeUp();
            }
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) c.enabled = true;
        }

        /// <summary>While it's limp it isn't inside its item (moving the item would throw it about), but it still travels
        /// with the ship.</summary>
        void MatchHolder()
        {
            var want = playerHeldBy != null && playerHeldBy.isInElevator ? StartOfRound.Instance.elevatorTransform : null;
            if (model.transform.parent != want) model.transform.SetParent(want, true);
        }

        /// <summary>Put down: it falls on each player's screen, then the host sends everyone where it came to rest.</summary>
        IEnumerator Drop()
        {
            dropping = true;
            bool onCounter = OnCounter();
            if (model.transform.parent != transform.parent) model.transform.SetParent(transform.parent, true);
            if (!onCounter)
            {
                holdBy.isKinematic = false;
                var bodies = model.GetComponentsInChildren<Rigidbody>();
                for (float t = 0f; t < 4f && model != null && !isHeld; t += Time.deltaTime)
                {
                    if (t > 1f && bodies.All(b => b == null || b.velocity.sqrMagnitude < 0.0004f)) break;
                    yield return null;
                }
            }
            dropping = false;
            if (this == null || model == null) yield break;
            if (isHeld) { limp = false; yield break; } // picked up again: LateUpdate takes hold of it
            limp = false;
            model.transform.SetParent(transform, true);
            Freeze();
            if (!Net.IsHost) yield break; // the host's pose is on its way
            if (onCounter || OnCounter()) LieFlat(); // it mustn't roll off the counter
            else Rest(carried: true);
        }

        /// <summary>On the Company's counter, waiting to be sold.</summary>
        internal bool OnCounter() => OnCounter(transform);

        internal static bool OnCounter(Transform item)
        {
            var desk = item.parent != null ? Desk() : null;
            return desk != null && desk.deskObjectsContainer != null && item.IsChildOf(desk.deskObjectsContainer.transform);
        }

        static DepositItemsDesk desk;
        static float deskLookedAt = -10f;

        /// <summary>The Company's counter, or null away from the Company. Once found it's kept until its scene goes; while
        /// there is none it's looked for at most once a second: each look searches the whole scene, and Raise.CanRise asks for
        /// every body every second while a mimic is about.</summary>
        static DepositItemsDesk Desk()
        {
            if (desk == null && Time.realtimeSinceStartup - deskLookedAt >= 1f)
            {
                deskLookedAt = Time.realtimeSinceStartup;
                desk = FindObjectOfType<DepositItemsDesk>();
            }
            return desk;
        }

        void LieFlat()
        {
            if (!Build(physics: false)) return;
            Look.Pose = ReadPose();
            Net.SendLook(this);
        }

        public override void OnDestroy()
        {
            if (model != null) Destroy(model); // it isn't inside the item while it's limp
            base.OnDestroy();
        }

        // ---------------- where it lies ----------------
        /// <summary>Host: it has stopped moving. Freeze it and tell everyone.</summary>
        void Rest(bool carried = false)
        {
            Freeze();
            MoveToBody();
            // fell out of the map, or somewhere odd: start again from the plain pose
            if ((parts[0].position - transform.position).sqrMagnitude > 9f)
            {
                Plugin.Log.LogWarning($"A body ended up {Vector3.Distance(parts[0].position, transform.position):0.0} m away {(carried ? "after being carried" : "as it landed")} (item at {transform.position}, body at {parts[0].position}); laid it flat instead");
                Build(physics: false);
            }
            Look.Pose = ReadPose();
            Net.SendLook(this);
        }

        /// <summary>Lying still, with its look and pose known.</summary>
        internal bool Settled => Look?.Pose != null && model != null && !limp && !dropping;

#if DEBUG
        /// <summary>For the self-test: switch off bringing the body along through doors, to show its check can fail.</summary>
        internal static bool NoDoorFix;

        /// <summary>For the self-test: is it hanging from your hands?</summary>
        internal bool HangingLimp => limp && holdBy != null && holdBy.isKinematic && parts.Any(p => p != null && p != holdBy.transform && !p.GetComponent<Rigidbody>().isKinematic);
#endif

        /// <summary>Other players: the host's look and pose arrived.</summary>
        public void Show(BodyLook look, float[] at)
        {
            if (at != null && at.Length == 3 && !isHeld) PlaceAt(new Vector3(at[0], at[1], at[2]));
            bool same = model != null && Look != null && Look.Seed == look.Seed && Look.Kind == look.Kind;
            Look = look;
            if (same && (isHeld || limp)) return; // being carried, or falling here: the pose comes when it's put down
            if (same)
            {
                model.transform.SetParent(transform, true);
                Freeze();
                ApplyPose(look.Pose);
            }
            else if (Build(physics: false)) ApplyPose(look.Pose);
        }

        /// <summary>Makes the model: a game body without anything that ties it to a player.</summary>
        bool Build(bool physics)
        {
            if (model != null) Destroy(model);
            model = null; parts = null; holdBy = null; limp = false;
            var kinds = StartOfRound.Instance?.playerRagdolls;
            if (kinds == null || kinds.Count == 0) { Plugin.Log.LogWarning("The game has no player bodies to copy"); return false; }
            var src = kinds[Mathf.Clamp(Look.Kind, 0, kinds.Count - 1)] ?? kinds[0];

            var info = src.GetComponent<DeadBodyInfo>();
            string holdName = info?.bodyParts != null && info.bodyParts.Length > 5 && info.bodyParts[5] != null ? info.bodyParts[5].name : "spine.002";

            // copied inside something switched off, so DeadBodyInfo never starts
            var off = new GameObject("CrewExpendable.Off"); off.SetActive(false);
            model = Instantiate(src, off.transform);
            model.name = "Body";
            foreach (var d in model.GetComponentsInChildren<DeadBodyInfo>(true)) DestroyImmediate(d);
            foreach (var t in model.GetComponentsInChildren<Transform>(true).ToList())
            {
                if (t == null || t == model.transform) continue;
                // its own scan label, map dot, teleport effects and sounds are for real players
                if (t.name == "ScanNode" || t.name == "MapDot" || t.name.StartsWith("Beam") || t.name == "BodyAudio" || t.name == "NightVisionRadar")
                    DestroyImmediate(t.gameObject);
                else t.gameObject.tag = "Untagged"; // "PlayerRagdoll" tags are how the game finds real ones
            }
            model.tag = "Untagged";
            Looks.Dress(model, Look);
            Cosmetics.Wear(model, Look.Cosmetics);

            parts = model.GetComponentsInChildren<Rigidbody>(true).Select(r => r.transform).ToArray();
            var all = model.GetComponentsInChildren<Rigidbody>(true);
            holdBy = all.FirstOrDefault(r => r.name == holdName) ?? all.FirstOrDefault();
            foreach (var r in model.GetComponentsInChildren<Rigidbody>(true)) r.isKinematic = !physics;
            if (!physics) foreach (var c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            else
            {
                // start standing a little off the floor, leaning a random way, and let go
                var rng = new System.Random(Look.Seed);
                model.transform.localRotation = Quaternion.identity;
                model.transform.position = transform.position + Vector3.up * 1.1f;
                model.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 80f - 40f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 80f - 40f);
            }
            model.transform.SetParent(transform, physics); // keeps its place in the world while it falls
            Destroy(off);
            if (!physics) { model.transform.localPosition = Vector3.up * 0.15f; model.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); }
            Looks.AddFlies(model, parts, Look.Flies);
            return true;
        }

        /// <summary>The middle of the body, between its chest and hips.</summary>
        internal Vector3 Middle => parts == null || parts.Length == 0 || parts[0] == null ? transform.position
            : parts.Length > 1 && parts[1] != null ? (parts[0].position + parts[1].position) / 2f : parts[0].position;

        /// <summary>Where each of its parts is now (nothing until it's been made).</summary>
        internal List<Vector3> PartPositions => parts == null ? new List<Vector3>() : parts.Where(p => p != null).Select(p => p.position).ToList();

        /// <summary>Host: it fell away from its item, so put the item (what you look at to pick it up) under it.</summary>
        void MoveToBody()
        {
            if (isHeld) return;
            var mid = Middle;
            if ((mid - transform.position).sqrMagnitude > 36f) return; // fell out of the map: dealt with next
            var at = model.transform.position; var turn = model.transform.rotation;
            var pose = parts.Select(p => (p.position, p.rotation)).ToArray();
            var floor = Physics.Raycast(mid + Vector3.up * 0.2f, Vector3.down, out var hit, 2f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)
                ? hit.point : new Vector3(mid.x, transform.position.y, mid.z);
            PlaceAt(transform.parent != null ? transform.parent.InverseTransformPoint(floor) : floor);
            // the body itself stays exactly where it is
            model.transform.SetPositionAndRotation(at, turn);
            for (int i = 0; i < parts.Length; i++) parts[i].SetPositionAndRotation(pose[i].position, pose[i].rotation);
        }

        /// <summary>Puts the item here (inside its parent), as if it had already landed.</summary>
        internal void PlaceAt(Vector3 local)
        {
            transform.localPosition = startFallingPosition = targetFloorPosition = local;
            fallTime = 1f; hasHitGround = true; reachedFloorTarget = true;
        }

        void Freeze()
        {
            foreach (var r in model.GetComponentsInChildren<Rigidbody>(true)) r.isKinematic = true;
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        }

        float[] ReadPose()
        {
            var inv = Quaternion.Inverse(transform.rotation);
            var p = new float[parts.Length * 7];
            for (int i = 0; i < parts.Length; i++)
            {
                var at = transform.InverseTransformPoint(parts[i].position); var q = inv * parts[i].rotation;
                p[i * 7] = at.x; p[i * 7 + 1] = at.y; p[i * 7 + 2] = at.z; p[i * 7 + 3] = q.x; p[i * 7 + 4] = q.y; p[i * 7 + 5] = q.z; p[i * 7 + 6] = q.w;
            }
            return p;
        }

        void ApplyPose(float[] p)
        {
            if (p == null || p.Length != parts.Length * 7) { Plugin.Log.LogWarning("A body's pose doesn't match this game's bodies; laid flat"); return; }
            for (int i = 0; i < parts.Length; i++) // parents come before their children
            {
                parts[i].position = transform.TransformPoint(new Vector3(p[i * 7], p[i * 7 + 1], p[i * 7 + 2]));
                parts[i].rotation = transform.rotation * new Quaternion(p[i * 7 + 3], p[i * 7 + 4], p[i * 7 + 5], p[i * 7 + 6]);
            }
        }
    }
}
