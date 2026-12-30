using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BehaviorDesigner.Runtime;
using BehaviorDesigner.Runtime.Tasks;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using HarmonyLib;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using Body = BehaviorDesigner.Runtime.Tasks.E003RBodyAttackAI;

namespace CoopTool
{
    static partial class Attacks
    {
        static Link link;
        static string bossName;
        static Monster boss;
        static bool replaying;
        static bool stray;
        static bool held, failed;
        static float silence;
        static int misses;
        static readonly Dictionary<IntPtr, Behavior> trees = new();
        static Attack? early;
        static float earlyUntil;
        static readonly List<Task> replayed = new();
        static IntPtr lastTask;
        static IntPtr fallen;
        static int lastFrame;

        static readonly string[] Families =
            { "B001R", "B201R", "B301R", "E001R", "E002R", "E003R", "E005R", "E101R", "E102R", "E201R", "E202R", "E301R", "E302R" };
        const string Tasks = "BehaviorDesigner.Runtime.Tasks.";
        static readonly Assembly Game = typeof(Body).Assembly;

        internal static void Use(Link current)
        {
            link = current;
            failed = false;
            misses = 0;
            early = null;
            incoming.Clear();
            sights.Clear();
            Forget();
        }

        internal static bool IsDead(Monster monster) => monster.Pointer == fallen;

        internal static bool Fighting(string name) => boss != null && bossName == name && boss.Pointer != fallen;

        internal static bool Stepping(string owner) => running.Count > 0 && running.Peek().Owner == owner;

        internal static int Seed => seed;

        [HarmonyPatch(typeof(BossMonster), "MonsterDead")]
        [HarmonyPostfix]
        static void Died(BossMonster __instance)
        {
            if (link == null || __instance.currentHp > 0) return;
            fallen = __instance.Pointer;
            try
            {
                if (boss != null && boss.Pointer == fallen && !Reworked(bossName))
                {
                    if (held) Resume();
                    held = false;
                    replayed.Clear();
                }
                else if (boss != null && boss.Pointer == fallen)
                {
                    held = false;
                    Call("ForceStopAllPatternTasks", false);
                    replayed.Clear();
                    StopTrees();
                }
                Waves.Clear();
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Boss death: " + e.Message); }
        }

        static readonly string[] StateChanges = { "E001REnterEnrage50", "E001RPrepareLastStand10", "E002RPrepareLastStand10",
            "B101PrepareHP35", "B101EnterHP35", "E502SwitchToPhase2" };

        static int seed;
        static byte aim;
        static int startFrame;

        sealed class AttackPart
        {
            public int Seed, Start;
            public byte Aim, Number, Step;
            public bool HitTest;
            public string Name, Owner;
            public UnityEngine.Random.State At;
            public Il2CppSystem.Random Dice;
        }
        static readonly Dictionary<IntPtr, Il2CppSystem.Collections.IEnumerator> wrapped = new();
        static readonly Dictionary<IntPtr, (string Name, bool Older, string Owner)> kinds = new();
        static readonly System.Text.RegularExpressions.Regex Older = new(@"^([BE]\d{3,5}|Bomb|Boss(Jump|Landing|Shout)AI$)");
        static readonly Dictionary<string, bool> olderTasks = new();
        static readonly Stack<AttackPart> running = new();
        static readonly Dictionary<(int, string), byte> numbers = new();
        const float Behind = 0.15f;
        const byte Steps_ = 32;
        static readonly Queue<(Attack Attack, float Due)> incoming = new();
        static readonly Dictionary<(int, string, byte, byte), Vector2> sights = new();

        static readonly PropertyInfo gameDice = typeof(NSP.CustomRandom)
            .GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .FirstOrDefault(p => p.PropertyType == typeof(Il2CppSystem.Random) && p.CanWrite && p.Name != "ThreadRandom");

        static readonly (string Boss, string Method)[] AnimationShots =
        {
            ("E101R", "ProjectileShot"), ("E101R", "ProjectileAngryShot"),
            ("E102R", "SpawnChildWaveInAnim"), ("E301R", "EgoSpawn"),
            ("E101R", "MakePoisonDrop"), ("B001RPrepareDarkness20", "PlaceTrial"), ("B301Meteor_Core", "SpawnFragments"),
            ("B503Statue", "BreakEnd"), ("E502BladeDrop", "SpawnBladeDropObject"), ("E502ChainBlade", "CompleteLargeBladeDrop")
        };

        static readonly string[] Unshared =
            { "RunPattern", "Intro", "Die", "Death", "Dead", "PrepareBattle", "Watch", "Entry", "LastAttack", "Swallow", "Penalty" };

        static readonly string[] HitTests = { "Cut03", "CoPlayFail" };

        static HarmonyLib.Harmony patcher;

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            HarmonyMethod Own_(string name) => new(typeof(Attacks).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static));
            var starting = Own_(nameof(Starting));
            var started = Own_(nameof(Started));
            patcher = harmony;
            var launching = Own_(nameof(Launching));
            foreach (var owner in new[] { typeof(MonoBehaviour), typeof(Task) })
                harmony.Patch(AccessTools.Method(owner, "StartCoroutine", new[] { typeof(Il2CppSystem.Collections.IEnumerator) }),
                    prefix: launching);
            harmony.Patch(AccessTools.Method(typeof(MonoBehaviour), "StopCoroutine", new[] { typeof(Il2CppSystem.Collections.IEnumerator) }),
                prefix: Own_(nameof(Stopping)));
            var olderStarting = Own_(nameof(OlderStarting));
            var olderStarted = Own_(nameof(OlderStarted));
            Type[] all;
            try { all = Game.GetTypes(); }
            catch (ReflectionTypeLoadException e) { all = e.Types.Where(t => t != null).ToArray(); }
            var updating = Own_(nameof(OlderUpdating));
            var updates = new HashSet<IntPtr>();
            int older = 0;
            foreach (var type in all)
                if (type.Namespace + "." == Tasks && OlderAttack(type.Name))
                {
                    Patch(type, "OnStart", olderStarting, olderStarted);
                    PatchUpdate(type, updating, updates);
                    older++;
                }
            Plugin.Logger.LogInfo($"Boss attacks: {older} attack tasks of older bosses");
            foreach (var type in new[] { "E003RBodyAttackAI", "E003SpinBallAI", "E101RPrepareLastStand15", "B302PlatUpDown" }
                         .Concat(Families.Select(f => f + "PatternActionBase")))
                if (Game.GetType(Tasks + type) is Type owner) Patch(owner, "OnStart", starting, started);

            foreach (var name in StateChanges)
                if (Game.GetType(Tasks + name) is Type change) Patch(change, "OnUpdate", starting, started);
            var firing = Own_(nameof(Firing));
            var fired = Own_(nameof(Fired));
            foreach (var (owner, method) in AnimationShots)
                if (Named(owner) is Type type) Patch(type, method, firing, fired);
                else Plugin.Logger.LogWarning($"{owner}.{method} was not found: it is not shared.");
            harmony.PatchAll(typeof(Attacks));
            InstallAsync();
            if (gameDice == null) Plugin.Logger.LogWarning("The game's random generator was not found: its rolls differ.");
        }

        static void Patch(Type type, string method, HarmonyMethod first, HarmonyMethod last)
        {
            try
            {
                var found = type.GetMethod(method, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (found != null) patcher.Patch(found, prefix: first, finalizer: last);
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"{type.Name}.{method} is not shared: {e.Message}"); }
        }

        static void PatchUpdate(Type type, HarmonyMethod first, HashSet<IntPtr> done)
        {
            try
            {
                var found = type.GetMethod("OnUpdate", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (found == null) return;
                var info = IL2CPP.il2cpp_class_get_method_from_name(Il2CppClassPointerStore.GetNativeClassPointer(type), "OnUpdate", 0);
                if (info != IntPtr.Zero && done.Add(System.Runtime.InteropServices.Marshal.ReadIntPtr(info)))
                    patcher.Patch(found, prefix: first);
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"{type.Name}.OnUpdate is not guarded: {e.Message}"); }
        }

        static readonly HashSet<IntPtr> unstarted = new();

        static bool OlderUpdating(Task __instance, ref TaskStatus __result)
        {
            if (!unstarted.Contains(__instance.Pointer)) return true;
            __result = link != null && Wanted ? TaskStatus.Running : TaskStatus.Success;
            return false;
        }

        struct Step
        {
            public AttackPart Own;
            public UnityEngine.Random.State Stir;
            public Il2CppSystem.Random Dice;
            public Vector3? Moved, Put;
        }

        static AttackPart Begin(string name, string owner = null)
        {
            var parent = running.Count > 0 ? running.Peek() : null;
            int from = parent?.Seed ?? seed;
            numbers.TryGetValue((from, name), out var number);
            numbers[(from, name)] = (byte)(number + 1);
            var own = new AttackPart
            {
                Seed = from, Aim = parent?.Aim ?? aim, Name = name, Number = number, Owner = owner ?? parent?.Owner,
                HitTest = Array.Exists(HitTests, name.Contains),
                Start = unchecked(from ^ Animator.StringToHash(name) ^ (number * -1640531535))
            };
            var stir = UnityEngine.Random.state;
            UnityEngine.Random.InitState(own.Start);
            own.At = UnityEngine.Random.state;
            UnityEngine.Random.state = stir;
            Plugin.Logger.LogInfo($"Attack part: {name} #{number}");
            return own;
        }

        static readonly string[] Interrupts = { "Groggy", "Stun", "LastStand", "HP", "Die" };

        static bool Reworked(string name) => Array.IndexOf(Families, name) >= 0;
        static bool InFamily(string name) => Families.Any(f => name.StartsWith(f));

        static bool OlderAttack(string name)
        {
            if (olderTasks.TryGetValue(name, out var yes)) return yes;
            yes = Older.IsMatch(name) && !InFamily(name) && name != "E003SpinBallAI" && !name.Contains("Die")
                && Game.GetType(Tasks + name) is Type type
                && type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic).Any(n => n.Name.Contains("_d__"));
            return olderTasks[name] = yes;
        }

        struct OlderStart
        {
            public Vector3? Moved;
            public Step Step;
        }

        static bool OlderStarting(Task __instance, out OlderStart __state)
        {
            __state = default;
            if (link == null || !Rush.Together || replaying) { unstarted.Remove(__instance.Pointer); return true; }
            try
            {
                var name = __instance.GetIl2CppType().Name;
                var typed = (Task)Activator.CreateInstance(Game.GetType(Tasks + name), __instance.Pointer);
                if (BossOf(typed)?.TryCast<BossMonster>() == null) return true;
                if (!Own(typed, out __state.Moved)) { unstarted.Add(__instance.Pointer); return false; }
                unstarted.Remove(__instance.Pointer);
                if (Rush.Hosting && __state.Moved != null) Enter(Begin(name), ref __state.Step);
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Boss attack, older: " + e.Message); }
            return true;
        }

        static void OlderStarted(OlderStart __state)
        {
            Leave(__state.Step);
            Restore(__state.Moved);
        }

        static (string Name, bool Older, string Owner) Kind(IntPtr instance)
        {
            var of = IL2CPP.il2cpp_object_get_class(instance);
            if (kinds.TryGetValue(of, out var kind)) return kind;
            var type = new Il2CppSystem.Object(instance).GetIl2CppType();
            var owner = type.DeclaringType;
            while (owner != null && owner.Name.StartsWith("<") && owner.DeclaringType != null) owner = owner.DeclaringType;
            if (owner != null && type.Name.Contains("__") && !Unshared.Any(n => type.Name.Contains(n)))
            {
                if (owner.Namespace + "." == Tasks ? InFamily(owner.Name) : Reworked(owner.Name)) kind = (type.Name, false, owner.Name);
                else if (Older.IsMatch(owner.Name) && !InFamily(owner.Name) && !owner.Name.Contains("Room")) kind = (type.Name, true, owner.Name);
            }
            return kinds[of] = kind;
        }

        static Il2CppSystem.Collections.IEnumerator Share(Il2CppSystem.Collections.IEnumerator inner, (string Name, bool Older, string Owner) kind)
            => wrapped[inner.Pointer] = new Shared(inner, kind).WrapToIl2Cpp();

        static void Launching(ref Il2CppSystem.Collections.IEnumerator __0)
        {
            if (link == null || __0 == null) return;
            try
            {
                var kind = Kind(__0.Pointer);
                if (kind.Name != null) __0 = Share(__0, kind);
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Boss attack coroutine is not shared: " + e.Message); }
        }

        static void Stopping(ref Il2CppSystem.Collections.IEnumerator __0)
        {
            if (__0 != null && wrapped.Remove(__0.Pointer, out var outer)) __0 = outer;
        }

        internal static void ForgetRoutines() => wrapped.Clear();

        sealed class Shared : System.Collections.IEnumerator
        {
            readonly Il2CppSystem.Collections.IEnumerator inner;
            readonly (string Name, bool Older, string Owner) kind;
            AttackPart own;

            internal Shared(Il2CppSystem.Collections.IEnumerator inner, (string Name, bool Older, string Owner) kind)
            {
                this.inner = inner;
                this.kind = kind;
            }

            public object Current { get; private set; }

            public bool MoveNext()
            {
                Step state = default;
                try
                {
                    if (Rush.Together && boss != null && !(kind.Older && Reworked(bossName))) Enter(own ??= Begin(kind.Name, kind.Owner), ref state);
                    bool more = inner.MoveNext();
                    var next = more ? inner.Current : null;
                    var nested = next == null ? default : Kind(next.Pointer);
                    Current = nested.Name == null ? next : Share(new Il2CppSystem.Collections.IEnumerator(next.Pointer), nested);
                    if (!more) wrapped.Remove(inner.Pointer);
                    return more;
                }
                finally { Leave(state); }
            }

            public void Reset() => throw new NotSupportedException();
        }

        static void Firing(MethodBase __originalMethod, out Step __state)
        {
            __state = default;
            if (Rush.Together && boss != null) Enter(Begin(__originalMethod.Name), ref __state);
        }

        static void Fired(Step __state) => Leave(__state);

        static void Enter(AttackPart own, ref Step state)
        {
            state.Own = own;
            state.Stir = UnityEngine.Random.state;
            UnityEngine.Random.state = own.At;
            if (gameDice?.GetValue(null) is Il2CppSystem.Random before)
            {
                state.Dice = before;
                gameDice.SetValue(null, own.Dice ??= new Il2CppSystem.Random(own.Start));
            }
            running.Push(own);
            if (link != null && own.Aim != link.Me && Time.frameCount != startFrame && !own.HitTest && Where(own.Aim) is Vector2 there)
            {
                state.Moved = Aim(there);
                if (state.Moved != null) state.Put = PlayerMovement.Instance.transform.position;
            }
            if (link != null && !own.HitTest && own.Step < Steps_) Look(own, ref state);
        }

        static void Leave(Step state)
        {
            var own = state.Own;
            if (own == null) return;
            var player = PlayerMovement.Instance;
            if (state.Put != null && player != null && (player.transform.position - state.Put.Value).sqrMagnitude < 0.0001f)
                Restore(state.Moved);
            if (state.Dice != null) gameDice.SetValue(null, state.Dice);
            own.At = UnityEngine.Random.state;
            own.Step = (byte)Math.Min(own.Step + 1, Steps_);
            UnityEngine.Random.state = state.Stir;
            if (running.Count > 0) running.Pop();
        }

        static void Look(AttackPart own, ref Step state)
        {
            var player = PlayerMovement.Instance;
            if (player == null || player.sr == null) return;
            if (Rush.Hosting)
            {
                var at = player.sr.transform.position;
                link.Send(new Sight { Seed = own.Seed, Name = own.Name, Number = own.Number, Step = own.Step, X = at.x, Y = at.y });
            }
            else if (held && sights.Remove((own.Seed, own.Name, own.Number, own.Step), out var there))
            {
                var before = Aim(there);
                if (before == null) return;
                state.Moved ??= before;
                state.Put = player.transform.position;
            }
        }

        internal static void Saw(Sight sight)
        {
            if (sights.Count > 2000) sights.Clear();
            sights[(sight.Seed, sight.Name, sight.Number, sight.Step)] = new Vector2(sight.X, sight.Y);
        }

        internal static Vector2? Where(byte id)
        {
            if (link == null || !link.TryState(id, out var state) || state.Down || state.Scene != SceneManager.GetActiveScene().name)
                return null;
            return new Vector2(state.X, state.Y);
        }

        internal static bool Leads(Monster monster) => held && boss != null && boss.Pointer == monster.Pointer;

        static bool Wanted => Rush.Together && !failed && Summons.HostHere;

        static bool Starting(Task __instance, out Vector3? __state) => Own(__instance, out __state);

        static void Started(Vector3? __state) => Restore(__state);

        internal static Vector3? Aim(Vector2 target)
        {
            var player = PlayerMovement.Instance;
            if (player == null || player.sr == null) return null;
            var before = player.transform.position;
            var offset = before - player.sr.transform.position;
            player.transform.position = new Vector3(target.x + offset.x, target.y + offset.y, before.z);
            Physics2D.SyncTransforms();
            return before;
        }

        internal static void Restore(Vector3? before)
        {
            if (before == null || PlayerMovement.Instance == null) return;
            PlayerMovement.Instance.transform.position = before.Value;
            Physics2D.SyncTransforms();
        }

        static (Vector2 At, byte Player)? Nearest()
        {
            var player = PlayerMovement.Instance;
            if (player == null || player.sr == null || link == null) return null;
            Vector2 best = player.sr.transform.position, from = boss.transform.position;
            byte who = link.Me;
            float distance = Spectate.Down ? float.MaxValue : Vector2.Distance(from, best);
            foreach (var id in link.Players)
            {
                if (!(Where(id) is Vector2 there)) continue;
                float away = Vector2.Distance(from, there);
                if (away < distance) { best = there; who = id; distance = away; }
            }
            return (best, who);
        }

        static Monster BossOf(Task task)
        {
            var above = task.Owner != null ? task.Owner.GetComponentInParent<BossMonster>() : null;
            Monster found = above;
            if (found == null)
                foreach (var property in task.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
                    if (property.PropertyType.IsSubclassOf(typeof(Monster)) && property.GetValue(task) is Monster held_ && held_ != null)
                    { found = held_; break; }
            if (found == null) return null;
            return Typed(found);
        }

        static Type Named(string name) => Game.GetType("NSP." + name) ?? Game.GetType(name) ?? Game.GetType(Tasks + name);

        internal static Monster Typed(Monster found)
        {
            var type = Named(found.GetIl2CppType().Name);
            return type == null ? found : (Monster)Activator.CreateInstance(type, found.Pointer);
        }

        static bool Call(string method, params object[] with)
        {
            var found = boss.GetType().GetMethods().FirstOrDefault(m => m.Name == method && m.GetParameters().Length == with.Length);
            found?.Invoke(boss, with);
            return found != null;
        }

        static void Resume()
        {
            if (Call("EnableMainTree")) return;
            foreach (var tree in trees.Values)
                if (tree != null) tree.EnableBehavior();
        }

        static void StopTrees()
        {
            Call("DisableMainTree");
            foreach (var tree in trees.Values)
                if (tree != null) tree.DisableBehavior(true);
        }

        static bool Own(Task task, out Vector3? moved)
        {
            moved = null;
            if (replaying) return true;
            try
            {
                var found = BossOf(task);
                if (found == null) { Plugin.Logger.LogWarning("Boss attack: no boss for " + task.GetIl2CppType().Name); return true; }
                if (boss == null || boss.Pointer != found.Pointer)
                {
                    boss = found;
                    bossName = boss.GetIl2CppType().Name;
                    held = failed = stray = false;
                    misses = 0;
                    trees.Clear();
                    Forget();
                    Forboder.Found(boss);
                    Plugin.Logger.LogInfo($"Boss found: {boss.name}");
                }
                if (boss.Pointer == fallen) return false;
                if (task.Owner != null) trees[task.Owner.Pointer] = task.Owner;
                if (!Rush.Hosting && Wanted) { stray = true; return false; }
                if (task.Pointer == lastTask && Time.frameCount == lastFrame) return true;
                lastTask = task.Pointer;
                lastFrame = Time.frameCount;
                if (link != null) aim = link.Me;
                if (Rush.Hosting && Rush.Together && Nearest() is (var target, var who))
                {
                    seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
                    aim = who;
                    startFrame = Time.frameCount;
                    Announce(task, target);
                    moved = Aim(target);
                }
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Boss attack: " + e.Message); }
            return true;
        }

        static List<Task> All(Behavior tree)
        {
            var found = new List<Task>();
            Walk(tree.GetBehaviorSource()?.RootTask, found);
            return found;
        }

        static void Walk(Task task, List<Task> found)
        {
            if (task == null) return;
            found.Add(task);
            var parent = task.TryCast<ParentTask>();
            if (parent == null || parent.Children == null) return;
            for (int i = 0; i < parent.Children.Count; i++) Walk(parent.Children[i], found);
        }

        static string Called(Behavior tree) => tree.gameObject.name + "/" + tree.GetBehaviorSource()?.behaviorName;

        static void Announce(Task task, Vector2 target)
        {
            if (!Rush.Hosting || !Rush.Together || link == null || boss == null || task.Owner == null) return;
            try
            {
                int index = All(task.Owner).FindIndex(t => t.Pointer == task.Pointer);
                var name = task.GetIl2CppType().Name;
                Plugin.Logger.LogInfo($"Boss attack: {name} ({index})");
                var at = boss.transform.position;
                var (platform, flames) = Forboder.Read(boss);
                if (index >= 0) link.Send(new Attack
                {
                    Scene = SceneManager.GetActiveScene().name, Tree = Called(task.Owner), Name = name, Index = index,
                    X = target.x, Y = target.y, Seed = seed, BossX = at.x, BossY = at.y, Target = aim,
                    Platform = platform, Flames = flames
                });
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Boss attack, sending: " + e.Message); }
        }

        static (Behavior Tree, Task Task) Find(Attack attack)
        {
            foreach (var tree in trees.Values.Concat(Resources.FindObjectsOfTypeAll<BehaviorTree>()
                         .Where(t => t != null && t.gameObject.scene.IsValid() && t.gameObject.activeInHierarchy)))
            {
                if (tree == null || Called(tree) != attack.Tree) continue;
                var all = All(tree);
                if (attack.Index >= 0 && attack.Index < all.Count && all[attack.Index].GetIl2CppType().Name == attack.Name)
                    return (tree, all[attack.Index]);
            }
            return default;
        }

        static void Finish(Task task, string name)
        {
            var type = Game.GetType(Tasks + name);
            if (type == null || name == "E003RBodyAttackAI" || name == "E003SpinBallAI") return;
            const BindingFlags declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
            if (type.GetMethod("OnUpdate", declared) == null || type.GetMethod("ExecutePattern", declared) != null) return;
            task.OnUpdate();
        }

        internal static void Arrived(Attack attack) => incoming.Enqueue((attack, Time.unscaledTime + Behind));

        internal static void Due()
        {
            while (incoming.Count > 0 && Time.unscaledTime >= incoming.Peek().Due) Play(incoming.Dequeue().Attack);
        }

        static void Play(Attack attack)
        {
            if (Rush.Hosting || attack.Scene != SceneManager.GetActiveScene().name) return;
            if (boss == null || !boss.gameObject.activeInHierarchy || boss.Pointer == fallen)
            {
                early = attack;
                earlyUntil = Time.unscaledTime + 6;
                Plugin.Logger.LogInfo($"Friend's boss attack is early, keeping it: {attack.Name}");
                return;
            }
            early = null;
            silence = 0;
            if (misses < 3) failed = false;
            if (!Wanted) return;
            if (!held) Hold();
            try
            {
                var (tree, task) = Find(attack);
                if (task == null) { Missed($"no {attack.Name} at {attack.Index} in {attack.Tree}"); return; }
                trees[tree.Pointer] = tree;
                StopPrevious(attack.Name);
                Forboder.Show(boss);
                Forboder.Apply(boss, attack.Platform, attack.Flames);
                boss.transform.position = new Vector3(attack.BossX, attack.BossY, boss.transform.position.z);
                aim = attack.Target;
                startFrame = Time.frameCount;
                var moved = Aim(new Vector2(attack.X, attack.Y));
                seed = attack.Seed;
                replayed.Add(task);
                replaying = true;
                try
                {
                    Step state = default;
                    if (!Reworked(bossName)) Enter(Begin(attack.Name), ref state);
                    try
                    {
                        task.OnStart();
                        Finish(task, attack.Name);
                    }
                    finally { Leave(state); }
                }
                finally { replaying = false; Restore(moved); }
                misses = 0;
                Plugin.Logger.LogInfo($"Friend's boss attack: {attack.Name} ({attack.Index})");
            }
            catch (Exception e) { Missed(e.Message); }
        }

        static void Missed(string why)
        {
            if (++misses >= 3) GiveUp(why);
            else Plugin.Logger.LogWarning("Boss attack skipped: " + why);
        }

        static void Forget()
        {
            running.Clear();
            numbers.Clear();
            replayed.Clear();
            ForgetAsync();
        }

        static void StopPrevious(string next)
        {
            if (bossName != "B001R" && Reworked(bossName)) Call("ForceStopAllPatternTasks", false);
            else if (bossName == "B001R" || Array.Exists(Interrupts, next.Contains))
                foreach (var old in replayed)
                {
                    try { old.OnEnd(); }
                    catch (Exception e) { Plugin.Logger.LogWarning("Boss attack, ending: " + e.Message); }
                }
            replayed.Clear();
        }

        static void Hold()
        {
            held = true;
            silence = 0;
            if (Reworked(bossName))
            {
                Call("ForceStopAllPatternTasks", true);
                replayed.Clear();
            }
            Forboder.Show(boss);
            StopTrees();
        }

        static void GiveUp(string why)
        {
            failed = true;
            Plugin.Logger.LogWarning("Boss attacks can't be copied, using this game's own: " + why);
        }

        internal static void Update()
        {
            if (boss == null || !boss.gameObject.activeInHierarchy) { held = false; return; }
            if (boss.Pointer == fallen) { held = false; return; }
            if (held && Wanted && stray) StopTrees();
            stray = false;
            if (Wanted && !held) Hold();
            else if (held && Wanted)
            {
                silence += Time.deltaTime;
                if (silence > 20 && boss.currentHp > 0) GiveUp("nothing from the host for 20 seconds");
            }
            else if (held)
            {
                held = false;
                Resume();
            }
            if (early is Attack kept && Wanted)
            {
                early = null;
                if (Time.unscaledTime < earlyUntil) Play(kept);
            }
        }
    }
}
