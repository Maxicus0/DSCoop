using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Boss = NSP.B102;
using Hall = NSP.B102Room;
using Entrance = NSP.B102Enter;

namespace CoopTool
{
    static class Bomber
    {
        const byte Intro = 1, Skipped = 2, Missile = 3, Groggy = 4;
        const int Stun = 5;

        static Link link;
        static bool replaying, started, skipped, stunning;
        static int hits;
        static string scene = "";
        static Boss failing;

        internal static void Use(Link current)
        {
            link = current;
            Reset();
        }

        static void Reset()
        {
            started = skipped = stunning = false;
            hits = 0;
            failing = null;
        }

        static bool Together => link != null && Rush.Together;

        static void Enter()
        {
            var here = SceneManager.GetActiveScene().name;
            if (here == scene) return;
            scene = here;
            Reset();
        }

        static void Tell(byte kind) => link.Send(new Cue { Scene = scene, Kind = kind });

        [HarmonyPatch(typeof(Entrance), "OnTriggerEnter2D")]
        [HarmonyPostfix]
        static void Walked(Collider2D __0)
        {
            if (!Together || __0 == null || !__0.gameObject.CompareTag("Player")) return;
            Enter();
            if (started) return;
            started = true;
            if (!replaying) Tell(Intro);
        }

        [HarmonyPatch(typeof(Hall), "Skip")]
        [HarmonyPrefix]
        static bool Skipping()
        {
            if (!Together) return true;
            Enter();
            if (skipped) return false;
            skipped = true;
            if (!replaying) Tell(Skipped);
            return true;
        }

        [HarmonyPatch(typeof(Boss), "HitMissile")]
        [HarmonyPostfix]
        static void Hit(Boss __instance)
        {
            if (!Together) return;
            Enter();
            if (Rush.Hosting) Count(__instance);
            else if (Summons.HostHere) Tell(Missile);
        }

        static void Count(Boss boss)
        {
            if (++hits >= Stun) boss.StartMissileGroggy();
        }

        [HarmonyPatch(typeof(Boss), "StartMissileGroggy")]
        [HarmonyPrefix]
        static bool Stunning()
        {
            stunning = false;
            return replaying || !Together || !Summons.HostHere;
        }

        [HarmonyPatch(typeof(Boss), "DisableMainTreeForPatternPalette")]
        [HarmonyPostfix]
        static void Stopped() => stunning = true;

        [HarmonyPatch(typeof(Boss), "StartMissileGroggy")]
        [HarmonyPostfix]
        static void Stunned()
        {
            if (!Together || !Rush.Hosting || !stunning) return;
            stunning = false;
            hits = 0;
            Enter();
            Tell(Groggy);
        }

        [HarmonyPatch(typeof(Boss), "OutFail")]
        [HarmonyPrefix]
        static bool Failing(Boss __instance)
        {
            if (!Together) return true;
            Spectate.Fell();
            if (!Spectate.OthersFighting) return true;
            failing = __instance;
            return false;
        }

        internal static void Update()
        {
            if (failing == null) return;
            if (!failing.gameObject.activeInHierarchy || Attacks.IsDead(failing)) { failing = null; return; }
            if (Spectate.OthersFighting) return;
            var boss = failing;
            failing = null;
            boss.OutFail();
        }

        internal static void Arrived(Cue cue)
        {
            if (!Together || cue.Scene != SceneManager.GetActiveScene().name) return;
            Enter();
            replaying = true;
            try
            {
                if (cue.Kind == Intro && !started) Begin();
                else if (cue.Kind == Skipped && started && !skipped) Find<Hall>()?.Skip();
                else if (cue.Kind == Missile && Rush.Hosting && Find<Boss>() is Boss hit) Count(hit);
                else if (cue.Kind == Groggy && !Rush.Hosting) Find<Boss>()?.StartMissileGroggy();
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Bomber, friend's event: " + e.Message); }
            finally { replaying = false; }
        }

        static void Begin()
        {
            var door = Find<Entrance>();
            var player = PlayerMovement.Instance;
            if (door == null || player == null) return;
            foreach (var body in player.GetComponentsInChildren<Collider2D>())
                if (body.gameObject.CompareTag("Player")) { door.OnTriggerEnter2D(body); return; }
        }

        static T Find<T>() where T : MonoBehaviour
        {
            foreach (var found in Resources.FindObjectsOfTypeAll<T>())
                if (found != null && found.gameObject.activeInHierarchy) return found;
            return null;
        }
    }
}
