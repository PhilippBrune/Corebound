using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Netcode;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Heartforge.Platform
{
    // COOP_ONLINE_2026-11-23 step 1: Steam lobbies and a Netcode for GameObjects transport over Steam
    // Networking Sockets (Valve's relay, no port forwarding, the host's Steam ID as the address). Kept in
    // SteamPlatform because it is the only class that touches Steamworks.NET, and like the rest of it
    // live only in a player started through Steam - the Editor never talks to Steam.
    public sealed partial class SteamPlatform
    {
        public const int LobbySize = 3;

        // The lobby HostOnlineLobby asked for did not come about (Steam refused it, or the host would not start).
        public static event Action OnlineLobbyFailed;

        public static NetworkTransport CreateNetTransport(GameObject root) => root.AddComponent<NetTransport>();

        public static void SetNetTarget(NetworkTransport transport, ulong hostSteamId)
        {
            if (transport is NetTransport steam)
            {
                steam.HostSteamId = hostSteamId;
            }
        }

#if !DISABLESTEAMWORKS
        private CallResult<LobbyCreated_t> _lobbyCreated;
        private Callback<GameLobbyJoinRequested_t> _lobbyJoinRequested;
        private Callback<LobbyEnter_t> _lobbyEntered;
        private ulong _lobby;
        private const string LobbyVersionKey = "version";

        // Host: a friends-only lobby, then Steam's invite overlay; the session starts as the host.
        public static bool HostOnlineLobby()
        {
            if (!IsReady || s_instance == null)
            {
                return false;
            }

            s_instance.HookLobbyCallbacks();
            s_instance._lobbyCreated ??= CallResult<LobbyCreated_t>.Create(s_instance.OnLobbyCreated);
            s_instance._lobbyCreated.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, LobbySize));
            return true;
        }

        // The host's Steam lobby: Steam's invite dialog for it again.
        public static bool ShowLobbyInvite()
        {
            if (!IsReady || s_instance == null || s_instance._lobby == 0)
            {
                return false;
            }

            SteamFriends.ActivateGameOverlayInviteDialog(new CSteamID(s_instance._lobby));
            return true;
        }

        private void HookLobbyCallbacks()
        {
            _lobbyJoinRequested ??= Callback<GameLobbyJoinRequested_t>.Create(OnLobbyJoinRequested);
            _lobbyEntered ??= Callback<LobbyEnter_t>.Create(OnLobbyEntered);
        }

        private void OnLobbyCreated(LobbyCreated_t result, bool ioFailure)
        {
            if (ioFailure || result.m_eResult != EResult.k_EResultOK)
            {
                Debug.LogWarning("[Net] Steam lobby not created: " + result.m_eResult);
                OnlineLobbyFailed?.Invoke();
                return;
            }

            _lobby = result.m_ulSteamIDLobby;

            if (!Heartforge.Gameplay.Coop.Online.NetSession.StartSteamHost())
            {
                Debug.LogWarning("[Net] Steam host did not start");
                SteamMatchmaking.LeaveLobby(new CSteamID(_lobby));
                _lobby = 0;
                OnlineLobbyFailed?.Invoke();
                return;
            }

            SteamMatchmaking.SetLobbyData(new CSteamID(_lobby), LobbyVersionKey, Heartforge.Gameplay.Coop.Online.NetRoster.Version);
            SteamFriends.ActivateGameOverlayInviteDialog(new CSteamID(_lobby));
        }

        private static bool IsLobbyMember(CSteamID user)
        {
            if (s_instance == null || s_instance._lobby == 0)
            {
                return false;
            }

            var lobby = new CSteamID(s_instance._lobby);
            var count = SteamMatchmaking.GetNumLobbyMembers(lobby);

            for (var index = 0; index < count; index++)
            {
                if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, index) == user)
                {
                    return true;
                }
            }

            return false;
        }

        // A friend accepted an invite while the game runs.
        private void OnLobbyJoinRequested(GameLobbyJoinRequested_t request)
        {
            SteamMatchmaking.JoinLobby(request.m_steamIDLobby);
        }

        private void OnLobbyEntered(LobbyEnter_t entered)
        {
            var lobby = new CSteamID(entered.m_ulSteamIDLobby);
            var owner = SteamMatchmaking.GetLobbyOwner(lobby);

            if (owner == SteamUser.GetSteamID())
            {
                return;
            }

            // Another build (none written: 0.4.3 or older) is refused before the connection.
            var version = SteamMatchmaking.GetLobbyData(lobby, LobbyVersionKey);

            if (version != Heartforge.Gameplay.Coop.Online.NetRoster.Version)
            {
                SteamMatchmaking.LeaveLobby(lobby);
                Heartforge.Gameplay.Coop.Online.NetSession.RefuseJoin(Heartforge.Gameplay.Coop.Online.NetRoster.OtherVersion + version);
                return;
            }

            _lobby = entered.m_ulSteamIDLobby;
            Debug.Log("[Net] entered the lobby of " + owner.m_SteamID);
            Heartforge.Gameplay.Coop.Online.NetSession.StartSteamClient(owner.m_SteamID);
        }

        // Started from an invite with the game closed, Steam passes +connect_lobby <id>. While online
        // co-op is hidden, the launch option -netsteamhost opens a lobby and Steam's invite dialog.
        private void ReadNetCommandLine()
        {
            var args = Environment.GetCommandLineArgs();

            for (var index = 0; index < args.Length; index++)
            {
                if (args[index] == "+connect_lobby" && index + 1 < args.Length && ulong.TryParse(args[index + 1], out var lobby))
                {
                    SteamMatchmaking.JoinLobby(new CSteamID(lobby));
                }
                else if (args[index] == "-netsteamhost")
                {
                    HostOnlineLobby();
                }
            }
        }
#else
        public static bool HostOnlineLobby() => false;

        public static bool ShowLobbyInvite() => false;

        private void HookLobbyCallbacks()
        {
        }

        private void ReadNetCommandLine()
        {
        }
#endif

        // Steam Networking Sockets as a Netcode transport. Client ids: the server is 0, its
        // connections count up from 1; a client knows only the server.
        public sealed class NetTransport : NetworkTransport
        {
            public ulong HostSteamId { get; set; }

            public override ulong ServerClientId => 0;

#if !DISABLESTEAMWORKS
            private const int MaxMessagesPerPoll = 64;

            private readonly Dictionary<ulong, HSteamNetConnection> _connections = new Dictionary<ulong, HSteamNetConnection>();
            private readonly Dictionary<uint, ulong> _ids = new Dictionary<uint, ulong>();
            private readonly Queue<(NetworkEvent Event, ulong Client)> _events = new Queue<(NetworkEvent, ulong)>();
            private readonly IntPtr[] _messages = new IntPtr[MaxMessagesPerPoll];
            private readonly Queue<(ulong Client, byte[] Data)> _received = new Queue<(ulong, byte[])>();
            private Callback<SteamNetConnectionStatusChangedCallback_t> _status;
            private HSteamListenSocket _listen = HSteamListenSocket.Invalid;
            private bool _isServer;
            private ulong _nextId = 1;

            public override void Initialize(NetworkManager networkManager = null)
            {
                _status ??= Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnStatusChanged);
            }

            public override bool StartServer()
            {
                _isServer = true;
                _listen = SteamNetworkingSockets.CreateListenSocketP2P(0, 0, null);
                return _listen != HSteamListenSocket.Invalid;
            }

            public override bool StartClient()
            {
                _isServer = false;
                var identity = new SteamNetworkingIdentity();
                identity.SetSteamID64(HostSteamId);
                var connection = SteamNetworkingSockets.ConnectP2P(ref identity, 0, 0, null);
                _connections[ServerClientId] = connection;
                _ids[connection.m_HSteamNetConnection] = ServerClientId;
                return connection != HSteamNetConnection.Invalid;
            }

            private void OnStatusChanged(SteamNetConnectionStatusChangedCallback_t change)
            {
                var connection = change.m_hConn;

                switch (change.m_info.m_eState)
                {
                    case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting:
                        if (_isServer && change.m_info.m_hListenSocket == _listen)
                        {
                            // Steam IDs are public: anyone could connect to the host's socket. Only the
                            // friends who joined the host's lobby get in.
                            var remote = change.m_info.m_identityRemote.GetSteamID();

                            if (IsLobbyMember(remote))
                            {
                                SteamNetworkingSockets.AcceptConnection(connection);
                            }
                            else
                            {
                                Debug.Log("[Net] refused " + remote.m_SteamID + ": not in the lobby");
                                SteamNetworkingSockets.CloseConnection(connection, 0, "not in the lobby", false);
                            }
                        }

                        break;
                    case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                        if (_isServer)
                        {
                            var id = _nextId++;
                            _connections[id] = connection;
                            _ids[connection.m_HSteamNetConnection] = id;
                            _events.Enqueue((NetworkEvent.Connect, id));
                        }
                        else
                        {
                            _events.Enqueue((NetworkEvent.Connect, ServerClientId));
                        }

                        break;
                    case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                    case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                        if (_ids.TryGetValue(connection.m_HSteamNetConnection, out var gone))
                        {
                            _events.Enqueue((NetworkEvent.Disconnect, gone));
                            _ids.Remove(connection.m_HSteamNetConnection);
                            _connections.Remove(gone);
                        }

                        SteamNetworkingSockets.CloseConnection(connection, 0, "closed", false);
                        break;
                }
            }

            public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery networkDelivery)
            {
                if (!_connections.TryGetValue(clientId, out var connection))
                {
                    return;
                }

                var flags = networkDelivery == NetworkDelivery.Unreliable || networkDelivery == NetworkDelivery.UnreliableSequenced
                    ? Constants.k_nSteamNetworkingSend_Unreliable
                    : Constants.k_nSteamNetworkingSend_Reliable;
                var pinned = GCHandle.Alloc(payload.Array, GCHandleType.Pinned);

                try
                {
                    var pointer = pinned.AddrOfPinnedObject() + payload.Offset;
                    SteamNetworkingSockets.SendMessageToConnection(connection, pointer, (uint)payload.Count, flags, out _);
                }
                finally
                {
                    pinned.Free();
                }
            }

            public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
            {
                receiveTime = Time.realtimeSinceStartup;
                payload = default;

                if (_events.Count > 0)
                {
                    var next = _events.Dequeue();
                    clientId = next.Client;
                    return next.Event;
                }

                if (_received.Count == 0)
                {
                    foreach (var pair in _connections)
                    {
                        var count = SteamNetworkingSockets.ReceiveMessagesOnConnection(pair.Value, _messages, MaxMessagesPerPoll);

                        for (var index = 0; index < count; index++)
                        {
                            var message = SteamNetworkingMessage_t.FromIntPtr(_messages[index]);
                            var data = new byte[message.m_cbSize];
                            Marshal.Copy(message.m_pData, data, 0, message.m_cbSize);
                            SteamNetworkingMessage_t.Release(_messages[index]);
                            _received.Enqueue((pair.Key, data));
                        }
                    }
                }

                if (_received.Count > 0)
                {
                    var next = _received.Dequeue();
                    clientId = next.Client;
                    payload = new ArraySegment<byte>(next.Data);
                    return NetworkEvent.Data;
                }

                clientId = 0;
                return NetworkEvent.Nothing;
            }

            public override void DisconnectRemoteClient(ulong clientId)
            {
                if (_connections.TryGetValue(clientId, out var connection))
                {
                    SteamNetworkingSockets.CloseConnection(connection, 0, "kicked", false);
                    _connections.Remove(clientId);
                    _ids.Remove(connection.m_HSteamNetConnection);
                }
            }

            public override void DisconnectLocalClient()
            {
                Shutdown();
            }

            // shortcut: no round-trip time yet; read it from the connection status when step 8 needs it.
            public override ulong GetCurrentRtt(ulong clientId) => 0;

            public override void Shutdown()
            {
                foreach (var connection in _connections.Values)
                {
                    SteamNetworkingSockets.CloseConnection(connection, 0, "shutdown", false);
                }

                _connections.Clear();
                _ids.Clear();

                if (_listen != HSteamListenSocket.Invalid)
                {
                    SteamNetworkingSockets.CloseListenSocket(_listen);
                    _listen = HSteamListenSocket.Invalid;
                }
            }
#else
            public override void Initialize(NetworkManager networkManager = null)
            {
            }

            public override bool StartServer() => false;

            public override bool StartClient() => false;

            public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery networkDelivery)
            {
            }

            public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
            {
                clientId = 0;
                payload = default;
                receiveTime = 0f;
                return NetworkEvent.Nothing;
            }

            public override void DisconnectRemoteClient(ulong clientId)
            {
            }

            public override void DisconnectLocalClient()
            {
            }

            public override ulong GetCurrentRtt(ulong clientId) => 0;

            public override void Shutdown()
            {
            }
#endif
        }
    }
}
