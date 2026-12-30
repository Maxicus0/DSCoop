using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopTool
{
    static class Moves
    {
        sealed class Seen
        {
            public int State, Remote, Reported;
            public bool Reached;
            public float Until;
        }

        static readonly Dictionary<int, Seen> seen = new();

        static readonly HashSet<int> quiet = new()
        {
            Animator.StringToHash("Idle"), Animator.StringToHash("Walk"),
            Animator.StringToHash("Run"), Animator.StringToHash("Move")
        };
        static readonly int flinch = Animator.StringToHash("Hit");

        static readonly HashSet<string> noted = new();
        static readonly HashSet<int> looked = new();

        static Animator Animation(Monster monster)
        {
            var anim = monster.GetAnim;
            return anim != null ? anim : monster.GetComponentInChildren<Animator>();
        }

        public static void Watch()
        {
            if (Hits.Dealt == null) return;
            foreach (var monster in Monsters.All())
            {
                if (monster == null || !monster.gameObject.activeInHierarchy || Monsters.IsBoss(monster)) continue;
                var anim = Animation(monster);
                if (looked.Add(monster.GetInstanceID()) && noted.Add(Monsters.Name(monster)))
                    Plugin.Logger.LogInfo(anim == null ? $"No animator on {monster.name}" : $"Watching {monster.name}: animator on {anim.name}");
                if (anim == null) continue;
                int now = anim.GetCurrentAnimatorStateInfo(0).shortNameHash;
                if (!seen.TryGetValue(monster.GetInstanceID(), out var s))
                {
                    seen[monster.GetInstanceID()] = new Seen { State = now };
                    continue;
                }
                bool changed = now != s.State;
                s.State = now;
                if (s.Remote != 0)
                {
                    if (now == s.Remote) { s.Reached = true; continue; }
                    if (!s.Reached && Time.unscaledTime < s.Until) continue;
                    s.Remote = 0;
                    continue;
                }
                if (!changed) continue;
                bool notable = now != flinch && !quiet.Contains(now);
                if (!notable && (s.Reported == 0 || now == flinch)) { s.Reported = 0; continue; }
                var at = monster.transform.position;
                Hits.Dealt(new Hit
                {
                    Scene = SceneManager.GetActiveScene().name, Target = Monsters.Name(monster), X = at.x, Y = at.y,
                    Anim = now, From = s.Reported, Id = Mobs.IdOf(monster)
                });
                s.Reported = notable ? now : 0;
            }
        }

        public static void Play(Monster monster, Hit move)
        {
            var anim = Animation(monster);
            if (anim == null || monster.IsAttacking) return;
            int now = anim.GetCurrentAnimatorStateInfo(0).shortNameHash;
            bool ending = quiet.Contains(move.Anim);
            if (now == move.Anim || (ending && now != move.From)) return;
            if (!anim.HasState(0, move.Anim)) return;
            anim.Play(move.Anim, 0, 0f);
            if (!seen.TryGetValue(monster.GetInstanceID(), out var s))
                seen[monster.GetInstanceID()] = s = new Seen { State = now };
            s.Remote = move.Anim;
            s.Reached = false;
            s.Until = Time.unscaledTime + 0.5f;
            s.Reported = 0;
        }

        public static void Clear()
        {
            seen.Clear();
            looked.Clear();
        }
    }
}
