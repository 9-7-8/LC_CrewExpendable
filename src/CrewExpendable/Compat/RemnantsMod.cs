using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace CrewExpendable
{
    /// <summary>Remnants (KawaiiBone.Remnants), if it's installed too. The settings under Remnants choose which mod's
    /// bodies and gear are used, and whether our letters and mimics work with its bodies. Everything is found by name, so it
    /// isn't needed. Its own settings still decide how it places things; this only skips its steps, or asks it for a body.</summary>
    internal static class RemnantsMod
    {
        internal const string Id = "KawaiiBone.Remnants";
        static Type bodyType;               // what every body of its has, whether it can be picked up or not
        static MethodInfo placeGear, placeBodies, suitOf;
        static FieldInfo instance, bodySpawner;

        public static bool Installed { get; private set; }

        /// <summary>The host's choices.</summary>
        public static Parts Parts => new Parts(Installed, Plugin.C.RemnantsBodies.Value, Plugin.C.RemnantsGear.Value);

        public static void Setup(Harmony harmony)
        {
            if (!Chainloader.PluginInfos.TryGetValue(Id, out var info) || info.Instance == null) return;
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            try
            {
                var asm = info.Instance.GetType().Assembly;
                bodyType = asm.GetType("Remnants.Behaviours.BodySuitBehaviour", true);
                suitOf = bodyType.GetProperty("saveSuitIndex", all)?.GetGetMethod(true);
                placeGear = asm.GetType("Remnants.Behaviours.SpawnRemnantItemsBehaviour", true).GetMethod("SpawnRemnantItems", all, null, new[] { typeof(RoundManager) }, null);
                placeBodies = asm.GetType("Remnants.Behaviours.SpawnBodiesBehaviour", true).GetMethod("SpawnBodiesOnPositions", all, null, new[] { typeof(List<Vector3>), typeof(bool) }, null);
                instance = info.Instance.GetType().GetField("Instance", all);
                bodySpawner = info.Instance.GetType().GetField("SpawningBodyBeh", all);
                if (suitOf == null || placeGear == null || placeBodies == null || instance == null || bodySpawner == null) throw new MissingMemberException("some of what it needs isn't there");
                harmony.Patch(placeGear, prefix: new HarmonyMethod(typeof(RemnantsMod), nameof(GearPrefix)));
                harmony.Patch(placeBodies, prefix: new HarmonyMethod(typeof(RemnantsMod), nameof(BodiesPrefix)));
                Installed = true;
                Plugin.Log.LogInfo($"Remnants {info.Metadata.Version} found: using the settings under Remnants (bodies: {Plugin.C.RemnantsBodies.Value}, gear: {Plugin.C.RemnantsGear.Value})");
            }
            catch (Exception e)
            {
                Installed = false;
                harmony.Unpatch(placeGear, HarmonyPatchType.Prefix, harmony.Id);
                harmony.Unpatch(placeBodies, HarmonyPatchType.Prefix, harmony.Id);
                Plugin.Log.LogWarning($"This version of Remnants ({info.Metadata.Version}) is different from the one these settings were made for (1.4.4), so they do nothing and both mods run as usual: {e.Message}");
            }
        }

        static bool GearPrefix(object __instance)
        {
            if (!Installed || Parts.TheirGear) return true;
            // it would put bodies where it last put gear, so clear those places
            (__instance.GetType().GetProperty("BodySpawnPositions")?.GetValue(__instance) as List<Vector3>)?.Clear();
            return false;
        }

        static bool BodiesPrefix() => !Installed || Parts.TheirBodies;

        /// <summary>Host: have Remnants put one of its bodies at each of these places.</summary>
        public static void Place(List<Vector3> at)
        {
            if (!Installed || at.Count == 0) return;
            try { placeBodies.Invoke(bodySpawner.GetValue(instance.GetValue(null)), new object[] { at, true }); }
            catch (Exception e) { Plugin.Log.LogWarning($"Remnants couldn't place its bodies: {(e.InnerException ?? e).Message}"); }
        }

        // ---------------- its bodies ----------------
        public static bool IsBody(Component c) => Installed && c != null && c.GetComponent(bodyType) != null;

        /// <summary>Every body of its there is now.</summary>
        public static List<NetworkBehaviour> Bodies() => !Installed ? new List<NetworkBehaviour>()
            : UnityEngine.Object.FindObjectsOfType(bodyType).OfType<NetworkBehaviour>().Where(b => b != null && b.IsSpawned).ToList();

        /// <summary>Is it lying on the moon, not carried or in the ship?</summary>
        public static bool OnMoon(NetworkBehaviour b)
        {
            var g = b.GetComponent<GrabbableObject>();
            return g == null || !g.isHeld && !g.isInShipRoom && !g.isInElevator;
        }

        /// <summary>Can a mimic raise it? Its plain bodies can; the head burst, coil-head and webbed ones only with
        /// RaiseDamagedBodies.</summary>
        public static bool CanRise(NetworkBehaviour b)
        {
            if (b == null || !b.IsSpawned || !Plugin.C.RemnantsRaise.Value) return false;
            var g = b.GetComponent<GrabbableObject>();
            return (g == null || !g.isHeld && !g.isHeldByEnemy && !CrewBody.OnCounter(g.transform) && (Plugin.C.RaiseInShip.Value || !(g.isInShipRoom || g.isInElevator)))
                && (Plugin.C.RaiseAnyBody.Value || b.name.Contains("DefaultBody"));
        }

        /// <summary>The look to give one when it's raised: its suit.</summary>
        public static BodyLook LookOf(NetworkBehaviour b)
        {
            int i = (int)suitOf.Invoke(b, null);
            var all = StartOfRound.Instance.unlockablesList.unlockables;
            return new BodyLook { Suit = i >= 0 && i < all.Count ? all[i].unlockableName : null };
        }

#if DEBUG
        // ---------------- for the self-test ----------------
        internal static void TheirGearStep() =>
            placeGear.Invoke(instance.FieldType.GetField("SpawnRemnantItemsBeh").GetValue(instance.GetValue(null)), new object[] { RoundManager.Instance });
#endif
    }
}
