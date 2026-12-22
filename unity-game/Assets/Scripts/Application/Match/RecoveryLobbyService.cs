using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    /// <summary>Chooses the latest authentic turn and waits for every human seat to be ready.</summary>
    public sealed class RecoveryLobbyService
    {
        private readonly ISaveSnapshotCodec _codec;
        private readonly ISaveRepository _repository;
        private readonly HashSet<PlayerId> _ready = new HashSet<PlayerId>();
        public MatchSnapshot Selected { get; private set; }

        public RecoveryLobbyService(ISaveSnapshotCodec codec, ISaveRepository repository)
        {
            _codec = codec ?? throw new ArgumentNullException(nameof(codec));
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        }

        public bool SelectLatest(Guid match)
        {
            Selected = null;
            _ready.Clear();
            foreach (SaveHeaderMetadata candidate in _repository.ListMatchesAndTurns()
                .Where(header => header.MatchId == match).OrderByDescending(header => header.TurnNumber))
            {
                try
                {
                    byte[] envelope = _repository.ReadEnvelope(match.ToString("N"), candidate.TurnNumber);
                    if (!_codec.TryVerifyHeader(envelope, out SaveHeaderMetadata header) || header.MatchId != match ||
                        header.TurnNumber != candidate.TurnNumber)
                        continue;
                    Selected = _codec.Unseal(envelope);
                    return true;
                }
                catch (IOException) { }
                catch (CryptographicException) { }
                catch (ArgumentException) { }
            }
            return false;
        }

        public bool SetReady(PlayerId seat, bool ready)
        {
            if (Selected == null || !Selected.Seats.Any(saved => saved.Id == seat.Value && !saved.IsBot))
                return false;
            if (ready)
                _ready.Add(seat);
            else
                _ready.Remove(seat);
            return true;
        }

        public bool CanResume => Selected != null && Selected.Seats.Where(seat => !seat.IsBot)
            .All(seat => _ready.Contains(new PlayerId(seat.Id)));

        public MatchServer Resume(PlayerId host, ICardCatalogLoader catalog, IServerClock calendar,
            IMonotonicClock clock, IDomainEventBus events, IEnumerable<IMatchSnapshotParticipant> participants = null)
        {
            if (!CanResume)
                throw new InvalidOperationException("Every human recovery seat must be ready.");
            MatchServer server = MatchServer.RestoreSnapshot(Selected, host, catalog, calendar, clock, events, participants);
            Selected = null;
            _ready.Clear();
            return server;
        }
    }
}
