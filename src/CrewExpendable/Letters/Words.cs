using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrewExpendable
{
    /// <summary>Host: writes the notes and letters. A note is written the first time someone reads it, so what it says is
    /// true then, and it stays the same afterwards.</summary>
    internal static class Words
    {
        static LoreText text;
        internal static readonly System.Random Rng = new System.Random();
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

        internal static bool Allowed(string basis)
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
                if (Rng.NextDouble() < Plugin.C.WarningChance.Value) hint = Warnings.Warn();
                hint = hint ?? ScrapHint() ?? Warnings.Warn();
                if (hint != null) parts.Add(hint);
            }
            LoreText.Note lore = null;
            if (key != 0) lore = Text.ByKey(key); // from a save
            else if (!old && (parts.Count == 0 || Rng.NextDouble() < Plugin.C.LoreNoteChance.Value)) lore = Text.PickNote(Rng, Here(fresh), Allowed, used);
            if (lore != null && Allowed(lore.Basis)) { parts.Add(lore.Text); key = LoreText.Key(lore.Id); }
            if (parts.Count == 0) parts.Add("(The rest is too smudged to read.)");
            return string.Join("\n\n", parts);
        }

        static LoreText.Place Here(bool fresh)
        {
            var level = StartOfRound.Instance.currentLevel;
            return new LoreText.Place
            {
                Moon = level.sceneName,
                Fresh = fresh,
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

        /// <summary>The apparatus (LungProp), or a modded one named like it ("Apparatus", or "Apparatice" as some mods call it).</summary>
        internal static bool IsApparatus(GrabbableObject g)
        {
            if (g is LungProp) return true;
            var name = g.itemProperties != null ? g.itemProperties.itemName ?? "" : "";
            return name.IndexOf("apparatus", System.StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("apparatice", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static string ScrapHint()
        {
            // the apparatus is nearly always the most valuable, and everyone knows where it is: skip it and any modded copy (the user, 2026-12-05)
            var best = Inside().Where(g => !IsApparatus(g)).OrderByDescending(g => g.scrapValue).FirstOrDefault();
            if (best == null) return null;
            var door = Object.FindObjectsOfType<EntranceTeleport>().FirstOrDefault(d => d != null && !d.isEntranceToBuilding && d.entranceId == 0);
            if (door == null) return null;
            // the way players face when they come in
            var at = door.entrancePoint != null ? door.entrancePoint : door.transform;
            var off = Quaternion.Inverse(Quaternion.Euler(0f, at.eulerAngles.y, 0f)) * (best.transform.position - at.position);
            return Text.ScrapHint(Rng, best.itemProperties.itemName, LoreText.Where(off.z, off.x, off.y));
        }
    }
}
