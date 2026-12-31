using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CoopTool
{
    static partial class Duel
    {
        internal static void Fight(Func<byte, GameObject> ghostOf)
        {
            ghosts = ghostOf;
            mark = null;
            if (link == null || rules.Now != DuelRules.Phase.Duelling) { OpponentBar.Hide(); return; }
            OpponentBar.Show(link.TryState(rules.Other, out var friend) ? friend.Health : null);
            OpponentBar.Cooldowns(theirDash, theirSkill, theirIcon);
            var ghost = ghostOf(rules.Other);
            if (ghost == null || !link.TryState(rules.Other, out var state) || state.Down) return;
            float height = state.Head > 0.2f ? Mathf.Min(state.Head, 3) : 1;
            var middle = (Vector2)ghost.transform.position + new Vector2(0, height / 2);
            var body = new Bounds(middle, new Vector3(Width, height, 1));
            mark = (ghost.transform.position, middle);
            opponent = body;
            light = 0;
            heavy = false;
            touching.Clear();
            var inside = new HashSet<int>();
            var found = new List<Collider2D>();
            foreach (var other in Physics2D.OverlapBoxAll(middle, new Vector2(Width, height), 0))
            {
                if (other == null) continue;
                inside.Add(other.GetInstanceID());
                found.Add(other);
            }
            Shots.Step(body, inside, Strength, (name, strength) => Count(name, strength));
            Flights(body);
            foreach (var other in found)
            {
                if (Shots.Has(other.transform)) continue;
                float strength = Strength(other);
                Touch(other, strength, "touching");
            }
            (touched, touching) = (touching, touched);
            if (heavy) outgoing = (byte)(Tenths(Heavy) | Unpaused);
            else if (light > 0) outgoing = Tenths(light);
            else return;
            rules.Strike();
            outgoing = 0;
        }

        static byte Tenths(float strength) => (byte)Mathf.Clamp(Mathf.RoundToInt(strength * 10), 1, Unpaused - 1);

        static void Touch(Collider2D part, float strength, string how)
        {
            if (strength <= 0) return;
            int id = part.GetInstanceID();
            touching.Add(id);
            if (!touched.Contains(id))
                Count($"{part.name}, {how}, hit area {Area(part.bounds)}, opponent seen at {Area(opponent)}", strength);
        }

        static Bounds opponent;

        static string Area(Bounds b) => $"x {b.min.x:0.00}..{b.max.x:0.00} y {b.min.y:0.00}..{b.max.y:0.00}";

        static void Count(string name, float strength)
        {
            Plugin.Logger.LogInfo($"Duel hit: {name}, strength {strength:0.##}");
            if (strength >= Heavy) heavy = true;
            else light = Mathf.Max(light, strength);
        }

        static void Flights(Bounds body)
        {
            moved.Clear();
            foreach (var shot in UnityEngine.Object.FindObjectsOfType<PlayerProjectileAttack>())
                if (shot != null) Flight(shot.gameObject, body);
            foreach (var made in spawned.Values)
                if (made != null && made.activeInHierarchy) Flight(made, body);
            (shots, moved) = (moved, shots);
        }

        static void Flight(GameObject made, Bounds body)
        {
            var player = PlayerMovement.Instance;
            if (Shots.Has(made.transform) || (player != null && made.transform.IsChildOf(player.transform))) return;
            foreach (var part in made.GetComponentsInChildren<Collider2D>())
            {
                if (!part.enabled) continue;
                float strength = Strength(part);
                if (strength > 0 && Crossed(part.GetInstanceID(), part.bounds.center, body))
                    Touch(part, strength, "flying past");
            }
        }

        static bool Crossed(int id, Vector2 now, Bounds body)
        {
            moved[id] = now;
            if (!shots.TryGetValue(id, out var before)) return false;
            var path = now - before;
            float length = path.magnitude;
            return length >= 0.01f && length <= Mathf.Max(1, 60 * Time.deltaTime) &&
                body.IntersectRay(new Ray(before, path / length), out var distance) && distance <= length;
        }

        [HarmonyPatch(typeof(PlayerWeaponScript), "SetProjectileAttack")]
        [HarmonyPostfix]
        static void Fired(GameObject __result)
        {
            if (rules.Now != DuelRules.Phase.Duelling || __result == null) return;
            spawned[__result.GetInstanceID()] = __result;
        }

        internal static float Strength(Collider2D c)
        {
            if (On<WeaponSkillDamage>(c) != null || On<SpecialAttackColl>(c) != null) return 2;
            if (On<SkillDamage>(c) != null) return 1.5f;
            var shot = On<PlayerProjectileAttack>(c);
            if (shot != null) return Scaled(shot.GetNormalDamageMag());
            var normal = On<TakeNormalDamage>(c);
            if (normal != null) return Scaled(normal.GetDamageMag());
            bool other = On<PlayerAttackColl>(c) != null || On<TakeTagDamage>(c) != null ||
                On<TakeTagByArtifactDamage>(c) != null || On<WizardNormalAttack>(c) != null ||
                On<CharacterProjectile>(c) != null || On<GunslingerWS005Bullet>(c) != null ||
                On<NSP.P21W01NormalAttack>(c) != null;
            return other ? 0.5f : 0;
        }

        static T On<T>(Collider2D c) where T : Component
        {
            var own = c.GetComponent<T>();
            if (own != null) return own;
            var body = c.attachedRigidbody;
            return body != null ? body.GetComponent<T>() : null;
        }

                static float Scaled(float multiplier) => 0.5f * (multiplier > 0 ? Mathf.Clamp(multiplier, 0.5f, 2) : 1);

        static void Landed()
        {
            var ghost = ghosts?.Invoke(rules.Other);
            var player = PlayerMovement.Instance;
            if (ghost == null || player == null) return;
            Sparks.At(ghost.transform.position + new Vector3(0, 0.6f, 0), player.sr);
            if (incoming > 0) GameManager.DamageCanvas.MakeDamageText(incoming, Color.white, ghost.transform.position + Vector3.up, false);
        }

        static void Hurt()
        {
            var player = PlayerMovement.Instance;
            if (player == null || fallen || !Here || Time.unscaledTime < opening || Time.unscaledTime >= ends) return;
            bool unpaused = (incoming & Unpaused) != 0;
            if (Time.unscaledTime < (unpaused ? safeHeavy : safe)) return;
            bool countered = Countered();
            if (!countered && player.CheckIsInvincibility()) return;
            // A blocked hit starts the same pause, so that one swing is not asked about twice.
            if (unpaused) safeHeavy = Time.unscaledTime + HeavyGap;
            else safe = Time.unscaledTime + Safe;
            if (countered || Shielded())
            {
                Plugin.Logger.LogInfo("Duel hit blocked by the character's defence");
                return;
            }
            // To compare with "opponent seen at" in the attacker's log.
            var feet = player.sr.transform.position;
            Plugin.Logger.LogInfo($"Duel hurt: I was at x {feet.x:0.00} y {feet.y:0.00}");
            int halves = Mathf.Max(1, (int)((incoming & (Unpaused - 1)) / 10f + 0.5f));
            for (int i = 0; i < halves && !DuelHealth.Out; i++)
            {
                DuelHealth.Hit();
                player.SetNotInvincibility();
            }
            GameManager.DamageCanvas.MakeDamageText(halves, Color.red, player.transform.position + Vector3.up, false);
            player.HitsImage(1);
            player.Hit_sfx();
            Sparks.At(player.transform.position + new Vector3(0, 0.6f, 0), player.sr);
            outgoing = (byte)Mathf.Min(halves, 255);
            rules.Took();
            outgoing = 0;
            if (DuelHealth.Out) Defeated();
            else
            {
                player.PlayHitAni();
                flinching = true;
                flinched = Time.unscaledTime + Flinch;
            }
        }
    }
}
