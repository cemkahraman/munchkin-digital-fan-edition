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
        private CharacterEquipmentService _equipment;
        private CharacterIdentityService _identity;
        private ItemEnhancerTracker _enhancers;
        private TotalGearBonusCalculator _gearBonus;
        private long _combatClockStart;
        private double _combatElapsedBeforePause;
        private bool _combatClockPaused;
        private CursedThingyService _curses;
        private BoomerangReturnTracker _boomerangs;
        private CharacterDeathLootingAdapter _specialItems;

        private void InitializeCharacterActions(CardDeckEngine deck)
        {
            _curses = new CursedThingyService(deck, _events);
            _boomerangs = new BoomerangReturnTracker(deck, _events, _turn);
            _specialItems = new CharacterDeathLootingAdapter(_curses, _boomerangs, deck, _events,
                player => _characters.ContainsKey(player));
            _equipment = new CharacterEquipmentService(deck, card => _hirelings.IsCarried(card) || _cheats.IsCheated(card),
                _curses.HasCurse);
            _identity = new CharacterIdentityService(deck, _equipment);
            _enhancers = new ItemEnhancerTracker(deck, _events);
            _gearBonus = new TotalGearBonusCalculator(deck, _hirelings, _cheats, _enhancers, _curses.HasCurse);
        }

        public bool HasCursedThingy(CardInstanceId item) => _curses?.HasCurse(item) == true;

        public PlayerId? GetMandatoryChoiceActor()
        {
            if (_characters == null)
                return null;
            if (IsOrcCursePending) return _pendingOrcCurse.Target;
            if (_pendingThiefRoll != null) return _pendingThiefRoll.Thief;
            if (_pendingExtraSplit != null) return !_pendingExtraSplit.OwnerAccepted ? _pendingExtraSplit.Owner : _pendingExtraSplit.Helper;
            if (OpenTreasureActor.HasValue) return OpenTreasureActor;
            if (MapDecisionActor.HasValue) return MapDecisionActor;
            if (EscapeDecisionActor.HasValue) return EscapeDecisionActor;
            if (_deathLooting?.CurrentPicker != null) return _deathLooting.CurrentPicker;
            if (_pendingHelper.HasValue) return _pendingHelper;
            foreach (CharacterState character in _characters.Values)
            {
                if (!IsAwaitingRespawn(character.Id) &&
                    (character.NeedsRaceChoice || character.NeedsClassChoice ||
                     _equipment.NeedsBigItemChoice(character) || _equipment.NeedsHandChoice(character)))
                    return character.Id;
            }
            if (_turn?.UnpausedPhase == TurnPhase.CharacterPreparation)
                return Lobby.Seats.Where(seat => !_preparationReady.Contains(seat.Id))
                    .Select(seat => (PlayerId?)seat.Id).FirstOrDefault();
            return _turn == null || _turn.UnpausedPhase == TurnPhase.MatchWon ? null : ActiveTurnPlayer;
        }

        /// <summary>Applies a curse whose source and target have already been resolved by the server.</summary>
        public bool TryApplyCursedThingy(CardInstanceId item) => _curses?.TryApply(item) == true;

        public bool TryCleanseCursedItem(PlayerId requester, CardInstanceId ringId, CardInstanceId item)
        {
            if (!CanControlSeat(requester) || IsAwaitingRespawn(requester) || !HasCursedThingy(item) ||
                !_deck.TryGetCard(ringId, out CardInstance ring) || ring.OwnerId != requester ||
                ring.Zone != CardZone.InHand || ring.Definition.TimingWindow != CardTimingWindow.AnytimeCurseCancel ||
                !_deck.TryMove(ringId, CardZone.InDiscard, null))
                return false;
            _curses.TryCleanse(item);
            return RecordAcceptedAction(requester, true);
        }

        public bool TryAttachItemEnhancer(PlayerId requester, CardInstanceId enhancer, CardInstanceId item)
        {
            if (!TryCharacterContext(requester, out CharacterState state, out CharacterActionContext context) ||
                !context.AllowsVoluntaryAction(requester))
                return false;
            return RecordAcceptedAction(requester, _enhancers.TryAttach(requester, enhancer, item, state.BonusIdentity,
                _hirelings.IsCarried(item) || _cheats.IsCheated(item), HasCursedThingy(item)));
        }

        public bool TryPlayIdentityCard(PlayerId requester, CardInstanceId card, CardInstanceId? replacement = null)
        {
            if (!TryCharacterContext(requester, out CharacterState state, out CharacterActionContext context))
                return RecordAcceptedAction(requester, false);
            bool ok = _identity.TryPlay(state, card, in context, replacement);
            if (ok && _turn.Phase == TurnPhase.Charity)
                _turn.TryFinishCharity(_turn.ActivePlayer, _characters[_turn.ActivePlayer].IsDwarf);
            return RecordAcceptedAction(requester, ok);
        }

        public bool TryRemoveIdentityCard(PlayerId requester, CardInstanceId card) =>
            RecordAcceptedAction(requester, TryCharacterContext(requester, out CharacterState state, out CharacterActionContext context) &&
                _identity.TryRemove(state, card, in context));

        public bool TryResolveIdentityChoice(PlayerId requester, CardInstanceId keep) =>
            RecordAcceptedAction(requester, TryCharacterContext(requester, out CharacterState state, out _) &&
                UpdateCombatChoice(_identity.TryResolveIdentityChoice(state, keep)));

        public bool TryEquipItem(PlayerId requester, CardInstanceId item)
        {
            if (_deck != null && _deck.TryGetCard(item, out CardInstance equipCard))
            {
                if (_noFootwearCurse.Contains(requester) && equipCard.Definition.Slot == CardSlot.Footwear)
                    return false;
                if (_tinyHandsCurse.Contains(requester) && equipCard.Definition.Slot == CardSlot.Hand2)
                    return false;
            }
            if (!TryCharacterContext(requester, out CharacterState state, out CharacterActionContext context))
                return RecordAcceptedAction(requester, false);
            if (_equipment.TryEquip(state, item, in context))
                return RecordAcceptedAction(requester, true);
            return RecordAcceptedAction(requester, TryAutoSwapEquip(state, item, in context));
        }

        private bool TryAutoSwapEquip(CharacterState state, CardInstanceId item, in CharacterActionContext context)
        {
            if (!context.AllowsVoluntaryAction(state.Id) ||
                !_deck.TryGetCard(item, out CardInstance card) || card.OwnerId != state.Id ||
                card.Definition.Category != CardCategory.Equipment ||
                card.Zone != CardZone.InBackpack)
                return false;

            CardBonusIdentity identity = state.BonusIdentity;
            if (!CardBonusCalculator.RestrictionsMet(card.Definition, in identity))
                return false;

            var active = _deck.Cards
                .Where(c => c.OwnerId == state.Id && c.Zone == CardZone.Equipped &&
                    c.Definition.Category == CardCategory.Equipment &&
                    !_hirelings.IsCarried(c.Id) && !_cheats.IsCheated(c.Id))
                .ToList();

            var conflicts = new List<CardInstance>();
            void AddConflict(CardInstance c)
            {
                if (c != null && !HasCursedThingy(c.Id) && !conflicts.Contains(c))
                    conflicts.Add(c);
            }

            if (card.Definition.OverlaySlot == CardOverlaySlot.None &&
                card.Definition.Slot is CardSlot.Head or CardSlot.Armor or CardSlot.Footwear)
            {
                foreach (var c in active.Where(x => x.Definition.Slot == card.Definition.Slot &&
                    x.Definition.OverlaySlot == CardOverlaySlot.None))
                    AddConflict(c);
            }
            else if (card.Definition.OverlaySlot != CardOverlaySlot.None)
            {
                foreach (var c in active.Where(x => x.Definition.OverlaySlot == card.Definition.OverlaySlot))
                    AddConflict(c);
            }

            if (!state.IsDwarf && card.Definition.IsBig && card.Definition.CountsTowardBigLimit)
            {
                foreach (var c in active.Where(x => x.Definition.IsBig && x.Definition.CountsTowardBigLimit))
                    AddConflict(c);
            }

            int neededHands = card.Definition.Slot == CardSlot.Hand2 ? 2
                : card.Definition.Slot == CardSlot.Hand1 ? 1 : 0;
            while (neededHands > 0)
            {
                var remaining = active.Where(c => !conflicts.Contains(c)).ToArray();
                if (EquipmentSlotValidator.UsedHands(remaining.Select(c => c.Definition)) + neededHands <=
                    EquipmentSlotValidator.HandCapacity(remaining, HasCursedThingy))
                    break;

                CardInstance candidate = active.FirstOrDefault(c => !conflicts.Contains(c) && !HasCursedThingy(c.Id) &&
                        c.Definition.Slot == card.Definition.Slot)
                    ?? active.FirstOrDefault(c => !conflicts.Contains(c) && !HasCursedThingy(c.Id) &&
                        c.Definition.Slot == CardSlot.Hand2)
                    ?? active.FirstOrDefault(c => !conflicts.Contains(c) && !HasCursedThingy(c.Id) &&
                        c.Definition.Slot == CardSlot.Hand1);
                if (candidate == null)
                    return false;
                conflicts.Add(candidate);
            }

            if (conflicts.Count == 0)
                return false;

            var projected = active.Where(c => !conflicts.Contains(c)).Append(card).ToArray();
            int bigLimit = Math.Max(1, active.Count(c => !conflicts.Contains(c) &&
                c.Definition.IsBig && c.Definition.CountsTowardBigLimit && HasCursedThingy(c.Id)));
            if (!EquipmentSlotValidator.Allows(projected, state.IsDwarf, HasCursedThingy, bigLimit))
                return false;

            for (int i = 0; i < conflicts.Count - 1; i++)
            {
                if (!_equipment.TryRemoveEquipped(state, conflicts[i].Id, in context, forced: false))
                    return false;
            }
            return _equipment.TrySwapEquippedItem(state, conflicts[conflicts.Count - 1].Id, item, in context);
        }

        public bool TrySwapEquipment(PlayerId requester, CardInstanceId oldItem, CardInstanceId newItem) =>
            RecordAcceptedAction(requester, TryCharacterContext(requester, out CharacterState state, out CharacterActionContext context) &&
                _equipment.TrySwapEquippedItem(state, oldItem, newItem, in context));

        public bool TryStowEquipment(PlayerId requester, CardInstanceId item)
        {
            if (!TryCharacterContext(requester, out CharacterState state, out CharacterActionContext context))
                return RecordAcceptedAction(requester, false);
            if (_deck.TryGetCard(item, out CardInstance card) && card.OwnerId == requester && card.Zone == CardZone.Equipped)
                return RecordAcceptedAction(requester, _equipment.TryRemoveEquipped(state, item, in context, forced: false));
            return RecordAcceptedAction(requester, _equipment.TryStow(state, item, in context));
        }

        public bool TryPickupEquipment(PlayerId requester, CardInstanceId item) =>
            RecordAcceptedAction(requester, TryCharacterContext(requester, out CharacterState state, out CharacterActionContext context) &&
                _equipment.TryPickupBackpack(state, item, in context));

        public bool TryResolveBigItemChoice(PlayerId requester, CardInstanceId keep) =>
            RecordAcceptedAction(requester, TryCharacterContext(requester, out CharacterState state, out _) &&
                UpdateCombatChoice(_equipment.TryResolveBigItemChoice(state, keep)));

        public bool TryResolveHandChoice(PlayerId requester, IReadOnlyCollection<CardInstanceId> fold) =>
            RecordAcceptedAction(requester, TryCharacterContext(requester, out CharacterState state, out _) &&
                UpdateCombatChoice(_equipment.TryResolveHandChoice(state, fold)));

        /// <summary>Applies an identity loss already resolved by the server's curse rules.</summary>
        public bool TryApplyForcedIdentityLoss(PlayerId player, CardInstanceId identity) =>
            TryCharacterContext(player, out CharacterState state, out CharacterActionContext context) &&
            UpdateCombatChoice(_identity.TryRemove(state, identity, in context, forced: true));

        /// <summary>Applies a gender curse already resolved by the server's card rules.</summary>
        public bool TryApplyGenderCurse(PlayerId player)
        {
            if (!TryCharacterContext(player, out CharacterState state, out CharacterActionContext context))
                return false;

            _identity.ApplyGenderCurse(state, context.InCombat);
            return UpdateCombatChoice(true);
        }

        /// <summary>Reports whether a forced selection currently stops combat progression.</summary>
        public bool IsCombatChoicePending => _turn?.Phase == TurnPhase.CombatSubflow && _combatClockPaused;

        /// <summary>Returns elapsed combat time with forced-choice time excluded.</summary>
        public double CombatElapsedMilliseconds => _turn?.UnpausedPhase != TurnPhase.CombatSubflow
            ? 0 : _combatElapsedBeforePause + (_combatClockPaused || _reconnectClockPaused ? 0 : ElapsedTimerMilliseconds(_combatClockStart));

        private bool UpdateCombatChoice(bool applied)
        {
            if (!applied || _turn.Phase != TurnPhase.CombatSubflow)
                return applied;

            bool pending = false;
            foreach (CharacterState character in _characters.Values)
            {
                if (IsAwaitingRespawn(character.Id))
                    continue;
                if (!character.NeedsRaceChoice && !character.NeedsClassChoice &&
                    !_equipment.NeedsBigItemChoice(character) && !_equipment.NeedsHandChoice(character))
                    continue;
                pending = true;
                break;
            }

            if (pending == _combatClockPaused)
                return true;

            if (pending)
            {
                _combatElapsedBeforePause += ElapsedTimerMilliseconds(_combatClockStart);
                if (_escapeActive) _escapeRemaining = EscapeRemainingMilliseconds;
                _reactions?.Pause();
            }
            else
            {
                _combatClockStart = TimerTicks;
                _escapeStarted = TimerTicks;
                if (!_reconnectClockPaused) _reactions?.Resume(restartWindow: false);
            }
            _combatClockPaused = pending;
            return true;
        }

        public bool TryPlayHireling(PlayerId requester, CardInstanceId hireling) =>
            RecordAcceptedAction(requester, CanEditGear(requester) && _hirelings.TryPlay(requester, hireling, true, false));

        public bool TryAssignHirelingItem(PlayerId requester, CardInstanceId item) =>
            RecordAcceptedAction(requester, CanEditGear(requester) && _hirelings.TryCarry(requester, item, true, false));

        public bool TryReleaseHireling(PlayerId requester) =>
            RecordAcceptedAction(requester, CanEditGear(requester) && _hirelings.TryRelease(requester, true, false));

        public bool TryAttachCheat(PlayerId requester, CardInstanceId cheat, CardInstanceId item) =>
            RecordAcceptedAction(requester, CanEditGear(requester) && _cheats.TryAttach(requester, cheat, item, true, false));

        public bool TryPlayGarageSale(PlayerId requester, CardInstanceId garageSaleCardId,
            CardInstanceId sacrificeItemId, IReadOnlyList<CardInstanceId> discardPicks)
        {
            if (!TryCharacterContext(requester, out CharacterState state, out CharacterActionContext context) ||
                !context.AllowsVoluntaryAction(requester))
                return RecordAcceptedAction(requester, false);

            if (!_deck.TryGetCard(garageSaleCardId, out CardInstance garageCard) ||
                garageCard.OwnerId != requester || garageCard.Zone != CardZone.InHand ||
                garageCard.Definition.SpecialHandlerId != "garage_sale")
                return RecordAcceptedAction(requester, false);

            if (!_deck.TryGetCard(sacrificeItemId, out CardInstance sacrifice) ||
                sacrifice.Id == garageCard.Id || sacrifice.OwnerId != requester ||
                sacrifice.Zone is not (CardZone.InHand or CardZone.Equipped or CardZone.InBackpack) ||
                !sacrifice.Definition.GoldValue.HasValue || HasCursedThingy(sacrifice.Id))
                return RecordAcceptedAction(requester, false);

            if (sacrifice.Zone == CardZone.Equipped &&
                (_hirelings.IsCarried(sacrifice.Id) || _cheats.IsCheated(sacrifice.Id)))
                return RecordAcceptedAction(requester, false);

            int maxGold = sacrifice.Definition.GoldValue.Value;
            CardInstanceId[] pickIds = discardPicks == null
                ? Array.Empty<CardInstanceId>()
                : discardPicks.ToArray();
            if (pickIds.Length > 2 || pickIds.Distinct().Count() != pickIds.Length)
                return RecordAcceptedAction(requester, false);

            var pickedCards = new List<CardInstance>(pickIds.Length);
            foreach (CardInstanceId pickId in pickIds)
            {
                if (!_deck.TryGetCard(pickId, out CardInstance pick) ||
                    pick.Zone != CardZone.InDiscard || pick.Id == garageCard.Id || pick.Id == sacrifice.Id ||
                    !pick.Definition.GoldValue.HasValue || pick.Definition.GoldValue.Value > maxGold)
                    return RecordAcceptedAction(requester, false);
                pickedCards.Add(pick);
            }

            if (!_deck.TryMove(garageCard.Id, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                return RecordAcceptedAction(requester, false);

            bool sacrificeMoved = sacrifice.Zone == CardZone.Equipped
                ? _equipment.TryRemoveEquipped(state, sacrifice.Id, in context, forced: true, forcedReason: CardZoneChangeReason.VoluntaryDiscard)
                : _deck.TryMove(sacrifice.Id, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard);
            if (!sacrificeMoved)
                return RecordAcceptedAction(requester, false);

            foreach (CardInstance pick in pickedCards)
                _deck.TryMove(pick.Id, CardZone.InHand, requester);

            string actorName = SeatDisplayName(requester);
            ActionNotice = pickedCards.Count > 0
                ? $"{actorName} Bit Pazarı oynadı: {sacrifice.Definition.TitleTr} atıldı, {string.Join(", ", pickedCards.Select(p => p.Definition.TitleTr))} alındı."
                : $"{actorName} Bit Pazarı oynadı: {sacrifice.Definition.TitleTr} atıldı.";
            return RecordAcceptedAction(requester, true);
        }

        /// <summary>Reads the calculated equipment total for a server-side combat query.</summary>
        public int GetTotalGearBonus(PlayerId player)
        {
            if (_gearBonus == null || !_characters.TryGetValue(player, out CharacterState state))
                return 0;

            CardBonusIdentity identity = state.BonusIdentity;
            return _gearBonus.Calculate(player, in identity);
        }

        private bool CanEditGear(PlayerId requester) =>
            TryCharacterContext(requester, out _, out CharacterActionContext context) &&
            context.AllowsVoluntaryAction(requester);

        private bool TryCharacterContext(PlayerId player, out CharacterState state, out CharacterActionContext context)
        {
            context = default;
            state = null;
            if (_turn == null || _identity == null || !CanControlSeat(player) ||
                !_characters.TryGetValue(player, out state) || IsAwaitingRespawn(player))
                return false;

            context = new CharacterActionContext(_turn.ActivePlayer, _turn.Phase, isAlive: true,
                inCombat: _turn.Phase == TurnPhase.CombatSubflow);
            return true;
        }
    }
}
