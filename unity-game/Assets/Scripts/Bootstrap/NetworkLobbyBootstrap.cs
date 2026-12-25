using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Munchkin.Application.Match;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using Munchkin.Infrastructure.Networking;
using Munchkin.Presentation.Lobby;
using Munchkin.Presentation.Tabletop;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace Munchkin.Bootstrap
{
    /// <summary>Owns per-session dependencies and initializes adapters before transport startup.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class NetworkLobbyBootstrap : MonoBehaviour, ITransportSessionConnector, IMatchCommandGateway
    {
        [SerializeField] private GameObject gatewayPrefab;
        [SerializeField] private StyleSheet lobbyStyle;
        private readonly DomainEventBus _events = new DomainEventBus();
        private CardCatalogLoader _catalog;
        private byte[] _catalogHash;
        private MatchServer _authority;
        private GameObject _session;
        private NetworkManager _manager;
        private NgoMatchCommandGateway _gateway;
        private TransportSessionConnector _connector;
        private NetworkLobbyView _view;
        private TabletopView _table;
        private LoadedCardCatalog _displayCatalog;
        private static readonly PlayerId LocalPlayer = new PlayerId(1);
        private ClientMatchState _localState;
        private float _nextBotStep;
        private float _nextLocalPublish;
        internal ulong? LocalSeedOverride { get; set; }
        internal LoadedCardCatalog ProbeCatalog => _displayCatalog;
        internal bool SuspendProbePresentation { get; set; }
        private VisualElement _onlineMount;
        private VisualElement _frontMount;
        private FrontMenuView _front;
        internal string LocalizedText(string key) => _strings.Get(key);
        internal int ReceivedClientHeartbeats => _gateway?.ReceivedClientHeartbeats ?? 0;
        private UIDocument _document;
        private ILocalizationService _strings;
        private string _disconnectStatus = "status_offline";
        private bool _closing;
        private bool _destroying;
        private byte[] _resumeToken;
        private string _resumeAddress;
        private ushort _resumePort;
        private string _resumeJoinCode;

        public IDomainEventBus Events => _events;
        public ClientMatchState State => _localState ?? _gateway?.LatestState;
        public string ActiveJoinCode => _connector?.ActiveJoinCode ?? string.Empty;
        public bool IsBusy => _localState != null || _session != null || _closing;
        public bool IsHost => _manager != null && _manager.IsHost;
        public GatewayConnectionState ConnectionState => _gateway?.ConnectionState ?? GatewayConnectionState.OfflineIdle;

        private void Awake()
        {
            if (!UnityEngine.Application.isEditor)
                Screen.SetResolution(1920, 1080, FullScreenMode.FullScreenWindow);
            string streamingAssets = UnityEngine.Application.streamingAssetsPath;
            _catalog = new CardCatalogLoader(new CatalogFileProvider(streamingAssets), Debug.LogWarning);
            _displayCatalog = _catalog.LoadAndValidate(
                new[] { LobbySessionStateMachine.BaseExpansion, LobbySessionStateMachine.DeliBaltaExpansion }, true);
            _catalogHash = _displayCatalog.CatalogSha256;
            _strings = new JsonLocalizationLoader(new LocalizationFileProvider(streamingAssets));
            _document = GetComponent<UIDocument>();
            var eventSystem = new GameObject("Lobby input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.transform.SetParent(transform);
            eventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            var probe = GetComponent<NetworkSessionProbe>();
            if (probe != null)
                probe.Initialize(this, destroyCancellationToken);
        }

        private async void Start()
        {
            try
            {
                // Runtime UIDocument completes its initial tree creation during OnEnable/Start.
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                VisualElement root = _document.rootVisualElement;
                root.styleSheets.Add(lobbyStyle);
                _onlineMount = new VisualElement { name = "online-screen" };
                _onlineMount.style.flexGrow = 1;
                _onlineMount.style.minHeight = 0;
                root.Add(_onlineMount);
                _frontMount = new VisualElement { name = "front-screen" };
                _frontMount.style.flexGrow = 1;
                root.Add(_frontMount);
                _front = new FrontMenuView(_frontMount, _strings, () => ShowFront(false), StartLocal);
                _view = new NetworkLobbyView(_onlineMount, this, this, _events, _strings);
                _view.AddBackButton(() => ShowFront(true));
                ShowFront(!IsBusy);
                _table = new TabletopView(_view.TableMount, Resources.Load<VisualTreeAsset>("Tabletop"),
                    this, _strings, _events, CardDefinitionFor, Disconnect);
                if (State != null)
                    _table.Render(State);
                root.style.position = Position.Absolute;
                root.style.left = 0;
                root.style.right = 0;
                root.style.top = 0;
                root.style.bottom = 0;
                var versionWatermark = new Label($"v{UnityEngine.Application.version} · EbenCem Edition")
                {
                    name = "version-watermark",
                    pickingMode = PickingMode.Ignore,
                    enableRichText = false
                };
                versionWatermark.style.position = Position.Absolute;
                versionWatermark.style.right = 12;
                versionWatermark.style.bottom = 6;
                versionWatermark.style.fontSize = 12;
                versionWatermark.style.unityFontStyleAndWeight = FontStyle.Bold;
                versionWatermark.style.color = new Color(0.96f, 0.87f, 0.68f, 0.78f);
                versionWatermark.style.backgroundColor = new Color(0.08f, 0.05f, 0.03f, 0.50f);
                versionWatermark.style.paddingLeft = 8;
                versionWatermark.style.paddingRight = 8;
                versionWatermark.style.paddingTop = 2;
                versionWatermark.style.paddingBottom = 2;
                versionWatermark.style.borderTopLeftRadius = 4;
                versionWatermark.style.borderTopRightRadius = 4;
                versionWatermark.style.borderBottomLeftRadius = 4;
                versionWatermark.style.borderBottomRightRadius = 4;
                root.Add(versionWatermark);
            }
            catch (OperationCanceledException) { }
        }

        private CardDefinition CardDefinitionFor(VisibleCard card) =>
            _displayCatalog.CardsById.TryGetValue(card.CardId, out var definition) ? definition : null;

        private void ShowFront(bool front)
        {
            if (_frontMount == null) return;
            _frontMount.style.display = front ? DisplayStyle.Flex : DisplayStyle.None;
            _onlineMount.style.display = front ? DisplayStyle.None : DisplayStyle.Flex;
            if (front) _front.ShowHome();
        }

        private bool StartLocal(string name, int gender, int[] avatars, bool includeDeliBalta, BotDifficulty botDifficulty, int[] seatGenders)
        {
            if (IsBusy || avatars == null || avatars.Length < 3 || avatars.Length > 6 ||
                seatGenders == null || seatGenders.Length != avatars.Length || seatGenders.Any(g => g < 1 || g > 2)) return false;
            var server = new MatchServer(LocalPlayer, _catalog, new ServerClock(), new MonotonicClock(), _events)
            {
                LocalBotDifficulty = botDifficulty
            };
            bool valid = server.Lobby.TrySetProfile(LocalPlayer, name, (LobbyGender)gender) &&
                server.Lobby.TrySetAvatar(LocalPlayer, avatars[0]);
            if (includeDeliBalta)
                valid = valid && server.Lobby.TrySetRules(LocalPlayer,
                    new[] { LobbySessionStateMachine.BaseExpansion, LobbySessionStateMachine.DeliBaltaExpansion }, false);
            valid = valid && server.Lobby.TrySetReady(LocalPlayer, true);
            for (int i = 1; valid && i < avatars.Length; i++)
                valid = server.Lobby.TryAddBot(LocalPlayer, new PlayerId(i + 1), _strings.Get("avatar_" + avatars[i]) + " " + i,
                    (LobbyGender)seatGenders[i], avatars[i]);
            ulong seed = Debug.isDebugBuild && LocalSeedOverride.HasValue ? LocalSeedOverride.Value : (ulong)DateTime.UtcNow.Ticks;
            if (!valid || !server.TryStart(LocalPlayer, seed))
            {
                server.Dispose();
                return false;
            }
            _authority = server;
            _view.SetLocal(true);
            ShowFront(false);
            PublishLocal();
            _nextBotStep = Time.unscaledTime + 1;
            return true;
        }

        private void PublishLocal()
        {
            _localState = _authority.CreateClientState(LocalPlayer);
            _events.Publish(new ClientMatchStateChangedEvent(_localState));
        }

        private void Update()
        {
            if (Debug.isDebugBuild && SuspendProbePresentation) return;
            if (_localState != null)
            {
                _authority.RecordHeartbeat(LocalPlayer);
                _authority.UpdateConnections(_authority.GetMandatoryChoiceActor());
                bool changed = _authority.AdvanceCombat();
                if (changed || Time.unscaledTime >= _nextLocalPublish)
                {
                    PublishLocal();
                    _nextLocalPublish = Time.unscaledTime + 0.1f;
                }
            }
            if (_localState == null || Time.unscaledTime < _nextBotStep) return;
            _nextBotStep = Time.unscaledTime + 0.65f;
            if (_authority.TryAdvanceTurn() || _authority.TryStepLocalBot()) PublishLocal();
        }

        public bool StartHostDirectIp(string bindIp, ushort port) => StartSession(true, bindIp, port);
        public bool StartClientDirectIp(string serverIp, ushort port) => StartSession(false, serverIp, port);

        public async Task<string> StartHostRelayAsync()
        {
            if (IsBusy)
                return null;
            try
            {
                CreateNetworkSession(host: true, resumeToken: null);
                _resumeAddress = null;
                _resumePort = 0;
                _resumeJoinCode = null;
                _resumeToken = null;
                _view?.SetConnectionStatus("status_relay_connecting");
                string joinCode = await _connector.StartHostRelayAsync();
                if (string.IsNullOrEmpty(joinCode))
                {
                    _disconnectStatus = "status_relay_error";
                    Disconnect();
                    return null;
                }
                _resumeJoinCode = joinCode;
                if (!_gateway.IsSpawned)
                    _gateway.NetworkObject.Spawn();
                _view?.SetConnectionStatus("status_connecting");
                return joinCode;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                _disconnectStatus = "status_relay_error";
                Disconnect();
                return null;
            }
        }

        public async Task<bool> StartClientRelayAsync(string joinCode)
        {
            string normalized = TransportSessionConnector.NormalizeJoinCode(joinCode);
            if (IsBusy || !TransportSessionConnector.IsValidJoinCode(normalized))
                return false;
            try
            {
                byte[] token = normalized == _resumeJoinCode ? _resumeToken : null;
                CreateNetworkSession(host: false, resumeToken: token);
                _resumeAddress = null;
                _resumePort = 0;
                _resumeJoinCode = normalized;
                _view?.SetConnectionStatus("status_relay_connecting");
                bool started = await _connector.StartClientRelayAsync(normalized);
                if (!started)
                {
                    _disconnectStatus = "status_relay_error";
                    Disconnect();
                    return false;
                }
                _view?.SetConnectionStatus("status_connecting");
                return true;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                _disconnectStatus = "status_relay_error";
                Disconnect();
                return false;
            }
        }

        private void CreateNetworkSession(bool host, byte[] resumeToken)
        {
            _disconnectStatus = "status_offline";
            ShowFront(false);
            _session = new GameObject("Network session");
            _manager = _session.AddComponent<NetworkManager>();
            var transport = _session.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport };
            _manager.NetworkConfig.EnableSceneManagement = false;
            _manager.NetworkConfig.ConnectionApproval = true;
            _manager.AddNetworkPrefab(gatewayPrefab);
            var clock = new MonotonicClock();
            SeatRegistry seats = null;
            if (host)
            {
                var organizer = new PlayerId(1);
                _authority = new MatchServer(organizer, _catalog, new ServerClock(), clock, _events);
                seats = new SeatRegistry(organizer);
            }
            var instance = Instantiate(gatewayPrefab);
            instance.name = "Match gateway";
            _gateway = instance.GetComponent<NgoMatchCommandGateway>();
            _gateway.Initialize(_manager, _authority, seats, _catalogHash, resumeToken, clock, _events, Debug.LogWarning);
#if DEVELOPMENT_BUILD
            if (!host)
                GetComponent<NetworkSessionProbe>()?.ConfigureClientHandshake(_manager.NetworkConfig.ConnectionData);
#endif
            if (!host)
                _manager.PrefabHandler.AddHandler(gatewayPrefab, new InitializedGatewayHandler(_gateway.NetworkObject));
            _manager.OnClientDisconnectCallback += OnDisconnected;
            _connector = new TransportSessionConnector(_manager);
        }

        private bool StartSession(bool host, string address, ushort port)
        {
            if (IsBusy || !TransportSessionConnector.IsValidEndpoint(address, port) || (!host && address == "0.0.0.0"))
                return false;
            try
            {
                byte[] token = !host && address == _resumeAddress && port == _resumePort ? _resumeToken : null;
                CreateNetworkSession(host, token);
                _resumeAddress = host ? null : address;
                _resumePort = port;
                _resumeJoinCode = null;
                if (host)
                    _resumeToken = null;
                bool started = host ? _connector.StartHostDirectIp(address, port) : _connector.StartClientDirectIp(address, port);
                if (!started)
                {
                    Disconnect();
                    return false;
                }
                if (host && !_gateway.IsSpawned)
                    _gateway.NetworkObject.Spawn();
                _view?.SetConnectionStatus("status_connecting");
                return true;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Disconnect();
                return false;
            }
        }

        public bool TrySend(MatchCommand command)
        {
            if (_localState == null) return _gateway != null && _gateway.TrySend(command);
            if (!_authority.TryApplyCommand(LocalPlayer, command))
            {
                _events.Publish(new MatchCommandRejectedEvent("ERR_COMMAND"));
                return false;
            }
            PublishLocal();
            return true;
        }

        private void OnDisconnected(ulong client)
        {
            if (_manager != null && !_manager.IsServer)
            {
                string reason = _manager.DisconnectReason;
                _disconnectStatus = string.IsNullOrEmpty(reason) ? "ERR_DISCONNECTED" : reason;
                Disconnect();
            }
        }

        public void Disconnect()
        {
            if (_localState != null)
            {
                _localState = null;
                _authority.Dispose();
                _authority = null;
                _table.Reset();
                _view.SetLocal(false);
                _view.SetConnectionStatus("status_offline");
                ShowFront(true);
                return;
            }
            if (_session != null && !_closing && !_destroying)
                CloseSessionAsync();
        }

        private async void CloseSessionAsync()
        {
            _closing = true;
            try
            {
                if (_manager != null && !_manager.IsServer && _gateway != null)
                    _resumeToken = _gateway.SessionToken;
                if (_manager != null)
                {
                    _manager.OnClientDisconnectCallback -= OnDisconnected;
                    _manager.Shutdown();
                    while (_manager != null && _manager.ShutdownInProgress)
                        await Awaitable.NextFrameAsync(destroyCancellationToken);
                }
                if (_gateway != null)
                    Destroy(_gateway.gameObject);
                Destroy(_session);
                // OnDestroy unsubscribes the adapter before domain services are disposed.
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                _authority?.Dispose();
                _authority = null;
                _session = null;
                _manager = null;
                _gateway = null;
                _connector = null;
            }
            catch (OperationCanceledException) { }
            finally
            {
                _closing = false;
                if (!_destroying)
                {
                    _table?.Reset();
                    _view?.SetConnectionStatus(_disconnectStatus);
                }
            }
        }

        private void OnDestroy()
        {
            _destroying = true;
            _table?.Dispose();
            _view?.Dispose();
            if (_manager != null)
            {
                _manager.OnClientDisconnectCallback -= OnDisconnected;
                _manager.Shutdown();
            }
            if (_session != null)
                Destroy(_session);
            if (_gateway != null)
                Destroy(_gateway.gameObject);
            _authority?.Dispose();
        }

        private sealed class InitializedGatewayHandler : INetworkPrefabInstanceHandler
        {
            private readonly NetworkObject _instance;
            public InitializedGatewayHandler(NetworkObject instance) => _instance = instance;
            public NetworkObject Instantiate(ulong ownerClientId, Vector3 position, Quaternion rotation) => _instance;
            public void Destroy(NetworkObject networkObject) { }
        }
    }
}
