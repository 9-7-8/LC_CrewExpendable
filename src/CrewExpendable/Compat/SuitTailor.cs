using System;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace CrewExpendable
{
    /// <summary>Suit Tailor's designs, if it's installed (0.2.1 or later, which lets other mods use them). Found by name, so
    /// it isn't needed.</summary>
    internal static class Tailor
    {
        internal const string Id = "nine78.suittailor";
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
}
