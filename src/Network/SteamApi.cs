using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CoopTool
{
    // Steam through the flat functions of the steam_api64.dll the game has already loaded and signed in with.
    // One callback is registered, only while a public room is in use: Steam's notice that someone wants to connect.
    public sealed class SteamApi : ISteam
    {
        const int Channel = 0x4343, Immediate = 0x04;
        const int UnreliableNoNagle = 1, RestartBrokenSession = 32;
        const int IdentitySize = 136, SteamIdentity = 16;
        // Steam's networking settings: the values, the global scope and the types.
        const int DirectConnections = 104, SessionRequest = 204, Global = 1, Int32 = 1, Pointer = 5;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr Interface();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate ulong GetId(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint GetApp(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Count(IntPtr self, int flags);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate ulong ByIndex(IntPtr self, int index, int flags);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] delegate bool Has(IntPtr self, ulong id, int flags);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] delegate bool Played(IntPtr self, ulong id, IntPtr info);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SendTo(IntPtr self, IntPtr identity, IntPtr data, uint length, int flags, int channel);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int ReceiveOn(IntPtr self, int channel, [In, Out] IntPtr[] messages, int most);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] delegate bool AcceptFrom(IntPtr self, IntPtr identity);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Release(IntPtr message);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Init(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] [return: MarshalAs(UnmanagedType.I1)] delegate bool Configure(IntPtr self, int value, int scope, IntPtr obj, int type, IntPtr arg);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Asked(IntPtr request);

        readonly IntPtr library, user, friends, messages, network;
        readonly Configure configure;
        bool listening;

        // Kept in static fields: Steam holds on to the address for as long as it is registered.
        static readonly ConcurrentQueue<ulong> asking = new();
        static readonly Asked asked = Hear;
        readonly uint app;
        readonly IntPtr identity = Marshal.AllocHGlobal(IdentitySize);
        readonly IntPtr info = Marshal.AllocHGlobal(24);
        readonly IntPtr[] one = new IntPtr[1];
        readonly Count count;
        readonly ByIndex byIndex;
        readonly Has has;
        readonly Played played;
        readonly SendTo send;
        readonly ReceiveOn receive;
        readonly AcceptFrom accept;
        readonly Release release;

        public ulong Me { get; }

        static SteamApi opened;

        // Throws with the reason when Steam cannot be used.
        public static SteamApi Open(string path = null) => opened ??= new SteamApi(path ?? Loaded());

        static string Loaded()
        {
            foreach (ProcessModule module in Process.GetCurrentProcess().Modules)
                if (string.Equals(module.ModuleName, "steam_api64.dll", StringComparison.OrdinalIgnoreCase))
                    return module.FileName;
            throw new InvalidOperationException("The game has not loaded steam_api64.dll. Is this the Steam version?");
        }

        SteamApi(string path)
        {
            library = NativeLibrary.Load(path);
            user = Get("SteamAPI_SteamUser_v", 23);
            friends = Get("SteamAPI_SteamFriends_v", 18);
            messages = Get("SteamAPI_SteamNetworkingMessages_SteamAPI_v", 2);
            var utils = Get("SteamAPI_SteamUtils_v", 10);
            network = Get("SteamAPI_SteamNetworkingUtils_SteamAPI_v", 4);

            count = Function<Count>("SteamAPI_ISteamFriends_GetFriendCount");
            byIndex = Function<ByIndex>("SteamAPI_ISteamFriends_GetFriendByIndex");
            has = Function<Has>("SteamAPI_ISteamFriends_HasFriend");
            played = Function<Played>("SteamAPI_ISteamFriends_GetFriendGamePlayed");
            send = Function<SendTo>("SteamAPI_ISteamNetworkingMessages_SendMessageToUser");
            receive = Function<ReceiveOn>("SteamAPI_ISteamNetworkingMessages_ReceiveMessagesOnChannel");
            accept = Function<AcceptFrom>("SteamAPI_ISteamNetworkingMessages_AcceptSessionWithUser");
            release = Function<Release>("SteamAPI_SteamNetworkingMessage_t_Release");

            Me = Function<GetId>("SteamAPI_ISteamUser_GetSteamID")(user);
            app = Function<GetApp>("SteamAPI_ISteamUtils_GetAppID")(utils);
            if (Me == 0 || app == 0) throw new InvalidOperationException("Steam is not signed in.");

            Function<Init>("SteamAPI_ISteamNetworkingUtils_InitRelayNetworkAccess")(network);
            // Steam's default send rate is low for pictures and several players. 10 and 11 are its lowest and highest rate.
            configure = Function<Configure>("SteamAPI_ISteamNetworkingUtils_SetConfigValue");
            var rate = Marshal.AllocHGlobal(4);
            Marshal.WriteInt32(rate, 1 << 20);
            configure(network, 10, Global, IntPtr.Zero, Int32, rate);
            configure(network, 11, Global, IntPtr.Zero, Int32, rate);
            Marshal.FreeHGlobal(rate);
        }

        T Function<T>(string name) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library, name));

        // The number in an interface's name changes with the SDK the game was built with.
        IntPtr Get(string prefix, int expected)
        {
            foreach (int version in new[] { expected, expected - 1, expected + 1 })
                if (NativeLibrary.TryGetExport(library, prefix + version.ToString("000"), out var found))
                {
                    var pointer = Marshal.GetDelegateForFunctionPointer<Interface>(found)();
                    if (pointer != IntPtr.Zero) return pointer;
                }
            throw new InvalidOperationException("Steam has no " + prefix + expected.ToString("000") + ".");
        }

        public IEnumerable<ulong> Friends()
        {
            int n = count(friends, Immediate);
            for (int i = 0; i < n; i++) yield return byIndex(friends, i, Immediate);
        }

        public bool IsFriend(ulong id) => has(friends, id, Immediate);

        public bool PlaysThisGame(ulong id) =>
            played(friends, id, info) && (Marshal.ReadInt64(info) & 0xFFFFFF) == app;

        IntPtr Identity(ulong id)
        {
            for (int i = 0; i < IdentitySize; i += 8) Marshal.WriteInt64(identity, i, 0);
            Marshal.WriteInt32(identity, 0, SteamIdentity);
            Marshal.WriteInt32(identity, 4, 8);
            Marshal.WriteInt64(identity, 8, unchecked((long)id));
            return identity;
        }

        public void Accept(ulong id) => accept(messages, Identity(id));

        // SteamNetworkingMessagesSessionRequest_t is one identity: its type at 0, the Steam ID at 8.
        // Steam calls this from its own code, so nothing may be thrown out of it.
        static void Hear(IntPtr request)
        {
            try
            {
                if (Marshal.ReadInt32(request) == SteamIdentity && asking.Count < 64)
                    asking.Enqueue(unchecked((ulong)Marshal.ReadInt64(request, 8)));
            }
            catch (Exception) { }
        }

        public void Listen(bool anyone)
        {
            asking.Clear();
            if (!anyone)
            {
                if (!listening) return;
                // No value puts a setting back to Steam's own default.
                configure(network, SessionRequest, Global, IntPtr.Zero, Pointer, IntPtr.Zero);
                configure(network, DirectConnections, Global, IntPtr.Zero, Int32, IntPtr.Zero);
                listening = false;
                return;
            }
            // A pointer value is passed as a pointer to the pointer. Direct connections are turned off (0),
            // so that strangers go through Valve's relays and are not told this PC's IP address.
            var value = Marshal.AllocHGlobal(IntPtr.Size);
            try
            {
                listening = true;
                Marshal.WriteInt32(value, 0);
                bool relayed = configure(network, DirectConnections, Global, IntPtr.Zero, Int32, value);
                Marshal.WriteIntPtr(value, Marshal.GetFunctionPointerForDelegate(asked));
                if (!relayed || !configure(network, SessionRequest, Global, IntPtr.Zero, Pointer, value))
                {
                    Listen(false);
                    throw new InvalidOperationException("Steam refused the settings of a public room.");
                }
            }
            finally { Marshal.FreeHGlobal(value); }
        }

        public bool TryRequest(out ulong from) => asking.TryDequeue(out from);

        public void Send(ulong to, byte[] packet)
        {
            var pin = GCHandle.Alloc(packet, GCHandleType.Pinned);
            try
            {
                send(messages, Identity(to), pin.AddrOfPinnedObject(), (uint)packet.Length,
                    UnreliableNoNagle | RestartBrokenSession, Channel);
            }
            finally { pin.Free(); }
        }

        public bool TryReceive(out ulong from, out byte[] packet)
        {
            from = 0;
            packet = null;
            if (receive(messages, Channel, one, 1) < 1) return false;
            // SteamNetworkingMessage_t: data at 0, length at 8, the sender's identity at 16.
            var message = one[0];
            packet = new byte[Math.Clamp(Marshal.ReadInt32(message, 8), 0, 1 << 17)];
            if (packet.Length > 0) Marshal.Copy(Marshal.ReadIntPtr(message), packet, 0, packet.Length);
            from = unchecked((ulong)Marshal.ReadInt64(message, 24));
            release(message);
            return true;
        }
    }
}
