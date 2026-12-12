using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CrewExpendable
{
    /// <summary>The draws: plain numbers and names, no game objects, so they can be tested outside the game
    /// (tools/table-test).</summary>
    internal class GearTable
    {
        public class Row { public string Name; public float Price; public float Weight = 1f; public int Tickets; }
        public readonly List<Row> Rows;
        public readonly long Total;

        /// <summary>weight: each item's multiplier from other mods (Api); 0 leaves it out. None: all 1.</summary>
        public GearTable(IEnumerable<(string name, float price)> items, float scale, Func<string, float> weight = null)
        {
            Rows = items.Where(i => i.price > 0f && Norm(i.name) != "").GroupBy(i => Norm(i.name)).Select(g => g.First())
                .OrderBy(i => i.name, StringComparer.OrdinalIgnoreCase)
                .Select(i => { float w = weight == null ? 1f : weight(i.name); return new Row { Name = i.name, Price = i.price, Weight = w, Tickets = TicketsFor(i.price, scale, w) }; })
                .Where(r => r.Tickets > 0).ToList();
            Total = Rows.Sum(r => (long)r.Tickets);
        }

        /// <summary>scale / price, rounded down, and at least 1; times the weight (rounded, at least 1), or 0 when the weight is 0
        /// or less (left out).</summary>
        public static int TicketsFor(float price, float scale, float weight = 1f)
        {
            if (!(weight > 0f)) return 0;
            double t = Math.Max(1.0, Math.Floor((double)scale / price));
            return (int)Math.Max(1.0, Math.Min(1e6, Math.Round(t * Math.Min(weight, 1e4f))));
        }

        /// <summary>Each item's share of the draws (0 to 1).</summary>
        public Dictionary<string, double> Chances() => Rows.ToDictionary(r => r.Name, r => Total > 0 ? r.Tickets / (double)Total : 0.0);

        /// <summary>Draws one, or null if there's nothing to draw. "allowed" leaves out items that have reached their limit.</summary>
        public string Draw(Random rng, Func<string, bool> allowed = null)
        {
            var rows = allowed == null ? Rows : Rows.Where(r => allowed(r.Name)).ToList();
            long total = rows.Sum(r => (long)r.Tickets);
            if (total <= 0) return null;
            long ticket = (long)(rng.NextDouble() * total);
            foreach (var r in rows) if ((ticket -= r.Tickets) < 0) return r.Name;
            return rows[rows.Count - 1].Name;
        }

        /// <summary>How many pieces of gear a body has. chances: of 1, 2, 3... pieces. distance: 0 (entrance) to 1 (furthest).</summary>
        public static int Pieces(Random rng, float[] chances, float distance, float bonus)
        {
            double k = 1.0 - bonus + 2.0 * bonus * Clamp01(distance);
            double sum = chances.Sum(c => (double)c) * k;
            if (sum > 1.0) k /= sum; // together they can't be more than certain
            double roll = rng.NextDouble();
            for (int i = 0; i < chances.Length; i++) if ((roll -= chances[i] * k) < 0) return i + 1;
            return 0;
        }

        public static float Charge(Random rng, float max, float farShare, float distance) =>
            (float)rng.NextDouble() * max * (1f + (farShare - 1f) * Clamp01(distance));

        /// <summary>How many bodies an interior of this size gets.</summary>
        public static int Bodies(Random rng, int size, int small, int large, int max, float curve, float spread, float amount = 1f)
        {
            if (max <= 0 || amount <= 0f) return 0;
            float t = large <= small ? (size >= large ? 1f : 0f) : Clamp01((size - small) / (float)(large - small));
            double middle = Math.Min(max, Math.Pow(t, curve) * max * amount), off = (rng.NextDouble() * 2.0 - 1.0) * spread * max;
            return Math.Max(0, Math.Min(max, (int)Math.Round(middle + off)));
        }

        /// <summary>How many steps above the safest risk level (D) this is. Anything else, such as a modded moon's own
        /// label, counts as 0.</summary>
        public static int RiskStep(string risk)
        {
            int i = Array.IndexOf(new[] { "D", "C", "B", "A", "S", "S+", "S++", "S+++" }, (risk ?? "").Trim().ToUpperInvariant());
            return Math.Max(0, i);
        }

        /// <summary>A moon's name without anything the config file can't have in a setting's name.</summary>
        public static string SettingName(string moon) =>
            new string((moon ?? "").Where(ch => !char.IsControl(ch) && "=\"'[]\\".IndexOf(ch) < 0).ToArray()).Trim();

        /// <summary>Reads "Girl=HeadBurst; Spring=Spring", tidied with Norm. The same name can be there more than once.</summary>
        public static List<(string key, string value)> ReadPairs(string list) =>
            (list ?? "").Split(';').Select(p => p.Split('=')).Where(p => p.Length == 2)
                .Select(p => (key: Norm(p[0]), value: Norm(p[1]))).Where(p => p.key != "" && p.value != "").ToList();

        /// <summary>The kind of body: plain (0) this often, otherwise one of these by weight.</summary>
        public static int PickKind(Random rng, double plain, List<(int kind, double weight)> kinds)
        {
            bool isPlain = rng.NextDouble() < plain;
            double roll = rng.NextDouble() * kinds.Sum(k => k.weight);
            if (isPlain) return 0;
            foreach (var k in kinds) if ((roll -= k.weight) < 0) return k.kind;
            return 0; // none, or they all have no weight
        }

        // A saved body is one number, which also has its kind: that depends on the moon it was found on, and it may be loaded
        // at another. The top 4 bits are the kind + 1 (0: not chosen), and the other 27 choose the rest of its look.
        const int SeedBits = 27;
        public static int SeedWithKind(int seed, int kind) => (seed & ((1 << SeedBits) - 1)) | (kind >= 0 && kind < 15 ? kind + 1 : 0) << SeedBits;
        public static int KindInSeed(int seed) => (seed >> SeedBits & 15) - 1;

        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        public static string Norm(string s) => new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        public static HashSet<string> Names(string list) => new HashSet<string>((list ?? "").Split(';').Select(Norm).Where(n => n != ""));

        /// <summary>Reads "Ammo=60; Jetpack=1500". Anything that can't be read is skipped.</summary>
        public static Dictionary<string, float> ReadPrices(string list)
        {
            var d = new Dictionary<string, float>();
            foreach (var part in (list ?? "").Split(';'))
            {
                int at = part.LastIndexOf('=');
                if (at > 0 && float.TryParse(part.Substring(at + 1).Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) && v > 0f)
                    d[Norm(part.Substring(0, at))] = v;
            }
            return d;
        }
    }
}
