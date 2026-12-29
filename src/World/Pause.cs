using HarmonyLib;

namespace CoopTool
{
    static class Pause
    {
        internal static bool Connected;

        [HarmonyPatch(typeof(GameManager), nameof(GameManager.SetTimeScaleAndFlow))]
        [HarmonyPrefix]
        static void Pausing(string __0, ref float __1, ref bool __2)
        {
            if (!Connected || __0 != "Pause") return;
            __1 = 1f;
            __2 = true;
        }
    }
}
