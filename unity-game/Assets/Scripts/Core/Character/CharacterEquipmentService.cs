using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Character
{
    /// <summary>Server-side equipment, passive item, and forced loadout choice operations.</summary>
    public sealed class CharacterEquipmentService
    {
        private readonly CardDeckEngine _deck;
        private readonly Func<CardInstanceId, bool> _exemptSlots;
        private readonly Func<CardInstanceId, bool> _lockedItem;

        /// <summary>Creates slot rules with optional Hamal/Hile exemptions.</summary>
        public CharacterEquipmentService(CardDeckEngine deck, Func<CardInstanceId, bool> exemptSlots = null,
            Func<CardInstanceId, bool> lockedItem = null)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _exemptSlots = exemptSlots;
            _lockedItem = lockedItem;
        }

        /// <summary>Equips an owned item if the resulting loadout fits.</summary>
        public bool TryEquip(CharacterState state, CardInstanceId id, in CharacterActionContext context) =>
            TryChangeEquipped(state, id, null, in context);

        /// <summary>Folds the old item and equips the replacement in one deck event transaction.</summary>
        public bool TrySwapEquippedItem(CharacterState state, CardInstanceId oldId, CardInstanceId newId,
            in CharacterActionContext context) => TryChangeEquipped(state, newId, oldId, in context);

        /// <summary>Places a permanent hand item in the passive backpack.</summary>
        public bool TryStow(CharacterState state, CardInstanceId id, in CharacterActionContext context)
        {
            state.Bind(_deck);
            return AllowsVoluntaryChange(state, in context) && TryOwnEquipment(state, id, out CardInstance card) &&
                card.Zone == CardZone.InHand && _deck.TryMove(id, CardZone.InBackpack, state.Id);
        }

        /// <summary>Returns an owned passive item to the hand if its limit allows it.</summary>
        public bool TryPickupBackpack(CharacterState state, CardInstanceId id, in CharacterActionContext context)
        {
            state.Bind(_deck);
            if (!TryOwnEquipment(state, id, out CardInstance card) || card.Zone != CardZone.InBackpack ||
                !AllowsVoluntaryChange(state, in context) ||
                !BackpackPickupPolicy.Allows(state, in context,
                    _deck.Cards.Count(item => item.OwnerId == state.Id && item.Zone == CardZone.InHand)))
                return false;

            return _deck.TryPickupBackpack(id, state.Id, context.Phase, context.IsAlive, context.InCombat, state.IsDwarf);
        }

        /// <summary>Removes an equipped item and discards any overlay attached to it.</summary>
        public bool TryRemoveEquipped(CharacterState state, CardInstanceId id, in CharacterActionContext context,
            bool forced = false, CardZoneChangeReason forcedReason = CardZoneChangeReason.Curse)
        {
            state.Bind(_deck);
            bool allowedVoluntary = context.AllowsVoluntaryAction(state.Id) &&
                !state.NeedsRaceChoice && !state.NeedsClassChoice;
            if ((!forced && !allowedVoluntary) ||
                !TryOwnEquipment(state, id, out CardInstance old) || old.Zone != CardZone.Equipped || IsExempt(id))
                return false;

            var active = Active(state).ToList();
            var overlays = GetLinkedOverlays(old, active).ToArray();
            var reason = forced ? forcedReason : CardZoneChangeReason.SelfZoneMove;
            var moves = overlays.Select(card => new CardZoneMove(card.Id, CardZone.InDiscard, null, reason)).ToList();
            moves.Add(new CardZoneMove(old.Id, forced ? CardZone.InDiscard : CardZone.InBackpack,
                forced ? (PlayerId?)null : state.Id, reason));
            if (!_deck.TryMoveBatch(moves))
                return false;

            Reconcile(state);
            return true;
        }

        /// <summary>Releases overlays attached to an equipped base before an external transfer.</summary>
        public bool DiscardTransferredBaseOverlays(CharacterState previousOwner, CardDefinition formerBase,
            CardZoneChangeReason reason)
        {
            previousOwner.Bind(_deck);
            if (formerBase == null || formerBase.OverlaySlot != CardOverlaySlot.None)
                return true;
            // The overlay is lost by its own base-loss rule, not stolen by the recipient.
            var discardReason = reason == CardZoneChangeReason.Stolen ? CardZoneChangeReason.BadStuff : reason;
            var overlays = Active(previousOwner).Where(card => IsParent(formerBase, card.Definition))
                .Select(card => new CardZoneMove(card.Id, CardZone.InDiscard, null, discardReason)).ToArray();
            return _deck.TryMoveBatch(overlays);
        }

        /// <summary>Moves invalid ordinary gear to the backpack and discards unattached overlays.</summary>
        public void Reconcile(CharacterState state)
        {
            state.Bind(_deck);
            var active = Active(state).ToArray();
            var identity = state.BonusIdentity;
            var folds = active.Where(card => _lockedItem?.Invoke(card.Id) != true &&
                !CardBonusCalculator.RestrictionsMet(card.Definition, in identity)).ToArray();
            var removed = new HashSet<CardInstanceId>(folds.Select(card => card.Id));
            var discard = active.Where(card => card.Definition.OverlaySlot != CardOverlaySlot.None &&
                (!EquipmentSlotValidator.CanStandAloneOverlay(card.Definition) ||
                 active.Any(parent => IsParent(parent.Definition, card.Definition))) &&
                !active.Any(parent => !removed.Contains(parent.Id) && IsParent(parent.Definition, card.Definition))).ToArray();
            foreach (var card in discard)
                removed.Add(card.Id);

            var moves = discard.Select(card => new CardZoneMove(card.Id, CardZone.InDiscard, null)).ToList();
            var discarded = new HashSet<CardInstanceId>(discard.Select(card => card.Id));
            moves.AddRange(folds.Where(card => !discarded.Contains(card.Id))
                .Select(card => new CardZoneMove(card.Id, CardZone.InBackpack, state.Id)));
            _deck.TryMoveBatch(moves);
            if (!state.IsDwarf)
            {
                var big = Active(state).Where(card => EquipmentSlotValidator.UsesBigSlot(card.Definition)).ToArray();
                if (big.Any(card => _lockedItem?.Invoke(card.Id) == true))
                    FoldChoice(state, big.Where(card => _lockedItem?.Invoke(card.Id) != true));
            }
        }

        /// <summary>Checks whether a non-Dwarf needs a forced Big equipment selection.</summary>
        public bool NeedsBigItemChoice(CharacterState state)
        {
            state.Bind(_deck);
            var big = Active(state).Where(card => EquipmentSlotValidator.UsesBigSlot(card.Definition)).ToArray();
            return !state.IsDwarf && big.Length > 1 && big.Any(card => _lockedItem?.Invoke(card.Id) != true);
        }

        /// <summary>Checks whether a lost hand modifier requires a forced hand equipment selection.</summary>
        public bool NeedsHandChoice(CharacterState state)
        {
            state.Bind(_deck);
            var active = Active(state).ToArray();
            return EquipmentSlotValidator.UsedHands(active.Select(c => c.Definition)) >
                EquipmentSlotValidator.HandCapacity(active, _lockedItem);
        }

        /// <summary>Keeps one Big item and folds the excess, even during a forced combat pause.</summary>
        public bool TryResolveBigItemChoice(CharacterState state, CardInstanceId keep)
        {
            if (!NeedsBigItemChoice(state))
                return false;

            var big = Active(state).Where(card => EquipmentSlotValidator.UsesBigSlot(card.Definition)).ToArray();
            if (big.Any(card => _lockedItem?.Invoke(card.Id) == true))
                return big.Any(card => card.Id == keep && _lockedItem?.Invoke(card.Id) == true) &&
                    FoldChoice(state, big.Where(card => _lockedItem?.Invoke(card.Id) != true));
            return big.Any(card => card.Id == keep) && FoldChoice(state, big.Where(card => card.Id != keep));
        }

        /// <summary>Folds exactly the selected hand items if they resolve the overload.</summary>
        public bool TryResolveHandChoice(CharacterState state, IReadOnlyCollection<CardInstanceId> fold)
        {
            if (fold == null || fold.Count == 0 || !NeedsHandChoice(state))
                return false;

            var ids = new HashSet<CardInstanceId>(fold);
            var active = Active(state).ToArray();
            var choices = active.Where(card => ids.Contains(card.Id) && EquipmentSlotValidator.HandCost(card.Definition) > 0)
                .ToArray();
            if (ids.Count != fold.Count || choices.Length != ids.Count)
                return false;

            var remaining = active.Where(card => !ids.Contains(card.Id)).ToArray();
            return EquipmentSlotValidator.UsedHands(remaining.Select(card => card.Definition)) <=
                EquipmentSlotValidator.HandCapacity(remaining, _lockedItem) &&
                FoldChoice(state, choices);
        }

        private bool TryChangeEquipped(CharacterState state, CardInstanceId id, CardInstanceId? oldId,
            in CharacterActionContext context)
        {
            state.Bind(_deck);
            if (!AllowsVoluntaryChange(state, in context) || !TryOwnEquipment(state, id, out CardInstance card) ||
                (card.Zone != CardZone.InHand && card.Zone != CardZone.InBackpack))
                return false;

            var active = Active(state).ToList();
            var moves = new List<CardZoneMove>();
            if (oldId.HasValue && !AppendSwapMoves(state, oldId.Value, active, moves))
                return false;

            var identity = state.BonusIdentity;
            int bigItemLimit = Math.Max(1, active.Count(item =>
                EquipmentSlotValidator.UsesBigSlot(item.Definition) && _lockedItem?.Invoke(item.Id) == true));
            if (!CardBonusCalculator.RestrictionsMet(card.Definition, in identity) ||
                !EquipmentSlotValidator.Allows(active.Append(card).ToArray(),
                    state.IsDwarf, _lockedItem, bigItemLimit))
                return false;

            moves.Add(new CardZoneMove(id, CardZone.Equipped, state.Id));
            return _deck.TryMoveBatch(moves);
        }

        private static bool AppendSwapMoves(CharacterState state, CardInstanceId oldId,
            List<CardInstance> active, List<CardZoneMove> moves)
        {
            var old = active.Find(card => card.Id == oldId);
            if (old == null)
                return false;

            foreach (var overlay in GetLinkedOverlays(old, active).ToArray())
            {
                moves.Add(new CardZoneMove(overlay.Id, CardZone.InDiscard, null));
                active.Remove(overlay);
            }
            moves.Add(new CardZoneMove(old.Id, CardZone.InBackpack, state.Id));
            active.Remove(old);
            return true;
        }

        private bool FoldChoice(CharacterState state, IEnumerable<CardInstance> items)
        {
            var active = Active(state).ToArray();
            var cards = items.ToArray();
            var overlays = cards.SelectMany(card => GetLinkedOverlays(card, active)).Distinct().ToArray();
            var overlaysToDiscard = new HashSet<CardInstanceId>(overlays.Select(overlay => overlay.Id));
            var moves = overlays.Select(card => new CardZoneMove(card.Id, CardZone.InDiscard, null))
                .Concat(cards.Where(card => !overlaysToDiscard.Contains(card.Id))
                    .Select(card => new CardZoneMove(card.Id, CardZone.InBackpack, state.Id))).ToArray();
            return _deck.TryMoveBatch(moves);
        }

        private bool AllowsVoluntaryChange(CharacterState state, in CharacterActionContext context) =>
            context.AllowsVoluntaryAction(state.Id) && !state.NeedsRaceChoice && !state.NeedsClassChoice &&
            !NeedsBigItemChoice(state) && !NeedsHandChoice(state);

        private IEnumerable<CardInstance> Active(CharacterState state) => state.Equipped()
            .Where(card => card.Definition.Category == CardCategory.Equipment && !IsExempt(card.Id));

        private CardDefinition[] ActiveDefinitions(CharacterState state) =>
            Active(state).Select(card => card.Definition).ToArray();

        private bool IsExempt(CardInstanceId id) => _exemptSlots?.Invoke(id) == true;

        private bool TryOwnEquipment(CharacterState state, CardInstanceId id, out CardInstance card) =>
            _deck.TryGetCard(id, out card) && card.OwnerId == state.Id && card.Definition.Category == CardCategory.Equipment;

        private static IEnumerable<CardInstance> GetLinkedOverlays(CardInstance parent, IEnumerable<CardInstance> active) =>
            active.Where(card => IsParent(parent.Definition, card.Definition));

        private static bool IsParent(CardDefinition parent, CardDefinition overlay) => parent.OverlaySlot == CardOverlaySlot.None &&
            ((parent.Slot == CardSlot.Head && overlay.OverlaySlot == CardOverlaySlot.OverHead) ||
            (parent.Slot == CardSlot.Armor && overlay.OverlaySlot == CardOverlaySlot.OverArmor));
    }
}
