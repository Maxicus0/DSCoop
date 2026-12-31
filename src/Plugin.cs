using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace CoopTool
{
    [BepInPlugin("local.cooptool", "CoopTool", "0.3.0")]
    [BepInDependency("local.dstranslator", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BasePlugin
    {
        internal static ManualLogSource Logger;
        internal static ConfigEntry<string> Address;
        // The language chosen in the game's settings drop-down. DSTranslator adds Russian and Arabic to it.
        internal static string Language
        {
            get
            {
                try
                {
                    return Loc.Resolve(I2.Loc.LocalizationManager.CurrentLanguageCode,
                        I2.Loc.LocalizationManager.CurrentLanguage,
                        IL2CPPChainloader.Instance.Plugins.ContainsKey("local.dstranslator"));
                }
                catch (Exception) { return ""; } // the game is still loading
            }
        }
        internal static ConfigEntry<int> Port;
        internal static ConfigEntry<string> Connection;
        internal static ConfigEntry<string> Visibility;
        // Anything but "Public", a typing mistake included, is private.
        internal static bool IsPublic => Visibility.Value.Trim().Equals("Public", StringComparison.OrdinalIgnoreCase);
        internal static ConfigEntry<string> Nickname;
        internal static ConfigEntry<float> Transparency;
        internal static ConfigEntry<float> DuelDistance;
        internal static ConfigEntry<bool> Translate;
        internal static ConfigEntry<string> TargetLanguage;
        internal static ConfigEntry<bool> ShowOriginal;
        internal static ConfigEntry<bool> HitLog;

        static string launchName = "";
        internal static bool NameFromLaunch => launchName.Length > 0;
        internal static string PlayerName => launchName.Length > 0 ? launchName : Nickname.Value;

        static readonly List<string> broken = new();
        internal static string Warning => broken.Count == 0 ? "" : Loc.T(Phrase.LoadFailed, string.Join(", ", broken));

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern IntPtr GetCommandLineW();

        static void ReadLaunchName()
        {
            try
            {
                launchName = LaunchName.From(System.Runtime.InteropServices.Marshal.PtrToStringUni(GetCommandLineW()));
                if (launchName.Length > 0) Logger.LogInfo($"Nickname from the launch arguments: {launchName}");
            }
            catch (Exception e) { Logger.LogWarning("Reading the launch arguments: " + e.Message); }
        }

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
                "Shown to the other players, up to 24 characters. Empty: \"Player X\", X being the order of joining. " +
                "The launch argument -coopnick \"Name\" takes precedence.");
            ReadLaunchName();
            DuelDistance = Config.Bind("Duel", "DuelDistance", 14f,
                "How far apart the two players start a duel.");
            Transparency = Config.Bind("Player", "OtherTransparency", 0.15f, new ConfigDescription(
                "How see-through the other players' characters, weapons, pets and effects are on your screen. " +
                "0: solid, 1: invisible. Names and minimap icons stay solid.",
                new AcceptableValueRange<float>(0f, 1f)));
            Translate = Config.Bind("Chat", "Translate", false,
                "Translate what the other players type. Their messages are sent to Google Translate over the internet. ");
            TargetLanguage = Config.Bind("Chat", "TargetLanguage", "en",
                "The language to translate into, as a code. Popular ones: en English, es Spanish, pt Portuguese, " +
                "fr French, de German, it Italian, nl Dutch, pl Polish, ru Russian, uk Ukrainian, tr Turkish, " +
                "zh-CN Chinese (simplified), zh-TW Chinese (traditional), ja Japanese, ko Korean, th Thai, " +
                "vi Vietnamese, id Indonesian, hi Hindi, ar Arabic (needs the DSTranslator mod, else English is used). ");
            ShowOriginal = Config.Bind("Chat", "ShowOriginal", true,
                "When a message is translated, also show what was typed, in brackets, in the speech bubble and in the " +
                "message list.");
            HitLog = Config.Bind("Debug", "HitLog", false,
                "Write to the log what was touching a monster each time it took damage. For reporting hits that " +
                "should have missed.");
            Address = Config.Bind("Network", "HostAddress", "",
                "Usually leave empty: the host is found by itself. Extra IPv4 addresses, names or the host's Steam ID to try, " +
                "separated by commas.");
            Connection = Config.Bind("Network", "Connection", "Auto",
                "Auto: Steam friends and the local network. Steam: Steam friends only. LAN: the local network only.");
            Visibility = Config.Bind("Network", "Visibility", "Private",
                "Private: only your Steam friends can join you, and F7 looks only for them. Public: F6 accepts any Steam " +
                "player who has your Steam ID, and F7 can reach a non-friend by their copied ID. No effect on the local network.");
            Port = Config.Bind("Network", "Port", 27777, "UDP port, the same for all players.");
            SettingsFile.Config = Config;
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
