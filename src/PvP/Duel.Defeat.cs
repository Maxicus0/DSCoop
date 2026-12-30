using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopTool
{
    static partial class Duel
    {
        static void Recover()
        {
            if (!flinching || Time.unscaledTime < flinched) return;
            flinching = false;
            if (!fallen) PlayerMovement.Instance?.SetPlayAnimation((PlayerMovement.STATE)0, true);
        }

        [HarmonyPatch(typeof(PlayerMovement), "SetPlayAnimation")]
        [HarmonyPrefix]
        static bool Animating(PlayerMovement.STATE __0) => fallen ? (int)__0 == 9 : !flinching || (int)__0 == 8;

        [HarmonyPatch(typeof(PlayerHPIcon), "LowHP")]
        [HarmonyPrefix]
        static void Warning(ref bool __0)
        {
            if (DuelHealth.Active) __0 = false;
        }

        [HarmonyPatch(typeof(PlayerMovement), "CheckPlayerDead")]
        [HarmonyPrefix]
        static bool Dying() => !DuelHealth.Active;

        static void Defeated()
        {
            if (fallen) return;
            DuelHealth.End();
            var player = PlayerMovement.Instance;
            fallen = true;
            flinching = false;
            fellIn = SceneManager.GetActiveScene().name;
            upAt = Time.unscaledTime + DownFor;
            lain = 0;
            death = 0;
            posed = null;
            facing.Clear();
            if (player != null && player.sr != null)
            {
                lies = Grounded(player);
                mirrored = player.sr.flipX;
                for (var part = player.sr.transform; part != null; part = part.parent)
                {
                    facing.Add((part, part.localScale, part.localRotation));
                    if (part == player.transform) break;
                }
            }
            rules.Fall();
        }

        static Vector3 Grounded(PlayerMovement player)
        {
            var at = player.transform.position;
            var body = player.GetComponent<Collider2D>();
            float feet = body != null && body.enabled ? body.bounds.min.y : at.y;
            float floor = float.MinValue;
            foreach (var hit in Physics2D.RaycastAll(new Vector2(at.x, feet + 0.3f), Vector2.down, 40))
                if (hit.collider != null && !hit.collider.isTrigger && hit.collider.CompareTag("Ground"))
                    floor = Mathf.Max(floor, hit.point.y);
            if (floor > float.MinValue) at.y -= feet - floor;
            return at;
        }

        internal static void Pose()
        {
            var player = PlayerMovement.Instance;
            if (!fallen || player == null) return;
            player.transform.position = lies;
            foreach (var (part, scale, turn) in facing)
            {
                if (part == null) continue;
                part.localScale = scale;
                part.localRotation = turn;
            }
            if (player.sr != null) player.sr.flipX = mirrored;
        }

        static void LieDown()
        {
            var player = PlayerMovement.Instance;
            if (player == null || Time.unscaledTime >= upAt || SceneManager.GetActiveScene().name != fellIn) { GetUp(); return; }
            player.transform.position = lies;
            if (posed == null)
            {
                player.SetPlayAnimation((PlayerMovement.STATE)9, true);
                posed = player.Anim;
                return;
            }
            lain += Time.unscaledDeltaTime;
            if (lain <= 0.05f) return;
            var state = posed.GetCurrentAnimatorStateInfo(0);
            if (death == 0) death = state.shortNameHash;
            else if (state.shortNameHash != death) { posed.speed = 1; posed.Play(death, 0, 0f); }
            else if (lain > 0.2f && state.normalizedTime >= 0.95f) posed.speed = 0;
        }

        static void GetUp()
        {
            if (!fallen) return;
            fallen = false;
            if (posed != null) posed.speed = 1;
            posed = null;
            PlayerMovement.Instance?.SetPlayAnimation((PlayerMovement.STATE)0, true);
        }
    }
}
