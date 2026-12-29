using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopTool
{
    static class Sounds
    {
        internal static Action<Noise> Played;
        const float Same = 0.25f;

        static readonly Dictionary<string, float> mine = new();
        static readonly Queue<(float At, Noise Noise)> waiting = new();
        static bool applying;
        static int menu;

        [HarmonyPatch(typeof(AudioManager), "PlaySound", typeof(string), typeof(float))]
        [HarmonyPostfix]
        static void Plain(string __0, float __1) => Report(__0, __1, null);

        [HarmonyPatch(typeof(AudioManager), "PlaySound", typeof(string), typeof(float), typeof(string))]
        [HarmonyPostfix]
        static void Varied(string __0, float __1, string __2) => Report(__0, __1, __2);

        [HarmonyPatch(typeof(AudioManager), "PlaySound", typeof(Transform), typeof(string), typeof(float), typeof(string))]
        [HarmonyPostfix]
        static void Placed(string __1, float __2, string __3) => Report(__1, __2, __3);

        [HarmonyPatch]
        static class Menus
        {
            static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(PlaySound), "Play_UISFX");
                yield return AccessTools.Method(typeof(UISound), "PlaySound");
                yield return AccessTools.Method(typeof(UIToggleSound), "PlaySound");
                yield return AccessTools.Method(typeof(UISound), "PlayButtonSound");
            }

            static void Prefix() => menu++;
            static void Finalizer() => menu--;
        }

        static void Report(string name, float volume, string variation)
        {
            if (applying || menu > 0 || string.IsNullOrEmpty(name) || name == "Text Typewriter") return;
            float now = Time.unscaledTime;
            bool repeated = mine.TryGetValue(name, out var last) && now - last < 0.05f;
            mine[name] = now;
            if (!repeated) Played?.Invoke(new Noise
            {
                Scene = SceneManager.GetActiveScene().name, Name = name, Variation = variation ?? "", Volume = volume
            });
        }

        internal static void Hear(Noise noise) => waiting.Enqueue((Time.unscaledTime + (float)Motion.Delay, noise));

        internal static void Update()
        {
            while (waiting.Count > 0 && waiting.Peek().At <= Time.unscaledTime)
            {
                var noise = waiting.Dequeue().Noise;
                if (noise.Scene != SceneManager.GetActiveScene().name || AudioManager.Instance == null) continue;
                if (mine.TryGetValue(noise.Name, out var last) && Time.unscaledTime - last < Same) continue;
                applying = true;
                try
                {
                    float volume = Mathf.Clamp01(noise.Volume);
                    if (noise.Variation.Length == 0) AudioManager.Instance.PlaySound(noise.Name, volume);
                    else AudioManager.Instance.PlaySound(noise.Name, volume, noise.Variation);
                }
                finally { applying = false; }
            }
        }

        internal static void Clear()
        {
            waiting.Clear();
            mine.Clear();
        }
    }
}
