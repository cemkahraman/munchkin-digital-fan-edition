using System.Linq;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        public BotDifficulty LocalBotDifficulty { get; set; } = BotDifficulty.Medium;

        // Runs only on the authority, for permanent bots and voted temporary takeovers.
        public bool TryStepLocalBot()
        {
            if (_characters == null || IsReconnectPaused)
                return false;
            if (TryStepDeckChoiceBot() || TryStepEscapeBot() || TryStepMandatoryBotChoice()) return true;
            if (_pendingThiefRoll != null && IsBotControlled(_pendingThiefRoll.Thief))
                return TryApplyBotCommand(_pendingThiefRoll.Thief, new MatchCommand(MatchCommandKind.ResolveThiefRoll,
                    value: _pendingThiefRoll.Die, seed: (ulong)_pendingThiefRoll.Revision));
            if (_pendingExtraSplit != null)
            {
                var split = _pendingExtraSplit;
                if (IsBotControlled(split.Helper) && !split.HelperAccepted)
                {
                    bool accept = split.ProposedHelperExtra >= 1 || _characters[split.Helper].IsElf || split.ExtraTreasures == 0;
                    if (accept)
                        return TryApplyBotCommand(split.Helper, new MatchCommand(MatchCommandKind.RespondExtraTreasureSplit, value: 1, seed: (ulong)split.Revision));
                    int ask = System.Math.Max(1, split.ExtraTreasures / 2);
                    return TryApplyBotCommand(split.Helper, new MatchCommand(MatchCommandKind.ProposeExtraTreasureSplit, value: ask, seed: (ulong)split.Revision));
                }
                if (IsBotControlled(split.Owner) && !split.OwnerAccepted)
                    return TryApplyBotCommand(split.Owner, new MatchCommand(MatchCommandKind.RespondExtraTreasureSplit, value: 1, seed: (ulong)split.Revision));
                return false;
            }
            if (_pendingHelper.HasValue && IsBotControlled(_pendingHelper.Value) &&
                CurrentTurnPhase == TurnPhase.CombatSubflow && _combat?.Stage == CombatStage.Decision)
            {
                PlayerId botHelper = _pendingHelper.Value;
                bool accept = _pendingTreasureOffer >= 1 || _characters[botHelper].IsElf || _combat.Treasures == 0;
                return TryApplyBotCommand(botHelper, new MatchCommand(MatchCommandKind.RespondCombatHelp, value: accept ? 1 : 0));
            }
            if (CurrentTurnPhase == TurnPhase.CharacterPreparation)
                return TryPrepareNextBot();
            if (TryStepTradeBot()) return true;
            if (_pendingTrade != null && IsBotControlled(_pendingTrade.To) &&
                CurrentTurnPhase is not (TurnPhase.CombatSubflow or TurnPhase.DeathLooting))
            {
                int offeredScore = BotItemScore(_pendingTrade.OfferedCard);
                int requestedScore = BotItemScore(_pendingTrade.RequestedCard);
                bool accept = offeredScore >= requestedScore;
                if (TryApplyBotCommand(_pendingTrade.To, new MatchCommand(MatchCommandKind.RespondTrade, value: accept ? 1 : 0)))
                    return true;
            }
            if (CurrentTurnPhase == TurnPhase.DeathLooting &&
                _deathLooting?.CurrentPicker is PlayerId picker &&
                IsBotControlled(picker) &&
                _deathLooting.LootPool.Count > 0)
            {
                var best = _deathLooting.LootPool
                    .Select(id => _deck.TryGetCard(id, out var c) ? c : null)
                    .Where(c => c != null)
                    .OrderByDescending(c => c.Definition.GoldValue ?? 0)
                    .FirstOrDefault();
                if (best != null && TryApplyBotCommand(picker, new MatchCommand(MatchCommandKind.TakeDeathLoot, best.Id)))
                    return true;
            }
            if (CurrentTurnPhase == TurnPhase.CombatSubflow &&
                _combat?.Stage is CombatStage.VictoryWindow or CombatStage.EscapeWindow)
            {
                foreach (var seat in Lobby.Seats)
                {
                    if (!IsBotControlled(seat.Id) || seat.Id == _combat.Owner || seat.Id == _combatHelper ||
                        IsAwaitingRespawn(seat.Id) || _victoryPassed.Contains(seat.Id))
                        continue;
                    if (_combat.Stage == CombatStage.EscapeWindow && LocalBotDifficulty == BotDifficulty.Hard &&
                        Munchkin.Feature.Combat.SingleMonsterRules.Escapes(_combat.Die, _combat.EscapeModifier))
                    {
                        var glue = _deck.Cards.FirstOrDefault(c => c.OwnerId == seat.Id && c.Zone == CardZone.InHand &&
                            c.Definition.SpecialHandlerId == "flask_of_glue_reroll");
                        if (glue != null && TryApplyBotCommand(seat.Id, new MatchCommand(MatchCommandKind.ModifyEscapeDie, glue.Id, value: 0)))
                            return true;
                    }
                    if (_combat.Stage == CombatStage.VictoryWindow && LocalBotDifficulty == BotDifficulty.Hard)
                    {
                        var wm = _deck.Cards.FirstOrDefault(c => c.OwnerId == seat.Id && c.Zone == CardZone.InHand &&
                            c.Definition.SpecialHandlerId == "wandering_monster");
                        if (wm != null)
                        {
                            var handMonster = _deck.Cards.FirstOrDefault(c => c.OwnerId == seat.Id && c.Zone == CardZone.InHand &&
                                c.Definition.Category == CardCategory.Monster &&
                                c.Definition.MonsterData != null &&
                                (_combat.MonsterPower + c.Definition.MonsterData.MonsterLevel) >= _combat.PlayerPower);
                            if (handMonster != null && TryApplyBotCommand(seat.Id,
                                new MatchCommand(MatchCommandKind.PlayCombatCard, wm.Id, handMonster.Id, value: 1)))
                                return true;
                        }
                        if (_characters.TryGetValue(seat.Id, out var botChar) && botChar.Classes.Contains("thief") &&
                            (_combat.PlayerPower - 2) <= _combat.MonsterPower)
                        {
                            var botHand = _deck.Cards.Where(c => c.OwnerId == seat.Id && c.Zone == CardZone.InHand).ToArray();
                            if (botHand.Length >= 2 && TryApplyBotCommand(seat.Id,
                                new MatchCommand(MatchCommandKind.UseClassAbility, botHand[0].Id, target: _combat.Owner,
                                    value: (int)ClassAbilityKind.ThiefBackstab)))
                                return true;
                        }
                        var disrupt = _deck.Cards.FirstOrDefault(c => c.OwnerId == seat.Id && c.Zone == CardZone.InHand &&
                            ((c.Definition.Category == CardCategory.Enhancer && c.Definition.EnhancerData != null &&
                              c.Definition.EnhancerData.MonsterLevelDelta > 0 && string.IsNullOrEmpty(c.Definition.SpecialHandlerId)) ||
                             (c.Definition.Category == CardCategory.OneShot && c.Definition.TimingWindow == CardTimingWindow.AnyCombat &&
                              string.IsNullOrEmpty(c.Definition.SpecialHandlerId) && c.Definition.Bonus != null && c.Definition.Bonus.BaseBonus > 0)));
                        if (disrupt != null && TryApplyBotCommand(seat.Id, new MatchCommand(MatchCommandKind.PlayCombatCard, disrupt.Id, value: 1)))
                            return true;
                    }
                    if (TryApplyBotCommand(seat.Id, new MatchCommand(MatchCommandKind.RespondCombatVictory, value: 0)))
                        return true;
                }
            }
            if (!(ActiveTurnPlayer is PlayerId bot) || !IsBotControlled(bot))
                return false;
            switch (CurrentTurnPhase)
            {
                case TurnPhase.StartOfTurnPrep:
                    if (LocalBotDifficulty == BotDifficulty.Hard && TryBotUpgradeLevel(bot))
                        return true;
                    foreach (var item in _deck.Cards.Where(c => c.OwnerId == bot && c.Zone == CardZone.InHand &&
                                 c.Definition.Category == CardCategory.Equipment &&
                                 Munchkin.Feature.Combat.SingleMonsterRules.SupportsAutomaticEquipment(c.Definition)).ToArray())
                        if (TryApplyBotCommand(bot, new MatchCommand(MatchCommandKind.Equip, item.Id)))
                            return true;
                    return TryApplyBotCommand(bot, new MatchCommand(MatchCommandKind.KickDoor));
                case TurnPhase.KickOpenTheDoor: return TryApplyBotCommand(bot, new MatchCommand(MatchCommandKind.ResolveDoor));
                case TurnPhase.LookForTroubleOrLootTheRoom: return TryApplyBotCommand(bot, new MatchCommand(MatchCommandKind.LootRoom));
                case TurnPhase.PostActionAndTradeGate:
                    if (LocalBotDifficulty == BotDifficulty.Hard && TryBotUpgradeLevel(bot))
                        return true;
                    return TryApplyBotCommand(bot, new MatchCommand(MatchCommandKind.EndTurn));
                case TurnPhase.CombatSubflow:
                    if (_combat?.Stage != CombatStage.Decision) return false;
                    if (!_combat.CanWin && LocalBotDifficulty != BotDifficulty.Easy)
                    {
                        var potion = _deck.Cards.FirstOrDefault(c => c.OwnerId == bot && c.Zone == CardZone.InHand &&
                            c.Definition.Category == CardCategory.OneShot &&
                            c.Definition.TimingWindow == CardTimingWindow.AnyCombat &&
                            string.IsNullOrEmpty(c.Definition.SpecialHandlerId) &&
                            c.Definition.Bonus != null && c.Definition.Bonus.BaseBonus > 0 &&
                            ((_combat.PlayerPower + c.Definition.Bonus.BaseBonus) > _combat.MonsterPower ||
                             (_combat.WinsTies && (_combat.PlayerPower + c.Definition.Bonus.BaseBonus) == _combat.MonsterPower)));
                        if (potion != null && TryApplyBotCommand(bot, new MatchCommand(MatchCommandKind.PlayCombatCard, potion.Id, value: 0)))
                            return true;
                        if (TryBotLosingCombatTactic(bot))
                            return true;
                    }
                    return TryApplyBotCommand(bot,
                        new MatchCommand(_combat.CanWin ? MatchCommandKind.ClaimCombatVictory : MatchCommandKind.RunAway,
                            value: _combat.EncounterId));
                case TurnPhase.Charity:
                    int excess = CharityPhaseResolver.CountExcess(_deck.Cards, bot, _characters[bot].IsDwarf);
                    var lowest = _characters.Values.Where(c => !IsAwaitingRespawn(c.Id))
                        .OrderBy(c => c.Level).ThenBy(c => c.Id.Value).First();
                    PlayerId? recipient = lowest.Level == _characters[bot].Level ? (PlayerId?)null : lowest.Id;
                    var gifts = _deck.Cards.Where(c => c.OwnerId == bot && c.Zone == CardZone.InHand)
                        .Take(excess).Select(c => new MatchCardSelection(c.Id, recipient)).ToArray();
                    return TryApplyBotCommand(bot, new MatchCommand(MatchCommandKind.Charity, cards: gifts));
                default: return false;
            }
        }

        private int BotItemScore(CardInstanceId id)
        {
            if (id.Value == 0 || !_deck.TryGetCard(id, out CardInstance card))
                return 0;
            return (card.Definition.GoldValue ?? 0) + ((card.Definition.Bonus?.BaseBonus ?? 0) * 200);
        }

        private bool TryBotLosingCombatTactic(PlayerId bot)
        {
            var botHand = _deck.Cards.Where(c => c.OwnerId == bot && c.Zone == CardZone.InHand).ToArray();
            var activeMonsters = _deck.Cards
                .Where(c => c.Zone == CardZone.InCombat && c.Definition.Category == CardCategory.Monster &&
                    c.Definition.MonsterData != null)
                .ToArray();

            if (_characters.TryGetValue(bot, out var botState) && botState.Classes.Contains("wizard") && botHand.Length >= 3)
            {
                var richMonster = activeMonsters.FirstOrDefault(m => m.Definition.MonsterData.TreasuresReward >= 2);
                if (richMonster != null && TryApplyBotCommand(bot,
                    new MatchCommand(MatchCommandKind.UseClassAbility, richMonster.Id, value: (int)ClassAbilityKind.WizardCharm)))
                    return true;
            }

            var illusion = botHand.FirstOrDefault(c => c.Definition.SpecialHandlerId == "illusion_swap_monster");
            if (illusion != null)
            {
                var weakMonster = botHand.FirstOrDefault(c => c.Definition.Category == CardCategory.Monster &&
                    c.Definition.MonsterData != null && c.Definition.MonsterData.MonsterLevel < _combat.PlayerPower);
                if (weakMonster != null && TryApplyBotCommand(bot,
                    new MatchCommand(MatchCommandKind.PlayCombatCard, illusion.Id, weakMonster.Id, value: 1)))
                    return true;
            }

            if (LocalBotDifficulty == BotDifficulty.Hard)
            {
                var transferral = botHand.FirstOrDefault(c => c.Definition.SpecialHandlerId == "transferral_potion");
                if (transferral != null)
                {
                    var topOpp = _characters.Values
                        .Where(c => c.Id != bot && !IsAwaitingRespawn(c.Id))
                        .OrderByDescending(c => c.Level)
                        .FirstOrDefault();
                    if (topOpp != null && TryApplyBotCommand(bot,
                        new MatchCommand(MatchCommandKind.PlayCombatCard, transferral.Id, target: topOpp.Id, value: 1)))
                        return true;
                }
            }

            if (activeMonsters.Any(m => m.Definition.SpecialHandlerId == "pitbull_discard_pole_for_auto_escape"))
            {
                var pole = _deck.Cards.FirstOrDefault(c => c.OwnerId == bot &&
                    c.Zone is (CardZone.Equipped or CardZone.InBackpack or CardZone.InHand) &&
                    CardDefinition.IsPitbullPoleOrStaff(c.Definition.CardId));
                if (pole != null && TryApplyBotCommand(bot,
                    new MatchCommand(MatchCommandKind.UseClassAbility, pole.Id, value: (int)ClassAbilityKind.MonsterSpecialAction)))
                    return true;
            }

            if (activeMonsters.Length > 0 && activeMonsters.All(m => m.Definition.MonsterData.MonsterLevel <= 8))
            {
                var rat = _deck.Cards.FirstOrDefault(c => c.OwnerId == bot &&
                    c.Zone is (CardZone.Equipped or CardZone.InBackpack) &&
                    c.Definition.SpecialHandlerId == "rat_on_a_stick_escape_lte_8");
                if (rat != null && TryApplyBotCommand(bot,
                    new MatchCommand(MatchCommandKind.UseClassAbility, rat.Id, value: (int)ClassAbilityKind.MonsterSpecialAction)))
                    return true;
            }

            var autoEsc = botHand.FirstOrDefault(c => c.Definition.Category == CardCategory.OneShot &&
                c.Definition.SpecialHandlerId is ("auto_escape_unblockable_1_or_2" or "auto_escape_1_or_2"));
            if (autoEsc != null && TryApplyBotCommand(bot, new MatchCommand(MatchCommandKind.PlayCombatCard, autoEsc.Id, value: 0)))
                return true;

            return false;
        }

        private bool TryBotUpgradeLevel(PlayerId bot)
        {
            if (!_characters.TryGetValue(bot, out var state) || state.Level >= LevelResolver.WinningLevel - 1)
                return false;
            var gual = _deck.Cards.FirstOrDefault(c => c.OwnerId == bot && c.Zone == CardZone.InHand &&
                c.Definition.Category == CardCategory.GoUpLevel && string.IsNullOrEmpty(c.Definition.SpecialHandlerId));
            if (gual != null && TryApplyBotCommand(bot, new MatchCommand(MatchCommandKind.PlayGoUpLevel, gual.Id)))
                return true;

            var sellable = _deck.Cards.Where(c => c.OwnerId == bot &&
                    c.Zone is CardZone.InHand or CardZone.InBackpack &&
                    (c.Definition.GoldValue ?? 0) > 0 && !HasCursedThingy(c.Id) &&
                    _tradeObligations?.IsCardSoftLocked(c.Id) != true)
                .OrderBy(c => c.Definition.GoldValue.Value).ToArray();
            int sum = 0;
            var bundle = new System.Collections.Generic.List<MatchCardSelection>();
            foreach (var card in sellable)
            {
                bundle.Add(new MatchCardSelection(card.Id));
                sum += card.Definition.GoldValue.Value;
                if (sum >= LevelResolver.GoldPerLevel)
                    break;
            }
            return sum >= LevelResolver.GoldPerLevel &&
                TryApplyBotCommand(bot, new MatchCommand(MatchCommandKind.SellItems, cards: bundle));
        }
    }
}
