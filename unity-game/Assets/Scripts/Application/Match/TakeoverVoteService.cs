using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public enum TakeoverVoteResult { Pending, Wait, Bot }

    /// <summary>One ballot per eligible connected human, with a strict majority requirement.</summary>
    public sealed class TakeoverVoteService
    {
        private readonly HashSet<PlayerId> _voters;
        private readonly Dictionary<PlayerId, bool> _ballots = new Dictionary<PlayerId, bool>();

        public TakeoverVoteService(IEnumerable<PlayerId> voters)
        {
            _voters = new HashSet<PlayerId>(voters ?? throw new ArgumentNullException(nameof(voters)));
            if (_voters.Count == 0)
                throw new ArgumentException("At least one connected voter is required.", nameof(voters));
        }

        public bool Vote(PlayerId voter, bool bot)
        {
            if (!_voters.Contains(voter) || _ballots.ContainsKey(voter))
                return false;
            _ballots.Add(voter, bot);
            return true;
        }

        public TakeoverVoteResult Evaluate(IEnumerable<PlayerId> connected, bool timedOut)
        {
            var eligible = new HashSet<PlayerId>(connected.Where(_voters.Contains));
            int botVotes = eligible.Count(id => _ballots.TryGetValue(id, out bool bot) && bot);
            if (botVotes > eligible.Count / 2 && eligible.Count > 0)
                return TakeoverVoteResult.Bot;
            bool complete = eligible.Count == 0 || eligible.All(id => _ballots.ContainsKey(id));
            return complete || timedOut ? TakeoverVoteResult.Wait : TakeoverVoteResult.Pending;
        }
    }
}
