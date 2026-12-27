using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Munchkin.Presentation.Artwork;
using Munchkin.Foundation.Contracts;
using UnityEngine.UIElements;

namespace Munchkin.Presentation.Lobby
{
    /// <summary>Read-only lobby projection with commands submitted through the authenticated gateway.</summary>
    public sealed class NetworkLobbyView : IDisposable
    {
        private readonly ITransportSessionConnector _sessions;
        private readonly IMatchCommandGateway _commands;
        private readonly ILocalizationService _text;
        private readonly VisualElement _root;
        private readonly VisualElement _setup;
        public VisualElement TableMount { get; }
        private readonly VisualElement _connection;
        private readonly VisualElement _players;
        private readonly Label _status;
        private readonly Label _relayCodeBanner;
        private readonly VisualElement _relayCodeRow;
        private readonly Label _phase;
        private readonly ScrollView _messages;
        private readonly TextField _name;
        private readonly DropdownField _gender;
        private readonly Button _ready;
        private readonly Button _start;
        private readonly EventSubscription _stateSubscription;
        private readonly EventSubscription _messageSubscription;
        private readonly EventSubscription _errorSubscription;
        private ClientMatchState _state;
        private readonly VisualElement _chatRow;
        private readonly DropdownField _chatTarget;
        private readonly List<PlayerId?> _chatTargetIds = new List<PlayerId?>();
        private readonly Button _chatToggle;
        private bool _chatOpen;
        private Button _back;
        private bool _local;
        private int _selectedAvatar;
        private readonly VisualElement _avatarPreviewMedallion;
        private readonly Image _avatarPreviewImg;
        private readonly Label _avatarPreviewName;
        private readonly VisualElement _pickerOverlay;
        private readonly Button _deliBaltaBtn;
        private bool _deliBaltaSelected;
        private readonly VisualElement _topBar;
        private readonly VisualElement _ribbonWrap;
        private readonly Label _commandError;
        private IVisualElementScheduledItem _hideCommandError;

        public NetworkLobbyView(VisualElement root, ITransportSessionConnector sessions,
            IMatchCommandGateway commands, IDomainEventBus events, ILocalizationService text)
        {
            _root = root;
            _sessions = sessions;
            _commands = commands;
            _text = text;
            root.AddToClassList("lobby");
            var waitingBg = TableArt.MenuTexture("Backdrop_Waitingforplayers") ?? TableArt.MenuTexture("backdrop_Splash") ?? TableArt.Environment;
            if (waitingBg != null) root.style.backgroundImage = new StyleBackground(waitingBg);

            _setup = new VisualElement();
            _setup.AddToClassList("lobby-setup");
            root.Add(_setup);

            _topBar = new VisualElement();
            _topBar.AddToClassList("setup-top-bar");
            _ribbonWrap = new VisualElement();
            _ribbonWrap.AddToClassList("setup-ribbon-wrap");
            var ribbon = new VisualElement { pickingMode = PickingMode.Ignore };
            ribbon.AddToClassList("setup-ribbon");
            var bannerTex = TableArt.MenuTexture("Frame_header_Main") ?? TableArt.MenuTexture("header_LandingPage");
            if (bannerTex != null) ribbon.style.backgroundImage = new StyleBackground(bannerTex);
            var header = new Label(text.Get("online_game")) { pickingMode = PickingMode.Ignore };
            header.AddToClassList("home-title");
            header.style.fontSize = 46f;
            if (TableArt.TitleFont != null) header.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            ribbon.Add(header);
            _ribbonWrap.Add(ribbon);
            _topBar.Add(_ribbonWrap);
            var subtitleWrap = new VisualElement();
            subtitleWrap.AddToClassList("lobby-subtitle-wrap");
            var sub = new Label(text.Get("lobby_title"));
            sub.AddToClassList("lobby-subtitle");
            if (TableArt.TitleFont != null) sub.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            subtitleWrap.Add(sub);
            _status = new Label(text.Get("status_offline")) { name = "connection-status" };
            _status.AddToClassList("status");
            subtitleWrap.Add(_status);
            _topBar.Add(subtitleWrap);
            _setup.Add(_topBar);

            var grid = new VisualElement();
            grid.AddToClassList("setup-grid-root");

            // LEFT COLUMN: Players + Sets
            var leftCol = new VisualElement();
            leftCol.AddToClassList("setup-left-col");

            var playersPanel = BuildSlatePanel("setup_players_tab", out var playersBody);
            _players = new VisualElement();
            _players.AddToClassList("munchkin-seats-grid");
            playersBody.Add(_players);
            _phase = new Label(text.Get("waiting_players"));
            _phase.AddToClassList("lobby-phase");
            playersBody.Add(_phase);
            leftCol.Add(playersPanel);

            var setsPanel = BuildSlatePanel("setup_sets_tab", out var setsBody);
            var setsRow = new VisualElement();
            setsRow.AddToClassList("sets-row");
            var baseBox = new VisualElement();
            baseBox.AddToClassList("set-box-btn");
            baseBox.AddToClassList("set-box-active");
            baseBox.Add(TableArt.Card("Card_ChainsawOfBloodyDismemberment", 6));
            var baseTitle = new Label("1 · " + text.Get("set_base_title"));
            baseTitle.AddToClassList("set-box-title");
            if (TableArt.TitleFont != null) baseTitle.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            baseBox.Add(baseTitle);
            var baseSub = new Label(text.Get("set_base_sub"));
            baseSub.AddToClassList("set-box-sub");
            baseBox.Add(baseSub);
            setsRow.Add(baseBox);

            _deliBaltaBtn = new Button(() =>
            {
                GameAudio.Play(SoundEffect.UiClick);
                _deliBaltaSelected = !_deliBaltaSelected;
                _deliBaltaBtn.EnableInClassList("set-box-active", _deliBaltaSelected);
                _commands.TrySend(new MatchCommand(MatchCommandKind.SetRules, value: _deliBaltaSelected ? 1 : 0));
            }) { name = "lobby-toggle-deli-balta" };
            _deliBaltaBtn.AddToClassList("set-box-btn");
            _deliBaltaBtn.Add(TableArt.Card("Card_UnnaturalAxe", 6));
            var axeTitle = new Label("2 · " + text.Get("set_deli_balta_title"));
            axeTitle.AddToClassList("set-box-title");
            if (TableArt.TitleFont != null) axeTitle.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            _deliBaltaBtn.Add(axeTitle);
            var axeSub = new Label(text.Get("set_deli_balta_sub"));
            axeSub.AddToClassList("set-box-sub");
            _deliBaltaBtn.Add(axeSub);
            _deliBaltaBtn.SetEnabled(false);
            setsRow.Add(_deliBaltaBtn);
            setsBody.Add(setsRow);
            leftCol.Add(setsPanel);
            grid.Add(leftCol);

            // RIGHT COLUMN: Settings (scrollable Connection & Profile) + Disconnect / Start footer
            var rightCol = new VisualElement();
            rightCol.AddToClassList("setup-right-col");

            var settingsPanel = BuildSlatePanel("setup_settings_tab", out var settingsBody);
            settingsPanel.AddToClassList("online-settings-panel");
            settingsBody.style.flexGrow = 1;
            settingsBody.style.minHeight = 0;

            var settingsScroll = new ScrollView(ScrollViewMode.Vertical);
            settingsScroll.AddToClassList("online-settings-scroll");
            settingsBody.Add(settingsScroll);

            _connection = new VisualElement();
            _connection.AddToClassList("setup-online-card");

            var relayTitle = new Label(text.Get("relay_section_title"));
            relayTitle.AddToClassList("ai-diff-heading");
            AvatarPickerModal.ApplySubHeaderFrame(relayTitle);
            _connection.Add(relayTitle);

            var relayCodeInput = new TextField(text.Get("relay_code_input")) { name = "relay-code-input", maxLength = 12 };
            _connection.Add(relayCodeInput);
            var relayButtons = new VisualElement();
            relayButtons.AddToClassList("row");
            var relayHostBtn = HandDrawnButton("relay-host", HostRelayAsync, "btn_Default_Gold_Large", darkText: true);
            relayHostBtn.AddToClassList("munchkin-btn-compact");
            var relayJoinBtn = HandDrawnButton("relay-join", () => JoinRelayAsync(relayCodeInput.value), "btn_Default_Blue", darkText: false);
            relayJoinBtn.AddToClassList("munchkin-btn-compact");
            relayButtons.Add(relayHostBtn);
            relayButtons.Add(relayJoinBtn);
            _connection.Add(relayButtons);

            var connTitle = new Label(text.Get("setup_online_connection"));
            connTitle.AddToClassList("ai-diff-heading");
            connTitle.style.marginTop = 8;
            AvatarPickerModal.ApplySubHeaderFrame(connTitle);
            _connection.Add(connTitle);

            string[] detectedIps = DetectLocalIpv4Addresses();
            string primaryIp = detectedIps.Length > 0 ? detectedIps[0] : "127.0.0.1";
            var localIpRow = new VisualElement { name = "local-ip-row" };
            localIpRow.AddToClassList("online-local-ip-row");
            var localIpLabel = new Label(string.Format(text.Get("local_ip_label"), string.Join(" · ", detectedIps)))
            {
                name = "local-ip-label"
            };
            localIpLabel.style.color = new UnityEngine.Color(0.65f, 1f, 0.72f);
            localIpLabel.style.fontSize = 13;
            localIpLabel.style.whiteSpace = WhiteSpace.Normal;
            localIpLabel.style.flexShrink = 1;
            localIpRow.Add(localIpLabel);
            var copyBtn = new Button { name = "copy-local-ip", text = text.Get("copy_ip") };
            copyBtn.style.minHeight = 26;
            copyBtn.style.paddingLeft = 10;
            copyBtn.style.paddingRight = 10;
            copyBtn.style.fontSize = 12;
            copyBtn.style.flexShrink = 0;
            copyBtn.clicked += () =>
            {
                GameAudio.Play(SoundEffect.UiClick);
                UnityEngine.GUIUtility.systemCopyBuffer = primaryIp;
                copyBtn.text = text.Get("copied_ip");
                copyBtn.schedule.Execute(() => copyBtn.text = text.Get("copy_ip")).StartingIn(1500);
            };
            localIpRow.Add(copyBtn);
            _connection.Add(localIpRow);

            var address = new TextField(text.Get("server_address")) { value = primaryIp };
            var port = new IntegerField(text.Get("server_port")) { name = "server-port", value = 7777 };
            _connection.Add(address);
            _connection.Add(port);
            var buttons = new VisualElement();
            buttons.AddToClassList("row");
            var hostBtn = HandDrawnButton("host", () => Connect(true, "0.0.0.0", port.value), "btn_Default_Gold_Large", darkText: true);
            hostBtn.AddToClassList("munchkin-btn-compact");
            var joinBtn = HandDrawnButton("join", () => Connect(false, address.value, port.value), "btn_Default_Blue", darkText: false);
            joinBtn.AddToClassList("munchkin-btn-compact");
            buttons.Add(hostBtn);
            buttons.Add(joinBtn);
            _connection.Add(buttons);
            settingsScroll.Add(_connection);

            _relayCodeRow = new VisualElement { name = "relay-code-row" };
            _relayCodeRow.style.flexDirection = FlexDirection.Row;
            _relayCodeRow.style.alignItems = Align.Center;
            _relayCodeRow.style.justifyContent = Justify.SpaceBetween;
            _relayCodeRow.style.marginTop = 4;
            _relayCodeRow.style.marginBottom = 6;
            _relayCodeRow.style.paddingLeft = 10;
            _relayCodeRow.style.paddingRight = 10;
            _relayCodeRow.style.paddingTop = 6;
            _relayCodeRow.style.paddingBottom = 6;
            _relayCodeRow.style.flexShrink = 0;
            _relayCodeRow.style.backgroundColor = new UnityEngine.Color(0.12f, 0.22f, 0.14f, 0.85f);
            _relayCodeRow.style.borderTopLeftRadius = _relayCodeRow.style.borderTopRightRadius =
                _relayCodeRow.style.borderBottomLeftRadius = _relayCodeRow.style.borderBottomRightRadius = 6;
            _relayCodeRow.style.display = DisplayStyle.None;
            _relayCodeBanner = new Label { name = "relay-code-banner", enableRichText = false };
            _relayCodeBanner.style.color = new UnityEngine.Color(0.68f, 1f, 0.72f);
            _relayCodeBanner.style.fontSize = 18;
            _relayCodeRow.Add(_relayCodeBanner);
            var copyCodeBtn = new Button { name = "relay-copy-code", text = text.Get("relay_copy_code") };
            copyCodeBtn.style.minHeight = 28;
            copyCodeBtn.style.paddingLeft = 10;
            copyCodeBtn.style.paddingRight = 10;
            copyCodeBtn.clicked += () =>
            {
                if (string.IsNullOrEmpty(_sessions.ActiveJoinCode)) return;
                GameAudio.Play(SoundEffect.UiClick);
                UnityEngine.GUIUtility.systemCopyBuffer = _sessions.ActiveJoinCode;
                copyCodeBtn.text = text.Get("relay_copied_code");
                copyCodeBtn.schedule.Execute(() => copyCodeBtn.text = text.Get("relay_copy_code")).StartingIn(1500);
            };
            _relayCodeRow.Add(copyCodeBtn);
            settingsScroll.Add(_relayCodeRow);

            var profile = new VisualElement();
            profile.AddToClassList("setup-online-card");
            var profTitle = new Label(text.Get("setup_online_profile"));
            profTitle.AddToClassList("ai-diff-heading");
            AvatarPickerModal.ApplySubHeaderFrame(profTitle);
            profile.Add(profTitle);
            _name = new TextField(text.Get("player_name")) { name = "player-name", value = "", maxLength = 32 };
            _gender = new DropdownField(text.Get("gender"), new System.Collections.Generic.List<string>
                { text.Get("gender_female"), text.Get("gender_male") }, 0);
            profile.Add(_name);
            profile.Add(_gender);

            var avatarRow = new VisualElement { name = "online-avatar-row" };
            avatarRow.AddToClassList("online-avatar-row");
            var avatarPreviewWrap = new VisualElement();
            avatarPreviewWrap.AddToClassList("online-avatar-preview-wrap");
            _avatarPreviewMedallion = new VisualElement { pickingMode = PickingMode.Ignore };
            _avatarPreviewMedallion.AddToClassList("online-avatar-medallion");
            var circleTex = TableArt.MenuTexture("Frame_IconCircleBase");
            if (circleTex != null) _avatarPreviewMedallion.style.backgroundImage = new StyleBackground(circleTex);
            _avatarPreviewImg = TableArt.Avatar(0);
            _avatarPreviewImg.AddToClassList("online-avatar-preview-img");
            _avatarPreviewMedallion.Add(_avatarPreviewImg);
            avatarPreviewWrap.Add(_avatarPreviewMedallion);
            _avatarPreviewName = new Label { name = "online-avatar-name" };
            _avatarPreviewName.AddToClassList("online-avatar-name");
            if (TableArt.TitleFont != null) _avatarPreviewName.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            avatarPreviewWrap.Add(_avatarPreviewName);
            avatarRow.Add(avatarPreviewWrap);
            UpdateAvatarPreview(0);

            var chooseAvatarBtn = HandDrawnButton("choose_avatar", OpenAvatarPicker, "btn_Default_Blue", darkText: false);
            chooseAvatarBtn.name = "choose-avatar-btn";
            chooseAvatarBtn.AddToClassList("munchkin-btn-compact");
            chooseAvatarBtn.style.flexGrow = 0;
            chooseAvatarBtn.style.minWidth = 128;
            avatarRow.Add(chooseAvatarBtn);
            profile.Add(avatarRow);

            var profileBtns = new VisualElement();
            profileBtns.AddToClassList("row");
            var saveBtn = HandDrawnButton("save_profile", () =>
                _commands.TrySend(new MatchCommand(MatchCommandKind.SetProfile,
                    text: _name.value.Trim(), value: _gender.index + 1)), "btn_Default_Gold_Large", darkText: true);
            saveBtn.AddToClassList("munchkin-btn-compact");
            profileBtns.Add(saveBtn);
            _ready = HandDrawnButton("ready", () =>
            {
                ClientSeatState local = _state?.Seats.FirstOrDefault(seat => seat.Id == _state.View.Viewer);
                _commands.TrySend(new MatchCommand(MatchCommandKind.SetReady, value: local?.Ready == true ? 0 : 1));
            }, "btn_Default_Blue", darkText: false);
            _ready.AddToClassList("munchkin-btn-compact");
            profileBtns.Add(_ready);
            profile.Add(profileBtns);
            settingsScroll.Add(profile);
            rightCol.Add(settingsPanel);

            var footerActions = new VisualElement();
            footerActions.AddToClassList("online-footer-actions");
            var disconnectBtn = HandDrawnButton("disconnect", sessions.Disconnect, "btn_Default_Red", darkText: false);
            disconnectBtn.AddToClassList("online-disconnect-btn");
            footerActions.Add(disconnectBtn);
            _start = HandDrawnButton("start_match", () =>
                _commands.TrySend(new MatchCommand(MatchCommandKind.StartMatch, seed: (ulong)DateTime.UtcNow.Ticks)), "btn_Default_Green_Large", darkText: true);
            _start.AddToClassList("setup-create-btn");
            footerActions.Add(_start);
            rightCol.Add(footerActions);

            grid.Add(rightCol);
            _setup.Add(grid);

            TableMount = new VisualElement { name = "table-mount" };
            TableMount.style.flexGrow = 1;
            TableMount.style.minHeight = 0;
            TableMount.style.display = DisplayStyle.None;
            root.Add(TableMount);

            _chatToggle = HandDrawnButton("table_chat", () => { _chatOpen = !_chatOpen; UpdateChat(); }, "btn_Default_Gold_Large", darkText: true);
            _chatToggle.AddToClassList("chat-toggle");
            root.Add(_chatToggle);
            _messages = new ScrollView();
            _messages.AddToClassList("messages");
            root.Add(_messages);
            var chatRow = new VisualElement();
            chatRow.AddToClassList("row");
            _chatTargetIds.Add(null);
            _chatTarget = new DropdownField(new List<string> { "Herkes" }, 0) { name = "chat-target" };
            _chatTarget.style.minWidth = 110;
            _chatTarget.style.marginRight = 4;
            chatRow.Add(_chatTarget);
            var chat = new TextField(text.Get("chat")) { maxLength = 240, name = "chat-input" };
            chat.style.flexGrow = 1;
            void SendChat()
            {
                string msg = chat.value;
                if (string.IsNullOrWhiteSpace(msg)) return;
                int idx = Math.Clamp(_chatTarget.index, 0, Math.Max(0, _chatTargetIds.Count - 1));
                PlayerId? target = _chatTargetIds.Count > 0 ? _chatTargetIds[idx] : null;
                if (_commands.TrySend(new MatchCommand(MatchCommandKind.Chat, target: target, text: msg)))
                {
                    chat.value = "";
                    chat.schedule.Execute(() => chat.Focus());
                }
            }
            chat.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode is UnityEngine.KeyCode.Return or UnityEngine.KeyCode.KeypadEnter)
                {
                    SendChat();
                    evt.PreventDefault();
                    evt.StopPropagation();
                }
            }, TrickleDown.TrickleDown);
            chatRow.Add(chat);
            chatRow.Add(HandDrawnButton("send", SendChat, "btn_Default_Gold_Large", darkText: true));
            root.Add(chatRow);
            _chatRow = chatRow;
            _commandError = new Label { name = "command-error", enableRichText = false, pickingMode = PickingMode.Ignore };
            _commandError.AddToClassList("command-error");
            _commandError.style.display = DisplayStyle.None;
            root.Add(_commandError);

            _pickerOverlay = new VisualElement { name = "online-picker-mount" };
            _pickerOverlay.style.position = Position.Absolute;
            _pickerOverlay.style.left = 0;
            _pickerOverlay.style.right = 0;
            _pickerOverlay.style.top = 0;
            _pickerOverlay.style.bottom = 0;
            _pickerOverlay.style.display = DisplayStyle.None;
            root.Add(_pickerOverlay);

            _stateSubscription = events.Subscribe<ClientMatchStateChangedEvent>(OnState);
            _messageSubscription = events.Subscribe<MatchMessageReceivedEvent>(OnMessage);
            _errorSubscription = events.Subscribe<MatchCommandRejectedEvent>(OnError);
            SetConnectionStatus("status_offline");
        }

        private void UpdateAvatarPreview(int avatarIndex)
        {
            _selectedAvatar = avatarIndex;
            if (_avatarPreviewImg != null)
                _avatarPreviewImg.image = TableArt.AvatarTexture(avatarIndex);
            if (_avatarPreviewMedallion != null)
            {
                if (TableArt.MenuTexture("Frame_IconCircleBase") != null)
                    _avatarPreviewMedallion.style.unityBackgroundImageTintColor = AvatarPickerModal.MedallionTint(avatarIndex);
                else
                    _avatarPreviewMedallion.style.backgroundColor = AvatarPickerModal.MedallionTint(avatarIndex);
            }
            if (_avatarPreviewName != null)
                _avatarPreviewName.text = _text.Get("avatar_" + avatarIndex);
        }

        private void OpenAvatarPicker()
        {
            if (_pickerOverlay == null) return;
            _pickerOverlay.Clear();
            _pickerOverlay.Add(AvatarPickerModal.Build(
                _text,
                _selectedAvatar,
                chosen =>
                {
                    UpdateAvatarPreview(chosen);
                    _commands.TrySend(new MatchCommand(MatchCommandKind.SetAvatar, value: chosen));
                    _pickerOverlay.Clear();
                    _pickerOverlay.style.display = DisplayStyle.None;
                },
                () =>
                {
                    _pickerOverlay.Clear();
                    _pickerOverlay.style.display = DisplayStyle.None;
                }));
            _pickerOverlay.style.display = DisplayStyle.Flex;
        }

        private VisualElement BuildSlatePanel(string tabKey, out VisualElement body)
        {
            var panel = new VisualElement();
            panel.AddToClassList("slate-panel");
            AvatarPickerModal.ApplyMainPromptFrame(panel);
            var tab = new VisualElement { pickingMode = PickingMode.Ignore };
            tab.AddToClassList("parchment-tab");
            AvatarPickerModal.ApplyHeaderDefaultFrame(tab);
            var tabLbl = new Label(_text.Get(tabKey)) { pickingMode = PickingMode.Ignore };
            tabLbl.AddToClassList("parchment-tab-label");
            if (TableArt.TitleFont != null) tabLbl.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            tab.Add(tabLbl);
            panel.Add(tab);
            body = new VisualElement();
            panel.Add(body);
            return panel;
        }

        public void AddBackButton(Action back)
        {
            var btn = new Button(() => { GameAudio.Play(SoundEffect.UiClick); back?.Invoke(); }) { name = "back_home" };
            btn.AddToClassList("setup-back-arrow");
            var arrow = TableArt.MenuTexture("btn_Default_Back_Normal");
            if (arrow != null) btn.style.backgroundImage = new StyleBackground(arrow);
            _back = btn;
            _ribbonWrap.Add(_back);
        }

        public void SetLocal(bool local)
        {
            _local = local;
            UpdateChat();
        }

        private void UpdateChat()
        {
            bool atTable = _state != null && _state.TurnNumber > 0;
            _chatToggle.style.display = atTable && !_local ? DisplayStyle.Flex : DisplayStyle.None;
            _chatToggle.text = _text.Get(_chatOpen ? "hide_table_chat" : "table_chat");
            _messages.style.display = _chatRow.style.display = !_local && (!atTable || _chatOpen)
                ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private Button HandDrawnButton(string key, Action action, string bgTexName, bool darkText = true)
        {
            var btn = new Button(action) { name = key, text = _text.Get(key) };
            btn.AddToClassList("munchkin-btn");
            if (!darkText) btn.AddToClassList("munchkin-btn-light");
            var bg = TableArt.MenuTexture(bgTexName);
            if (bg != null) btn.style.backgroundImage = new StyleBackground(bg);
            if (TableArt.TitleFont != null) btn.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            return btn;
        }

        private static string[] DetectLocalIpv4Addresses()
        {
            var result = new List<string>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;
                    var props = ni.GetIPProperties();
                    foreach (UnicastIPAddressInformation addr in props.UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily != AddressFamily.InterNetwork)
                            continue;
                        string ip = addr.Address.ToString();
                        if (ip.StartsWith("127.", StringComparison.Ordinal) ||
                            ip.StartsWith("169.254.", StringComparison.Ordinal))
                            continue;
                        if (!result.Contains(ip))
                            result.Add(ip);
                    }
                }
            }
            catch
            {
                // WebGL or restricted environments may not expose network interfaces.
            }
            if (result.Count == 0)
                result.Add("127.0.0.1");
            return result.ToArray();
        }

        private async void HostRelayAsync()
        {
            SetConnectionStatus("status_relay_connecting");
            string code = await _sessions.StartHostRelayAsync();
            if (!string.IsNullOrEmpty(code))
                UpdateRelayCodeBanner();
        }

        private async void JoinRelayAsync(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                SetConnectionStatus("status_relay_invalid_code");
                return;
            }
            SetConnectionStatus("status_relay_connecting");
            bool ok = await _sessions.StartClientRelayAsync(code);
            if (ok)
                UpdateRelayCodeBanner();
        }

        private void UpdateRelayCodeBanner()
        {
            if (_relayCodeRow == null || _relayCodeBanner == null) return;
            string code = _sessions.ActiveJoinCode;
            if (string.IsNullOrEmpty(code))
            {
                _relayCodeRow.style.display = DisplayStyle.None;
                return;
            }
            _relayCodeBanner.text = string.Format(_text.Get("relay_code_label"), code);
            _relayCodeRow.style.display = DisplayStyle.Flex;
        }

        private void Connect(bool host, string address, int port)
        {
            bool accepted = port > 0 && port <= ushort.MaxValue && (host
                ? _sessions.StartHostDirectIp(address, (ushort)port)
                : _sessions.StartClientDirectIp(address, (ushort)port));
            SetConnectionStatus(accepted ? "status_connecting" : "ERR_ENDPOINT");
        }

        public void SetConnectionStatus(string key)
        {
            _status.text = _text.Get(key);
            _back?.SetEnabled(!_sessions.IsBusy);
            _connection.SetEnabled(!_sessions.IsBusy);
            UpdateRelayCodeBanner();
            if (!_sessions.IsBusy)
            {
                _state = null;
                SetTableVisible(false);
                _messages.Clear();
                _players.Clear();
                _phase.text = _text.Get("waiting_players");
                _ready.SetEnabled(false);
                _start.SetEnabled(false);
                _deliBaltaSelected = false;
                _deliBaltaBtn.EnableInClassList("set-box-active", false);
                _deliBaltaBtn.SetEnabled(false);
            }
        }

        private void OnState(in ClientMatchStateChangedEvent change)
        {
            _state = change.State;
            _status.text = _text.Get(_local ? "local_game" : "status_connected");
            _back?.SetEnabled(false);
            var self = _state.Seats.First(s => s.Id == _state.View.Viewer);
            UpdateAvatarPreview(self.Avatar);
            _connection.SetEnabled(false);
            _players.Clear();
            var circleTex = TableArt.MenuTexture("Frame_IconCircleBase");
            var crtTex = TableArt.MenuTexture("Frame_Player_AI");
            foreach (ClientSeatState seat in _state.Seats)
            {
                var card = new VisualElement();
                card.AddToClassList("munchkin-seat-card");
                card.AddToClassList(seat.IsBot ? "bot-seat" : "human-seat");

                var stage = new VisualElement { pickingMode = PickingMode.Ignore };
                stage.AddToClassList("seat-portrait-stage");
                if (seat.IsBot)
                {
                    var crt = new VisualElement { pickingMode = PickingMode.Ignore };
                    crt.AddToClassList("seat-crt-frame");
                    if (crtTex != null) crt.style.backgroundImage = new StyleBackground(crtTex);
                    var crtScreen = new VisualElement { pickingMode = PickingMode.Ignore };
                    crtScreen.AddToClassList("seat-crt-screen");
                    var image = TableArt.Avatar(seat.Avatar);
                    image.AddToClassList("seat-portrait-img-crt");
                    crtScreen.Add(image);
                    crt.Add(crtScreen);
                    stage.Add(crt);
                }
                else
                {
                    var medallion = new VisualElement { pickingMode = PickingMode.Ignore };
                    medallion.AddToClassList("seat-medallion-frame");
                    if (circleTex != null)
                    {
                        medallion.style.backgroundImage = new StyleBackground(circleTex);
                        medallion.style.unityBackgroundImageTintColor = AvatarPickerModal.MedallionTint(seat.Avatar);
                    }
                    else
                    {
                        medallion.style.backgroundColor = AvatarPickerModal.MedallionTint(seat.Avatar);
                    }
                    var image = TableArt.Avatar(seat.Avatar);
                    image.AddToClassList("seat-portrait-img");
                    medallion.Add(image);
                    stage.Add(medallion);
                }
                card.Add(stage);

                var plank = new VisualElement { pickingMode = PickingMode.Ignore };
                plank.AddToClassList("seat-name-plank");
                AvatarPickerModal.ApplyNameBannerFrame(plank);
                var nameLbl = new Label(seat.Name) { enableRichText = false, pickingMode = PickingMode.Ignore };
                nameLbl.AddToClassList("seat-name-label");
                if (TableArt.TitleFont != null) nameLbl.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
                plank.Add(nameLbl);
                card.Add(plank);

                var rdy = new Label(_text.Get(seat.Ready ? "ready" : "not_ready"));
                rdy.AddToClassList("seat-ready-badge");
                rdy.style.color = seat.Ready ? new UnityEngine.Color(0.55f, 1f, 0.55f) : new UnityEngine.Color(1f, 0.85f, 0.45f);
                card.Add(rdy);
                _players.Add(card);
            }
            bool lobby = _state.TurnNumber == 0;
            RefreshChatTargets(_state);
            SetTableVisible(!lobby);
            _ready.SetEnabled(lobby);
            _deliBaltaBtn.SetEnabled(lobby && _sessions.IsHost);
            _start.SetEnabled(lobby && _sessions.IsHost && _state.Seats.Count >= 3 && _state.Seats.All(seat => seat.Ready));
            _phase.text = lobby ? _text.Get("waiting_players") : _text.Get("match_started");
        }

        private void SetTableVisible(bool visible)
        {
            _root.EnableInClassList("in-match", visible);
            var bg = visible ? TableArt.Environment : (TableArt.MenuTexture("Backdrop_Waitingforplayers") ?? TableArt.MenuTexture("backdrop_Splash") ?? TableArt.Environment);
            if (bg != null) _root.style.backgroundImage = new StyleBackground(bg);
            _status.style.display = visible ? DisplayStyle.None : DisplayStyle.Flex;
            _setup.style.display = visible ? DisplayStyle.None : DisplayStyle.Flex;
            TableMount.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) _chatOpen = false;
            if (!visible) _commandError.style.display = DisplayStyle.None;
            UpdateChat();
        }

        private void RefreshChatTargets(ClientMatchState state)
        {
            if (_chatTarget == null || state == null) return;
            PlayerId? previousTarget = _chatTarget.index >= 0 && _chatTarget.index < _chatTargetIds.Count
                ? _chatTargetIds[_chatTarget.index] : null;
            var choices = new List<string> { "Herkes" };
            _chatTargetIds.Clear();
            _chatTargetIds.Add(null);
            foreach (ClientSeatState seat in state.Seats)
            {
                if (seat.Id == state.View.Viewer || seat.IsBot) continue;
                choices.Add(seat.Name);
                _chatTargetIds.Add(seat.Id);
            }
            int nextIndex = previousTarget.HasValue ? _chatTargetIds.IndexOf(previousTarget) : 0;
            if (nextIndex < 0) nextIndex = 0;
            _chatTarget.choices = choices;
            _chatTarget.SetValueWithoutNotify(choices[nextIndex]);
        }

        private void OnMessage(in MatchMessageReceivedEvent message)
        {
            var senderId = message.Sender;
            string senderName = _state?.Seats.FirstOrDefault(s => s.Id == senderId)?.Name ?? ("Oyuncu " + senderId.Value);
            Label label;
            if (message.Recipient.HasValue)
            {
                var recId = message.Recipient.Value;
                string recName = _state?.Seats.FirstOrDefault(s => s.Id == recId)?.Name ?? ("Oyuncu " + recId.Value);
                label = new Label($"[Fısılda] {senderName} → {recName}: {message.Text}") { enableRichText = false };
                label.style.color = new UnityEngine.Color(0.85f, 0.72f, 1f);
            }
            else
            {
                label = new Label($"{senderName}: {message.Text}") { enableRichText = false };
            }
            label.style.whiteSpace = WhiteSpace.Normal;
            _messages.Add(label);
            if (_messages.childCount > 100)
                _messages.RemoveAt(0);
            _messages.schedule.Execute(() =>
            {
                if (_messages.contentContainer.childCount > 0)
                    _messages.ScrollTo(_messages.contentContainer[_messages.contentContainer.childCount - 1]);
            });
        }

        private void OnError(in MatchCommandRejectedEvent error)
        {
            _status.text = _text.Get(error.ErrorCode);
            if (_state?.TurnNumber > 0)
            {
                _commandError.text = _status.text;
                _commandError.style.display = DisplayStyle.Flex;
                _commandError.BringToFront();
                _hideCommandError?.Pause();
                _hideCommandError = _commandError.schedule.Execute(() =>
                    _commandError.style.display = DisplayStyle.None).StartingIn(4000);
            }
        }

        public void Dispose()
        {
            _hideCommandError?.Pause();
            _stateSubscription.Dispose();
            _messageSubscription.Dispose();
            _errorSubscription.Dispose();
            _root.Clear();
        }
    }
}
