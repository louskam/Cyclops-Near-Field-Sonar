using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Nautilus.Handlers;
using Nautilus.Options;
using System.Reflection;

namespace CyclopsNearFieldSonar
{
    [BepInPlugin(GUID, ModName, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string GUID = "com.louskam.CyclopsNearFieldSonar";
        public const string ModName = "Cyclops Near Field Sonar";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static Harmony Harmony;
        internal static Options Config;

        private void Awake()
        {
            Log = Logger;
            Harmony = new Harmony(GUID);

            Config = OptionsPanelHandler.RegisterModOptions<CyclopsNearFieldSonar.Options>();

            // Nejodolnější varianta: patchni všechno z téhle DLL
            Harmony.PatchAll(Assembly.GetExecutingAssembly());

            Logger.LogInfo($"{ModName} {Version} initialized");
        }

        private void OnDestroy()
        {
            try { Harmony?.UnpatchSelf(); } catch { /* ignore */ }
        }
    }
}
