using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Boss = NSP.E003R;

namespace CoopTool
{
    static class Summons
    {
        static Link link;
        static bool replaying;

        internal static void Use(Link current) => link = current;

        internal static bool HostHere => !Rush.Hosting && link != null && link.TryState(0, out var host) &&
            host.Scene == SceneManager.GetActiveScene().name;

        [HarmonyPatch(typeof(Boss), "StartSingleSpawnJob")]
        [HarmonyPrefix]
        static bool Summoning(Vector2 __0)
        {
            if (replaying) return true;
            if (Rush.Hosting && Rush.Together)
                link?.Send(new Summon { Scene = SceneManager.GetActiveScene().name, X = __0.x, Y = __0.y });
            return !(Rush.Together && HostHere);
        }

        internal static void Arrived(Summon summon)
        {
            if (Rush.Hosting || summon.Scene != SceneManager.GetActiveScene().name) return;
            foreach (var boss in Resources.FindObjectsOfTypeAll<Boss>())
            {
                if (boss == null || !boss.gameObject.activeInHierarchy) continue;
                replaying = true;
                try { boss.StartSingleSpawnJob(new Vector2(summon.X, summon.Y)); }
                finally { replaying = false; }
                return;
            }
        }
    }
}
