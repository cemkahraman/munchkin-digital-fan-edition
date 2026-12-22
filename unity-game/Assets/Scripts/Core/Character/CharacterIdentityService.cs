using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Character
{
    /// <summary>Applies voluntary and forced character identity changes to the authoritative deck.</summary>
    public sealed class CharacterIdentityService
    {
        private readonly CardDeckEngine _deck;
        private readonly CharacterEquipmentService _equipment;

        /// <summary>Uses the match deck and equipment rules for identity reconciliation.</summary>
        public CharacterIdentityService(CardDeckEngine deck, CharacterEquipmentService equipment = null)
        {
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _equipment = equipment ?? new CharacterEquipmentService(deck);
        }

        /// <summary>Equips an identity card, optionally replacing a card in the same category.</summary>
        public bool TryPlay(CharacterState state, CardInstanceId id, in CharacterActionContext context,
            CardInstanceId? replace = null)
        {
            state.Bind(_deck);
            if (!context.AllowsIdentityPlay(state.Id) || state.NeedsRaceChoice || state.NeedsClassChoice ||
                !_deck.TryGetCard(id, out CardInstance card) || card.OwnerId != state.Id || card.Zone != CardZone.InHand)
                return false;

            var moves = new List<CardZoneMove>();
            if (!ValidatePlay(state, card, replace, moves))
                return false;

            moves.Add(new CardZoneMove(id, CardZone.Equipped, state.Id));
            if (!_deck.TryMoveBatch(moves))
                return false;

            _equipment.Reconcile(state);
            return true;
        }

        /// <summary>Discards an owned identity card. Forced changes may happen during combat.</summary>
        public bool TryRemove(CharacterState state, CardInstanceId id, in CharacterActionContext context, bool forced = false)
        {
            state.Bind(_deck);
            if ((!forced && (!context.AllowsVoluntaryAction(state.Id) || state.NeedsRaceChoice || state.NeedsClassChoice)) ||
                !_deck.TryGetCard(id, out CardInstance card) || card.OwnerId != state.Id ||
                card.Zone != CardZone.Equipped || !IsIdentity(card.Definition))
                return false;

            var reason = forced ? CardZoneChangeReason.Curse : CardZoneChangeReason.VoluntaryDiscard;
            var moves = new List<CardZoneMove> { new CardZoneMove(id, CardZone.InDiscard, null, reason) };
            CardCategory category = card.Definition.Category;
            if (category is CardCategory.Race or CardCategory.Class)
            {
                var sameCategory = state.Equipped().Where(item => item.Definition.Category == category);
                if (sameCategory.Count() == 1)
                {
                    string modifier = category == CardCategory.Race ? CharacterState.HalfBreed : CharacterState.SuperMunchkin;
                    var extra = state.Equipped().FirstOrDefault(item => item.Definition.SpecialHandlerId == modifier);
                    if (extra != null)
                        moves.Add(new CardZoneMove(extra.Id, CardZone.InDiscard, null, reason));
                }
            }

            if (!_deck.TryMoveBatch(moves))
                return false;

            _equipment.Reconcile(state);
            return true;
        }

        /// <summary>Keeps one identity card after loss of the corresponding multi-identity modifier.</summary>
        public bool TryResolveIdentityChoice(CharacterState state, CardInstanceId keep)
        {
            state.Bind(_deck);
            if (!_deck.TryGetCard(keep, out CardInstance card) || card.OwnerId != state.Id ||
                card.Zone != CardZone.Equipped)
                return false;

            CardCategory category = card.Definition.Category;
            if ((category != CardCategory.Race || !state.NeedsRaceChoice) &&
                (category != CardCategory.Class || !state.NeedsClassChoice))
                return false;

            var moves = state.Equipped().Where(item => item.Id != keep && item.Definition.Category == category)
                .Select(item => new CardZoneMove(item.Id, CardZone.InDiscard, null, CardZoneChangeReason.Curse)).ToArray();
            if (!_deck.TryMoveBatch(moves))
                return false;

            _equipment.Reconcile(state);
            return true;
        }

        /// <summary>Changes gender through the curse and folds newly restricted equipment.</summary>
        public void ApplyGenderCurse(CharacterState state, bool inCombat)
        {
            state.Bind(_deck);
            state.FlipGender(inCombat);
            _equipment.Reconcile(state);
        }

        /// <summary>Uses the Orc's level payment to cancel an applicable unresolved curse.</summary>
        public bool TryCancelCurseAsOrc(CharacterState state, CardInstanceId curseId)
        {
            state.Bind(_deck);
            if (!state.Races.Contains("orc") || state.Level <= 1 ||
                !_deck.TryGetCard(curseId, out CardInstance curse) || curse.Definition.Category != CardCategory.Curse ||
                (curse.Zone != CardZone.Resolving && curse.Zone != CardZone.RevealedOnTable))
                return false;

            if (!_deck.TryMove(curseId, CardZone.InDiscard, null))
                return false;

            state.SetResolvedLevel(state.Level - 1);
            return true;
        }

        private static bool ValidatePlay(CharacterState state, CardInstance card, CardInstanceId? replace,
            List<CardZoneMove> moves)
        {
            string handler = card.Definition.SpecialHandlerId;
            if (handler == CharacterState.HalfBreed)
                return !replace.HasValue && state.Races.Count > 0 && !state.HasHalfBreed;
            if (handler == CharacterState.SuperMunchkin)
                return !replace.HasValue && state.Classes.Count > 0 && !state.HasSuperMunchkin;

            CardCategory category = card.Definition.Category;
            string key = CharacterState.IdentityKey(card.Definition, category);
            if (!(category is CardCategory.Race or CardCategory.Class) || key == null)
                return false;

            bool race = category == CardCategory.Race;
            var current = race ? state.Races : state.Classes;
            if (current.Contains(key))
                return false;

            int capacity = (race ? state.HasHalfBreed : state.HasSuperMunchkin) ? 2 : 1;
            if (!replace.HasValue)
                return current.Count < capacity;

            var old = state.Equipped().FirstOrDefault(item => item.Id == replace.Value && item.Definition.Category == category);
            if (old == null)
                return false;

            moves.Add(new CardZoneMove(old.Id, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard));
            return true;
        }

        private static bool IsIdentity(CardDefinition definition) => definition.Category is CardCategory.Race or CardCategory.Class ||
            definition.SpecialHandlerId == CharacterState.HalfBreed || definition.SpecialHandlerId == CharacterState.SuperMunchkin;
    }
}
