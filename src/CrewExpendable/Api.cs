using System;
using System.Collections.Generic;
using System.Linq;

namespace CrewExpendable
{
    /// <summary>
    /// Crew Expendable's public API: other mods change how often each piece of gear is found by the bodies.
    /// <para>
    /// Every body draws its gear from one table. Each item has tickets (cheaper gear has more), and a multiplier
    /// changes an item's tickets: 2 makes it twice as likely as before against the rest, 0 leaves it out. It changes the
    /// mix, not how many pieces there are. A weight can be for a whole category ("weapons", "flashlights") or for one item
    /// by its name ("Shovel"). Weights from different mods, and an item's category and item weights, multiply together.
    /// Setting the same owner and name again replaces that weight. Changes apply from the next landing. Only the host's
    /// weights matter (the host places the gear), so call it on every game; calling it before the game has loaded is fine.
    /// </para>
    /// <para>
    /// Names are matched without case, spaces or punctuation, and a trailing "s" is ignored ("Walkie-talkies" =
    /// "walkie talkie"). Built-in categories: weapons, flashlights, walkietalkies, battery (anything with a battery). Ammo is never found on its
    /// own (each shotgun comes with its shells), so it has no category and its weight doesn't matter.
    /// Every item is also in a category named after each of its item classes, so a modded type such as "JetpackItem" or
    /// "Shovel" (which the stop and yield signs share) works too, and mods can put items in their own categories with
    /// <see cref="AddToCategory"/>.
    /// </para>
    /// <example><code>
    /// // soft dependency: only when Crew Expendable is installed
    /// CrewExpendable.Api.SetCategoryWeight("MyMod", CrewExpendable.Api.Weapons, 3f);
    /// CrewExpendable.Api.SetItemWeight("MyMod", "Jetpack", 0f);
    /// </code></example>
    /// </summary>
    public static class Api
    {
        public const string Weapons = "weapons", Flashlights = "flashlights", WalkieTalkies = "walkietalkies", Battery = "battery";

        /// <summary>The built-in category names.</summary>
        public static IReadOnlyList<string> BuiltInCategories => new[] { Weapons, Flashlights, WalkieTalkies, Battery };

        static readonly Dictionary<(string owner, string key), float> categoryWeights = new Dictionary<(string, string), float>();
        static readonly Dictionary<(string owner, string key), float> itemWeights = new Dictionary<(string, string), float>();
        static readonly Dictionary<string, HashSet<string>> extraCategories = new Dictionary<string, HashSet<string>>();
        static readonly object gate = new object();

        /// <summary>Multiplies the chance of every item in this category. owner: your mod's name or GUID (so your weights can be
        /// changed or cleared without touching another mod's). multiplier: 1 = no change, 0 = never found; at most 10000.</summary>
        public static void SetCategoryWeight(string owner, string category, float multiplier) => Set(categoryWeights, owner, category, multiplier);

        /// <summary>Multiplies the chance of one item, by its name (Item.itemName, as the scan shows it).</summary>
        public static void SetItemWeight(string owner, string itemName, float multiplier) => Set(itemWeights, owner, itemName, multiplier);

        /// <summary>Removes every weight this owner set.</summary>
        public static void ClearWeights(string owner)
        {
            var o = Key(owner);
            lock (gate)
            {
                foreach (var k in categoryWeights.Keys.Where(k => k.owner == o).ToList()) categoryWeights.Remove(k);
                foreach (var k in itemWeights.Keys.Where(k => k.owner == o).ToList()) itemWeights.Remove(k);
            }
        }

        /// <summary>Puts an item (by name) into a category, for example a modded weapon the built-in check doesn't see as one.</summary>
        public static void AddToCategory(string category, string itemName)
        {
            string c = Key(category), n = Key(itemName);
            if (c == "" || n == "") throw new ArgumentException("category and itemName can't be empty");
            lock (gate) { if (!extraCategories.TryGetValue(n, out var set)) extraCategories[n] = set = new HashSet<string>(); set.Add(c); }
        }

        /// <summary>The categories an item is in (tidied names), or none if no item by that name can be found by bodies right now
        /// (the gear list is made when the ship lands, on the host).</summary>
        public static IReadOnlyList<string> CategoriesOf(string itemName) =>
            GearSpawner.Chosen.TryGetValue(GearTable.Norm(itemName), out var item) && item != null ? Categories(item).OrderBy(c => c).ToList() : new List<string>();

        /// <summary>The multiplier an item gets from every mod's weights together (1 if none).</summary>
        public static float WeightOf(string itemName) =>
            GearSpawner.Chosen.TryGetValue(GearTable.Norm(itemName), out var item) && item != null ? WeightOf(item) : Weight(Key(itemName), new HashSet<string>());

        /// <summary>Each item's share of the draws in the newest gear table (0 to 1; they add up to 1), or empty before the
        /// first landing on the host. Handy for tuning: "how often is a piece of gear a weapon?"</summary>
        public static IReadOnlyDictionary<string, double> Chances() => GearSpawner.Last?.Chances() ?? new Dictionary<string, double>();

        // ---- inside ----

        static void Set(Dictionary<(string, string), float> d, string owner, string name, float multiplier)
        {
            string o = Key(owner), n = Key(name);
            if (o == "" || n == "") throw new ArgumentException("owner and name can't be empty");
            if (float.IsNaN(multiplier) || multiplier < 0f) throw new ArgumentOutOfRangeException(nameof(multiplier), "0 or more");
            lock (gate) d[(o, n)] = Math.Min(multiplier, 1e4f);
            Plugin.Log.LogInfo($"{owner}: {name} found x{multiplier:0.##} (from the next landing)");
        }

        /// <summary>Norm, and without a trailing "s".</summary>
        internal static string Key(string s)
        {
            var n = GearTable.Norm(s);
            return n.Length > 1 && n.EndsWith("s") ? n.Substring(0, n.Length - 1) : n;
        }

        internal static float WeightOf(Item item) => Weight(Key(item.itemName), Categories(item));

        static float Weight(string itemKey, HashSet<string> categories)
        {
            double w = 1.0;
            lock (gate)
            {
                foreach (var kv in itemWeights) if (kv.Key.key == itemKey) w *= kv.Value;
                if (extraCategories.TryGetValue(itemKey, out var extra)) categories.UnionWith(extra);
                foreach (var kv in categoryWeights) if (categories.Contains(kv.Key.key)) w *= kv.Value;
            }
            return (float)Math.Min(w, 1e4);
        }

        /// <summary>An item's categories (as keys): the built-in ones it matches and each of its item classes.</summary>
        internal static HashSet<string> Categories(Item item)
        {
            var set = new HashSet<string>();
            var g = item.spawnPrefab != null ? item.spawnPrefab.GetComponent<GrabbableObject>() : null;
            if (!(g is GunAmmo) && item.isDefensiveWeapon || g is Shovel || g is KnifeItem || g is ShotgunItem || g is PatcherTool || g is StunGrenadeItem) set.Add(Key(Weapons));
            if (g is FlashlightItem) set.Add(Key(Flashlights));
            if (g is WalkieTalkie) set.Add(Key(WalkieTalkies));
            if (item.requiresBattery) set.Add(Key(Battery));
            for (var t = g?.GetType(); t != null && t != typeof(GrabbableObject) && t != typeof(PhysicsProp); t = t.BaseType) set.Add(Key(t.Name));
            lock (gate) if (extraCategories.TryGetValue(Key(item.itemName), out var extra)) set.UnionWith(extra);
            return set;
        }
    }
}
