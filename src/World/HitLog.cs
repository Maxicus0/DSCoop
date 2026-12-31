using System;
using System.Text;
using UnityEngine;

namespace CoopTool
{
    // For tracking down hits that should have missed: writes to the log what was touching a monster
    // when it took damage. Off unless HitLog is set in the config file.
    static class HitLog
    {
        internal static void Note(Monster monster, int damage, bool friends)
        {
            try
            {
                var player = PlayerMovement.Instance;
                if (player == null || damage <= 0) return;
                var at = (Vector2)monster.transform.position;
                var from = (Vector2)player.transform.position;
                var line = new StringBuilder($"HitLog: {(friends ? "friend's" : "own")} hit, {damage} on {monster.name} " +
                    $"at ({at.x:0.00}, {at.y:0.00}); you at ({from.x:0.00}, {from.y:0.00}), distance {Vector2.Distance(at, from):0.00}");
                if (!friends)
                {
                    int found = 0;
                    foreach (var body in monster.GetComponentsInChildren<Collider2D>())
                    {
                        if (!body.enabled) continue;
                        var area = body.bounds;
                        line.Append($"\n  monster's collider {Describe(body)}");
                        foreach (var other in Physics2D.OverlapBoxAll((Vector2)area.center, (Vector2)area.size, 0))
                        {
                            if (other == null || Duel.Strength(other) <= 0) continue;
                            line.Append($"\n    touched by {Describe(other)}");
                            found++;
                        }
                    }
                    if (found == 0) line.Append("\n  no attack collider is touching it: the damage was applied by code");
                }
                Plugin.Logger.LogInfo(line.ToString());
            }
            catch (Exception e) { Plugin.Logger.LogWarning("HitLog: " + e.Message); }
        }

        static string Describe(Collider2D collider)
        {
            var area = collider.bounds;
            var path = collider.name;
            for (var up = collider.transform.parent; up != null; up = up.parent) path = up.name + "/" + path;
            return $"{path}: middle ({area.center.x:0.00}, {area.center.y:0.00}), size {area.size.x:0.00} x {area.size.y:0.00}";
        }
    }
}
