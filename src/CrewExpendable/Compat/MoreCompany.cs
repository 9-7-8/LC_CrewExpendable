using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx.Bootstrap;
using MoreCompany;
using MoreCompany.Cosmetics;
using UnityEngine;

namespace CrewExpendable
{
    /// <summary>MoreCompany's cosmetics, if it's installed. Everything that mentions its types is in Inner, which only
    /// loads when it's there.</summary>
    internal static class Cosmetics
    {
        internal const string Id = "me.swipez.melonloader.morecompany";
        public static bool Available => Chainloader.PluginInfos.ContainsKey(Id);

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
                // the body is built inside a switched-off object, so Unity hasn't run Awake yet, and Awake is what finds the
                // bones; without them MoreCompany logs "Failed to find transform of type" for every cosmetic
                if (app.head == null) app.Awake();
                app.ClearCosmetics();
                foreach (var id in ids) if (CosmeticRegistry.cosmeticInstances.ContainsKey(id)) app.ApplyCosmetic(id, false);
                // just for show: some have shapes the game can't simulate on a falling body, and bodies turn theirs on and off
                foreach (var c in app.spawnedCosmetics.Where(c => c != null).SelectMany(c => c.GetComponentsInChildren<Collider>(true))) UnityEngine.Object.DestroyImmediate(c);
                // they're on its bones now, before the body collects its parts: physics of their own would make them parts too
                foreach (var j in app.spawnedCosmetics.Where(c => c != null).SelectMany(c => c.GetComponentsInChildren<Joint>(true))) UnityEngine.Object.DestroyImmediate(j);
                foreach (var r in app.spawnedCosmetics.Where(c => c != null).SelectMany(c => c.GetComponentsInChildren<Rigidbody>(true))) UnityEngine.Object.DestroyImmediate(r);
                foreach (var c in app.spawnedCosmetics) if (c != null) c.transform.localScale *= CosmeticRegistry.COSMETIC_PLAYER_SCALE_MULT;
                app.UpdateAllCosmeticVisibilities(false);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void WearMimic(MaskedPlayerEnemy mimic, List<string> ids)
            {
                // where MoreCompany puts a mimic's cosmetics itself, so there's only ever one set
                var rig = mimic.transform.Find("ScavengerModel")?.Find("metarig");
                if (rig == null) return;
                var app = rig.GetComponent<CosmeticApplication>();
                if (Wears(app, ids)) return;   // asked four times a second for every raised body: nothing is made to find that out
                var want = ids.Where(CosmeticRegistry.cosmeticInstances.ContainsKey).ToList();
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

            /// <summary>Is it already wearing exactly those of <paramref name="ids"/> that MoreCompany knows, in that order?
            /// Nothing to wear and nothing worn counts.</summary>
            static bool Wears(CosmeticApplication app, List<string> ids)
            {
                var worn = app != null ? app.spawnedCosmeticsIds : null;
                int n = 0;
                foreach (var id in ids)
                {
                    if (!CosmeticRegistry.cosmeticInstances.ContainsKey(id)) continue;
                    if (worn == null || n >= worn.Count || worn[n] != id) return false;
                    n++;
                }
                return worn == null || n == worn.Count;
            }
        }
    }
}
