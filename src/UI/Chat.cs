using System;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CoopTool
{
    static class Chat
    {
        internal static Action<Line> Said;

        static bool open, own, composing;
        // The settings menu counts too: while either is up, keys such as Y and N are not answers.
        internal static bool Open => open || Menu.Open;
        static int closedFrame = -1, openedFrame;
        static readonly System.Collections.Generic.Dictionary<byte, (ChatBubble_UI Bubble, Transform Target)> bubbles = new();

        static ChatBubble_UI ownBubble;

        static readonly System.Collections.Generic.Dictionary<byte, int> latest = new();
        static int heard;
        static bool warned, noArabic;

        static bool HasDSTranslator => IL2CPPChainloader.Instance.Plugins.ContainsKey("local.dstranslator");

        internal static bool Speaking => ownBubble != null && ownBubble.gameObject.activeInHierarchy;

        internal static bool IsSpeaking(byte id)
        {
            if (!bubbles.TryGetValue(id, out var shown) || shown.Bubble == null || shown.Target == null) return false;
            if (!shown.Bubble.gameObject.activeInHierarchy) return false;
            var stick = shown.Bubble.GetComponent<StickTarget>();
            return stick != null && stick.IsStickingTo(shown.Target);
        }

        [HarmonyPatch(typeof(ChatBubble_UI), "Set")]
        [HarmonyPrefix]
        static void Reused(ChatBubble_UI __instance)
        {
            if (ownBubble != null && ownBubble.Pointer == __instance.Pointer) ownBubble = null;
        }

        static bool Typing => open || Menu.Blocking || (closedFrame >= 0 && Time.frameCount <= closedFrame + 1);

        [HarmonyPatch(typeof(InputManager), "CheckBlockGameplayInput")]
        [HarmonyPostfix]
        static void Block(ref bool __result) => __result |= Typing;

        [HarmonyPatch(typeof(InputManager), "ProcessUIShortcuts")]
        [HarmonyPrefix]
        static bool Shortcuts() => !Typing;

        [HarmonyPatch(typeof(PlayerMovement), "MakeChatBlack")]
        [HarmonyPostfix]
        static void Spoke(PlayerMovement __instance, ChatBubble_UI __result, string __0, float __1)
        {
            if (__result != null) ownBubble = __result;
            if (!own) Report(__instance, __0, __1, false);
        }

        static void Report(PlayerMovement player, string words, float wait, bool typed)
        {
            if (Said == null || string.IsNullOrEmpty(words) || player.sr == null) return;
            var above = player.GetDialogueTopPos() - player.sr.transform.position;
            Said(new Line
            {
                Text = words.Length > Link.LongestLine ? words.Substring(0, Link.LongestLine) : words,
                Wait = wait, X = above.x, Y = above.y, Typed = typed
            });
        }

        internal static void Update(bool connected)
        {
            try { Translator.Update(); }
            catch (Exception e) { Plugin.Logger.LogWarning("Showing a translation: " + e); }
            var keyboard = Keyboard.current;
            var player = PlayerMovement.Instance;
            if (!connected || player == null) { if (open) Shut(); return; }
            if (keyboard == null) return;
            bool alt = keyboard.altKey.isPressed;
            bool enter = (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) && !alt;
            if (!open)
            {
                if (Controls.ChatPressed(keyboard) && !alt && !Menu.Open && !NSP.UIGamepadInputFieldSelector.HasActiveSelection())
                {
                    open = true;
                    composing = false;
                    openedFrame = Time.frameCount;
                    keyboard.SetIMEEnabled(true);
                    Window.Type();
                }
                return;
            }
            if (keyboard.escapeKey.wasPressedThisFrame) { Shut(); return; }
            bool picking = composing;
            composing = Composing();
            if (composing) Window.LoadFonts();
            else Window.LoadFontsFor(Window.Text);
            if (!enter || picking)
            {
                if (Time.frameCount > openedFrame) Window.Focus();
                return;
            }
            var words = Window.Text.Trim();
            Shut();
            if (words.Length == 0) return;
            Report(player, words, 4, true);
            SideLog.Add(Phrase.You, 12, words);
            own = true;
            try { player.MakeChatBlack(words, 4); }
            finally { own = false; }
        }

        static bool Composing()
        {
            try { return !string.IsNullOrEmpty(EventSystem.current?.currentInputModule?.input?.compositionString); }
            catch (Exception) { return false; }
        }

        static void Shut()
        {
            Window.Hide();
            Keyboard.current?.SetIMEEnabled(false);
            open = false;
            closedFrame = Time.frameCount;
        }

        internal static void Hear(Line line, Transform target)
        {
            var words = Safe(line.Text);
            var from = Names.Later(line.From);
            int entry = line.Typed ? SideLog.Add(() => $"{from}: {words}", 12) : 0;
            int number = latest[line.From] = ++heard;
            Bubble(line, words, target);
            if (line.Typed && Plugin.Translate.Value) Translate(line, target, entry, number);
        }

        static void Translate(Line line, Transform target, int entry, int number)
        {
            var name = Names.Later(line.From);
            var asked = Plugin.TargetLanguage.Value;
            var language = Translator.Target(asked, HasDSTranslator);
            if (!noArabic && language == "en" && asked.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase))
            {
                noArabic = true;
                SideLog.Add(Phrase.NoArabic, 12);
                Plugin.Logger.LogWarning("TargetLanguage is Arabic, but DSTranslator is not installed: using English.");
            }
            Translator.Ask(line.Text, language, translated =>
            {
                var words = Safe(translated);
                if (Plugin.ShowOriginal.Value) words = $"{words} ({Safe(line.Text)})";
                SideLog.Change(entry, () => $"{name}: {words}", 12);
                if (latest.TryGetValue(line.From, out var newest) && newest == number) Bubble(line, words, target);
            }, e =>
            {
                if (warned) return;
                warned = true;
                Plugin.Logger.LogWarning("Translation failed (further failures are not logged): " + e.Message);
            });
        }

        static string Safe(string words) => words.Replace('<', '‹').Replace('>', '›').Replace('{', '(').Replace('}', ')');

        static void Bubble(Line line, string words, Transform target)
        {
            Window.LoadFontsFor(words);
            if (target == null || !target.gameObject.activeInHierarchy || PlayerMovement.Instance == null ||
                !PlayerMovement.Instance.TryGetPlayerChatRoomRequiredObjects(out var room)) return;
            Close(line.From);
            var bubble = room.SetChatBubbleBlack(words, target, new Vector2(line.X, line.Y),
                Mathf.Clamp(line.Wait, 1, 10), null);
            if (bubble != null) bubbles[line.From] = (bubble, target);
        }

        internal static void Left(byte id)
        {
            latest.Remove(id);
            Close(id);
        }

        static void Close(byte id)
        {
            if (!bubbles.Remove(id, out var old) || old.Bubble == null || old.Target == null) return;
            var stick = old.Bubble.GetComponent<StickTarget>();
            if (stick != null && stick.IsStickingTo(old.Target)) old.Bubble.BubbleClose();
        }

        internal static void Clear()
        {
            if (open) Shut();
            Window.Hide();
            foreach (var id in new System.Collections.Generic.List<byte>(bubbles.Keys)) Close(id);
            latest.Clear();
        }
    }
}
