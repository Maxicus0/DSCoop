using System;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace CoopTool
{
    // Reads the config file again after it was edited by hand, so that no restart is needed.
    static class SettingsFile
    {
        internal static ConfigFile Config;
        static DateTime read;
        static float nextLook;

        internal static void Watch()
        {
            if (Config == null || Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 1;
            try
            {
                var written = File.GetLastWriteTimeUtc(Config.ConfigFilePath);
                if (read == default) read = written;
                // A second's rest, so that an editor has finished writing.
                if (written == read || DateTime.UtcNow - written < TimeSpan.FromSeconds(1)) return;
                read = written;
                bool saving = Config.SaveOnConfigSet;
                Config.SaveOnConfigSet = false; // reading must not write over the file
                try { Config.Reload(); }
                finally { Config.SaveOnConfigSet = saving; }
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Reading the config file again: " + e.Message); }
        }
    }
}
