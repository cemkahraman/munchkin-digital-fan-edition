using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Core.Character;
using Munchkin.Core.Turn;
using Munchkin.Feature.Combat;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        private CombatState _combat;
        private int _encounterSequence;
        private bool _settlingCombat;
        private int _combatPlayerBonus;
        private int _combatMonsterBonus;
        private int _combatTreasureDelta;
        private int _combatLevelDelta;
        private int _combatEscapeBonus;
        private readonly Dictionary<PlayerId, int> _warriorDiscardCount = new Dictionary<PlayerId, int>();
        private readonly Dictionary<PlayerId, int> _clericDiscardCount = new Dictionary<PlayerId, int>();
        private readonly Dictionary<PlayerId, int> _wizardFlightDiscardCount = new Dictionary<PlayerId, int>();
        private sealed class VirtualCombatMonster
        {
            public CardInstanceId SourceCardId;
            public CardInstanceId TemplateMonsterId;
            public string TitleTr;
            public int Power;
            public int Levels;
            public int Treasures;
        }
        private readonly List<VirtualCombatMonster> _virtualCombatMonsters = new List<VirtualCombatMonster>();
        private bool _combatZeroTreasures;
        private bool _forcedKneepadsHelper;
        private readonly HashSet<PlayerId> _noHandItemsNextCombat = new HashSet<PlayerId>();
        private PlayerId? _combatOwnerOverride;
        private readonly HashSet<(PlayerId Actor, PlayerId Target)> _backstabbedTargets = new HashSet<(PlayerId, PlayerId)>();
        private readonly HashSet<PlayerId> _victoryPassed = new HashSet<PlayerId>();
        private int _escapeRollNonce;
        private int _badStuffRollNonce;
        private bool _helpRequested;
        private readonly Dictionary<PlayerId, int> _helpOffers = new Dictionary<PlayerId, int>();
        private bool _combatDoublePlayer;
        private PlayerId? _combatHelper;
        private int _combatHelperTreasureShare;
        private int _agreedBaseTreasures;
        private PendingExtraTreasureSplitState _pendingExtraSplit;
        private int _extraSplitRevision;
        private PendingThiefRollState _pendingThiefRoll;
        private int _thiefRollRevision;
        private PlayerId? _pendingHelper;
        private int _pendingTreasureOffer;
        private readonly List<string> _combatEnhancerIds = new List<string>();
        public string ActionNotice { get; private set; } = string.Empty;

        private void BeginSingleCombat(bool refresh = false)
        {
            CombatState previous = _combat;
            CardInstance[] monsters = _deck.Cards.Where(c => c.Zone == CardZone.InCombat &&
                c.Definition.Category == CardCategory.Monster).ToArray();
            if (monsters.Length == 0 && !(refresh && _virtualCombatMonsters.Count > 0))
                return;
            if (!refresh)
            {
                _pendingTrade = null;
                _combatPlayerBonus = 0;
                _combatMonsterBonus = 0;
                _combatTreasureDelta = 0;
                _combatLevelDelta = 0;
                _combatEscapeBonus = 0;
                _warriorDiscardCount.Clear();
                _clericDiscardCount.Clear();
                _wizardFlightDiscardCount.Clear();
                _virtualCombatMonsters.Clear();
                ResetEscapeSequence();
                _combatZeroTreasures = false;
                _forcedKneepadsHelper = false;
                _combatOwnerOverride = null;
                _backstabbedTargets.Clear();
                _victoryPassed.Clear();
                _escapeRollNonce = 0;
                _helpRequested = false;
                _helpOffers.Clear();
                _combatDoublePlayer = false;
                _combatHelper = null;
                _combatHelperTreasureShare = 0;
                _agreedBaseTreasures = 0;
                _pendingExtraSplit = null;
                _pendingHelper = null;
                _pendingTreasureOffer = 0;
                _combatEnhancerIds.Clear();
            }
            CharacterState actor = _characters[_combatOwnerOverride ?? _turn.ActivePlayer];
            CardInstanceId primaryMonsterId = monsters.Length > 0 ? monsters[0].Id : _virtualCombatMonsters[0].SourceCardId;
            bool allSupported = monsters.All(m => SingleMonsterRules.Supports(m.Definition));
            string unsupported = allSupported
                ? string.Empty : "Bu canavarın etkisi bu savaş paketinde desteklenmiyor. Sonuç uygulanmadı.";
            int escape = monsters.Sum(m => m.Definition.MonsterData?.EscapeModifier ?? 0) + _combatEscapeBonus + _wizardFlightDiscardCount.GetValueOrDefault(actor.Id);
            if (actor.IsElf) escape++;
            if (_chickenOnHead.Contains(actor.Id)) escape--;
            if (HasEquippedHandler(actor.Id, "siege_engine_combat_opt_in")) escape--;
            foreach (CardInstance equipment in _deck.Cards.Where(c => c.OwnerId == actor.Id &&
                         c.Zone == CardZone.Equipped && c.Definition.Category == CardCategory.Equipment))
            {
                if (HasCursedThingy(equipment.Id))
                    continue;
                foreach (CardEffect effect in equipment.Definition.Effects)
                {
                    if (effect.Trigger == "on_escape_roll" && effect.Action == "escape_modifier" &&
                        effect.Value.Kind == EffectValueKind.Int)
                        escape += (int)effect.Value.IntValue;
                }
            }
            CardBonusIdentity identity = actor.BonusIdentity;
            // A single-race Half-Breed ignores race disadvantages from monsters.
            int baseMonsterSum = 0;
            int totalMonsterLevels = 0;
            int totalMonsterTreasures = 0;
            foreach (CardInstance m in monsters)
            {
                int conditional = CalculateMonsterIdentityBonus(m.Definition, actor);
                baseMonsterSum += (m.Definition.MonsterData?.MonsterLevel ?? 1) + conditional;
                totalMonsterLevels += m.Definition.MonsterData?.LevelsReward ?? 0;
                totalMonsterTreasures += m.Definition.MonsterData?.TreasuresReward ?? 0;
            }
            foreach (VirtualCombatMonster vm in _virtualCombatMonsters)
            {
                baseMonsterSum += vm.Power;
                totalMonsterLevels += vm.Levels;
                totalMonsterTreasures += vm.Treasures;
            }
            if (HasActiveMonsterHandler("elf_bonus_treasure_and_auto_escape") && actor.IsElf)
                totalMonsterTreasures += 1;
            if (HasActiveMonsterHandler("hydrant_plus_5_if_solo") && !_combatHelper.HasValue)
                baseMonsterSum += 5;
            if (HasActiveMonsterId("db_snot_elemental") && HasActiveMonsterId("base_floating_nose"))
                baseMonsterSum += 20;
            int monsterPower = Math.Max(1, baseMonsterSum + _combatMonsterBonus);
            int actorGear = GetTotalGearBonus(actor.Id);
            if (_malignMirror.Contains(actor.Id))
            {
                CardBonusIdentity mirrorId = actor.BonusIdentity;
                actorGear = _deck.Cards.Where(c => c.OwnerId == actor.Id && c.Zone == CardZone.Equipped &&
                        c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == CardSlot.Armor &&
                        !HasCursedThingy(c.Id))
                    .Sum(c => CalculateCardBonus(c.Definition, in mirrorId));
            }
            if (HasActiveMonsterHandler("combat_level_only_no_gear"))
                actorGear = 0;
            if (HasActiveMonsterHandler("moon_maidens_disable_hand_weapons") || _noHandItemsNextCombat.Contains(actor.Id))
                actorGear -= GetEquippedSlotBonus(actor.Id, d => d.Slot is CardSlot.Hand1 or CardSlot.Hand2);
            if (HasActiveMonsterHandler("frost_giant_double_fire_items"))
                actorGear += GetEquippedSlotBonus(actor.Id, d => d.Tags.IsFire);
            if (HasActiveMonsterId("base_squidzilla"))
                actorGear -= GetEquippedSlotBonus(actor.Id, d => d.SpecialHandlerId == "jam_and_flee_vs_squidzilla");
            int actorLevelContrib = HasActiveMonsterHandler("combat_no_level_gear_only") ? 0 : actor.Level;
            int squidzillaElfPenalty = HasActiveMonsterId("base_squidzilla") &&
                actor.IsElf && !(actor.HasHalfBreed && actor.Races.Count == 1) ? 4 : 0;
            int basePlayerPower = actorLevelContrib + actorGear + actor.ActiveCombatPenalty - squidzillaElfPenalty;
            bool winsTies = actor.Classes.Contains("warrior");
            if (_combatHelper.HasValue && _characters.TryGetValue(_combatHelper.Value, out CharacterState helper))
            {
                int helperGear = HasActiveMonsterHandler("combat_level_only_no_gear") ? 0 : GetTotalGearBonus(helper.Id);
                if (HasActiveMonsterHandler("moon_maidens_disable_hand_weapons") || _noHandItemsNextCombat.Contains(helper.Id))
                    helperGear -= GetEquippedSlotBonus(helper.Id, d => d.Slot is CardSlot.Hand1 or CardSlot.Hand2);
                if (HasActiveMonsterHandler("frost_giant_double_fire_items"))
                    helperGear += GetEquippedSlotBonus(helper.Id, d => d.Tags.IsFire);
                if (HasActiveMonsterId("base_squidzilla"))
                    helperGear -= GetEquippedSlotBonus(helper.Id, d => d.SpecialHandlerId == "jam_and_flee_vs_squidzilla");
                int helperLevelContrib = HasActiveMonsterHandler("combat_no_level_gear_only") ? 0 : helper.Level;
                int helperSquidzillaElfPenalty = HasActiveMonsterId("base_squidzilla") &&
                    helper.IsElf && !(helper.HasHalfBreed && helper.Races.Count == 1) ? 4 : 0;
                basePlayerPower += helperLevelContrib + helperGear + helper.ActiveCombatPenalty - helperSquidzillaElfPenalty;
                winsTies |= helper.Classes.Contains("warrior");
            }
            int playerPower = (_combatDoublePlayer ? basePlayerPower * 2 : basePlayerPower) + _combatPlayerBonus;
            if (monsters.Length == 1 && _virtualCombatMonsters.Count == 0 &&
                HasActiveMonsterHandler("halfling_instakill") && actor.Races.Contains("halfling"))
                playerPower = Math.Max(playerPower, monsterPower + 1);
            int levels = totalMonsterLevels + _combatLevelDelta;
            if (HasActiveMonsterHandler("bonus_level_if_slain_with_fire") &&
                (_deck.Cards.Any(c => (c.OwnerId == actor.Id || (_combatHelper.HasValue && c.OwnerId == _combatHelper.Value)) &&
                    c.Zone == CardZone.Equipped && c.Definition.Tags.IsFire) ||
                 _deck.Cards.Any(c => c.Zone == CardZone.InCombat && c.Definition.Tags.IsFire)))
                levels++;
            if (HasActiveMonsterHandler("pukachu_bonus_level_if_no_gear_no_help") &&
                !_combatHelper.HasValue && actorGear == 0 && _combatPlayerBonus <= 0)
                levels++;
            if (actor.Races.Contains("orc") && !_combatHelper.HasValue && playerPower - monsterPower > 10) levels++;
            int baseTreasures = totalMonsterTreasures;
            int treasures = (_combatZeroTreasures || _noTreasureCurse.Contains(actor.Id)) ? 0
                : (baseTreasures > 0 ? Math.Max(1, baseTreasures + _combatTreasureDelta) : Math.Max(0, _combatTreasureDelta));
            CombatStage stage = unsupported.Length > 0 ? CombatStage.Unsupported :
                refresh && previous.Stage != CombatStage.Unsupported ? previous.Stage : CombatStage.Decision;
            _combat = new CombatState(refresh ? previous.EncounterId : ++_encounterSequence, actor.Id, primaryMonsterId, stage,
                playerPower,
                monsterPower, winsTies, CurrentEscapeStep != null ? ComputeEscapeModifier(CurrentEscapeStep) : escape, refresh ? previous.Die : 0,
                levels,
                treasures,
                unsupported.Length > 0 ? unsupported : refresh ? previous.Notice : string.Empty,
                _combatHelper, _combatHelperTreasureShare, _pendingHelper, _pendingTreasureOffer,
                ComputeVictoryPassedMask(), _helpRequested,
                _helpOffers.Select(kv => new CombatHelpOffer(kv.Key, kv.Value)),
                CurrentEscapeStep?.Player, CurrentEscapeStep?.Source ?? default,
                _escapeStepIndex, _escapeSteps.Count, CurrentEscapeStep?.Title ?? string.Empty, _escapeResults.Skip(Math.Max(0, _escapeResults.Count - 12)),
                CurrentEscapeStep == null ? (bool?)null : EscapeStepSucceeds(CurrentEscapeStep, refresh ? previous.Die : 0));
            ActionNotice = string.Empty;
            if (_combat.Stage == CombatStage.Decision)
            {
                ResolveOrcRatsDeparture();
                EnforceNecrophobiaIfNeeded();
            }
        }

        private bool _enforcingNecrophobia;

        private void EnforceNecrophobiaIfNeeded()
        {
            if (_enforcingNecrophobia || _turn?.Phase != TurnPhase.CombatSubflow || _combat == null || _settlingCombat || !HasUndeadCombatMonster())
                return;
            _enforcingNecrophobia = true;
            try
            {
                if (_combatHelper.HasValue && _necrophobiaCurse.Contains(_combatHelper.Value))
                {
                    string helperName = SeatDisplayName(_combatHelper.Value);
                    _combatHelper = null;
                    _combatHelperTreasureShare = 0;
                    _agreedBaseTreasures = 0;
                    BeginSingleCombat(refresh: true);
                    SetCombatStage(_combat.Stage, notice: $"{helperName} Ölü Korkusu laneti nedeniyle Yaşayan Ölü savaşından cezasız ayrıldı.");
                }
                if (_necrophobiaCurse.Contains(_combat.Owner) &&
                    _combat.Stage is CombatStage.Decision or CombatStage.VictoryWindow)
                {
                    _reactions = null;
                    _helpRequested = false;
                    _helpOffers.Clear();
                    _pendingHelper = null;
                    _pendingTreasureOffer = 0;
                    ForceEscapeRollNow($"{SeatDisplayName(_combat.Owner)} Ölü Korkusu laneti nedeniyle Yaşayan Ölü ile savaşamıyor ve otomatik kaçış zarı atıyor!");
                }
            }
            finally
            {
                _enforcingNecrophobia = false;
            }
        }

        public bool TryPlayCombatCard(PlayerId actor, CardInstanceId cardId, int targetSide, CardInstanceId otherCard = default, PlayerId? targetPlayer = null)
        {
            if (_turn?.Phase != TurnPhase.CombatSubflow || _combat == null ||
                !CanControlSeat(actor) || IsAwaitingRespawn(actor) || _escapeDeaths.ContainsKey(actor) || _settlingCombat ||
                !_deck.TryGetCard(cardId, out CardInstance card) ||
                card.OwnerId != actor || card.Zone != CardZone.InHand)
                return false;

            CardDefinition def = card.Definition;
            bool allowEscapeWindow = def.SpecialHandlerId is
                "magic_lamp_remove_monster_keep_treasure" or
                "auto_escape_1_or_2" or
                "auto_escape_self" or
                "auto_escape_unblockable_1_or_2";
            if (_combat.Stage is not (CombatStage.Decision or CombatStage.VictoryWindow) &&
                !(allowEscapeWindow && _combat.Stage == CombatStage.EscapeWindow))
                return false;

            string actorName = Lobby.Seats.Where(s => s.Id == actor).Select(s => s.Name).FirstOrDefault() ?? "Oyuncu";
            string notice;

            bool isCombatant = actor == _combat.Owner || actor == _combatHelper;
            if (!isCombatant && HasActiveMonsterHandler("giant_skunk_restrict_outsider_cards_and_stench"))
                return false;
            if (!isCombatant && def.Tags.IsPotion &&
                (HasEquippedHandler(_combat.Owner, "raincoat_block_outsider_potions") ||
                 (_combatHelper.HasValue && HasEquippedHandler(_combatHelper.Value, "raincoat_block_outsider_potions"))))
                return false;

            if (def.SpecialHandlerId == "cancel_any_curse" && HasActiveMonsterHandler("crawling_hand_wishing_ring_transform"))
            {
                CardInstance handMonster = _deck.Cards.FirstOrDefault(c => c.Zone == CardZone.InCombat &&
                    c.Definition.SpecialHandlerId == "crawling_hand_wishing_ring_transform");
                if (handMonster != null && _deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                {
                    _deck.TryMove(handMonster.Id, CardZone.InDiscard, null);
                    _deck.TryMove(handMonster.Id, CardZone.InHand, _combat.Owner);
                    _deck.TryMove(handMonster.Id, CardZone.Equipped, _combat.Owner);
                    int rem = ActiveCombatMonsterCount();
                    if (rem == 0)
                    {
                        FinishCombatWithTreasures(0, $"{actorName} Dilek Yüzüğü ile Gelmiş Gelmiş'i +3 küçük eşyaya dönüştürdü!");
                        return RecordAcceptedAction(actor, true);
                    }
                    BeginSingleCombat(refresh: true);
                    SetCombatStage(CombatStage.Decision, notice: $"{actorName} Dilek Yüzüğü ile Gelmiş Gelmiş'i +3 küçük eşyaya dönüştürdü!");
                    return RecordAcceptedAction(actor, true);
                }
            }

            if (def.Category == CardCategory.Enhancer && def.EnhancerData != null && string.IsNullOrEmpty(def.SpecialHandlerId))
            {
                if (_combatEnhancerIds.Any(existing =>
                        def.EnhancerData.MutuallyExclusiveWith.Contains(existing) ||
                        _deck.Cards.Any(c => c.Definition.CardId == existing &&
                            c.Definition.EnhancerData != null &&
                            c.Definition.EnhancerData.MutuallyExclusiveWith.Contains(def.CardId))))
                    return false;
                if (!_deck.TryMove(cardId, CardZone.InCombat, null))
                    return false;
                _combatEnhancerIds.Add(def.CardId);
                _combatMonsterBonus += def.EnhancerData.MonsterLevelDelta;
                if (def.CardId == "base_humongous" && HasActiveMonsterHandler("fungus_humongous_25_and_double_bad_stuff"))
                    _combatMonsterBonus += 15;
                _combatTreasureDelta += def.EnhancerData.TreasureDelta;
                string deltaStr = def.EnhancerData.MonsterLevelDelta >= 0
                    ? "+" + def.EnhancerData.MonsterLevelDelta
                    : def.EnhancerData.MonsterLevelDelta.ToString();
                notice = $"{actorName} canavara {def.TitleTr} ({deltaStr}) oynadı.";
            }
            else if (def.Category == CardCategory.Enhancer && def.SpecialHandlerId == "mommy_spawn_twin_plus_10")
            {
                if (!_deck.TryGetCard(_combat.Monster, out CardInstance baseMonster) || baseMonster.Definition.MonsterData == null)
                    return false;
                int baseLv = baseMonster.Definition.MonsterData.MonsterLevel;
                bool isBaby = _combatEnhancerIds.Contains("base_baby");
                if (baseLv > 5 && !isBaby)
                    return false;
                if (!_deck.TryMove(cardId, CardZone.InCombat, null))
                    return false;
                _combatEnhancerIds.Add(def.CardId);
                int addedPower = baseLv + 10;
                _virtualCombatMonsters.Add(new VirtualCombatMonster
                {
                    SourceCardId = cardId,
                    TemplateMonsterId = baseMonster.Id,
                    TitleTr = $"{def.TitleTr} ({baseMonster.Definition.TitleTr})",
                    Power = addedPower,
                    Levels = Math.Max(1, baseMonster.Definition.MonsterData.LevelsReward),
                    Treasures = baseMonster.Definition.MonsterData.TreasuresReward
                });
                notice = $"{actorName} Ana Yüreği oynadı! +{addedPower} güçte anne canavar savaşa katıldı!";
            }
            else if (def.Category == CardCategory.Enhancer && def.SpecialHandlerId == "mate_clone_monster")
            {
                if (!_deck.TryGetCard(_combat.Monster, out CardInstance baseMonster) || baseMonster.Definition.MonsterData == null)
                    return false;
                if (!_deck.TryMove(cardId, CardZone.InCombat, null))
                    return false;
                _combatEnhancerIds.Add(def.CardId);
                int addedPower = _combat.MonsterPower;
                _virtualCombatMonsters.Add(new VirtualCombatMonster
                {
                    SourceCardId = cardId,
                    TemplateMonsterId = baseMonster.Id,
                    TitleTr = $"{def.TitleTr} ({baseMonster.Definition.TitleTr})",
                    Power = addedPower,
                    Levels = Math.Max(1, baseMonster.Definition.MonsterData.LevelsReward),
                    Treasures = baseMonster.Definition.MonsterData.TreasuresReward
                });
                notice = $"{actorName} Eküri oynadı! Canavarın kopyası (+{addedPower}) savaşa katıldı!";
            }
            else if (def.Category == CardCategory.Special && def.SpecialHandlerId == "wandering_monster_add")
            {
                if (otherCard.Value == 0 ||
                    !_deck.TryGetCard(otherCard, out CardInstance addedMonster) ||
                    addedMonster.OwnerId != actor || addedMonster.Zone != CardZone.InHand ||
                    addedMonster.Definition.Category != CardCategory.Monster ||
                    addedMonster.Definition.MonsterData == null)
                    return false;
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                if (!_deck.TryMove(otherCard, CardZone.InCombat, null))
                    return false;
                notice = $"{actorName} Avare Canavar ile {addedMonster.Definition.TitleTr} (Sv. {addedMonster.Definition.MonsterData.MonsterLevel}) canavarını savaşa soktu!";
            }
            else if (def.Category == CardCategory.Monster && def.MonsterData != null && def.Tags.IsUndead)
            {
                if (!HasUndeadCombatMonster())
                    return false;
                if (!_deck.TryMove(cardId, CardZone.InCombat, null))
                    return false;
                notice = $"{actorName} Avare Canavar olmadan Yaşayan Ölü canavarını ({def.TitleTr}, Sv. {def.MonsterData.MonsterLevel}) savaşa ekledi!";
            }
            else if (def.Category == CardCategory.Enhancer && def.SpecialHandlerId == "friendly_loot_or_2d6_fight")
            {
                if (targetSide == 0)
                {
                    if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                        return false;
                    int loot = _combat.Treasures;
                    ClearAllCombatMonsters();
                    FinishCombatWithTreasures(loot, $"{actorName} Dost Canlısı oynadı! Savaşmadan {loot} hazine alındı (seviye yok).");
                    return RecordAcceptedAction(actor, true);
                }
                if (targetSide != 1) return false;
                if (!_deck.TryMove(cardId, CardZone.InCombat, null))
                    return false;
                _combatEnhancerIds.Add(def.CardId);
                int count = Math.Max(1, ActiveCombatMonsterCount());
                var dice = new SeededRng(_matchSeed ^ ((ulong)_combat.EncounterId * 0x9E3779B97F4A7C15UL) ^ ((ulong)cardId.Value * 0xBF58476D1CE4E5B9UL));
                int added = 0;
                for (int i = 0; i < count; i++)
                    added += (dice.NextInt(6) + 1) + (dice.NextInt(6) + 1);
                _combatMonsterBonus += added;
                notice = $"{actorName} Dost Canlısı ile savaşmayı seçti! Canavarlara +{added} (2z6) eklendi.";
            }
            else if (def.Category == CardCategory.Special && def.SpecialHandlerId == "illusion_swap_monster")
            {
                if (otherCard.Value == 0 ||
                    !_deck.TryGetCard(otherCard, out CardInstance newMonster) ||
                    newMonster.OwnerId != actor || newMonster.Zone != CardZone.InHand ||
                    newMonster.Definition.Category != CardCategory.Monster ||
                    newMonster.Definition.MonsterData == null)
                    return false;
                CardInstance oldMonster = _deck.Cards.FirstOrDefault(c => c.Zone == CardZone.InCombat && c.Definition.Category == CardCategory.Monster);
                if (oldMonster == null) return false;
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                foreach (CardInstance enh in _deck.Cards.Where(c => c.Zone == CardZone.InCombat && c.Definition.Category == CardCategory.Enhancer).ToArray())
                    _deck.TryMove(enh.Id, CardZone.InDiscard, null);
                _combatEnhancerIds.Clear();
                _combatMonsterBonus = 0;
                _virtualCombatMonsters.Clear();
                _deck.TryMove(oldMonster.Id, CardZone.InDiscard, null);
                _deck.TryMove(newMonster.Id, CardZone.InCombat, null);
                notice = $"{actorName} İlizyon oynadı! {oldMonster.Definition.TitleTr} yerine {newMonster.Definition.TitleTr} geldi.";
            }
            else if (def.Category == CardCategory.Special && def.SpecialHandlerId == "out_to_lunch_remove_all_draw_2")
            {
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                ClearAllCombatMonsters();
                _reactions = null;
                _escapeActive = false;
                _deck.Draw(CardDeckType.Treasure, _combat.Owner, 2);
                SetCombatStage(CombatStage.Won, notice: $"{actorName} Öğle Arası oynadı! Canavarlar gitti, 2 hazine çekildi.");
                _turn.TryFinishCombat();
                return RecordAcceptedAction(actor, true);
            }
            else if (def.Category == CardCategory.OneShot && def.SpecialHandlerId == "friendship_potion_remove_all_no_reward")
            {
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                ClearAllCombatMonsters();
                ForceEscapeSuccess(actor, $"{actorName} Arkadaşlık İksiri ile tüm canavarları kaldırdı! Ödül yok.");
                return RecordAcceptedAction(actor, true);
            }
            else if ((def.Category == CardCategory.OneShot && def.SpecialHandlerId == "pollymorph_monster_keep_treasure") ||
                     (def.Category == CardCategory.Special && def.SpecialHandlerId == "dead_remove_monster_keep_treasure"))
            {
                CardInstanceId targetMonsterId = otherCard.Value != 0 ? otherCard : _combat.Monster;
                if (!RemoveSingleCombatMonster(targetMonsterId, out string removedTitle, out int removedTreasures, out int remaining))
                    return false;
                _deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard);
                if (remaining == 0)
                {
                    FinishCombatWithTreasures(removedTreasures, $"{actorName} {def.TitleTr} oynadı! {removedTitle} kaldırıldı, {removedTreasures} hazine alındı (seviye yok).");
                    return RecordAcceptedAction(actor, true);
                }
                if (removedTreasures > 0)
                {
                    if (_combatHelper.HasValue)
                        QueueOpenTreasureRewards(_combat.Owner, removedTreasures, _combatHelper.Value, 0, finishCombat: false);
                    else _deck.Draw(CardDeckType.Treasure, _combat.Owner, removedTreasures);
                }
                notice = $"{actorName} {def.TitleTr} ile {removedTitle} canavarını kaldırdı ({removedTreasures} hazine, seviye yok)!";
            }
            else if (def.Category == CardCategory.OneShot && def.SpecialHandlerId == "magic_lamp_remove_monster_keep_treasure")
            {
                if (actor != _combat.Owner)
                    return false;
                CardInstanceId targetMonsterId = otherCard.Value != 0 ? otherCard : _combat.Monster;
                if (!RemoveSingleCombatMonster(targetMonsterId, out string removedTitle, out int removedTreasures, out int remaining))
                    return false;
                _deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard);
                _escapeActive = false;
                _reactions = null;
                if (remaining == 0)
                {
                    FinishCombatWithTreasures(removedTreasures, $"{actorName} Sihirli Lamba ile {removedTitle} canavarını uzaklaştırdı! {removedTreasures} hazine alındı (seviye yok).");
                    return RecordAcceptedAction(actor, true);
                }
                BeginSingleCombat(refresh: true);
                SetCombatStage(CombatStage.Decision, notice: $"{actorName} Sihirli Lamba ile {removedTitle} canavarını uzaklaştırdı! Savaş devam ediyor.");
                return RecordAcceptedAction(actor, true);
            }
            else if (def.Category == CardCategory.OneShot && def.SpecialHandlerId == "potion_of_disbelief_multi_monster_treasure")
            {
                CardInstanceId targetMonsterId = otherCard.Value != 0 ? otherCard : _combat.Monster;
                if (!RemoveSingleCombatMonster(targetMonsterId, out string removedTitle, out int removedTreasures, out int remaining))
                    return false;
                _deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard);
                if (remaining == 0)
                {
                    ForceEscapeSuccess(actor, $"{actorName} İnanılmaz İksir ile {removedTitle} canavarını kaldırdı! Tek canavar olduğu için hazine yok.");
                    return RecordAcceptedAction(actor, true);
                }
                _combatTreasureDelta += removedTreasures;
                notice = $"{actorName} İnanılmaz İksir ile {removedTitle} canavarını kaldırdı! Hazine (+{removedTreasures}) kalan canavar yenilirse alınacak.";
            }
            else if (def.Category == CardCategory.Special && def.SpecialHandlerId == "dead_broke_zero_treasures")
            {
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                _combatZeroTreasures = true;
                notice = $"{actorName} Ölümüne Züğürt oynadı! Bu savaşın hazine ödülü sıfırlandı.";
            }
            else if (def.Category == CardCategory.OneShot && def.SpecialHandlerId == "discard_target_clothing_or_armor")
            {
                if (otherCard.Value == 0 ||
                    !_deck.TryGetCard(otherCard, out CardInstance targetItem) ||
                    targetItem.Zone != CardZone.Equipped ||
                    !targetItem.OwnerId.HasValue ||
                    (targetItem.OwnerId.Value != _combat.Owner && targetItem.OwnerId.Value != _combatHelper) ||
                    targetItem.Definition.Category != CardCategory.Equipment ||
                    targetItem.Definition.Slot is CardSlot.Hand1 or CardSlot.Hand2 ||
                    !(targetItem.Definition.Slot is CardSlot.Armor or CardSlot.Head or CardSlot.Footwear ||
                      targetItem.Definition.Tags.IsClothingOrArmor))
                    return false;
                CharacterState victim = _characters[targetItem.OwnerId.Value];
                var context = new CharacterActionContext(_turn.ActivePlayer, TurnPhase.CombatSubflow);
                if (!_equipment.TryRemoveEquipped(victim, targetItem.Id, in context, forced: true, forcedReason: CardZoneChangeReason.Curse))
                    return false;
                _deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard);
                notice = $"{actorName} Uyuz Eden Toz oynadı! {SeatDisplayName(victim.Id)} oyuncusunun {targetItem.Definition.TitleTr} eşyası atıldı.";
            }
            else if (def.Category == CardCategory.OneShot && def.SpecialHandlerId == "force_flee_even_if_winning")
            {
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                ForceEscapeRollNow($"{actorName} Korkaklık İksiri oynadı! Kaçış zarı atıldı.");
                return RecordAcceptedAction(actor, true);
            }
            else if (def.Category == CardCategory.OneShot && def.SpecialHandlerId == "transferral_potion")
            {
                if (!targetPlayer.HasValue || targetPlayer.Value == _combat.Owner ||
                    !_characters.ContainsKey(targetPlayer.Value) || IsAwaitingRespawn(targetPlayer.Value))
                    return false;
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                _reactions = null;
                _combatHelper = null;
                _combatHelperTreasureShare = 0;
                _agreedBaseTreasures = 0;
                _pendingExtraSplit = null;
                _pendingHelper = null;
                _pendingTreasureOffer = 0;
                _helpRequested = false;
                _helpOffers.Clear();
                _combatOwnerOverride = targetPlayer.Value;
                BeginSingleCombat(refresh: true);
                SetCombatStage(CombatStage.Decision, notice: $"{actorName} Atıl Kurt İksiri oynadı! Artık {SeatDisplayName(targetPlayer.Value)} savaşıyor.");
                return RecordAcceptedAction(actor, true);
            }
            else if (def.Category == CardCategory.Special && def.SpecialHandlerId == "trojan_horse")
            {
                if (actor == _combat.Owner)
                    return false;
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                _combatZeroTreasures = true;
                if (otherCard.Value != 0 &&
                    _deck.TryGetCard(otherCard, out CardInstance extraMonster) &&
                    extraMonster.OwnerId == actor && extraMonster.Zone == CardZone.InHand &&
                    extraMonster.Definition.Category == CardCategory.Monster &&
                    extraMonster.Definition.MonsterData != null)
                {
                    _deck.TryMove(otherCard, CardZone.InCombat, null);
                    notice = $"{actorName} Truva Atı oynadı! Hazine sıfırlandı ve {extraMonster.Definition.TitleTr} savaşa katıldı!";
                }
                else
                {
                    notice = $"{actorName} Truva Atı oynadı! Rakibin hazinesi sıfırlandı.";
                }
            }
            else if (def.Category == CardCategory.OneShot &&
                     def.SpecialHandlerId is "auto_escape_1_or_2" or "auto_escape_self" or "auto_escape_unblockable_1_or_2")
            {
                bool isFighter = actor == _combat.Owner || actor == _combatHelper;
                if (!isFighter) return false;
                bool selfOnly = def.SpecialHandlerId == "auto_escape_self";
                if (selfOnly && (_combat.Stage != CombatStage.EscapeWindow || actor != _combat.EscapingPlayer ||
                    CurrentEscapeStep == null || EscapeStepSucceeds(CurrentEscapeStep, _combat.Die)))
                    return false;
                if (def.SpecialHandlerId == "auto_escape_1_or_2" &&
                    (_deck.Cards.Any(c => c.Zone == CardZone.InCombat && c.Definition.Category == CardCategory.Monster &&
                        c.Definition.MonsterData?.CannotRunAway == true) ||
                     _virtualCombatMonsters.Any(copy => _deck.TryGetCard(copy.TemplateMonsterId, out CardInstance template) &&
                         template.Definition.MonsterData?.CannotRunAway == true)))
                    return false;
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                if (selfOnly)
                    ProtectEscapingFighter(actor, $"{actorName} {def.TitleTr} ile otomatik kaçtı!", unblockable: false);
                else
                {
                    // The card explicitly allows one or both fighters; the actor always benefits.
                    if (_escapeSteps.Count == 0) StartEscapeSequence();
                    ProtectEscapingFighter(actor, $"{actorName} {def.TitleTr} ile otomatik kaçtı!",
                        unblockable: def.SpecialHandlerId == "auto_escape_unblockable_1_or_2");
                    if (targetPlayer.HasValue && (targetPlayer == _combat.Owner || targetPlayer == _combatHelper))
                        _automaticEscapePlayers.Add(targetPlayer.Value);
                }
                return RecordAcceptedAction(actor, true);
            }
            else if (def.Category == CardCategory.Special && def.SpecialHandlerId == "help_me_out_here")
            {
                if (_combat.Stage != CombatStage.Decision ||
                    (actor != _combat.Owner && actor != _combatHelper) ||
                    _combat.CanWin || otherCard.Value == 0)
                    return false;
                if (!_deck.TryGetCard(otherCard, out CardInstance targetItem) ||
                    !targetItem.OwnerId.HasValue || targetItem.OwnerId.Value == actor ||
                    targetItem.Zone is not (CardZone.Equipped or CardZone.InBackpack) ||
                    targetItem.Definition.Category != CardCategory.Equipment ||
                    HasCursedThingy(targetItem.Id) || _hirelings.IsCarried(targetItem.Id) || _cheats.IsCheated(targetItem.Id))
                    return false;

                CharacterState actorState = _characters[actor];
                CardBonusIdentity identity = actorState.BonusIdentity;
                if (!CardBonusCalculator.RestrictionsMet(targetItem.Definition, in identity))
                    return false;
                int itemBonus = CalculateCardBonus(targetItem.Definition, in identity,
                    hasCursedThingy: false, attachedEnhancerBonus: _enhancers.GetAttachedBonus(targetItem.Id));
                int projectedPower = _combat.PlayerPower + (_combatDoublePlayer ? itemBonus * 2 : itemBonus);
                bool wouldWin = _combat.WinsTies
                    ? projectedPower >= _combat.MonsterPower
                    : projectedPower > _combat.MonsterPower;
                if (!wouldWin)
                    return false;

                PlayerId victimId = targetItem.OwnerId.Value;
                string victimName = SeatDisplayName(victimId);
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                if (!_deck.TryMove(targetItem.Id, CardZone.InBackpack, actor))
                    return false;

                var activeDefs = _deck.Cards
                    .Where(c => c.OwnerId == actor && c.Zone == CardZone.Equipped &&
                        c.Definition.Category == CardCategory.Equipment &&
                        !_hirelings.IsCarried(c.Id) && !_cheats.IsCheated(c.Id))
                    .Select(c => c.Definition)
                    .Append(targetItem.Definition)
                    .ToArray();
                if (EquipmentSlotValidator.Allows(activeDefs, actorState.IsDwarf))
                    _deck.TryMove(targetItem.Id, CardZone.Equipped, actor);
                else
                    _combatPlayerBonus += itemBonus;

                notice = $"{actorName}, {victimName} oyuncusundan {targetItem.Definition.TitleTr} eşyasını 'Bana Yardım Edin!' ile aldı!";
            }
            else if (def.Category == CardCategory.OneShot && def.TimingWindow == CardTimingWindow.AnyCombat)
            {
                if (def.SpecialHandlerId == "doppelganger_double_solo_power")
                {
                    if (targetSide != 0 || actor != _combat.Owner || _combatDoublePlayer || _combatHelper.HasValue)
                        return false;
                    if (!_deck.TryMove(cardId, CardZone.InCombat, null))
                        return false;
                    _combatDoublePlayer = true;
                    notice = $"{actorName} {def.TitleTr} ile gücünü ikiye katladı!";
                }
                else if (def.SpecialHandlerId == "yuppie_water_per_elf_plus_2")
                {
                    if (targetSide != 0)
                        return false;
                    if (!_deck.TryMove(cardId, CardZone.InCombat, _combat.Owner))
                        return false;
                    int bonus = Math.Max(2, _characters.Values.Count(c => c.IsElf) * 2);
                    _combatPlayerBonus += bonus;
                    notice = $"{actorName} oyuncuya {def.TitleTr} (+{bonus}) oynadı.";
                }
                else if (def.Bonus != null && def.Bonus.BaseBonus > 0 &&
                         (string.IsNullOrEmpty(def.SpecialHandlerId) || def.SpecialHandlerId == "potion_of_halitosis_instakill_nose"))
                {
                    if (targetSide is not (0 or 1))
                        return false;
                    if (!_deck.TryMove(cardId, CardZone.InCombat, targetSide == 0 ? _combat.Owner : (PlayerId?)null))
                        return false;
                    if (targetSide == 0)
                    {
                        int delta = def.Bonus.BaseBonus;
                        if (def.SpecialHandlerId == "potion_of_halitosis_instakill_nose" &&
                            _deck.TryGetCard(_combat.Monster, out CardInstance monster) &&
                            monster.Definition.CardId == "base_floating_nose")
                            delta = 99;
                        _combatPlayerBonus += delta;
                        notice = $"{actorName} oyuncuya {def.TitleTr} (+{delta}) oynadı.";
                    }
                    else
                    {
                        _combatMonsterBonus += def.Bonus.BaseBonus;
                        notice = $"{actorName} canavara {def.TitleTr} (+{def.Bonus.BaseBonus}) oynadı.";
                    }
                }
                else
                {
                    return false;
                }
            }
            else
            {
                return false;
            }

            BeginSingleCombat(refresh: true);
            if (_combat.Stage == CombatStage.VictoryWindow && !_combat.CanWin)
            {
                _reactions = null;
                SetCombatStage(CombatStage.Decision, notice: def.TitleTr + " gücü değiştirdi! Zafer iptal edildi, kararını yeniden seç.");
            }
            else
            {
                SetCombatStage(_combat.Stage, notice: notice);
            }
            return RecordAcceptedAction(actor, true);
        }

        public bool TryRequestOpenCombatHelp(PlayerId actor)
        {
            if (_turn?.Phase != TurnPhase.CombatSubflow || _combat == null ||
                _combat.Stage != CombatStage.Decision || _turn.ActivePlayer != actor ||
                !CanControlSeat(actor) || _settlingCombat || _combatHelper.HasValue ||
                _noHelperCurse.Contains(actor) ||
                HasActiveMonsterHandler("solo_fight_only_no_helper") ||
                HasActiveMonsterHandler("giant_skunk_restrict_outsider_cards_and_stench"))
                return false;
            bool isUndead = HasUndeadCombatMonster();
            if (isUndead && _necrophobiaCurse.Contains(actor))
                return false;

            _helpRequested = true;
            _helpOffers.Clear();
            foreach (LobbySeat seat in Lobby.Seats)
            {
                if (seat.Id == actor || !IsBotControlled(seat.Id) || IsAwaitingRespawn(seat.Id))
                    continue;
                if (isUndead && _necrophobiaCurse.Contains(seat.Id))
                    continue;
                int ask = _characters[seat.Id].IsElf
                    ? Math.Min(_combat.Treasures, 1)
                    : (_combat.Treasures >= 2 ? 1 + (seat.Id.Value % 2) : _combat.Treasures);
                _helpOffers[seat.Id] = Math.Clamp(ask, 0, _combat.Treasures);
            }
            BeginSingleCombat(refresh: true);
            SetCombatStage(CombatStage.Decision, notice: $"{SeatDisplayName(actor)} yardım istedi! Oyuncular teklif sunabilir.");
            return RecordAcceptedAction(actor, true);
        }

        public bool TrySubmitHelpBid(PlayerId bidder, int requestedTreasures)
        {
            if (_turn?.Phase != TurnPhase.CombatSubflow || _combat == null ||
                _combat.Stage != CombatStage.Decision || !_helpRequested || _combatHelper.HasValue ||
                bidder == _combat.Owner || !CanControlSeat(bidder) || IsAwaitingRespawn(bidder) ||
                requestedTreasures < 0 || requestedTreasures > _combat.Treasures)
                return false;
            if (HasUndeadCombatMonster() && _necrophobiaCurse.Contains(bidder))
                return false;

            _helpOffers[bidder] = requestedTreasures;
            BeginSingleCombat(refresh: true);
            SetCombatStage(CombatStage.Decision, notice: $"{SeatDisplayName(bidder)} {requestedTreasures} hazine karşılığında yardım teklif etti.");
            return RecordAcceptedAction(bidder, true);
        }

        public bool TryAcceptHelpBid(PlayerId owner, PlayerId bidder)
        {
            if (_turn?.Phase != TurnPhase.CombatSubflow || _combat == null ||
                _combat.Stage != CombatStage.Decision || _combat.Owner != owner ||
                !CanControlSeat(owner) || _combatHelper.HasValue ||
                !_helpOffers.TryGetValue(bidder, out int share))
                return false;
            if (HasActiveMonsterHandler("lust_monster_require_opposite_sex_helper") &&
                _characters[bidder].Gender == _characters[_combat.Owner].Gender)
                return false;

            _combatHelper = bidder;
            _combatHelperTreasureShare = share;
            _agreedBaseTreasures = _combat.Treasures;
            _helpRequested = false;
            _helpOffers.Clear();
            BeginSingleCombat(refresh: true);
            SetCombatStage(CombatStage.Decision, notice: $"{SeatDisplayName(bidder)} savaşa katıldı ({share} hazine)!");
            return RecordAcceptedAction(owner, true);
        }

        public bool TryOfferCombatHelp(PlayerId actor, PlayerId target, int treasureShare)
        {
            if (_turn?.Phase != TurnPhase.CombatSubflow || _combat == null ||
                _combat.Stage != CombatStage.Decision || _turn.ActivePlayer != actor ||
                !CanControlSeat(actor) || _settlingCombat || _combatHelper.HasValue ||
                _pendingHelper.HasValue || target == actor || !_characters.ContainsKey(target) ||
                IsAwaitingRespawn(target) || treasureShare < 0 || treasureShare > _combat.Treasures ||
                _noHelperCurse.Contains(actor) ||
                HasActiveMonsterHandler("solo_fight_only_no_helper") ||
                HasActiveMonsterHandler("giant_skunk_restrict_outsider_cards_and_stench"))
                return false;
            if (HasActiveMonsterHandler("lust_monster_require_opposite_sex_helper") &&
                _characters[target].Gender == _characters[actor].Gender)
                return false;
            if (HasUndeadCombatMonster() && (_necrophobiaCurse.Contains(actor) || _necrophobiaCurse.Contains(target)))
                return false;
            if (HasEquippedHandler(actor, "kneepads_of_allure_forced_helper_elf_can_win_owner_cannot") &&
                treasureShare == 0 && _characters[target].Level > _characters[actor].Level)
            {
                _combatHelper = target;
                _combatHelperTreasureShare = 0;
                _agreedBaseTreasures = _combat.Treasures;
                _forcedKneepadsHelper = true;
                _helpRequested = false;
                _helpOffers.Clear();
                BeginSingleCombat(refresh: true);
                SetCombatStage(_combat.Stage, notice: $"{SeatDisplayName(actor)} Cezbedici Dizlikler ile {SeatDisplayName(target)} oyuncusunu yardıma zorladı!");
                return RecordAcceptedAction(actor, true);
            }

            string actorName = Lobby.Seats.Where(s => s.Id == actor).Select(s => s.Name).FirstOrDefault() ?? "Oyuncu";
            string targetName = Lobby.Seats.Where(s => s.Id == target).Select(s => s.Name).FirstOrDefault() ?? "Oyuncu";

            if (IsBotControlled(target))
            {
                bool accept = treasureShare >= 1 || _characters[target].IsElf || _combat.Treasures == 0;
                if (accept)
                {
                    _combatHelper = target;
                    _combatHelperTreasureShare = treasureShare;
                    _agreedBaseTreasures = _combat.Treasures;
                    BeginSingleCombat(refresh: true);
                    SetCombatStage(_combat.Stage, notice: $"{targetName} yardımı kabul etti ({treasureShare} hazine)!");
                }
                else
                {
                    SetCombatStage(_combat.Stage, notice: $"{targetName} teklifi reddetti (en az 1 hazine istiyor).");
                }
                return RecordAcceptedAction(actor, true);
            }

            _pendingHelper = target;
            _pendingTreasureOffer = treasureShare;
            BeginSingleCombat(refresh: true);
            SetCombatStage(_combat.Stage, notice: $"{actorName}, {targetName} oyuncusundan yardım istedi ({treasureShare} hazine).");
            return RecordAcceptedAction(actor, true);
        }

        public bool TryRespondCombatHelp(PlayerId responder, bool accept)
        {
            if (_turn?.Phase != TurnPhase.CombatSubflow || _combat == null ||
                _combat.Stage != CombatStage.Decision || _pendingHelper != responder ||
                !CanControlSeat(responder) || _settlingCombat)
                return false;

            int offer = _pendingTreasureOffer;
            _pendingHelper = null;
            _pendingTreasureOffer = 0;
            string responderName = Lobby.Seats.Where(s => s.Id == responder).Select(s => s.Name).FirstOrDefault() ?? "Oyuncu";

            if (accept)
            {
                _combatHelper = responder;
                _combatHelperTreasureShare = offer;
                _agreedBaseTreasures = _combat.Treasures;
                BeginSingleCombat(refresh: true);
                SetCombatStage(_combat.Stage, notice: $"{responderName} savaşa katıldı ({offer} hazine)!");
            }
            else
            {
                BeginSingleCombat(refresh: true);
                SetCombatStage(_combat.Stage, notice: $"{responderName} yardım teklifini reddetti.");
            }
            return RecordAcceptedAction(responder, true);
        }

        public bool TryUseClassAbility(PlayerId actor, ClassAbilityKind ability, CardInstanceId discardCard,
            PlayerId? target = null, CardInstanceId otherCard = default)
        {
            if (ability == ClassAbilityKind.OrcSacrificeLevel)
                return TryOrcSacrificeLevel(actor);
            if (ability == ClassAbilityKind.ThiefSteal)
                return TryThiefSteal(actor, discardCard, otherCard);

            if (_turn?.Phase != TurnPhase.CombatSubflow || _combat == null ||
                !CanControlSeat(actor) || IsAwaitingRespawn(actor) || _escapeDeaths.ContainsKey(actor) || _settlingCombat ||
                !_characters.TryGetValue(actor, out CharacterState actorState))
                return false;

            bool isFighter = actor == _combat.Owner || _combatHelper == actor;
            string actorName = SeatDisplayName(actor);

            switch (ability)
            {
                case ClassAbilityKind.WarriorBerserk:
                    if (_combat.Stage is not (CombatStage.Decision or CombatStage.VictoryWindow) ||
                        !isFighter || !actorState.Classes.Contains("warrior") || _warriorDiscardCount.GetValueOrDefault(actor) >= 3 ||
                        !TryDiscardHandCard(actor, discardCard))
                        return false;
                    _warriorDiscardCount[actor] = _warriorDiscardCount.GetValueOrDefault(actor) + 1;
                    _combatPlayerBonus += 1;
                    BeginSingleCombat(refresh: true);
                    SetCombatStage(_combat.Stage, notice: $"{actorName} Savaşçı Öfkesi ile +1 güç kazandı ({_warriorDiscardCount.GetValueOrDefault(actor)}/3).");
                    return RecordAcceptedAction(actor, true);

                case ClassAbilityKind.ClericTurning:
                    if (_combat.Stage is not (CombatStage.Decision or CombatStage.VictoryWindow) ||
                        !isFighter ||
                        (!actorState.Classes.Contains("cleric") && !HasActiveProtection(actor, "grant_cleric_turning_ability")) ||
                        _clericDiscardCount.GetValueOrDefault(actor) >= 3 ||
                        !HasUndeadCombatMonster() ||
                        !TryDiscardHandCard(actor, discardCard))
                        return false;
                    _clericDiscardCount[actor] = _clericDiscardCount.GetValueOrDefault(actor) + 1;
                    _combatPlayerBonus += 3;
                    BeginSingleCombat(refresh: true);
                    SetCombatStage(_combat.Stage, notice: $"{actorName} Keşiş Ölü Kovma ile +3 güç kazandı ({_clericDiscardCount.GetValueOrDefault(actor)}/3).");
                    return RecordAcceptedAction(actor, true);

                case ClassAbilityKind.WizardCharm:
                    if (_combat.Stage != CombatStage.Decision || !isFighter ||
                        !actorState.Classes.Contains("wizard"))
                        return false;
                    CardInstance[] hand = _deck.Cards.Where(c => c.OwnerId == actor && c.Zone == CardZone.InHand).ToArray();
                    if (hand.Length < 3)
                        return false;
                    CardInstance[] realMonsters = _deck.Cards
                        .Where(c => c.Zone == CardZone.InCombat && c.Definition.Category == CardCategory.Monster)
                        .ToArray();
                    int totalMonsters = realMonsters.Length + _virtualCombatMonsters.Count;
                    if (totalMonsters == 0)
                        return false;
                    CardInstanceId targetMonsterId = discardCard.Value == 0 ? _combat.Monster : discardCard;
                    CardInstance charmedReal = realMonsters.FirstOrDefault(m => m.Id == targetMonsterId);
                    VirtualCombatMonster charmedVirtual = charmedReal == null
                        ? _virtualCombatMonsters.FirstOrDefault(v => v.SourceCardId == targetMonsterId)
                        : null;
                    if (charmedReal == null && charmedVirtual == null)
                        return false;
                    foreach (CardInstance c in hand)
                        _deck.TryMove(c.Id, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard);
                    int charmTreasures;
                    string charmedTitle;
                    if (charmedReal != null)
                    {
                        charmedTitle = charmedReal.Definition.TitleTr;
                        charmTreasures = totalMonsters == 1
                            ? _combat.Treasures
                            : (_noTreasureCurse.Contains(_combat.Owner) ? 0 : Math.Max(0, charmedReal.Definition.MonsterData?.TreasuresReward ?? 0));
                        _deck.TryMove(charmedReal.Id, CardZone.InDiscard, null);
                    }
                    else
                    {
                        charmedTitle = charmedVirtual.TitleTr;
                        charmTreasures = _noTreasureCurse.Contains(_combat.Owner) ? 0 : Math.Max(0, charmedVirtual.Treasures);
                        _virtualCombatMonsters.Remove(charmedVirtual);
                        _deck.TryMove(charmedVirtual.SourceCardId, CardZone.InDiscard, null);
                    }
                    int remainingMonsters = totalMonsters - 1;
                    if (remainingMonsters == 0)
                    {
                        if (_combatHelper.HasValue)
                        {
                            int helperShare = Math.Min(charmTreasures, Math.Max(0, _combatHelperTreasureShare));
                            int ownerShare = Math.Max(0, charmTreasures - helperShare);
                            PlayerId helperId = _combatHelper.Value;
                            SetCombatStage(CombatStage.Won, notice: $"{actorName} Cazibe Büyüsü ile {charmedTitle} canavarını büyüleyip ıskartaya çıkardı! Seviye yok, {charmTreasures} hazine paylaşıldı.");
                            QueueOpenTreasureRewards(_combat.Owner, ownerShare, helperId, helperShare);
                            return RecordAcceptedAction(actor, true);
                        }
                        else
                        {
                            SetCombatStage(CombatStage.Won, notice: $"{actorName} Cazibe Büyüsü ile {charmedTitle} canavarını büyüleyip ıskartaya çıkardı! Seviye yok, {charmTreasures} hazine alındı.");
                            if (charmTreasures > 0) _deck.Draw(CardDeckType.Treasure, _combat.Owner, charmTreasures);
                        }
                        _turn.TryFinishCombat();
                    }
                    else
                    {
                        if (charmTreasures > 0)
                        {
                            if (_combatHelper.HasValue)
                                QueueOpenTreasureRewards(_combat.Owner, charmTreasures, _combatHelper.Value, 0, finishCombat: false);
                            else _deck.Draw(CardDeckType.Treasure, _combat.Owner, charmTreasures);
                        }
                        BeginSingleCombat(refresh: true);
                        SetCombatStage(CombatStage.Decision, notice: $"{actorName} Cazibe Büyüsü ile {charmedTitle} canavarını büyüleyip ıskartaya çıkardı (seviye yok, {charmTreasures} hazine)! Kalan canavar(lar)la savaş devam ediyor.");
                    }
                    return RecordAcceptedAction(actor, true);

                case ClassAbilityKind.WizardFlight:
                    if (_combat.Stage != CombatStage.EscapeWindow ||
                        actor != (_combat.EscapingPlayer ?? _combat.Owner) || !actorState.Classes.Contains("wizard") ||
                        _wizardFlightDiscardCount.GetValueOrDefault(actor) >= 3 ||
                        !TryDiscardHandCard(actor, discardCard))
                        return false;
                    _wizardFlightDiscardCount[actor] = _wizardFlightDiscardCount.GetValueOrDefault(actor) + 1;
                    BeginSingleCombat(refresh: true);
                    SetCombatStage(_combat.Stage, notice: $"{actorName} Uçma Büyüsü ile kaçış zarına +1 ekledi ({_wizardFlightDiscardCount.GetValueOrDefault(actor)}/3).");
                    return RecordAcceptedAction(actor, true);

                case ClassAbilityKind.ThiefBackstab:
                    if (_combat.Stage is not (CombatStage.Decision or CombatStage.VictoryWindow) ||
                        isFighter || !actorState.Classes.Contains("thief") ||
                        !target.HasValue || (target.Value != _combat.Owner && target.Value != _combatHelper) ||
                        HasActiveProtection(target.Value, "block_thief_steal_and_backstab") ||
                        _backstabbedTargets.Contains((actor, target.Value)) ||
                        !TryDiscardHandCard(actor, discardCard))
                        return false;
                    _backstabbedTargets.Add((actor, target.Value));
                    _combatPlayerBonus -= 2;
                    string victimName = SeatDisplayName(target.Value);
                    BeginSingleCombat(refresh: true);
                    if (_combat.Stage == CombatStage.VictoryWindow && !_combat.CanWin)
                    {
                        _reactions = null;
                        SetCombatStage(CombatStage.Decision, notice: $"{actorName}, {victimName} oyuncusunu arkadan bıçakladı (-2)! Zafer iptal edildi.");
                    }
                    else
                    {
                        SetCombatStage(_combat.Stage, notice: $"{actorName}, {victimName} oyuncusunu arkadan bıçakladı (-2).");
                    }
                    return RecordAcceptedAction(actor, true);

                case ClassAbilityKind.MonsterSpecialAction:
                    return TryMonsterSpecialAction(actor, actorState, discardCard, otherCard);

                default:
                    return false;
            }
        }

        private bool RemoveSingleCombatMonster(CardInstanceId targetMonsterId, out string removedTitle, out int removedTreasures, out int remainingCount)
        {
            removedTitle = string.Empty;
            removedTreasures = 0;
            remainingCount = ActiveCombatMonsterCount();
            CardInstance[] realMonsters = _deck.Cards
                .Where(c => c.Zone == CardZone.InCombat && c.Definition.Category == CardCategory.Monster)
                .ToArray();
            CardInstance targetReal = realMonsters.FirstOrDefault(m => m.Id == targetMonsterId);
            if (targetReal != null)
            {
                removedTitle = targetReal.Definition.TitleTr;
                removedTreasures = _noTreasureCurse.Contains(_combat.Owner) ? 0 : Math.Max(0, targetReal.Definition.MonsterData?.TreasuresReward ?? 0);
                _deck.TryMove(targetReal.Id, CardZone.InDiscard, null);
                remainingCount = ActiveCombatMonsterCount();
                return true;
            }
            VirtualCombatMonster targetVirtual = _virtualCombatMonsters.FirstOrDefault(v => v.SourceCardId == targetMonsterId);
            if (targetVirtual != null)
            {
                removedTitle = targetVirtual.TitleTr;
                removedTreasures = _noTreasureCurse.Contains(_combat.Owner) ? 0 : Math.Max(0, targetVirtual.Treasures);
                _virtualCombatMonsters.Remove(targetVirtual);
                _deck.TryMove(targetVirtual.SourceCardId, CardZone.InDiscard, null);
                remainingCount = ActiveCombatMonsterCount();
                return true;
            }
            return false;
        }

        private void ClearAllCombatMonsters()
        {
            foreach (CardInstance m in _deck.Cards.Where(c => c.Zone == CardZone.InCombat && c.Definition.Category == CardCategory.Monster).ToArray())
                _deck.TryMove(m.Id, CardZone.InDiscard, null);
            foreach (VirtualCombatMonster vm in _virtualCombatMonsters)
                _deck.TryMove(vm.SourceCardId, CardZone.InDiscard, null);
            _virtualCombatMonsters.Clear();
            foreach (CardInstance enh in _deck.Cards.Where(c => c.Zone == CardZone.InCombat && c.Definition.Category == CardCategory.Enhancer).ToArray())
                _deck.TryMove(enh.Id, CardZone.InDiscard, null);
            _combatEnhancerIds.Clear();
        }

        private void FinishCombatWithTreasures(int treasures, string notice)
        {
            _escapeActive = false;
            _reactions = null;
            if (_combatHelper.HasValue)
            {
                int helperShare = Math.Min(treasures, Math.Max(0, _combatHelperTreasureShare));
                int ownerShare = Math.Max(0, treasures - helperShare);
                PlayerId helperId = _combatHelper.Value;
                SetCombatStage(CombatStage.Won, notice: notice);
                QueueOpenTreasureRewards(_combat.Owner, ownerShare, helperId, helperShare);
                return;
            }
            else
            {
                SetCombatStage(CombatStage.Won, notice: notice);
                if (treasures > 0) _deck.Draw(CardDeckType.Treasure, _combat.Owner, treasures);
            }
            _turn.TryFinishCombat();
        }

        private void ForceEscapeSuccess(PlayerId actor, string notice)
        {
            _escapeActive = false;
            _reactions = null;
            SetCombatStage(CombatStage.Escaped, notice: notice);
            _turn.TryFinishCombat();
        }

        private bool HasOtherPlayerWithGlue(PlayerId escapingActor) =>
            _deck.Cards.Any(c => c.Zone == CardZone.InHand && c.OwnerId.HasValue &&
                c.OwnerId.Value != escapingActor && !IsAwaitingRespawn(c.OwnerId.Value) &&
                c.Definition.SpecialHandlerId == "flask_of_glue_reroll");

        private void ForceEscapeOrGlueWindow(PlayerId actor, string notice, bool unblockable = false)
        {
            if (_escapeSteps.Count == 0) StartEscapeSequence();
            ProtectEscapingFighter(actor, notice, unblockable);
        }

        private bool TryThiefSteal(PlayerId actor, CardInstanceId discardCard, CardInstanceId targetItemId)
        {
            if (_turn == null || _characters == null || _deck == null ||
                _turn.Phase is (TurnPhase.CombatSubflow or TurnPhase.DeathLooting) ||
                !CanControlSeat(actor) || IsAwaitingRespawn(actor) ||
                !_characters.TryGetValue(actor, out CharacterState actorState) ||
                (!actorState.Classes.Contains("thief") || actorState.Level <= 1))
                return false;
            if (discardCard.Value == 0 || targetItemId.Value == 0 ||
                !_deck.TryGetCard(targetItemId, out CardInstance targetItem) ||
                !targetItem.OwnerId.HasValue || targetItem.OwnerId.Value == actor)
                return false;

            PlayerId victim = targetItem.OwnerId.Value;
            if (IsAwaitingRespawn(victim) ||
                targetItem.Zone is not (CardZone.Equipped or CardZone.InBackpack) ||
                targetItem.Definition.Category != CardCategory.Equipment ||
                targetItem.Definition.IsBig)
                return false;
            if (HasActiveProtection(victim, "block_thief_steal_and_backstab"))
                return false;
            if (!TryDiscardHandCard(actor, discardCard))
                return false;

            _thiefStealNonce++;
            var rng = new SeededRng(_matchSeed ^ ((ulong)_thiefStealNonce * 0x9E3779B97F4A7C15UL) ^ (ulong)actor.Value);
            int die = rng.NextInt(6) + 1;
            bool hasLoadedDie = _deck.Cards.Any(c => c.OwnerId == actor && c.Zone == CardZone.InHand &&
                c.Definition.SpecialHandlerId == "loaded_die_set_face");
            if (hasLoadedDie)
            {
                _pendingThiefRoll = new PendingThiefRollState(actor, victim, targetItem.Id,
                    targetItem.Definition.CardId, die, ++_thiefRollRevision);
                ActionNotice = $"{SeatDisplayName(actor)} hırsızlık için {die} attı. Hileli Zar oynayabilir veya sonucu kabul edebilir.";
                return RecordAcceptedAction(actor, true);
            }
            return ResolveThiefStealOutcome(actor, victim, targetItem, die);
        }

        public bool TryResolveThiefRoll(PlayerId actor, CardInstanceId loadedDieCard, int newFace, int revision)
        {
            var pending = _pendingThiefRoll;
            if (pending == null || pending.Thief != actor || pending.Revision != revision ||
                !CanControlSeat(actor) || IsAwaitingRespawn(actor))
                return false;
            if (!_deck.TryGetCard(pending.TargetItem, out CardInstance targetItem))
            {
                _pendingThiefRoll = null;
                return false;
            }
            int die = pending.Die;
            if (loadedDieCard.Value != 0)
            {
                if (newFace is < 1 or > 6 ||
                    !_deck.TryGetCard(loadedDieCard, out CardInstance dieCard) ||
                    dieCard.OwnerId != actor || dieCard.Zone != CardZone.InHand ||
                    dieCard.Definition.SpecialHandlerId != "loaded_die_set_face" ||
                    !_deck.TryMove(loadedDieCard, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard))
                    return false;
                die = newFace;
            }
            _pendingThiefRoll = null;
            return ResolveThiefStealOutcome(actor, pending.Victim, targetItem, die);
        }

        private bool ResolveThiefStealOutcome(PlayerId actor, PlayerId victim, CardInstance targetItem, int die)
        {
            CharacterState actorState = _characters[actor];
            string actorName = SeatDisplayName(actor);
            string victimName = SeatDisplayName(victim);

            if (die >= 4)
            {
                if (!TransferTableItemToBackpack(targetItem.Id, victim, actor, CardZoneChangeReason.Stolen)) return false;
                ActionNotice = $"{actorName} {die} attı ve {victimName}'in {targetItem.Definition.TitleTr} eşyasını çaldı!";
            }
            else
            {
                actorState.SetResolvedLevel(Math.Max(1, actorState.Level - 1));
                ActionNotice = $"{actorName} hırsızlıkta {die} attı! Yakalandı ve 1 seviye kaybetti.";
            }
            return RecordAcceptedAction(actor, true);
        }

        private void ForceEscapeRollNow(string notice)
        {
            StartEscapeSequence();
            SetCombatStage(CombatStage.EscapeWindow, notice: notice + " " + EscapeStepNotice());
        }

        private int CalculateMonsterIdentityBonus(CardDefinition monster, CharacterState character)
        {
            bool AppliesTo(CharacterState combatant, CardConditionalBonus condition)
            {
                var identity = combatant.BonusIdentity;
                bool applies = condition.ConditionType switch
                {
                    "race" => identity.Races.Contains(condition.ConditionValue) ||
                        (condition.ConditionValue == "dwarf" && HasActiveProtection(combatant.Id, "fake_beard_dwarf_weapons_and_monsters")),
                    "class" => identity.Classes.Contains(condition.ConditionValue),
                    "gender" => condition.ConditionValue == identity.Gender,
                    "server_day_of_week" => string.Equals(condition.ConditionValue, _calendar.UtcNow.DayOfWeek.ToString(), StringComparison.OrdinalIgnoreCase),
                    _ => false
                };
                if (!applies) return false;
                return condition.Delta <= 0 ||
                    !((condition.ConditionType == "race" && combatant.HasHalfBreed && combatant.Races.Count == 1) ||
                      (condition.ConditionType == "class" && combatant.HasSuperMunchkin && combatant.Classes.Count == 1));
            }
            CharacterState helper = null;
            if (_combatHelper.HasValue) _characters.TryGetValue(_combatHelper.Value, out helper);
            int sum = 0;
            int maximum = int.MinValue;
            bool matched = false;
            foreach (var condition in monster.Bonus.ConditionalBonuses)
            {
                if (!AppliesTo(character, condition) && (helper == null || !AppliesTo(helper, condition))) continue;
                // A condition applies once even when both fighters share the matching identity.
                matched = true;
                sum += condition.Delta;
                maximum = Math.Max(maximum, condition.Delta);
            }
            return monster.Bonus.BaseBonus +
                (monster.Bonus.CombineMode == BonusCombineMode.Max && matched ? maximum : sum);
        }

        private bool HasEquippedHandler(PlayerId player, string handlerId) =>
            _deck.Cards.Any(c => c.OwnerId == player && c.Zone == CardZone.Equipped &&
                c.Definition.SpecialHandlerId == handlerId && !HasCursedThingy(c.Id));

        private bool HasActiveMonsterHandler(string handlerId) =>
            _deck.Cards.Any(c => c.Zone == CardZone.InCombat &&
                c.Definition.Category == CardCategory.Monster &&
                c.Definition.SpecialHandlerId == handlerId);

        private bool HasActiveMonsterId(string cardId) =>
            _deck.Cards.Any(c => c.Zone == CardZone.InCombat &&
                c.Definition.Category == CardCategory.Monster &&
                c.Definition.CardId == cardId);

        private int GetEquippedSlotBonus(PlayerId player, Func<CardDefinition, bool> predicate)
        {
            if (!_characters.TryGetValue(player, out CharacterState st)) return 0;
            CardBonusIdentity id = st.BonusIdentity;
            return _deck.Cards
                .Where(c => c.OwnerId == player && c.Zone == CardZone.Equipped &&
                    c.Definition.Category == CardCategory.Equipment &&
                    !HasCursedThingy(c.Id) && predicate(c.Definition))
                .Sum(c => CalculateCardBonus(c.Definition, in id));
        }

        private bool TryOrcSacrificeLevel(PlayerId actor)
        {
            if (_turn == null || _characters == null || !CanControlSeat(actor) || IsAwaitingRespawn(actor) ||
                !_characters.TryGetValue(actor, out CharacterState ch) ||
                !ch.Races.Contains("orc") || ch.Level <= 1)
                return false;

            if (_turn.Phase == TurnPhase.KickOpenTheDoor && _revealedDoor.HasValue &&
                _deck.TryGetCard(_revealedDoor.Value, out CardInstance rev) &&
                rev.Zone == CardZone.RevealedOnTable && rev.Definition.Category == CardCategory.Curse)
            {
                ch.SetResolvedLevel(ch.Level - 1);
                _deck.TryMove(rev.Id, CardZone.InDiscard, null);
                _revealedDoor = null;
                ActionNotice = $"{SeatDisplayName(actor)} Ork yeteneğiyle 1 seviye feda edip {rev.Definition.TitleTr} lanetini iptal etti!";
                _turn.TryFinishDoorResolution();
                return RecordAcceptedAction(actor, true);
            }

            bool cleared = _chickenOnHead.Remove(actor) || _malignMirror.Remove(actor) ||
                           _noHelperCurse.Remove(actor) || _noFootwearCurse.Remove(actor) ||
                           _noTreasureCurse.Remove(actor) || _necrophobiaCurse.Remove(actor) ||
                           _tinyHandsCurse.Remove(actor) || _noHandItemsNextCombat.Remove(actor);
            if (!cleared) cleared = ch.TryClearGenderPenalty();
            if (!cleared) return false;
            ch.SetResolvedLevel(ch.Level - 1);
            ActionNotice = $"{SeatDisplayName(actor)} Ork yeteneğiyle 1 seviye feda edip aktif laneti iptal etti!";
            if (_turn.Phase == TurnPhase.CombatSubflow && _combat != null)
            {
                BeginSingleCombat(refresh: true);
                SetCombatStage(_combat.Stage, notice: ActionNotice);
            }
            return RecordAcceptedAction(actor, true);
        }

        private bool TryMonsterSpecialAction(PlayerId actor, CharacterState actorState, CardInstanceId itemCardId, CardInstanceId otherCard = default)
        {
            string actorName = SeatDisplayName(actor);
            bool isFighter = actor == _combat.Owner || actor == _combatHelper;
            if (isFighter && itemCardId.Value != 0 && _deck.TryGetCard(itemCardId, out CardInstance item) && item.OwnerId == actor)
            {
                if (item.Definition.SpecialHandlerId == "rat_on_a_stick_escape_lte_8" &&
                    item.Zone is (CardZone.Equipped or CardZone.InBackpack))
                {
                    bool allLte8 = _deck.Cards.Where(c => c.Zone == CardZone.InCombat && c.Definition.Category == CardCategory.Monster)
                        .All(m => (m.Definition.MonsterData?.MonsterLevel ?? 99) <= 8);
                    if (!allLte8) return false;
                    _deck.TryMove(item.Id, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard);
                    ForceEscapeOrGlueWindow(actor, $"{actorName} Fare Şiş'i atarak otomatik kaçtı!");
                    return RecordAcceptedAction(actor, true);
                }
                if (HasActiveMonsterHandler("pitbull_discard_pole_for_auto_escape") &&
                    item.Zone is (CardZone.Equipped or CardZone.InBackpack or CardZone.InHand) &&
                    CardDefinition.IsPitbullPoleOrStaff(item.Definition.CardId))
                {
                    _deck.TryMove(item.Id, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard);
                    ForceEscapeOrGlueWindow(actor, $"{actorName} Pitbull'a {item.Definition.TitleTr} atıp otomatik kaçtı!");
                    return RecordAcceptedAction(actor, true);
                }
            }

            if (actor != _combat.Owner) return false;

            if (TrySkipNonPursuingMonsters(actorState, out string skipNotice))
            {
                SetCombatStage(_combat.Stage, notice: skipNotice);
                return RecordAcceptedAction(actor, true);
            }

            if (string.Equals(actorState.Gender, "female", StringComparison.OrdinalIgnoreCase) && TryRemoveMonsterByHandler("amazon_skip_female_grant_treasure", out int remA))
            {
                if (remA == 0) FinishCombatWithTreasures(1, $"{actorName} Amazon ile savaşmadı ve 1 hazine aldı!");
                else { _deck.Draw(CardDeckType.Treasure, actor, 1); BeginSingleCombat(refresh: true); SetCombatStage(CombatStage.Decision, notice: "Amazon pas geçildi (+1 hazine)."); }
                return RecordAcceptedAction(actor, true);
            }
            if (actorState.Classes.Contains("thief") && HasActiveMonsterHandler("lawyers_skip_thief_swap_2"))
            {
                bool exchange = itemCardId.Value != 0 || otherCard.Value != 0;
                if (exchange && (itemCardId.Value == 0 || otherCard.Value == 0 || itemCardId == otherCard ||
                    !_deck.TryGetCard(itemCardId, out CardInstance first) || first.OwnerId != actor ||
                    first.Zone != CardZone.InHand || first.DeckType != CardDeckType.Treasure ||
                    !_deck.TryGetCard(otherCard, out CardInstance second) || second.OwnerId != actor ||
                    second.Zone != CardZone.InHand || second.DeckType != CardDeckType.Treasure)) return false;
                if (!TryRemoveMonsterByHandler("lawyers_skip_thief_swap_2", out int remainingLawyers)) return false;
                int count = exchange ? 2 : 0;
                if (exchange)
                {
                    _deck.TryMove(itemCardId, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard);
                    _deck.TryMove(otherCard, CardZone.InDiscard, null, CardZoneChangeReason.VoluntaryDiscard);
                }
                string lawyerNotice = $"{actorName} Avukatlar ile sava\u015fmad\u0131 ({count} hazine yenilendi, seviye yok).";
                if (remainingLawyers == 0) FinishCombatWithTreasures(count, lawyerNotice);
                else
                {
                    if (count > 0) _deck.Draw(CardDeckType.Treasure, actor, count);
                    BeginSingleCombat(refresh: true);
                    SetCombatStage(CombatStage.Decision, notice: lawyerNotice);
                }
                return RecordAcceptedAction(actor, true);
            }

            if (!actorState.Races.Contains("halfling") && TryRemoveMonsterByHandler("stoned_golem_non_halfling_can_wave_and_pass", out int remG))
            {
                if (remG == 0) ForceEscapeSuccess(actor, $"{actorName} Kafası Güzel Golem'i pas geçti.");
                else { BeginSingleCombat(refresh: true); SetCombatStage(CombatStage.Decision, notice: "Kafası Güzel Golem pas geçildi."); }
                return RecordAcceptedAction(actor, true);
            }
            if (actorState.Classes.Contains("cleric") && TryRemoveMonsterByHandler("cleric_chase_away_for_treasure", out int remV, out int vTr))
            {
                if (remV == 0) FinishCombatWithTreasures(vTr, $"{actorName} Keşiş olduğu için Vampir Özentisi'ni uzaklaştırdı ({vTr} hazine)!");
                else { if (vTr > 0) _deck.Draw(CardDeckType.Treasure, actor, vTr); BeginSingleCombat(refresh: true); SetCombatStage(CombatStage.Decision, notice: "Vampir Özentisi uzaklaştırıldı."); }
                return RecordAcceptedAction(actor, true);
            }
            if (actorState.Races.Contains("orc") && TryRemoveMonsterByHandler("plague_rats_flee_from_orc", out int remR, out int rTr))
            {
                if (remR == 0) FinishCombatWithTreasures(rTr, $"{actorName} Ork olduğu için Heder Olmuş Fareler kaçtı ({rTr} hazine)!");
                else { if (rTr > 0) _deck.Draw(CardDeckType.Treasure, actor, rTr); BeginSingleCombat(refresh: true); SetCombatStage(CombatStage.Decision, notice: "Heder Olmuş Fareler kaçtı."); }
                return RecordAcceptedAction(actor, true);
            }
            bool hasSpikedCodpiece = _deck.Cards.Any(c => c.OwnerId == actor && c.Zone == CardZone.Equipped && c.Definition.CardId == "db_spiked_codpiece");
            if ((string.Equals(actorState.Gender, "female", StringComparison.OrdinalIgnoreCase) || hasSpikedCodpiece) &&
                TryRemoveMonsterByHandler("psycho_squirrel_skip_female_or_spiked_codpiece", out int remS))
            {
                if (remS == 0) ForceEscapeSuccess(actor, $"{actorName} Kaçık Sincap'ı pas geçti.");
                else { BeginSingleCombat(refresh: true); SetCombatStage(CombatStage.Decision, notice: "Kaçık Sincap pas geçildi."); }
                return RecordAcceptedAction(actor, true);
            }
            return false;
        }

        private static bool MonsterIgnoresPlayer(CardDefinition monster, CharacterState actor) =>
            monster?.MonsterData?.WillNotPursueLevelLte is int maxLv &&
            actor.Level <= maxLv &&
            !(monster.CardId == "base_squidzilla" && actor.IsElf);

        private bool TrySkipNonPursuingMonsters(CharacterState actorState, out string notice)
        {
            notice = string.Empty;
            var ignored = _deck.Cards.Where(c => c.Zone == CardZone.InCombat &&
                c.Definition.Category == CardCategory.Monster &&
                MonsterIgnoresPlayer(c.Definition, actorState)).ToArray();
            var ignoredCopies = _virtualCombatMonsters.Where(copy =>
                _deck.TryGetCard(copy.TemplateMonsterId, out CardInstance template) &&
                MonsterIgnoresPlayer(template.Definition, actorState)).ToArray();
            if (ignored.Length == 0 && ignoredCopies.Length == 0) return false;

            var names = new List<string>();
            foreach (CardInstance m in ignored)
            {
                names.Add(m.Definition.TitleTr);
                _deck.TryMove(m.Id, CardZone.InDiscard, null);
            }
            foreach (VirtualCombatMonster v in ignoredCopies)
            {
                names.Add(v.TitleTr);
                _virtualCombatMonsters.Remove(v);
            }
            string joined = string.Join(", ", names);
            if (ActiveCombatMonsterCount() == 0)
            {
                _reactions = null;
                _escapeActive = false;
                if (_combatStartedFromKickDoor && _turn.TryReturnToLootOrTroubleFromCombat())
                {
                    notice = $"{joined} sana saldırmıyor. Odayı yağmalayabilir veya bela arayabilirsin.";
                    SetCombatStage(CombatStage.Escaped, notice: notice);
                    return true;
                }
                ForceEscapeSuccess(actorState.Id, $"{joined} sana saldırmıyor. Ödül yok.");
                notice = $"{joined} sana saldırmıyor. Ödül yok.";
                return true;
            }
            BeginSingleCombat(refresh: true);
            notice = $"{joined} sana saldırmıyor; kalan canavarlarla savaş devam ediyor.";
            SetCombatStage(CombatStage.Decision, notice: notice);
            return true;
        }

        private bool TryRemoveMonsterByHandler(string handlerId, out int remainingCount) =>
            TryRemoveMonsterByHandler(handlerId, out remainingCount, out _);

        private bool TryRemoveMonsterByHandler(string handlerId, out int remainingCount, out int treasures, string cardId = null)
        {
            remainingCount = ActiveCombatMonsterCount();
            treasures = 0;
            CardInstance[] matches = _deck.Cards.Where(c => c.Zone == CardZone.InCombat &&
                c.Definition.Category == CardCategory.Monster && c.Definition.SpecialHandlerId == handlerId &&
                (cardId == null || c.Definition.CardId == cardId)).ToArray();
            VirtualCombatMonster[] copies = _virtualCombatMonsters.Where(copy =>
                _deck.TryGetCard(copy.TemplateMonsterId, out CardInstance template) && template.Definition.SpecialHandlerId == handlerId &&
                (cardId == null || template.Definition.CardId == cardId)).ToArray();
            if (matches.Length == 0 && copies.Length == 0) return false;
            foreach (CardInstance monster in matches)
            {
                treasures += Math.Max(0, monster.Definition.MonsterData?.TreasuresReward ?? 0);
                _deck.TryMove(monster.Id, CardZone.InDiscard, null);
            }
            foreach (VirtualCombatMonster copy in copies)
            {
                treasures += copy.Treasures;
                _virtualCombatMonsters.Remove(copy);
            }
            if (_noTreasureCurse.Contains(_combat.Owner)) treasures = 0;
            remainingCount = ActiveCombatMonsterCount();
            return true;
        }

        private bool HasUndeadCombatMonster() =>
            _combatEnhancerIds.Contains("db_undead") ||
            _deck.Cards.Any(c => c.Zone == CardZone.InCombat && c.Definition.Category == CardCategory.Monster &&
                c.Definition.Tags.IsUndead);

        private int ActiveCombatMonsterCount() =>
            _deck.Cards.Count(c => c.Zone == CardZone.InCombat && c.Definition.Category == CardCategory.Monster) +
            _virtualCombatMonsters.Count;

        private bool TryDiscardHandCard(PlayerId actor, CardInstanceId cardId) =>
            _deck.TryGetCard(cardId, out CardInstance card) &&
            card.OwnerId == actor &&
            card.Zone == CardZone.InHand &&
            _deck.TryMove(cardId, CardZone.InDiscard, null);

        public bool TryChooseCombatVictory(PlayerId actor, int encounter)
        {
            if (!CanDecideCombat(actor, encounter) || !_combat.CanWin)
                return false;
            if (HasUndeadCombatMonster() && _necrophobiaCurse.Contains(_combat.Owner))
                return false;
            if (HasActiveMonsterId("base_squidzilla") && HasEquippedHandler(_combat.Owner, "jam_and_flee_vs_squidzilla"))
                return false;
            if (HasActiveMonsterHandler("lust_monster_require_opposite_sex_helper") &&
                (!_combatHelper.HasValue || _characters[_combatHelper.Value].Gender == _characters[_combat.Owner].Gender))
                return false;
            _victoryPassed.Clear();
            bool elfHelp = _combatHelper.HasValue && _characters.TryGetValue(_combatHelper.Value, out CharacterState h) && h.IsElf;
            int helperLevels = Math.Max(1, ActiveCombatMonsterCount());
            bool started = _forcedKneepadsHelper
                ? TryBeginCombatVictory(_combat.Levels, _combatHelper, helperLevels, forcedElf: elfHelp)
                : (elfHelp ? TryBeginCombatVictory(_combat.Levels, _combatHelper, helperLevels: helperLevels) : TryBeginCombatVictory(_combat.Levels));
            if (!started)
                return false;
            SetCombatStage(CombatStage.VictoryWindow, notice: "Zafer doğrulanıyor. Müdahale bekleniyor (20 sn).");
            return RecordAcceptedAction(actor, true);
        }

        public bool TryRespondCombatVictory(PlayerId actor, bool intervene)
        {
            if (_turn?.Phase != TurnPhase.CombatSubflow ||
                _combat?.Stage is not (CombatStage.VictoryWindow or CombatStage.EscapeWindow) ||
                !CanControlSeat(actor) || IsAwaitingRespawn(actor) || _escapeDeaths.ContainsKey(actor) || _settlingCombat || IsCombatChoicePending)
                return false;
            if (actor == _combat.Owner || actor == _combatHelper)
                return false;

            CombatStage stage = _combat.Stage;
            string actorName = SeatDisplayName(actor);
            if (intervene)
            {
                _victoryPassed.Remove(actor);
                if (stage == CombatStage.VictoryWindow)
                {
                    _reactions?.Pause();
                    _reactions?.Resume(restartWindow: true);
                }
                else if (stage == CombatStage.EscapeWindow)
                {
                    _escapeStarted = TimerTicks;
                }
                SetCombatStage(stage, notice: stage == CombatStage.EscapeWindow
                    ? $"{actorName} kaçışa müdahale ediyor!"
                    : $"{actorName} müdahale ediyor!");
                return RecordAcceptedAction(actor, true);
            }

            _victoryPassed.Add(actor);
            BeginSingleCombat(refresh: true);
            bool allPassed = _characters.Values.All(c =>
                IsAwaitingRespawn(c.Id) || c.Id == _combat.Owner || c.Id == _combatHelper ||
                _victoryPassed.Contains(c.Id));
            if (allPassed)
            {
                if (stage == CombatStage.VictoryWindow)
                {
                    _reactions = null;
                    ResolveCombatVictory(_victoryOwnerLevels, _victoryHelper, _victoryHelperLevels, _victoryForcedElf);
                }
                else
                {
                    _escapeActive = false;
                    ResolveEscapeNow(skipTimerCheck: true);
                }
            }
            else
            {
                SetCombatStage(stage, notice: $"{actorName} devam etmeyi seçti.");
            }
            return RecordAcceptedAction(actor, true);
        }

        private int ComputeVictoryPassedMask()
        {
            if (_victoryPassed.Count == 0)
                return 0;
            int mask = 0;
            var order = _seatOrder ?? Lobby.Seats.Select(s => s.Id).ToArray();
            for (int i = 0; i < order.Length && i < 31; i++)
            {
                if (_victoryPassed.Contains(order[i]))
                    mask |= 1 << i;
            }
            return mask;
        }

        public bool TryChooseCombatEscape(PlayerId actor, int encounter)
        {
            if (!CanDecideCombat(actor, encounter) || _combat.CanWin)
                return false;
            StartEscapeSequence();
            return RecordAcceptedAction(actor, true);
        }
        public bool TryModifyEscapeDie(PlayerId actor, CardInstanceId cardId, int value)
        {
            if (_turn?.Phase != TurnPhase.CombatSubflow || _combat == null ||
                _combat.Stage != CombatStage.EscapeWindow || !CanControlSeat(actor) ||
                IsAwaitingRespawn(actor) || _escapeDeaths.ContainsKey(actor) || _settlingCombat || IsCombatChoicePending)
                return false;
            if (!_deck.TryGetCard(cardId, out CardInstance card) ||
                card.OwnerId != actor || card.Zone != CardZone.InHand)
                return false;

            bool isFighter = actor == (_combat.EscapingPlayer ?? _combat.Owner);
            string handler = card.Definition.SpecialHandlerId;
            string actorName = SeatDisplayName(actor);

            if (handler == "loaded_die_set_face")
            {
                if (!isFighter || value is < 1 or > 6)
                    return false;
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null))
                    return false;
                _victoryPassed.Clear();
                SetCombatStage(CombatStage.EscapeWindow, die: value,
                    notice: $"{actorName} Hileli Zar oynadı! Yeni zar: {value}.");
                return RecordAcceptedAction(actor, true);
            }

            if (handler == "flask_of_glue_reroll")
            {
                if (CurrentEscapeStep != null ? (!EscapeStepSucceeds(CurrentEscapeStep, _combat.Die) || _unblockableEscapePlayers.Contains(CurrentEscapeStep.Player)) :
                    !SingleMonsterRules.Escapes(_combat.Die, _combat.EscapeModifier))
                    return false;
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null))
                    return false;
                if (CurrentEscapeStep != null) _automaticEscapePlayers.Remove(CurrentEscapeStep.Player);
                _escapeRollNonce++;
                var dice = new SeededRng(_matchSeed ^ ((ulong)_combat.EncounterId * 0x9E3779B97F4A7C15UL) ^
                    ((ulong)_escapeRollNonce * 0xBF58476D1CE4E5B9UL));
                int newDie = dice.NextInt(6) + 1;
                _victoryPassed.Clear();
                SetCombatStage(CombatStage.EscapeWindow, die: newDie,
                    notice: $"{actorName} Bir Tutam Tutkal oynadı! Kaçış zarı yeniden atıldı: {newDie}.");
                return RecordAcceptedAction(actor, true);
            }

            if (value == 0 && isFighter &&
                _characters.TryGetValue(actor, out CharacterState ch) && ch.Races.Contains("halfling") &&
                !(CurrentEscapeStep != null ? EscapeStepSucceeds(CurrentEscapeStep, _combat.Die) :
                    SingleMonsterRules.Escapes(_combat.Die, _combat.EscapeModifier)))
            {
                if (!_deck.TryMove(cardId, CardZone.InDiscard, null))
                    return false;
                _escapeRollNonce++;
                var dice = new SeededRng(_matchSeed ^ ((ulong)_combat.EncounterId * 0x9E3779B97F4A7C15UL) ^
                    ((ulong)_escapeRollNonce * 0xBF58476D1CE4E5B9UL));
                int newDie = dice.NextInt(6) + 1;
                _victoryPassed.Clear();
                SetCombatStage(CombatStage.EscapeWindow, die: newDie,
                    notice: $"{actorName} Buçukluk yeteneğiyle kaçış zarını tekrar attı: {newDie}.");
                return RecordAcceptedAction(actor, true);
            }

            return false;
        }

        private bool CanDecideCombat(PlayerId actor, int encounter)
        {
            if (_combat != null && _turn?.Phase == TurnPhase.CombatSubflow)
                BeginSingleCombat(refresh: true);
            return _combat != null && _combat.EncounterId == encounter && _combat.Stage == CombatStage.Decision &&
                _turn?.Phase == TurnPhase.CombatSubflow && (_combatOwnerOverride ?? _turn.ActivePlayer) == actor &&
                CanControlSeat(actor) && !IsAwaitingRespawn(actor) && !IsCombatChoicePending && !_settlingCombat;
        }

        private void SetCombatStage(CombatStage stage, int? die = null, string notice = "")
        {
            _combat = new CombatState(_combat.EncounterId, _combat.Owner, _combat.Monster, stage,
                _combat.PlayerPower, _combat.MonsterPower, _combat.WinsTies, _combat.EscapeModifier,
                die ?? _combat.Die, _combat.Levels, _combat.Treasures, notice,
                _combatHelper, _combatHelperTreasureShare, _pendingHelper, _pendingTreasureOffer,
                ComputeVictoryPassedMask(), _helpRequested,
                _helpOffers.Select(kv => new CombatHelpOffer(kv.Key, kv.Value)),
                CurrentEscapeStep?.Player, CurrentEscapeStep?.Source ?? default,
                _escapeStepIndex, _escapeSteps.Count, CurrentEscapeStep?.Title ?? string.Empty, _escapeResults.Skip(Math.Max(0, _escapeResults.Count - 12)),
                CurrentEscapeStep == null ? (bool?)null : EscapeStepSucceeds(CurrentEscapeStep, die ?? _combat.Die));
        }

        /// <summary>Both offline and transport hosts advance the same authority timers.</summary>
        public bool AdvanceCombat()
        {
            if (IsOrcCursePending) return AdvancePendingOrcCurse();
            if (IsTreasureDrawPending) return AdvanceOpenTreasureDraws();
            CombatState before = _combat;
            if (_combat != null && _turn?.Phase == TurnPhase.CombatSubflow)
            {
                BeginSingleCombat(refresh: true);
                if (_combat.Stage == CombatStage.Unsupported)
                {
                    _reactions = null;
                    _escapeActive = false;
                    return before?.Stage != _combat.Stage;
                }
                if (_combat.Stage == CombatStage.VictoryWindow && !_combat.CanWin)
                {
                    _reactions = null;
                    SetCombatStage(CombatStage.Decision, notice: "Güç değişti. Zafer uygulanmadı, kararını yeniden seç.");
                }
                if (_combat.Stage == CombatStage.VictoryWindow) _victoryOwnerLevels = _combat.Levels;
            }
            AdvancePostCombatWindow();
            if (_combat?.Stage != CombatStage.EscapeWindow || _settlingCombat ||
                _turn?.Phase != TurnPhase.CombatSubflow || IsReconnectPaused || IsCombatChoicePending ||
                EscapeRemainingMilliseconds != 0)
                return before?.Stage != _combat?.Stage;
            return ResolveEscapeNow();
        }

        private bool ApplySingleMonsterBadStuff()
        {
            if (!_deck.TryGetCard(_combat.Monster, out CardInstance monster))
                return false;
            if (!ApplyMonsterBadStuff(monster, out string notice))
                return false;
            SetCombatStage(CombatStage.BadStuff, notice: notice);
            return true;
        }

        private bool ApplyMonsterBadStuff(CardInstance monster, out string notice, PlayerId? escapingPlayer = null)
        {
            notice = string.Empty;
            if (monster == null || !SingleMonsterRules.Supports(monster.Definition))
                return false;
            CharacterState owner = _characters[escapingPlayer ?? _combat.Owner];
            CardInstance boots = _deck.Cards.FirstOrDefault(c => c.OwnerId == owner.Id &&
                c.Zone == CardZone.Equipped && c.Definition.Category == CardCategory.Equipment &&
                c.Definition.Slot == CardSlot.Footwear);
            if (monster.Definition.SpecialHandlerId == SingleMonsterRules.LoseFootwear && boots != null)
            {
                var context = new CharacterActionContext(owner.Id, TurnPhase.CombatSubflow);
                if (!_equipment.TryRemoveEquipped(owner, boots.Id, in context, forced: true, forcedReason: CardZoneChangeReason.BadStuff))
                    return false;
                notice = "Kötü sonuç — " + boots.Definition.TitleTr + " kaybedildi.";
            }
            else if (TryApplySpecialMonsterBadStuff(owner, monster.Definition, out string specialNotice))
            {
                notice = specialNotice;
            }
            else if (monster.Definition.CardId == "base_king_tut")
            {
                var context = new CharacterActionContext(owner.Id, TurnPhase.CombatSubflow);
                foreach (CardInstance hc in _deck.Cards.Where(c => c.OwnerId == owner.Id && c.Zone == CardZone.InHand).ToArray())
                    _deck.TryMove(hc.Id, CardZone.InDiscard, null, CardZoneChangeReason.BadStuff);
                foreach (CardInstance eq in _deck.Cards.Where(c => c.OwnerId == owner.Id &&
                    c.Zone is (CardZone.Equipped or CardZone.InBackpack) &&
                    c.Definition.Category == CardCategory.Equipment).ToArray())
                {
                    if (eq.Zone == CardZone.Equipped)
                        _equipment.TryRemoveEquipped(owner, eq.Id, in context, forced: true, forcedReason: CardZoneChangeReason.BadStuff);
                    else
                        _deck.TryMove(eq.Id, CardZone.InDiscard, null, CardZoneChangeReason.BadStuff);
                }
                notice = owner.Level > 3
                    ? "Kötü sonuç — Kral Tut: 2 seviye (Sv>3), eldeki tüm kartlar ve masadaki tüm eşyalar kaybedildi."
                    : "Kötü sonuç — Kral Tut: eldeki tüm kartlar ve masadaki tüm eşyalar kaybedildi.";
            }
            else if (monster.Definition.CardId == "base_wight_brothers")
            {
                owner.SetResolvedLevel(1);
                notice = "K\u00f6t\u00fc sonu\u00e7 - Hortlak Karde\u015fler: seviye 1 oldu.";
            }
            else if (monster.Definition.CardId == "base_undead_horse")
            {
                int previous = owner.Level;
                owner.SetResolvedLevel(Math.Max(1, owner.Level - 2));
                notice = previous == owner.Level ? "Kötü sonuç — seviye 1 altına düşemez." :
                    "Kötü sonuç — iki seviye kaybedildi.";
            }
            else if (monster.Definition.SpecialHandlerId == SingleMonsterRules.LoseLevel)
            {
                int previous = owner.Level;
                owner.SetResolvedLevel(Math.Max(1, owner.Level - 1));
                notice = previous == owner.Level ? "Kötü sonuç — seviye 1 altına düşemez." :
                    "Kötü sonuç — bir seviye kaybedildi.";
            }
            else
            {
                notice = ApplyCatalogBadStuff(owner, monster.Definition);
            }
            return true;
        }

        private string ApplyCatalogBadStuff(CharacterState owner, CardDefinition monster)
        {
            if (monster.CardId == "base_3_872_orcs")
            {
                _badStuffRollNonce++;
                var rng = new SeededRng(_matchSeed ^ ((ulong)_badStuffRollNonce * 0x517CC1B727220A95UL) ^ (ulong)owner.Id.Value);
                int die = rng.NextInt(6) + 1;
                if (die <= 2)
                {
                    bool noLoot = monster.Tags.NoCorpseLooting;
                    if (QueueOrResolveEscapeDeath(owner.Id, noLoot))
                        return noLoot
                            ? $"Kötü sonuç (3872 Ork) — Zar {die}: ÖLDÜN! (Ceset yağması yok)"
                            : $"Kötü sonuç (3872 Ork) — Zar {die}: ÖLDÜN! Rakipler cesedini yağmalıyor!";
                    int fallbackPrev = owner.Level;
                    owner.SetResolvedLevel(Math.Max(1, owner.Level - 2));
                    return $"Kötü sonuç (3872 Ork) — Zar {die}: Ağır darbe! Seviye {fallbackPrev} → {owner.Level}.";
                }
                int prevLevel = owner.Level;
                owner.SetResolvedLevel(Math.Max(1, owner.Level - die));
                int lost = prevLevel - owner.Level;
                return lost == 0
                    ? $"Kötü sonuç (3872 Ork) — Zar {die}: seviye 1 altına düşemez."
                    : $"Kötü sonuç (3872 Ork) — Zar {die}: {lost} seviye kaybedildi ({prevLevel} → {owner.Level}).";
            }
            string bad = (monster.MonsterData?.BadStuffTr ?? string.Empty).Replace("İ", "i").Replace("I", "ı").ToLowerInvariant();
            var context = new CharacterActionContext(owner.Id, TurnPhase.CombatSubflow);
            if (monster.CardId == "base_unspeakably_awful_indescribable_horror" && owner.Classes.Contains("wizard"))
            {
                CardInstance wizard = _deck.Cards.FirstOrDefault(c => c.OwnerId == owner.Id &&
                    c.Zone == CardZone.Equipped && c.Definition.SpecialHandlerId == "class_wizard");
                if (wizard != null && TryApplyForcedIdentityLoss(owner.Id, wizard.Id))
                    return "Kötü sonuç — Tarifsiz Korku: Büyücü sınıfını ıskartaya çıkararak ölümden kurtuldun!";
            }
            if (bad.Contains("ölüm") || bad.Contains("ölür") || bad.Contains("öldün"))
            {
                bool noLoot = monster.Tags.NoCorpseLooting || (monster.MonsterData?.NoCorpseLooting ?? false);
                if (QueueOrResolveEscapeDeath(owner.Id, noLoot))
                    return noLoot
                        ? "Kötü sonuç — ÖLDÜN! (Ceset yağması yok)"
                        : "Kötü sonuç — ÖLDÜN! Rakipler cesedini yağmalıyor!";
                int prev = owner.Level;
                owner.SetResolvedLevel(Math.Max(1, owner.Level - 2));
                return $"Kötü sonuç — Ağır darbe! Seviye {prev} → {owner.Level}.";
            }
            if (monster.CardId == "base_crabs")
            {
                var lost = new List<string>();
                foreach (CardSlot slot in new[] { CardSlot.Armor, CardSlot.Footwear })
                {
                    CardInstance item = _deck.Cards.FirstOrDefault(c => c.OwnerId == owner.Id &&
                        c.Zone == CardZone.Equipped && c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == slot);
                    if (item != null && _equipment.TryRemoveEquipped(owner, item.Id, in context, forced: true, forcedReason: CardZoneChangeReason.BadStuff))
                        lost.Add(item.Definition.TitleTr);
                }
                return lost.Count > 0 ? $"Kötü sonuç — Yengeçler: {string.Join(", ", lost)} kaybedildi." : "Kötü sonuç — Yengeçler: kaybedilecek zırh/ayakkabı yoktu.";
            }
            if (monster.CardId == "base_face_sucker")
            {
                CardInstance head = _deck.Cards.FirstOrDefault(c => c.OwnerId == owner.Id &&
                    c.Zone == CardZone.Equipped && c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == CardSlot.Head);
                string headMsg = head != null && _equipment.TryRemoveEquipped(owner, head.Id, in context, forced: true, forcedReason: CardZoneChangeReason.BadStuff)
                    ? $"{head.Definition.TitleTr} ve " : "";
                owner.SetResolvedLevel(Math.Max(1, owner.Level - 1));
                return $"Kötü sonuç — Yüz Vantuzu: {headMsg}1 seviye kaybedildi.";
            }
            if (monster.CardId == "base_tongue_demon")
            {
                int loss = owner.IsElf ? 3 : 2;
                int prev = owner.Level;
                owner.SetResolvedLevel(Math.Max(1, owner.Level - loss));
                return prev == owner.Level ? "Kötü sonuç — seviye 1 altına düşemez." : $"Kötü sonuç — Dilli Şeytan: {loss} seviye kaybedildi.";
            }
            if (monster.CardId == "base_gelatinous_octahedron")
            {
                CardInstance[] bigItems = _deck.Cards.Where(c => c.OwnerId == owner.Id &&
                    c.Zone is (CardZone.Equipped or CardZone.InBackpack) && c.Definition.Category == CardCategory.Equipment && c.Definition.IsBig).ToArray();
                foreach (CardInstance big in bigItems)
                {
                    if (big.Zone == CardZone.Equipped)
                        _equipment.TryRemoveEquipped(owner, big.Id, in context, forced: true, forcedReason: CardZoneChangeReason.BadStuff);
                    else
                        _deck.TryMove(big.Id, CardZone.InDiscard, null, CardZoneChangeReason.BadStuff);
                }
                return $"Kötü sonuç — Sekizyüzlü Jöle: {bigItems.Length} büyük eşya kaybedildi.";
            }
            if (monster.CardId == "base_shrieking_geek")
            {
                CardInstance[] identities = _deck.Cards.Where(c => c.OwnerId == owner.Id &&
                    c.Zone == CardZone.Equipped && c.Definition.Category is (CardCategory.Race or CardCategory.Class)).ToArray();
                foreach (CardInstance idCard in identities)
                    TryApplyForcedIdentityLoss(owner.Id, idCard.Id);
                return $"Kötü sonuç — Çığırtkan İnek: {identities.Length} ırk/sınıf kartı kaybedildi.";
            }
            if (monster.CardId is "base_snails_on_speed" or "db_cat_girl")
            {
                _badStuffRollNonce++;
                var rng = new SeededRng(_matchSeed ^ ((ulong)_badStuffRollNonce * 0x517CC1B727220A95UL) ^ (ulong)owner.Id.Value);
                int die = rng.NextInt(6) + 1;
                bool handOnly = monster.CardId == "db_cat_girl";
                CardInstance[] pool = _deck.Cards.Where(c => c.OwnerId == owner.Id &&
                    (c.Zone == CardZone.InHand || (!handOnly && c.Zone is (CardZone.Equipped or CardZone.InBackpack))))
                    .Take(die).ToArray();
                foreach (CardInstance card in pool)
                {
                    if (card.Zone == CardZone.Equipped)
                        _equipment.TryRemoveEquipped(owner, card.Id, in context, forced: true, forcedReason: CardZoneChangeReason.BadStuff);
                    else
                        _deck.TryMove(card.Id, CardZone.InDiscard, null, CardZoneChangeReason.BadStuff);
                }
                return $"Kötü sonuç — {monster.TitleTr} (Zar {die}): {pool.Length} kart atıldı.";
            }
            if (monster.CardId == "db_teddy_bear")
            {
                CardInstance[] hand = _deck.Cards.Where(c => c.OwnerId == owner.Id && c.Zone == CardZone.InHand).ToArray();
                foreach (CardInstance hc in hand)
                    _deck.TryMove(hc.Id, CardZone.InDiscard, null, CardZoneChangeReason.BadStuff);
                if (hand.Length > 1)
                    _deck.Draw(CardDeckType.Treasure, owner.Id, 1);
                return hand.Length > 1
                    ? $"Kötü sonuç — Ponçik Ayıcık: {hand.Length} el kartı atıldı, 1 hazine çekildi."
                    : $"Kötü sonuç — Ponçik Ayıcık: {hand.Length} el kartı atıldı.";
            }
            if (monster.CardId == "db_were_turtle")
            {
                CardInstance nonHuman = _deck.Cards.FirstOrDefault(c => c.OwnerId == owner.Id &&
                    c.Zone == CardZone.Equipped && c.Definition.Category == CardCategory.Race);
                if (nonHuman != null && TryApplyForcedIdentityLoss(owner.Id, nonHuman.Id))
                    return $"Kötü sonuç — Terbiyeci Kaplumbağa: {nonHuman.Definition.TitleTr} ırkı kaybedildi.";
                return "Kötü sonuç — Terbiyeci Kaplumbağa: insan dışı ırkın yoktu, etkilenmedin.";
            }
            if (monster.CardId == "db_thing_with_a_name_so_long_theres_no_room_for_a_picture_on_the_card")
            {
                CardInstance[] classItems = _deck.Cards.Where(c => c.OwnerId == owner.Id &&
                    c.Zone == CardZone.Equipped && c.Definition.Restrictions != null &&
                    c.Definition.Restrictions.AllowedClasses.Count > 0).ToArray();
                foreach (CardInstance ci in classItems)
                    _equipment.TryRemoveEquipped(owner, ci.Id, in context, forced: true, forcedReason: CardZoneChangeReason.BadStuff);
                return $"Kötü sonuç — {monster.TitleTr}: {classItems.Length} sınıfına özel eşya kaybedildi.";
            }
            if (bad.Contains("3 seviye") || bad.Contains("üç seviye"))
            {
                int prev = owner.Level;
                owner.SetResolvedLevel(Math.Max(1, owner.Level - 3));
                return prev == owner.Level ? "Kötü sonuç — seviye 1 altına düşemez." : "Kötü sonuç — üç seviye kaybedildi.";
            }
            if (bad.Contains("2 seviye") || bad.Contains("iki seviye"))
            {
                int prev = owner.Level;
                owner.SetResolvedLevel(Math.Max(1, owner.Level - 2));
                return prev == owner.Level ? "Kötü sonuç — seviye 1 altına düşemez." : "Kötü sonuç — iki seviye kaybedildi.";
            }
            if (bad.Contains("başlığını") || bad.Contains("miğfer"))
            {
                CardInstance head = _deck.Cards.FirstOrDefault(c => c.OwnerId == owner.Id &&
                    c.Zone == CardZone.Equipped && c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == CardSlot.Head);
                if (head != null)
                {
                    _equipment.TryRemoveEquipped(owner, head.Id, in context, forced: true, forcedReason: CardZoneChangeReason.BadStuff);
                    return $"Kötü sonuç — {head.Definition.TitleTr} kaybedildi.";
                }
            }
            if (bad.Contains("zırh"))
            {
                CardInstance armor = _deck.Cards.FirstOrDefault(c => c.OwnerId == owner.Id &&
                    c.Zone == CardZone.Equipped && c.Definition.Category == CardCategory.Equipment && c.Definition.Slot == CardSlot.Armor);
                if (armor != null)
                {
                    _equipment.TryRemoveEquipped(owner, armor.Id, in context, forced: true, forcedReason: CardZoneChangeReason.BadStuff);
                    return $"Kötü sonuç — {armor.Definition.TitleTr} kaybedildi.";
                }
            }
            if (bad.Contains("sınıf"))
            {
                CardInstance cls = _deck.Cards.FirstOrDefault(c => c.OwnerId == owner.Id &&
                    c.Zone == CardZone.Equipped && c.Definition.Category == CardCategory.Class);
                if (cls != null && TryApplyForcedIdentityLoss(owner.Id, cls.Id))
                    return $"Kötü sonuç — {cls.Definition.TitleTr} sınıfı kaybedildi.";
            }
            if (bad.Contains("ırk"))
            {
                CardInstance race = _deck.Cards.FirstOrDefault(c => c.OwnerId == owner.Id &&
                    c.Zone == CardZone.Equipped && c.Definition.Category == CardCategory.Race);
                if (race != null && TryApplyForcedIdentityLoss(owner.Id, race.Id))
                    return $"Kötü sonuç — {race.Definition.TitleTr} ırkı kaybedildi.";
            }
            int previousLevel = owner.Level;
            owner.SetResolvedLevel(Math.Max(1, owner.Level - 1));
            return previousLevel == owner.Level
                ? "Kötü sonuç — seviye 1 altına düşemez."
                : "Kötü sonuç — bir seviye kaybedildi.";
        }

        private bool TryApplySpecialMonsterBadStuff(CharacterState owner, CardDefinition monster, out string notice)
        {
            notice = string.Empty;
            string h = monster.SpecialHandlerId;
            var context = new CharacterActionContext(owner.Id, TurnPhase.CombatSubflow);
            switch (h)
            {
                case "solo_fight_only_no_helper":
                case "cleric_chase_away_for_treasure":
                    owner.SetResolvedLevel(Math.Max(1, owner.Level - 3));
                    notice = $"Kötü sonuç — {monster.TitleTr}: 3 seviye kaybedildi.";
                    return true;
                case "combat_level_only_no_gear":
                    int minLv = _characters.Values.Min(c => c.Level);
                    owner.SetResolvedLevel(Math.Min(owner.Level, minLv));
                    notice = $"Kötü sonuç — Hortlaklar: seviye {owner.Level} oldu.";
                    return true;
                case "combat_no_level_gear_only":
                    var items = _deck.Cards.Where(c => c.OwnerId == owner.Id &&
                        c.Zone is (CardZone.Equipped or CardZone.InBackpack) &&
                        (c.Definition.GoldValue ?? 0) > 0).ToArray();
                    int sum = 0;
                    foreach (CardInstance it in items)
                    {
                        if (it.Zone == CardZone.Equipped)
                            _equipment.TryRemoveEquipped(owner, it.Id, in context, forced: true, forcedReason: CardZoneChangeReason.BadStuff);
                        else
                            _deck.TryMove(it.Id, CardZone.InDiscard, null);
                        sum += it.Definition.GoldValue ?? 0;
                        if (sum >= 1000) break;
                    }
                    if (sum < 1000)
                        foreach (CardInstance hc in _deck.Cards.Where(c => c.OwnerId == owner.Id && c.Zone == CardZone.InHand).ToArray())
                            _deck.TryMove(hc.Id, CardZone.InDiscard, null);
                    notice = $"Kötü sonuç — Sigortacı: {sum} altınlık eşya kaybedildi.";
                    return true;
                case "pukachu_bonus_level_if_no_gear_no_help":
                    foreach (CardInstance hc in _deck.Cards.Where(c => c.OwnerId == owner.Id && c.Zone == CardZone.InHand).ToArray())
                        _deck.TryMove(hc.Id, CardZone.InDiscard, null);
                    notice = "Kötü sonuç — Kusaçu: eldeki tüm kartlar atıldı.";
                    return true;
                case "amazon_skip_female_grant_treasure":
                    CardInstance[] cls = _deck.Cards.Where(c => c.OwnerId == owner.Id && c.Zone == CardZone.Equipped && c.Definition.Category == CardCategory.Class).ToArray();
                    if (cls.Length > 0)
                    {
                        foreach (CardInstance cl in cls) TryApplyForcedIdentityLoss(owner.Id, cl.Id);
                        notice = "Kötü sonuç — Amazon: sınıf(lar) kaybedildi.";
                    }
                    else
                    {
                        owner.SetResolvedLevel(Math.Max(1, owner.Level - 3));
                        notice = "Kötü sonuç — Amazon: sınıfsız olduğu için 3 seviye kaybedildi.";
                    }
                    return true;
                case "lawyers_skip_thief_swap_2":
                    CardInstance[] hand = _deck.Cards.Where(c => c.OwnerId == owner.Id && c.Zone == CardZone.InHand).ToArray();
                    var order = _seatOrder ?? Lobby.Seats.Select(s => s.Id).ToArray();
                    int ownerIdx = Array.IndexOf(order, owner.Id);
                    int idx = 0;
                    if (ownerIdx >= 0 && order.Length > 1)
                    {
                        for (int step = 1; step < order.Length && idx < hand.Length; step++)
                        {
                            PlayerId other = order[(ownerIdx + step) % order.Length];
                            if (other != owner.Id && !IsAwaitingRespawn(other))
                                _deck.TryMove(hand[idx++].Id, CardZone.InHand, other, CardZoneChangeReason.BadStuff);
                        }
                    }
                    else
                    {
                        foreach (PlayerId other in _characters.Keys.Where(id => id != owner.Id && !IsAwaitingRespawn(id)))
                            if (idx < hand.Length) _deck.TryMove(hand[idx++].Id, CardZone.InHand, other, CardZoneChangeReason.BadStuff);
                    }
                    for (; idx < hand.Length; idx++)
                        _deck.TryMove(hand[idx].Id, CardZone.InDiscard, null, CardZoneChangeReason.BadStuff);
                    notice = "Kötü sonuç — Avukatlar: solundan başlayarak rakipler elinden 1'er kart aldı, kalanı ıskartaya atıldı.";
                    return true;
                case "frost_giant_double_fire_items":
                    foreach (CardInstance fi in _deck.Cards.Where(c => c.OwnerId == owner.Id && c.Zone == CardZone.Equipped && c.Definition.Tags.IsFire).ToArray())
                        _equipment.TryRemoveEquipped(owner, fi.Id, in context, forced: true, forcedReason: CardZoneChangeReason.BadStuff);
                    notice = "Kötü sonuç — Kardan-a-Man: ateş eşyaları kaybedildi.";
                    return true;
                case "fungus_humongous_25_and_double_bad_stuff":
                    int loss = owner.IsElf ? 2 : 1;
                    if (_combatEnhancerIds.Contains("base_humongous")) loss *= 2;
                    owner.SetResolvedLevel(Math.Max(1, owner.Level - loss));
                    notice = $"Kötü sonuç — Kültürsüz Mantar: {loss} seviye kaybedildi.";
                    return true;
                case "giant_skunk_restrict_outsider_cards_and_stench":
                    _noHelperCurse.Add(owner.Id);
                    notice = "Kötü sonuç — Dev Kokarca: yardım alma engellendi.";
                    return true;
                case "hydrant_plus_5_if_solo":
                    int d = Math.Max(1, _combat.Die);
                    owner.SetResolvedLevel(Math.Max(1, owner.Level - d));
                    notice = $"Kötü sonuç — Tulumbacılar: zar kadar ({d}) seviye kaybedildi.";
                    return true;
                case "lust_monster_require_opposite_sex_helper":
                    owner.SetResolvedLevel(Math.Max(1, owner.Level - 1));
                    _noHandItemsNextCombat.Add(owner.Id);
                    notice = "Kötü sonuç — Libidobik Canavar: 1 seviye kaybedildi, sonraki savaşta el eşyaları etkisiz.";
                    return true;
                case "halfling_instakill":
                    foreach (CardInstance hc in _deck.Cards.Where(c => c.OwnerId == owner.Id && c.Zone == CardZone.InHand).Take(2).ToArray())
                        _deck.TryMove(hc.Id, CardZone.InDiscard, null);
                    notice = "Kötü sonuç — Muazzam Mikrop: elden 2 kart atıldı.";
                    return true;
                case "pinata_all_players_draw_1_treasure":
                    CardInstance lost = _deck.Cards.FirstOrDefault(c => c.OwnerId == owner.Id && c.Zone == CardZone.Equipped && c.Definition.Category == CardCategory.Equipment);
                    if (lost != null) _equipment.TryRemoveEquipped(owner, lost.Id, in context, forced: true, forcedReason: CardZoneChangeReason.BadStuff);
                    notice = "Kötü sonuç — Piñata: 1 kuşanılmış eşya kaybedildi.";
                    return true;
                case "snot_elemental_nose_synergy_plus_10":
                    foreach (CardInstance ri in _deck.Cards.Where(c => c.OwnerId == owner.Id && c.Zone == CardZone.Equipped &&
                        c.Definition.Restrictions != null && c.Definition.Restrictions.AllowedRaces.Count > 0).ToArray())
                        _equipment.TryRemoveEquipped(owner, ri.Id, in context, forced: true, forcedReason: CardZoneChangeReason.BadStuff);
                    notice = "Kötü sonuç — Tatak: ırkına özel eşyalar kaybedildi.";
                    return true;
                default:
                    return false;
            }
        }

        private void AwardSingleCombatTreasures()
        {
            if (_combat?.Stage != CombatStage.VictoryWindow)
                return;
            _malignMirror.Remove(_combat.Owner);
            _noHelperCurse.Remove(_combat.Owner);
            _noTreasureCurse.Remove(_combat.Owner);
            _noHandItemsNextCombat.Remove(_combat.Owner);
            if (HasActiveMonsterHandler("pinata_all_players_draw_1_treasure"))
            {
                foreach (PlayerId seat in _characters.Keys.Where(id => !IsAwaitingRespawn(id)).ToArray())
                    _deck.Draw(CardDeckType.Treasure, seat, 1);
            }
            // Commit the outcome before events from drawing rewards can re-enter the authority.
            if (_combatHelper.HasValue)
            {
                if (!_forcedKneepadsHelper && _combat.Treasures > _agreedBaseTreasures)
                {
                    int baseHelper = Math.Min(_agreedBaseTreasures, Math.Max(0, _combatHelperTreasureShare));
                    int baseOwner = Math.Max(0, _agreedBaseTreasures - baseHelper);
                    int extra = _combat.Treasures - _agreedBaseTreasures;
                    _pendingExtraSplit = new PendingExtraTreasureSplitState(_combat.Owner, _combatHelper.Value,
                        baseOwner, baseHelper, extra, extra / 2, false, false, ++_extraSplitRevision);
                    SetCombatStage(CombatStage.Won,
                        notice: $"Zafer! +{extra} ilave hazine için {SeatDisplayName(_combat.Owner)} ve {SeatDisplayName(_combatHelper.Value)} paylaşım yapıyor.");
                    return;
                }
                int helperShare = Math.Min(_combat.Treasures, Math.Max(0, _combatHelperTreasureShare));
                int ownerShare = Math.Max(0, _combat.Treasures - helperShare);
                PlayerId helperId = _combatHelper.Value;
                SetCombatStage(CombatStage.Won, notice: "Zafer! Hazine paylaşıldı (" + ownerShare + " savaşçı, " + helperShare + " yardımcı).");
                QueueOpenTreasureRewards(_combat.Owner, ownerShare, helperId, helperShare, finishCombat: false);
                return;
            }
            SetCombatStage(CombatStage.Won, notice: "Zafer! Seviye ve hazine sunucuda uygulandı.");
            _deck.Draw(CardDeckType.Treasure, _combat.Owner, _combat.Treasures);
        }

        public bool TryProposeExtraTreasureSplit(PlayerId actor, int helperExtra, int revision)
        {
            var split = _pendingExtraSplit;
            if (split == null || split.Revision != revision || !CanControlSeat(actor) ||
                (actor != split.Owner && actor != split.Helper) ||
                helperExtra < 0 || helperExtra > split.ExtraTreasures)
                return false;
            bool ownerAcc = actor == split.Owner;
            bool helperAcc = actor == split.Helper;
            _pendingExtraSplit = new PendingExtraTreasureSplitState(split.Owner, split.Helper,
                split.BaseOwnerShare, split.BaseHelperShare, split.ExtraTreasures,
                helperExtra, ownerAcc, helperAcc, ++_extraSplitRevision);
            ActionNotice = $"{SeatDisplayName(actor)} ilave hazine teklifi sundu: Savaşçı +{split.ExtraTreasures - helperExtra}, Yardımcı +{helperExtra}.";
            return RecordAcceptedAction(actor, true);
        }

        public bool TryRespondExtraTreasureSplit(PlayerId actor, bool accept, int revision)
        {
            var split = _pendingExtraSplit;
            if (split == null || split.Revision != revision || !CanControlSeat(actor) ||
                (actor != split.Owner && actor != split.Helper))
                return false;
            if (!accept)
            {
                _pendingExtraSplit = new PendingExtraTreasureSplitState(split.Owner, split.Helper,
                    split.BaseOwnerShare, split.BaseHelperShare, split.ExtraTreasures,
                    split.ProposedHelperExtra, false, false, ++_extraSplitRevision);
                ActionNotice = $"{SeatDisplayName(actor)} ilave hazine teklifini reddetti. Yeni teklif bekleniyor.";
                return RecordAcceptedAction(actor, true);
            }
            bool ownerAcc = split.OwnerAccepted || actor == split.Owner;
            bool helperAcc = split.HelperAccepted || actor == split.Helper;
            if (ownerAcc && helperAcc)
            {
                int totalOwner = split.BaseOwnerShare + (split.ExtraTreasures - split.ProposedHelperExtra);
                int totalHelper = split.BaseHelperShare + split.ProposedHelperExtra;
                _pendingExtraSplit = null;
                ActionNotice = $"İlave hazine paylaşıldı! Toplam: {SeatDisplayName(split.Owner)} {totalOwner}, {SeatDisplayName(split.Helper)} {totalHelper}.";
                QueueOpenTreasureRewards(split.Owner, totalOwner, split.Helper, totalHelper, finishCombat: _finishAfterOpenTreasure);
                return RecordAcceptedAction(actor, true);
            }
            _pendingExtraSplit = new PendingExtraTreasureSplitState(split.Owner, split.Helper,
                split.BaseOwnerShare, split.BaseHelperShare, split.ExtraTreasures,
                split.ProposedHelperExtra, ownerAcc, helperAcc, ++_extraSplitRevision);
            ActionNotice = $"{SeatDisplayName(actor)} ilave hazine teklifini onayladı.";
            return RecordAcceptedAction(actor, true);
        }

        private IReadOnlyList<PublicPileState> CreatePublicPiles()
        {
            if (_deck == null)
                return Array.Empty<PublicPileState>();
            return new[] { CardDeckType.Door, CardDeckType.Treasure }.Select(kind =>
            {
                var discard = _deck.ReadDiscard(kind);
                VisibleCard? top = discard.Count == 0 ? (VisibleCard?)null :
                    new VisibleCard(discard[0].Id, discard[0].Definition.CardId, null,
                        CardZone.InDiscard, kind);
                return new PublicPileState(kind, _deck.DeckCount(kind), discard.Count, top, _deck.ShuffleCounter(kind));
            }).ToArray();
        }
    }
}
