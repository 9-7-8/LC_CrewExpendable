using System.Linq;
using UnityEngine;

namespace CrewExpendable
{
    /// <summary>Choosing what a body looks like (host) and putting it on (everyone).</summary>
    internal static class Looks
    {
        /// <summary>Host: the same seed always gives the same look, as long as the mods and settings stay the same.</summary>
        public static BodyLook Choose(int seed)
        {
            var rng = new System.Random(seed);
            var c = Plugin.C;
            var look = new BodyLook { Seed = seed };
            double flies = rng.NextDouble(), heavy = rng.NextDouble(), suit = rng.NextDouble(), kind = rng.NextDouble(), tailor = rng.NextDouble(), design = rng.NextDouble(), cosmetics = rng.NextDouble();
            look.Flies = flies >= c.FliesChance.Value ? 0 : heavy < c.HeavyFliesChance.Value ? 2 : 1;

            var banned = GearTable.Names(c.BannedSuits.Value);
            // the Tailored Suit shows each player's own design, so a body wears a design instead
            if (Tailor.Available) banned.Add(GearTable.Norm(Tailor.SuitName));
            var suits = (StartOfRound.Instance.unlockablesList?.unlockables ?? new System.Collections.Generic.List<UnlockableItem>())
                .Where(u => u != null && u.suitMaterial != null && !banned.Contains(GearTable.Norm(u.unlockableName))
                    && (c.ModelReplacerSuits.Value || !ModelReplacers.Replaces(u.unlockableName))
                    && (c.LockedSuits.Value || u.alreadyUnlocked || u.hasBeenUnlockedByPlayer))
                .Select(u => u.unlockableName).Distinct().OrderBy(n => n, System.StringComparer.Ordinal).ToList();
            if (suits.Count > 0) look.Suit = suits[(int)(suit * suits.Count)];

            if (tailor < c.TailorChance.Value)
            {
                var designs = Tailor.Designs(c.SavedSuits.Value);
                if (designs.Length > 0) look.Tailor = designs[(int)(design * designs.Length)];
            }

            var kinds = StartOfRound.Instance.playerRagdolls;
            var unusual = Unusual();
            int chosen = GearTable.KindInSeed(seed); // when it was placed, to suit its moon
            look.Kind = chosen == 0 || unusual.Contains(chosen) ? chosen
                : unusual.Count == 0 || kind < c.PlainChance.Value ? 0
                : unusual[(int)((kind - c.PlainChance.Value) / (1.0 - c.PlainChance.Value) * unusual.Count)];
            if (cosmetics < c.CosmeticsChance.Value) look.Cosmetics = Cosmetics.Choose(rng, c.MaxCosmetics.Value, !Headless(kinds[look.Kind]));
            return look;
        }

        /// <summary>The kinds of body that can be used besides the plain one. The rest (such as loose pieces) can't look
        /// like one of you.</summary>
        public static System.Collections.Generic.List<int> Unusual()
        {
            var kinds = StartOfRound.Instance.playerRagdolls;
            return !Plugin.C.Variants.Value ? new System.Collections.Generic.List<int>()
                : Enumerable.Range(1, System.Math.Max(0, kinds.Count - 1)).Where(i => Whole(kinds[i])).ToList();
        }

        /// <summary>No head where a head should be, so a hat would float.</summary>
        public static bool Headless(GameObject kind) =>
            kind != null && (kind.name.Contains("Head") || kind.name.Contains("Spring") || kind.GetComponent<DeadBodyInfo>()?.detachedHead == true);

        /// <summary>Can a mimic raise it? It needs a head and a whole body, and to show its suit: a raised one always does.</summary>
        public static bool CanRise(int kind)
        {
            var kinds = StartOfRound.Instance.playerRagdolls;
            var k = kind >= 0 && kind < kinds.Count ? kinds[kind] : null;
            return k != null && (Plugin.C.RaiseAnyBody.Value || !Headless(k) && !k.name.Contains("Slice") && k.GetComponent<DeadBodyInfo>()?.setMaterialToPlayerSuit != false);
        }

        /// <summary>Has the same joints as the plain body, and isn't already wearing a mask (that would give away a mimic).</summary>
        static bool Whole(GameObject kind) =>
            kind != null && kind.GetComponent<DeadBodyInfo>() != null // one is only loose pieces, not a body
            && !kind.name.Contains("Mask") && kind.GetComponentInChildren<SkinnedMeshRenderer>(true) != null
            && kind.GetComponentsInChildren<Rigidbody>(true).Length >= 8;

        /// <summary>Puts the suit (or Suit Tailor design) on, on the kinds of body that show the player's own suit (the burnt one, for example, doesn't).</summary>
        public static void Dress(GameObject model, BodyLook look)
        {
            var kinds = StartOfRound.Instance.playerRagdolls;
            var info = kinds[Mathf.Clamp(look.Kind, 0, kinds.Count - 1)]?.GetComponent<DeadBodyInfo>();
            if (info != null && !info.setMaterialToPlayerSuit) return;
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (skin != null) Paint(skin, look);
        }

        /// <summary>Puts a body's suit or design on one model.</summary>
        public static void Paint(Renderer skin, BodyLook look)
        {
            var suit = StartOfRound.Instance.unlockablesList.unlockables.FirstOrDefault(u => u != null && u.suitMaterial != null && u.unlockableName == look.Suit);
            if (suit != null) skin.sharedMaterial = suit.suitMaterial; // otherwise (a suit this player doesn't have) the usual one
            Tailor.Paint(skin, look.Tailor); // if it can't be painted here, the suit above stays
        }

        /// <summary>The game's own fly effects, from the item that has them.</summary>
        public static void AddFlies(GameObject model, Transform[] parts, int amount)
        {
            if (amount <= 0) return;
            var src = StartOfRound.Instance.allItemsList.itemsList.Select(i => i?.spawnPrefab?.GetComponent<RandomFlyParticle>()).FirstOrDefault(f => f != null);
            var prefab = src == null ? null : amount >= 2 && src.badFlyPrefab != null ? src.badFlyPrefab : src.flyPrefab;
            if (prefab == null) { Plugin.Log.LogWarning("No fly effect found in this version of the game"); return; }
            var on = parts != null && parts.Length > 0 ? parts[0] : model.transform;
            var flies = Object.Instantiate(prefab, on.position, Quaternion.identity, on);
            flies.name = "Flies";
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            foreach (var ps in flies.GetComponentsInChildren<ParticleSystem>(true))
            {
                var shape = ps.shape;
                // the heavier effect crawls over its item's mesh, so it needs the body's instead
                if (skin != null && shape.shapeType == ParticleSystemShapeType.MeshRenderer)
                { shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer; shape.skinnedMeshRenderer = skin; }
            }
            var audio = flies.GetComponentInChildren<AudioSource>();
            if (audio != null) { audio.pitch = Random.Range(0.9f, 1.5f); audio.volume = Random.Range(0.5f, 1f); audio.Play(); }
        }
    }
}
