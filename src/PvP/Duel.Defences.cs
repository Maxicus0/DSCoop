using System;
using UnityEngine;

namespace CoopTool
{
    // A duel hit takes health directly, past the game's damage routine (PlayerMovement.TakeDamage).
    // The characters' own defences live in that routine, so they are asked here, in its order.
    static partial class Duel
    {
        // Asked even during invincibility, as the game does.
        static bool Countered()
        {
            try
            {
                var info = new PlayerTakeDamageInfo(1);
                var brawler = UnityEngine.Object.FindObjectOfType<NSP.FighterScript>();
                if (brawler != null && brawler.TryAbsorbDamageByArmageddonBarrier(info)) return true;
                // A counter also fills the Mercenary's fury.
                var mercenary = UnityEngine.Object.FindObjectOfType<MercenaryScript>();
                if (mercenary != null && mercenary.TryCounter(info)) return true;
                var dash = UnityEngine.Object.FindObjectOfType<P11DashManager>();
                var guard = UnityEngine.Object.FindObjectOfType<P11GuardManager>();
                if (dash != null && guard != null && dash.CheckParrying())
                {
                    guard.DoParrying();
                    return true;
                }
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Duel, counter or parry: " + e); }
            return false;
        }

        // Asked only when the hit would otherwise land.
        static bool Shielded()
        {
            try
            {
                var shield = UnityEngine.Object.FindObjectOfType<NSP.P16BloodShieldManager>();
                if (shield != null && shield.IsShieldActive)
                {
                    shield.ConsumeShieldAndStartCooldown();
                    return true;
                }
                var slime = UnityEngine.Object.FindObjectOfType<NSP.SlimeScript>();
                if (slime != null && slime.TryNullifyChargingDamage()) return true;
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Duel, shield: " + e); }
            return false;
        }
    }
}
