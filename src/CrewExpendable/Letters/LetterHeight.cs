using HarmonyLib;
using UnityEngine;

namespace CrewExpendable
{
    /// <summary>The game adds 4 cm when a player drops an item (GetItemFloorPosition), but not when one falls after it spawns
    /// (FallToGround), so letters get it here. Otherwise they'd be under the floor.</summary>
    [HarmonyPatch(typeof(GrabbableObject), nameof(GrabbableObject.FallToGround))]
    internal static class LetterHeight
    {
        static void Postfix(GrabbableObject __instance, bool justSpawned)
        {
            // when it has just spawned, the game only waits here, then calls this again
            if (justSpawned || !(__instance is CrewNote)) return;
            // the game's own ray (and the same layers): with no floor under it, it stays where it is
            if (!Physics.Raycast(__instance.transform.position, Vector3.down, 80f, 268437760)) return;
            var parent = __instance.transform.parent;
            __instance.targetFloorPosition += parent != null ? parent.InverseTransformVector(Vector3.up * 0.04f) : Vector3.up * 0.04f;
        }
    }
}
