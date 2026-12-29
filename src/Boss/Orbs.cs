using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Ball = NSP.E003SpinBallSkill_Ball;

namespace CoopTool
{
    static class Orbs
    {
        const byte Shot = 1, Spinning = 2;
        const float Near = 2.5f;

        internal static System.Action<Pop> Broke;
        static bool touching;

        [HarmonyPatch(typeof(E003Projectile), "OnTriggerEnter2D")]
        [HarmonyPrefix]
        static void Touch(Collider2D __0) => touching = __0 != null && __0.CompareTag("Player");

        [HarmonyPatch(typeof(E003Projectile), "OnTriggerEnter2D")]
        [HarmonyFinalizer]
        static void Touched() => touching = false;

        [HarmonyPatch(typeof(ProjectileOld), "DelAnim")]
        [HarmonyPrefix]
        static void Breaking(ProjectileOld __instance)
        {
            if (!touching) return;
            touching = false;
            Tell(Shot, __instance.transform.position);
        }

        [HarmonyPatch(typeof(Ball), "OnTriggerEnter2D")]
        [HarmonyPostfix]
        static void Spun(Ball __instance, Collider2D __0)
        {
            if (__0 != null && __0.CompareTag("Player")) Tell(Spinning, __instance.transform.position);
        }

        static void Tell(byte kind, Vector3 at)
        {
            if (Rush.Together)
                Broke?.Invoke(new Pop { Scene = SceneManager.GetActiveScene().name, Kind = kind, X = at.x, Y = at.y });
        }

        internal static void Arrived(Pop pop)
        {
            if (pop.Scene != SceneManager.GetActiveScene().name) return;
            var at = new Vector2(pop.X, pop.Y);
            float nearest = Near;
            if (pop.Kind == Shot)
            {
                E003Projectile best = null;
                foreach (var orb in Resources.FindObjectsOfTypeAll<E003Projectile>())
                {
                    if (orb == null || !orb.gameObject.activeInHierarchy || !orb.enabled) continue;
                    float away = Vector2.Distance(orb.transform.position, at);
                    if (away < nearest) { best = orb; nearest = away; }
                }
                if (best != null) { best.DelAnim(); return; }
            }
            else
            {
                Ball best = null;
                foreach (var orb in Resources.FindObjectsOfTypeAll<Ball>())
                {
                    if (orb == null || !orb.gameObject.activeInHierarchy) continue;
                    float away = Vector2.Distance(orb.transform.position, at);
                    if (away < nearest) { best = orb; nearest = away; }
                }
                var animator = best != null ? best.GetComponent<Animator>() : null;
                if (animator != null) { animator.Play("Hit"); return; }
            }
            Plugin.Logger.LogInfo($"Friend's orb broke (kind {pop.Kind}), none near ({pop.X:0.0}, {pop.Y:0.0}) here");
        }
    }
}
