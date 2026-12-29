using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopTool
{
    static class Mobs
    {
        static readonly Dictionary<int, Monster> known = new();
        static readonly Dictionary<int, float> gone = new();
        static readonly Dictionary<int, Monster> matched = new();
        static readonly Dictionary<int, Mob> targets = new();
        static readonly Dictionary<int, Motion> paths = new();
        static readonly Dictionary<int, Vector2> offsets = new();
        static readonly Dictionary<System.IntPtr, float> alone = new();
        static float nextSend, heard;
        static readonly HashSet<System.IntPtr> shielded = new(), finished = new();
        static bool complete;
        static string scene = "";

        static bool Usable(Monster m) => m != null && m.gameObject.activeInHierarchy && m.currentHp > 0;

        internal static void Update(Link link)
        {
            var now = SceneManager.GetActiveScene().name;
            if (now != scene) { Clear(); scene = now; }
            if (Rush.Hosting) Report(link);
            else Follow();
        }

        static void Report(Link link)
        {
            if (Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + 0.05f;
            var list = new List<Mob>();
            foreach (var m in Monsters.All())
                if (Usable(m)) known[m.GetInstanceID()] = m;
            foreach (var pair in known)
            {
                var m = pair.Value;
                if (list.Count >= Link.MostMobs) break;
                if (m == null) continue;
                var chief = m.TryCast<BossMonster>();
                bool dead = chief != null ? Attacks.IsDead(m) : m.currentHp <= 0;
                if (!dead && !m.gameObject.activeInHierarchy) continue;
                if (!dead) gone.Remove(pair.Key);
                else
                {
                    if (!gone.TryGetValue(pair.Key, out var until)) gone[pair.Key] = until = Time.unscaledTime + 2;
                    if (Time.unscaledTime > until) continue;
                }
                var at = m.transform.position;
                list.Add(new Mob { Id = pair.Key, Name = Monsters.Name(m), X = at.x, Y = at.y, Facing = Mathf.Sign(m.transform.localScale.x), Dead = dead, Invincible = chief != null && !dead && m.CheckIsInvincibility() });
            }
            link.Send(new Crowd { Scene = scene, Time = Time.unscaledTimeAsDouble, Mobs = list.ToArray() });
        }

        internal static void Arrived(Crowd crowd)
        {
            if (Rush.Hosting || crowd.Scene != SceneManager.GetActiveScene().name) return;
            if (scene != crowd.Scene) { Clear(); scene = crowd.Scene; }
            heard = Time.unscaledTime;

            var present = new HashSet<int>();
            foreach (var mob in crowd.Mobs) present.Add(mob.Id);
            foreach (var id in new List<int>(matched.Keys))
                if (!present.Contains(id) || matched[id] == null) matched.Remove(id);
            targets.Clear();

            complete = crowd.Mobs.Length < Link.MostMobs;
            foreach (var mob in crowd.Mobs)
                if (!mob.Dead && matched.TryGetValue(mob.Id, out var old) && !Usable(old)) matched.Remove(mob.Id);

            var taken = new HashSet<int>();
            foreach (var m in matched.Values) taken.Add(m.GetInstanceID());
            foreach (var mob in crowd.Mobs)
            {
                if (!matched.TryGetValue(mob.Id, out var m))
                {
                    if (mob.Dead) continue;
                    var at = new Vector2(mob.X, mob.Y);
                    float nearest = float.MaxValue;
                    foreach (var other in Monsters.All())
                    {
                        if (!Usable(other) || other.name != mob.Name || taken.Contains(other.GetInstanceID())) continue;
                        float away = Vector2.Distance(other.transform.position, at);
                        if (away < nearest) { m = other; nearest = away; }
                    }
                    if (m == null) continue;
                    matched[mob.Id] = m;
                    taken.Add(m.GetInstanceID());
                }
                if (mob.Dead)
                {
                    if (m.TryCast<BossMonster>() == null) { if (Usable(m)) Hits.Finish(m); }
                    else if (m.gameObject.activeInHierarchy && !Attacks.IsDead(m) && finished.Add(m.Pointer)) Hits.Finish(m);
                }
                else
                {
                    targets[mob.Id] = mob;
                    if (m.TryCast<BossMonster>() == null) continue;
                    Shield(m, mob.Invincible);
                    if (!paths.TryGetValue(mob.Id, out var path)) paths[mob.Id] = path = new Motion();
                    path.Add(new State { Time = crowd.Time, X = mob.X, Y = mob.Y, Scene = crowd.Scene }, Time.unscaledTimeAsDouble);
                }
            }
        }

        static void Shield(Monster boss, bool on)
        {
            if (!Attacks.Leads(boss))
            {
                if (shielded.Remove(boss.Pointer)) boss.SetInvincibility(false);
                return;
            }
            if (boss.CheckIsInvincibility() != on) boss.SetInvincibility(on);
            if (on) shielded.Add(boss.Pointer);
            else shielded.Remove(boss.Pointer);
        }

        static void Follow()
        {
            if (!Summons.HostHere || Time.unscaledTime - heard > 1) return;
            Leftovers();
            float step = 1 - Mathf.Exp(-12 * Time.deltaTime);
            foreach (var pair in targets)
            {
                if (!matched.TryGetValue(pair.Key, out var m) || !Usable(m)) continue;
                var at = m.transform.position;
                var to = new Vector3(pair.Value.X, pair.Value.Y, at.z);
                if (Monsters.IsBoss(m))
                {
                    if (!FollowBoss(pair.Key, m)) continue;
                }
                else m.transform.position = Vector2.Distance(at, to) > 4 ? to : Vector3.Lerp(at, to, step);
                var size = m.transform.localScale;
                m.transform.localScale = new Vector3(Mathf.Abs(size.x) * pair.Value.Facing, size.y, size.z);
            }
        }

        static bool FollowBoss(int id, Monster boss)
        {
            if (!paths.TryGetValue(id, out var path) || !path.At(Time.unscaledTimeAsDouble, out var from, out var to, out var between))
                return false;
            var target = new Vector2(Mathf.Lerp(from.X, to.X, between), Mathf.Lerp(from.Y, to.Y, between));
            var at = boss.transform.position;
            Vector2 away = (Vector2)at - target;
            if (Attacks.Leads(boss) && boss.IsAttacking && away.magnitude <= 2)
            {
                offsets[id] = away;
                return false;
            }
            offsets.TryGetValue(id, out var offset);
            offset *= Mathf.Exp(-10 * Time.deltaTime);
            offsets[id] = offset;
            var next = target + offset;
            boss.transform.position = new Vector3(next.x, next.y, at.z);
            var body = boss.GetComponent<Rigidbody2D>();
            if (body != null) body.position = next;
            return true;
        }

        static void Leftovers()
        {
            if (!Rush.Together || !complete) { alone.Clear(); return; }
            foreach (var m in Monsters.All())
            {
                if (m == null) continue;
                if (!Usable(m) || m.TryCast<BossMonster>() != null || !m.name.StartsWith("M") || IdOf(m) != 0)
                {
                    alone.Remove(m.Pointer);
                    continue;
                }
                if (!alone.TryGetValue(m.Pointer, out var since)) alone[m.Pointer] = Time.unscaledTime;
                else if (Time.unscaledTime - since > 3)
                {
                    alone.Remove(m.Pointer);
                    Plugin.Logger.LogInfo($"Leftover minion the host does not have: {m.name}");
                    Hits.Finish(m);
                }
            }
        }

        internal static int IdOf(Monster monster)
        {
            if (Rush.Hosting) return monster.GetInstanceID();
            foreach (var pair in matched)
                if (pair.Value != null && pair.Value.Pointer == monster.Pointer) return pair.Key;
            return 0;
        }

        internal static Monster Find(int id)
        {
            if (id == 0) return null;
            if (!Rush.Hosting) return matched.TryGetValue(id, out var m) ? m : null;
            return known.TryGetValue(id, out var own) ? own : null;
        }

        internal static void Clear()
        {
            Monsters.Forget();
            known.Clear();
            gone.Clear();
            matched.Clear();
            targets.Clear();
            paths.Clear();
            offsets.Clear();
            alone.Clear();
            shielded.Clear();
            finished.Clear();
        }
    }
}
