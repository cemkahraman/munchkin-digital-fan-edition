using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Munchkin.Core.Character;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        public const int MaxTradeOfferCards = 24;
        private const int MaxPendingTradeCards = 96;
        private readonly List<LiveTrade> _liveTrades = new List<LiveTrade>();
        private int _nextTradeSession;
        private long _nextTradeAgreement;
        private long _nextTradeDelivery;
        private readonly List<LiveDelivery> _liveDeliveries = new List<LiveDelivery>();

        private sealed class LiveTrade
        {
            public int Id, Revision = 1;
            public PlayerId From, To;
            public CardInstanceId[] FromCards = Array.Empty<CardInstanceId>(), ToCards = Array.Empty<CardInstanceId>();
            public bool FromConfirmed, ToConfirmed;
            public string Notice = "Kartlarını seçip teklifini gönder. İki taraf aynı teklifi onaylamalı.";
        }

        private sealed class LiveDelivery
        {
            public long Id, AgreementId;
            public PlayerId From, To;
            public VisibleCard Card;
            public TradeDeliveryStatus Status;
            public int CreatedTurn;
            public string Notice = "Kendi turunda, Kapı çekmeden önce teslim edilecek.";
        }

        private bool IsTradeWindow => _turn != null && !IsReconnectPaused &&
            _turn.Phase is TurnPhase.StartOfTurnPrep or TurnPhase.KickOpenTheDoor or
                TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate or
                TurnPhase.Charity or TurnPhase.TurnEndAutosave;

        private bool IsBlockedByPostCombatHandLimit(PlayerId player) =>
            _turn != null && _characters != null && _characters.ContainsKey(player) &&
            _turn.ActivePlayer == player &&
            (_turn.Phase == TurnPhase.Charity ||
             (_turn.Phase == TurnPhase.PostActionAndTradeGate &&
              Munchkin.Core.Turn.CharityPhaseResolver.CountExcess(_deck.Cards, player, _characters[player].IsDwarf) > 0));

        private LiveTrade FindTradeFor(PlayerId actor) =>
            _liveTrades.FirstOrDefault(t => t.From == actor || t.To == actor);

        private bool IsTradeParticipant(PlayerId actor) => FindTradeFor(actor) != null;

        private bool IsPromisedTradeCard(CardInstanceId id) => _liveDeliveries.Any(delivery =>
            delivery.Status == TradeDeliveryStatus.Pending && delivery.Card.Id == id);

        private bool IsLiveTradeable(CardInstanceId id, PlayerId owner, bool checkPromises = true)
        {
            if (_deck == null || !_deck.TryGetCard(id, out var card) || card.OwnerId != owner ||
                (checkPromises && IsPromisedTradeCard(id))) return false;
            if (card.Zone == CardZone.InHand) return true;
            if (card.Zone is not (CardZone.Equipped or CardZone.InBackpack) || HasCursedThingy(id)) return false;
            if (card.Definition.Category == CardCategory.Equipment) return true;
            // Attached identity/cheat/enhancer cards cannot be detached and gifted as independent cards.
            return card.Definition.SpecialHandlerId == "hireling" || card.Definition.CardId == "base_really_impressive_title";
        }

        public bool TryBeginTrade(PlayerId actor, PlayerId target)
        {
            if (!IsTradeWindow || actor == target || !CanControlSeat(actor) ||
                !CanControlSeat(target) || IsAwaitingRespawn(actor) || IsAwaitingRespawn(target)) return false;
            if (IsBlockedByPostCombatHandLimit(actor) || IsBlockedByPostCombatHandLimit(target))
            {
                ActionNotice = "Önce elindeki fazla kartları bağışlamalısın (5 / Cüce 6 kart sınırı).";
                return false;
            }
            if (IsTradeParticipant(actor) || IsTradeParticipant(target))
            {
                ActionNotice = "Seçilen oyunculardan biri şu anda başka bir takas görüşmesinde.";
                return false;
            }
            _liveTrades.Add(new LiveTrade { Id = checked(++_nextTradeSession), From = actor, To = target });
            ActionNotice = $"{SeatDisplayName(actor)}, {SeatDisplayName(target)} ile takas görüşmesi açtı.";
            return RecordAcceptedAction(actor, true);
        }

        public bool TryUpdateTradeOffer(PlayerId actor, int revision, IReadOnlyList<CardInstanceId> cards)
        {
            var trade = FindTradeFor(actor);
            if (!IsTradeWindow || trade == null || !CanControlSeat(actor) ||
                revision != trade.Revision || cards == null || cards.Count > MaxTradeOfferCards ||
                cards.Distinct().Count() != cards.Count || cards.Any(id => !IsLiveTradeable(id, actor)) ||
                !IsCompatibleTradeBundle(actor, cards)) return false;
            if (actor == trade.From) trade.FromCards = cards.ToArray();
            else trade.ToCards = cards.ToArray();
            trade.Revision = checked(trade.Revision + 1);
            trade.FromConfirmed = trade.ToConfirmed = false;
            trade.Notice = "Teklif değişti. Her iki tarafın yeni teklifi onaylaması gerekiyor.";
            return RecordAcceptedAction(actor, true);
        }

        private bool IsCompatibleTradeBundle(PlayerId owner, IReadOnlyList<CardInstanceId> cards)
        {
            var selected = cards.Select(id => { _deck.TryGetCard(id, out var card); return card; }).ToArray();
            if (_hirelings.TryGetCarriedItem(owner, out var carried) && cards.Contains(carried) &&
                selected.Any(c => c.Zone == CardZone.Equipped && c.Definition.SpecialHandlerId == "hireling"))
                return false;
            foreach (var overlay in selected.Where(c => c.Zone == CardZone.Equipped &&
                         c.Definition.OverlaySlot != CardOverlaySlot.None))
            {
                CardSlot slot = overlay.Definition.OverlaySlot == CardOverlaySlot.OverHead ? CardSlot.Head : CardSlot.Armor;
                if (selected.Any(c => c.Id != overlay.Id && c.Zone == CardZone.Equipped &&
                    c.Definition.Slot == slot && c.Definition.OverlaySlot == CardOverlaySlot.None))
                    return false;
            }
            return true;
        }

        public bool TryConfirmTrade(PlayerId actor, int revision)
        {
            var trade = FindTradeFor(actor);
            if (!IsTradeWindow || trade == null || !CanControlSeat(actor) ||
                revision != trade.Revision || IsAwaitingRespawn(trade.From) || IsAwaitingRespawn(trade.To) ||
                IsBlockedByPostCombatHandLimit(trade.From) || IsBlockedByPostCombatHandLimit(trade.To) ||
                trade.FromCards.Length + trade.ToCards.Length == 0 ||
                trade.FromCards.Any(id => !IsLiveTradeable(id, trade.From)) ||
                trade.ToCards.Any(id => !IsLiveTradeable(id, trade.To)) ||
                !IsCompatibleTradeBundle(trade.From, trade.FromCards) ||
                !IsCompatibleTradeBundle(trade.To, trade.ToCards)) return false;
            if (actor == trade.From) trade.FromConfirmed = true;
            else trade.ToConfirmed = true;
            if (!trade.FromConfirmed || !trade.ToConfirmed)
            {
                trade.Notice = "Bir taraf onayladı; diğer tarafın aynı teklifi onaylaması bekleniyor.";
                return RecordAcceptedAction(actor, true);
            }
            int count = trade.FromCards.Length + trade.ToCards.Length;
            if (_liveDeliveries.Count(d => d.Status == TradeDeliveryStatus.Pending) + count > MaxPendingTradeCards)
            {
                trade.FromConfirmed = trade.ToConfirmed = false;
                trade.Notice = "Bekleyen teslim sayısı dolu. Önce mevcut teslimler tamamlanmalı.";
                return false;
            }
            long agreement = checked(++_nextTradeAgreement);
            AddAgreedDeliveries(agreement, trade.From, trade.To, trade.FromCards);
            AddAgreedDeliveries(agreement, trade.To, trade.From, trade.ToCards);
            _liveTrades.Remove(trade);
            if (_pendingTrade != null && (_pendingTrade.From == trade.From || _pendingTrade.To == trade.From))
                _pendingTrade = null;
            ActionNotice = "Takas anlaşması onaylandı. Her oyuncu kartlarını kendi turunda teslim eder.";
            ProcessTradeDeliveries(_turn.ActivePlayer);
            TrimTradeReceipts();
            return RecordAcceptedAction(actor, true);
        }

        private void AddAgreedDeliveries(long agreement, PlayerId from, PlayerId to, IEnumerable<CardInstanceId> cards)
        {
            foreach (var id in cards)
            {
                _deck.TryGetCard(id, out var card);
                _liveDeliveries.Add(new LiveDelivery { Id = checked(++_nextTradeDelivery), AgreementId = agreement,
                    From = from, To = to, Card = SnapshotTradeCard(card), CreatedTurn = CurrentTurnNumber });
            }
        }

        public bool TryRejectTrade(PlayerId actor, int revision)
        {
            var trade = FindTradeFor(actor);
            if (!IsTradeWindow || trade == null || !CanControlSeat(actor) || revision != trade.Revision) return false;
            trade.FromConfirmed = trade.ToConfirmed = false;
            trade.FromCards = trade.ToCards = Array.Empty<CardInstanceId>();
            trade.Revision = checked(trade.Revision + 1);
            trade.Notice = "Teklif reddedildi. Ekran açık; yeni kartlar seçerek görüşmeye devam edebilirsiniz.";
            return RecordAcceptedAction(actor, true);
        }

        public bool TryCancelTrade(PlayerId actor)
        {
            var trade = FindTradeFor(actor);
            if (trade == null || !CanControlSeat(actor)) return false;
            _liveTrades.Remove(trade);
            if (_pendingTrade != null && (_pendingTrade.From == trade.From || _pendingTrade.To == trade.From))
                _pendingTrade = null;
            ActionNotice = "Takas görüşmesi kapatıldı. Onaylanmış teslimler bundan etkilenmez.";
            return RecordAcceptedAction(actor, true);
        }

        internal void OnTradePhaseChanged(TurnPhase phase)
        {
            if (phase is TurnPhase.CombatSubflow or TurnPhase.DeathLooting or TurnPhase.MatchWon)
            {
                _liveTrades.Clear();
                _pendingTrade = null;
            }
            else if (phase == TurnPhase.Charity && _turn != null)
            {
                PlayerId active = _turn.ActivePlayer;
                _liveTrades.RemoveAll(t => t.From == active || t.To == active);
                if (_pendingTrade != null && (_pendingTrade.From == active || _pendingTrade.To == active))
                    _pendingTrade = null;
            }
        }

        internal void CancelTradeOnDisconnect(PlayerId player)
        {
            _liveTrades.RemoveAll(t => t.From == player || t.To == player);
            if (_pendingTrade != null && (_pendingTrade.From == player || _pendingTrade.To == player))
                _pendingTrade = null;
        }

        internal TradeSessionState CreateTradeSessionState(PlayerId recipient)
        {
            if (_liveTrades.Count == 0) return null;
            if (!IsTradeWindow) { _liveTrades.Clear(); _pendingTrade = null; return null; }
            var trade = FindTradeFor(recipient);
            if (trade == null) return null;
            // Lost/played offer cards revoke approval immediately, before a recipient can accept stale contents.
            var from = trade.FromCards.Where(id => IsLiveTradeable(id, trade.From)).ToArray();
            var to = trade.ToCards.Where(id => IsLiveTradeable(id, trade.To)).ToArray();
            if (from.Length != trade.FromCards.Length || to.Length != trade.ToCards.Length)
            {
                trade.FromCards = from; trade.ToCards = to;
                trade.FromConfirmed = trade.ToConfirmed = false;
                trade.Revision = checked(trade.Revision + 1);
                trade.Notice = "Bir teklif kartı değişti veya kayboldu. Teklif yeniden onaylanmalı.";
            }
            return new TradeSessionState(trade.Id, trade.Revision, trade.From, trade.To,
                from.Select(TradeCardById), to.Select(TradeCardById), trade.FromConfirmed, trade.ToConfirmed, trade.Notice);
        }

        internal IReadOnlyList<TradeDeliveryState> CreateTradeDeliveries(PlayerId recipient) =>
            _liveDeliveries.Where(d => (d.From == recipient || d.To == recipient) && d.Status == TradeDeliveryStatus.Pending)
            .Concat(_liveDeliveries.Where(d => (d.From == recipient || d.To == recipient) && d.Status != TradeDeliveryStatus.Pending).TakeLast(16))
            .OrderBy(d => d.Id).Select(d => new TradeDeliveryState(d.Id, d.AgreementId, d.From, d.To,
                d.Card, d.Status, d.CreatedTurn, d.Notice)).ToArray();

        public bool ProcessTradeDeliveries(PlayerId player)
        {
            if (!IsTradeWindow || _turn.ActivePlayer != player) return false;
            bool changed = false;
            foreach (var delivery in _liveDeliveries.Where(d => d.From == player && d.Status == TradeDeliveryStatus.Pending).ToArray())
            {
                changed = true;
                // Settle before publishing card events, so re-entrant movement cannot apply the same promise twice.
                delivery.Status = TradeDeliveryStatus.Delivered;
                bool valid = !IsAwaitingRespawn(delivery.From) && !IsAwaitingRespawn(delivery.To) &&
                    IsLiveTradeable(delivery.Card.Id, delivery.From, checkPromises: false);
                bool moved = valid && DeliverTradeCard(delivery.Card.Id, delivery.From, delivery.To);
                delivery.Status = moved ? TradeDeliveryStatus.Delivered : TradeDeliveryStatus.Failed;
                delivery.Notice = moved ? "Teslim edildi." : "Kart kayboldu, değişti veya artık verilemiyor; teslim edilemedi.";
            }
            return changed;
        }

        private bool DeliverTradeCard(CardInstanceId id, PlayerId from, PlayerId to)
        {
            if (!_deck.TryGetCard(id, out var card) || card.OwnerId != from || !_characters.ContainsKey(to)) return false;
            if (card.Zone == CardZone.InHand || card.Definition.Category != CardCategory.Equipment)
                return _deck.TryMove(id, CardZone.InHand, to, CardZoneChangeReason.TradeDelivery);
            return TransferTableItemToBackpack(id, from, to, CardZoneChangeReason.TradeDelivery);
        }

        internal void InvalidateTradeDelivery(CardInstanceId id, string reason)
        {
            foreach (var delivery in _liveDeliveries.Where(d => d.Card.Id == id && d.Status == TradeDeliveryStatus.Pending))
            {
                delivery.Status = TradeDeliveryStatus.Failed;
                delivery.Notice = reason ?? "Teslim edilecek kart kayboldu veya değişti.";
            }
        }

        internal void OnTradeCardMovement(in CardOwnershipOrZoneChangedEvent change)
        {
            var movedCard = change.CardId;
            foreach (var delivery in _liveDeliveries.Where(d => d.Card.Id == movedCard && d.Status == TradeDeliveryStatus.Pending))
            {
                if (change.NewOwnerId != delivery.From ||
                    change.Reason is CardZoneChangeReason.Stolen or CardZoneChangeReason.Curse or CardZoneChangeReason.Sold or
                        CardZoneChangeReason.DeathLooting or CardZoneChangeReason.NoCorpseLootingDeath or CardZoneChangeReason.BadStuff ||
                    !IsLiveTradeable(change.CardId, delivery.From, checkPromises: false))
                {
                    delivery.Status = TradeDeliveryStatus.Failed;
                    delivery.Notice = "Teslimden önce kart çalındı, kayboldu veya geçersiz hale geldi.";
                }
            }
        }

        private void TrimTradeReceipts()
        {
            var keep = new HashSet<long>(_liveDeliveries.Where(d => d.Status != TradeDeliveryStatus.Pending).TakeLast(64).Select(d => d.Id));
            _liveDeliveries.RemoveAll(d => d.Status != TradeDeliveryStatus.Pending && !keep.Contains(d.Id));
        }

        private VisibleCard SnapshotTradeCard(CardInstance card) => new VisibleCard(card.Id, card.Definition.CardId,
            card.OwnerId, card.Zone, card.DeckType, HasCursedThingy(card.Id), _cheats.IsCheated(card.Id), _hirelings.IsCarried(card.Id));
        private VisibleCard TradeCardById(CardInstanceId id) { _deck.TryGetCard(id, out var card); return SnapshotTradeCard(card); }

        public bool TryStepTradeBot()
        {
            if (!IsTradeWindow || _liveTrades.Count == 0) return false;
            foreach (var trade in _liveTrades.ToArray())
            {
                foreach (var id in new[] { trade.From, trade.To })
                {
                    if (GetSeatControl(id) is not (SeatControl.PermanentBot or SeatControl.TempBotControlled)) continue;
                    bool confirmed = id == trade.From ? trade.FromConfirmed : trade.ToConfirmed;
                    if (confirmed) continue;
                    var gives = id == trade.From ? trade.FromCards : trade.ToCards;
                    var receives = id == trade.From ? trade.ToCards : trade.FromCards;
                    // A bot never reveals its whole hand. It may accept a gift or a non-losing selected offer.
                    int Score(CardInstanceId cardId)
                    {
                        if (!_deck.TryGetCard(cardId, out var card)) return 0;
                        int face = card.Definition.GoldValue ?? (card.Definition.Category == CardCategory.GoUpLevel ? 300 : 100);
                        return Math.Max(1, face + card.Definition.Bonus.BaseBonus * 100);
                    }
                    if (receives.Length == 0) continue;
                    int receiveScore = receives.Sum(Score);
                    if (gives.Length == 0)
                    {
                        var candidate = _deck.Cards.Where(card => IsLiveTradeable(card.Id, id) &&
                                !_hirelings.IsCarried(card.Id) && !_cheats.IsCheated(card.Id) && Score(card.Id) <= receiveScore)
                            .OrderBy(card => card.Zone == CardZone.Equipped ? 1 : 0)
                            .ThenByDescending(card => Score(card.Id)).FirstOrDefault();
                        if (candidate != null)
                            return TryApplyBotCommand(id, new MatchCommand(MatchCommandKind.UpdateTradeOffer, value: trade.Revision,
                                cards: new[] { new MatchCardSelection(candidate.Id) }));
                    }
                    if (receiveScore < gives.Sum(Score)) return TryApplyBotCommand(id, new MatchCommand(MatchCommandKind.RejectTrade, value: trade.Revision));
                    return TryApplyBotCommand(id, new MatchCommand(MatchCommandKind.ConfirmTrade, value: trade.Revision));
                }
            }
            return false;
        }

        // Legacy single-card commands remain understood by old in-process callers; the normal UI uses the revisioned session.
        private bool IsTradeableTableItem(CardInstanceId id, PlayerId expectedOwner) => IsLiveTradeable(id, expectedOwner);
        private bool TryProposeTrade(PlayerId from, PlayerId to, CardInstanceId offeredCard, CardInstanceId requestedCard)
        {
            if (offeredCard.Value == 0 && requestedCard.Value == 0) return false;
            if ((offeredCard.Value != 0 && !IsLiveTradeable(offeredCard, from)) ||
                (requestedCard.Value != 0 && (!_deck.TryGetCard(requestedCard, out var requested) ||
                    requested.Zone is not (CardZone.Equipped or CardZone.InBackpack) ||
                    !IsLiveTradeable(requestedCard, to))) || !TryBeginTrade(from, to)) return false;
            var trade = FindTradeFor(from);
            trade.FromCards = offeredCard.Value == 0 ? Array.Empty<CardInstanceId>() : new[] { offeredCard };
            trade.ToCards = requestedCard.Value == 0 ? Array.Empty<CardInstanceId>() : new[] { requestedCard };
            trade.FromConfirmed = true;
            _pendingTrade = new PendingTradeOffer(from, to, offeredCard, requestedCard);
            return true;
        }

        private bool TryRespondTrade(PlayerId responder, bool accept)
        {
            var trade = FindTradeFor(responder);
            if (trade == null) return false;
            return accept ? TryConfirmTrade(responder, trade.Revision) : TryCancelTrade(responder);
        }

        private bool TransferTableItemToBackpack(CardInstanceId cardId, PlayerId fromOwner, PlayerId toOwner, CardZoneChangeReason reason)
        {
            if (_deck == null || !_characters.ContainsKey(toOwner) || !_deck.TryGetCard(cardId, out var card) ||
                card.OwnerId != fromOwner || card.Zone is not (CardZone.Equipped or CardZone.InBackpack) ||
                card.Definition.Category != CardCategory.Equipment) return false;
            if (reason != CardZoneChangeReason.Stolen && HasCursedThingy(cardId)) return false;
            if (reason != CardZoneChangeReason.Stolen && card.Zone == CardZone.Equipped &&
                !_cheats.IsCheated(cardId) && !_hirelings.IsCarried(cardId))
            {
                var context = new CharacterActionContext(_turn.ActivePlayer, _turn.Phase);
                if (!_equipment.TryRemoveEquipped(_characters[fromOwner], cardId, in context, forced: false)) return false;
            }
            bool wasEquipped = card.Zone == CardZone.Equipped && !_hirelings.IsCarried(cardId);
            var formerDefinition = card.Definition;
            bool moved = _deck.TryMove(cardId, CardZone.InBackpack, toOwner, reason);
            if (moved)
            {
                if (wasEquipped)
                    _equipment.DiscardTransferredBaseOverlays(_characters[fromOwner], formerDefinition, reason);
                _equipment.Reconcile(_characters[fromOwner]);
                _equipment.Reconcile(_characters[toOwner]);
            }
            return moved;
        }

        internal string CaptureLiveTrades()
        {
            TrimTradeReceipts();
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(2); writer.Write(_nextTradeSession); writer.Write(_nextTradeAgreement); writer.Write(_nextTradeDelivery);
            writer.Write(_liveDeliveries.Count);
            foreach (var d in _liveDeliveries)
            {
                writer.Write(d.Id); writer.Write(d.AgreementId); writer.Write(d.From.Value); writer.Write(d.To.Value);
                writer.Write(d.Card.Id.Value); writer.Write(d.Card.CardId); writer.Write((byte)d.Card.Zone); writer.Write((byte)d.Card.DeckType);
                writer.Write((byte)((d.Card.Cursed ? 1 : 0) | (d.Card.Cheated ? 2 : 0) | (d.Card.HirelingCarried ? 4 : 0)));
                writer.Write((byte)d.Status); writer.Write(d.CreatedTurn); writer.Write(d.Notice);
            }
            writer.Flush(); return Convert.ToBase64String(stream.ToArray());
        }

        internal void ValidateLiveTrades(string payload) => ReadLiveTrades(payload, apply: false);
        internal void RestoreLiveTrades(string payload) => ReadLiveTrades(payload, apply: true);
        private void ReadLiveTrades(string payload, bool apply)
        {
            try { ReadLiveTradePayload(payload, apply); }
            catch (IOException error) { throw new ArgumentException("Truncated or invalid trade receipt snapshot.", error); }
        }

        private void ReadLiveTradePayload(string payload, bool apply)
        {
            if (payload == null || payload.Length > 180000) throw new ArgumentException("Invalid trade receipt snapshot.");
            byte[] bytes;
            try { bytes = Convert.FromBase64String(payload); }
            catch (FormatException error) { throw new ArgumentException("Invalid trade receipt snapshot.", error); }
            if (bytes.Length > 131072) throw new ArgumentException("Invalid trade receipt snapshot.");
            using var stream = new MemoryStream(bytes);
            using var reader = new BinaryReader(stream);
            if (reader.ReadInt32() != 2) throw new ArgumentException("Unsupported trade receipt snapshot.");
            int session = reader.ReadInt32(); long agreement = reader.ReadInt64(), next = reader.ReadInt64();
            int count = reader.ReadInt32();
            if (session < 0 || agreement < 0 || next < 0 || count < 0 || count > MaxPendingTradeCards + 64)
                throw new ArgumentException("Invalid trade counters.");
            var entries = new List<LiveDelivery>(); var ids = new HashSet<long>(); var pending = new HashSet<CardInstanceId>();
            for (int i = 0; i < count; i++)
            {
                long id = reader.ReadInt64(), deal = reader.ReadInt64();
                var from = new PlayerId(reader.ReadInt32()); var to = new PlayerId(reader.ReadInt32());
                var cardId = new CardInstanceId(reader.ReadInt32()); string definition = reader.ReadString();
                var zone = (CardZone)reader.ReadByte(); var deck = (CardDeckType)reader.ReadByte();
                byte flags = reader.ReadByte();
                var status = (TradeDeliveryStatus)reader.ReadByte(); int turn = reader.ReadInt32(); string notice = reader.ReadString();
                if (id <= 0 || id > next || deal <= 0 || deal > agreement || !ids.Add(id) || from == to ||
                    !_characters.ContainsKey(from) || !_characters.ContainsKey(to) || turn < 1 || notice.Length > 512 || definition.Length > 128 ||
                    flags > 7 || !Enum.IsDefined(typeof(TradeDeliveryStatus), status) || !Enum.IsDefined(typeof(CardDeckType), deck) ||
                    zone is not (CardZone.InHand or CardZone.Equipped or CardZone.InBackpack) ||
                    !_deck.TryGetCard(cardId, out _) || (status == TradeDeliveryStatus.Pending && !pending.Add(cardId)))
                    throw new ArgumentException("Invalid trade receipt.");
                entries.Add(new LiveDelivery { Id = id, AgreementId = deal, From = from, To = to,
                    Card = new VisibleCard(cardId, definition, from, zone, deck, (flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0), Status = status, CreatedTurn = turn, Notice = notice });
            }
            if (stream.Position != stream.Length || pending.Count > MaxPendingTradeCards) throw new ArgumentException("Invalid trade snapshot tail.");
            if (!apply) return;
            _nextTradeSession = session; _nextTradeAgreement = agreement; _nextTradeDelivery = next;
            _liveTrades.Clear(); _pendingTrade = null; _liveDeliveries.Clear(); _liveDeliveries.AddRange(entries);
        }
    }
}
