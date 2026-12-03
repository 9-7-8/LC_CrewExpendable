using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx.Bootstrap;
using HarmonyLib;
using MoreCompany;
using MoreCompany.Cosmetics;
using UnityEngine;

namespace CrewExpendable
{
    /// <summary>Suit Tailor's designs, if it's installed (0.2.1 or later, which lets other mods use them). Found by name, so
    /// it isn't needed.</summary>
    internal static class Tailor
    {
        const string Id = "nine78.suittailor";
        static bool looked;
        static Func<bool, string[]> designs;
        static Func<Renderer, string, bool> paint;
        public static string SuitName { get; private set; }
        public static bool Available { get { Find(); return paint != null; } }

        static void Find()
        {
            if (looked) return;
            looked = true;
            if (!Chainloader.PluginInfos.TryGetValue(Id, out var info)) return;
            try
            {
                var api = info.Instance.GetType().Assembly.GetType("SuitTailor.Api");
                if (api == null) { Plugin.Log.LogInfo($"Suit Tailor {info.Metadata.Version} is too old to share its suits; bodies need 0.2.1 or later for them"); return; }
                designs = (Func<bool, string[]>)AccessTools.Method(api, "GetDesigns").CreateDelegate(typeof(Func<bool, string[]>));
                SuitName = (string)AccessTools.Field(api, "SuitName").GetRawConstantValue();
                paint = (Func<Renderer, string, bool>)AccessTools.Method(api, "Paint").CreateDelegate(typeof(Func<Renderer, string, bool>));
                Plugin.Log.LogInfo($"Using Suit Tailor {info.Metadata.Version}'s suits on bodies");
            }
            catch (Exception e) { designs = null; paint = null; Plugin.Log.LogWarning($"Couldn't use Suit Tailor's suits: {e.Message}"); }
        }

        /// <summary>The host's presets, and their saved suits if those are on.</summary>
        public static string[] Designs(bool saved)
        {
            if (!Available) return new string[0];
            try { return designs(saved) ?? new string[0]; }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't get Suit Tailor's suits: {e.Message}"); return new string[0]; }
        }

        public static bool Paint(Renderer r, string code)
        {
            if (!Available || string.IsNullOrEmpty(code)) return false;
            try { return paint(r, code); }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't paint a Suit Tailor suit: {e.Message}"); return false; }
        }
    }

    /// <summary>With Mirage installed, its mimic code comes first unless the settings under Mirage say otherwise: raised
    /// bodies get the look, voice and player it chooses, its limit on mimics counts, and letters never change how often
    /// mimics spawn. Nothing here patches it, and the only thing it's asked to do is stop a raised body's voice.</summary>
    internal static class Mirage
    {
        static bool Present => Chainloader.PluginInfos.ContainsKey("qwbarch.Mirage");
#if DEBUG
        /// <summary>For the self-test: act as if it's installed.</summary>
        internal static bool Pretend;
        public static bool Installed => Pretend || Present;
        static bool WarnIfMissing => Present && !Pretend; // a pretend Mirage has none of its parts
#else
        public static bool Installed => Present;
        static bool WarnIfMissing => Present;
#endif
        /// <summary>Does Mirage decide how raised bodies look?</summary>
        public static bool DecidesLook => Installed && Plugin.C.MirageLook.Value == LookFrom.Mirage;
        public static bool LimitsRaising => Installed && Plugin.C.MirageLimit.Value;
        public static bool PicksMimics => Installed && !Plugin.C.MirageLetters.Value;

        /// <summary>The part of Mirage that copies a player, on this mimic.</summary>
        internal static Component Copier(MaskedPlayerEnemy m) =>
            m.GetComponents<Component>().FirstOrDefault(x => x != null && x.GetType().Name == "MimicPlayer" && (x.GetType().FullName ?? "").StartsWith("Mirage."));

        /// <summary>Host: stop this mimic talking, with Mirage's own way to stop copying a player. It tells everyone, and
        /// the mimic's look stays.</summary>
        public static void Silence(MaskedPlayerEnemy m)
        {
            var copier = Copier(m);
            var stop = copier?.GetType().GetMethod("ResetMimicPlayer", Type.EmptyTypes);
            if (stop == null) { if (WarnIfMissing) Plugin.Log.LogWarning("Couldn't find how to stop Mirage's voice on a raised body"); return; }
            try { stop.Invoke(copier, null); }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't stop Mirage's voice on a raised body: {(e.InnerException ?? e).Message}"); }
        }

        /// <summary>Is this the same kind of monster? Mirage puts its own copy of the mimic's type (with its own limit) in
        /// each moon's list, but mimics themselves keep the original, so the types can't be compared directly.</summary>
        public static bool SameKind(EnemyType a, EnemyType b) =>
            a != null && b != null && (a == b || a.enemyPrefab != null && a.enemyPrefab == b.enemyPrefab);

        /// <summary>The most mimics Mirage allows: from the type in the moons' lists, not the one mimics have.</summary>
        public static int Limit(EnemyType mimic)
        {
            var here = StartOfRound.Instance.currentLevel;
            var entry = new[] { here }.Concat(StartOfRound.Instance.levels).Where(l => l?.Enemies != null)
                .SelectMany(l => l.Enemies).FirstOrDefault(e => SameKind(e?.enemyType, mimic));
            return (entry?.enemyType ?? mimic).MaxCount;
        }
    }

    /// <summary>Company R&D's carried gear, if it's installed (0.5.2 or later, which lets other mods ask). It isn't sold in
    /// the normal store, so it has to be asked for. Found by name, so it isn't needed.</summary>
    internal static class CompanyRnDMod
    {
        const string Id = "nine78.companyrnd";
        static bool looked;
        static Func<bool, string[]> carried;
        static Func<string, int> price;
        static Func<string, bool> hasCharge;
        public static bool Available { get { Find(); return hasCharge != null; } }

        static void Find()
        {
            if (looked) return;
            looked = true;
            if (!Chainloader.PluginInfos.TryGetValue(Id, out var info)) return;
            try
            {
                var api = info.Instance.GetType().Assembly.GetType("CompanyRnD.Api");
                if (api == null) { Plugin.Log.LogInfo($"Company R&D {info.Metadata.Version} is too old to share its gear; 0.5.2 or later is needed to find it by bodies"); return; }
                carried = (Func<bool, string[]>)AccessTools.Method(api, "GetCarriedGear").CreateDelegate(typeof(Func<bool, string[]>));
                price = (Func<string, int>)AccessTools.Method(api, "GetPrice").CreateDelegate(typeof(Func<string, int>));
                hasCharge = (Func<string, bool>)AccessTools.Method(api, "HasCharge").CreateDelegate(typeof(Func<string, bool>));
                Plugin.Log.LogInfo($"Using Company R&D {info.Metadata.Version}'s gear");
            }
            catch (Exception e) { carried = null; price = null; hasCharge = null; Plugin.Log.LogWarning($"Couldn't use Company R&D's gear: {e.Message}"); }
        }

        /// <summary>Host: the gear that can be found, and what it costs, by item name.</summary>
        public static Dictionary<string, int> Gear()
        {
            var gear = new Dictionary<string, int>();
            if (Plugin.C.RnDGear.Value == RnDGear.None || !Available) return gear;
            try { foreach (var n in carried(Plugin.C.RnDGear.Value == RnDGear.All)) gear[n] = price(n); }
            catch (Exception e) { gear.Clear(); Plugin.Log.LogWarning($"Couldn't get Company R&D's gear: {e.Message}"); }
            return gear;
        }

        /// <summary>Is this item's battery real charge? (Most of Company R&D's gear shows its cooldown there instead.)</summary>
        public static bool HasCharge(string item)
        {
            if (!Available) return true;
            try { return hasCharge(item); }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't ask Company R&D about {item}: {e.Message}"); return true; }
        }
    }

    /// <summary>MoreCompany's cosmetics, if it's installed. Everything that mentions its types is in Inner, which only
    /// loads when it's there.</summary>
    internal static class Cosmetics
    {
        public static bool Available => Chainloader.PluginInfos.ContainsKey("me.swipez.melonloader.morecompany");

        /// <summary>Host: cosmetics for one body, at most one for each part of it.</summary>
        public static List<string> Choose(System.Random rng, int max, bool hats = true)
        {
            if (!Available || max <= 0) return new List<string>();
            try { return Inner.Choose(rng, max, hats); }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't choose MoreCompany cosmetics: {e.Message}"); return new List<string>(); }
        }

        /// <summary>Everyone: put them on. Any this player doesn't have are left out.</summary>
        public static void Wear(GameObject body, List<string> ids)
        {
            if (!Available || ids == null || ids.Count == 0) return;
            try { Inner.Wear(body, ids); }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't put MoreCompany cosmetics on a body: {e.Message}"); }
        }

        /// <summary>Everyone: make a raised body's mimic wear exactly these. Does nothing if it already does.</summary>
        public static void WearMimic(MaskedPlayerEnemy mimic, List<string> ids)
        {
            if (!Available || mimic == null) return;
            try { Inner.WearMimic(mimic, ids ?? new List<string>()); }
            catch (Exception e) { Plugin.Log.LogWarning($"Couldn't put MoreCompany cosmetics on a raised body: {e.Message}"); }
        }

#if DEBUG
        /// <summary>For the self-test: how many cosmetics there are, and how many this body is wearing (and showing).</summary>
        public static int Count() => Available ? Inner.Count() : 0;
        public static int Colliders(GameObject body) => Available && body != null ? Inner.Colliders(body) : 0;
        public static int Hats(GameObject body) => Available && body != null ? Inner.Hats(body) : 0;
        public static int Worn(GameObject body, bool showing) => Available && body != null ? Inner.Worn(body, showing) : 0;
#endif

        static class Inner
        {
#if DEBUG // the self-test's counts
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Count() => CosmeticRegistry.cosmeticInstances.Count;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Colliders(GameObject body) =>
                body.GetComponentInChildren<CosmeticApplication>(true)?.spawnedCosmetics.Where(c => c != null).Sum(c => c.GetComponentsInChildren<Collider>(true).Length) ?? 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Hats(GameObject body) =>
                body.GetComponentInChildren<CosmeticApplication>(true)?.spawnedCosmetics.Count(c => c != null && c.cosmeticType == CosmeticType.HAT) ?? 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Worn(GameObject body, bool showing)
            {
                var app = body.GetComponentInChildren<CosmeticApplication>(true);
                return app == null ? 0 : app.spawnedCosmetics.Count(c => c != null && (!showing || c.gameObject.activeInHierarchy));
            }
#endif

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static List<string> Choose(System.Random rng, int max, bool hats)
            {
                var off = new HashSet<string>((MainClass.disabledCosmetics?.Value ?? "").Split(',').Select(s => s.Trim()).Where(s => s != ""));
                var byPart = CosmeticRegistry.cosmeticInstances.Where(c => c.Value != null && !off.Contains(c.Key) && (hats || c.Value.cosmeticType != CosmeticType.HAT))
                    .GroupBy(c => c.Value.cosmeticType).OrderBy(g => (int)g.Key)
                    .Select(g => g.Select(c => c.Key).OrderBy(k => k, StringComparer.Ordinal).ToList()).ToList();
                var ids = new List<string>();
                for (int n = 1 + rng.Next(max); n > 0 && byPart.Count > 0; n--)
                {
                    int part = rng.Next(byPart.Count);
                    ids.Add(byPart[part][rng.Next(byPart[part].Count)]);
                    byPart.RemoveAt(part);
                }
                return ids;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Wear(GameObject body, List<string> ids)
            {
                // the same steps MoreCompany uses for a player's body, including its size change. Its own setting for
                // cosmetics on dead bodies still decides whether they show.
                var app = body.GetComponent<CosmeticApplication>() ?? body.AddComponent<CosmeticApplication>();
                app.parentType = ParentType.DeadBody;
                app.ClearCosmetics();
                foreach (var id in ids) if (CosmeticRegistry.cosmeticInstances.ContainsKey(id)) app.ApplyCosmetic(id, false);
                // just for show: some have shapes the game can't simulate on a falling body, and bodies turn theirs on and off
                foreach (var c in app.spawnedCosmetics.Where(c => c != null).SelectMany(c => c.GetComponentsInChildren<Collider>(true))) UnityEngine.Object.DestroyImmediate(c);
                foreach (var c in app.spawnedCosmetics) if (c != null) c.transform.localScale *= CosmeticRegistry.COSMETIC_PLAYER_SCALE_MULT;
                app.UpdateAllCosmeticVisibilities(false);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void WearMimic(MaskedPlayerEnemy mimic, List<string> ids)
            {
                // where MoreCompany puts a mimic's cosmetics itself, so there's only ever one set
                var rig = mimic.transform.Find("ScavengerModel")?.Find("metarig");
                if (rig == null) return;
                var want = ids.Where(CosmeticRegistry.cosmeticInstances.ContainsKey).ToList();
                var app = rig.GetComponent<CosmeticApplication>();
                if (app == null && want.Count == 0 || app != null && app.spawnedCosmeticsIds.SequenceEqual(want)) return;
                if (app == null) app = rig.gameObject.AddComponent<CosmeticApplication>();
                app.parentType = ParentType.MaskedEnemy;
                app.ClearCosmetics();
                foreach (var id in want) app.ApplyCosmetic(id, false);
                foreach (var c in app.spawnedCosmetics) if (c != null) c.transform.localScale *= CosmeticRegistry.COSMETIC_PLAYER_SCALE_MULT;
                app.UpdateAllCosmeticVisibilities(false);
                // so they're shown and hidden along with the rest of it, as MoreCompany does
                mimic.skinnedMeshRenderers = mimic.GetComponentsInChildren<SkinnedMeshRenderer>();
                mimic.meshRenderers = mimic.GetComponentsInChildren<MeshRenderer>();
            }
        }
    }
}
