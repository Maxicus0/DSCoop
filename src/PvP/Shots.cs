using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CoopTool
{
    static class Shots
    {
        sealed class Shot
        {
            public GameObject Made;
            public Vector2 Last;
            public bool Spent;
        }

        static readonly Dictionary<int, Shot> flying = new();
        static readonly List<GameObject> taken = new();
        static readonly List<int> gone = new();
        static int making, aiming;
        static readonly List<Bounds> searched = new();
        static int searchedAt;

        internal static void Clear()
        {
            flying.Clear();
            taken.Clear();
            searched.Clear();
            making = aiming = 0;
        }

        internal static bool Has(Transform part)
        {
            foreach (var shot in flying.Values)
                if (shot.Made != null && shot.Made.activeInHierarchy && part.IsChildOf(shot.Made.transform)) return true;
            return false;
        }

        [HarmonyPatch(typeof(PlayerWeaponScript), "SetProjectileEffect")]
        [HarmonyPrefix]
        static void Effect() => Open();

        [HarmonyPatch(typeof(PlayerWeaponScript), "SetProjectileEffect")]
        [HarmonyFinalizer]
        static void EffectMade() => Close();

        [HarmonyPatch(typeof(PlayerWeaponScript), "CreateHitscanEffect")]
        [HarmonyPrefix]
        static void Hitscan() => Aim();

        [HarmonyPatch(typeof(PlayerWeaponScript), "CreateHitscanEffect")]
        [HarmonyFinalizer]
        static void HitscanMade() => Aimed();

        [HarmonyPatch(typeof(PlayerWeaponScript), "CreateAreaHitscanEffect")]
        [HarmonyPrefix]
        static void AreaHitscan() => Aim();

        [HarmonyPatch(typeof(PlayerWeaponScript), "CreateAreaHitscanEffect")]
        [HarmonyFinalizer]
        static void AreaHitscanMade() => Aimed();

        static void Aim()
        {
            if (Duel.Fighting) aiming++;
            Open();
        }

        static void Aimed()
        {
            if (aiming > 0) aiming--;
            Close();
        }

        [HarmonyPatch(typeof(GameManager), "SearchColliders", new[] { typeof(Vector2), typeof(Vector2), typeof(int), typeof(Il2CppSystem.Collections.Generic.List<Collider2D>) })]
        [HarmonyPrefix]
        static void Searched(Vector2 __0, Vector2 __1)
        {
            if (aiming == 0) return;
            if (searchedAt != Time.frameCount) searched.Clear();
            searchedAt = Time.frameCount;
            searched.Add(new Bounds(__0, new Vector3(Mathf.Abs(__1.x), Mathf.Abs(__1.y), 1)));
        }

        static void Open()
        {
            if (Duel.Marksman) making++;
        }

        static void Close()
        {
            if (making > 0 && --making == 0) Launch();
        }

        [HarmonyPatch(typeof(ObjectPoolManager), "Rent")]
        [HarmonyPostfix]
        static void Rented(GameObject __result)
        {
            if (making > 0 && __result != null) taken.Add(__result);
        }

        static void Launch()
        {
            var player = PlayerMovement.Instance;
            foreach (var made in taken)
            {
                if (made == null || player == null) continue;
                flying[made.GetInstanceID()] = new Shot
                {
                    Made = made,
                    Last = new Vector2(player.transform.position.x, made.transform.position.y)
                };
            }
            taken.Clear();
        }

        internal static void Step(Bounds body, HashSet<int> inside, Func<Collider2D, float> strength, Action<string, float> hit)
        {
            gone.Clear();
            foreach (var (id, shot) in flying)
            {
                if (shot.Made == null || !shot.Made.activeInHierarchy) { gone.Add(id); continue; }
                Vector2 now = shot.Made.transform.position;
                var path = now - shot.Last;
                float length = path.magnitude;
                bool crossed = length >= 0.01f && length <= 8 &&
                    body.IntersectRay(new Ray(shot.Last, path / length), out var distance) && distance <= length;
                shot.Last = now;
                if (shot.Spent) continue;
                float power = 0;
                foreach (var part in shot.Made.GetComponentsInChildren<Collider2D>())
                    if (part.enabled && (crossed || inside.Contains(part.GetInstanceID())))
                        power = Mathf.Max(power, strength(part));
                if (power <= 0) continue;
                shot.Spent = true;
                hit(shot.Made.name + ", shot", power);
            }
            foreach (var id in gone) flying.Remove(id);
            if (Time.frameCount - searchedAt <= 1)
                foreach (var area in searched)
                    if (Overlaps(area, body))
                    {
                        hit($"shot area {area.size.x:0.0} x {area.size.y:0.0}", 0.5f);
                        break;
                    }
            searched.Clear();
        }

        static bool Overlaps(Bounds a, Bounds b) =>
            a.min.x <= b.max.x && a.max.x >= b.min.x && a.min.y <= b.max.y && a.max.y >= b.min.y;
    }
}
