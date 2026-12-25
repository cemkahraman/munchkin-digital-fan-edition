using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Turn
{
    /// <summary>Server snapshot of an eligible match seat and its level.</summary>
    public readonly struct DeathLootSeat
    {
        public DeathLootSeat(PlayerId player, int level)
        {
            Player = player;
            Level = level;
        }

        public PlayerId Player { get; }
        public int Level { get; }
    }

    /// <summary>Death of a player with the originating monster's loot rule already resolved.</summary>
    public readonly struct DeathLootCasualty
    {
        public DeathLootCasualty(PlayerId player, bool noCorpseLooting = false)
        {
            Player = player;
            NoCorpseLooting = noCorpseLooting;
        }

        public PlayerId Player { get; }
        public bool NoCorpseLooting { get; }
    }

    /// <summary>Runs each corpse through the ordered, one-pick-per-survivor loot process.</summary>
    public sealed class DeathLootingResolver
    {
        private readonly CardDeckEngine _deck;
        private readonly IDomainEventBus _events;
        private readonly TurnStateMachine _turn;
        private readonly PlayerRespawnService _respawn;
        private readonly SeededRng _priorityRng;
        private readonly Action<PlayerId> _prepareGear;
        private readonly Queue<DeathLootCasualty> _pending = new Queue<DeathLootCasualty>();
        private readonly List<CardInstanceId> _pool = new List<CardInstanceId>();
        private readonly List<PlayerId> _order = new List<PlayerId>();
        private int _pickerIndex;
        private bool _activePlayerDied;
        private bool _running;
        private bool _applying;

        public DeathLootingResolver(CardDeckEngine deck, IDomainEventBus events, TurnStateMachine turn,
            PlayerRespawnService respawn, ulong matchSeed, Action<PlayerId> prepareGear = null)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _turn = turn ?? throw new ArgumentNullException(nameof(turn));
            _respawn = respawn ?? throw new ArgumentNullException(nameof(respawn));
            _priorityRng = new SeededRng(matchSeed ^ 0x44454154484C4F4FUL);
            _prepareGear = prepareGear;
            LootPool = _pool.AsReadOnly();
            LootOrder = _order.AsReadOnly();
        }

        public PlayerId? CurrentVictim { get; private set; }
        public PlayerId? CurrentPicker => CurrentVictim.HasValue && _pickerIndex < _order.Count
            ? _order[_pickerIndex] : (PlayerId?)null;
        public IReadOnlyList<CardInstanceId> LootPool { get; }
        public IReadOnlyList<PlayerId> LootOrder { get; }

        public ulong PriorityRngState => _priorityRng.State;
        public void RestorePriorityRng(ulong state) => _priorityRng.RestoreState(state);

        /// <summary>Opens loot for simultaneous combat deaths. The active player's corpse comes first.</summary>
        public bool TryBegin(IReadOnlyList<DeathLootCasualty> casualties, IReadOnlyList<DeathLootSeat> seats)
        {
            if (_running || casualties == null || casualties.Count == 0 || seats == null ||
                _turn.Phase != TurnPhase.CombatSubflow)
                return false;

            var eligibleSeats = new HashSet<PlayerId>(seats.Select(seat => seat.Player));
            var victims = new HashSet<PlayerId>();
            foreach (DeathLootCasualty casualty in casualties)
            {
                if (!eligibleSeats.Contains(casualty.Player) || _respawn.IsDead(casualty.Player) ||
                    !victims.Add(casualty.Player))
                    return false;
            }

            _running = true;
            _applying = true;
            try
            {
                _activePlayerDied = victims.Contains(_turn.ActivePlayer);
                DeathLootCasualty[] ordered = casualties.OrderByDescending(item => item.Player == _turn.ActivePlayer).ToArray();
                foreach (DeathLootCasualty casualty in ordered)
                {
                    _respawn.TryRecordDeath(casualty.Player, _turn.TurnNumber);
                    _pending.Enqueue(casualty);
                }

                BuildPickerOrder(seats);
                if (ordered.Any(casualty => !casualty.NoCorpseLooting))
                    _turn.TryBeginDeathLooting();

                foreach (DeathLootCasualty casualty in ordered)
                    _events.Publish(new PlayerDiedEvent(casualty.Player, casualty.NoCorpseLooting));

                OpenNextPool();
                return true;
            }
            finally
            {
                _applying = false;
            }
        }

        /// <summary>Transfers one card to the currently entitled survivor.</summary>
        public bool TryTake(PlayerId picker, CardInstanceId card)
        {
            if (_applying || CurrentPicker != picker || !_pool.Contains(card))
                return false;

            _applying = true;
            try
            {
                if (!_deck.TryMove(card, CardZone.InHand, picker, CardZoneChangeReason.DeathLooting))
                    return false;

                _pool.Remove(card);
                _pickerIndex++;
                if (_pool.Count == 0 || _pickerIndex == _order.Count)
                {
                    DiscardPool(CardZoneChangeReason.DeathLooting);
                    OpenNextPool();
                }
                return true;
            }
            finally
            {
                _applying = false;
            }
        }

        private void BuildPickerOrder(IReadOnlyList<DeathLootSeat> seats)
        {
            _order.Clear();
            foreach (var group in seats.Where(seat => !_respawn.IsDead(seat.Player))
                         .GroupBy(seat => seat.Level).OrderByDescending(group => group.Key))
            {
                PlayerId[] tied = group.Select(seat => seat.Player).Distinct()
                    .OrderBy(player => player.Value).ToArray();
                for (int i = tied.Length - 1; i > 0; i--)
                {
                    int j = _priorityRng.NextInt(i + 1);
                    (tied[i], tied[j]) = (tied[j], tied[i]);
                }
                _order.AddRange(tied);
            }
        }

        private void OpenNextPool()
        {
            CurrentVictim = null;
            while (_pending.Count != 0)
            {
                DeathLootCasualty casualty = _pending.Dequeue();
                _prepareGear?.Invoke(casualty.Player);
                foreach (CardInstance card in _deck.Cards)
                {
                    if (IsLoot(card, casualty.Player))
                        _pool.Add(card.Id);
                }

                if (!casualty.NoCorpseLooting && _pool.Count != 0 && _order.Count != 0)
                {
                    // Reveal lootable corpse cards to the entire table so survivors can see and pick them.
                    var revealed = new List<CardInstanceId>(_pool.Count);
                    foreach (CardInstanceId id in _pool)
                    {
                        if (_deck.TryMove(id, CardZone.RevealedOnTable, null, CardZoneChangeReason.DeathLooting))
                            revealed.Add(id);
                    }
                    _pool.Clear();
                    _pool.AddRange(revealed);
                    if (_pool.Count != 0)
                    {
                        CurrentVictim = casualty.Player;
                        _pickerIndex = 0;
                        return;
                    }
                }

                DiscardPool(casualty.NoCorpseLooting
                    ? CardZoneChangeReason.NoCorpseLootingDeath : CardZoneChangeReason.DeathLooting);
            }

            _running = false;
            _turn.TryFinishDeathLooting(_activePlayerDied);
        }

        private void DiscardPool(CardZoneChangeReason reason)
        {
            foreach (CardInstanceId id in _pool)
                _deck.TryMove(id, CardZone.InDiscard, null, reason);
            _pool.Clear();
        }

        private static bool IsLoot(CardInstance card, PlayerId victim)
        {
            if (card.OwnerId != victim || card.Zone is not (CardZone.InHand or CardZone.Equipped or CardZone.InBackpack))
                return false;
            return card.Zone != CardZone.Equipped ||
                (card.Definition.Category is not (CardCategory.Race or CardCategory.Class) &&
                    card.Definition.SpecialHandlerId != "half_breed" &&
                    card.Definition.SpecialHandlerId != "super_munchkin");
        }
    }
}
