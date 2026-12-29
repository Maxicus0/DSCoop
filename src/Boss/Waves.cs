using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Boss = NSP.E003R;
using Ring = Il2CppSystem.Collections.Generic.List<E003Projectile>;

namespace CoopTool
{
    static class Waves
    {
        internal static System.Action<Wave> Send;

        static bool replaying;
        static Boss boss;
        static int generation;
        static int hostGeneration, count;
        static readonly Dictionary<System.IntPtr, byte> sent = new();
        static readonly Dictionary<byte, Ring> rings = new();
        static readonly List<(Wave Wave, float Until)> waiting = new();

        static bool Following(Boss b) => !replaying && Attacks.Leads(b);

        [HarmonyPatch(typeof(Boss), "CanContinueProjectileJob")]
        [HarmonyPrefix]
        static void Running(Boss __instance, int __0)
        {
            if (Rush.Hosting) return;
            boss = __instance;
            generation = __0;
        }

        [HarmonyPatch(typeof(Boss), "SpawnProjectileRing")]
        [HarmonyPrefix]
        static bool Spawning(Boss __instance, ref Ring __result)
        {
            if (!Following(__instance)) return true;
            __result = new Ring();
            return false;
        }

        [HarmonyPatch(typeof(Boss), "SpawnProjectileRing")]
        [HarmonyPostfix]
        static void Spawned(Boss __instance, int __1, Ring __result)
        {
            if (!Rush.Hosting || !Rush.Together || __result == null || __result.Count == 0) return;
            if (__1 != hostGeneration) { hostGeneration = __1; count = 0; sent.Clear(); }
            byte index = (byte)count++;
            sent[__result.Pointer] = index;
            Tell(__instance, false, index);
        }

        [HarmonyPatch(typeof(Boss), "WakeProjectiles")]
        [HarmonyPrefix]
        static bool Waking(Boss __instance, Ring __0)
        {
            if (Following(__instance)) return false;
            if (Rush.Hosting && Rush.Together && __0 != null && sent.TryGetValue(__0.Pointer, out var index))
                Tell(__instance, true, index);
            return true;
        }

        static void Tell(Boss from, bool wake, byte index)
        {
            var at = from.transform.position;
            Send?.Invoke(new Wave { Scene = SceneManager.GetActiveScene().name, Wake = wake, Index = index, X = at.x, Y = at.y });
        }

        internal static void Arrived(Wave wave)
        {
            if (!Rush.Hosting) waiting.Add((wave, Time.unscaledTime + 1.5f));
        }

        internal static void Update()
        {
            for (int i = 0; i < waiting.Count; i++)
            {
                var (wave, until) = waiting[i];
                if (!Apply(wave) && Time.unscaledTime < until) continue;
                waiting.RemoveAt(i--);
            }
        }

        static bool Apply(Wave wave)
        {
            if (wave.Scene != SceneManager.GetActiveScene().name) return true;
            if (boss == null || !Attacks.Leads(boss)) return false;
            replaying = true;
            try
            {
                if (wave.Wake)
                {
                    if (!rings.Remove(wave.Index, out var ring)) return false;
                    boss.WakeProjectiles(ring, generation);
                    return true;
                }
                boss.transform.position = new Vector3(wave.X, wave.Y, boss.transform.position.z);
                var made = boss.SpawnProjectileRing(20, generation);
                if (made == null || made.Count == 0) return false;
                rings[wave.Index] = made;
                return true;
            }
            catch (System.Exception e) { Plugin.Logger.LogWarning("Projectile wave: " + e.Message); return true; }
            finally { replaying = false; }
        }

        internal static void Clear()
        {
            sent.Clear();
            rings.Clear();
            waiting.Clear();
            boss = null;
        }
    }
}
