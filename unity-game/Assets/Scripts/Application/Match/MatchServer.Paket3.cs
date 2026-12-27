using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Core.Character;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        private readonly HashSet<PlayerId> _chickenOnHead = new HashSet<PlayerId>();
        private readonly HashSet<PlayerId> _malignMirror = new HashSet<PlayerId>();
        private readonly HashSet<PlayerId> _noHelperCurse = new HashSet<PlayerId>();
        private readonly HashSet<PlayerId> _noFootwearCurse = new HashSet<PlayerId>();
        private readonly HashSet<PlayerId> _noTreasureCurse = new HashSet<PlayerId>();
        private readonly HashSet<PlayerId> _necrophobiaCurse = new HashSet<PlayerId>();
        private readonly HashSet<PlayerId> _tinyHandsCurse = new HashSet<PlayerId>();

        internal ActiveCurseFlags GetActiveCurses(PlayerId player)
        {
            ActiveCurseFlags flags = ActiveCurseFlags.None;
            if (_chickenOnHead.Contains(player)) flags |= ActiveCurseFlags.ChickenOnHead;
            if (_malignMirror.Contains(player)) flags |= ActiveCurseFlags.MalignMirror;
            if (_noHelperCurse.Contains(player)) flags |= ActiveCurseFlags.NoHelper;
            if (_noFootwearCurse.Contains(player)) flags |= ActiveCurseFlags.NoFootwear;
            if (_noTreasureCurse.Contains(player)) flags |= ActiveCurseFlags.NoTreasure;
            if (_necrophobiaCurse.Contains(player)) flags |= ActiveCurseFlags.Necrophobia;
            if (_tinyHandsCurse.Contains(player)) flags |= ActiveCurseFlags.TinyHands;
            if (_characters != null && _characters.TryGetValue(player, out CharacterState ch) &&
                (ch.PendingCombatPenalty != 0 || ch.ActiveCombatPenalty != 0))
                flags |= ActiveCurseFlags.GenderPenalty;
            if (_noHandItemsNextCombat.Contains(player)) flags |= ActiveCurseFlags.NoHandItemsNextCombat;
            return flags;
        }

        public static bool IsSupportedCurse(CardDefinition definition) =>
            definition != null && definition.Category == CardCategory.Curse;

        private readonly Dictionary<PlayerId, int> _halflingSaleTurn = new Dictionary<PlayerId, int>();

        public bool CanUseHalflingSale(PlayerId requester) => _turn != null && _characters != null &&
            _turn.ActivePlayer == requester && _characters.TryGetValue(requester, out var character) &&
            character.Races.Contains("halfling") && _halflingSaleTurn.GetValueOrDefault(requester) != _turn.TurnNumber &&
            _turn.Phase is TurnPhase.StartOfTurnPrep or TurnPhase.KickOpenTheDoor or
                TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate;

        public bool TrySellItems(PlayerId requester, IReadOnlyList<CardInstanceId> cardIds, CardInstanceId doubledItem = default)
        {
            if (_turn == null || _characters == null || !CanControlSeat(requester) || IsAwaitingRespawn(requester) ||
                _turn.ActivePlayer != requester ||
                _turn.Phase is not (TurnPhase.StartOfTurnPrep or TurnPhase.KickOpenTheDoor or
                    TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate) ||
                cardIds == null || cardIds.Count == 0)
                return false;

            var unique = new HashSet<CardInstanceId>();
            var cards = new List<CardInstance>(cardIds.Count);
            int totalGold = 0;
            foreach (CardInstanceId id in cardIds)
            {
                if (id.Value == 0 || !unique.Add(id) ||
                    !_deck.TryGetCard(id, out CardInstance card) ||
                    card.OwnerId != requester ||
                    card.Zone is not (CardZone.InHand or CardZone.Equipped or CardZone.InBackpack) ||
                    !card.Definition.GoldValue.HasValue || card.Definition.GoldValue.Value <= 0 ||
                    _tradeObligations?.IsCardSoftLocked(id) == true ||
                    HasCursedThingy(id))
                    return false;

                totalGold += card.Definition.GoldValue.Value;
                cards.Add(card);
            }

            CharacterState state = _characters[requester];
            if (doubledItem.Value != 0)
            {
                if (!state.Races.Contains("halfling") || _halflingSaleTurn.GetValueOrDefault(requester) == _turn.TurnNumber ||
                    !unique.Contains(doubledItem))
                    return false;
                totalGold += cards.Single(card => card.Id == doubledItem).Definition.GoldValue.Value;
            }
            if (!LevelResolver.TryResolveSale(state.Level, totalGold, out int newLevel))
                return false;

            var context = new CharacterActionContext(_turn.ActivePlayer, _turn.Phase);
            foreach (CardInstance card in cards)
            {
                bool moved = card.Zone == CardZone.Equipped
                    ? _equipment.TryRemoveEquipped(state, card.Id, in context, forced: true, forcedReason: CardZoneChangeReason.Sold)
                    : _deck.TryMove(card.Id, CardZone.InDiscard, null);
                if (!moved)
                    return false;
            }

            if (doubledItem.Value != 0) _halflingSaleTurn[requester] = _turn.TurnNumber;
            int gained = newLevel - state.Level;
            state.SetResolvedLevel(newLevel);
            string actorName = SeatDisplayName(requester);
            ActionNotice = $"{actorName} {totalGold} altınlık eşya satarak +{gained} seviye kazandı (Sv. {newLevel}).";
            return RecordAcceptedAction(requester, true);
        }

        private IReadOnlyList<CardDefinition> ActiveProtectionCards(PlayerId target)
        {
            var identity = _characters[target].BonusIdentity;
            return _deck.Cards.Where(card => card.OwnerId == target && card.Zone == CardZone.Equipped &&
                    card.Definition.Category == CardCategory.Equipment && !HasCursedThingy(card.Id) &&
                    (_cheats.IsCheated(card.Id) || _hirelings.IsCarried(card.Id) ||
                     CardBonusCalculator.RestrictionsMet(card.Definition, in identity)))
                .Select(card => card.Definition).ToArray();
        }

        private bool HasActiveProtection(PlayerId target, string handler) =>
            ActiveProtectionCards(target).Any(card => card.SpecialHandlerId == handler);

        private bool ValidateChosenCurseTarget(CardDefinition curse, PlayerId target, ref CardInstanceId selected)
        {
            if (!CurseTargetRules.RequiresCardTarget(curse)) return selected.Value == 0;
            var candidates = _deck.Cards.Where(card => card.OwnerId == target &&
                CurseTargetRules.Matches(curse, card.Definition, card.Zone, HasCursedThingy(card.Id))).ToArray();
            if (curse.CardId == "base_truly_obnoxious_curse" && candidates.Length > 0)
            {
                var identity = _characters[target].BonusIdentity;
                int Power(CardInstance card) => CalculateCardBonus(card.Definition, in identity,
                    hasCursedThingy: HasCursedThingy(card.Id), attachedEnhancerBonus: _enhancers.GetAttachedBonus(card.Id));
                int highest = candidates.Max(Power);
                candidates = candidates.Where(card => Power(card) == highest).ToArray();
            }
            // A sole legal target is unambiguous for existing callers. The UI always offers a choice.
            if (selected.Value == 0)
            {
                if (candidates.Length > 1) return false;
                if (candidates.Length == 1) selected = candidates[0].Id;
                return true;
            }
            var wanted = selected;
            return candidates.Any(card => card.Id == wanted);
        }

        public bool TryPlayCurse(PlayerId requester, CardInstanceId cardId, PlayerId target, CardInstanceId chosenTarget = default)
        {
            if (_turn == null || _characters == null || !CanControlSeat(requester) || IsAwaitingRespawn(requester) ||
                _settlingCombat || IsOrcCursePending || IsTreasureDrawPending ||
                _turn.Phase is not (TurnPhase.StartOfTurnPrep or TurnPhase.KickOpenTheDoor or
                    TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.CombatSubflow or
                    TurnPhase.PostActionAndTradeGate or TurnPhase.Charity) ||
                !_characters.ContainsKey(target) || IsAwaitingRespawn(target) ||
                !_deck.TryGetCard(cardId, out CardInstance card) ||
                card.OwnerId != requester || card.Zone != CardZone.InHand ||
                card.Definition.Category != CardCategory.Curse)
                return false;

            if (!ValidateChosenCurseTarget(card.Definition, target, ref chosenTarget))
                return false;
            bool isGlobalFinalWeek = card.Definition.CardId == "db_new_edition_rules" ||
                card.Definition.SpecialHandlerId == "curse_new_edition_rules";
            bool protectedTarget = !isGlobalFinalWeek && requester != target &&
                CurseOriginFilter.IsBlocked(CurseOrigin.PlayerPlayed, ActiveProtectionCards(target));
            PlayerId orcOrTarget = target;
            bool targetIsOrc;
            if (isGlobalFinalWeek)
            {
                CharacterState affectedOrc = _characters.Values.FirstOrDefault(c =>
                    !IsAwaitingRespawn(c.Id) && c.Races.Contains("orc") && c.Level > 1 &&
                    (requester == c.Id || !CurseOriginFilter.IsBlocked(CurseOrigin.PlayerPlayed, ActiveProtectionCards(c.Id))));
                targetIsOrc = affectedOrc != null;
                if (affectedOrc != null) orcOrTarget = affectedOrc.Id;
            }
            else
            {
                targetIsOrc = _characters[target].Races.Contains("orc") && _characters[target].Level > 1;
            }
            bool anyWishingRing = _deck.Cards.Any(c => c.Zone == CardZone.InHand && c.OwnerId.HasValue &&
                !IsAwaitingRespawn(c.OwnerId.Value) && c.Definition.SpecialHandlerId == "cancel_any_curse");
            if (!protectedTarget && (targetIsOrc || anyWishingRing))
                return BeginOrcCurse(requester, orcOrTarget, cardId, chosenTarget);
            if (!TryApplyCurseEffect(card, requester, target, out string notice, chosenTarget, CurseOrigin.PlayerPlayed))
            {
                ActionNotice = card.Definition.TitleTr + " etkisi bu pakette desteklenmiyor.";
                return false;
            }

            if (!_deck.TryMove(cardId, CardZone.InDiscard, null))
                return false;

            return CompletePlayerCurseResolution(requester, notice);
        }

        private bool CompletePlayerCurseResolution(PlayerId requester, string notice)
        {
            if (_turn.Phase == TurnPhase.CombatSubflow && _combat != null)
            {
                BeginSingleCombat(refresh: true);
                if (_combat.Stage == CombatStage.VictoryWindow && !_combat.CanWin)
                {
                    _reactions = null;
                    SetCombatStage(CombatStage.Decision, notice: notice + " Zafer iptal edildi!");
                }
                else
                {
                    SetCombatStage(_combat.Stage, notice: notice);
                }
            }
            else
            {
                ActionNotice = notice;
                if (_turn.Phase == TurnPhase.Charity)
                    _turn.TryFinishCharity(_turn.ActivePlayer, _characters[_turn.ActivePlayer].IsDwarf);
            }

            return RecordAcceptedAction(requester, true);
        }

        private bool TryApplyCurseEffect(CardInstance curse, PlayerId source, PlayerId target, out string notice,
            CardInstanceId chosenTarget = default, CurseOrigin origin = CurseOrigin.KickOpenDoor)
        {
            notice = string.Empty;
            CardDefinition def = curse.Definition;
            if (!IsSupportedCurse(def) || !_characters.TryGetValue(target, out CharacterState targetState))
                return false;

            string targetName = SeatDisplayName(target);
            string title = def.TitleTr;
            var context = new CharacterActionContext(_turn.ActivePlayer, _turn.Phase);
            if (def.CardId == "db_new_edition_rules" || def.SpecialHandlerId == "curse_new_edition_rules")
            {
                int affected = 0;
                int blocked = 0;
                foreach (CharacterState seat in _characters.Values.Where(c => !IsAwaitingRespawn(c.Id)).ToArray())
                {
                    if ((origin != CurseOrigin.PlayerPlayed || source != seat.Id) &&
                        CurseOriginFilter.IsBlocked(origin, ActiveProtectionCards(seat.Id)))
                    {
                        blocked++;
                        continue;
                    }
                    seat.SetResolvedLevel(Math.Max(1, seat.Level - 1));
                    affected++;
                }
                notice = blocked > 0
                    ? $"{title}: {affected} oyuncu 1 seviye kaybetti ({blocked} koruyucu eşya ile engelledi)."
                    : $"{title}: Tüm canlı oyuncular ({affected}) 1 seviye kaybetti!";
                return true;
            }
            if ((origin != CurseOrigin.PlayerPlayed || source != target) &&
                CurseOriginFilter.IsBlocked(origin, ActiveProtectionCards(target)))
            {
                notice = $"{targetName} üzerindeki koruyucu eşya {title} lanetini engelledi.";
                return true;
            }

            if (def.CardId == "base_lose_a_level")
            {
                int prev = targetState.Level;
                targetState.SetResolvedLevel(Math.Max(1, prev - 1));
                notice = $"{targetName} üzerinde {title}: Seviye {prev} → {targetState.Level}.";
                return true;
            }
            if (def.CardId == "base_duck_of_doom")
            {
                int prev = targetState.Level;
                targetState.SetResolvedLevel(Math.Max(1, prev - 2));
                notice = $"{targetName} üzerinde {title}: Seviye {prev} → {targetState.Level}.";
                return true;
            }
            if (def.CardId == "base_change_sex" || def.SpecialHandlerId == "curse_change_gender_minus_5")
            {
                if (!TryApplyGenderCurse(target))
                    return false;
                notice = $"{targetName} üzerinde {title}: Cinsiyet değişti (-5 savaş cezası).";
                return true;
            }
            if (def.CardId == "base_lose_headgear")
            {
                _chickenOnHead.Remove(target);
                return ApplySlotCurse(targetState, CardSlot.Head, context, title, targetName, "miğfer", out notice, chosenTarget);
            }
            if (def.CardId == "base_lose_armor")
                return ApplySlotCurse(targetState, CardSlot.Armor, context, title, targetName, "zırh", out notice, chosenTarget);
            if (def.CardId == "base_lose_footgear")
                return ApplySlotCurse(targetState, CardSlot.Footwear, context, title, targetName, "ayakkabı", out notice, chosenTarget);
            if (def.CardId is "base_lose_a_big_item" or "db_lose_a_big_item")
                return ApplyEquipmentFilterCurse(targetState, c => c.Definition.Category == CardCategory.Equipment && c.Definition.IsBig,
                    includeBackpack: true, context, title, targetName, "büyük eşya", out notice, chosenTarget);
            if (def.CardId is "base_lose_a_small_item" or "db_lose_a_small_item")
                return ApplyEquipmentFilterCurse(targetState, c => c.Definition.Category == CardCategory.Equipment && !c.Definition.IsBig,
                    includeBackpack: true, context, title, targetName, "küçük eşya", out notice, chosenTarget);
            if (def.CardId == "base_truly_obnoxious_curse")
                return ApplyEquipmentFilterCurse(targetState, c => c.Definition.Category == CardCategory.Equipment,
                    includeBackpack: false, context, title, targetName, "en güçlü eşya", out notice, chosenTarget);
            if (def.CardId == "base_lose_your_class")
                return ApplyIdentityCurse(target, CardCategory.Class, title, targetName, "sınıf", out notice, chosenTarget);
            if (def.CardId == "base_lose_your_race")
                return ApplyIdentityCurse(target, CardCategory.Race, title, targetName, "ırk", out notice, chosenTarget);
            if (def.CardId == "base_lose_two_cards")
            {
                var order = _seatOrder ?? Lobby.Seats.Select(s => s.Id).ToArray();
                int idx = Array.IndexOf(order, target);
                PlayerId? left = null;
                PlayerId? right = null;
                if (idx >= 0 && order.Length > 1)
                {
                    for (int step = 1; step < order.Length; step++)
                    {
                        PlayerId cand = order[(idx + step) % order.Length];
                        if (cand != target && !IsAwaitingRespawn(cand)) { left = cand; break; }
                    }
                    for (int step = 1; step < order.Length; step++)
                    {
                        PlayerId cand = order[(idx - step + order.Length) % order.Length];
                        if (cand != target && !IsAwaitingRespawn(cand)) { right = cand; break; }
                    }
                }
                var hand = _deck.Cards.Where(c => c.OwnerId == target && c.Zone == CardZone.InHand)
                    .OrderBy(c => c.Id.Value).Take(2).ToArray();
                if (hand.Length == 0)
                {
                    notice = $"{targetName} üzerinde {title}: Elde çekilecek kart yoktu.";
                    return true;
                }
                int moved = 0;
                if (left.HasValue && _deck.TryMove(hand[0].Id, CardZone.InHand, left.Value)) moved++;
                else if (_deck.TryMove(hand[0].Id, CardZone.InDiscard, null)) moved++;
                if (hand.Length > 1)
                {
                    if (right.HasValue && _deck.TryMove(hand[1].Id, CardZone.InHand, right.Value)) moved++;
                    else if (_deck.TryMove(hand[1].Id, CardZone.InDiscard, null)) moved++;
                }
                string leftName = left.HasValue ? SeatDisplayName(left.Value) : "ıskarta";
                string rightName = right.HasValue ? SeatDisplayName(right.Value) : "ıskarta";
                notice = moved == 1
                    ? $"{targetName} üzerinde {title}: Solundaki ({leftName}) oyuncu elinden 1 kart çekti."
                    : $"{targetName} üzerinde {title}: Önce solundaki ({leftName}), sonra sağındaki ({rightName}) oyuncu elinden 1'er kart çekti.";
                return true;
            }
            if (def.CardId == "db_cursed_thingy" || def.SpecialHandlerId == "curse_cursed_thingy")
            {
                CardInstance item = _deck.Cards.Where(c => c.OwnerId == target && c.Zone == CardZone.Equipped &&
                        c.Definition.Category == CardCategory.Equipment && !HasCursedThingy(c.Id))
                    .OrderBy(c => c.Id.Value).FirstOrDefault(c => chosenTarget.Value == 0 || c.Id == chosenTarget);
                if (item != null)
                {
                    if (!TryApplyCursedThingy(item.Id)) return false;
                    _equipment.Reconcile(targetState);
                    UpdateCombatChoice(true);
                    InvalidateTradeDelivery(item.Id, "Lanet nedeniyle teslim edilemedi.");
                    notice = $"{targetName} üzerinde {title}: {item.Definition.TitleTr} lanetlendi (bonus/özellik 0).";
                }
                else
                {
                    notice = $"{targetName} üzerinde {title}: Lanetlenecek eşya yoktu.";
                }
                return true;
            }
            if (def.CardId == "base_change_race")
                return ApplyChangeIdentityCurse(target, CardCategory.Race, title, targetName, "ırk", out notice, chosenTarget);
            if (def.CardId == "base_change_class")
                return ApplyChangeIdentityCurse(target, CardCategory.Class, title, targetName, "sınıf", out notice, chosenTarget);
            if (def.CardId == "base_chicken_on_your_head" || def.SpecialHandlerId == "curse_chicken_on_head_minus_1_dice")
            {
                _chickenOnHead.Add(target);
                notice = $"{targetName} üzerinde {title}: Kaçış zarlarına -1 uygulanacak.";
                return true;
            }
            if (def.CardId == "base_income_tax" || def.SpecialHandlerId == "curse_income_tax")
            {
                CardInstance chosen = _deck.Cards.Where(c => c.OwnerId == target &&
                        c.Zone is CardZone.Equipped or CardZone.InBackpack &&
                        (c.Definition.GoldValue ?? 0) > 0)
                    .OrderByDescending(c => c.Definition.GoldValue.Value)
                    .ThenBy(c => c.Id.Value)
                    .FirstOrDefault(c => chosenTarget.Value == 0 || c.Id == chosenTarget);
                int tax = chosen?.Definition.GoldValue ?? 0;
                if (chosen != null)
                {
                    if (chosen.Zone == CardZone.Equipped)
                        _equipment.TryRemoveEquipped(targetState, chosen.Id, in context, forced: true, forcedReason: CardZoneChangeReason.Curse);
                    else
                        _deck.TryMove(chosen.Id, CardZone.InDiscard, null);
                }
                if (tax > 0)
                {
                    foreach (CharacterState other in _characters.Values.Where(c => c.Id != target && !IsAwaitingRespawn(c.Id)).ToArray())
                    {
                        var gear = _deck.Cards.Where(c => c.OwnerId == other.Id &&
                                c.Zone is CardZone.Equipped or CardZone.InBackpack &&
                                (c.Definition.GoldValue ?? 0) > 0)
                            .OrderByDescending(c => c.Definition.GoldValue.Value).ToArray();
                        int paid = 0;
                        foreach (CardInstance g in gear)
                        {
                            if (g.Zone == CardZone.Equipped)
                                _equipment.TryRemoveEquipped(other, g.Id, in context, forced: true, forcedReason: CardZoneChangeReason.Curse);
                            else
                                _deck.TryMove(g.Id, CardZone.InDiscard, null);
                            paid += g.Definition.GoldValue.Value;
                            if (paid >= tax) break;
                        }
                        if (paid < tax)
                            other.SetResolvedLevel(Math.Max(1, other.Level - 1));
                    }
                }
                notice = tax == 0
                    ? $"{targetName} üzerinde {title}: Vergi doğmadı."
                    : $"{targetName} üzerinde {title}: {tax} altınlık vergi uygulandı.";
                return true;
            }
            if (def.CardId == "base_malign_mirror")
            {
                _malignMirror.Add(target);
                notice = $"{targetName} üzerinde {title}: Bir sonraki savaşta zırh dışı eşyalar bonus vermeyecek.";
                return true;
            }
            if (def.CardId == "db_b_o")
            {
                _noHelperCurse.Add(target);
                if (_turn.Phase == TurnPhase.CombatSubflow && _combat?.Owner == target && _combatHelper.HasValue)
                {
                    _combatHelper = null;
                    _combatHelperTreasureShare = 0;
                }
                notice = $"{targetName} üzerinde {title}: Bu/sonraki savaşta yardımcı alınamaz.";
                return true;
            }
            if (def.CardId == "db_big_feet" || def.SpecialHandlerId == "curse_disable_footwear_slot")
            {
                _noFootwearCurse.Add(target);
                return ApplySlotCurse(targetState, CardSlot.Footwear, context, title, targetName, "ayakkabı", out notice, chosenTarget);
            }
            if (def.CardId == "db_fools_gold")
            {
                _noTreasureCurse.Add(target);
                notice = $"{targetName} üzerinde {title}: Bu/sonraki savaştan hazine alınamayacak.";
                return true;
            }
            if (def.CardId == "db_generosity")
            {
                var opponents = _characters.Values.Where(c => c.Id != target && !IsAwaitingRespawn(c.Id))
                    .OrderBy(c => c.Id.Value).ToArray();
                int given = 0;
                foreach (CharacterState opp in opponents)
                {
                    CardInstance item = _deck.Cards.Where(c => c.OwnerId == target &&
                            c.Zone is CardZone.Equipped or CardZone.InBackpack &&
                            c.Definition.Category == CardCategory.Equipment)
                        .OrderBy(c => c.Id.Value).FirstOrDefault();
                    if (item != null && _deck.TryMove(item.Id, CardZone.InBackpack, opp.Id))
                    {
                        given++;
                    }
                    else
                    {
                        var handTake = _deck.Cards.Where(c => c.OwnerId == target && c.Zone == CardZone.InHand)
                            .OrderBy(c => c.Id.Value).Take(2).ToArray();
                        foreach (CardInstance hc in handTake)
                        {
                            if (_deck.TryMove(hc.Id, CardZone.InHand, opp.Id))
                                given++;
                        }
                    }
                }
                notice = $"{targetName} üzerinde {title}: Rakiplere {given} kart verildi.";
                return true;
            }
            if (def.CardId == "db_necrophobia" || def.SpecialHandlerId == "curse_necrophobia")
            {
                _necrophobiaCurse.Add(target);
                if (_turn.Phase == TurnPhase.CombatSubflow && _combat != null &&
                    _deck.TryGetCard(_combat.Monster, out CardInstance m) && m.Definition.Tags.IsUndead &&
                    _combatHelper == target)
                {
                    _combatHelper = null;
                    _combatHelperTreasureShare = 0;
                }
                notice = $"{targetName} üzerinde {title}: Yaşayan Ölülere karşı yardım yasak.";
                return true;
            }
            if (def.CardId == "db_new_edition_rules" || def.SpecialHandlerId == "curse_new_edition_rules")
            {
                foreach (CharacterState seat in _characters.Values.Where(c => !IsAwaitingRespawn(c.Id)))
                    seat.SetResolvedLevel(Math.Max(1, seat.Level - 1));
                notice = $"{title}: Tüm canlı oyuncular 1 seviye kaybetti!";
                return true;
            }
            if (def.CardId == "db_tiny_hands" || def.SpecialHandlerId == "curse_ban_two_handed_items")
            {
                _tinyHandsCurse.Add(target);
                var twoHanded = _deck.Cards.Where(c => c.OwnerId == target &&
                        c.Zone is CardZone.Equipped or CardZone.InBackpack &&
                        c.Definition.Slot == CardSlot.Hand2).ToArray();
                foreach (CardInstance th in twoHanded)
                {
                    if (th.Zone == CardZone.Equipped)
                        _equipment.TryRemoveEquipped(targetState, th.Id, in context, forced: true, forcedReason: CardZoneChangeReason.Curse);
                    else
                        _deck.TryMove(th.Id, CardZone.InDiscard, null);
                }
                notice = $"{targetName} üzerinde {title}: İki elli eşyalar kullanılamaz ({twoHanded.Length} eşya atıldı).";
                return true;
            }

            return false;
        }

        private bool ApplyChangeIdentityCurse(PlayerId target, CardCategory category, string title, string targetName,
            string label, out string notice, CardInstanceId chosenTarget = default)
        {
            notice = string.Empty;
            CardInstance current = _deck.Cards.Where(c => c.OwnerId == target && c.Zone == CardZone.Equipped &&
                    c.Definition.Category == category)
                .OrderBy(c => c.Id.Value).FirstOrDefault(c => chosenTarget.Value == 0 || c.Id == chosenTarget);
            if (current == null)
            {
                notice = $"{targetName} üzerinde {title}: Değiştirilecek {label} yoktu.";
                return true;
            }
            if (!TryApplyForcedIdentityLoss(target, current.Id)) return false;
            CardInstance replacement = _deck.ReadDiscard(CardDeckType.Door)
                .FirstOrDefault(c => c.Id != current.Id && c.Definition.Category == category);
            if (replacement != null && _deck.TryMove(replacement.Id, CardZone.Equipped, target))
            {
                notice = $"{targetName} üzerinde {title}: {current.Definition.TitleTr} → {replacement.Definition.TitleTr}.";
                return true;
            }
            notice = $"{targetName} üzerinde {title}: {current.Definition.TitleTr} kaybedildi (ıskartada yeni {label} yoktu).";
            return true;
        }

        private bool DiscardCurseTarget(CharacterState owner, CardInstance item, in CharacterActionContext context)
        {
            if (item.Zone == CardZone.Equipped &&
                _equipment.TryRemoveEquipped(owner, item.Id, in context, forced: true, forcedReason: CardZoneChangeReason.Curse))
                return true;
            if (!_deck.TryMove(item.Id, CardZone.InDiscard, null, CardZoneChangeReason.Curse)) return false;
            _equipment.Reconcile(owner);
            return true;
        }

        private bool ApplySlotCurse(CharacterState targetState, CardSlot slot, CharacterActionContext context,
            string title, string targetName, string slotLabel, out string notice, CardInstanceId chosenTarget = default)
        {
            notice = string.Empty;
            CardInstance item = _deck.Cards.Where(c => c.OwnerId == targetState.Id && c.Zone == CardZone.Equipped &&
                    c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == slot)
                .OrderBy(c => c.Id.Value).FirstOrDefault(c => chosenTarget.Value == 0 || c.Id == chosenTarget);
            if (item == null)
            {
                notice = $"{targetName} üzerinde {title}: Kaybedilecek {slotLabel} yoktu.";
                return true;
            }
            if (!DiscardCurseTarget(targetState, item, in context)) return false;
            notice = $"{targetName} üzerinde {title}: {item.Definition.TitleTr} kaybedildi.";
            return true;
        }

        private bool ApplyEquipmentFilterCurse(CharacterState targetState, Func<CardInstance, bool> predicate,
            bool includeBackpack, CharacterActionContext context, string title, string targetName,
            string label, out string notice, CardInstanceId chosenTarget = default)
        {
            notice = string.Empty;
            CardInstance item = _deck.Cards.Where(c => c.OwnerId == targetState.Id &&
                    (c.Zone == CardZone.Equipped || (includeBackpack && c.Zone == CardZone.InBackpack)) &&
                    predicate(c))
                .OrderByDescending(c => c.Definition.Bonus?.BaseBonus ?? 0)
                .ThenBy(c => c.Id.Value)
                .FirstOrDefault(c => chosenTarget.Value == 0 || c.Id == chosenTarget);
            if (item == null)
            {
                notice = $"{targetName} üzerinde {title}: Kaybedilecek {label} yoktu.";
                return true;
            }
            if (!DiscardCurseTarget(targetState, item, in context)) return false;
            notice = $"{targetName} üzerinde {title}: {item.Definition.TitleTr} kaybedildi.";
            return true;
        }

        private bool ApplyIdentityCurse(PlayerId target, CardCategory category, string title, string targetName,
            string label, out string notice, CardInstanceId chosenTarget = default)
        {
            notice = string.Empty;
            CardInstance identity = _deck.Cards.Where(c => c.OwnerId == target && c.Zone == CardZone.Equipped &&
                    c.Definition.Category == category)
                .OrderBy(c => c.Id.Value).FirstOrDefault(c => chosenTarget.Value == 0 || c.Id == chosenTarget);
            if (identity == null)
            {
                notice = $"{targetName} üzerinde {title}: Kaybedilecek {label} yoktu.";
                return true;
            }
            if (!TryApplyForcedIdentityLoss(target, identity.Id)) return false;
            notice = $"{targetName} üzerinde {title}: {identity.Definition.TitleTr} kaybedildi.";
            return true;
        }

        public bool TryPlayGoUpLevel(PlayerId requester, CardInstanceId cardId, PlayerId? target = null, int mode = 0)
        {
            if (_turn == null || _characters == null || !CanControlSeat(requester) || IsAwaitingRespawn(requester) ||
                _settlingCombat ||
                _turn.Phase is not (TurnPhase.CharacterPreparation or TurnPhase.StartOfTurnPrep or
                    TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.CombatSubflow or TurnPhase.PostActionAndTradeGate) ||
                !_deck.TryGetCard(cardId, out CardInstance card) ||
                card.OwnerId != requester || card.Zone != CardZone.InHand ||
                card.Definition.Category != CardCategory.GoUpLevel)
                return false;

            CharacterState actorState = _characters[requester];
            if (actorState.Level >= LevelResolver.WinningLevel - 1)
                return false;

            CardDefinition def = card.Definition;
            int delta = 1;
            string actorName = SeatDisplayName(requester);
            string notice = string.Empty;

            if (def.SpecialHandlerId == "gual_only_if_not_highest_level")
            {
                int maxLevel = _characters.Values.Where(c => !IsAwaitingRespawn(c.Id)).Max(c => c.Level);
                if (actorState.Level >= maxLevel)
                    return false;
            }
            else if (def.SpecialHandlerId == "steal_level_from_target")
            {
                if (!target.HasValue || target.Value == requester ||
                    !_characters.TryGetValue(target.Value, out CharacterState victim) || IsAwaitingRespawn(target.Value))
                    return false;
                int prevVictim = victim.Level;
                victim.SetResolvedLevel(Math.Max(1, prevVictim - 1));
                notice = $"{actorName}, {SeatDisplayName(target.Value)} oyuncusundan seviye çaldı!";
            }
            else if (def.SpecialHandlerId == "kill_hireling_for_level")
            {
                CardInstance hireling = _deck.Cards.FirstOrDefault(c => c.Zone == CardZone.Equipped &&
                    c.Definition.SpecialHandlerId == "hireling");
                if (hireling == null)
                    return false;
                _deck.TryMove(hireling.Id, CardZone.InDiscard, null);
                notice = $"{actorName} {hireling.Definition.TitleTr} hamalını öldürüp +1 seviye kazandı!";
            }
            else if (def.SpecialHandlerId == "gual_or_discard_hand_for_2" && mode == 2)
            {
                var others = _deck.Cards.Where(c => c.OwnerId == requester && c.Zone == CardZone.InHand && c.Id != cardId).ToArray();
                if (others.Length < 3)
                    return false;
                foreach (CardInstance c in others)
                    _deck.TryMove(c.Id, CardZone.InDiscard, null);
                delta = 2;
            }

            if (!_deck.TryMove(cardId, CardZone.InDiscard, null))
                return false;

            int before = actorState.Level;
            int after = LevelResolver.Resolve(before, delta, LevelChangeSource.Ordinary);
            actorState.SetResolvedLevel(after);
            if (notice.Length == 0)
                notice = $"{actorName} {def.TitleTr} oynadı: Seviye {before} → {after}.";

            if (_turn.Phase == TurnPhase.CombatSubflow && _combat != null)
            {
                BeginSingleCombat(refresh: true);
                SetCombatStage(_combat.Stage, notice: notice);
            }
            else
            {
                ActionNotice = notice;
                if (_turn.Phase == TurnPhase.CharacterPreparation)
                    _preparationReady.Remove(requester);
            }
            return RecordAcceptedAction(requester, true);
        }

        public bool TryPlaySpecialCard(PlayerId requester, CardInstanceId cardId, CardInstanceId otherCard = default,
            PlayerId? target = null, int value = 0, IReadOnlyList<CardInstanceId> selectedCards = null)
        {
            if (_turn == null || _characters == null || !CanControlSeat(requester) || IsAwaitingRespawn(requester) ||
                !_deck.TryGetCard(cardId, out CardInstance card) ||
                card.OwnerId != requester || card.Zone != CardZone.InHand)
                return false;

            CardDefinition def = card.Definition;
            string actorName = SeatDisplayName(requester);

            if (def.SpecialHandlerId == "cancel_any_curse")
            {
                if (IsOrcCursePending && _pendingOrcCurse != null &&
                    _deck.TryGetCard(_pendingOrcCurse.Curse.Id, out CardInstance pendingCurse) &&
                    pendingCurse.Zone == CardZone.Resolving)
                {
                    if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                        return false;
                    _deck.TryMove(pendingCurse.Id, CardZone.InDiscard, null);
                    _pendingOrcCurse = null;
                    if (_orcPausedCombatClock)
                    {
                        _combatClockStart = TimerTicks;
                        _combatClockPaused = false;
                    }
                    _escapeStarted = TimerTicks;
                    if (_orcPausedReactions) _reactions?.Resume(restartWindow: false);
                    _orcPausedCombatClock = false;
                    _orcPausedReactions = false;
                    string cancelNotice = $"{actorName} Dilek Yüzüğü ile {pendingCurse.Definition.TitleTr} lanetini iptal etti!";
                    if (_turn.Phase == TurnPhase.CombatSubflow && _combat != null)
                    {
                        BeginSingleCombat(refresh: true);
                        SetCombatStage(_combat.Stage, notice: cancelNotice);
                    }
                    else
                    {
                        ActionNotice = cancelNotice;
                    }
                    return RecordAcceptedAction(requester, true);
                }

                if (_turn.Phase == TurnPhase.KickOpenTheDoor && _revealedDoor.HasValue &&
                    _deck.TryGetCard(_revealedDoor.Value, out CardInstance revealed) &&
                    revealed.Zone == CardZone.RevealedOnTable &&
                    revealed.Definition.Category == CardCategory.Curse)
                {
                    if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                        return false;
                    _deck.TryMove(revealed.Id, CardZone.InDiscard, null);
                    _revealedDoor = null;
                    ActionNotice = $"{actorName} Dilek Yüzüğü ile {revealed.Definition.TitleTr} lanetini iptal etti!";
                    _turn.TryFinishDoorResolution();
                    return RecordAcceptedAction(requester, true);
                }

                PlayerId curseTarget = target ?? requester;
                if (!_characters.TryGetValue(curseTarget, out CharacterState targetState))
                    return false;

                bool cleared;
                if (otherCard.Value != 0)
                {
                    if (!_deck.TryGetCard(otherCard, out var cursedItem) || cursedItem.OwnerId != curseTarget ||
                        !HasCursedThingy(otherCard)) return false;
                    cleared = _curses.TryCleanse(otherCard);
                }
                else
                {
                    cleared = ClearSingleCurse(curseTarget, targetState, (ActiveCurseFlags)value);
                }
                if (!cleared) return false;

                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                string notice = $"{actorName} Dilek Yüzüğü ile {SeatDisplayName(curseTarget)} üzerindeki laneti kaldırdı!";
                if (_turn.Phase == TurnPhase.CombatSubflow && _combat != null)
                {
                    BeginSingleCombat(refresh: true);
                    SetCombatStage(_combat.Stage, notice: notice);
                }
                else
                {
                    ActionNotice = notice;
                }
                return RecordAcceptedAction(requester, true);
            }

            if (def.SpecialHandlerId == "retrieve_any_card_from_discard")
            {
                if (otherCard.Value == 0 || otherCard == cardId ||
                    !_deck.TryGetCard(otherCard, out CardInstance discarded) ||
                    discarded.Zone != CardZone.InDiscard)
                    return false;
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                if (!_deck.TryMove(otherCard, CardZone.InHand, requester))
                    return false;
                ActionNotice = $"{actorName} Su Bulma Değneği ile ıskartadan {discarded.Definition.TitleTr} aldı!";
                return RecordAcceptedAction(requester, true);
            }

            if (def.SpecialHandlerId == "hoard_draw_3_closed_announced")
            {
                if (_turn.ActivePlayer != requester ||
                    _turn.Phase is not (TurnPhase.StartOfTurnPrep or TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate))
                    return false;
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                _deck.Draw(CardDeckType.Treasure, requester, 3);
                ActionNotice = $"{actorName} Zula! oynadı ve tüm masanın önünde 3 kapalı Hazine kartı çekti!";
                return RecordAcceptedAction(requester, true);
            }

            if (def.CardId == "base_really_impressive_title")
            {
                if (_turn.Phase != TurnPhase.CharacterPreparation && (_turn.ActivePlayer != requester ||
                    _turn.Phase is not (TurnPhase.StartOfTurnPrep or TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate)))
                    return false;
                if (!_deck.TryMove(cardId, CardZone.Equipped, requester))
                    return false;
                ActionNotice = $"{actorName} İnternet Fenomeni unvanını aldı (+3 savaş gücü)!";
                return RecordAcceptedAction(requester, true);
            }

            if (def.SpecialHandlerId == "deck_of_too_many_things_swap")
            {
                if (_turn.ActivePlayer != requester ||
                    _turn.Phase is not (TurnPhase.StartOfTurnPrep or TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate) ||
                    selectedCards == null || selectedCards.Count == 0)
                    return false;
                var unique = new HashSet<CardInstanceId>();
                var toDiscard = new List<CardInstance>(selectedCards.Count);
                foreach (CardInstanceId id in selectedCards)
                {
                    if (id.Value == 0 || id == cardId || !unique.Add(id) ||
                        !_deck.TryGetCard(id, out CardInstance c) ||
                        c.OwnerId != requester || c.Zone != CardZone.InHand)
                        return false;
                    toDiscard.Add(c);
                }
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                foreach (CardInstance c in toDiscard)
                    _deck.TryMove(c.Id, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard);
                int n = toDiscard.Count;
                int doorCount = Math.Clamp(value, 0, n);
                int treasureCount = n - doorCount;
                if (doorCount > 0) _deck.Draw(CardDeckType.Door, requester, doorCount);
                if (treasureCount > 0) _deck.Draw(CardDeckType.Treasure, requester, treasureCount);
                ActionNotice = $"{actorName} Kirli Çıkı oynadı! {n} kart attı ({doorCount} Kapı, {treasureCount} Hazine çekti).";
                return RecordAcceptedAction(requester, true);
            }

            return false;
        }

        private bool ClearSingleCurse(PlayerId target, CharacterState state, ActiveCurseFlags selected)
        {
            bool Remove(ActiveCurseFlags flag) => flag switch
            {
                ActiveCurseFlags.ChickenOnHead => _chickenOnHead.Remove(target),
                ActiveCurseFlags.MalignMirror => _malignMirror.Remove(target),
                ActiveCurseFlags.NoHelper => _noHelperCurse.Remove(target),
                ActiveCurseFlags.NoFootwear => _noFootwearCurse.Remove(target),
                ActiveCurseFlags.NoTreasure => _noTreasureCurse.Remove(target),
                ActiveCurseFlags.Necrophobia => _necrophobiaCurse.Remove(target),
                ActiveCurseFlags.TinyHands => _tinyHandsCurse.Remove(target),
                ActiveCurseFlags.GenderPenalty => state.TryClearGenderPenalty(),
                ActiveCurseFlags.NoHandItemsNextCombat => _noHandItemsNextCombat.Remove(target),
                _ => false
            };
            if (selected != ActiveCurseFlags.None) return Remove(selected);
            foreach (ActiveCurseFlags flag in Enum.GetValues(typeof(ActiveCurseFlags)))
                if (flag != ActiveCurseFlags.None && Remove(flag)) return true;
            return false;
        }

        private string SeatDisplayName(PlayerId player) =>
            Lobby.Seats.Where(s => s.Id == player).Select(s => s.Name).FirstOrDefault() ?? "Oyuncu";
    }
}
