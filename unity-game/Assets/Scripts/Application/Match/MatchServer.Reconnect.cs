using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public sealed class FullMatchResyncDto
    {
        internal FullMatchResyncDto(MatchClientUpdate cards, TurnPhase phase, PlayerId activePlayer, int turnNumber,
            IEnumerable<PlayerId> seats, IDictionary<PlayerId, int> levels, IDictionary<PlayerId, SeatControl> controls,
            long reactionRemaining, long escapeRemaining)
        {
            Cards = cards;
            Phase = phase;
            ActivePlayer = activePlayer;
            TurnNumber = turnNumber;
            Seats = Array.AsReadOnly(seats.ToArray());
            Levels = new ReadOnlyDictionary<PlayerId, int>(new Dictionary<PlayerId, int>(levels));
            Controls = new ReadOnlyDictionary<PlayerId, SeatControl>(new Dictionary<PlayerId, SeatControl>(controls));
            ReactionRemainingMilliseconds = reactionRemaining;
            EscapeRemainingMilliseconds = escapeRemaining;
        }
        public MatchClientUpdate Cards { get; }
        public TurnPhase Phase { get; }
        public PlayerId ActivePlayer { get; }
        public int TurnNumber { get; }
        public IReadOnlyList<PlayerId> Seats { get; }
        public IReadOnlyDictionary<PlayerId, int> Levels { get; }
        public IReadOnlyDictionary<PlayerId, SeatControl> Controls { get; }
        public long ReactionRemainingMilliseconds { get; }
        public long EscapeRemainingMilliseconds { get; }
    }

    public sealed partial class MatchServer
    {
        private SeatHandoffController _handoff;
        private ReconnectCoordinator _reconnect;
        private TurnPauseController _pause;
        private bool _reconnectClockPaused;
        private long _escapeStarted;
        private long _escapeRemaining;
        private bool _escapeActive;
        public event Action<PlayerId, FullMatchResyncDto> FullResyncReady;
        public event Action<PlayerId> DisconnectRequested;

        public bool IsReconnectPaused => _reconnect?.IsPaused == true;
        public SeatControl GetSeatControl(PlayerId seat) => _handoff.GetControl(seat);
        public byte[] GetSeatSessionToken(PlayerId seat) => _handoff.GetToken(seat);
        public bool RecordHeartbeat(PlayerId seat) => _reconnect?.Heartbeat(seat) == true;
        public bool NotifySeatDisconnected(PlayerId seat)
        {
            bool changed = _reconnect?.NotifyDisconnected(seat) == true;
            if (changed)
            {
                CancelTradeOnDisconnect(seat);
                ApplyReconnectPause();
            }
            return changed;
        }

        private bool RecordAcceptedAction(PlayerId seat, bool accepted)
        {
            if (accepted)
            {
                if (_turn?.UnpausedPhase == TurnPhase.CharacterPreparation)
                    _preparationReady.Remove(seat);
                _reconnect?.RecordAction(seat);
            }
            return accepted;
        }
        public bool HasReconnectVote(PlayerId seat) => _reconnect?.HasVote(seat) == true;
        public bool VoteForBot(PlayerId missing, PlayerId voter, bool useBot)
        {
            if (_reconnect?.Vote(missing, voter, useBot) != true)
                return false;
            _reconnect.Update(GetMandatoryChoiceActor());
            ApplyReconnectPause();
            return true;
        }

        public bool TryReconnect(PlayerId seat, ReadOnlySpan<byte> token)
        {
            if (_handoff == null || !_handoff.TryReturn(seat, token))
                return false;
            ApplyReconnectPause();
            return true;
        }

        public bool BeginBotThinking(PlayerId seat) => !IsReconnectPaused && _handoff?.BeginThinking(seat) == true;
        public bool CommitBotAction(PlayerId seat) => !IsReconnectPaused && _handoff?.CommitBotAction(seat) == true;
        public bool CompleteBotAction(PlayerId seat) => _handoff?.CompleteBotAction(seat) == true;

        public void UpdateConnections(PlayerId? mandatoryActor = null)
        {
            if (_reconnect == null)
                return;
            _reconnect.Update(mandatoryActor);
            ApplyReconnectPause();
        }

        public bool TryBeginEscapeResponseWindow()
        {
            if (_turn?.Phase != TurnPhase.CombatSubflow || IsCombatChoicePending || _escapeActive)
                return false;
            _escapeStarted = TimerTicks;
            _escapeRemaining = 10000;
            _escapeActive = true;
            return true;
        }

        public long EscapeRemainingMilliseconds => !_escapeActive ? 0 :
            _reconnectClockPaused || _combatClockPaused || IsOrcCursePending ? _escapeRemaining :
            Math.Max(0, _escapeRemaining - (long)ElapsedTimerMilliseconds(_escapeStarted));

        public bool TryFinishEscapeResponseWindow()
        {
            if (!_escapeActive || IsReconnectPaused || EscapeRemainingMilliseconds != 0)
                return false;
            _escapeActive = false;
            return true;
        }

        private bool CanControlSeat(PlayerId seat) => _characters != null && _characters.ContainsKey(seat) &&
            !IsReconnectPaused && _handoff?.GetControl(seat) != SeatControl.ReconnectWait &&
            _handoff?.IsReturnPending(seat) != true;

        private void ApplyReconnectPause()
        {
            bool pause = _reconnect.IsPaused;
            if (pause == _reconnectClockPaused)
                return;
            if (!_pause.Set(TurnPauseReason.Reconnect, pause))
                return;
            bool combat = _turn.UnpausedPhase == TurnPhase.CombatSubflow;
            if (pause)
            {
                if (combat && !_combatClockPaused)
                    _combatElapsedBeforePause += ElapsedTimerMilliseconds(_combatClockStart);
                _escapeRemaining = EscapeRemainingMilliseconds;
                _reactions?.Pause(cancelPendingContention: true);
            }
            else
            {
                if (combat && !_combatClockPaused)
                    _combatClockStart = TimerTicks;
                _escapeStarted = TimerTicks;
                if (!IsOrcCursePending && !IsTreasureDrawPending && !IsMapDecisionPending) _reactions?.Resume(restartWindow: false);
                if (_combatClockPaused) _reactions?.Pause();
            }
            _reconnectClockPaused = pause;
        }

        private void OnHumanReturned(PlayerId seat)
        {
            ApplyReconnectPause();
            FullResyncReady?.Invoke(seat, new FullMatchResyncDto(GetClientUpdate(seat),
                _turn.Phase, _turn.ActivePlayer, _turn.TurnNumber, _seatOrder,
                _characters.ToDictionary(entry => entry.Key, entry => entry.Value.Level),
                _seatOrder.ToDictionary(id => id, _handoff.GetControl), ReactionRemainingMilliseconds, EscapeRemainingMilliseconds));
        }
    }
}
