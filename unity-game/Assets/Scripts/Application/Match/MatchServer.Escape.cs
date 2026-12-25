using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Core.Character;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Feature.Combat;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        private sealed class EscapeStep
        {
            public PlayerId Player;
            public CardInstance Monster;
            public CardInstanceId Source;
            public string Title;
        }

        private readonly List<EscapeStep> _escapeSteps = new List<EscapeStep>();
        private readonly List<CombatEscapeRoll> _escapeResults = new List<CombatEscapeRoll>();
        private readonly HashSet<PlayerId> _automaticEscapePlayers = new HashSet<PlayerId>();
        private readonly HashSet<PlayerId> _unblockableEscapePlayers = new HashSet<PlayerId>();
        private readonly Dictionary<PlayerId, bool> _escapeDeaths = new Dictionary<PlayerId, bool>();
        private int _escapeStepIndex;
        private bool _escapeAdvancePending;
        private readonly List<string> _escapeOutcomeNotices = new List<string>();
        private bool _collectEscapeDeaths;
        private EscapeStep CurrentEscapeStep => _escapeStepIndex < _escapeSteps.Count ? _escapeSteps[_escapeStepIndex] : null;
        public PlayerId? EscapeDecisionActor => _combat?.Stage == CombatStage.EscapeWindow ? _combat.EscapingPlayer : null;

        private void ResetEscapeSequence()
        {
            _escapeSteps.Clear(); _escapeResults.Clear(); _automaticEscapePlayers.Clear();
            _unblockableEscapePlayers.Clear(); _escapeDeaths.Clear();
            _escapeStepIndex = 0; _escapeAdvancePending = false; _escapeOutcomeNotices.Clear(); _collectEscapeDeaths = false;
        }

        private void StartEscapeSequence()
        {
            ResetEscapeSequence();
            _reactions = null; _escapeActive = false; _escapeRollNonce = 0;
            PlayerId[] fighters = _combatHelper.HasValue
                ? new[] { _combat.Owner, _combatHelper.Value } : new[] { _combat.Owner };
            CardInstance[] monsters = _deck.Cards.Where(c => c.Zone == CardZone.InCombat &&
                c.Definition.Category == CardCategory.Monster && c.Definition.MonsterData != null).ToArray();
            foreach (PlayerId fighter in fighters)
            {
                foreach (CardInstance monster in monsters)
                    _escapeSteps.Add(new EscapeStep { Player = fighter, Monster = monster, Source = monster.Id, Title = monster.Definition.TitleTr });
                foreach (VirtualCombatMonster copy in _virtualCombatMonsters)
                    if (_deck.TryGetCard(copy.TemplateMonsterId, out CardInstance template))
                        _escapeSteps.Add(new EscapeStep { Player = fighter, Monster = template, Source = copy.SourceCardId, Title = copy.TitleTr });
                if (monsters.Any(m => m.Definition.SpecialHandlerId == "mr_bones_lose_level_on_escape_attempt"))
                    _characters[fighter].SetResolvedLevel(Math.Max(1, _characters[fighter].Level - 1));
            }
            OpenNextEscapeRoll();
        }

        private int ComputeEscapeModifier(EscapeStep step)
        {
            CharacterState fighter = _characters[step.Player];
            int modifier = step.Monster.Definition.MonsterData.EscapeModifier +
                _wizardFlightDiscardCount.GetValueOrDefault(step.Player);
            if (step.Player == _combat.Owner) modifier += _combatEscapeBonus;
            if (fighter.IsElf) modifier++;
            if (_chickenOnHead.Contains(fighter.Id)) modifier--;
            if (HasEquippedHandler(fighter.Id, "siege_engine_combat_opt_in")) modifier--;
            foreach (CardInstance equipment in _deck.Cards.Where(c => c.OwnerId == fighter.Id &&
                c.Zone == CardZone.Equipped && c.Definition.Category == CardCategory.Equipment && !HasCursedThingy(c.Id)))
                foreach (CardEffect effect in equipment.Definition.Effects)
                    if (effect.Trigger == "on_escape_roll" && effect.Action == "escape_modifier" && effect.Value.Kind == EffectValueKind.Int)
                        modifier += (int)effect.Value.IntValue;
            return modifier;
        }

        private bool MonsterWillNotPursue(EscapeStep step) =>
            step.Monster.Definition.SpecialHandlerId == "elf_bonus_treasure_and_auto_escape" ||
            ((step.Monster.Definition.CardId != "base_squidzilla" || !_characters[step.Player].IsElf) &&
             step.Monster.Definition.MonsterData.WillNotPursueLevelLte.HasValue &&
             _characters[step.Player].Level <= step.Monster.Definition.MonsterData.WillNotPursueLevelLte.Value);

        private bool EscapeStepSucceeds(EscapeStep step, int die) =>
            die >= 1 && die <= 6 &&
            (_automaticEscapePlayers.Contains(step.Player) || MonsterWillNotPursue(step) ||
             (!step.Monster.Definition.MonsterData.CannotRunAway && SingleMonsterRules.Escapes(die, ComputeEscapeModifier(step))));

        private string EscapeStepNotice() => CurrentEscapeStep == null ? string.Empty :
            $"Kaçış {_escapeStepIndex + 1}/{_escapeSteps.Count}: {SeatDisplayName(CurrentEscapeStep.Player)} → {CurrentEscapeStep.Title}. Zar {_combat.Die}, değiştirici {ComputeEscapeModifier(CurrentEscapeStep):+0;-0;0}. Yanıt süresi 10 saniye.";

        private void OpenNextEscapeRoll()
        {
            _victoryPassed.Clear();
            _escapeActive = false;
            if (CurrentEscapeStep == null) return;
            int die = new SeededRng(_matchSeed ^ ((ulong)_combat.EncounterId * 0x9E3779B97F4A7C15UL) ^
                ((ulong)_escapeStepIndex * 0xBF58476D1CE4E5B9UL)).NextInt(6) + 1;
            // Refresh publishes this fighter's own equipment/race modifier, never the owner's modifier.
            BeginSingleCombat(refresh: true);
            SetCombatStage(CombatStage.EscapeWindow, die);
            TryBeginEscapeResponseWindow();
            SetCombatStage(CombatStage.EscapeWindow, notice: EscapeStepNotice());
        }

        private void ProtectEscapingFighter(PlayerId actor, string notice, bool unblockable)
        {
            _automaticEscapePlayers.Add(actor);
            if (unblockable) _unblockableEscapePlayers.Add(actor);
            SetCombatStage(CombatStage.EscapeWindow, notice: notice);
            // If no opponent can counter this automatic escape, no timer is needed for these rolls.
            while (CurrentEscapeStep != null && _automaticEscapePlayers.Contains(CurrentEscapeStep.Player) &&
                (_unblockableEscapePlayers.Contains(CurrentEscapeStep.Player) || !HasOtherPlayerWithGlue(CurrentEscapeStep.Player)))
                if (!ResolveEscapeNow(skipTimerCheck: true)) break;
        }

        private bool ResolveEscapeNow(bool skipTimerCheck = false)
        {
            if (_settlingCombat || _combat?.Stage != CombatStage.EscapeWindow || _turn?.Phase != TurnPhase.CombatSubflow || IsCombatChoicePending)
                return false;
            if (_escapeAdvancePending)
            {
                _escapeAdvancePending = false;
                if (CurrentEscapeStep == null) return FinishEscapeSequence();
                OpenNextEscapeRoll();
                return true;
            }
            // Compatibility with old test/tool states that did not carry a roll session.
            if (CurrentEscapeStep == null && _escapeSteps.Count == 0)
            {
                int oldDie = _combat.Die;
                StartEscapeSequence();
                SetCombatStage(CombatStage.EscapeWindow, oldDie);
            }
            if (CurrentEscapeStep == null) return _escapeSteps.Count > 0 && FinishEscapeSequence();
            if (!skipTimerCheck && !TryFinishEscapeResponseWindow()) return false;
            _escapeActive = false;
            EscapeStep step = CurrentEscapeStep;
            int die = _combat.Die;
            bool escaped = EscapeStepSucceeds(step, die);
            _escapeResults.Add(new CombatEscapeRoll(step.Player, step.Source, step.Title, die, ComputeEscapeModifier(step), escaped));
            string result = "Ka\u00e7t\u0131";
            if (escaped && step.Monster.Definition.CardId == "base_wight_brothers" && _characters[step.Player].Level > 3)
            {
                _characters[step.Player].SetResolvedLevel(Math.Max(1, _characters[step.Player].Level - 2));
                result = "Ka\u00e7t\u0131; Hortlak Karde\u015fler nedeniyle 2 seviye kaybetti";
            }
            else if (step.Monster.Definition.CardId == "base_king_tut" && _characters[step.Player].Level > 3)
            {
                _characters[step.Player].SetResolvedLevel(Math.Max(1, _characters[step.Player].Level - 2));
                if (escaped)
                    result = "Kaçtı; Kral Tut nedeniyle 2 seviye kaybetti";
            }
            _settlingCombat = true; _collectEscapeDeaths = true;
            try
            {
                if (!escaped && !ApplyMonsterBadStuff(step.Monster, out result, step.Player))
                {
                    SetCombatStage(CombatStage.Unsupported, notice: "K\u00f6t\u00fc sonu\u00e7 uygulanamad\u0131. Tur ilerletilmedi.");
                    return true;
                }
            }
            finally { _settlingCombat = false; _collectEscapeDeaths = false; }
            _escapeOutcomeNotices.Add($"{SeatDisplayName(step.Player)} / {step.Title}: {result} (zar {die})");
            _escapeStepIndex++;
            // A dead fighter is no longer pursued by the remaining monsters; the other fighter still rolls.
            while (CurrentEscapeStep != null && _escapeDeaths.ContainsKey(CurrentEscapeStep.Player)) _escapeStepIndex++;
            if (IsCombatChoicePending)
            {
                _escapeAdvancePending = true;
                SetCombatStage(CombatStage.EscapeWindow, notice: result);
                return true;
            }
            if (CurrentEscapeStep == null) return FinishEscapeSequence();
            OpenNextEscapeRoll();
            return true;
        }

        private bool FinishEscapeSequence()
        {
            _settlingCombat = true;
            try
            {
                // All casualties enter one loot session after the surviving fighter's remaining rolls.
                if (_escapeDeaths.Count > 0 && !TryResolveCombatDeaths(_escapeDeaths.Select(pair => new DeathLootCasualty(pair.Key, pair.Value)).ToArray()))
                {
                    SetCombatStage(CombatStage.Unsupported, notice: "\u00d6l\u00fcm sonucu ba\u015flat\u0131lamad\u0131. Tur ilerletilmedi.");
                    return true;
                }
                string notice = string.Join(" | ", _escapeOutcomeNotices);
                if (notice.Length > 950) notice = notice.Substring(0, 950);
                SetCombatStage(_escapeResults.Any(roll => !roll.Escaped) ? CombatStage.BadStuff : CombatStage.Escaped, notice: notice);
                if (_turn.Phase != TurnPhase.DeathLooting) _turn.TryFinishCombat();
                return true;
            }
            finally { _settlingCombat = false; }
        }

        private bool QueueOrResolveEscapeDeath(PlayerId player, bool noLoot)
        {
            if (!_collectEscapeDeaths) return TryResolveCombatDeaths(new[] { new DeathLootCasualty(player, noLoot) });
            _escapeDeaths[player] = _escapeDeaths.GetValueOrDefault(player) || noLoot;
            return true;
        }

        private void ResolveOrcRatsDeparture()
        {
            if (_turn?.Phase != TurnPhase.CombatSubflow ||
                (!_characters[_combat.Owner].Races.Contains("orc") &&
                 !(_combatHelper.HasValue && _characters[_combatHelper.Value].Races.Contains("orc")))) return;
            if (!TryRemoveMonsterByHandler("plague_rats_flee_from_orc", out int remaining, out int treasure)) return;
            string notice = $"Heder Olmuş Fareler Orktan kaçtı ({treasure} hazine, seviye yok).";
            if (remaining == 0) FinishCombatWithTreasures(treasure, notice);
            else
            {
                if (treasure > 0) _deck.Draw(CardDeckType.Treasure, _combat.Owner, treasure);
                BeginSingleCombat(refresh: true);
                SetCombatStage(CombatStage.Decision, notice: notice);
            }
        }

        private bool TryStepEscapeBot()
        {
            if (_combat?.Stage != CombatStage.EscapeWindow || !EscapeDecisionActor.HasValue ||
                !IsBotControlled(EscapeDecisionActor.Value) || CurrentEscapeStep == null) return false;
            PlayerId actor = EscapeDecisionActor.Value;
            if (!EscapeStepSucceeds(CurrentEscapeStep, _combat.Die))
            {
                CardInstance potion = _deck.Cards.FirstOrDefault(c => c.OwnerId == actor && c.Zone == CardZone.InHand &&
                    c.Definition.SpecialHandlerId == "auto_escape_self");
                if (potion != null && TryApplyBotCommand(actor, new MatchCommand(MatchCommandKind.PlayCombatCard, potion.Id))) return true;
            }
            // The response clock or unanimous observers settle the die; bots cannot skip their intervention window.
            return false;
        }
    }
}
