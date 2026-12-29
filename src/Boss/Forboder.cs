using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Body = NSP.E002R;

namespace CoopTool
{
    static class Forboder
    {
        const int Platforms = 8;

        internal static bool Teleporting { get; private set; }

        static System.IntPtr seen;
        static readonly List<(SpriteRenderer Sprite, float Alpha)> solid = new();

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            var steps = typeof(Body).GetNestedTypes(AccessTools.all)
                .FirstOrDefault(t => t.Name.Contains("MoveToPlatformAndResolveFlamePenalty"));
            var move = steps == null ? null : AccessTools.Method(steps, "MoveNext");
            if (move == null) throw new System.MissingMethodException("Forboder's teleport was not found");
            harmony.Patch(move, prefix: new HarmonyMethod(typeof(Forboder), nameof(Entering)),
                finalizer: new HarmonyMethod(typeof(Forboder), nameof(Leaving)));
        }

        static void Entering() => Teleporting = true;
        static void Leaving() => Teleporting = false;

        internal static void Found(Monster boss)
        {
            if (boss == null || boss.TryCast<Body>() == null || boss.Pointer == seen) return;
            seen = boss.Pointer;
            solid.Clear();
            foreach (var sprite in boss.GetComponentsInChildren<SpriteRenderer>(true))
                if (sprite.color.a >= 0.99f) solid.Add((sprite, sprite.color.a));
        }

        internal static void Show(Monster boss)
        {
            if (boss == null || boss.Pointer != seen) return;
            foreach (var (sprite, alpha) in solid)
            {
                if (sprite == null) continue;
                var color = sprite.color;
                color.a = alpha;
                sprite.color = color;
            }
        }

        internal static (int Platform, int Flames) Read(Monster boss)
        {
            var body = boss.TryCast<Body>();
            if (body == null) return (-1, 0);
            int flames = 0;
            for (int i = 0; i < Platforms; i++)
                if (body.IsRoadFlamePlatform(i)) flames |= 1 << i;
            return (body.CurrentPlatformIndex, flames);
        }

        internal static void Apply(Monster boss, int platform, int flames)
        {
            var body = boss.TryCast<Body>();
            if (body == null || platform < 0) return;
            var (_, now) = Read(boss);
            body.SetCurrentPlatformIndex(platform);
            if (now == flames) return;
            body.RemoveRoadFlames();
            for (int i = 0; i < Platforms; i++)
                if ((flames & (1 << i)) != 0) body.ActivateRoadFlameAtPlatform(i);
        }
    }
}
