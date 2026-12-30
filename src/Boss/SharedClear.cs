using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Counts = Il2CppSystem.Collections.Generic.Dictionary<string, int>;
using Heroes = Il2CppSystem.Collections.Generic.List<CharacterProgress>;

namespace CoopTool
{
    static class SharedClear
    {
        static readonly (string Type, string[] Methods)[] Blocked =
        {
            ("CharacterProgress", new[] { "SetBossStatus" }),
            ("UnlockManager", new[] { "SaveBossRushData", "SaveBossRushFinalTrialUniqueRuneGachaCouponRewardClaimed",
                "UnlockCheckAndSet", "KillChapBoss", "KillMiddleBoss", "PoisonKillBossCountUp", "AddCountSkill110",
                "AddCountArtifact290", "AddCountArtifact299", "AddCountArtifact315", "AddCountArtifact331", "AddCountArtifact358" }),
            ("Monster", new[] { "AddBossRushSoloRuneDrops", "AddBossRushTrialRuneDrop" }),
            ("ClearScreen", new[] { "GetClearReward", "GetHuntingEventReward", "SettleChallengeBossRushEvent2606RewardOnly",
                "GrantChallengeRuneRewardIfNeeded", "GrantBossRushRuneRewardIfNeeded" }),
            ("LogManager", new[] { "SendBossKillLog", "SendBattleLogToPlayFab", "RecordBossEncounter", "RecordMonsterKill" }),
            ("CharacterMiniPassService", new[] { "RecordBossKill", "RecordMonsterKill" }),
            ("QuestManager", new[] { "AddScore2611MissionProgress", "CompleteBossSettlementPassMission",
                "DailyKillChapterBoss", "DailyKillMiddleBoss", "DropBossRushEvent2606ChecklistReward",
                "DropBossRushFinalTrialUniqueRuneGachaCouponReward", "NotifyBossRushEvent2606BossKill",
                "NotifyBossRushTrialClear", "NotifyBossRushSoloClear", "PassWeeklyKillChapterBoss", "PassWeeklyKillMonster",
                "SetAccountKillBossCount", "SetAccountKillMonsterCount", "UpdateDailyMissionProgress",
                "UpdateKillChapMidPeriodEvent", "UpdateKillTempelCMPeriodEvent", "UpdateMissionProgress",
                "UpdatePermanentMissionProgress", "WeeklyKillBoss", "WeeklyKillMiddleBoss", "WeeklyKillMonster" }),
        };

        static readonly string[] QuestPrefixes =
            { "EventKill", "EventEquip", "EventTrashBagKill", "EventHeadbandKill", "NewHero_Clear" };

        const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        static readonly Queue<(MethodInfo Method, HarmonyMethod First, HarmonyMethod Last)> waiting = new();
        static HarmonyLib.Harmony patcher;
        static float resumeAt;
        static int count;

        internal static bool Ready => waiting.Count == 0;

        internal static void Step(int work, bool rest)
        {
            if (Ready || (rest && UnityEngine.Time.realtimeSinceStartup < resumeAt)) return;
            var spent = System.Diagnostics.Stopwatch.StartNew();
            do Next(); while (!Ready && spent.ElapsedMilliseconds < work);
            resumeAt = UnityEngine.Time.realtimeSinceStartup + spent.ElapsedMilliseconds / 1000f;
        }

        internal static void Finish()
        {
            while (!Ready) Next();
        }

        static void Next()
        {
            var (method, first, last) = waiting.Dequeue();
            try { patcher.Patch(method, prefix: first, finalizer: last); count++; }
            catch (Exception e)
            {
                Plugin.Broken($"{nameof(SharedClear)} {method.DeclaringType.Name}.{method.Name}", e);
            }
            if (Ready) Plugin.Logger.LogInfo($"Shared clears: {count} methods watched");
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            patcher = harmony;
            var game = typeof(Monster).Assembly;
            var skip = new HarmonyMethod(typeof(SharedClear), nameof(Solo));
            var missing = new List<string>();

            void Patch(MethodInfo method, HarmonyMethod first, HarmonyMethod last = null) =>
                waiting.Enqueue((method, first, last));

            foreach (var (name, methods) in Blocked)
            {
                var type = game.GetType("NSP." + name) ?? game.GetType(name);
                var all = type?.GetMethods(Declared) ?? Array.Empty<MethodInfo>();
                foreach (var wanted in methods)
                    if (!all.Any(m => m.Name == wanted)) missing.Add($"{name}.{wanted}");
                foreach (var method in all)
                    if (methods.Contains(method.Name) ||
                        name == "QuestManager" && method.ReturnType == typeof(void) && QuestPrefixes.Any(method.Name.StartsWith))
                        Patch(method, skip);
            }

            var save = typeof(UnlockManager).GetMethods(Declared).FirstOrDefault(m => m.Name == "SaveCharacterClear");
            if (save == null) missing.Add("UnlockManager.SaveCharacterClear");
            else Patch(save, new HarmonyMethod(typeof(SharedClear), nameof(Keep)),
                new HarmonyMethod(typeof(SharedClear), nameof(PutBack)));

            if (missing.Count > 0)
                throw new InvalidOperationException("a shared clear may still count, not patched: " + string.Join(", ", missing));
        }

        static bool Solo() => !Rush.Together && !DuelHealth.Active;

        static Heroes HeroesOf(UnlockManager manager)
        {
            foreach (var outer in typeof(UnlockManager).GetProperties(Declared))
            {
                var inner = outer.PropertyType.GetProperties().FirstOrDefault(p => p.PropertyType == typeof(Heroes));
                if (inner == null) continue;
                var data = outer.GetValue(outer.GetGetMethod(true).IsStatic ? null : manager);
                if (data != null) return (Heroes)inner.GetValue(data);
            }
            return null;
        }

        static IEnumerable<Counts> CountsOf(CharacterProgress hero) => typeof(CharacterProgress).GetProperties()
            .Where(p => p.PropertyType == typeof(Counts))
            .Select(p => (Counts)p.GetValue(hero));

        static Dictionary<string, int> Copy(Counts counts)
        {
            var copy = new Dictionary<string, int>();
            if (counts == null) return copy;
            var each = counts.GetEnumerator();
            while (each.MoveNext()) copy[each.Current.Key] = each.Current.Value;
            return copy;
        }

        static void Keep(UnlockManager __instance, out Dictionary<IntPtr, List<Dictionary<string, int>>> __state)
        {
            __state = null;
            if (Solo()) return;
            try
            {
                var heroes = HeroesOf(__instance);
                if (heroes == null) { Plugin.Logger.LogWarning("Shared clear: the heroes' counts were not found"); return; }
                __state = new();
                for (int i = 0; i < heroes.Count; i++)
                    __state[heroes[i].Pointer] = CountsOf(heroes[i]).Select(Copy).ToList();
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Shared clear, noting counts: " + e.Message); }
        }

        static void PutBack(UnlockManager __instance, Dictionary<IntPtr, List<Dictionary<string, int>>> __state)
        {
            if (__state == null) return;
            try
            {
                var heroes = HeroesOf(__instance);
                for (int i = 0; i < heroes.Count; i++)
                {
                    __state.TryGetValue(heroes[i].Pointer, out var saved);
                    var now = CountsOf(heroes[i]).ToList();
                    for (int c = 0; c < now.Count; c++)
                    {
                        if (now[c] == null) continue;
                        now[c].Clear();
                        if (saved != null)
                            foreach (var pair in saved[c]) now[c][pair.Key] = pair.Value;
                    }
                }
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Shared clear, restoring counts: " + e.Message); }
        }
    }
}
