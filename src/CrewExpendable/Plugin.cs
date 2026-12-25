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
        public const string Guid = "nine78.crewexpendable", Name = "Crew Expendable", Version = "0.3.2";
        internal static ManualLogSource Log;
        internal static Cfg C;

        void Awake()
        {
            Log = Logger;
            Config.SaveOnConfigSet = false;   // the settings file is written once, not once for each of them
            C = new Cfg(Config);
            Config.Save();
            Config.SaveOnConfigSet = true;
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
            var r = runner.AddComponent<Runner>();
            SelfTest.Start(r);   // only with --ce-selftest
            SelfTest.StartMp(r); // only with --ce-mp-notes (two-player letters check)
#endif
            Log.LogInfo($"{Name} {Version} loaded");
        }
    }
}
