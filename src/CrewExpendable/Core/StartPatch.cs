using HarmonyLib;

namespace CrewExpendable
{
    /// <summary>The lobby has loaded (every client): set up the messages, borrow the game's item looks, start watching for
    /// raising, read the letter log and add the per-moon settings.</summary>
    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.Start))]
    internal static class StartPatch
    {
        static void Postfix() { Net.Init(); CrewBody.Borrow(); CrewNote.Borrow(); StartOfRound.Instance.StartCoroutine(Raise.Watch()); LetterLog.Begin(); Moons.AddSettings(); }
    }
}
