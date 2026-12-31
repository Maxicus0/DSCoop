using HarmonyLib;
using UnityEngine;

namespace CoopTool
{
    // The Gunslinger's mortar turrets aim only at monsters. In a duel they are given a target without a body,
    // placed where the opponent stands.
    static partial class Duel
    {
        static MonsterSkillTarget aim;

        // The opponent's feet and middle, while there is an opponent to aim at.
        static (Vector2 Feet, Vector2 Middle)? mark;

        [HarmonyPatch(typeof(MonsterSearcher), "GetClosestMonster")]
        [HarmonyPostfix]
        static void Aim(MonsterSearcher __instance, ref MonsterSkillTarget __result)
        {
            if (__result != null || rules.Now != DuelRules.Phase.Duelling || mark is not { } at ||
                __instance.GetComponentInParent<NSP.GunslingerLv30MortarTurret>() == null) return;
            foreach (var reach in __instance.GetComponents<Collider2D>())
            {
                if (!reach.enabled || !reach.OverlapPoint(at.Middle)) continue;
                if (aim == null) aim = new GameObject("CoopDuelAim").AddComponent<MonsterSkillTarget>();
                // Moved only when a turret takes aim: the shell lands there and can be dodged.
                aim.transform.position = at.Feet;
                __result = aim;
                return;
            }
        }
    }
}
