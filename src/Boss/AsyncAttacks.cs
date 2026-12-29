using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx.Unity.IL2CPP.Hook;
using Il2CppInterop.Runtime;

namespace CoopTool
{
    static partial class Attacks
    {
        static readonly (string Owner, string Methods)[] AsyncAttacks =
        {
            ("B401HardFontSkill", "Work"),
            ("B501", "ExecutePhase1Loop"),
            ("B501ChargeAI", "Pattern"),
            ("B501DashAI", "Pattern"),
            ("B501FeatherShotAI", "Pattern"),
            ("B501OnyxDashAssistanceAI", "Pattern"),
            ("B501SkillCharge", "Execute GatherAndLaunchFeathersAsync"),
            ("B501SkillDash", "Execute ExecuteDoubleDashPass"),
            ("B501SkillFeatherRain", "CorAimAtPlayer CorIndividualStuckSequence CorSpawnFeatherWithDelay " +
                "ExecuteEnhancedPattern ExecuteNormalPattern ExecuteStep2RainFall " +
                "ExecuteStep4And5StuckLaunch"),
            ("B501SkillFeatherShot", "ExecuteShot1 ExecuteShot1Core ExecuteShot2 ExecuteShot2Core ExecuteSingleShot1Pass " +
                "ExecuteSkywardSideDropNoLoad"),
            ("B501SkillLastStand", "LaunchAllStuckFeathersToPlayer"),
            ("B501SkillOnyxDashAssistance", "Execute RunOnyxDash RunOpalFeatherShot"),
            ("B502DashAI", "Pattern"),
            ("B502DashBarrageAI", "Pattern"),
            ("B502EvadeAI", "ExecuteEvadeAsync"),
            ("B502Feather", "ExplodeAfterDelay"),
            ("B502FeatherRainAI", "Pattern"),
            ("B502FeatherShotAI", "Pattern"),
            ("B502LaunchStuckFeathersAI", "Pattern"),
            ("B502SkillDash", "Execute"),
            ("B502SkillDashBarrage", "Execute FireFanFeathers LaunchStuckFeathers PerformWDashPass"),
            ("B502SkillEvade", "Execute"),
            ("B502SkillFeatherRain", "CorSpawnFeatherRain ExecuteAssist"),
            ("B502SkillFeatherShot", "ExecuteShot2"),
            ("B502SkillLastStand", "LandOnPlayerWithAttackAsync LaunchOffscreenFeathersToPlayerAsync " +
                "LaunchSwordFeathersToPlayer"),
            ("B502SkillLaunchStuckFeathers", "Execute ExecuteAll ExecuteSingle"),
            ("B502SkillZigzagDash", "ExecuteZigzagDash ExecuteZigzagDashEnhanced FireStopFeathers " +
                "PerformEnhancedZigzagDashPass PerformZigzagDashPass"),
            ("B502ZigzagDashAI", "Pattern"),
            ("B503StoneSkill", "ShotWaitUni"),
            ("B503_2_StompAI", "Pattern"),
            ("B601DashMoveAI", "Pattern"),
            ("B601DiveMotion", "DiveTo"),
            ("B601DragonMeteorAI", "Pattern"),
            ("B601DragonWormSummonAI", "Pattern"),
            ("B601EggThrowAI", "Pattern"),
            ("B601LeapAI", "Pattern"),
            ("E201HardLaserAI", "Pattern"),
            ("E202HardThornSkill", "ShotUni"),
            ("E301HardFlyShotAI", "Pattern"),
            ("E301HardSkyShotEgoSkill", "Shot"),
            ("E501Ball", "ShotWaitUni"),
            ("E601", "DeathPettenUni")
        };

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void MoveNext(IntPtr machine, IntPtr method);

        sealed class Async
        {
            public string Name;
            public int StateAt, OwnerAt;
            public MoveNext Original, Hook;
            public INativeDetour Detour;
            public readonly Dictionary<IntPtr, AttackPart> Running = new();
            public readonly Dictionary<IntPtr, Queue<AttackPart>> Waiting = new();
        }

        static readonly List<Async> asyncs = new();

        static void InstallAsync()
        {
            var hooked = new HashSet<IntPtr>();
            foreach (var (owner, methods) in AsyncAttacks)
            {
                var type = Game.GetType(Tasks + owner) ?? Named(owner);
                if (type == null) { Plugin.Logger.LogWarning($"{owner} was not found: its async attacks differ."); continue; }
                var nested = type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic);
                foreach (var method in methods.Split(' '))
                {
                    var found = nested.Where(n => n.Name.Replace("<", "").Replace(">", "").TrimStart('_')
                        .StartsWith(method + "_d__")).ToArray();
                    if (found.Length == 0) Plugin.Logger.LogWarning($"{owner}.{method} was not found: it differs.");
                    foreach (var machine in found)
                    {
                        try { Hook(machine, $"{owner}.{method}", hooked); }
                        catch (Exception e) { Plugin.Logger.LogWarning($"{owner}.{method} is not shared: {e.Message}"); }
                    }
                }
            }
            Plugin.Logger.LogInfo($"Boss attacks: {asyncs.Count} async methods");
        }

        static void Hook(Type machine, string name, HashSet<IntPtr> hooked)
        {
            var of = Il2CppClassPointerStore.GetNativeClassPointer(machine);
            var info = IL2CPP.il2cpp_class_get_method_from_name(of, "MoveNext", 0);
            var state = IL2CPP.il2cpp_class_get_field_from_name(of, "<>1__state");
            var owner = IntPtr.Zero;
            foreach (var field in new[] { "<>4__this", "boss", "feather" })
            {
                owner = IL2CPP.il2cpp_class_get_field_from_name(of, field);
                if (owner != IntPtr.Zero) break;
            }
            if (info == IntPtr.Zero || state == IntPtr.Zero || owner == IntPtr.Zero)
                throw new InvalidOperationException("its parts were not found");
            var code = Marshal.ReadIntPtr(info);
            if (!hooked.Add(code)) return;
            var one = new Async
            {
                Name = name,
                StateAt = (int)IL2CPP.il2cpp_field_get_offset(state) - 2 * IntPtr.Size,
                OwnerAt = (int)IL2CPP.il2cpp_field_get_offset(owner) - 2 * IntPtr.Size
            };
            one.Hook = (self, method) => Step_(one, self, method);
            one.Detour = INativeDetour.CreateAndApply(code, one.Hook, out one.Original);
            asyncs.Add(one);
        }

        static void Step_(Async async, IntPtr self, IntPtr method)
        {
            Step step = default;
            AttackPart own = null;
            IntPtr owner = IntPtr.Zero;
            bool first = false;
            try
            {
                if (link != null && Rush.Together && boss != null && !Reworked(bossName))
                {
                    first = Marshal.ReadInt32(self, async.StateAt) == -1;
                    owner = Marshal.ReadIntPtr(self, async.OwnerAt);
                    if (first) own = Begin(async.Name);
                    else if (!async.Running.TryGetValue(self, out own) &&
                             async.Waiting.TryGetValue(owner, out var waiting) && waiting.Count > 0)
                        async.Running[self] = own = waiting.Dequeue();
                    if (own != null) Enter(own, ref step);
                }
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"{async.Name}: {e.Message}"); }

            async.Original(self, method);

            try
            {
                Leave(step);
                if (own == null) return;
                if (Marshal.ReadInt32(self, async.StateAt) == -2 || Marshal.ReadIntPtr(self, async.OwnerAt) == IntPtr.Zero)
                    async.Running.Remove(self);
                else if (first)
                {
                    if (!async.Waiting.TryGetValue(owner, out var waiting)) async.Waiting[owner] = waiting = new();
                    waiting.Enqueue(own);
                }
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"{async.Name}: {e.Message}"); }
        }

        static void ForgetAsync()
        {
            foreach (var async in asyncs)
            {
                async.Running.Clear();
                async.Waiting.Clear();
            }
        }
    }
}
