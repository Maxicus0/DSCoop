using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using BossRushTeleporter = NSP.BossRushTeleporter;
using RushRoom = NSP.BossRushRoom;

namespace CoopTool
{
    static class Rush
    {
        internal const string Room = "BossRushRoom";
        const float Wait = 30;

        internal static Action<Invite> Ask;
        internal static Action<Answer> Reply;
        internal static bool Hosting;

        internal static float Toughness { get; private set; } = 1;

        const float PerExtraPlayer = 0.8f;
        static float ToughnessFor(int players) => 1 + PerExtraPlayer * (players - 1);

        internal static bool Together { get; private set; }
        internal static bool Leader { get; private set; }

        static readonly Dictionary<int, string> keys = new();
        static readonly Dictionary<int, int> levels = new();
        static int theme = int.MinValue;

        internal static int Theme => theme;
        internal static bool Key(BossRushTeleporter t, out string key) => keys.TryGetValue(t.GetInstanceID(), out key);
        internal static int LevelOf(BossRushTeleporter t) => levels.TryGetValue(t.GetInstanceID(), out var level) ? level : -1;

        static Invite? mine, theirs;
        static bool accepted;
        static readonly HashSet<byte> waiting = new();
        static Link link;
        internal static void Use(Link current) => link = current;
        static float until, redraw;
        static bool replied;
        static float replyBy;

        internal static bool Preparing => mine != null || (accepted && theirs != null);

        static bool starting, loaded;
        static int invites;

        [HarmonyPatch(typeof(RushRoom), "ChangeTheme")]
        [HarmonyPrefix]
        static void Themed(int __0) => theme = __0;

        [HarmonyPatch(typeof(BossRushTeleporter), "Set")]
        [HarmonyPrefix]
        static void Single(BossRushTeleporter __instance, string __0) => keys[__instance.GetInstanceID()] = "S:" + __0;

        [HarmonyPatch(typeof(BossRushTeleporter), "SetWave")]
        [HarmonyPrefix]
        static void Trial(BossRushTeleporter __instance, string __0) => keys[__instance.GetInstanceID()] = "W:" + __0;

        [HarmonyPatch(typeof(BossRushTeleporter), "SetFinalWave")]
        [HarmonyPrefix]
        static void Final(BossRushTeleporter __instance, int __0) => keys[__instance.GetInstanceID()] = "F:" + __0;

        [HarmonyPatch(typeof(BossRushTeleporter), "SetLv")]
        [HarmonyPrefix]
        static void Level(BossRushTeleporter __instance, int __0) => levels[__instance.GetInstanceID()] = __0;

        [HarmonyPatch(typeof(BossRushTeleporter), "BossRushStart")]
        [HarmonyPrefix]
        static bool Pressed(BossRushTeleporter __instance)
        {
            if (starting || Ask == null || link == null || !link.Connected) return true;
            if (mine != null || theirs != null) return false;
            if (!__instance.canEnter) return true;
            int id = __instance.GetInstanceID();
            if (!keys.TryGetValue(id, out var key))
            {
                Plugin.Logger.LogWarning("Boss rush: unknown teleporter.");
                Say("Re-enter the room and try again", 4);
                return false;
            }
            var invite = new Invite
            {
                Id = ++invites, Key = key, Theme = theme,
                Level = levels.TryGetValue(id, out var level) ? level : -1,
                Toughness = ToughnessFor(1 + link.Players.Count)
            };
            mine = invite;
            waiting.Clear();
            waiting.UnionWith(link.Players);
            until = Time.unscaledTime + Wait;
            redraw = 0;
            Ask(invite);
            Plugin.Logger.LogInfo($"Boss rush: asked the others ({key}, theme {theme}, level {invite.Level})");
            return false;
        }

        internal static void Invited(Invite invite)
        {
            if (string.IsNullOrEmpty(invite.Key))
            {
                if (theirs != null && theirs.Value.Id == invite.Id && theirs.Value.From == invite.From) { theirs = null; HidePanel(); Say("Boss rush cancelled", 4); }
                return;
            }
            if (invite.Go)
            {
                if (!accepted || theirs == null || theirs.Value.Id != invite.Id || theirs.Value.From != invite.From) return;
                theirs = null;
                HidePanel();
                if (SceneManager.GetActiveScene().name != Room || !Start(invite)) Say("Could not start: see the log", 5);
                return;
            }
            Plugin.Logger.LogInfo($"Boss rush: invited ({invite.Key}, theme {invite.Theme}, level {invite.Level})");
            if (mine != null)
            {
                if (link == null || link.Me < invite.From) return;
                mine = null;
            }
            else if (theirs != null && theirs.Value.From < invite.From) return;
            accepted = replied = false;
            theirs = invite;
            until = Time.unscaledTime + Wait;
            redraw = 0;
        }

        internal static void Answered(Answer answer)
        {
            if (mine == null || mine.Value.Id != answer.Id) return;
            var invite = mine.Value;
            if (!answer.Yes) { Cancel(); Say($"{Names.Of(answer.From)} declined", 4); return; }
            waiting.Remove(answer.From);
            redraw = 0;
        }

        static void Go()
        {
            var invite = mine.Value;
            invite.Go = true;
            invite.Toughness = ToughnessFor(1 + link.Players.Count);
            Ask?.Invoke(invite);
            mine = null;
            HidePanel();
            if (!Start(invite)) Say("Could not start: see the log", 5);
        }

        internal static void Left(byte id)
        {
            if (theirs != null && theirs.Value.From == id) { theirs = null; HidePanel(); }
            if (mine != null) waiting.Remove(id);
        }

        static void Join(Invite invite)
        {
            if (SceneManager.GetActiveScene().name != Room)
            {
                Say("Go to the boss rush room, then press Y", 3);
                return;
            }
            accepted = true;
            replied = false;
            replyBy = until - 5;
            until = Time.unscaledTime + Wait + 5;
            redraw = 0;
        }

        static bool Start(Invite invite)
        {
            try
            {
                if (invite.Theme != int.MinValue && invite.Theme != theme)
                    foreach (var room in Resources.FindObjectsOfTypeAll<RushRoom>())
                        if (room != null && room.gameObject.activeInHierarchy) room.ChangeTheme(invite.Theme);
                foreach (var teleporter in Resources.FindObjectsOfTypeAll<BossRushTeleporter>())
                {
                    if (teleporter == null || !teleporter.gameObject.activeInHierarchy) continue;
                    if (!keys.TryGetValue(teleporter.GetInstanceID(), out var key) || key != invite.Key) continue;
                    if (invite.Level >= 0 && key.StartsWith("S:") && !SelectLevel(teleporter, invite.Level))
                    {
                        Plugin.Logger.LogWarning($"Boss rush: could not select level {invite.Level}");
                        return false;
                    }
                    Toughness = Mathf.Clamp(invite.Toughness, 1, 10);
                    SharedClear.Finish();
                    SkipVote.Reset();
                    Together = true;
                    Leader = Hosting;
                    if (!Hosting) Unlock(teleporter);
                    loaded = false;
                    starting = true;
                    try { teleporter.BossRushStart(); }
                    finally { starting = false; }
                    if (!loaded)
                    {
                        Together = false;
                        Toughness = 1;
                        Plugin.Logger.LogWarning($"Boss rush: the teleporter for {invite.Key} did not start");
                        return false;
                    }
                    Plugin.Logger.LogInfo($"Boss rush: together ({invite.Key}, level {invite.Level}), boss HP x{Toughness}");
                    return true;
                }
                Plugin.Logger.LogWarning($"Boss rush: no teleporter here for {invite.Key}");
            }
            catch (Exception e) { Plugin.Logger.LogError("Boss rush start: " + e); }
            return false;
        }

        internal static bool Stepping { get; private set; }

        internal static void SetLevel(BossRushTeleporter teleporter, int level)
        {
            Stepping = true;
            try
            {
                for (int i = 0; i < 4 && LevelOf(teleporter) != level; i++)
                    if (LevelOf(teleporter) < level) teleporter.Btn_ChangeLv_R();
                    else teleporter.Btn_ChangeLv_L();
            }
            finally { Stepping = false; }
            if (LevelOf(teleporter) != level) SelectLevel(teleporter, level);
        }

        internal static bool SelectLevel(BossRushTeleporter teleporter, int level)
        {
            bool was = Stepping;
            Stepping = true;
            try { return Select(teleporter, level); }
            finally { Stepping = was; }
        }

        static bool Select(BossRushTeleporter teleporter, int level)
        {
            var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.DeclaredOnly;
            foreach (var value in typeof(BossRushTeleporter).GetProperties(flags))
            {
                if (value.PropertyType != typeof(int) || !value.CanWrite) continue;
                var old = value.GetValue(teleporter);
                value.SetValue(teleporter, 2);
                teleporter.Btn_ChangeLv_L();
                if ((int)value.GetValue(teleporter) != 1) { value.SetValue(teleporter, old); continue; }
                value.SetValue(teleporter, level);
                teleporter.SetLv(level);
                teleporter.UpdateFlag();
                Plugin.Logger.LogInfo($"Boss rush: selected level {level} ({value.Name})");
                return true;
            }
            return false;
        }

        static void Unlock(BossRushTeleporter teleporter)
        {
            var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.DeclaredOnly;
            foreach (var value in typeof(BossRushTeleporter).GetProperties(flags))
            {
                if (value.PropertyType != typeof(bool) || !value.CanWrite || (bool)value.GetValue(teleporter)) continue;
                value.SetValue(teleporter, true);
                Plugin.Logger.LogInfo($"Boss rush: switched on {value.Name}");
            }
        }

        [HarmonyPatch(typeof(GameManager), "MoveNextStage")]
        [HarmonyPrefix]
        static void Moved(string __0)
        {
            if (starting) loaded = true;
            if (__0 == Room) End();
        }

        [HarmonyPatch(typeof(GameManager), "MoveNextStageAfterPlayerDeath")]
        [HarmonyPrefix]
        static void Died() => End();

        [HarmonyPatch(typeof(GameManager), "LoadingSceneStart")]
        [HarmonyPrefix]
        static void Left() => End();

        static void End()
        {
            Toughness = 1;
            Together = false;
        }

        static void Say(string words, float seconds)
        {
            SideLog.Add(words, seconds);
        }

        static void HidePanel()
        {
            Prompt.Hide();
        }

        static void Cancel()
        {
            Ask?.Invoke(new Invite { Id = mine.Value.Id });
            mine = null;
            HidePanel();
        }

        internal static void Update(bool connected)
        {
            float now = Time.unscaledTime;
            if (!connected) { if (mine != null || theirs != null) { mine = theirs = null; HidePanel(); } return; }
            if (mine == null && theirs == null) return;
            if ((mine != null || accepted) && SceneManager.GetActiveScene().name != Room)
            {
                if (mine != null) Cancel();
                else
                {
                    Reply?.Invoke(new Answer { Id = theirs.Value.Id, To = theirs.Value.From, Yes = false });
                    theirs = null;
                    accepted = false;
                }
                HidePanel();
                Say("Boss rush cancelled", 4);
                return;
            }
            var keyboard = Keyboard.current;
            bool free = keyboard != null && !Chat.Open;
            if (theirs != null)
            {
                if (free && !accepted && keyboard.yKey.wasPressedThisFrame) { Join(theirs.Value); return; }
                if ((free && keyboard.nKey.wasPressedThisFrame) || now >= until)
                {
                    Reply?.Invoke(new Answer { Id = theirs.Value.Id, To = theirs.Value.From, Yes = false });
                    theirs = null;
                    HidePanel();
                    return;
                }
                if (accepted && !replied && (SharedClear.Ready || now >= replyBy))
                {
                    replied = true;
                    Reply?.Invoke(new Answer { Id = theirs.Value.Id, To = theirs.Value.From, Yes = true });
                }
            }
            else if (free && keyboard.nKey.wasPressedThisFrame) { Cancel(); HidePanel(); return; }
            else if (waiting.Count == 0 && (SharedClear.Ready || now >= until)) { Go(); return; }
            else if (now >= until) { Cancel(); Say("No answer", 4); return; }

            if (now < redraw) return;
            redraw = now + 1;
            int left = Mathf.CeilToInt(until - now);
            var (join, waiting_, accept, decline, cancel) = Words();
            if (theirs != null && accepted) Prompt.Show($"{waiting_}  ({left})", ("N", cancel));
            else if (theirs != null) Prompt.Show($"{join}  ({left})", ("Y", accept), ("N", decline));
            else Prompt.Show($"{waiting_}  ({left})", ("N", cancel));
        }

        internal static (string Join, string Waiting, string Accept, string Decline, string Cancel) Words()
        {
            var language = Plugin.Language;
            return
                language.StartsWith("Russian") ? ("Босс-раш?", "Ждём игроков...", "Принять", "Отклонить", "Отмена") :
                language.StartsWith("Korean") ? ("보스 러시?", "다른 플레이어를 기다리는 중...", "수락", "거절", "취소") :
                language.StartsWith("Japanese") ? ("ボスラッシュ？", "他のプレイヤーを待っています...", "参加", "断る", "キャンセル") :
                language.StartsWith("Chinese") ? ("Boss Rush？", "等待其他玩家...", "接受", "拒绝", "取消") :
                ("Boss rush?", "Waiting for the others...", "Accept", "Decline", "Cancel");
        }

        internal static void Clear()
        {
            mine = theirs = null;
            Toughness = 1;
            HidePanel();
        }
    }
}
