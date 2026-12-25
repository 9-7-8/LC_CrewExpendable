using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;

namespace CrewExpendable
{
    /// <summary>Suits that ModelReplacementAPI (meow.ModelReplacementAPI) turns into a different 3D model. A body is always the
    /// game's own body, so on one of these suits it would show only the suit's flat texture, not its model. Found by name, so
    /// ModelReplacementAPI isn't needed: without it, no suit counts as one.</summary>
    internal static class ModelReplacers
    {
        const string Id = "meow.ModelReplacementAPI";
        static FieldInfo registered;   // its private Dictionary<string, Type>: suit name (lower case, no spaces) to model
        static bool looked, warned;

        /// <summary>Is this suit one that ModelReplacementAPI replaces with another model?</summary>
        public static bool Replaces(string suitName)
        {
            var names = Names();
            return names != null && suitName != null && names.Contains(suitName.ToLowerInvariant().Replace(" ", ""));
        }

        /// <summary>For the self-test: what was found.</summary>
        internal static string State()
        {
            var d = Names();
            Chainloader.PluginInfos.TryGetValue(Id, out var info);
            return $"plugin {(info == null ? "missing" : info.Instance == null ? "no instance" : info.Instance.GetType().FullName)}, field {(registered == null ? "missing" : "found")}, names: {(d == null ? "none" : string.Join(", ", d.Keys.Cast<object>()))}";
        }

        /// <summary>Its suit names (keys, the way it stores them) to models; null without ModelReplacementAPI.</summary>
        static IDictionary Names()
        {
            if (!looked)
            {
                looked = true;
                // its plugin object can be gone by now (Instance is null), so its class is found by name (TypeFinder: not
                // AccessTools.TypeByName, whose walk over every loaded type froze the first landing for a moment)
                bool installed = Chainloader.PluginInfos.ContainsKey(Id);
                if (installed)
                    registered = TypeFinder.Find("ModelReplacement.ModelReplacementAPI")?.GetField("RegisteredModelReplacements", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (registered == null && installed)
                    Plugin.Log.LogWarning("ModelReplacementAPI is installed, but its list of suits wasn't found: bodies can wear any suit");
            }
            try { return (registered?.GetValue(null) as IDictionary); }
            catch (Exception e)
            {
                if (!warned) { warned = true; Plugin.Log.LogWarning("Couldn't read ModelReplacementAPI's suits: " + e.Message); }
                return null;
            }
        }
    }
}
