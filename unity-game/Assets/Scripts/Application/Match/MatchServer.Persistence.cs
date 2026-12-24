using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Munchkin.Core.Character;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        private const string LiveTradeSnapshotKey = "live_trade";
        private Guid _matchId;
        private ulong _matchSeed;
        private string _catalogHash;
        private PlayerId[] _seatOrder;
        private TurnEndAutosaveTrigger _turnEnd;
        private EventSubscription _completionSubscription;
        private ISaveSnapshotCodec _saveCodec;
        private ISaveRepository _saveRepository;
        private Action<PlayerId, byte[]> _sendSave;
        private IMatchSnapshotParticipant[] _participants = Array.Empty<IMatchSnapshotParticipant>();
        private readonly object _saveQueueGate = new object();
        private readonly ConcurrentQueue<(PlayerId[] Recipients, byte[] Envelope)> _completedSaves =
            new ConcurrentQueue<(PlayerId[], byte[])>();
        private Task _saveTail = Task.CompletedTask;
        private MatchSnapshot _endingSnapshot;
        private int _lastReceivedTurn;
        private readonly HashSet<int> _pendingReceivedTurns = new HashSet<int>();
        private bool _disposed;

        public Guid MatchId => _matchId;
        public int CurrentTurnNumber => _turn?.TurnNumber ?? 0;

        private void InitializeSession(ulong matchSeed, LoadedCardCatalog catalog)
        {
            _matchId = Guid.NewGuid();
            _matchSeed = matchSeed;
            _catalogHash = CatalogHash(catalog);
            _seatOrder = Lobby.Seats.Select(seat => seat.Id).ToArray();
            _reactionRandom = new SeededRng(matchSeed ^ 0x5245414354494F4EUL);
            _pause = new TurnPauseController(_turn);
            _turnEnd = new TurnEndAutosaveTrigger(_turn, _events);
            _completionSubscription = _events.Subscribe<OnTurnCompleted>(OnCompletedTurn);
            _handoff = new SeatHandoffController(Lobby.Seats);
            _reconnect = new ReconnectCoordinator(Lobby.Seats, _monotonicClock, _handoff);
            _reconnect.DisconnectRequested += seat =>
            {
                ApplyReconnectPause();
                DisconnectRequested?.Invoke(seat);
            };
            _handoff.HumanReturned += OnHumanReturned;
        }

        public void ConfigurePersistence(ISaveSnapshotCodec codec, ISaveRepository repository,
            Action<PlayerId, byte[]> sendToHuman = null, IEnumerable<IMatchSnapshotParticipant> participants = null)
        {
            if (_saveCodec != null || _disposed)
                throw new InvalidOperationException("Persistence has already been configured or disposed.");
            var owners = (participants ?? _participants).ToArray();
            if (owners.Any(owner => owner == null || string.IsNullOrEmpty(owner.Key) ||
                (owner.Key == CharacterDeathLootingAdapter.SnapshotKey || owner.Key == LiveTradeSnapshotKey)) ||
                owners.Select(owner => owner.Key).Distinct(StringComparer.Ordinal).Count() != owners.Length)
                throw new ArgumentException("Snapshot participants need unique keys.", nameof(participants));
            _saveCodec = codec ?? throw new ArgumentNullException(nameof(codec));
            _saveRepository = repository ?? throw new ArgumentNullException(nameof(repository));
            _sendSave = sendToHuman;
            _participants = owners;
        }

        public MatchSnapshot CaptureCompletedTurn()
        {
            if (_turn?.Phase != TurnPhase.TurnEndAutosave || IsReconnectPaused || _reactions != null ||
                IsTreasureDrawPending || IsOrcCursePending || IsMapDecisionPending ||
                (_escapeActive && EscapeRemainingMilliseconds != 0) ||
                _deck.Cards.Any(card => card.Zone is CardZone.InCombat or CardZone.Resolving or CardZone.RevealedOnTable))
                throw new InvalidOperationException("Only a settled completed turn can be saved.");
            if (_tradeObligations != null && _seatOrder.Any(seat => _tradeObligations.GetPendingDeliveryCount(seat) > 0) &&
                !(_tradeObligations is IMatchSnapshotParticipant participant && _participants.Contains(participant)))
                throw new InvalidOperationException("Pending trades require their owning snapshot participant.");
            var seats = _seatOrder.Select(id =>
            {
                LobbySeat seat = Lobby.Seats.First(item => item.Id == id);
                CharacterState character = _characters[id];
                return new SavedSeat(id.Value, seat.Name, seat.IsBot, character.Gender, character.Level,
                    character.PendingCombatPenalty, _respawn.GetDeathTurn(id), seat.Avatar);
            }).ToArray();
            SavedLink[] links = _hirelings.CaptureLinks().Concat(_cheats.CaptureLinks())
                .Concat(_enhancers.CaptureLinks()).ToArray();
            return new MatchSnapshot(_matchId, _matchSeed, _turn.TurnNumber, _turn.ActiveSeatIndex, _catalogHash,
                Lobby.EnabledExpansions, Lobby.AllowHelperBailoutEscape, seats, _deck.CaptureCards(),
                _deck.CaptureDecks(), links, _reactionRandom.State, _deathLooting.PriorityRngState,
                _participants.Select(owner => new SavedSection(owner.Key, owner.Capture()))
                    .Append(new SavedSection(_specialItems.Key, _specialItems.Capture()))
                    .Append(new SavedSection(LiveTradeSnapshotKey, CaptureLiveTrades())));
        }

        /// <summary>Captures on the caller thread and serializes persistence work on the thread pool.</summary>
        public Task SaveSnapshotAsync(MatchSnapshot snapshot)
        {
            if (_saveCodec == null || _disposed || snapshot == null || snapshot.MatchId != _matchId)
                throw new InvalidOperationException("Persistence is unavailable for this match.");
            PlayerId[] recipients = Lobby.Seats.Where(seat => !seat.IsBot && seat.Id != _organizer &&
                _handoff.GetControl(seat.Id) == SeatControl.ConnectedHuman).Select(seat => seat.Id).ToArray();
            long savedUtc = new DateTimeOffset(_calendar.UtcNow).ToUnixTimeSeconds();
            lock (_saveQueueGate)
            {
                _saveTail = _saveTail.ContinueWith(previous =>
                {
                    // Observe the previous failure while allowing a later turn or an explicit retry to proceed.
                    if (previous.IsFaulted)
                        _ = previous.Exception;
                    byte[] envelope = _saveCodec.Seal(in snapshot, savedUtc);
                    if (envelope.Length > 32768)
                        throw new InvalidOperationException("Save exceeds the replication packet limit.");
                    _saveRepository.CommitAtomic(_matchId.ToString("N"), snapshot.CompletedTurn, envelope);
                    _completedSaves.Enqueue((recipients, envelope));
                }, TaskScheduler.Default);
                return _saveTail;
            }
        }

        public Task DrainSavesAsync()
        {
            lock (_saveQueueGate)
                return _saveTail;
        }

        public async Task<bool> DrainSavesOnQuitAsync()
        {
            Task tail = DrainSavesAsync();
            if (await Task.WhenAny(tail, Task.Delay(2000)).ConfigureAwait(false) != tail)
                return false;
            await tail.ConfigureAwait(false);
            return true;
        }

        /// <summary>Called by the main-thread adapter after asynchronous save work has finished.</summary>
        public void PublishCompletedSaves()
        {
            if (_disposed)
                return;
            while (_completedSaves.TryDequeue(out var save))
            {
                foreach (PlayerId recipient in save.Recipients)
                {
                    if (_handoff.GetControl(recipient) == SeatControl.ConnectedHuman)
                        _sendSave?.Invoke(recipient, (byte[])save.Envelope.Clone());
                }
            }
        }

        /// <summary>The transport supplies whether the authenticated sender is the current server.</summary>
        public bool TryReceiveReplicatedSave(ReadOnlySpan<byte> envelope, bool senderIsServer)
        {
            if (_saveCodec == null || _disposed || !senderIsServer || envelope.Length > 32768 ||
                !_saveCodec.TryVerifyHeader(envelope, out SaveHeaderMetadata header) ||
                header.MatchId != _matchId)
                return false;
            byte[] bytes = envelope.ToArray();
            lock (_saveQueueGate)
            {
                if (header.TurnNumber <= _lastReceivedTurn ||
                    (_pendingReceivedTurns.Count > 0 && header.TurnNumber <= _pendingReceivedTurns.Max()))
                    return false;
                _pendingReceivedTurns.Add(header.TurnNumber);
                _saveTail = _saveTail.ContinueWith(previous =>
                {
                    if (previous.IsFaulted)
                        _ = previous.Exception;
                    try
                    {
                        _saveRepository.CommitAtomic(header.MatchId.ToString("N"), header.TurnNumber, bytes);
                        lock (_saveQueueGate)
                            _lastReceivedTurn = Math.Max(_lastReceivedTurn, header.TurnNumber);
                    }
                    finally
                    {
                        lock (_saveQueueGate)
                            _pendingReceivedTurns.Remove(header.TurnNumber);
                    }
                }, TaskScheduler.Default);
                return true;
            }
        }

        private void OnCompletedTurn(in OnTurnCompleted completed)
        {
            if (_saveCodec != null && _endingSnapshot != null && completed.TurnNumber == _endingSnapshot.CompletedTurn)
                _ = SaveSnapshotAsync(_endingSnapshot);
        }

        public static MatchServer RestoreSnapshot(MatchSnapshot snapshot, PlayerId organizer,
            ICardCatalogLoader catalogLoader, IServerClock calendar, IMonotonicClock clock, IDomainEventBus events,
            IEnumerable<IMatchSnapshotParticipant> participants = null)
        {
            if (snapshot == null || !snapshot.Seats.Any(seat => seat.Id == organizer.Value && !seat.IsBot))
                throw new ArgumentException("The recovery host must own a saved human seat.");
            var owners = (participants ?? Array.Empty<IMatchSnapshotParticipant>()).ToDictionary(owner => owner.Key,
                StringComparer.Ordinal);
            if (owners.ContainsKey(CharacterDeathLootingAdapter.SnapshotKey) || owners.ContainsKey(LiveTradeSnapshotKey))
                throw new ArgumentException("Special item state is owned by the match.");
            var externalSections = snapshot.Sections.Where(section => section.Key != CharacterDeathLootingAdapter.SnapshotKey && section.Key != LiveTradeSnapshotKey).ToArray();
            if (!new HashSet<string>(owners.Keys, StringComparer.Ordinal).SetEquals(externalSections.Select(section => section.Key)))
                throw new ArgumentException("Snapshot subsystem participants do not match.");
            foreach (SavedSection section in externalSections)
                owners[section.Key].ValidateRestore(section.Payload);
            LoadedCardCatalog catalog = catalogLoader.LoadAndValidate(snapshot.EnabledExpansions.ToArray(), true);
            if (CatalogHash(catalog) != snapshot.CatalogHash)
                throw new ArgumentException("Saved catalog digest does not match.");
            var server = new MatchServer(organizer, catalogLoader, calendar, clock, events,
                owners.Values.OfType<ITradeObligationQuery>().SingleOrDefault());
            try
            {
                if (!server.Lobby.TrySetRules(organizer, snapshot.EnabledExpansions, snapshot.AllowHelperBailoutEscape))
                    throw new ArgumentException("Invalid saved lobby rules.");
                foreach (SavedSeat seat in snapshot.Seats)
                {
                    var id = new PlayerId(seat.Id);
                    var gender = seat.Gender == "female" ? LobbyGender.Female : LobbyGender.Male;
                    if (seat.IsBot)
                        server.Lobby.TryAddBot(organizer, id, seat.Name, gender, seat.Avatar);
                    else
                    {
                        if (id != organizer)
                            server.Lobby.TryJoin(id);
                        server.Lobby.TrySetProfile(id, seat.Name, gender);
                        server.Lobby.TrySetAvatar(id, seat.Avatar);
                        server.Lobby.TrySetReady(id, true);
                    }
                }
                if (!server.Lobby.CanStart(organizer))
                    throw new ArgumentException("Invalid saved lobby.");
                server._deck = CardDeckEngine.Restore(snapshot, catalog, events);
                server._characters = snapshot.Seats.ToDictionary(seat => new PlayerId(seat.Id), seat =>
                {
                    var character = new CharacterState(new PlayerId(seat.Id), seat.Gender, server._deck);
                    character.SetResolvedLevel(seat.Level);
                    character.RestorePenalty(seat.PendingCombatPenalty);
                    return character;
                });
                server._turn = new TurnStateMachine(server._deck, events);
                server._turn.RestoreCompletedTurn(snapshot.Seats.Select(seat => new PlayerId(seat.Id)).ToArray(),
                    snapshot.ActiveSeat, snapshot.CompletedTurn);
                server._peek = new PrivateDeckPeekService(server._deck);
                server._cardResolution = new CardResolutionQueue(server._deck, new CardPlayLegalityValidator(), events);
                server.InitializeDeath(server._deck, server._turn, snapshot.MatchSeed);
                server.InitializeSession(snapshot.MatchSeed, catalog);
                server._matchId = snapshot.MatchId;
                server._lastReceivedTurn = snapshot.CompletedTurn;
                server._seatOrder = snapshot.Seats.Select(seat => new PlayerId(seat.Id)).ToArray();
                server._reactionRandom.RestoreState(snapshot.ReactionRngState);
                server._deathLooting.RestorePriorityRng(snapshot.DeathRngState);
                server._participants = owners.Values.ToArray();
                foreach (SavedSeat seat in snapshot.Seats.Where(seat => seat.DeathTurn > 0))
                {
                    if (seat.DeathTurn > snapshot.CompletedTurn)
                        throw new ArgumentException("Death turn is in the future.");
                    server._respawn.RestoreDeath(new PlayerId(seat.Id), seat.DeathTurn);
                }
                var attached = server._deck.Cards.Where(card => card.Zone == CardZone.Equipped &&
                    (card.Definition.Category == CardCategory.ItemEnhancer ||
                        card.Definition.SpecialHandlerId is "hireling" or "cheat_attach_to_item"))
                    .Select(card => card.Id.Value);
                if (snapshot.Links.Select(link => link.Source).Distinct().Count() != snapshot.Links.Count ||
                    !new HashSet<int>(attached).SetEquals(snapshot.Links.Select(link => link.Source)))
                    throw new ArgumentException("Saved attachments are incomplete or duplicated.");
                foreach (SavedLink link in snapshot.Links)
                {
                    switch (link.Kind)
                    {
                        case "hireling": server._hirelings.RestoreLink(link); break;
                        case "cheat": server._cheats.RestoreLink(link); break;
                        case "enhancer": server._enhancers.RestoreLink(link); break;
                        default: throw new ArgumentException("Unknown saved attachment.");
                    }
                }
                var liveTrades = snapshot.Sections.FirstOrDefault(section => section.Key == LiveTradeSnapshotKey);
                if (liveTrades != null)
                {
                    server.ValidateLiveTrades(liveTrades.Payload);
                    server.RestoreLiveTrades(liveTrades.Payload);
                }
                var previousSections = owners.Values.ToDictionary(owner => owner.Key, owner => owner.Capture(), StringComparer.Ordinal);
                var specialState = snapshot.Sections.FirstOrDefault(section => section.Key == CharacterDeathLootingAdapter.SnapshotKey);
                if (specialState != null)
                    server._specialItems.Restore(specialState.Payload);
                try
                {
                    foreach (SavedSection section in externalSections)
                        owners[section.Key].Restore(section.Payload);
                }
                catch
                {
                    foreach (var entry in previousSections)
                        owners[entry.Key].Restore(entry.Value);
                    throw;
                }
                server._movementSubscription = events.Subscribe<CardOwnershipOrZoneChangedEvent>(server.OnCardMovement);
                server.Lobby.Start();
                server._turn.TryAdvanceTurn();
                return server;
            }
            catch
            {
                server.Dispose();
                throw;
            }
        }

        private static string CatalogHash(LoadedCardCatalog catalog) =>
            BitConverter.ToString(catalog.CatalogSha256).Replace("-", "").ToLowerInvariant();
    }
}
