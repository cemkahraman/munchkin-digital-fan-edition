using System.Linq;
using System.Collections.Generic;
using Munchkin.Core.Character;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        private readonly HashSet<PlayerId> _preparationReady = new HashSet<PlayerId>();

        // Preparation is deliberately limited to building one's own character.
        private bool AllowsPreparationCommand(MatchCommand command) => command.Kind switch
        {
            MatchCommandKind.SetReady or MatchCommandKind.PlayIdentity or MatchCommandKind.RemoveIdentity or
            MatchCommandKind.Equip or MatchCommandKind.SwapEquipment or MatchCommandKind.Stow or
            MatchCommandKind.Pickup or MatchCommandKind.SelectIdentity or MatchCommandKind.SelectBigItem or
            MatchCommandKind.SelectHandItems or MatchCommandKind.PlayHireling or
            MatchCommandKind.AssignHirelingItem or MatchCommandKind.ReleaseHireling or
            MatchCommandKind.AttachCheat or MatchCommandKind.AttachEnhancer or
            MatchCommandKind.PlayGoUpLevel or
            MatchCommandKind.VoteForBot or MatchCommandKind.Chat or MatchCommandKind.Emote => true,
            MatchCommandKind.PlaySpecialCard => _deck.TryGetCard(command.Card, out var card) &&
                card.Definition.CardId == "base_really_impressive_title",
            _ => false
        };

        private bool HasPreparationChoice(CharacterState character) =>
            character.NeedsRaceChoice || character.NeedsClassChoice ||
            _equipment.NeedsBigItemChoice(character) || _equipment.NeedsHandChoice(character);

        public bool TrySetPreparationReady(PlayerId requester, bool ready)
        {
            if (_turn?.Phase != TurnPhase.CharacterPreparation || !CanControlSeat(requester) ||
                !_characters.TryGetValue(requester, out var character) ||
                (ready && HasPreparationChoice(character)))
                return false;

            if (ready) _preparationReady.Add(requester);
            else _preparationReady.Remove(requester);
            _reconnect.RecordAction(requester);

            if (Lobby.Seats.All(seat => _preparationReady.Contains(seat.Id)))
                return _turn.TryFinishCharacterPreparation();
            return true;
        }

        private bool TryPrepareNextBot()
        {
            foreach (var seat in Lobby.Seats)
            {
                if (_preparationReady.Contains(seat.Id) ||
                    GetSeatControl(seat.Id) is not (SeatControl.PermanentBot or SeatControl.TempBotControlled))
                    continue;

                var character = _characters[seat.Id];
                var hand = _deck.Cards.Where(card => card.OwnerId == seat.Id && card.Zone == CardZone.InHand).ToArray();
                foreach (var card in hand.Where(card => card.Definition.Category is CardCategory.Race or CardCategory.Class))
                {
                    var category = card.Definition.Category;
                    var identities = category == CardCategory.Race ? character.Races : character.Classes;
                    bool doubleIdentity = category == CardCategory.Race ? character.HasHalfBreed : character.HasSuperMunchkin;
                    if (identities.Count < (doubleIdentity ? 2 : 1) &&
                        !identities.Contains(card.Definition.SpecialHandlerId.Substring(category == CardCategory.Race ? 5 : 6)) &&
                        TryApplyBotCommand(seat.Id, new MatchCommand(MatchCommandKind.PlayIdentity, card.Id)))
                        return true;
                }
                foreach (var card in hand.Where(card => card.Definition.SpecialHandlerId is "half_breed" or "super_munchkin"))
                    if (TryApplyBotCommand(seat.Id, new MatchCommand(MatchCommandKind.PlayIdentity, card.Id)))
                        return true;
                foreach (var card in hand.OrderByDescending(card => card.Definition.Bonus.BaseBonus))
                {
                    if (card.Definition.Category == CardCategory.Equipment &&
                        TryApplyBotCommand(seat.Id, new MatchCommand(MatchCommandKind.Equip, card.Id)))
                        return true;
                    if (card.Definition.SpecialHandlerId == "hireling" &&
                        TryApplyBotCommand(seat.Id, new MatchCommand(MatchCommandKind.PlayHireling, card.Id)))
                        return true;
                    if (card.Definition.CardId == "base_really_impressive_title" &&
                        TryApplyBotCommand(seat.Id, new MatchCommand(MatchCommandKind.PlaySpecialCard, card.Id)))
                        return true;
                }
                return TryApplyBotCommand(seat.Id, new MatchCommand(MatchCommandKind.SetReady, value: 1));
            }
            return false;
        }
    }
}
