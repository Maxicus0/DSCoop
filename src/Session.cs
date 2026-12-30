using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using PracticeManager = NSP.PracticeManager;

namespace CoopTool
{
    public class Session : MonoBehaviour
    {
        Link link;
        System.Threading.Tasks.Task<System.Collections.Generic.List<(string Network, System.Net.IPAddress Address, System.Net.IPAddress Broadcast)>> addresses;
        readonly System.Collections.Generic.Dictionary<byte, Ghost> ghosts = new();
        readonly System.Collections.Generic.HashSet<byte> unnamed = new();
        readonly Looks looks = new();
        readonly NameTag ownTag = new();
        readonly System.Collections.Generic.List<NameTag> tags = new();
        readonly System.Collections.Generic.List<NameLayout.Box> boxes = new();
        float lastHead = 1;
        static readonly Color OwnName = new(1f, 0.85f, 0.3f), OtherName = Color.white;
        bool wasConnected;
        string lastScene;
        float searchNote;
        int joiningLine, dots;
        double nextSend;
        readonly Frames frames = new();
        const string RushRoomScene = "BossRushRoom";
        string areaScene;
        float outsideSince;
        bool hostLost;

        public Session(IntPtr pointer) : base(pointer) { }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.f5Key.wasPressedThisFrame && link != null)
                {
                    bool guest = Room.Guest;
                    Close();
                    if (!guest) Say("Disconnected", 4);
                }
                if (keyboard.f6Key.wasPressedThisFrame) Open(true);
                if (keyboard.f7Key.wasPressedThisFrame) Open(false);
                if (keyboard.f9Key.wasPressedThisFrame) looks.List();
            }
            Chat.Update(link != null && link.Connected);
            Rush.Update(link != null && link.Connected);
            Duel.Update();
            Dummies.Update(link);
            Room.Update();
            Controls.Hint(link != null && link.Connected);
            Pause.Connected = link != null && link.Connected;
            SideLog.Update();
            Prepare();
            bool allowed = InArea();
            if (allowed) outsideSince = 0;
            else if (outsideSince == 0) outsideSince = Time.unscaledTime;
            if (link == null) return;
            if (!allowed && Time.unscaledTime - outsideSince > 3)
            {
                bool guest = Room.Guest;
                Plugin.Logger.LogInfo($"Disconnected: outside boss rush, training and menus ({SceneManager.GetActiveScene().name}).");
                Close();
                if (!guest) Say("Disconnected: not in boss rush or training", 4);
                return;
            }
            if (hostLost)
            {
                if (!Rush.Together) hostLost = false;
                else if (SceneManager.GetActiveScene().name != RushRoomScene && Spectate.Die()) hostLost = false;
            }
            var scene = SceneManager.GetActiveScene().name;
            Load.Frame(Time.unscaledDeltaTime, scene);
            long polled = Load.Now;
            link.Poll(Environment.TickCount64);
            Attacks.Due();
            Bomber.Update();
            SkipVote.Update();
            Load.Add(Load.Network, polled);
            Load.Report();
            ShowAddresses();
            Sounds.Update();
            if (searchNote > 0 && !link.Connected)
            {
                if (Time.unscaledTime >= searchNote)
                {
                    Close();
                    Say("Host not found. Press F7 to try again", 10);
                    return;
                }
                int now = 1 + (int)(Time.unscaledTime * 2) % 3;
                if (now != dots) SideLog.Change(joiningLine, "Joining" + new string('.', dots = now), 12);
            }
            if (link.Connected != wasConnected)
            {
                wasConnected = link.Connected;
                Plugin.Logger.LogInfo(wasConnected ? "Connected." : "Connection lost.");
            }
        }

        void Prepare()
        {
            bool fast = Rush.Preparing || PlayerMovement.Instance == null;
            long began = Load.Now;
            if (!SharedClear.Ready) SharedClear.Step(fast ? 25 : 8, !fast);
            if (link != null) Load.Add(Load.Setup, began);
        }

        static readonly string[] MenuScenes = { "Lobby", "IntroScene", "Loading_Scene" };

        bool InArea()
        {
            var scene = SceneManager.GetActiveScene().name;
            if (scene != areaScene) areaScene = null;
            if (scene == RushRoomScene || Rush.Together || PracticeManager.Instance != null) areaScene = scene;
            return areaScene != null || Array.IndexOf(MenuScenes, scene) >= 0 || PlayerMovement.Instance == null;
        }

        void ShowAddresses()
        {
            if (addresses == null || !addresses.IsCompleted) return;
            var own = "";
            if (addresses.IsCompletedSuccessfully)
                foreach (var network in addresses.Result)
                {
                    Plugin.Logger.LogInfo($"My address: {network.Address} ({network.Network})");
                    own += $"\n{network.Address}";
                }
            addresses = null;
            if (!link.Connected) Say("Hosting" + own + (Plugin.Warning.Length > 0 ? "\n" + Plugin.Warning.Trim() : ""), 10);
        }

        void LateUpdate()
        {
            Records.Update();
            Spectate.Update(link, Body);
            var player = PlayerMovement.Instance;
            var sr = player != null ? player.sr : null;
            if (link == null || !link.Connected || sr == null) { Hide(); return; }
            Duel.Pose();

            var scene = SceneManager.GetActiveScene().name;
            if (scene != lastScene)
            {
                lastScene = scene;
                Moves.Clear();
                Status.Clear();
                Hits.Forget();
                Attacks.ForgetRoutines();
            }
            long began = Load.Now;
            Moves.Watch();
            Mobs.Update(link);
            Hits.Update();
            Attacks.Update();
            Waves.Update();
            Casts.Update();
            Status.Update(link);
            Load.Add(Load.World, began);
            float head = HeadHeight(player);
            double now = Time.unscaledTimeAsDouble;
            if (now >= nextSend)
            {
                nextSend = now + 0.033;
                var at = sr.transform.position;
                began = Load.Now;
                link.Send(new State { Time = now, X = at.x, Y = at.y, Scene = scene, Down = Spectate.Down, Training = Dummies.Stay, Health = Spectate.Down ? Array.Empty<byte>() : Health.Read(), Head = head, Name = Names.Clean(Plugin.Nickname.Value), Parts = Spectate.Luring ? Array.Empty<Part>() : looks.Parts(sr, frames) });
                Load.Add(Load.Own, began);
            }

            var own = sr.GetComponentInParent<SortingGroup>();
            int layer = own != null ? own.sortingLayerID : sr.sortingLayerID;
            int front = own != null ? own.sortingOrder : looks.Lowest(sr);

            began = Load.Now;
            foreach (var pair in ghosts)
            {
                var ghost = pair.Value;
                ghost.Head = 0;
                if (!ghost.Motion.At(now, out var from, out var to, out var between) || from.Scene != scene || from.Parts == null)
                {
                    ghost.Hide();
                    continue;
                }
                ghost.Show(pair.Key, layer, front - Link.MaxPlayers + pair.Key,
                    new Vector3(Mathf.Lerp(from.X, to.X, between), Mathf.Lerp(from.Y, to.Y, between), sr.transform.position.z));
                ghost.Draw(pair.Key, from, to, between, sr, frames, link);
                ghost.Head = Mathf.Min(from.Head, 3);
            }
            Duel.Fight(Body);
            ShowNames(sr, head, layer, front);
            Load.Add(Load.Others, began);
        }

        void ShowNames(SpriteRenderer body, float head, int layer, int front)
        {
            tags.Clear();
            boxes.Clear();
            if (head > 0 && !Chat.Speaking)
            {
                var me = Names.Clean(Plugin.Nickname.Value);
                AddName(ownTag, null, me.Length > 0 ? me : Names.Of(link.Me), OwnName, body.transform.position, head);
            }
            else ownTag.Hide();

            for (byte id = 0; id < Link.MaxPlayers; id++)
            {
                if (!ghosts.TryGetValue(id, out var ghost)) continue;
                if (ghost.Head > 0 && !Chat.IsSpeaking(id))
                    AddName(ghost.Tag, ghost.Body.transform, Names.Of(id), OtherName, ghost.Body.transform.position, ghost.Head);
                else ghost.Tag.Hide();
            }

            NameLayout.Arrange(boxes);
            for (int i = 0; i < tags.Count; i++)
                tags[i].Place(new Vector3(boxes[i].X, boxes[i].Y, body.transform.position.z), layer, front + 100 + 2 * i);
        }

        [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
        void AddName(NameTag tag, Transform parent, string name, Color colour, Vector3 feet, float head)
        {
            float width = tag.Prepare(parent, name, colour);
            tags.Add(tag);
            boxes.Add(new NameLayout.Box(feet.x, feet.y + head + NameTag.Lift, width, NameTag.Height));
        }

        GameObject Body(byte id) =>
            ghosts.TryGetValue(id, out var ghost) && ghost.Visible ? ghost.Body : null;

        float HeadHeight(PlayerMovement player)
        {
            if (Spectate.Luring || !player.sr.gameObject.activeInHierarchy) return 0;
            float height = player.GetDialogueTopPos().y - player.sr.transform.position.y;
            if (height > 0.2f && height < 3) lastHead = height;
            return lastHead;
        }

        void Arrived(byte id, State state)
        {
            if (!ghosts.TryGetValue(id, out var ghost)) return;
            Names.Learn(id, state.Name);
            if (unnamed.Remove(id)) Say($"{Names.Of(id)} has joined", 4);
            ghost.Motion.Add(state, Time.unscaledTimeAsDouble);
            if (state.Parts != null)
                foreach (var part in state.Parts) frames.Get(part.Frame, link, id);
        }

        void Hide()
        {
            ownTag.Hide();
            foreach (var ghost in ghosts.Values) ghost.Hide();
        }

        void Joined(byte id)
        {
            ghosts[id] = new Ghost();
            Plugin.Logger.LogInfo($"Connected: P{id + 1}. You are P{link.Me + 1}.");
            bool joining = Room.Guest && id == 0;
            if (joining) Records.Guest = true;
            if (!joining) unnamed.Add(id);
            if (searchNote > 0) SideLog.Change(joiningLine, "Joined", 6);
            searchNote = 0;
            Records.SendAll();
            Room.Resend();
        }

        void Left(byte id)
        {
            Plugin.Logger.LogInfo($"P{id + 1} left.");
            Rush.Left(id);
            Duel.Left(id);
            Chat.Left(id);
            Status.Left(id);
            if (ghosts.Remove(id, out var ghost)) ghost.Destroy();
            unnamed.Remove(id);
            Say($"{Names.Of(id)} disconnected", 4);
            Names.Forget(id);
            if (Room.Guest && id == 0)
            {
                Room.Forget();
                Records.Forget();
                Records.Guest = false;
                hostLost = Rush.Together;
            }
        }

        void Say(string words, float seconds)
        {
            SideLog.Add(words, seconds);
        }

        void Open(bool host)
        {
            var taken = System.Diagnostics.Stopwatch.StartNew();
            Close();
            if (!InArea()) { Say("Use this in boss rush, training or a menu", 4); return; }
            try
            {
                int port = Plugin.Port.Value;
                if (!host)
                {
                    var copied = (GUIUtility.systemCopyBuffer ?? "").Trim();
                    if (copied.Split('.').Length == 4 && System.Net.IPAddress.TryParse(copied, out _))
                        Plugin.Address.Value = copied;
                }
                link = host ? Link.Host(port) : Link.Join(Plugin.Address.Value, port);
                link.Note = words => { Plugin.Logger.LogWarning(words); Say(words, 6); };
                link.Failed = e => Plugin.Logger.LogWarning("Message from another player: " + e);
                link.Joined = Joined;
                link.Left = Left;
                link.FrameFor = frames.Bytes;
                link.HitArrived = Hits.Apply;
                link.CrowdArrived = Mobs.Arrived;
                link.SummonArrived = Summons.Arrived;
                Summons.Use(link);
                link.CueArrived = cue =>
                {
                    if (Duel.Owns(cue.Kind)) Duel.Arrived(cue);
                    else if (cue.Kind is SkipVote.Pressed or SkipVote.Finished or SkipVote.Declined) SkipVote.Arrived(cue);
                    else Bomber.Arrived(cue);
                };
                Bomber.Use(link);
                SkipVote.Use(link);
                Duel.Use(link);
                link.CastArrived = Casts.Arrived;
                Casts.Use(link);
                link.AttackArrived = Attacks.Arrived;
                link.SightArrived = Attacks.Saw;
                link.ChaseArrived = Homing.Arrived;
                Homing.Use(link);
                link.AilsArrived = Status.Arrived;
                link.PopArrived = Orbs.Arrived;
                link.WaveArrived = Waves.Arrived;
                Waves.Send = link.Send;
                link.RoomArrived = Room.Arrived;
                Room.Guest = !host;
                Room.Share = host ? link.Send : null;
                Room.Ask = host ? null : link.Send;
                link.WishArrived = Room.Wished;
                Orbs.Broke = link.Send;
                Attacks.Use(link);
                Rush.Hosting = host;
                Rush.Use(link);
                link.InviteArrived = Rush.Invited;
                link.AnswerArrived = Rush.Answered;
                Rush.Ask = link.Send;
                Rush.Reply = link.Send;
                Records.Guest = !host;
                Records.Share = host ? link.Send : null;
                link.RecordArrived = Records.Arrived;
                Hits.Dealt = link.Send;
                link.FrameArrived = frames.Add;
                link.LineArrived = line => Chat.Hear(line, Body(line.From)?.transform);
                Chat.Said = link.Send;
                link.SpawnArrived = Dummies.Apply;
                Dummies.Changed = link.Send;
                link.NoiseArrived = Sounds.Hear;
                Sounds.Played = link.Send;
                link.StateArrived = Arrived;
                Plugin.Logger.LogInfo($"Connection set up in {taken.ElapsedMilliseconds} ms");
                Application.runInBackground = true;
                Plugin.Logger.LogInfo(host ? "Hosting on UDP port " + port : "Looking for the host on UDP port " + port);
                if (host)
                {
                                        addresses = System.Threading.Tasks.Task.Run(Link.Networks);
                }
                else
                {
                    if (Plugin.Warning.Length > 0) Say(Plugin.Warning.Trim(), 8);
                    searchNote = Time.unscaledTime + 8;
                    joiningLine = SideLog.Add("Joining...", 12);
                    dots = 3;
                }
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError("Could not start: " + e);
                Close();
                Say(host ? "Could not host. Is another copy already hosting?" : "Could not join: see the log", 6);
            }
        }

        void Close()
        {
            Spectate.Close();
            Duel.Use(null);
            Health.Forget();
            Summons.Use(null);
            Bomber.Use(null);
            SkipVote.Use(null);
            Casts.Use(null);
            Attacks.Use(null);
            Homing.Use(null);
            Attacks.Update();
            Hits.Dealt = null;
            Orbs.Broke = null;
            Waves.Send = null;
            Waves.Clear();
            Room.Share = null;
            Room.Ask = null;
            Room.Guest = false;
            Room.Forget();
            Rush.Ask = null;
            Rush.Reply = null;
            Rush.Clear();
            Rush.Use(null);
            Records.Share = null;
            Records.Guest = false;
            Records.Forget();
            Chat.Said = null;
            Dummies.Changed = null;
            Sounds.Played = null;
            Sounds.Clear();
            Chat.Clear();
            unnamed.Clear();
            link?.Dispose();
            link = null;
            addresses = null;
            hostLost = false;
            wasConnected = false;
            frames.Clear();
            if (searchNote > 0) SideLog.Remove(joiningLine);
            searchNote = 0;
            Moves.Clear();
            Status.Clear();
            Mobs.Clear();
            Pause.Connected = false;
            foreach (var ghost in ghosts.Values) ghost.Destroy();
            ghosts.Clear();
            Names.Clear();
        }

        void OnApplicationQuit() => Close();
    }
}
