using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed partial class MatchServer
    {
        private PendingOrcCurseState _pendingOrcCurse;
        private int _orcCurseRevision;
        private bool _orcPausedCombatClock;
        private bool _orcPausedReactions;

        public bool IsOrcCursePending => _pendingOrcCurse != null;

        internal PendingOrcCurseState CreatePendingOrcCurseState(PlayerId recipient) => _pendingOrcCurse;

        private bool BeginOrcCurse(PlayerId source, PlayerId target, CardInstanceId curseId, CardInstanceId chosenTarget)
        {
            if (IsOrcCursePending || !_deck.TryGetCard(curseId, out var card) ||
                !_deck.TryMove(curseId, CardZone.Resolving, source))
                return false;
            if (_escapeActive) _escapeRemaining = EscapeRemainingMilliseconds;
            _orcPausedCombatClock = _turn.Phase == TurnPhase.CombatSubflow && !_combatClockPaused;
            if (_orcPausedCombatClock)
            {
                _combatElapsedBeforePause += ElapsedTimerMilliseconds(_combatClockStart);
                _combatClockPaused = true;
            }
            _orcPausedReactions = _reactions != null && !_reactions.IsPaused;
            _reactions?.Pause();
            bool canPay = _characters.TryGetValue(target, out var ch) && ch.Races.Contains("orc") && ch.Level > 1;
            _pendingOrcCurse = new PendingOrcCurseState(source, target,
                new VisibleCard(card.Id, card.Definition.CardId, source, CardZone.Resolving, card.DeckType),
                chosenTarget, ++_orcCurseRevision, canPay);
            ActionNotice = canPay
                ? SeatDisplayName(target) + " Ork yeteneği veya Dilek Yüzüğü için karar veriyor: laneti kabul et, 1 seviye öde ya da Dilek Yüzüğü kullan."
                : SeatDisplayName(target) + " gelen " + card.Definition.TitleTr + " laneti için karar veriyor (Dilek Yüzüğü ile iptal edilebilir).";
            return RecordAcceptedAction(source, true);
        }

        public bool TryResolveOrcCurse(PlayerId actor, bool payLevel, int revision)
        {
            var pending = _pendingOrcCurse;
            if (pending == null || pending.Target != actor || pending.Revision != revision ||
                !CanControlSeat(actor) || IsAwaitingRespawn(actor) ||
                !_deck.TryGetCard(pending.Curse.Id, out var curse) || curse.Zone != CardZone.Resolving ||
                !_characters.TryGetValue(actor, out var character))
                return false;

            if (payLevel && (!character.Races.Contains("orc") || character.Level <= 1)) return false;
            var target = pending.ChosenTarget;
            if (!payLevel && !ValidateChosenCurseTarget(curse.Definition, actor, ref target)) return false;

            // Restore the running clocks before applying the effect; a forced equipment choice may pause again.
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

            string notice;
            if (payLevel)
            {
                if (!_deck.TryMove(curse.Id, CardZone.InDiscard, null)) return false;
                character.SetResolvedLevel(character.Level - 1);
                notice = SeatDisplayName(actor) + " Ork yeteneğiyle 1 seviye ödeyerek " + curse.Definition.TitleTr + " lanetini iptal etti.";
            }
            else
            {
                if (!TryApplyCurseEffect(curse, pending.Source, actor, out notice, target,
                    Munchkin.Foundation.Cards.CurseOrigin.PlayerPlayed))
                    return false;
                if (!_deck.TryMove(curse.Id, CardZone.InDiscard, null)) return false;
            }
            CompletePlayerCurseResolution(pending.Source, notice);
            _reconnect.RecordAction(actor);
            return true;
        }

        private bool AdvancePendingOrcCurse()
        {
            var pending = _pendingOrcCurse;
            if (pending == null || IsReconnectPaused) return false;
            return GetSeatControl(pending.Target) is SeatControl.PermanentBot or SeatControl.TempBotControlled &&
                TryApplyBotCommand(pending.Target, new MatchCommand(MatchCommandKind.ResolveOrcCurse,
                    value: 0, seed: (ulong)pending.Revision));
        }
    }
}
