using System;
using System.Collections.Generic;
using System.Linq;

namespace CrewExpendable
{
    /// <summary>The words in Resources/lore.json and how they're chosen. No game objects, so it can be tested outside the
    /// game (tools/table-test).</summary>
    internal class LoreText
    {
        // Filled from lore.json by Newtonsoft (properties, so the compiler knows they're set from outside).
        public class Note
        {
            public string Id { get; set; }
            public string Basis { get; set; }
            public string Text { get; set; }
            public string Moon { get; set; }
            public string Scrap { get; set; }
            public string Monster { get; set; }
            public string Body { get; set; }
            public int Rarity { get; set; } = 1;
        }
        public class Letter { public string Basis { get; set; } public string Text { get; set; } }
        public class LetterSet { public List<string> Plain = new List<string>(); public List<Letter> Lore = new List<Letter>(); }

        public List<Note> Notes = new List<Note>();
        public LetterSet Letters = new LetterSet();
        public List<string> Relations = new List<string>();
        public List<string> ScrapHints = new List<string>();                                       // {0} item, {1} where
        public Dictionary<string, List<string>> Warnings = new Dictionary<string, List<string>>(); // by the game's enemyName
        public List<string> AnyWarning = new List<string>();                                       // {0} its name

        /// <summary>What's true where a note was left.</summary>
        public class Place
        {
            public string Moon;
            public HashSet<string> Scrap = new HashSet<string>(), Monsters = new HashSet<string>();
            public bool Fresh;
        }

        public static bool Fits(Note n, Place p) =>
            (n.Moon == null || n.Moon == p.Moon) && (n.Scrap == null || p.Scrap.Contains(n.Scrap))
            && (n.Monster == null || p.Monsters.Contains(n.Monster)) && (n.Body != "fresh" || p.Fresh);

        /// <summary>A lore note that fits and hasn't been used. Rarity 1 is 6 times as likely as 3, and notes about this
        /// moon, its scrap or its monsters are twice as likely as ones that fit anywhere.</summary>
        public Note PickNote(Random rng, Place p, Func<string, bool> basis, HashSet<string> used)
        {
            var fits = Notes.Where(n => basis(n.Basis) && Fits(n, p)).ToList();
            var fresh = fits.Where(n => !used.Contains(n.Id)).ToList();
            if (fresh.Count == 0) { foreach (var n in fits) used.Remove(n.Id); fresh = fits; } // all read: start again
            int Weight(Note n) => (n.Rarity <= 1 ? 6 : n.Rarity == 2 ? 3 : 1) * (n.Moon != null || n.Scrap != null || n.Monster != null ? 2 : 1);
            int roll = fresh.Count == 0 ? 0 : rng.Next(fresh.Sum(Weight));
            foreach (var n in fresh) if ((roll -= Weight(n)) < 0) { used.Add(n.Id); return n; }
            return null;
        }

        /// <summary>A number for a note that stays the same if others are added or removed, for saving (never 0).</summary>
        public static int Key(string id)
        {
            uint h = 2166136261;
            foreach (char c in id) h = (h ^ c) * 16777619;
            return (int)(h & 0x7fffffff) | 1;
        }

        public Note ByKey(int key) => key == 0 ? null : Notes.FirstOrDefault(n => Key(n.Id) == key);

        public string Warning(Random rng, string enemyName) =>
            Warnings.TryGetValue(enemyName, out var w) && w.Count > 0 ? Any(rng, w) : string.Format(Any(rng, AnyWarning), enemyName);

        public string ScrapHint(Random rng, string item, string where) => string.Format(Any(rng, ScrapHints), item, where);

        /// <summary>Next-of-kin letters, all different while there are enough. loreChance is for each letter.</summary>
        public List<string> PickLetters(Random rng, int count, double loreChance, Func<string, bool> basis)
        {
            var plain = Shuffle(rng, Letters.Plain);
            var lore = Shuffle(rng, Letters.Lore.Where(l => basis(l.Basis)).Select(l => l.Text));
            var result = new List<string>();
            int p = 0, l2 = 0;
            for (int i = 0; i < count; i++)
            {
                bool useLore = rng.NextDouble() < loreChance && lore.Count > 0;
                if (!useLore && plain.Count == 0) break;
                var text = useLore ? lore[l2++ % lore.Count] : plain[p++ % plain.Count];
                result.Add(text + "\n\n- Their " + Any(rng, Relations));
            }
            return result;
        }

        /// <summary>Directions as you come in through the main entrance (metres).</summary>
        public static string Where(float ahead, float right, float up)
        {
            int Round(float v) => (int)Math.Round(Math.Abs(v) / 5f) * 5;
            var parts = new List<string>();
            if (Round(ahead) > 0) parts.Add($"{Round(ahead)} m {(ahead > 0 ? "ahead" : "back behind you")}");
            if (Round(right) > 0) parts.Add($"{Round(right)} m to the {(right > 0 ? "right" : "left")}");
            if (Math.Abs(up) >= 2.5f) parts.Add($"{Round(up)} m {(up > 0 ? "up" : "down")}");
            return parts.Count == 0 ? "it's right by the main entrance" : "coming in the main entrance, about " + string.Join(", ", parts);
        }

        static T Any<T>(Random rng, List<T> list) => list[rng.Next(list.Count)];

        static List<string> Shuffle(Random rng, IEnumerable<string> list) => list.Select(t => (t, rng.Next())).OrderBy(x => x.Item2).Select(x => x.t).ToList();
    }
}
