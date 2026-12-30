using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CoopTool
{
    static class SkipVote
    {
        internal const byte Pressed = 10, Finished = 11, Declined = 12;
        const float Wait = 30;

        static Link link;
        static readonly SkipTally tally = new();
        static readonly Dictionary<string, int> numbers = new();
        static readonly HashSet<byte> away = new(), gone = new();
        static readonly List<byte> needed = new();
        static UnityAction skip;
        static string scene = "";
        static int number;
        static bool open, ran;
        static float until, redraw;
        static bool shown;

        internal static void Use(Link current)
        {
            link = current;
            Reset();
        }

        internal static void Reset()
        {
            tally.Clear();
            numbers.Clear();
            away.Clear();
            gone.Clear();
            skip = null;
            open = ran = false;
            Hide();
        }

        [HarmonyPatch(typeof(Play_UI), "ShowSkipButton")]
        [HarmonyPrefix]
        static void Shown(ref UnityAction __0)
        {
            if (link == null || !Rush.Together || __0 == null) return;
            skip = __0;
            if (!open || scene != SceneManager.GetActiveScene().name) Next();
            __0 = (UnityAction)(Action)Press;
        }

        static void Next()
        {
            scene = SceneManager.GetActiveScene().name;
            numbers.TryGetValue(scene, out number);
            numbers[scene] = ++number;
            open = true;
            ran = false;
            Hide();
        }

        static void Press()
        {
            if (link == null || !Rush.Together) { skip?.Invoke(); return; }
            if (!open && ran) Next();
            if (!open) return;
            tally.Press(scene, number, link.Me);
            Tell(Pressed);
            Check();
        }

        static void Tell(byte kind) => link.Send(new Cue { Scene = scene, Kind = kind, Number = (byte)number });

        [HarmonyPatch(typeof(Play_UI), "HideSkipButton")]
        [HarmonyPrefix]
        static void Hidden()
        {
            ran = false;
            Close();
        }

        static void Close()
        {
            if (!open) return;
            open = false;
            Hide();
            if (link == null || !Rush.Together) return;
            tally.Finish(scene, number, link.Me);
            Tell(Finished);
        }

        internal static void Arrived(Cue cue)
        {
            if (cue.Kind == Pressed) tally.Press(cue.Scene, cue.Number, cue.From);
            else if (cue.Kind == Finished) tally.Finish(cue.Scene, cue.Number, cue.From);
            else
            {
                tally.Cancel(cue.Scene, cue.Number);
                if (cue.Scene != scene || cue.Number != number) return;
                Hide();
                SideLog.Add($"{Names.Of(cue.From)} declined the skip", 4);
            }
        }

        static void Decline()
        {
            tally.Cancel(scene, number);
            Tell(Declined);
            Hide();
        }

        static void Hide()
        {
            until = 0;
            if (!shown) return;
            shown = false;
            Prompt.Hide();
        }

        internal static void Update()
        {
            if (link == null || !Rush.Together) { open = ran = false; Hide(); return; }
            Watch();
            if (!open) return;
            if (SceneManager.GetActiveScene().name != scene) { Close(); return; }
            Check();
        }

        static void Watch()
        {
            foreach (var id in link.Players)
            {
                if (!link.TryState(id, out var state)) continue;
                if (state.Scene != Rush.Room) { away.Add(id); gone.Remove(id); }
                else if (away.Contains(id)) gone.Add(id);
            }
        }

        static void Ask(int count)
        {
            float now = Time.unscaledTime;
            bool agreed = tally.Agreed(scene, number, link.Me);
            if (until == 0) { until = now + Wait; redraw = 0; }
            var keyboard = Keyboard.current;
            if (keyboard != null && !Chat.Open)
            {
                if (!agreed && keyboard.yKey.wasPressedThisFrame) { Press(); redraw = 0; return; }
                if (keyboard.nKey.wasPressedThisFrame) { Decline(); return; }
            }
            if (now >= until) { Decline(); SideLog.Add("No answer to the skip", 4); return; }
            if (now < redraw) return;
            redraw = now + 0.5f;
            shown = true;
            int left = Mathf.CeilToInt(until - now);
            var words = Rush.Words();
            var language = Plugin.Language;
            var question =
                language.StartsWith("Russian") ? "Пропустить сцену?" :
                language.StartsWith("Korean") ? "컷신을 건너뛸까요?" :
                language.StartsWith("Japanese") ? "ムービーをスキップ？" :
                language.StartsWith("Chinese") ? "跳过过场动画？" :
                "Skip cutscene?";
            if (agreed) Prompt.Show($"{words.Waiting}  {count}/{needed.Count}  ({left})", ("N", words.Cancel));
            else Prompt.Show($"{question}  ({left})", ("Y", words.Accept), ("N", words.Decline));
        }

        static void Check()
        {
            if (!tally.Asked(scene, number)) { Hide(); return; }
            needed.Clear();
            needed.Add(link.Me);
            foreach (var id in link.Players)
            {
                if (gone.Contains(id)) continue;
                if (!Spectate.Down && link.TryState(id, out var state) && state.Down) continue;
                needed.Add(id);
            }
            int count = tally.Ready(scene, number, needed);
            if (count < needed.Count) { Ask(count); return; }
            Hide();
            open = false;
            ran = true;
            try { skip?.Invoke(); }
            catch (Exception e) { Plugin.Logger.LogWarning("Skipping the cutscene: " + e.Message); }
        }
    }
}
