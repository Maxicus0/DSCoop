using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Plant = NSP.E102R;
using Prophet = NSP.E002R;
using Mine = NSP.EventBombMine;

namespace CoopTool
{
    static class Casts
    {
        const byte Puddle = 1, Gas = 2, Spike = 3, Minion = 4, Landed = 5, Stepped = 6, Burning = 7, Turned = 8, NextPlatform = 9;
        static readonly string[] Acts = { "AttackSwingVine", "AttackThorn", "AttackSpreadingThorn", "CallMonster" };

        static Link link;
        static bool replaying;
        static string scene = "";
        static readonly List<(Cast Cast, float Until)> waiting = new();
        static readonly Dictionary<IntPtr, Vector2> spots = new();
        static readonly HashSet<int> landed = new(), stepped = new();
        static readonly Dictionary<byte, (int Value, float Until)> chosen = new();

        internal static void Use(Link current)
        {
            link = current;
            Clear();
        }

        static void Clear()
        {
            waiting.Clear();
            spots.Clear();
            landed.Clear();
            stepped.Clear();
            chosen.Clear();
        }

        static bool Together => link != null && Rush.Together;
        static bool Leading => Together && Rush.Hosting;
        static bool Following => !replaying && Together && Summons.HostHere;

        static void Tell(byte kind, Vector2 at, float a = 0, float b = 0, int id = 0, byte what = 0) =>
            link.Send(new Cast
            {
                Scene = SceneManager.GetActiveScene().name, Kind = kind, What = what, Id = id,
                X = at.x, Y = at.y, A = a, B = b
            });

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            var doing = new HarmonyMethod(typeof(Casts), nameof(Doing));
            var aiming = new HarmonyMethod(typeof(Casts), nameof(Aiming));
            var aimed = new HarmonyMethod(typeof(Casts), nameof(Aimed));
            foreach (var minion in new[] { typeof(B101Child), typeof(E102Child) })
            {
                foreach (var act in Acts)
                {
                    var steps = minion.GetNestedTypes(AccessTools.all).FirstOrDefault(t => t.Name.Contains("_" + act + "_d__"));
                    var move = steps == null ? null : AccessTools.Method(steps, "MoveNext");
                    if (move == null || steps.GetProperty("__1__state") == null || steps.GetProperty("__4__this") == null)
                        throw new MissingMethodException($"{minion.Name}.{act} was not found");
                    harmony.Patch(move, prefix: doing);
                }
                foreach (var method in new[] { "MakeThornOnce", "MakeSpreadingThorn" })
                    harmony.Patch(AccessTools.Method(minion, method), prefix: aiming, finalizer: aimed);
            }
            harmony.PatchAll(typeof(Casts));
        }

        static Vector2 Nearest(Vector2 from)
        {
            var player = PlayerMovement.Instance;
            Vector2 best = player != null && player.sr != null ? (Vector2)player.sr.transform.position : from;
            float distance = Spectate.Down ? float.MaxValue : Vector2.Distance(from, best);
            foreach (var id in link.Players)
            {
                if (!(Attacks.Where(id) is Vector2 there)) continue;
                float away = Vector2.Distance(from, there);
                if (away < distance) { best = there; distance = away; }
            }
            return best;
        }


        [HarmonyPatch(typeof(Plant), "MakePoisonSpace")]
        [HarmonyPrefix]
        static bool Puddling(Plant __instance, out Vector3? __state)
        {
            __state = null;
            if (Following) return false;
            if (!Leading) return true;
            var target = Nearest(__instance.transform.position);
            Tell(Puddle, target);
            __state = Attacks.Aim(target);
            return true;
        }

        [HarmonyPatch(typeof(Plant), "MakePoisonSpace")]
        [HarmonyFinalizer]
        static void Puddled(Vector3? __state) => Attacks.Restore(__state);

        [HarmonyPatch(typeof(Plant), "MakeGas")]
        [HarmonyPrefix]
        static bool Gassing(Vector3 __0)
        {
            if (Following) return false;
            if (Leading) Tell(Gas, __0);
            return true;
        }

        [HarmonyPatch(typeof(Plant), "CreateBleedThorn")]
        [HarmonyPrefix]
        static bool Spiking(Vector2 __0, float __1, float __2, ref GameObject __result)
        {
            if (Following)
            {
                __result = null;
                return false;
            }
            if (Leading) Tell(Spike, __0, __1, __2);
            return true;
        }


        static bool Doing(object __instance, MethodBase __originalMethod, ref bool __result)
        {
            if (replaying || !Together) return true;
            try
            {
                var type = __instance.GetType();
                if ((int)type.GetProperty("__1__state").GetValue(__instance) != 0) return true;
                var minion = (Monster)type.GetProperty("__4__this").GetValue(__instance);
                int act = Array.FindIndex(Acts, a => __originalMethod.DeclaringType.Name.Contains("_" + a + "_d__"));
                if (Rush.Hosting)
                {
                    var target = Nearest(minion.transform.position);
                    spots[minion.Pointer] = target;
                    Tell(Minion, target, id: minion.GetInstanceID(), what: (byte)act);
                }
                else if (Summons.HostHere)
                {
                    __result = false;
                    return false;
                }
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Minion attack: " + e.Message); }
            return true;
        }

        static void Aiming(Monster __instance, out Vector3? __state)
        {
            __state = null;
            if (Together && spots.TryGetValue(__instance.Pointer, out var spot)) __state = Attacks.Aim(spot);
        }

        static void Aimed(Vector3? __state) => Attacks.Restore(__state);


        [HarmonyPatch(typeof(Mine), "ExplosionCor")]
        [HarmonyPrefix]
        static void Stepping(Mine __instance, float __0, bool __1)
        {
            if (!__1 || !Together || !stepped.Add(__instance.GetInstanceID()) || replaying) return;
            Tell(Stepped, __instance.transform.position, __0);
        }

        [HarmonyPatch(typeof(Mine), "OnTriggerEnter2D")]
        [HarmonyPostfix]
        static void Landing(Mine __instance, Collider2D __0)
        {
            if (!Leading || __0 == null) return;
            if (!__0.gameObject.CompareTag("Ground") && !__0.gameObject.CompareTag("Platform")) return;
            if (landed.Add(__instance.GetInstanceID())) Tell(Landed, __instance.transform.position);
        }

        [HarmonyPatch(typeof(Mine), "OnDisable")]
        [HarmonyPostfix]
        static void Gone(Mine __instance)
        {
            landed.Remove(__instance.GetInstanceID());
            stepped.Remove(__instance.GetInstanceID());
        }

        static Mine NearestMine(Vector2 at, float within, HashSet<int> not)
        {
            Mine best = null;
            foreach (var mine in Resources.FindObjectsOfTypeAll<Mine>())
            {
                if (mine == null || !mine.gameObject.activeInHierarchy || not.Contains(mine.GetInstanceID())) continue;
                float away = Vector2.Distance(mine.transform.position, at);
                if (away < within) { best = mine; within = away; }
            }
            return best;
        }


        [HarmonyPatch(typeof(Prophet), "ResolvePlayerPlatformIndex")]
        [HarmonyPostfix]
        static void Picked(ref int __result) => __result = Agree(Burning, __result);

        [HarmonyPatch(typeof(Prophet), "UpdateClockwiseByPlayerPosition")]
        [HarmonyPostfix]
        static void Turning(ref bool __result) => __result = Agree(Turned, __result ? 1 : 0) == 1;

        [HarmonyPatch(typeof(Prophet), "GetNextPlatformIndexByDirection")]
        [HarmonyPostfix]
        static void Moving(ref int __result) => __result = Agree(NextPlatform, __result);

        static int Agree(byte kind, int own)
        {
            if (!Together) return own;
            if (Rush.Hosting) Tell(kind, Vector2.zero, id: own);
            else if (Summons.HostHere)
            {
                if (chosen.Remove(kind, out var pick) && Time.unscaledTime < pick.Until) return pick.Value;
                Plugin.Logger.LogWarning($"Forboder: the host's pick {kind} had not arrived");
            }
            return own;
        }

        internal static void Arrived(Cast cast)
        {
            if (cast.Kind == Stepped) waiting.Add((cast, Time.unscaledTime + 1));
            else if (!Rush.Hosting) waiting.Add((cast, Time.unscaledTime + 2));
        }

        internal static void Update()
        {
            var here = SceneManager.GetActiveScene().name;
            if (here != scene) { scene = here; spots.Clear(); landed.Clear(); stepped.Clear(); chosen.Clear(); }
            for (int i = 0; i < waiting.Count; i++)
            {
                var (cast, until) = waiting[i];
                bool done = cast.Scene != here;
                if (!done)
                {
                    replaying = true;
                    try { done = Apply(cast); }
                    catch (Exception e) { Plugin.Logger.LogWarning("Boss cast: " + e.Message); done = true; }
                    finally { replaying = false; }
                }
                if (done || Time.unscaledTime >= until) waiting.RemoveAt(i--);
            }
        }

        static bool Apply(Cast cast)
        {
            var at = new Vector2(cast.X, cast.Y);
            switch (cast.Kind)
            {
                case Puddle:
                {
                    if (!(Find<Plant>() is Plant plant)) return false;
                    var before = Attacks.Aim(at);
                    try { plant.MakePoisonSpace(); }
                    finally { Attacks.Restore(before); }
                    return true;
                }
                case Gas:
                    if (!(Find<Plant>() is Plant gassy)) return false;
                    gassy.MakeGas(at);
                    return true;
                case Spike:
                    if (!(Find<Plant>() is Plant spiky)) return false;
                    spiky.CreateBleedThorn(at, cast.A, cast.B);
                    return true;
                case Minion:
                {
                    var monster = Mobs.Find(cast.Id);
                    if (monster == null || !monster.gameObject.activeInHierarchy) return false;
                    spots[monster.Pointer] = at;
                    var act = Acts[cast.What];
                    if (monster.TryCast<B101Child>() is B101Child witch)
                        witch.StartCoroutine(act == Acts[0] ? witch.AttackSwingVine() : act == Acts[1] ? witch.AttackThorn() :
                            act == Acts[2] ? witch.AttackSpreadingThorn() : witch.CallMonster());
                    else if (monster.TryCast<E102Child>() is E102Child flower)
                        flower.StartCoroutine(act == Acts[0] ? flower.AttackSwingVine() : act == Acts[1] ? flower.AttackThorn() :
                            act == Acts[2] ? flower.AttackSpreadingThorn() : flower.CallMonster());
                    return true;
                }
                case Landed:
                {
                    var mine = NearestMine(at, 6, landed);
                    if (mine == null) return false;
                    landed.Add(mine.GetInstanceID());
                    mine.transform.position = new Vector3(at.x, at.y, mine.transform.position.z);
                    var body = mine.GetComponent<Rigidbody2D>();
                    if (body != null) body.position = at;
                    return true;
                }
                case Stepped:
                {
                    var mine = NearestMine(at, 3, stepped);
                    if (mine == null) return false;
                    mine.StartCoroutine(mine.ExplosionCor(cast.A, true));
                    return true;
                }
                case Burning:
                case Turned:
                case NextPlatform:
                    chosen[cast.Kind] = (cast.Id, Time.unscaledTime + 1.5f);
                    return true;
            }
            return true;
        }

        static T Find<T>() where T : MonoBehaviour
        {
            foreach (var found in Resources.FindObjectsOfTypeAll<T>())
                if (found != null && found.gameObject.activeInHierarchy) return found;
            return null;
        }
    }
}
