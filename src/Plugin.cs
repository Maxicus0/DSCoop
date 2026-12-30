using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace CoopTool
{
    [BepInPlugin("local.cooptool", "CoopTool", "0.2.0")]
    public class Plugin : BasePlugin
    {
        internal static ManualLogSource Logger;
        internal static ConfigEntry<string> Address;
        internal static ConfigEntry<string> UiLanguage;
        internal static string Language => UiLanguage.Value.Trim().Equals("Game", System.StringComparison.OrdinalIgnoreCase)
            ? I2.Loc.LocalizationManager.CurrentLanguage ?? "" : UiLanguage.Value.Trim();
        internal static ConfigEntry<int> Port;
        internal static ConfigEntry<string> Nickname;
        internal static ConfigEntry<float> Transparency;
        internal static ConfigEntry<float> DuelDistance;
        internal static ConfigEntry<bool> Translate;
        internal static ConfigEntry<string> TargetLanguage;
        internal static ConfigEntry<bool> ShowOriginal;

        static readonly List<string> broken = new();
        internal static string Warning => broken.Count == 0 ? "" : $"  CoopTool failed to load: {string.Join(", ", broken)}. See the log.";

        static void Try(string what, Action install)
        {
            try { install(); }
            catch (Exception e) { Broken(what, e); }
        }

        internal static void Broken(string what, Exception e)
        {
            broken.Add(what);
            Logger.LogError($"Could not patch {what}: {e}");
        }

        static void Patch(string id, Type type) => Try(type.Name, () => new HarmonyLib.Harmony(id).PatchAll(type));

        public override void Load()
        {
            Logger = Log;
            var loading = System.Diagnostics.Stopwatch.StartNew();
            Nickname = Config.Bind("Player", "Nickname", "",
                "Shown to the other players, up to 24 characters. Empty: \"Player X\", X being the order of joining.");
            DuelDistance = Config.Bind("Duel", "DuelDistance", 14f,
                "How far apart the two players start a duel. Restart the game after changing it.");
            Transparency = Config.Bind("Player", "OtherTransparency", 0.15f, new ConfigDescription(
                "How see-through the other players' characters, weapons, pets and effects are on your screen. " +
                "0: solid, 1: invisible. Names and minimap icons stay solid. Restart the game after changing it.",
                new AcceptableValueRange<float>(0f, 1f)));
            Translate = Config.Bind("Chat", "Translate", false,
                "Translate what the other players type. Their messages are sent to Google Translate over the internet. " +
                "Restart the game after changing it.");
            TargetLanguage = Config.Bind("Chat", "TargetLanguage", "en",
                "The language to translate into, as a code. Popular ones: en English, es Spanish, pt Portuguese, " +
                "fr French, de German, it Italian, nl Dutch, pl Polish, ru Russian, uk Ukrainian, tr Turkish, " +
                "zh-CN Chinese (simplified), zh-TW Chinese (traditional), ja Japanese, ko Korean, th Thai, " +
                "vi Vietnamese, id Indonesian, hi Hindi, ar Arabic (needs the DSTranslator mod, else English is used). " +
                "Restart the game after changing it.");
            ShowOriginal = Config.Bind("Chat", "ShowOriginal", true,
                "When a message is translated, also show what was typed, in brackets, in the speech bubble and in the " +
                "message list. Restart the game after changing it.");
            Address = Config.Bind("Network", "HostAddress", "",
                "Usually leave empty: the host is found by itself. Extra IPv4 addresses or names to try, separated by commas.");
            Port = Config.Bind("Network", "Port", 27777, "UDP port, the same for all players.");
            UiLanguage = Config.Bind("Interface", "Language", "English",
                "The language of the mod's own prompts: English, Russian, Korean, Japanese, Chinese, or Game to follow " +
                "the game's language.");
            AddComponent<Session>();
            Patch("local.cooptool.rush", typeof(Rush));
            Patch("local.cooptool.looks", typeof(Looks));
            Patch("local.cooptool.orbs", typeof(Orbs));
            Patch("local.cooptool.homing", typeof(Homing));
            Patch("local.cooptool.spectate", typeof(Spectate));
            Patch("local.cooptool.summons", typeof(Summons));
            Patch("local.cooptool.waves", typeof(Waves));
            Patch("local.cooptool.bomber", typeof(Bomber));
            Patch("local.cooptool.skipvote", typeof(SkipVote));
            Patch("local.cooptool.room", typeof(Room));
            Patch("local.cooptool.duel", typeof(Duel));
            Patch("local.cooptool.shots", typeof(Shots));
            Try(nameof(Attacks), () => Attacks.Install(new HarmonyLib.Harmony("local.cooptool.attacks")));
            Try(nameof(Casts), () => Casts.Install(new HarmonyLib.Harmony("local.cooptool.casts")));
            Try(nameof(Forboder), () => Forboder.Install(new HarmonyLib.Harmony("local.cooptool.forboder")));
            Try(nameof(SharedClear), () => SharedClear.Install(new HarmonyLib.Harmony("local.cooptool.sharedclear")));
            Patch("local.cooptool.pause", typeof(Pause));
            Patch("local.cooptool.records", typeof(Records));
            Patch("local.cooptool", typeof(Hits));
            Patch("local.cooptool.contribution", typeof(Contribution));
            Patch("local.cooptool.chat", typeof(Chat));
            Patch("local.cooptool.dummies", typeof(Dummies));
            Patch("local.cooptool.controls", typeof(Controls));
            Patch("local.cooptool.sounds", typeof(Sounds));
            Patch("local.cooptool.sounds", typeof(Sounds).GetNestedType("Menus", System.Reflection.BindingFlags.NonPublic));
            SharedClear.Finish();
            Log.LogInfo($"CoopTool loaded in {loading.ElapsedMilliseconds} ms");
        }
    }
}
