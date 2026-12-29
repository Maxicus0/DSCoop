using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CoopTool
{
    static class Homing
    {
        const byte Bomb = 1, Emitter = 2;
        const float Behind = 0.15f;
        const float Every = 0.033f;

        sealed class Chaser
        {
            public (int Seed, byte Kind, byte Index) Key;
            public float Sent;
        }

        sealed class Path
        {
            public readonly Queue<(Chase Chase, float Due)> Waiting = new();
            public Chase? Now;
            public float Newest;
        }

        static Link link;
        static readonly Dictionary<int, Chaser> chasers = new();
        static readonly Dictionary<(int, byte), byte> counts = new();
        static readonly Dictionary<(int, byte, byte), Path> paths = new();

        internal static void Use(Link current)
        {
            link = current;
            chasers.Clear();
            counts.Clear();
            paths.Clear();
        }

        internal static void Arrived(Chase chase)
        {
            if (Rush.Hosting) return;
            if (paths.Count > 500) paths.Clear();
            var key = (chase.Seed, chase.Kind, chase.Index);
            if (!paths.TryGetValue(key, out var path)) paths[key] = path = new Path();
            if (chase.Time <= path.Newest) return;
            path.Newest = chase.Time;
            path.Waiting.Enqueue((chase, Time.unscaledTime + Behind));
        }

        [HarmonyPatch(typeof(B001Fireball), "Update")]
        [HarmonyPrefix]
        static bool BombMoving(B001Fireball __instance, out Vector3? __state) => Steer(__instance, Bomb, out __state);

        [HarmonyPatch(typeof(B001Fireball), "Update")]
        [HarmonyFinalizer]
        static void BombMoved(B001Fireball __instance, Vector3? __state) => Steered(__instance, __state);

        [HarmonyPatch(typeof(B001TrackingLaser), "Update")]
        [HarmonyPrefix]
        static bool EmitterMoving(B001TrackingLaser __instance, out Vector3? __state) => Steer(__instance, Emitter, out __state);

        [HarmonyPatch(typeof(B001TrackingLaser), "Update")]
        [HarmonyFinalizer]
        static void EmitterMoved(B001TrackingLaser __instance, Vector3? __state) => Steered(__instance, __state);

        [HarmonyPatch(typeof(B001Fireball), "OnDisable")]
        [HarmonyPostfix]
        static void BombGone(B001Fireball __instance) => chasers.Remove(__instance.GetInstanceID());

        [HarmonyPatch(typeof(B001TrackingLaser), "OnDisable")]
        [HarmonyPostfix]
        static void EmitterGone(B001TrackingLaser __instance) => chasers.Remove(__instance.GetInstanceID());

        static bool Steer(Component thing, byte kind, out Vector3? moved)
        {
            moved = null;
            if (link == null || !Rush.Together || !Attacks.Fighting("B001R")) return true;
            try
            {
                int id = thing.GetInstanceID();
                if (!chasers.TryGetValue(id, out var chaser))
                {
                    int seed = Attacks.Seed;
                    counts.TryGetValue((seed, kind), out var index);
                    counts[(seed, kind)] = (byte)(index + 1);
                    chasers[id] = chaser = new Chaser { Key = (seed, kind, index) };
                }
                if (!Rush.Hosting && Summons.HostHere && paths.TryGetValue(chaser.Key, out var path))
                {
                    Follow(thing.transform, path);
                    return false;
                }
                if (Nearest(thing.transform.position, kind) is Vector2 there) moved = Attacks.Aim(there);
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Homing: " + e.Message); }
            return true;
        }

        static void Steered(Component thing, Vector3? moved)
        {
            Attacks.Restore(moved);
            if (link == null || !Rush.Hosting || !chasers.TryGetValue(thing.GetInstanceID(), out var chaser)) return;
            float now = Time.unscaledTime;
            if (now < chaser.Sent + Every) return;
            chaser.Sent = now;
            var at = thing.transform.position;
            link.Send(new Chase
            {
                Seed = chaser.Key.Seed, Kind = chaser.Key.Kind, Index = chaser.Key.Index, Time = now,
                X = at.x, Y = at.y, Angle = thing.transform.eulerAngles.z
            });
        }

        static void Follow(Transform thing, Path path)
        {
            while (path.Waiting.Count > 0 && Time.unscaledTime >= path.Waiting.Peek().Due) path.Now = path.Waiting.Dequeue().Chase;
            if (!(path.Now is Chase chase)) return;
            var target = new Vector3(chase.X, chase.Y, thing.position.z);
            thing.position = Vector3.Lerp(thing.position, target, Time.deltaTime * 25);
            thing.rotation = Quaternion.Euler(0, 0, chase.Angle);
        }

        static Vector2? Nearest(Vector2 from, byte kind)
        {
            var player = PlayerMovement.Instance;
            if (player == null || player.sr == null) return null;
            float Away(Vector2 to) => kind == Emitter ? Mathf.Abs(to.x - from.x) : Vector2.Distance(from, to);
            float nearest = Spectate.Down ? float.MaxValue : Away(player.sr.transform.position);
            Vector2? found = null;
            foreach (var id in link.Players)
            {
                if (!(Attacks.Where(id) is Vector2 there) || Away(there) >= nearest) continue;
                nearest = Away(there);
                found = there;
            }
            return found;
        }
    }
}
