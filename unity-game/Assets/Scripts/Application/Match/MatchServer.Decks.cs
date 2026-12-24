using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        private CardInstanceId? _pendingMapCard;
        public bool IsMapDecisionPending => _pendingMapCard.HasValue;
        public PlayerId? MapDecisionActor => _peek?.Actor;

        /// <summary>The map is committed before any private information is revealed.</summary>
        public bool TryPlayMap(PlayerId requester, CardInstanceId mapId)
        {
            if (_turn == null || !CanControlSeat(requester) || IsAwaitingRespawn(requester) ||
                _turn.ActivePlayer != requester || IsMapDecisionPending || IsOrcCursePending || IsTreasureDrawPending ||
                _turn.Phase is not (TurnPhase.StartOfTurnPrep or TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate) ||
                !_deck.TryGetCard(mapId, out var map) || map.OwnerId != requester || map.Zone != CardZone.InHand ||
                map.Definition.SpecialHandlerId != "find_a_map_peek_reorder_3") return false;
            if (!_deck.TryMove(mapId, CardZone.Resolving, requester)) return false;
            if (!_peek.TryOpen(requester, mapId))
            {
                // A rejected internal preview must not grant a free peek or leave a resolving card stranded.
                _deck.TryMove(mapId, CardZone.InDiscard, null);
                return false;
            }
            _pendingMapCard = mapId;
            ActionNotice = SeatDisplayName(requester) + " Zindan Yolları Haritası ile Kapı destesini inceliyor.";
            return RecordAcceptedAction(requester, true);
        }

        public bool TryConfirmMapOrder(PlayerId requester, IReadOnlyList<CardInstanceId> order)
        {
            if (!IsMapDecisionPending || !CanControlSeat(requester) || MapDecisionActor != requester ||
                !_peek.TryApply(requester, order)) return false;
            return FinishMapDecision(requester);
        }

        public bool TryCancelMapOrder(PlayerId requester)
        {
            if (!IsMapDecisionPending || !CanControlSeat(requester) || !_peek.TryCancel(requester)) return false;
            return FinishMapDecision(requester);
        }

        private bool FinishMapDecision(PlayerId requester)
        {
            var map = _pendingMapCard.Value;
            _pendingMapCard = null;
            _deck.TryMove(map, CardZone.InDiscard, null);
            ActionNotice = SeatDisplayName(requester) + " Harita seçimini tamamladı.";
            return RecordAcceptedAction(requester, true);
        }

        private bool TryStepDeckChoiceBot()
        {
            if (!MapDecisionActor.HasValue || !IsBotControlled(MapDecisionActor.Value)) return false;
            var actor = MapDecisionActor.Value;
            var order = _peek.GetPreview(actor).Select(card => new MatchCardSelection(card.Id)).ToArray();
            // Cancel also closes a stale preview while preserving the current order.
            return TryApplyBotCommand(actor, new MatchCommand(MatchCommandKind.ApplyMapOrder, cards: order)) ||
                TryApplyBotCommand(actor, new MatchCommand(MatchCommandKind.CancelMapOrder));
        }
    }
}
