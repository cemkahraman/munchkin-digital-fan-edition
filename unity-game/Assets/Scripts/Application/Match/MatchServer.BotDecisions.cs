using System.Linq;
using Munchkin.Core.Character;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        private bool IsBotControlled(PlayerId actor) => _handoff != null &&
            GetSeatControl(actor) is SeatControl.PermanentBot or SeatControl.TempBotControlled;

        // Selection and application share one synchronous authority boundary. A returning human
        // either cancels thinking or resumes after this one committed action has completed.
        private bool TryApplyBotCommand(PlayerId actor, MatchCommand command)
        {
            if (!IsBotControlled(actor) || !BeginBotThinking(actor) || !CommitBotAction(actor)) return false;
            try { return ApplySeatCommand(actor, command); }
            finally { CompleteBotAction(actor); }
        }

        private bool TryStepMandatoryBotChoice()
        {
            if (IsOrcCursePending && IsBotControlled(_pendingOrcCurse.Target))
                return TryApplyBotCommand(_pendingOrcCurse.Target, new MatchCommand(MatchCommandKind.ResolveOrcCurse,
                    value: 0, seed: (ulong)_pendingOrcCurse.Revision));
            if (AdvancePendingGenerosity()) return true;
            if (OpenTreasureActor is PlayerId recipient && IsBotControlled(recipient))
                return TryApplyBotCommand(recipient, new MatchCommand(MatchCommandKind.ResolveTreasureDraw,
                    value: _openTreasureRevision));
            if (_pendingHelper is PlayerId helper && IsBotControlled(helper))
            {
                bool accept = _pendingTreasureOffer > 0 || _characters[helper].IsElf || _combat.Treasures == 0;
                return TryApplyBotCommand(helper, new MatchCommand(MatchCommandKind.RespondCombatHelp, value: accept ? 1 : 0));
            }
            foreach (var character in _characters.Values.Where(c => IsBotControlled(c.Id) && !IsAwaitingRespawn(c.Id)))
            {
                var equipped = _deck.Cards.Where(c => c.OwnerId == character.Id && c.Zone == CardZone.Equipped).ToArray();
                if (character.NeedsRaceChoice || character.NeedsClassChoice)
                {
                    var category = character.NeedsRaceChoice ? CardCategory.Race : CardCategory.Class;
                    foreach (var card in equipped.Where(c => c.Definition.Category == category))
                        if (TryApplyBotCommand(character.Id, new MatchCommand(MatchCommandKind.SelectIdentity, card.Id))) return true;
                    return false;
                }
                var active = equipped.Where(c => c.Definition.Category == CardCategory.Equipment &&
                    !_hirelings.IsCarried(c.Id) && !_cheats.IsCheated(c.Id)).ToArray();
                if (_equipment.NeedsBigItemChoice(character))
                {
                    foreach (var card in active.Where(c => c.Definition.IsBig && c.Definition.CountsTowardBigLimit)
                        .OrderByDescending(c => HasCursedThingy(c.Id)).ThenByDescending(c => BotItemScore(c.Id)))
                        if (TryApplyBotCommand(character.Id, new MatchCommand(MatchCommandKind.SelectBigItem, card.Id))) return true;
                    return false;
                }
                if (_equipment.NeedsHandChoice(character))
                {
                    // Fold the least valuable eligible hand items until the remaining equipment fits.
                    var fold = active.Where(c => EquipmentSlotValidator.UsedHands(new[] { c.Definition }) > 0 && !HasCursedThingy(c.Id))
                        .OrderBy(c => BotItemScore(c.Id)).ToArray();
                    for (int count = 1; count <= fold.Length; count++)
                        if (TryApplyBotCommand(character.Id, new MatchCommand(MatchCommandKind.SelectHandItems,
                            cards: fold.Take(count).Select(c => new MatchCardSelection(c.Id)).ToArray()))) return true;
                    return false;
                }
            }
            return false;
        }
    }
}
