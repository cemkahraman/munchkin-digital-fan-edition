using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    /// <summary>Drives heartbeat expiry, per-seat waits and AFK takeover ballots using server time.</summary>
    public sealed class ReconnectCoordinator
    {
        private sealed class Wait
        {
            public long Anchor;
            public double Delay;
            public long VoteStarted;
            public TakeoverVoteService Vote;
        }

        private readonly IMonotonicClock _clock;
        private readonly SeatHandoffController _handoff;
        private readonly PlayerId[] _seats;
        private readonly Dictionary<PlayerId, long> _heartbeats = new Dictionary<PlayerId, long>();
        private readonly Dictionary<PlayerId, long> _actions = new Dictionary<PlayerId, long>();
        private readonly Dictionary<PlayerId, double> _actionElapsed = new Dictionary<PlayerId, double>();
        private readonly Dictionary<PlayerId, Wait> _waits = new Dictionary<PlayerId, Wait>();
        private bool _afkPaused;
        public event Action<PlayerId> DisconnectRequested;

        public ReconnectCoordinator(IReadOnlyList<LobbySeat> seats, IMonotonicClock clock,
            SeatHandoffController handoff)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _handoff = handoff ?? throw new ArgumentNullException(nameof(handoff));
            _seats = seats.Select(seat => seat.Id).ToArray();
            foreach (PlayerId seat in _seats)
            {
                _heartbeats.Add(seat, clock.CurrentTicks);
                _actions.Add(seat, clock.CurrentTicks);
                _actionElapsed.Add(seat, 0);
            }
            _handoff.HumanReturned += OnReturned;
        }

        public bool IsPaused => _seats.Any(id => _handoff.GetControl(id) == SeatControl.ReconnectWait);
        public bool HasVote(PlayerId seat) => _waits.TryGetValue(seat, out Wait wait) && wait.Vote != null;

        public bool Heartbeat(PlayerId seat)
        {
            if (!_heartbeats.ContainsKey(seat) || _handoff.GetControl(seat) != SeatControl.ConnectedHuman)
                return false;
            _heartbeats[seat] = _clock.CurrentTicks;
            return true;
        }

        public bool RecordAction(PlayerId seat)
        {
            if (!Heartbeat(seat))
                return false;
            _actions[seat] = _clock.CurrentTicks;
            _actionElapsed[seat] = 0;
            _waits.Remove(seat);
            return true;
        }

        public bool NotifyDisconnected(PlayerId seat)
        {
            if (!_heartbeats.ContainsKey(seat) || !_handoff.Disconnect(seat))
                return false;
            _waits[seat] = new Wait { Anchor = _clock.CurrentTicks, Delay = 60000 };
            _handoff.CancelThinking();
            UpdateAfkPause();
            DisconnectRequested?.Invoke(seat);
            return true;
        }

        public bool Vote(PlayerId missing, PlayerId voter, bool useBot) =>
            _heartbeats.ContainsKey(voter) && _handoff.GetControl(voter) == SeatControl.ConnectedHuman &&
            _waits.TryGetValue(missing, out Wait wait) && wait.Vote != null && wait.Vote.Vote(voter, useBot);

        public void Update(PlayerId? mandatoryActor = null)
        {
            foreach (PlayerId seat in _seats)
            {
                if (_handoff.GetControl(seat) == SeatControl.ConnectedHuman &&
                    _clock.ElapsedMillisecondsSince(_heartbeats[seat]) >= 10000)
                {
                    _handoff.Disconnect(seat);
                    _waits[seat] = new Wait { Anchor = _heartbeats[seat], Delay = 70000 };
                    _handoff.CancelThinking();
                    DisconnectRequested?.Invoke(seat);
                }
            }
            UpdateAfkPause();
            if (mandatoryActor.HasValue && _actions.ContainsKey(mandatoryActor.Value) && !IsPaused && !_waits.ContainsKey(mandatoryActor.Value) &&
                _handoff.GetControl(mandatoryActor.Value) == SeatControl.ConnectedHuman &&
                _actionElapsed[mandatoryActor.Value] + _clock.ElapsedMillisecondsSince(_actions[mandatoryActor.Value]) >= 120000)
                _waits.Add(mandatoryActor.Value, new Wait { Anchor = _clock.CurrentTicks });

            foreach (var entry in _waits.ToArray())
            {
                PlayerId missing = entry.Key;
                Wait wait = entry.Value;
                var voters = _seats.Where(id => id != missing &&
                    _handoff.GetControl(id) == SeatControl.ConnectedHuman).ToArray();
                if (wait.Vote == null)
                {
                    if (voters.Length == 0 || _clock.ElapsedMillisecondsSince(wait.Anchor) < wait.Delay)
                        continue;
                    wait.Vote = new TakeoverVoteService(voters);
                    wait.VoteStarted = _clock.CurrentTicks;
                }
                TakeoverVoteResult result = wait.Vote.Evaluate(voters,
                    _clock.ElapsedMillisecondsSince(wait.VoteStarted) >= 30000);
                if (result == TakeoverVoteResult.Pending)
                    continue;
                if (result == TakeoverVoteResult.Bot && _handoff.GiveToBot(missing))
                    _waits.Remove(missing);
                else
                {
                    wait.Vote = null;
                    wait.Anchor = _clock.CurrentTicks;
                    wait.Delay = 60000;
                }
            }
            UpdateAfkPause();
        }

        private void UpdateAfkPause()
        {
            bool paused = IsPaused;
            if (paused == _afkPaused)
                return;
            foreach (PlayerId seat in _seats)
            {
                if (paused)
                    _actionElapsed[seat] += _clock.ElapsedMillisecondsSince(_actions[seat]);
                _actions[seat] = _clock.CurrentTicks;
            }
            _afkPaused = paused;
        }

        private void OnReturned(PlayerId seat)
        {
            _heartbeats[seat] = _clock.CurrentTicks;
            _actions[seat] = _clock.CurrentTicks;
            _actionElapsed[seat] = 0;
            _waits.Remove(seat);
            UpdateAfkPause();
        }
    }
}
