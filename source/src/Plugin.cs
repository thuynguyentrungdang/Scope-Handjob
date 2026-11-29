using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace ScopeHandjob
{
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency("com.fika.core", BepInDependency.DependencyFlags.SoftDependency)] // loads after Fika, if there
    public sealed class Plugin : BaseUnityPlugin
    {
        // Public release "Scope Handjob": left hand only, no pose editor / tuning tools, the poses built in.
        public const string Guid = "scopehandjob.spt416";
        public const string Name = "Scope Handjob";
        public const string Version = "1.3.0";
        internal const string LogTag = "[ScopeHandjob]";

        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            Settings.Bind(Config);
            Settings.HardcoreMode.SettingChanged += (_, __) => HandDriver.OnZoomKeyStrokesChanged(); // ring scale on / off
            try
            {
                var harmony = new Harmony(Guid);
                Patches.Install(harmony);
#if FIKA
                if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.fika.core")) InstallFika(harmony);
#endif
                Log.LogInfo(LogTag + " " + Version + " ready, " + PoseStore.Count + " scope poses");
            }
            catch (Exception error)
            {
                Log.LogError(LogTag + " not active, a game method could not be hooked: " + error.Message);
            }
        }

#if FIKA
        // Own method, never inlined: Fika.Core is only loaded when this runs (Fika installed).
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void InstallFika(Harmony harmony)
        {
            try
            {
                FikaBridge.Install(harmony);
                Log.LogInfo(LogTag + " Fika found: other players see your hand, and you see theirs");
            }
            catch (Exception error)
            {
                Log.LogError(LogTag + " Fika sync not active, the hand stays local: " + error.Message);
            }
        }
#endif

        private void Start() // every plugin has loaded by now
        {
            Patches.InstallOverrides(); // e.g. Fika's SetScopeMode override, which sends the change to the other players
            Patches.InstallInteractionHolds(); // doors / switches / loot wait for the hand (EFT.Player and e.g. Fika's FikaPlayer)
            Settings.FindPipDisabler();
            Settings.FindDevBuild();
        }

        private void Update()
        {
            StanceSupport.Tick();
            HandDriver.RemoteWatchdog();
            ScopeScreens.Tick();
            HandDriver.TickHeldCommands(); // reload / check / door commands held until the hand was back
            HandDriver.TickQueue(); // left-hand queue shared with the other Handjob mods
            HandDriver.TickReleaseKey(); // Release Hand From Ring Key (double tap)
        }
    }
}
