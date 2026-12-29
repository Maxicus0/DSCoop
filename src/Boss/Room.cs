using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using BossRushTeleporter = NSP.BossRushTeleporter;
using RushRoom = NSP.BossRushRoom;
using ThemeSwitch = NSP.BossRushWarp;

namespace CoopTool
{
    static class Room
    {
        internal static Action<RoomView> Share;
        internal static bool Guest;
        internal static Action<Wish> Ask;

        static readonly Dictionary<string, (int Level, float Until)> pending = new();
        static int? own;

        static readonly Dictionary<string, int> bosses = new();
        static readonly Dictionary<int, int> cleared = new(), open = new();
        static readonly Dictionary<string, int> ownBosses = new();
        static readonly Dictionary<int, int> ownCleared = new(), ownOpen = new();
        static RoomView? host;
        static string sent = "", drawn = "";
        static IntPtr room;
        static int drawing;
        static bool redraw;
        static float next;

        static bool Mirrored => Guest && host != null;

        [HarmonyPatch(typeof(BossRushTeleporter), "Set")]
        [HarmonyPrefix]
        static void Single() => drawing++;

        [HarmonyPatch(typeof(BossRushTeleporter), "Set")]
        [HarmonyFinalizer]
        static void SingleDone() => drawing--;

        [HarmonyPatch(typeof(BossRushTeleporter), "SetWave")]
        [HarmonyPrefix]
        static void Trial() => drawing++;

        [HarmonyPatch(typeof(BossRushTeleporter), "SetWave")]
        [HarmonyFinalizer]
        static void TrialDone() => drawing--;

        [HarmonyPatch(typeof(BossRushTeleporter), "SetFinalWave")]
        [HarmonyPrefix]
        static void Final() => drawing++;

        [HarmonyPatch(typeof(BossRushTeleporter), "SetFinalWave")]
        [HarmonyFinalizer]
        static void FinalDone() => drawing--;

        [HarmonyPatch(typeof(CharacterProgress), "GetBossStatus")]
        [HarmonyPostfix]
        static void Status(string __0, ref int __result)
        {
            if (drawing == 0 || __0 == null) return;
            if (!Mirrored) ownBosses[__0] = __result;
            else if ( bosses.TryGetValue(__0, out var theirs)) __result = theirs;
        }

        [HarmonyPatch(typeof(CharacterProgress), "IsThemeCleared")]
        [HarmonyPostfix]
        static void Cleared(int __0, ref int __result)
        {
            if (drawing == 0) return;
            if (!Mirrored) ownCleared[__0] = __result;
            else if ( cleared.TryGetValue(__0, out var theirs)) __result = theirs;
        }

        [HarmonyPatch(typeof(CharacterProgress), "CanEnterTheme")]
        [HarmonyPostfix]
        static void CanEnter(int __0, ref bool __result)
        {
            if (drawing == 0) return;
            if (!Mirrored) ownOpen[__0] = __result ? 1 : 0;
            else if ( open.TryGetValue(__0, out var theirs)) __result = theirs != 0;
        }

        [HarmonyPatch(typeof(ThemeSwitch), "Btn_L")]
        [HarmonyPrefix]
        static bool Left() => Pass(-1);

        [HarmonyPatch(typeof(ThemeSwitch), "Btn_R")]
        [HarmonyPrefix]
        static bool Right() => Pass(1);

        static bool Pass(int step)
        {
            if (!Mirrored) return true;
            Ask?.Invoke(new Wish { Kind = 1, Value = step });
            return false;
        }

        [HarmonyPatch(typeof(BossRushTeleporter), "Btn_ChangeLv_L")]
        [HarmonyPostfix]
        static void Lower(BossRushTeleporter __instance) => Chose(__instance);

        [HarmonyPatch(typeof(BossRushTeleporter), "Btn_ChangeLv_R")]
        [HarmonyPostfix]
        static void Raise(BossRushTeleporter __instance) => Chose(__instance);

        [HarmonyPatch(typeof(BossRushTeleporter), "ConsumeShoulderInput")]
        [HarmonyPostfix]
        static void Shoulder(BossRushTeleporter __instance) => Chose(__instance);

        static void Chose(BossRushTeleporter t)
        {
            if (!Mirrored || Rush.Stepping || !Rush.Key(t, out var key) || !key.StartsWith("S:")) return;
            int level = Rush.LevelOf(t);
            pending[key] = (level, Time.unscaledTime + 2);
            Ask?.Invoke(new Wish { Kind = 2, Value = level, Key = key });
        }

        internal static void Wished(Wish wish)
        {
            if (Share == null || SceneManager.GetActiveScene().name != "BossRushRoom") return;
            try
            {
                if (wish.Kind == 1)
                {
                    var warp = Switch();
                    if (warp == null) return;
                    if (wish.Value < 0) warp.Btn_L(); else warp.Btn_R();
                }
                else foreach (var t in Teleporters())
                    if (Rush.Key(t, out var key) && key == wish.Key) Rush.SetLevel(t, wish.Value);
                next = 0;
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Boss rush room, friend's choice: " + e.Message); }
        }

        static ThemeSwitch Switch() => Resources.FindObjectsOfTypeAll<ThemeSwitch>()
            .FirstOrDefault(w => w != null && w.gameObject.activeInHierarchy);

        static void Show(RushRoom here, int theme)
        {
            var warp = Switch();
            var index = typeof(ThemeSwitch).GetProperties(System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)
                .FirstOrDefault(p => p.PropertyType == typeof(int) && p.CanWrite);
            if (warp == null || index == null)
            {
                Plugin.Logger.LogWarning("Boss rush room: no location switcher, its label stays as it is");
                here.ChangeTheme(theme);
                return;
            }
            own ??= (int)index.GetValue(warp);
            index.SetValue(warp, theme);
            warp.ChangeTheme();
        }

        internal static void Arrived(RoomView view)
        {
            host = view;
            bosses.Clear();
            cleared.Clear();
            open.Clear();
            foreach (var (boss, status) in view.Bosses) bosses[boss] = status;
            foreach (var (theme, value) in view.Cleared) cleared[theme] = value;
            foreach (var (theme, value) in view.Open) open[theme] = value;
        }

        internal static void Resend() => sent = "";

        internal static void Forget()
        {
            redraw |= host != null;
            host = null;
            drawn = sent = "";
            pending.Clear();
            bosses.Clear();
            cleared.Clear();
            open.Clear();
        }

        internal static void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            if (!redraw && Share == null && !Mirrored) return;
            if (SceneManager.GetActiveScene().name != "BossRushRoom") return;
            try
            {
                var here = Resources.FindObjectsOfTypeAll<RushRoom>()
                    .FirstOrDefault(r => r != null && r.gameObject.activeInHierarchy);
                if (here == null) return;
                if (redraw && Rush.Theme != int.MinValue) { redraw = false; Show(here, own ?? Rush.Theme); own = null; }
                if (Share != null) Tell();
                else if (Mirrored) Mirror(here, host.Value);
            }
            catch (Exception e)
            {
                next = Time.unscaledTime + 10;
                Plugin.Logger.LogWarning("Boss rush room: " + e.Message);
            }
        }

        static IEnumerable<BossRushTeleporter> Teleporters() => Resources.FindObjectsOfTypeAll<BossRushTeleporter>()
            .Where(t => t != null && t.gameObject.activeInHierarchy);

        static void Tell()
        {
            if (Rush.Theme == int.MinValue || Rush.Together) return;
            var bosses = new Dictionary<string, int>(ownBosses);
            var levels = new List<(string, int)>();
            foreach (var t in Teleporters())
            {
                if (!Rush.Key(t, out var key)) continue;
                levels.Add((key, Rush.LevelOf(t)));
                const string single = "S:MonsterName_";
                if (!key.StartsWith(single)) continue;
                var boss = key.Substring(single.Length);
                bosses.TryGetValue(boss, out var status);
                bosses[boss] = t.canEnter ? Math.Max(status, 1) : 0;
            }
            var view = new RoomView
            {
                Theme = Rush.Theme,
                Levels = levels.OrderBy(l => l.Item1, StringComparer.Ordinal).ToArray(),
                Bosses = bosses.Select(p => (p.Key, p.Value)).ToArray(),
                Cleared = ownCleared.Select(p => (p.Key, p.Value)).ToArray(),
                Open = ownOpen.Select(p => (p.Key, p.Value)).ToArray()
            };
            var summary = view.Theme + Join(view.Levels) + Join(view.Bosses) + Join(view.Cleared) + Join(view.Open);
            if (summary == sent) return;
            sent = summary;
            Share(view);
        }

        static string Join<T>(IEnumerable<T> list) => "|" + string.Join(";", list);

        static void Mirror(RushRoom here, RoomView view)
        {
            var summary = view.Theme + Join(view.Bosses) + Join(view.Cleared) + Join(view.Open);
            if (summary != drawn || here.Pointer != room || Rush.Theme != view.Theme)
            {
                drawn = summary;
                room = here.Pointer;
                Show(here, view.Theme);
            }
            foreach (var t in Teleporters())
            {
                if (!Rush.Key(t, out var key) || !key.StartsWith("S:")) continue;
                foreach (var (theirs, level) in view.Levels)
                    {
                        if (theirs != key || level < 0) continue;
                        if (pending.TryGetValue(key, out var asked) && asked.Level != level && Time.unscaledTime < asked.Until) continue;
                        pending.Remove(key);
                        if (Rush.LevelOf(t) != level) Rush.SetLevel(t, level);
                    }
            }
        }
    }
}
