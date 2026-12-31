using System;
using System.Collections.Generic;
using System.Net;

namespace CoopTool
{
    // What the link needs from Steam. SteamApi is the real one; the tests use their own.
    public interface ISteam
    {
        ulong Me { get; }
        IEnumerable<ulong> Friends();
        bool IsFriend(ulong id);
        bool PlaysThisGame(ulong id);
        void Accept(ulong id);
        // Public mode. On: hear the session requests of anyone, friend or not. Off: stop hearing them.
        void Listen(bool anyone);
        bool TryRequest(out ulong from);
        void Send(ulong to, byte[] packet);
        bool TryReceive(out ulong from, out byte[] packet);
    }

    // Carries the link's packets through Steam. Each Steam ID gets a made-up address, so the link treats it like any other.
    sealed class SteamWire
    {
        readonly ISteam steam;
        readonly bool hosting;
        bool open;
        // Someone already connected stays heard when the room goes back to private.
        public Func<IPEndPoint, bool> Connected;
        readonly ulong named;
        readonly Dictionary<ulong, IPEndPoint> ends = new();
        readonly Dictionary<IPEndPoint, ulong> ids = new();
        List<IPEndPoint> targets;
        long targetsAt, acceptedAt;

        // open: public mode. Otherwise only Steam friends are accepted and heard.
        public SteamWire(ISteam steam, bool hosting, ulong named, bool open)
        {
            this.steam = steam;
            this.hosting = hosting;
            this.named = named;
            this.open = open;
            steam.Listen(open);
            // Drop what was left over from an earlier connection.
            for (int i = 0; i < 4096 && steam.TryReceive(out _, out _); i++) { }
        }

        IPEndPoint End(ulong id)
        {
            if (ends.TryGetValue(id, out var end)) return end;
            int n = ends.Count + 1;
            end = new IPEndPoint(new IPAddress(new byte[] { 240, (byte)(n >> 16), (byte)(n >> 8), (byte)n }), 1);
            ends[id] = end;
            ids[end] = id;
            return end;
        }

        public bool Owns(IPEndPoint end) => ids.ContainsKey(end);

        public void Send(byte[] packet, IPEndPoint end)
        {
            if (ids.TryGetValue(end, out var id)) steam.Send(id, packet);
        }

        public bool Receive(out byte[] packet, out IPEndPoint end)
        {
            end = null;
            while (steam.TryReceive(out var from, out packet))
            {
                if (!open && !steam.IsFriend(from) && !(ends.TryGetValue(from, out var known) && Connected?.Invoke(known) == true)) continue;
                end = End(from);
                return true;
            }
            return false;
        }

        public void Close() => steam.Listen(false);

        public void SetOpen(bool anyone)
        {
            if (anyone == open) return;
            steam.Listen(anyone);
            open = anyone;
            targets = null;
        }

        // A host lets friends in. In public mode, whoever asks is let in too.
        public void Tick(long now)
        {
            for (int i = 0; open && i < 64 && steam.TryRequest(out var asking); i++) steam.Accept(asking);
            if (!hosting || now - acceptedAt < 500) return;
            acceptedAt = now;
            foreach (var friend in steam.Friends()) steam.Accept(friend);
        }

        // Where a joining player looks for the host: every friend who is in this game, and the ID they were given.
        public List<IPEndPoint> Targets(long now)
        {
            if (targets != null && now - targetsAt < 2000) return targets;
            targetsAt = now;
            targets = new List<IPEndPoint>();
            foreach (var friend in steam.Friends())
                if (friend == named || steam.PlaysThisGame(friend)) targets.Add(End(friend));
            // Someone who is not a friend can only be reached by their ID, and only in public mode.
            if (open && named != 0 && named != steam.Me && !steam.IsFriend(named)) targets.Add(End(named));
            return targets;
        }
    }
}
