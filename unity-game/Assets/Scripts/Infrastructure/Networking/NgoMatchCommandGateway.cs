using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Munchkin.Application.Match;
using Munchkin.Foundation.Contracts;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Munchkin.Infrastructure.Networking
{
    public enum GatewayConnectionState { OfflineIdle, Connecting, Connected }

    /// <summary>Initialized by the composition root before starting NGO. Owns no game rules.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkObject))]
    public sealed class NgoMatchCommandGateway : NetworkBehaviour, IMatchCommandGateway
    {
        private const string StateMessage = "mpc.state.v1";
        private const string TokenMessage = "mpc.token.v1";
        private const string SaveMessage = "mpc.save.v1";
        private NetworkManager _manager;
        private MatchServer _authority;
        private SeatRegistry _registry;
        private ConnectionApprovalHandler _approval;
        private PacketGuardAndRateLimiter _guard;
        private IMonotonicClock _clock;
        private IDomainEventBus _events;
        private Action<string> _securityLog;
        private Func<byte[], bool> _receiveSave;
        private readonly Dictionary<ulong, uint> _sequences = new Dictionary<ulong, uint>();
        private readonly Dictionary<ulong, byte[]> _lastStates = new Dictionary<ulong, byte[]>();
        private readonly Dictionary<ulong, byte[]> _pendingStates = new Dictionary<ulong, byte[]>();
        private readonly Dictionary<ulong, byte[]> _pendingSaves = new Dictionary<ulong, byte[]>();
        private readonly Queue<(PlayerId Sender, MatchCommand Command)> _messages =
            new Queue<(PlayerId, MatchCommand)>();
        private byte[] _token;
        private PlayerId _localSeat;
        private uint _nextSequence;
        private long _lastHeartbeat;
        private long _lastStatePoll;
        private long _lastPreparationBotStep;
        private bool _initialized;
        private bool _registered;
        private bool _dirty = true;
        private int _sendCursor;
        private ClientMatchState _latestState;

        public GatewayConnectionState ConnectionState { get; private set; }
        public byte[] SessionToken => _token == null ? Array.Empty<byte>() : (byte[])_token.Clone();
        public int ReceivedClientHeartbeats { get; private set; }
        public ClientMatchState LatestState => _latestState;

        public void Initialize(NetworkManager manager, MatchServer authority, SeatRegistry registry,
            byte[] catalogHash, byte[] sessionToken, IMonotonicClock clock, IDomainEventBus events,
            Action<string> securityLog = null, Func<byte[], bool> receiveSave = null)
        {
            if (_initialized || manager == null || manager.IsListening)
                throw new InvalidOperationException("Initialize the gateway once before starting NGO.");
            if (!(manager.NetworkConfig.NetworkTransport is UnityTransport transport))
                throw new ArgumentException("A configured UnityTransport is required.");
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _manager = manager;
            _authority = authority;
            _registry = registry;
            _securityLog = securityLog;
            _receiveSave = receiveSave;
            _guard = new PacketGuardAndRateLimiter(clock);
            if (authority != null)
            {
                if (registry == null || !authority.Lobby.Seats.Any(seat => seat.Id == registry.Host && !seat.IsBot))
                    throw new ArgumentException("The server gateway needs its host seat registry.");
                foreach (LobbySeat seat in authority.Lobby.Seats.Where(seat => !registry.ContainsSeat(seat.Id)))
                    registry.RegisterSeat(seat.Id, SeatRegistry.NewToken(), seat.IsBot);
                _localSeat = registry.Host;
                _token = registry.GetToken(_localSeat);
                _approval = new ConnectionApprovalHandler(catalogHash, registry,
                    () => authority.Lobby.State == LobbySessionState.InMatch, Unity.Netcode.NetworkManager.ServerClientId);
                _manager.ConnectionApprovalCallback += ApproveConnection;
                authority.DisconnectRequested += DisconnectSeat;
                authority.FullResyncReady += OnFullResync;
            }
            else
            {
                _token = sessionToken == null ? SeatRegistry.NewToken() : (byte[])sessionToken.Clone();
            }
            _manager.NetworkConfig.ConnectionApproval = true;
            _manager.NetworkConfig.ConnectionData = ConnectionApprovalHandler.CreatePayload(catalogHash, _token);
            transport.DisconnectTimeoutMS = 10000;
            transport.HeartbeatTimeoutMS = 1000;
            transport.MaxPayloadSize = PacketGuardAndRateLimiter.MaxPacketBytes;
            _manager.OnServerStarted += RegisterMessages;
            _manager.OnClientStarted += RegisterMessages;
            _manager.OnClientConnectedCallback += OnClientConnected;
            _manager.OnClientDisconnectCallback += OnClientDisconnected;
            _lastHeartbeat = clock.CurrentTicks;
            _lastStatePoll = clock.CurrentTicks;
            _initialized = true;
            ConnectionState = GatewayConnectionState.Connecting;
        }

        public override void OnNetworkSpawn()
        {
            if (!_initialized)
                throw new InvalidOperationException("Initialize the network adapter before starting the session.");
            RegisterMessages();
            ConnectionState = GatewayConnectionState.Connected;
            _dirty = true;
        }

        public bool TrySend(MatchCommand command)
        {
            if (!_initialized || !IsSpawned || !_manager.IsListening || _nextSequence == uint.MaxValue)
                return false;
            try
            {
                var seats = _latestState?.Seats.Select(seat => seat.Id).ToArray() ?? new[] { _localSeat };
                byte[] bytes = MatchWireCodec.WriteCommand(command, ++_nextSequence, seats);
                if (_manager.IsServer)
                    ReceiveCommand(Unity.Netcode.NetworkManager.ServerClientId, bytes);
                else
                    SubmitCommandRpc(new BoundedCommandPacket(bytes));
                return true;
            }
            catch (ArgumentException)
            {
                _events.Publish(new MatchCommandRejectedEvent("ERR_PAYLOAD"));
                return false;
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, DeferLocal = true)]
        private void SubmitCommandRpc(BoundedCommandPacket packet, RpcParams rpcParams = default) =>
            ReceiveCommand(rpcParams.Receive.SenderClientId, packet.Payload);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable, DeferLocal = true)]
        private void HeartbeatRpc(RpcParams rpcParams = default)
        {
            if (_authority != null && _registry.TryResolveClient(rpcParams.Receive.SenderClientId, out PlayerId seat))
            {
                _authority.RecordHeartbeat(seat);
                ReceivedClientHeartbeats++;
            }
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server, DeferLocal = true)]
        private void RejectedRpc(FixedString64Bytes error, RpcParams rpcParams = default) =>
            _events.Publish(new MatchCommandRejectedEvent(error.ToString()));

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server, DeferLocal = true)]
        private void MessageRpc(int sender, byte kind, FixedString4096Bytes text, int value)
        {
            if (kind != (byte)MatchCommandKind.Chat && kind != (byte)MatchCommandKind.Emote)
                return;
            _events.Publish(new MatchMessageReceivedEvent(new PlayerId(sender), (MatchCommandKind)kind, text.ToString(), value));
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server, DeferLocal = true)]
        private void WhisperRpc(int sender, int recipient, FixedString4096Bytes text, RpcParams rpcParams = default) =>
            _events.Publish(new MatchMessageReceivedEvent(new PlayerId(sender), MatchCommandKind.Chat, text.ToString(), 0,
                new PlayerId(recipient)));

        private void ReceiveCommand(ulong client, byte[] bytes)
        {
            if (_authority == null || !_manager.IsServer || !_registry.TryResolveClient(client, out PlayerId sender))
                return;
            if (!_guard.TryAcceptCommand(client, bytes?.Length ?? 0) ||
                !MatchWireCodec.TryReadCommand(bytes, _authority.Lobby.Seats.Select(seat => seat.Id).ToArray(),
                    out MatchCommand command, out uint sequence) ||
                (_sequences.TryGetValue(client, out uint previous) && sequence <= previous))
            {
                Reject(client, "ERR_PAYLOAD_OR_RATE");
                return;
            }
            _sequences[client] = sequence;
            bool Authenticated() => _registry.TryResolveClient(client, out PlayerId current) && current == sender;
            if (command.Kind == MatchCommandKind.PostCombatReaction)
            {
                double rtt = client == Unity.Netcode.NetworkManager.ServerClientId ? 0 :
                    _manager.NetworkConfig.NetworkTransport.GetCurrentRtt(client);
                if (!_authority.QueuePostCombatReaction(sender, command.Card, rtt, Authenticated))
                    Reject(client, "ERR_ACTION");
                return;
            }
            _authority.EnqueueCommand(() =>
            {
                if (!Authenticated())
                    return;
                try
                {
                    if (command.Kind is MatchCommandKind.Chat or MatchCommandKind.Emote)
                    {
                        bool accepted = command.Kind == MatchCommandKind.Chat
                            ? _guard.TryAcceptChat(client, command.Text) : _guard.TryAcceptEmote(client, command.Value);
                        if (!accepted)
                        {
                            Reject(client, "ERR_MESSAGE_OR_RATE");
                            return;
                        }
                        _messages.Enqueue((sender, command));
                    }
                    else if (!_authority.TryApplyCommand(sender, command))
                    {
                        Reject(client, "ERR_ACTION");
                        return;
                    }
                    if (command.Kind == MatchCommandKind.StartMatch)
                        RotateSessionTokens();
                    _authority.RecordHeartbeat(sender);
                    _dirty = true;
                }
                catch (ArgumentException) { Reject(client, "ERR_ACTION"); }
                catch (InvalidOperationException) { Reject(client, "ERR_ACTION"); }
            });
        }

        private void Update()
        {
            if (!_initialized || !IsSpawned || !_manager.IsListening)
                return;
            if (_manager.IsServer && _authority != null)
            {
                _authority.RecordHeartbeat(_registry.Host);
                _authority.DrainCommands();
                _authority.UpdateConnections(_authority.GetMandatoryChoiceActor());
                _authority.AdvanceCombat();
                if (_clock.ElapsedMillisecondsSince(_lastPreparationBotStep) >= 650)
                {
                    _lastPreparationBotStep = _clock.CurrentTicks;
                    if (_authority.TryStepLocalBot()) _dirty = true;
                }
                if (_authority.TryAdvanceTurn())
                    _dirty = true;
                _authority.PublishCompletedSaves();
                if (_dirty || _clock.ElapsedMillisecondsSince(_lastStatePoll) >= 100)
                {
                    QueueClientStates();
                    _lastStatePoll = _clock.CurrentTicks;
                    _dirty = false;
                }
                FlushOutgoing();
            }
            else if (_clock.ElapsedMillisecondsSince(_lastHeartbeat) >= 1000)
            {
                HeartbeatRpc();
                _lastHeartbeat = _clock.CurrentTicks;
            }
        }

        private void ApproveConnection(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            string error = _approval.Approve(request.ClientNetworkId, request.Payload, out _, out ulong? oldClient);
            response.CreatePlayerObject = false;
            response.Pending = false;
            response.Approved = error.Length == 0;
            response.Reason = error;
            if (response.Approved && oldClient.HasValue && _manager.ConnectedClients.ContainsKey(oldClient.Value))
                _manager.DisconnectClient(oldClient.Value);
        }

        private void OnClientConnected(ulong client)
        {
            if (client == _manager.LocalClientId)
                ConnectionState = GatewayConnectionState.Connected;
            if (_authority == null || !_manager.IsServer || !_registry.TryResolveClient(client, out PlayerId seat))
                return;
            if (_authority.Lobby.State == LobbySessionState.HostingLobby)
            {
                if (!_authority.Lobby.Seats.Any(existing => existing.Id == seat) && !_authority.Lobby.TryJoin(seat))
                {
                    _manager.DisconnectClient(client);
                    return;
                }
            }
            else if (!_authority.TryReconnect(seat, _registry.GetToken(seat)))
            {
                _manager.DisconnectClient(client);
                return;
            }
            SendToken(client, seat);
            _dirty = true;
        }

        private void OnClientDisconnected(ulong client)
        {
            if (client == _manager.LocalClientId)
            {
                ConnectionState = GatewayConnectionState.OfflineIdle;
                _events?.Publish(new MatchCommandRejectedEvent("ERR_DISCONNECTED"));
            }
            if (_authority == null || !_manager.IsServer || !_registry.TryUnbind(client, out PlayerId seat))
                return;
            _sequences.Remove(client);
            _lastStates.Remove(client);
            _pendingStates.Remove(client);
            _pendingSaves.Remove(client);
            _guard.RemoveClient(client);
            if (_authority.Lobby.State == LobbySessionState.HostingLobby)
            {
                _authority.Lobby.TryLeave(seat);
                _registry.RemoveLobbySeat(seat);
            }
            else
                _authority.NotifySeatDisconnected(seat);
            _dirty = true;
        }

        private void DisconnectSeat(PlayerId seat)
        {
            if (_registry.TryGetClient(seat, out ulong client) && client != Unity.Netcode.NetworkManager.ServerClientId &&
                _manager.ConnectedClients.ContainsKey(client))
                _manager.DisconnectClient(client);
        }

        private void OnFullResync(PlayerId seat, FullMatchResyncDto state) => _dirty = true;

        private void RotateSessionTokens()
        {
            foreach (LobbySeat seat in _authority.Lobby.Seats.Where(seat => !seat.IsBot))
            {
                _registry.RotateToken(seat.Id, _authority.GetSeatSessionToken(seat.Id));
                if (_registry.TryGetClient(seat.Id, out ulong client))
                    SendToken(client, seat.Id);
            }
        }

        private void SendToken(ulong client, PlayerId seat)
        {
            byte[] token = _registry.GetToken(seat);
            if (client == Unity.Netcode.NetworkManager.ServerClientId)
            {
                _token = token;
                _localSeat = seat;
                return;
            }
            using var writer = new FastBufferWriter(20, Allocator.Temp);
            writer.WriteValueSafe(seat.Value);
            writer.WriteBytesSafe(token);
            _manager.CustomMessagingManager.SendNamedMessage(TokenMessage, client, writer, NetworkDelivery.ReliableSequenced);
        }

        private void QueueClientStates()
        {
            foreach (var connection in _registry.Connections)
            {
                if (!_manager.ConnectedClients.ContainsKey(connection.Client))
                    continue;
                ClientMatchState current = _authority.CreateClientState(connection.Seat);
                // A 100 ms wire tick keeps the countdown compact. The client can interpolate its display.
                var state = current.WithClocks(current.ReactionRemaining / 100 * 100, current.EscapeRemaining / 100 * 100);
                byte[] bytes = MatchWireCodec.WriteState(state);
                if (_lastStates.TryGetValue(connection.Client, out byte[] last) && last.SequenceEqual(bytes))
                {
                    _pendingStates.Remove(connection.Client);
                    continue;
                }
                if (connection.Client == Unity.Netcode.NetworkManager.ServerClientId)
                {
                    _lastStates[connection.Client] = bytes;
                    AcceptState(state);
                }
                else
                    _pendingStates[connection.Client] = bytes;
            }
        }

        public void SendSaveEnvelope(PlayerId recipient, byte[] envelope)
        {
            if (_authority == null || !_registry.TryGetClient(recipient, out ulong client) ||
                client == Unity.Netcode.NetworkManager.ServerClientId || envelope == null || envelope.Length < 1 ||
                envelope.Length > PacketGuardAndRateLimiter.MaxPacketBytes ||
                _authority.Lobby.Seats.Any(seat => seat.Id == recipient && seat.IsBot))
                return;
            _pendingSaves[client] = (byte[])envelope.Clone();
        }

        private void FlushOutgoing()
        {
            while (_messages.Count > 0)
            {
                var message = _messages.Peek();
                int wireBytes = (System.Text.Encoding.UTF8.GetByteCount(message.Command.Text) + 96) *
                    Math.Max(1, _registry.Connections.Count - 1);
                if (!_guard.TryReserveOutgoing(wireBytes))
                    break;
                _messages.Dequeue();
                if (message.Command.Kind == MatchCommandKind.Chat && message.Command.Target.HasValue)
                {
                    PlayerId recipient = message.Command.Target.Value;
                    var targets = new List<ulong>(2);
                    if (_registry.TryGetClient(message.Sender, out ulong senderClient))
                        targets.Add(senderClient);
                    if (recipient != message.Sender && _registry.TryGetClient(recipient, out ulong recipientClient))
                        targets.Add(recipientClient);
                    if (targets.Count > 0)
                        WhisperRpc(message.Sender.Value, recipient.Value, new FixedString4096Bytes(message.Command.Text),
                            RpcTarget.Group(targets.ToArray(), RpcTargetUse.Temp));
                }
                else
                {
                    MessageRpc(message.Sender.Value, (byte)message.Command.Kind, new FixedString4096Bytes(message.Command.Text),
                        message.Command.Value);
                }
            }
            FlushNamed(_pendingSaves, SaveMessage, false);
            FlushNamed(_pendingStates, StateMessage, true);
        }

        private void FlushNamed(Dictionary<ulong, byte[]> pending, string messageName, bool rememberState)
        {
            ulong[] clients = pending.Keys.ToArray();
            if (clients.Length == 0)
                return;
            int start = _sendCursor % clients.Length;
            _sendCursor = (start + 1) % clients.Length;
            for (int i = 0; i < clients.Length; i++)
            {
                ulong client = clients[(start + i) % clients.Length];
                byte[] bytes = pending[client];
                if (!_manager.ConnectedClients.ContainsKey(client))
                {
                    pending.Remove(client);
                    continue;
                }
                int estimatedWireBytes = bytes.Length + 128 * (1 + bytes.Length / 1024);
                if (!_guard.TryReserveOutgoing(estimatedWireBytes))
                    continue;
                using var writer = new FastBufferWriter(bytes.Length, Allocator.Temp);
                writer.WriteBytesSafe(bytes);
                _manager.CustomMessagingManager.SendNamedMessage(messageName, client, writer,
                    NetworkDelivery.ReliableFragmentedSequenced);
                if (rememberState)
                    _lastStates[client] = bytes;
                pending.Remove(client);
            }
        }

        private void RegisterMessages()
        {
            if (_registered || _manager == null || _manager.CustomMessagingManager == null)
                return;
            _manager.CustomMessagingManager.RegisterNamedMessageHandler(StateMessage, ReceiveState);
            _manager.CustomMessagingManager.RegisterNamedMessageHandler(TokenMessage, ReceiveToken);
            _manager.CustomMessagingManager.RegisterNamedMessageHandler(SaveMessage, ReceiveSave);
            _registered = true;
        }

        private static byte[] ReadBounded(ref FastBufferReader reader, int maxBytes)
        {
            int size = reader.Length - reader.Position;
            if (size < 1 || size > maxBytes || !reader.TryBeginRead(size))
                return null;
            byte[] bytes = new byte[size];
            reader.ReadBytesSafe(ref bytes, size);
            return bytes;
        }

        private void ReceiveState(ulong sender, FastBufferReader reader)
        {
            if (sender != Unity.Netcode.NetworkManager.ServerClientId)
                return;
            byte[] bytes = ReadBounded(ref reader, PacketGuardAndRateLimiter.MaxPacketBytes);
            if (MatchWireCodec.TryReadState(bytes, out ClientMatchState state) && state.View.Viewer == _localSeat)
                AcceptState(state);
        }

        private void AcceptState(ClientMatchState state)
        {
            _latestState = state;
            _events.Publish(new ClientMatchStateChangedEvent(state));
        }

        private void ReceiveToken(ulong sender, FastBufferReader reader)
        {
            if (sender != Unity.Netcode.NetworkManager.ServerClientId || reader.Length - reader.Position != 20 ||
                !reader.TryBeginRead(20))
                return;
            reader.ReadValueSafe(out int seat);
            byte[] token = new byte[16];
            reader.ReadBytesSafe(ref token, 16);
            _localSeat = new PlayerId(seat);
            _token = token;
        }

        private void ReceiveSave(ulong sender, FastBufferReader reader)
        {
            if (sender != Unity.Netcode.NetworkManager.ServerClientId)
                return;
            byte[] bytes = ReadBounded(ref reader, PacketGuardAndRateLimiter.MaxPacketBytes);
            if (bytes != null)
                _receiveSave?.Invoke(bytes);
        }

        private void Reject(ulong client, string code)
        {
            if (!_guard.TryLog(client))
                return;
            _securityLog?.Invoke(code);
            if (client == Unity.Netcode.NetworkManager.ServerClientId)
                _events.Publish(new MatchCommandRejectedEvent(code));
            else if (IsSpawned && _manager.ConnectedClients.ContainsKey(client) &&
                _guard.TryReserveOutgoing(128))
                RejectedRpc(new FixedString64Bytes(code), RpcTarget.Single(client, RpcTargetUse.Temp));
        }

        private void UnregisterMessages()
        {
            if (!_registered || _manager == null || _manager.CustomMessagingManager == null)
                return;
            _manager.CustomMessagingManager.UnregisterNamedMessageHandler(StateMessage);
            _manager.CustomMessagingManager.UnregisterNamedMessageHandler(TokenMessage);
            _manager.CustomMessagingManager.UnregisterNamedMessageHandler(SaveMessage);
            _registered = false;
        }

        public override void OnNetworkDespawn()
        {
            UnregisterMessages();
            ConnectionState = GatewayConnectionState.OfflineIdle;
        }

        public override void OnDestroy()
        {
            UnregisterMessages();
            if (_manager != null)
            {
                _manager.OnServerStarted -= RegisterMessages;
                _manager.OnClientStarted -= RegisterMessages;
                _manager.OnClientConnectedCallback -= OnClientConnected;
                _manager.OnClientDisconnectCallback -= OnClientDisconnected;
                if (_approval != null)
                    _manager.ConnectionApprovalCallback -= ApproveConnection;
            }
            if (_authority != null)
            {
                _authority.DisconnectRequested -= DisconnectSeat;
                _authority.FullResyncReady -= OnFullResync;
            }
            _initialized = false;
            base.OnDestroy();
        }
    }
}
