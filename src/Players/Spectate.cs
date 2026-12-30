using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoopTool
{
    static class Spectate
    {
        internal static bool Down { get; private set; }

        static Link link;
        static byte watching;
        static State friend;
        static Play_UI held;
        static Transform followed;
        static string scene;
        static float alone, still;
        static Animator posed;
        static SpriteRenderer hidden;
        static readonly System.Collections.Generic.List<SpriteRenderer> hiddenParts = new();
        static Vector3 fell;
        static int death;

        [HarmonyPatch(typeof(PlayerMovement), "SetPlayAnimation")]
        [HarmonyPrefix]
        static bool Animating(PlayerMovement.STATE __0) => held == null || (int)__0 == 9;

        internal static bool Luring => hidden != null;

        static void Lure()
        {
            var player = PlayerMovement.Instance;
            if (!Rush.Hosting || still < 2.5f || player == null || player.sr == null) return;
            if (hidden == null)
            {
                fell = player.transform.position;
                hidden = player.sr;
            }
            foreach (var part in player.GetComponentsInChildren<SpriteRenderer>(true))
                if (part.enabled) { part.enabled = false; hiddenParts.Add(part); }
            hidden.enabled = false;
            var offset = player.transform.position - player.sr.transform.position;
            player.transform.position = new Vector3(friend.X + offset.x, friend.Y + offset.y, fell.z);
        }
        static bool releasing;

        static bool Fighting(byte id, out State state)
        {
            state = default;
            return link != null && link.TryState(id, out state) && !state.Down &&
                state.Scene == SceneManager.GetActiveScene().name;
        }

        internal static bool OthersFighting
        {
            get
            {
                if (link != null)
                    foreach (var id in link.Players)
                        if (Fighting(id, out _)) return true;
                return false;
            }
        }

        internal static void Fell()
        {
            Down = true;
            scene = SceneManager.GetActiveScene().name;
        }

        static bool FriendFighting()
        {
            if (Fighting(watching, out friend)) return true;
            if (link == null) return false;
            foreach (var id in link.Players)
                if (Fighting(id, out friend)) { watching = id; return true; }
            return false;
        }

        [HarmonyPatch(typeof(Play_UI), "PlayerDieStart")]
        [HarmonyPrefix]
        static bool Died(Play_UI __instance)
        {
            if (releasing || !Rush.Together) return true;
            Down = true;
            scene = SceneManager.GetActiveScene().name;
            if (!FriendFighting()) return true;
            held = __instance;
            alone = 0;
            GameManager.Instance.SetTimeScaleAndFlow("PlayerRevive", 1f, true);
            still = 0;
            death = 0;
            var player = PlayerMovement.Instance;
            if (player != null)
            {
                player.SetPlayAnimation((PlayerMovement.STATE)9, true);
                posed = player.Anim;
            }
            Plugin.Logger.LogInfo("Watching your friend.");
            return false;
        }

        internal static void Update(Link current, System.Func<byte, GameObject> ghostOf)
        {
            link = current;
            if (Down && SceneManager.GetActiveScene().name != scene) { Down = false; Release(false); return; }
            if (held == null) return;
            still += Time.unscaledDeltaTime;
            if (posed != null && still > 0.05f)
            {
                var state = posed.GetCurrentAnimatorStateInfo(0);
                if (death == 0) death = state.shortNameHash;
                else if (state.shortNameHash != death)
                {
                    posed.speed = 1;
                    posed.Play(death, 0, 0f);
                }
                else if (still > 0.2f && posed.speed > 0 && state.normalizedTime >= 0.95f) posed.speed = 0;
            }
            if (!FriendFighting())
            {
                alone += Time.unscaledDeltaTime;
                if (alone > 1) Release(true);
                return;
            }
            alone = 0;
            Health.Show(friend.Health);
            Lure();
            var camera = CameraMovement.Instance;
            var ghost = ghostOf(watching);
            if (camera == null || ghost == null || followed == ghost.transform) return;
            followed = ghost.transform;
            camera.SetCameraTarget(followed, 1f, 1f, 0.3f, Vector2.zero);
        }

        static void Release(bool showScreen)
        {
            var screen = held;
            held = null;
            if (screen != null) Health.Restore();
            if (hidden != null)
            {
                hidden.enabled = true;
                hidden = null;
                foreach (var part in hiddenParts)
                    if (part != null) part.enabled = true;
                hiddenParts.Clear();
                if (PlayerMovement.Instance != null) PlayerMovement.Instance.transform.position = fell;
            }
            if (posed != null) posed.speed = 1;
            posed = null;
            if (followed != null || screen != null) CameraMovement.Instance?.ResetCameraTarget();
            followed = null;
            if (!showScreen || screen == null) return;
            releasing = true;
            try { screen.PlayerDieStart(); }
            finally { releasing = false; }
        }

        internal static bool Die()
        {
            if (held != null) { Release(true); return true; }
            if (Down) return true;
            var player = PlayerMovement.Instance;
            var screen = UnityEngine.Object.FindObjectOfType<Play_UI>();
            if (player == null || screen == null) return false;
            Down = true;
            scene = SceneManager.GetActiveScene().name;
            player.SetPlayAnimation((PlayerMovement.STATE)9, true);
            releasing = true;
            try { screen.PlayerDieStart(); }
            finally { releasing = false; }
            return true;
        }

        internal static void Close()
        {
            Release(Down);
            Down = false;
            link = null;
        }
    }
}
