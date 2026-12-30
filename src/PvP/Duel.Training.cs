using System;
using HarmonyLib;
using UnityEngine;
using PracticeManager = NSP.PracticeManager;

namespace CoopTool
{
    static partial class Duel
    {
        [HarmonyPatch(typeof(PracticeManager), "TogglePracticeInventoryFromInput")]
        [HarmonyPrefix]
        static bool Menu(ref bool __result)
        {
            if (rules.Now != DuelRules.Phase.Duelling) return true;
            __result = true;
            return false;
        }

        static void Hold()
        {
            var room = PracticeManager.Instance;
            var player = PlayerMovement.Instance;
            if (room == null || player == null) return;
            room.TryClosePracticeUIFromBack();
            if (GameManager.Instance.nowChar != fighter)
            {
                rules.Stop(link.Me);
                SideLog.Add("Duel ended: the character changed", 4);
                return;
            }
            if (Time.unscaledTime < report) return;
            report = Time.unscaledTime + 0.05f;
            if (dashView == null) dashView = UnityEngine.Object.FindObjectOfType<CoolTimeDisplayDash>();
            if (skillView == null) skillView = UnityEngine.Object.FindObjectOfType<CoolTimeDisplayWeaponSkill>();
            bool again = Time.unscaledTime >= repeat;
            if (again)
            {
                repeat = Time.unscaledTime + 0.5f;
                outgoing = (byte)GameManager.Instance.nowCharWeaponID;
                Send(Loadout, (byte)fighter);
            }
            Report(DashState, Gauge.Of(dashView), ref sentDash, again);
            Report(SkillState, Gauge.Of(skillView), ref sentSkill, again);
            outgoing = 0;
        }

        static void Report(byte kind, Gauge now, ref Gauge sent, bool again)
        {
            if (!again && now.Count == sent.Count && now.Fill == sent.Fill) return;
            sent = now;
            outgoing = now.Fill;
            Send(kind, now.Count);
        }

        static void Separate()
        {
            var player = PlayerMovement.Instance;
            if (player == null) return;
            float apart = Plugin.DuelDistance.Value;
            float left = FreeRun(Vector2.left, apart), right = FreeRun(Vector2.right, apart);
            float toLeft = Mathf.Min(left, apart / 2);
            float toRight = Mathf.Min(right, apart - toLeft);
            toLeft = Mathf.Min(left, apart - toRight);
            start = entry + new Vector2(link.Me < rules.Other ? -toLeft : toRight, 0);
            placeUntil = Time.unscaledTime + 0.2f;
        }

        static float FreeRun(Vector2 direction, float most)
        {
            foreach (var hit in Physics2D.RaycastAll(entry + new Vector2(0, 0.5f), direction, most))
                if (hit.collider != null && !hit.collider.isTrigger && hit.collider.CompareTag("Ground"))
                    return Mathf.Max(0, hit.distance - 0.5f);
            return most;
        }

        [HarmonyPatch(typeof(PracticeManager), "ChangeCharacterLevel")]
        [HarmonyPrefix]
        static bool Levelling() => Unlocked();

        [HarmonyPatch(typeof(PracticeManager), "EquipPracticeNode")]
        [HarmonyPrefix]
        static bool Equipping() => Unlocked();

        [HarmonyPatch(typeof(PracticeManager), "ChangeCharacter")]
        [HarmonyPrefix]
        static bool Switching() => Unlocked();

        [HarmonyPatch(typeof(NSP.PracticeNodeList), "SetLv30Point")]
        [HarmonyPrefix]
        static bool Pointing() => Unlocked();

        static bool Unlocked()
        {
            if (equalizing || preparing > 0 || rules.Now != DuelRules.Phase.Duelling) return true;
            SideLog.Add("Locked during a duel", 2);
            return false;
        }

        static void SetLevel(NSP.PracticeManager room, int step)
        {
            equalizing = true;
            try { room.ChangeCharacterLevel(step); }
            finally { equalizing = false; }
        }

        static void Equalize()
        {
            var room = PracticeManager.Instance;
            if (room == null) return;
            room.TryResolvePracticeUI();
            if (levelBefore == 0) levelBefore = GameManager.Instance.nowCharLv;
            SetLevel(room, 1000);
            var character = GameManager.Instance.nowChar;
            if (room.AreAllFirstNodesEquipped(character)) return;
            equalizing = true;
            try { room.EquipPracticeNode(character, 110); }
            finally { equalizing = false; }
        }

        static void RestoreLevel()
        {
            if (levelBefore == 0 || fallen) return;
            var room = PracticeManager.Instance;
            if (room != null) SetLevel(room, levelBefore - GameManager.Instance.nowCharLv);
            levelBefore = 0;
        }

        static void RestoreMenu()
        {
            if (hiddenMenu == null || fallen) return;
            var menu = hiddenMenu;
            hiddenMenu = null;
            try
            {
                menu.gameObject.SetActive(true);
                menu.ClearUI();
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Duel, showing the training menu again: " + e); }
        }

        static void ClearDummies()
        {
            var room = PracticeManager.Instance;
            if (room == null) return;
            if (room.scarecrow1Count > 0) room.SetScarecrow1Count(-room.scarecrow1Count);
            if (room.scarecrow2Count > 0) room.SetScarecrow2Count(-room.scarecrow2Count);
        }
    }
}
