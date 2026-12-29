using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopTool
{
    static class Hits
    {
        internal static Action<Hit> Dealt;
        static readonly System.Collections.Generic.Dictionary<int, long> taken = new();
        static bool applying, killing;
        static readonly System.Collections.Generic.Dictionary<int, double> carried = new();

        static bool HostsOwn => Forboder.Teleporting && Rush.Together && !Rush.Hosting && Summons.HostHere;

        [HarmonyPatch(typeof(Monster), "ApplyDamageToCurrentHealth")]
        [HarmonyPrefix]
        static void Before(Monster __instance, ref int __0, out (int Hp, int Raw) __state)
        {
            __state = (__instance.currentHp, __0);
            if (HostsOwn) { __0 = 0; return; }
            if (killing || Rush.Toughness <= 1 || __0 <= 0 || __instance.TryCast<BossMonster>() == null) return;
            int id = __instance.GetInstanceID();
            carried.TryGetValue(id, out var rest);
            double damage = __0 / (double)Rush.Toughness + rest;
            __0 = (int)damage;
            carried[id] = damage - __0;
        }

        [HarmonyPatch(typeof(Monster), "ApplyDamageToCurrentHealth")]
        [HarmonyPostfix]
        static void After(Monster __instance, (int Hp, int Raw) __state)
        {
            if (applying || Dealt == null || HostsOwn) return;
            int now = __instance.currentHp;
            if (now <= 0) taken.Remove(__instance.GetInstanceID());
            var at = __instance.transform.position;
            Dealt(new Hit
            {
                Scene = SceneManager.GetActiveScene().name, Target = __instance.name,
                X = at.x, Y = at.y, Id = Mobs.IdOf(__instance), Damage = __state.Raw, Lethal = __state.Hp > 0 && now <= 0
            });
        }

        internal static void Forget()
        {
            carried.Clear();
            taken.Clear();
        }

        internal static void Apply(Hit hit)
        {
            if (hit.Scene != SceneManager.GetActiveScene().name || (hit.Damage <= 0 && hit.Anim == 0)) return;
            Monster best = null;
            float distance = 3;
            var same = Mobs.Find(hit.Id);
            if (hit.Lethal && same != null && !same.gameObject.activeInHierarchy)
            {
                Try("damage number", () => Number(hit.Damage, new Vector3(hit.X, hit.Y + 0.5f, 0)));
                return;
            }
            if (same != null && same.gameObject.activeInHierarchy) best = same;
            else foreach (var monster in Monsters.All())
            {
                if (monster == null || !monster.gameObject.activeInHierarchy || monster.name != hit.Target) continue;
                float away = Vector2.Distance(monster.transform.position, new Vector2(hit.X, hit.Y));
                if (monster.TryCast<BossMonster>() != null) away = Math.Min(away, distance);
                if (away <= distance) { best = monster; distance = away; }
            }
            if (best == null)
            {
                if (hit.Lethal) Try("damage number", () => Number(hit.Damage, new Vector3(hit.X, hit.Y + 0.5f, 0)));
                int named = 0;
                foreach (var monster in Monsters.All())
                    if (monster != null && monster.gameObject.activeInHierarchy && monster.name == hit.Target) named++;
                Plugin.Logger.LogWarning($"Friend's hit: {hit.Damage}, but no {hit.Target} near ({hit.X:0.0}, {hit.Y:0.0}); id {hit.Id}, lethal {hit.Lethal}, {named} of that name here");
                return;
            }
            if (hit.Anim != 0) { Try("monster move", () => Moves.Play(best, hit)); return; }
            int before = best.currentHp;
            if (hit.Lethal && best.TryCast<NSP.B102>() != null && best.CheckIsInvincibility()) return;
            if (hit.Lethal && !(Rush.Hosting && Locked(best)))
            {
                Try("damage number", () => Number(hit.Damage, best.GetDamagePos()));
                if (before > 0) Try("death", () => Kill(best, before));
                return;
            }
            double scale = best.TryCast<BossMonster>() != null ? Rush.Toughness : 1;
            int amount = (int)Math.Min(hit.Damage, Math.Max(before - 1, 0) * scale);
            applying = true;
            try { best.ApplyDamageToCurrentHealth(amount); }
            finally { applying = false; }
            int key = best.GetInstanceID();
            taken.TryGetValue(key, out var sum);
            taken[key] = sum + before - best.currentHp;
            Show(best, hit.Damage);
        }

        internal static void Finish(Monster monster) => Try("death", () => Kill(monster, monster.currentHp));

        static void Kill(Monster boss, int remaining)
        {
            applying = killing = true;
            try
            {
                if (!Rush.Hosting && boss.TryCast<BossMonster>() != null) Try("unlock", () => Unlock(boss));
                boss.ApplyDamageToCurrentHealth(remaining);
                boss.MonsterDead(new TakeDamageInfo(default(Types.DamageType)), false);
            }
            finally { applying = killing = false; }
            int id = boss.GetInstanceID();
            taken.TryGetValue(id, out var sum);
            taken.Remove(id);
            Plugin.Logger.LogInfo($"Friend killed {boss.name}, it had {remaining} HP left here, after {sum} HP taken by the friend's hits");
        }

        static bool Locked(Monster monster)
        {
            if (monster.TryCast<BossMonster>() == null) return false;
            var typed = Attacks.Typed(monster);
            var unlocked = typed.GetType().GetProperty("HasUnlockedDeath");
            return monster.CheckIsInvincibility() || (unlocked != null && !(bool)unlocked.GetValue(typed));
        }

        static void Unlock(Monster monster)
        {
            var typed = Attacks.Typed(monster);
            foreach (var name in new[] { "UnlockLastStand10", "UnlockLastStandDeath" })
                typed.GetType().GetMethod(name, Type.EmptyTypes)?.Invoke(typed, null);
            monster.SetInvincibility(false);
        }

        static void Show(Monster monster, int damage)
        {
            Try("hit animation", () =>
            {
                bool attacking = monster.IsAttacking, armoured = monster.CheckIsSuperArmor();
                if (attacking || armoured || monster.TryCast<BossMonster>() != null) return;
                monster.PlayHitAnimation();
                monster.StartOffHitAfterDelay(0.2f);
            });
            Try("damage number", () => Number(damage, monster.GetDamagePos()));
            Try("DPS panel", () =>
            {
                var checker = monster.GetComponent<NSP.PracticeDPSChecker>();
                if (checker == null) return;
                foreach (var field in typeof(NSP.PracticeDPSChecker).GetProperties())
                    if (field.PropertyType == typeof(NSP.PracticeDPSViewer))
                        (field.GetValue(checker) as NSP.PracticeDPSViewer)?.AddDamage(damage);
            });
        }

        static void Number(int damage, Vector3 at) =>
            GameManager.DamageCanvas.MakeDamageText(damage, new Color(0.45f, 0.85f, 1f, 1f), at, false);

        static void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Plugin.Logger.LogWarning($"Friend's hit, {what}: {e.Message}"); }
        }
    }
}
