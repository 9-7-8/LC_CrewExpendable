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
        public class Row { public string Name; public float Price; public int Tickets; }
        public readonly List<Row> Rows;
        public readonly long Total;

        public GearTable(IEnumerable<(string name, float price)> items, float scale)
        {
            Rows = items.Where(i => i.price > 0f && Norm(i.name) != "").GroupBy(i => Norm(i.name)).Select(g => g.First())
                .OrderBy(i => i.name, StringComparer.OrdinalIgnoreCase)
                .Select(i => new Row { Name = i.name, Price = i.price, Tickets = TicketsFor(i.price, scale) }).ToList();
            Total = Rows.Sum(r => (long)r.Tickets);
        }

        /// <summary>scale / price, rounded down, and at least 1.</summary>
        public static int TicketsFor(float price, float scale) => (int)Math.Max(1.0, Math.Min(1e6, Math.Floor((double)scale / price)));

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
        public static int Bodies(Random rng, int size, int small, int large, int max, float curve, float spread)
        {
            if (max <= 0) return 0;
            float t = large <= small ? (size >= large ? 1f : 0f) : Clamp01((size - small) / (float)(large - small));
            double middle = Math.Pow(t, curve) * max, off = (rng.NextDouble() * 2.0 - 1.0) * spread * max;
            return Math.Max(0, Math.Min(max, (int)Math.Round(middle + off)));
        }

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
