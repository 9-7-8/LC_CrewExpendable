using System;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace CrewExpendable
{
    /// <summary>Company R&D's carried gear, if it's installed (0.5.2 or later, which lets other mods ask). It isn't sold in
    /// the normal store, so it has to be asked for. Found by name, so it isn't needed.</summary>
    internal static class CompanyRnDMod
    {
        internal const string Id = "nine78.companyrnd";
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
}
