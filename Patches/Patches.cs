using HarmonyLib;
using UnityEngine;

namespace CyclopsNearFieldSonar
{
    [HarmonyPatch(typeof(SubRoot))]
    public static class SubRootPatcher
    {
        [HarmonyPostfix, HarmonyPatch("Start")]
        static void Start_Postfix(SubRoot __instance)
        {
            if (!__instance.isCyclops || __instance.gameObject.name != "Cyclops-MainPrefab(Clone)")
                return;

            __instance.gameObject.EnsureComponent<CyclopsNearFieldSonar.NearFieldSonarController>();
        }
    }

    [HarmonyPatch(typeof(CyclopsSonarButton))]
    public static class CyclopsSonarButtonPatcher
    {
        // Při zapnutí sonaru
        [HarmonyPostfix, HarmonyPatch("TurnOnSonar")]
        static void TurnOnSonar_Postfix(CyclopsSonarButton __instance)
        {
            var sub = __instance.subRoot;
            if (!sub || !sub.isCyclops)
                return;

            var ctrl = sub.GetComponent<NearFieldSonarController>();
            if (ctrl != null)
                ctrl.SetSonarBoost(true);
        }

        // Při vypnutí sonaru
        [HarmonyPostfix, HarmonyPatch("TurnOffSonar")]
        static void TurnOffSonar_Postfix(CyclopsSonarButton __instance)
        {
            var sub = __instance.subRoot;
            if (!sub || !sub.isCyclops)
                return;

            var ctrl = sub.GetComponent<NearFieldSonarController>();
            if (ctrl != null)
                ctrl.SetSonarBoost(false);
        }
    }
}
