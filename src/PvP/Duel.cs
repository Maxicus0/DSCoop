using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using PracticeManager = NSP.PracticeManager;

namespace CoopTool
{
    static partial class Duel
    {
        const float Wait = 30;

        const float Safe = 0.8f;

        const float Opening = 0.5f, DownFor = 3, Length = 120, Width = 0.6f, Flinch = 0.35f;

        static Link link;

        static readonly DuelRules rules = new(Send);

        static DuelRules.Phase seen;

        static string scene = "";

        static float until, redraw;

        static bool shown;

        static float safe, safeHeavy, opening;

        static float ends;

        static bool expired;

        static HashSet<int> touched = new(), touching = new();

        static float light;

        static bool heavy;

        static float flinched;

        static bool flinching;

        static Func<byte, GameObject> ghosts;

        static float upAt, lain;

        static bool fallen;

        static string fellIn = "";

        static Vector3 lies;

        static Animator posed;

        static int death;

        static readonly List<(Transform Part, Vector3 Scale, Quaternion Turn)> facing = new();

        static bool mirrored;

        static int levelBefore;

        static NSP.PracticeUI hiddenMenu;

        static bool equalizing;

        static Vector2 entry;

        static string entryScene = "";

        static float placeUntil;

        static Vector2 start;

        static byte outgoing, incoming;

        static CharacterName fighter;

        const byte DashState = 28, SkillState = 29, Loadout = 30;

        const byte Unpaused = 128;

        const float Heavy = 2, HeavyGap = 0.3f;

        static float report, repeat;

        static int preparing;

        static Gauge sentDash, sentSkill, theirDash, theirSkill;

        static int theirCharacter = -1, theirWeapon;

        static Sprite theirIcon;

        static CoolTimeDisplayDash dashView;

        static CoolTimeDisplayWeaponSkill skillView;

        static readonly Dictionary<int, GameObject> spawned = new();

        static Dictionary<int, Vector2> shots = new(), moved = new();

        internal static void Use(Link current)
        {
            GetUp();
            DuelHealth.End();
            link = current;
            rules.Hurt = Hurt;
            rules.Hit = Landed;
            rules.Expired = Compare;
            rules.Lost = Defeated;
            DuelClock.Hide();
            OpponentBar.Hide();
            rules.Clear();
            seen = DuelRules.Phase.Idle;
            Hide();
        }

        static void Send(byte kind, byte number) => link?.Send(new Cue { Scene = SceneManager.GetActiveScene().name, Kind = kind, Number = number, Power = outgoing });

        static bool Here => PracticeManager.Instance != null;

        internal static bool Owns(byte kind) => kind >= DuelRules.Challenge && (kind <= Loadout || (kind >= DuelRules.TimeUp && kind <= DuelRules.Drawn));

        internal static bool Fighting => rules.Now == DuelRules.Phase.Duelling;

        internal static bool Marksman => rules.Now == DuelRules.Phase.Duelling && fighter == CharacterName.Gunslinger;

        internal static void Arrived(Cue cue)
        {
            if (link == null) return;
            if (cue.Kind >= DashState && cue.Kind <= Loadout)
            {
                if (rules.Now != DuelRules.Phase.Duelling || cue.From != rules.Other) return;
                if (cue.Kind == DashState) theirDash = new Gauge(cue.Number, cue.Power);
                else if (cue.Kind == SkillState) theirSkill = new Gauge(cue.Number, cue.Power);
                else if (cue.Number != theirCharacter || cue.Power != theirWeapon || theirIcon == null)
                {
                    theirCharacter = cue.Number;
                    theirWeapon = cue.Power;
                    theirIcon = PlayerSelector.GetWeaponSkillIcon((CharacterName)theirCharacter, theirWeapon);
                    Plugin.Logger.LogInfo($"Duel opponent: {(CharacterName)theirCharacter}, weapon {theirWeapon}, skill picture " +
                        (theirIcon != null ? theirIcon.name : "not found"));
                }
                return;
            }
            if (cue.Kind == DuelRules.Challenge && (!Here || cue.Scene != SceneManager.GetActiveScene().name))
            {
                Send(DuelRules.Decline, cue.From);
                return;
            }
            incoming = cue.Power;
            rules.Receive(link.Me, cue.From, cue.Kind, cue.Number);
        }

        internal static void Left(byte id)
        {
            rules.Left(id);
        }

        internal static void Update()
        {
            Sparks.Update();
            Recover();
            if (rules.Now != DuelRules.Phase.Duelling) { preparing = 0; RestoreLevel(); RestoreMenu(); }
            else if (preparing > 0 && --preparing == 0) Prepare();
            if (link == null || !link.Connected) { DuelClock.Hide(); GetUp(); DuelHealth.End(); OpponentBar.Hide(); rules.Clear(); seen = DuelRules.Phase.Idle; Hide(); return; }
            var keyboard = Keyboard.current;
            var here = SceneManager.GetActiveScene().name;
            if (Here && here != entryScene && PlayerMovement.Instance != null)
            {
                entryScene = here;
                entry = PlayerMovement.Instance.transform.position;
            }
            else if (!Here) entryScene = "";
            if (rules.Now == DuelRules.Phase.Duelling && Time.unscaledTime < placeUntil && PlayerMovement.Instance != null)
                PlayerMovement.Instance.transform.position = new Vector3(start.x, start.y, PlayerMovement.Instance.transform.position.z);
            if (rules.Now != DuelRules.Phase.Idle && (!Here || here != scene) && seen != DuelRules.Phase.Idle) rules.Stop(link.Me);
            if (fallen) LieDown();
            if (keyboard != null && !Chat.Open && !fallen)
            {
                if (keyboard.f4Key.wasPressedThisFrame)
                {
                    if (rules.Now != DuelRules.Phase.Idle) rules.Stop(link.Me);
                    else if (Here) rules.Ask(link.Me, link.Players);
                    else SideLog.Add("Duels are in the training room", 4);
                }
                else if (rules.Now == DuelRules.Phase.Asked)
                {
                    if (keyboard.yKey.wasPressedThisFrame) rules.Answer(true);
                    else if (keyboard.nKey.wasPressedThisFrame) rules.Answer(false);
                }
            }
            if (rules.Now != seen) Changed(here);
            Clock();
            if (rules.Now == DuelRules.Phase.Duelling) Hold();
            if (rules.Now == DuelRules.Phase.Idle || rules.Now == DuelRules.Phase.Duelling) return;

            float now = Time.unscaledTime;
            if (now >= until) { rules.Stop(link.Me); SideLog.Add("No answer to the duel", 4); return; }
            if (now < redraw) return;
            redraw = now + 0.5f;
            Draw(Mathf.CeilToInt(until - now));
        }

        static void Changed(string here)
        {
            var before = seen;
            seen = rules.Now;
            redraw = 0;
            Hide();
            if (before == DuelRules.Phase.Duelling) DuelHealth.End();
            if (seen == DuelRules.Phase.Idle)
            {
                if (before == DuelRules.Phase.Duelling)
                {
                    SideLog.Add(rules.Won ? $"You defeated {Names.Of(rules.Other)}" : rules.Tied ? "Time is up: a draw" :
                        fallen ? "You were defeated" : "The duel is over", 4);
                }
                else SideLog.Add("Duel cancelled", 4);
                return;
            }
            scene = here;
            until = Time.unscaledTime + Wait;
            if (seen == DuelRules.Phase.Duelling)
            {
                touched.Clear();
                touching.Clear();
                fighter = GameManager.Instance.nowChar;
                Rebuild();
                preparing = 3;
                spawned.Clear();
                Shots.Clear();
                sentDash = sentSkill = theirDash = theirSkill = default;
                theirCharacter = -1;
                theirIcon = null;
                repeat = 0;
                var room = PracticeManager.Instance;
                if (room != null)
                {
                    var menu = UnityEngine.Object.FindObjectOfType<NSP.PracticeUI>();
                    if (menu != null) hiddenMenu = menu;
                    room.TryClosePracticeUIFromBack();
                    room.ClosePracticeUI();
                }
                opening = Time.unscaledTime + Opening;
                safe = safeHeavy = 0;
                ends = Time.unscaledTime + Length;
                expired = false;
                shots.Clear();
                SideLog.Add($"Duel with {Names.Of(rules.Other)}. F4 ends it", 6);
            }
        }

        static void Rebuild()
        {
            var selector = PlayerSelector.Instance;
            if (selector == null) return;
            equalizing = true;
            try
            {
                var wolf = UnityEngine.Object.FindObjectOfType<WerewolfScript>();
                if (wolf != null && wolf.IsBeastMode) wolf.TransformToHuman();
                selector.SetPlayer(fighter);
                if (PlayerSelector.CheckUseSubWeapon(fighter)) selector.SetSubWeapon(fighter, GameManager.Instance.nowCharWeaponSubID);
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Duel, rebuilding the character: " + e); }
            finally { equalizing = false; }
        }

        static void Prepare()
        {
            ClearDummies();
            try { Equalize(); }
            catch (Exception e) { Plugin.Logger.LogWarning("Duel, levelling up: " + e); }
            DuelHealth.Begin();
            Separate();
            opening = Time.unscaledTime + Opening;
        }

        static void Clock()
        {
            if (rules.Now != DuelRules.Phase.Duelling || link == null) { DuelClock.Hide(); return; }
            float left = ends - Time.unscaledTime;
            DuelClock.Show(Mathf.Max(0, Mathf.CeilToInt(left)));
            if (left > 0 || expired || !rules.Referee(link.Me)) return;
            expired = true;
            outgoing = Score();
            rules.Expire();
            outgoing = 0;
        }

        static byte Score()
        {
            var data = PlayerData.Instance;
            if (data == null) return 0;
            int extra = (data.ExtraHP?.Count ?? 0) + (data.Shields?.Count ?? 0);
            return (byte)Mathf.Clamp(data.GetCurrentHP(true) + 2 * extra, 0, 255);
        }

        static void Compare()
        {
            byte mine = Score(), theirs = incoming;
            ends = Mathf.Min(ends, Time.unscaledTime);
            Plugin.Logger.LogInfo($"Duel time up: own health {mine}, opponent's {theirs}, in half hearts");
            if (mine < theirs) Defeated();
            else if (mine > theirs) rules.Overrule();
            else rules.Tie();
        }

        static void Draw(int left)
        {
            var words = Rush.Words();
            var language = Plugin.Language;
            var question =
                language.StartsWith("Russian") ? "Дуэль?" :
                language.StartsWith("Korean") ? "결투?" :
                language.StartsWith("Japanese") ? "決闘？" :
                language.StartsWith("Chinese") ? "决斗？" :
                "Duel?";
            shown = true;
            if (rules.Now == DuelRules.Phase.Asked)
                Prompt.Show($"{Names.Of(rules.Other)}: {question}  ({left})", ("Y", words.Accept), ("N", words.Decline));
            else Prompt.Show($"{words.Waiting}  ({left})", ("F4", words.Cancel));
        }

        static void Hide()
        {
            if (!shown) return;
            shown = false;
            Prompt.Hide();
        }
    }
}
