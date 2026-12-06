using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace CrewExpendable
{
    /// <summary>Crew Expendable: the bodies of earlier crews, and what they were carrying, on the moons.
    /// The host decides everything and tells the other players.</summary>
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency("ainavt.lc.lethalconfig", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("evaisa.lethallib")]
    [BepInDependency("me.swipez.melonloader.morecompany", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("nine78.suittailor", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("KawaiiBone.Remnants", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("qwbarch.Mirage", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("nine78.companyrnd", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "nine78.crewexpendable", Name = "Crew Expendable", Version = "0.2.0";
        internal static ManualLogSource Log;
        internal static Cfg C;

        void Awake()
        {
            Log = Logger;
            C = new Cfg(Config);
            LethalConfigSupport.TryRegister(Config, "Dead earlier crews, with their gear and letters, on the moons. Per-moon settings appear once a game has started.", Logger);
            CrewBody.Register();
            CrewNote.Register();
            var harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);
            RemnantsMod.Setup(harmony);
#if DEBUG // the self-test is only in Debug builds (tools/selftest.sh); release builds have no test code
            var runner = new UnityEngine.GameObject("CrewExpendable.Runner");
            DontDestroyOnLoad(runner);
            runner.hideFlags = UnityEngine.HideFlags.HideAndDontSave;
            SelfTest.Start(runner.AddComponent<Runner>()); // only with --ce-selftest
#endif
            Log.LogInfo($"{Name} {Version} loaded");
        }
    }
}
