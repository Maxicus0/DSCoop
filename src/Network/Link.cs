using System;
using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.IO;
using System.Net;
using System.Net.Sockets;

namespace CoopTool
{
    public sealed class Link : IDisposable
    {
        const uint Magic = 0x4343535F;
        const byte Hello = 1, Data = 2, Bye = 3, Want = 4, Picture = 5, Struck = 6, Got = 7, Said = 8, Stood = 9, Heard = 10, Invited = 11, Answered = 12, Best = 13, Placed = 14, Called = 15, Began = 16, Ailing = 17, Popped = 18, Waved = 19, Roomed = 20, Wished = 21, Welcome = 22, Roster = 23, Ping = 24, Full = 25, Sighted = 26, Chased = 27, Cued = 28, Casted = 29;
        public const int MaxPlayers = 5;
        public const byte Everyone = 255;
        public const int LongestLine = 200, MostDummies = 32;
        public const int Largest = 60000;
        public const int MostParts = 64, MostMobs = 48;
        const long Timeout = 20000;
        const int Header = 11;

        sealed class Peer
        {
            public byte Id;
            public uint Key, Session;
            public IPEndPoint End;
            public long Heard, Resent;
            public bool Settled;
            public uint Messages, NewestRoom, NewestAttack;
            public readonly Dictionary<uint, byte[]> Unconfirmed = new();
            public readonly HashSet<uint> Applied = new();
            public readonly uint[] NewestSpawn = new uint[3];
        }

        sealed class Remote
        {
            public uint Generation, Received, NewestPlaced, NewestAiled;
            public State State;
            public bool Seen;
        }

        readonly UdpClient socket;
        readonly SteamWire steam;
        readonly bool hosting;
        readonly int port;
        readonly string[] addresses;
        readonly Dictionary<byte, Peer> peers = new();
        readonly Dictionary<byte, Remote> remotes = new();
        readonly uint key;
        uint session, generation, sent, placed, ailed;
        long greeted, listed, pinged;
        bool full;
        List<IPEndPoint> targets;
        long targetsAt;
        System.Threading.Tasks.Task<(List<IPEndPoint> Found, List<string> Wrong)> looking;

        public byte Me { get; private set; }
        public bool Connected => peers.Count > 0;
        public IReadOnlyCollection<byte> Players => remotes.Keys;
        public bool Has(byte id) => remotes.ContainsKey(id);
        public bool TryState(byte id, out State state)
        {
            state = default;
            if (!remotes.TryGetValue(id, out var remote) || !remote.Seen) return false;
            state = remote.State;
            return true;
        }

        public Action<byte> Joined, Left;
        internal Action<Phrase, object[]> Note;
        public Action<Hit> HitArrived;
        public Action<Crowd> CrowdArrived;
        public Action<Ails> AilsArrived;
        public Action<Summon> SummonArrived;
        public Action<Cue> CueArrived;
        public Action<Cast> CastArrived;
        public Action<Pop> PopArrived;
        public Action<Wave> WaveArrived;
        public Action<RoomView> RoomArrived;
        public Action<Attack> AttackArrived;
        public Action<Sight> SightArrived;
        public Action<Chase> ChaseArrived;
        public Action<Wish> WishArrived;
        public Action<Invite> InviteArrived;
        public Action<Answer> AnswerArrived;
        public Action<Record> RecordArrived;
        public Action<Line> LineArrived;
        public Action<Noise> NoiseArrived;
        public Action<Spawned> SpawnArrived;
        public Action<byte, State> StateArrived;
        public Func<long, byte[]> FrameFor;
        public Action<long, byte[]> FrameArrived;
        public Func<bool> Lose;
        public Action<Exception> Failed;

        public void Send(Hit hit) => Surely(Struck, Everyone, w =>
        {
            w.Write(hit.Scene ?? ""); w.Write(hit.Target ?? "");
            w.Write(hit.X); w.Write(hit.Y); w.Write(hit.Damage);
            w.Write(hit.Anim); w.Write(hit.From);
            w.Write(hit.Lethal); w.Write(hit.Id);
        });

        public void Send(Line line) => Surely(Said, Everyone, w =>
        {
            w.Write(line.Text ?? "");
            w.Write(line.Wait); w.Write(line.X); w.Write(line.Y); w.Write(line.Typed);
        });

        public void Send(Spawned change) => Surely(Stood, Everyone, w =>
        {
            w.Write(change.Scene ?? ""); w.Write(change.Kind); w.Write(change.Count);
            w.Write(change.X); w.Write(change.Y);
        });

        public void Send(Invite invite) => Surely(Invited, Everyone, w =>
        {
            w.Write(invite.Id); w.Write(invite.Theme); w.Write(invite.Level);
            w.Write(invite.Key ?? ""); w.Write(invite.Toughness); w.Write(invite.Go);
        });

        public void Send(Answer answer) => Surely(Answered, answer.To, w => { w.Write(answer.Id); w.Write(answer.Yes); });

        public void Send(Record record) => Surely(Best, Everyone, w =>
        {
            w.Write(record.Boss ?? ""); w.Write(record.Level);
            w.Write(record.First); w.Write(record.Second); w.Write(record.Third); w.Write(record.Run);
        });

        public void Send(Wish wish) => Surely(Wished, 0, w =>
        {
            w.Write(wish.Kind); w.Write(wish.Value); w.Write(wish.Key ?? "");
        });

        public void Send(Cue cue) => Surely(Cued, Everyone, w => { w.Write(cue.Scene ?? ""); w.Write(cue.Kind); w.Write(cue.Number); w.Write(cue.Power); });

        public void Send(Cast cast) => Surely(Casted, Everyone, w =>
        {
            w.Write(cast.Scene ?? ""); w.Write(cast.Kind); w.Write(cast.What); w.Write(cast.Id);
            w.Write(cast.X); w.Write(cast.Y); w.Write(cast.A); w.Write(cast.B);
        });

        public void Send(Summon summon) => Surely(Called, Everyone, w =>
        {
            w.Write(summon.Scene ?? ""); w.Write(summon.X); w.Write(summon.Y);
        });

        public void Send(Attack attack) => Surely(Began, Everyone, w =>
        {
            w.Write(attack.Scene ?? ""); w.Write(attack.Tree ?? ""); w.Write(attack.Name ?? ""); w.Write(attack.Index);
            w.Write(attack.X); w.Write(attack.Y); w.Write(attack.Seed);
            w.Write(attack.BossX); w.Write(attack.BossY); w.Write(attack.Target);
            w.Write(attack.Platform); w.Write(attack.Flames);
        });

        public void Send(Sight sight) => Surely(Sighted, Everyone, w =>
        {
            w.Write(sight.Seed); w.Write(sight.Name ?? ""); w.Write(sight.Number); w.Write(sight.Step);
            w.Write(sight.X); w.Write(sight.Y);
        });

        public void Send(Chase chase) => Once(Chased, Everyone, w =>
        {
            w.Write(chase.Seed); w.Write(chase.Kind); w.Write(chase.Index); w.Write(chase.Time);
            w.Write(chase.X); w.Write(chase.Y); w.Write(chase.Angle);
        });

        public void Send(Wave wave) => Surely(Waved, Everyone, w =>
        {
            w.Write(wave.Scene ?? ""); w.Write(wave.Wake); w.Write(wave.Index); w.Write(wave.X); w.Write(wave.Y);
        });

        public void Send(RoomView room) => Surely(Roomed, Everyone, w =>
        {
            w.Write(room.Theme);
            w.Write((byte)room.Levels.Length);
            foreach (var (name, level) in room.Levels) { w.Write(name); w.Write(level); }
            w.Write((byte)room.Bosses.Length);
            foreach (var (boss, status) in room.Bosses) { w.Write(boss); w.Write(status); }
            foreach (var list in new[] { room.Cleared, room.Open })
            {
                w.Write((byte)list.Length);
                foreach (var (theme, value) in list) { w.Write(theme); w.Write(value); }
            }
        });

        public void Send(Ails ails) => Once(Ailing, Everyone, w =>
        {
            w.Write(++ailed);
            w.Write(ails.Scene ?? "");
            w.Write((byte)ails.List.Length);
            foreach (var ail in ails.List)
            {
                w.Write(ail.Id);
                w.Write((byte)ail.Shown.Length); w.Write(ail.Shown);
                w.Write((byte)ail.Texts.Length);
                foreach (var (at, text) in ail.Texts) { w.Write(at); w.Write(text); }
            }
        });

        public void Send(Crowd crowd) => Once(Placed, Everyone, w =>
        {
            w.Write(++placed);
            w.Write(crowd.Scene ?? "");
            w.Write(crowd.Time);
            w.Write((byte)crowd.Mobs.Length);
            foreach (var mob in crowd.Mobs)
            {
                w.Write(mob.Id); w.Write(mob.Name ?? ""); w.Write(mob.X); w.Write(mob.Y); w.Write(mob.Facing); w.Write(mob.Dead); w.Write(mob.Invincible);
            }
        });

        public void Send(Pop pop) => Surely(Popped, Everyone, w =>
        {
            w.Write(pop.Scene ?? ""); w.Write(pop.Kind); w.Write(pop.X); w.Write(pop.Y);
        });

        public void Send(Noise noise) => Once(Heard, Everyone, w =>
        {
            w.Write(noise.Scene ?? ""); w.Write(noise.Name ?? "");
            w.Write(noise.Variation ?? ""); w.Write(noise.Volume);
        });

        public void Send(State state) => Once(Data, Everyone, w =>
        {
            w.Write(++sent);
            w.Write(state.Time);
            w.Write(state.X); w.Write(state.Y);
            w.Write(state.Scene ?? "");
            w.Write(state.Down);
            w.Write(state.Training);
            w.Write(state.Head);
            w.Write(state.Name ?? "");
            var health = state.Health ?? Array.Empty<byte>();
            int icons = Math.Min(health.Length, byte.MaxValue);
            w.Write((byte)icons);
            w.Write(health, 0, icons);
            var parts = state.Parts ?? Array.Empty<Part>();
            int count = Math.Min(parts.Length, MostParts);
            w.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                WritePart(w, parts[i]);
            }
        });

        static void WritePart(BinaryWriter w, in Part p)
        {
            w.Write(p.Key);
            w.Write(p.Frame);
            w.Write(p.X); w.Write(p.Y); w.Write(p.ScaleX); w.Write(p.ScaleY);
            w.Write(unchecked((ushort)(int)Math.Round(p.Angle / 360.0 * 65536)));
            w.Write((byte)((p.FlipX ? 1 : 0) | (p.FlipY ? 2 : 0)));
            w.Write(p.Layer);
            w.Write((short)Math.Clamp(p.Order, short.MinValue, short.MaxValue));
            w.Write((byte)p.Group);
            w.Write(Shade(p.R)); w.Write(Shade(p.G)); w.Write(Shade(p.B)); w.Write(Shade(p.A));
        }

        static byte Shade(float value) => (byte)(Math.Clamp(value, 0f, 1f) * 255 + 0.5f);

        static Part ReadPart(BinaryReader r)
        {
            var p = new Part
            {
                Key = r.ReadInt32(), Frame = r.ReadInt64(),
                X = r.ReadSingle(), Y = r.ReadSingle(), ScaleX = r.ReadSingle(), ScaleY = r.ReadSingle(),
                Angle = r.ReadUInt16() * (360f / 65536)
            };
            byte flips = r.ReadByte();
            p.FlipX = (flips & 1) != 0;
            p.FlipY = (flips & 2) != 0;
            p.Layer = r.ReadInt32();
            p.Order = r.ReadInt16();
            p.Group = r.ReadByte() & 31;
            p.R = r.ReadByte() / 255f; p.G = r.ReadByte() / 255f; p.B = r.ReadByte() / 255f; p.A = r.ReadByte() / 255f;
            return p;
        }

        public void Ask(long frame, byte owner) => Once(Want, owner, w => w.Write(frame));

        Link(UdpClient socket, SteamWire steam, bool hosting, int port, string[] addresses)
        {
            this.socket = socket;
            this.steam = steam;
            this.hosting = hosting;
            this.port = port;
            this.addresses = addresses;
            var random = new byte[4];
            using (var dice = System.Security.Cryptography.RandomNumberGenerator.Create()) dice.GetBytes(random);
            key = BitConverter.ToUInt32(random, 0);
            if (steam != null)
                steam.Connected = end =>
                {
                    foreach (var peer in peers.Values)
                        if (peer.End.Equals(end)) return true;
                    return false;
                };
            if (socket == null) return;
            socket.Client.ReceiveBufferSize = 1 << 21;
            socket.Client.SendBufferSize = 1 << 20;
        }

        // lan: listen and search on the local network. friends: Steam, or null without it. Both can be used at once.
        // open: public mode on Steam, where people who are not friends are accepted too. It has no effect on the local network.
        public static Link Host(int port, ISteam friends = null, bool lan = true, bool open = false)
        {
            if (!lan && friends == null) throw new InvalidOperationException("No way to connect.");
            var socket = lan ? new UdpClient(new IPEndPoint(IPAddress.Any, port)) : null;
            return new(socket, Wire(socket, friends, true, 0, open), true, port, null);
        }

        public static Link Join(string addresses, int port, ISteam friends = null, bool lan = true, bool open = false)
        {
            if (!lan && friends == null) throw new InvalidOperationException("No way to connect.");
            var list = new List<string>();
            ulong named = 0;
            foreach (var text in (addresses ?? "").Split(new[] { ',', ';', ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                if (IsSteamId(text, out var id)) named = id;
                else list.Add(text);
            var socket = lan ? new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true } : null;
            return new Link(socket, Wire(socket, friends, false, named, open), false, port, list.ToArray());
        }

        static SteamWire Wire(UdpClient socket, ISteam friends, bool hosting, ulong named, bool open)
        {
            try { return friends == null ? null : new SteamWire(friends, hosting, named, open); }
            catch { socket?.Dispose(); throw; } // or the port stays taken
        }

        // A person's Steam ID is 17 digits and starts with 7656.
        public static bool IsSteamId(string text, out ulong id)
        {
            id = 0;
            return text != null && text.Length == 17 && text.StartsWith("7656", StringComparison.Ordinal) && ulong.TryParse(text, out id);
        }

        public static List<(string Network, IPAddress Address, IPAddress Broadcast)> Networks()
        {
            var found = new List<(string Network, IPAddress Address, IPAddress Broadcast)>();
            try
            {
                foreach (var card in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (card.OperationalStatus != OperationalStatus.Up || card.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var one in card.GetIPProperties().UnicastAddresses)
                    {
                        if (one.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        IPAddress broadcast = null;
                        var mask = one.IPv4Mask?.GetAddressBytes();
                        if (mask != null && mask.Length == 4 && mask[0] != 0 && mask[3] < 254)
                        {
                            var bytes = one.Address.GetAddressBytes();
                            for (int i = 0; i < 4; i++) bytes[i] |= (byte)~mask[i];
                            broadcast = new IPAddress(bytes);
                        }
                        found.Add((card.Name, one.Address, broadcast));
                    }
                }
            }
            catch (Exception) { }
            return found;
        }

        List<IPEndPoint> Targets(long now)
        {
            if (looking != null && looking.IsCompleted)
            {
                if (looking.IsCompletedSuccessfully)
                {
                    targets = looking.Result.Found;
                    foreach (var text in looking.Result.Wrong) Note?.Invoke(Phrase.NotAnAddress, new object[] { text });
                }
                looking = null;
            }
            if (looking == null && (targets == null || now - targetsAt >= 10000))
            {
                targetsAt = now;
                string[] typed = addresses;
                int to = port;
                looking = System.Threading.Tasks.Task.Run(() => Find(typed, to));
            }
            return targets ?? new List<IPEndPoint> { new(IPAddress.Loopback, port), new(IPAddress.Broadcast, port) };
        }

        static (List<IPEndPoint>, List<string>) Find(string[] typed, int port)
        {
            var found = new HashSet<IPAddress> { IPAddress.Loopback, IPAddress.Broadcast };
            var wrong = new List<string>();
            foreach (var network in Networks())
                if (network.Broadcast != null) found.Add(network.Broadcast);
            foreach (var text in typed)
            {
                try
                {
                    if (IPAddress.TryParse(text, out var address)) { if (address.AddressFamily == AddressFamily.InterNetwork) found.Add(address); }
                    else foreach (var named in Dns.GetHostAddresses(text))
                        if (named.AddressFamily == AddressFamily.InterNetwork) found.Add(named);
                }
                catch (Exception e) when (e is SocketException || e is ArgumentException) { wrong.Add(text); }
            }
            var ends = new List<IPEndPoint>();
            foreach (var address in found) ends.Add(new IPEndPoint(address, port));
            return (ends, wrong);
        }

        public void Poll(long now)
        {
            for (int i = 0; i < 512 && socket != null && socket.Available > 0; i++)
            {
                try
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    Read(socket.Receive(ref from), from, now);
                }
                catch (SocketException) { }
                catch (Exception e) { Failed?.Invoke(e); }
            }
            if (steam != null)
            {
                steam.Tick(now);
                for (int i = 0; i < 512 && steam.Receive(out var bytes, out var from); i++)
                {
                    try { Read(bytes, from, now); }
                    catch (Exception e) { Failed?.Invoke(e); }
                }
            }
            foreach (var peer in new List<Peer>(peers.Values))
            {
                if (now - peer.Heard > Timeout)
                {
                    Note?.Invoke(Phrase.LostPlayer, new object[] { peer.Id + 1, Timeout / 1000 });
                    Drop(peer);
                    continue;
                }
                if (now - peer.Resent < 200) continue;
                peer.Resent = now;
                foreach (var message in peer.Unconfirmed.Values) Put(message, peer.End);
            }
            if (hosting)
            {
                if (now - listed >= 500) { listed = now; SendRoster(); }
            }
            else if (Connected)
            {
                if (now - pinged >= 1000) { pinged = now; Once(Ping, 0, null); }
            }
            else if (now - greeted >= 1000)
            {
                greeted = now;
                var packet = Packet(Hello, 0, 0, key, w => w.Write(session));
                if (socket != null)
                    foreach (var target in Targets(now)) Put(packet, target);
                if (steam != null)
                    foreach (var target in steam.Targets(now)) Put(packet, target);
            }
        }

        void SendRoster() => Once(Roster, Everyone, w =>
        {
            w.Write((byte)(peers.Count + 1));
            w.Write((byte)0); w.Write(1u);
            foreach (var peer in peers.Values) { w.Write(peer.Id); w.Write(remotes[peer.Id].Generation); }
        });

        void Add(byte id, uint since)
        {
            remotes[id] = new Remote { Generation = since };
            Joined?.Invoke(id);
        }

        void Remove(byte id)
        {
            if (remotes.Remove(id)) Left?.Invoke(id);
        }

        void Drop(Peer peer)
        {
            peers.Remove(peer.Id);
            if (hosting) { Remove(peer.Id); return; }
            foreach (var id in new List<byte>(remotes.Keys)) Remove(id);
            session++;
            targets = null;
        }

        void Greeted(uint sender, uint attempt, IPEndPoint end, long now)
        {
            Peer known = null;
            foreach (var peer in peers.Values)
                if (peer.Key == sender) known = peer;
            if (known != null && known.Session != attempt) { Drop(known); known = null; }
            if (known == null)
            {
                byte id = 1;
                while (peers.ContainsKey(id)) id++;
                if (id >= MaxPlayers) { Put(Packet(Full, 0, 0, 0, null), end); return; }
                peers[id] = known = new Peer { Id = id, Key = sender, Session = attempt, End = end, Heard = now };
                Add(id, ++generation);
            }
            if (!known.Settled) known.End = end;
            known.Heard = now;
            Put(Packet(Welcome, 0, known.Id, 0, w => { w.Write(sender); w.Write(attempt); }), end);
        }

        void Read(byte[] bytes, IPEndPoint end, long now)
        {
            if (bytes.Length < Header) return;
            using var r = new BinaryReader(new MemoryStream(bytes));
            if (r.ReadUInt32() != Magic) return;
            byte type = r.ReadByte(), from = r.ReadByte(), to = r.ReadByte();
            uint sender = r.ReadUInt32();

            Peer peer = null;
            if (hosting)
            {
                if (type == Hello) { Greeted(sender, r.ReadUInt32(), end, now); return; }
                foreach (var one in peers.Values)
                    if (one.Key == sender) peer = one;
                if (peer == null) return;
                peer.End = end;
                peer.Settled = true;
                from = peer.Id;
            }
            else
            {
                if (type == Welcome)
                {
                    if (r.ReadUInt32() != key || r.ReadUInt32() != session || Connected) return;
                    Me = to;
                    full = false;
                    peers[0] = new Peer { Id = 0, End = end, Heard = now };
                    Add(0, 1);
                    pinged = now;
                    Once(Ping, 0, null);
                    return;
                }
                if (type == Full && !Connected)
                {
                    if (!full) Note?.Invoke(Phrase.HostFull, new object[] { steam != null && steam.Owns(end) ? "Steam" : end.Address, MaxPlayers });
                    full = true;
                    return;
                }
                if (!peers.TryGetValue(0, out peer) || !end.Equals(peer.End)) return;
            }
            peer.Heard = now;
            if (type == Bye) { Drop(peer); return; }
            if (type == Got) { peer.Unconfirmed.Remove(r.ReadUInt32()); return; }

            if (Reliable(type))
            {
                uint number = r.ReadUInt32();
                Put(Packet(Got, Me, peer.Id, key, w => w.Write(number)), peer.End);
                if (!peer.Applied.Add(number)) return;
                if (hosting)
                {
                    bool relay = to == Everyone && (type == Struck || type == Said || type == Stood || type == Invited || type == Cued || type == Casted || type == Popped);
                    if (relay || (to != 0 && to != Everyone && type == Answered))
                    {
                        var body = new byte[bytes.Length - Header - 4];
                        Array.Copy(bytes, Header + 4, body, 0, body.Length);
                        foreach (var other in new List<Peer>(peers.Values))
                            if (other.Id != from && (relay || other.Id == to)) Deliver(other, type, from, body);
                    }
                    if (to != 0 && to != Everyone) return;
                }
                Apply(peer, type, from, number, r);
                return;
            }

            if (hosting && to != 0 && from != to)
            {
                bool all = to == Everyone && (type == Data || type == Ailing || type == Heard);
                if (all || (to != Everyone && (type == Want || type == Picture)))
                {
                    var copy = (byte[])bytes.Clone();
                    copy[5] = from;
                    Array.Clear(copy, 7, 4);
                    foreach (var other in peers.Values)
                        if (other.Id != from && (all || other.Id == to)) Put(copy, other.End);
                }
                if (to != Everyone) return;
            }
            ReadOnce(type, from, r);
        }

        static bool Reliable(byte type) => type == Struck || type == Said || type == Stood || type == Invited ||
            type == Answered || type == Best || type == Called || type == Began || type == Waved || type == Roomed || type == Wished || type == Sighted || type == Cued || type == Casted || type == Popped;

        void ReadOnce(byte type, byte from, BinaryReader r)
        {
            if (type == Roster && !hosting)
            {
                var present = new HashSet<byte>();
                for (int i = r.ReadByte(); i > 0; i--)
                {
                    byte id = r.ReadByte();
                    uint since = r.ReadUInt32();
                    if (id == Me) continue;
                    present.Add(id);
                    if (remotes.TryGetValue(id, out var old) && old.Generation != since) Remove(id);
                    if (!remotes.ContainsKey(id)) Add(id, since);
                }
                foreach (var id in new List<byte>(remotes.Keys))
                    if (!present.Contains(id)) Remove(id);
                return;
            }
            if (type == Want)
            {
                long id = r.ReadInt64();
                var picture = FrameFor?.Invoke(id);
                if (picture != null && picture.Length <= Largest)
                    Once(Picture, from, w => { w.Write(id); w.Write(picture.Length); w.Write(picture); });
                return;
            }
            if (type == Picture)
            {
                long id = r.ReadInt64();
                int length = r.ReadInt32();
                if (length > 0 && length <= Largest)
                {
                    var picture = r.ReadBytes(length);
                    if (picture.Length == length) FrameArrived?.Invoke(id, picture);
                }
                return;
            }
            if (!remotes.TryGetValue(from, out var remote)) return;
            if (type == Data)
            {
                uint number = r.ReadUInt32();
                if (number <= remote.Received) return;
                var state = new State { Time = r.ReadDouble(), X = r.ReadSingle(), Y = r.ReadSingle(), Scene = r.ReadString(), Down = r.ReadBoolean(), Training = r.ReadSingle(), Head = r.ReadSingle(), Name = r.ReadString() };
                state.Health = r.ReadBytes(r.ReadByte());
                state.Parts = new Part[Math.Min((int)r.ReadByte(), MostParts)];
                for (int i = 0; i < state.Parts.Length; i++)
                    state.Parts[i] = ReadPart(r);
                remote.Received = number;
                remote.State = state;
                remote.Seen = true;
                StateArrived?.Invoke(from, state);
            }
            if (type == Placed && from == 0)
            {
                uint number = r.ReadUInt32();
                if (number <= remote.NewestPlaced) return;
                remote.NewestPlaced = number;
                var crowd = new Crowd { Scene = r.ReadString(), Time = r.ReadDouble(), Mobs = new Mob[Math.Min((int)r.ReadByte(), MostMobs)] };
                for (int i = 0; i < crowd.Mobs.Length; i++)
                    crowd.Mobs[i] = new Mob
                    {
                        Id = r.ReadInt32(), Name = r.ReadString(), X = r.ReadSingle(), Y = r.ReadSingle(), Facing = r.ReadSingle(), Dead = r.ReadBoolean(), Invincible = r.ReadBoolean()
                    };
                CrowdArrived?.Invoke(crowd);
            }
            if (type == Ailing)
            {
                uint number = r.ReadUInt32();
                if (number <= remote.NewestAiled) return;
                remote.NewestAiled = number;
                var ails = new Ails { From = from, Scene = r.ReadString(), List = new Ail[Math.Min((int)r.ReadByte(), MostMobs)] };
                for (int i = 0; i < ails.List.Length; i++)
                {
                    var ail = new Ail { Id = r.ReadInt32(), Shown = r.ReadBytes(r.ReadByte()) };
                    ail.Texts = new (byte, string)[r.ReadByte()];
                    for (int t = 0; t < ail.Texts.Length; t++) ail.Texts[t] = (r.ReadByte(), r.ReadString());
                    ails.List[i] = ail;
                }
                AilsArrived?.Invoke(ails);
            }
            if (type == Chased && from == 0)
                ChaseArrived?.Invoke(new Chase
                {
                    Seed = r.ReadInt32(), Kind = r.ReadByte(), Index = r.ReadByte(), Time = r.ReadSingle(),
                    X = r.ReadSingle(), Y = r.ReadSingle(), Angle = r.ReadSingle()
                });
            if (type == Heard)
                NoiseArrived?.Invoke(new Noise
                {
                    Scene = r.ReadString(), Name = r.ReadString(), Variation = r.ReadString(), Volume = r.ReadSingle()
                });
        }

        void Apply(Peer peer, byte type, byte from, uint number, BinaryReader r)
        {
            if (type == Struck)
                HitArrived?.Invoke(new Hit
                {
                    Scene = r.ReadString(), Target = r.ReadString(),
                    X = r.ReadSingle(), Y = r.ReadSingle(), Damage = r.ReadInt32(),
                    Anim = r.ReadInt32(), From = r.ReadInt32(), Lethal = r.ReadBoolean(), Id = r.ReadInt32()
                });
            if (type == Invited)
                InviteArrived?.Invoke(new Invite
                {
                    Id = r.ReadInt32(), Theme = r.ReadInt32(), Level = r.ReadInt32(),
                    Key = r.ReadString(), Toughness = r.ReadSingle(), Go = r.ReadBoolean(), From = from
                });
            if (type == Answered) AnswerArrived?.Invoke(new Answer { Id = r.ReadInt32(), Yes = r.ReadBoolean(), From = from });
            if (type == Best)
                RecordArrived?.Invoke(new Record
                {
                    Boss = r.ReadString(), Level = r.ReadInt32(),
                    First = r.ReadSingle(), Second = r.ReadSingle(), Third = r.ReadSingle(), Run = r.ReadSingle()
                });
            if (type == Said)
            {
                var line = new Line
                {
                    Text = r.ReadString(), Wait = r.ReadSingle(),
                    X = r.ReadSingle(), Y = r.ReadSingle(), Typed = r.ReadBoolean(), From = from
                };
                if (line.Text.Length <= LongestLine) LineArrived?.Invoke(line);
            }
            if (type == Stood)
            {
                var change = new Spawned
                {
                    Scene = r.ReadString(), Kind = r.ReadInt32(), Count = r.ReadInt32(),
                    X = r.ReadSingle(), Y = r.ReadSingle()
                };
                if (change.Kind is 1 or 2 && change.Count >= 0 && change.Count <= MostDummies
                    && number > peer.NewestSpawn[change.Kind])
                {
                    peer.NewestSpawn[change.Kind] = number;
                    SpawnArrived?.Invoke(change);
                }
            }
            if (type == Wished && hosting) WishArrived?.Invoke(new Wish { Kind = r.ReadByte(), Value = r.ReadInt32(), Key = r.ReadString() });
            if (type == Popped) PopArrived?.Invoke(new Pop { Scene = r.ReadString(), Kind = r.ReadByte(), X = r.ReadSingle(), Y = r.ReadSingle() });
            if (type == Cued) CueArrived?.Invoke(new Cue { Scene = r.ReadString(), Kind = r.ReadByte(), Number = r.ReadByte(), Power = r.ReadByte(), From = from });
            if (type == Casted)
                CastArrived?.Invoke(new Cast
                {
                    Scene = r.ReadString(), Kind = r.ReadByte(), What = r.ReadByte(), Id = r.ReadInt32(),
                    X = r.ReadSingle(), Y = r.ReadSingle(), A = r.ReadSingle(), B = r.ReadSingle()
                });
            if (type == Called) SummonArrived?.Invoke(new Summon { Scene = r.ReadString(), X = r.ReadSingle(), Y = r.ReadSingle() });
            if (type == Waved)
                WaveArrived?.Invoke(new Wave { Scene = r.ReadString(), Wake = r.ReadBoolean(), Index = r.ReadByte(), X = r.ReadSingle(), Y = r.ReadSingle() });
            if (type == Roomed)
            {
                var room = new RoomView { Theme = r.ReadInt32() };
                room.Levels = new (string, int)[r.ReadByte()];
                for (int i = 0; i < room.Levels.Length; i++) room.Levels[i] = (r.ReadString(), r.ReadInt32());
                room.Bosses = new (string, int)[r.ReadByte()];
                for (int i = 0; i < room.Bosses.Length; i++) room.Bosses[i] = (r.ReadString(), r.ReadInt32());
                (int, int)[] Pairs()
                {
                    var list = new (int, int)[r.ReadByte()];
                    for (int i = 0; i < list.Length; i++) list[i] = (r.ReadInt32(), r.ReadInt32());
                    return list;
                }
                room.Cleared = Pairs();
                room.Open = Pairs();
                if (number > peer.NewestRoom) { peer.NewestRoom = number; RoomArrived?.Invoke(room); }
            }
            if (type == Sighted)
                SightArrived?.Invoke(new Sight
                {
                    Seed = r.ReadInt32(), Name = r.ReadString(), Number = r.ReadByte(), Step = r.ReadByte(),
                    X = r.ReadSingle(), Y = r.ReadSingle()
                });
            if (type == Began)
            {
                var attack = new Attack { Scene = r.ReadString(), Tree = r.ReadString(), Name = r.ReadString(), Index = r.ReadInt32(), X = r.ReadSingle(), Y = r.ReadSingle(), Seed = r.ReadInt32() };
                attack.BossX = r.ReadSingle();
                attack.BossY = r.ReadSingle();
                attack.Target = r.ReadByte();
                attack.Platform = r.ReadInt32();
                attack.Flames = r.ReadInt32();
                if (number > peer.NewestAttack)
                {
                    peer.NewestAttack = number;
                    AttackArrived?.Invoke(attack);
                }
            }
        }

        static byte[] Packet(byte type, byte from, byte to, uint sender, Action<BinaryWriter> body)
        {
            var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write(Magic);
            w.Write(type); w.Write(from); w.Write(to); w.Write(sender);
            body?.Invoke(w);
            w.Flush();
            return stream.ToArray();
        }

        void Once(byte type, byte to, Action<BinaryWriter> body)
        {
            if (!Connected) return;
            var packet = Packet(type, Me, to, key, body);
            foreach (var peer in peers.Values)
                if (!hosting || to == Everyone || to == peer.Id) Put(packet, peer.End);
        }

        void Surely(byte type, byte to, Action<BinaryWriter> body)
        {
            if (!Connected) return;
            var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            body(w);
            w.Flush();
            var bytes = stream.ToArray();
            foreach (var peer in peers.Values)
                if (!hosting || to == Everyone || to == peer.Id) Deliver(peer, type, Me, bytes, to);
        }

        void Deliver(Peer peer, byte type, byte from, byte[] body, byte? to = null)
        {
            uint number = ++peer.Messages;
            var packet = Packet(type, from, to ?? peer.Id, hosting ? 0 : key, w => { w.Write(number); w.Write(body); });
            peer.Unconfirmed[number] = packet;
            Put(packet, peer.End);
        }

        void Put(byte[] packet, IPEndPoint end)
        {
            if (Lose != null && Lose()) return;
            if (steam != null && steam.Owns(end)) { steam.Send(packet, end); return; }
            try { socket?.Send(packet, packet.Length, end); }
            catch (SocketException) { }
        }

        // Public or private, changed while connected. Those already in stay.
        public void SetOpen(bool open) => steam?.SetOpen(open);

        public void Dispose()
        {
            for (int i = 0; i < 3; i++) Once(Bye, Everyone, null);
            steam?.Close();
            socket?.Dispose();
        }
    }
}
