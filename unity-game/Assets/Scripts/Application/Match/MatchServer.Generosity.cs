using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Core.Character;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        private PendingGenerosityState _pendingGenerosity;
        private int _generosityRevision;
        private int _generosityNonce;
        private bool _generosityPausedCombatClock;
        private bool _generosityPausedReactions;

        public bool IsGenerosityPending => _pendingGenerosity != null;

        internal PendingGenerosityState CreatePendingGenerosityState() => _pendingGenerosity;

        private CardInstance[] GetGenerosityEligibleItems(PlayerId target) =>
            _deck.Cards.Where(c => c.OwnerId == target &&
                    c.Zone is CardZone.Equipped or CardZone.InBackpack &&
                    (c.Definition.Category == CardCategory.Equipment ||
                     (c.Definition.Category == CardCategory.OneShot && c.Definition.GoldValue.HasValue)) &&
                    !HasCursedThingy(c.Id))
                .OrderBy(c => c.Id.Value)
                .ToArray();

        private PlayerId[] OrderedLivingOpponents(PlayerId target)
        {
            if (_seatOrder == null || _seatOrder.Length == 0)
                return _characters.Values.Where(c => c.Id != target && !IsAwaitingRespawn(c.Id))
                    .OrderBy(c => c.Id.Value).Select(c => c.Id).ToArray();
            int idx = Array.IndexOf(_seatOrder, target);
            var list = new List<PlayerId>(_seatOrder.Length);
            for (int i = 1; i < _seatOrder.Length; i++)
            {
                PlayerId opp = _seatOrder[(Math.Max(0, idx) + i) % _seatOrder.Length];
                if (opp != target && _characters.ContainsKey(opp) && !IsAwaitingRespawn(opp))
                    list.Add(opp);
            }
            return list.ToArray();
        }

        private bool TransferGenerosityItem(CardInstanceId cardId, PlayerId fromOwner, PlayerId toOwner)
        {
            if (_deck == null || !_characters.ContainsKey(toOwner) || !_deck.TryGetCard(cardId, out var card) ||
                card.OwnerId != fromOwner || card.Zone is not (CardZone.Equipped or CardZone.InBackpack) ||
                HasCursedThingy(cardId))
                return false;

            if (card.Definition.Category == CardCategory.Equipment)
            {
                bool wasEquipped = card.Zone == CardZone.Equipped && !_hirelings.IsCarried(cardId);
                var formerDefinition = card.Definition;
                bool moved = _deck.TryMove(cardId, CardZone.InBackpack, toOwner, CardZoneChangeReason.Curse);
                if (moved)
                {
                    if (wasEquipped)
                        _equipment.DiscardTransferredBaseOverlays(_characters[fromOwner], formerDefinition, CardZoneChangeReason.Curse);
                    _equipment.Reconcile(_characters[fromOwner]);
                    _equipment.Reconcile(_characters[toOwner]);
                }
                return moved;
            }

            if (card.Definition.Category == CardCategory.OneShot && card.Definition.GoldValue.HasValue)
                return _deck.TryMove(cardId, CardZone.InBackpack, toOwner, CardZoneChangeReason.Curse);

            return false;
        }

        private int ResolveGenerosityHandFallback(PlayerId target, IReadOnlyList<PlayerId> remainingOpponents)
        {
            var rng = new SeededRng(_matchSeed ^ ((ulong)(++_generosityNonce) * 0x9E3779B97F4A7C15UL) ^ (ulong)target.Value);
            var hand = _deck.Cards.Where(c => c.OwnerId == target && c.Zone == CardZone.InHand)
                .OrderBy(c => c.Id.Value).ToList();
            int given = 0;
            foreach (PlayerId opp in remainingOpponents)
            {
                for (int take = 0; take < 2 && hand.Count > 0; take++)
                {
                    int pick = rng.NextInt(hand.Count);
                    CardInstance hc = hand[pick];
                    hand.RemoveAt(pick);
                    if (_deck.TryMove(hc.Id, CardZone.InHand, opp, CardZoneChangeReason.Curse))
                        given++;
                }
            }
            return given;
        }

        private void PauseClocksForGenerosity()
        {
            if (_escapeActive) _escapeRemaining = EscapeRemainingMilliseconds;
            _generosityPausedCombatClock = _turn.Phase == TurnPhase.CombatSubflow && !_combatClockPaused;
            if (_generosityPausedCombatClock)
            {
                _combatElapsedBeforePause += ElapsedTimerMilliseconds(_combatClockStart);
                _combatClockPaused = true;
            }
            _generosityPausedReactions = _reactions != null && !_reactions.IsPaused;
            _reactions?.Pause();
        }

        private void ResumeClocksForGenerosity()
        {
            if (_generosityPausedCombatClock)
            {
                _combatClockStart = TimerTicks;
                _combatClockPaused = false;
            }
            _escapeStarted = TimerTicks;
            if (_generosityPausedReactions) _reactions?.Resume(restartWindow: false);
            _generosityPausedCombatClock = false;
            _generosityPausedReactions = false;
        }

        private bool BeginGenerosityCurse(PlayerId target, string title, string targetName, out string notice)
        {
            var opponents = OrderedLivingOpponents(target);
            if (opponents.Length == 0)
            {
                notice = $"{targetName} üzerinde {title}: Hedef rakip yoktu.";
                return true;
            }

            var eligibleItems = GetGenerosityEligibleItems(target);
            int handCount = _deck.Cards.Count(c => c.OwnerId == target && c.Zone == CardZone.InHand);
            if (eligibleItems.Length == 0 && handCount == 0)
            {
                notice = $"{targetName} üzerinde {title}: Verecek eşyası veya elinde kartı yoktu.";
                return true;
            }
            if (eligibleItems.Length == 0 && opponents.Length == 1)
            {
                int handGiven = ResolveGenerosityHandFallback(target, opponents);
                notice = $"{targetName} üzerinde {title}: Oyunda eşya yoktu; {SeatDisplayName(opponents[0])} elinden {handGiven} rastgele kart çekti.";
                return true;
            }

            PauseClocksForGenerosity();
            _pendingGenerosity = new PendingGenerosityState(target, opponents, ++_generosityRevision, orderConfirmed: false);
            notice = $"{targetName} üzerinde {title}: Önce rakiplerin sırasını belirliyor.";
            return true;
        }

        public bool TryConfirmGenerosityOrder(PlayerId actor, IReadOnlyList<PlayerId> orderedOpponents, int revision)
        {
            var pending = _pendingGenerosity;
            if (pending == null || pending.OrderConfirmed || pending.Target != actor || pending.Revision != revision ||
                !CanControlSeat(actor) || IsAwaitingRespawn(actor) || orderedOpponents == null ||
                orderedOpponents.Count != pending.RemainingOpponents.Count)
                return false;

            var expected = new HashSet<PlayerId>(pending.RemainingOpponents);
            var seen = new HashSet<PlayerId>();
            for (int i = 0; i < orderedOpponents.Count; i++)
            {
                if (!expected.Contains(orderedOpponents[i]) || !seen.Add(orderedOpponents[i]))
                    return false;
            }

            string targetName = SeatDisplayName(actor);
            if (GetGenerosityEligibleItems(actor).Length == 0)
            {
                int handGiven = ResolveGenerosityHandFallback(actor, orderedOpponents);
                _pendingGenerosity = null;
                ResumeClocksForGenerosity();
                ActionNotice = $"{targetName} sırayı belirledi; oyunda eşya olmadığı için rakipler elinden {handGiven} rastgele kart çekti.";
            }
            else
            {
                _pendingGenerosity = new PendingGenerosityState(actor, orderedOpponents, ++_generosityRevision, orderConfirmed: true);
                ActionNotice = $"{targetName} sırayı belirledi; şimdi {SeatDisplayName(orderedOpponents[0])} için eşya seçiyor.";
            }

            RecordAcceptedAction(actor, true);
            _reconnect.RecordAction(actor);
            return true;
        }

        public bool TryResolveGenerosity(PlayerId actor, CardInstanceId itemId, PlayerId recipient, int revision)
        {
            var pending = _pendingGenerosity;
            if (pending == null || !pending.OrderConfirmed || pending.Target != actor || pending.Revision != revision ||
                !CanControlSeat(actor) || IsAwaitingRespawn(actor) ||
                pending.RemainingOpponents.Count == 0 || pending.RemainingOpponents[0] != recipient)
                return false;

            var eligible = GetGenerosityEligibleItems(actor);
            if (!eligible.Any(c => c.Id == itemId))
                return false;

            if (!TransferGenerosityItem(itemId, actor, recipient))
                return false;

            string targetName = SeatDisplayName(actor);
            string recipientName = SeatDisplayName(recipient);
            var nextRemaining = pending.RemainingOpponents.Skip(1).ToArray();

            if (nextRemaining.Length == 0)
            {
                _pendingGenerosity = null;
                ResumeClocksForGenerosity();
                ActionNotice = $"{targetName} Lanet! Cömertlik dağıtımını tamamladı (son eşya: {recipientName}).";
            }
            else if (GetGenerosityEligibleItems(actor).Length == 0)
            {
                int handGiven = ResolveGenerosityHandFallback(actor, nextRemaining);
                _pendingGenerosity = null;
                ResumeClocksForGenerosity();
                ActionNotice = $"{targetName} {recipientName} oyuncusuna eşya verdi; kalan rakipler elinden {handGiven} rastgele kart çekti.";
            }
            else
            {
                _pendingGenerosity = new PendingGenerosityState(actor, nextRemaining, ++_generosityRevision, orderConfirmed: true);
                ActionNotice = $"{targetName} {recipientName} oyuncusuna eşya verdi; sırada {SeatDisplayName(nextRemaining[0])} ({nextRemaining.Length} rakip kaldı).";
            }

            RecordAcceptedAction(actor, true);
            _reconnect.RecordAction(actor);
            return true;
        }

        private bool AdvancePendingGenerosity()
        {
            var pending = _pendingGenerosity;
            if (pending == null || IsReconnectPaused) return false;
            if (!IsBotControlled(pending.Target)) return false;

            if (!pending.OrderConfirmed)
            {
                var sorted = pending.RemainingOpponents
                    .OrderBy(id => _characters.TryGetValue(id, out var ch) ? ch.Level : 1)
                    .ThenBy(id => id.Value)
                    .Select(id => id.Value);
                return TryApplyBotCommand(pending.Target, new MatchCommand(
                    MatchCommandKind.ResolveGenerosity, value: 1, seed: (ulong)pending.Revision,
                    text: string.Join(",", sorted)));
            }

            var eligible = GetGenerosityEligibleItems(pending.Target);
            if (eligible.Length == 0)
            {
                int handGiven = ResolveGenerosityHandFallback(pending.Target, pending.RemainingOpponents);
                string targetName = SeatDisplayName(pending.Target);
                _pendingGenerosity = null;
                ResumeClocksForGenerosity();
                ActionNotice = $"{targetName} üzerinde Lanet! Cömertlik: kalan rakipler elinden {handGiven} rastgele kart çekti.";
                return true;
            }

            CardInstance pickItem = eligible
                .OrderBy(c => c.Definition.GoldValue ?? 0)
                .ThenBy(c => c.Definition.Bonus?.BaseBonus ?? 0)
                .ThenBy(c => c.Id.Value)
                .First();
            PlayerId pickOpp = pending.RemainingOpponents[0];

            return TryApplyBotCommand(pending.Target, new MatchCommand(
                MatchCommandKind.ResolveGenerosity, pickItem.Id, target: pickOpp, value: 0, seed: (ulong)pending.Revision));
        }
    }
}
