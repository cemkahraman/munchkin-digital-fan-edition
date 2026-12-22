using System;
using System.Collections.Generic;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    public enum LobbySessionState { HostingLobby, InMatch }
    public enum LobbyGender { Unselected, Female, Male }

    /// <summary>Immutable participant settings captured by the server lobby.</summary>
    public readonly struct LobbySeat
    {
        internal LobbySeat(PlayerId id, string name, bool isBot, LobbyGender gender, bool ready, int avatar = 0)
        {
            Id = id;
            Name = name;
            IsBot = isBot;
            Gender = gender;
            IsReady = ready;
            Avatar = avatar;
        }

        public PlayerId Id { get; }
        public string Name { get; }
        public bool IsBot { get; }
        public LobbyGender Gender { get; }
        public bool IsReady { get; }
        public int Avatar { get; }
        internal LobbySeat WithAvatar(int avatar) => new LobbySeat(Id, Name, IsBot, Gender, IsBot, avatar);

        internal LobbySeat WithProfile(string name, LobbyGender gender) =>
            new LobbySeat(Id, name, IsBot, gender, false, Avatar);

        internal LobbySeat WithReady(bool ready) =>
            new LobbySeat(Id, Name, IsBot, Gender, ready, Avatar);
    }

    /// <summary>Controls server-side lobby setup and freezes its settings at match start.</summary>
    public sealed class LobbySessionStateMachine
    {
        public const string BaseExpansion = "base_game";
        public const string DeliBaltaExpansion = "unnatural_axe";
        private const int MinimumSeats = 3;
        private const int MaximumSeats = 6;

        private readonly PlayerId _organizer;
        private readonly List<LobbySeat> _seats = new List<LobbySeat>();
        private IReadOnlyList<string> _enabledExpansions = Array.AsReadOnly(new[] { BaseExpansion });

        public LobbySessionStateMachine(PlayerId organizer)
        {
            _organizer = organizer;
            _seats.Add(new LobbySeat(organizer, "", false, LobbyGender.Unselected, false));
            Seats = _seats.AsReadOnly();
        }

        public LobbySessionState State { get; private set; }
        public IReadOnlyList<LobbySeat> Seats { get; }
        public IReadOnlyList<string> EnabledExpansions => _enabledExpansions;
        public bool AllowHelperBailoutEscape { get; private set; }

        /// <summary>Applies lobby-only management authority.</summary>
        public bool CanManage(PlayerId requester) =>
            State == LobbySessionState.HostingLobby && requester == _organizer;

        /// <summary>Adds an authenticated human seat to the open lobby.</summary>
        public bool TryJoin(PlayerId id) =>
            TryAdd(new LobbySeat(id, "", false, LobbyGender.Unselected, false));

        public bool TryLeave(PlayerId id)
        {
            if (State != LobbySessionState.HostingLobby || id == _organizer)
                return false;
            int index = FindSeat(id);
            if (index < 0)
                return false;
            _seats.RemoveAt(index);
            return true;
        }

        /// <summary>Adds a bot controlled by the server to a vacant seat.</summary>
        public bool TryAddBot(PlayerId requester, PlayerId id, string name, LobbyGender gender, int avatar = 0) =>
            CanManage(requester) && ValidProfile(name, gender) && avatar >= 0 && avatar < ClientSeatState.AvatarCount &&
            TryAdd(new LobbySeat(id, name, true, gender, true, avatar));

        public bool TrySetAvatar(PlayerId requester, int avatar)
        {
            int index = FindSeat(requester);
            if (!CanEditHuman(index) || avatar < 0 || avatar >= ClientSeatState.AvatarCount)
                return false;
            if (_seats[index].Avatar != avatar)
                _seats[index] = _seats[index].WithAvatar(avatar);
            return true;
        }

        private bool TryAdd(LobbySeat seat)
        {
            if (State != LobbySessionState.HostingLobby || _seats.Count >= MaximumSeats || FindSeat(seat.Id) >= 0)
                return false;

            _seats.Add(seat);
            return true;
        }

        /// <summary>Allows a human to select their own profile.</summary>
        public bool TrySetProfile(PlayerId requester, string name, LobbyGender gender)
        {
            int index = FindSeat(requester);
            if (!CanEditHuman(index) || !ValidProfile(name, gender))
                return false;

            LobbySeat seat = _seats[index];
            if (seat.Name != name || seat.Gender != gender)
                _seats[index] = seat.WithProfile(name, gender);

            return true;
        }

        /// <summary>Applies approval from the authenticated seat.</summary>
        public bool TrySetReady(PlayerId requester, bool ready)
        {
            int index = FindSeat(requester);
            if (!CanEditHuman(index) || (ready && !ValidProfile(_seats[index].Name, _seats[index].Gender)))
                return false;

            _seats[index] = _seats[index].WithReady(ready);
            return true;
        }

        /// <summary>Resets human approvals whenever the actual rule set changes.</summary>
        public bool TrySetRules(PlayerId requester, IEnumerable<string> expansions, bool allowHelperBailoutEscape)
        {
            if (!CanManage(requester) || expansions == null)
                return false;

            var next = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string expansion in expansions)
            {
                if (expansion != BaseExpansion && expansion != DeliBaltaExpansion)
                    return false;
                next.Add(expansion);
            }

            if (!next.Contains(BaseExpansion))
                return false;

            if (next.SetEquals(_enabledExpansions) && AllowHelperBailoutEscape == allowHelperBailoutEscape)
                return true;

            var expansionIds = new string[next.Count];
            next.CopyTo(expansionIds);
            _enabledExpansions = Array.AsReadOnly(expansionIds);
            AllowHelperBailoutEscape = allowHelperBailoutEscape;
            for (int i = 0; i < _seats.Count; i++)
            {
                if (!_seats[i].IsBot)
                    _seats[i] = _seats[i].WithReady(false);
            }

            return true;
        }

        internal bool CanStart(PlayerId requester)
        {
            if (!CanManage(requester) || _seats.Count < MinimumSeats)
                return false;

            foreach (LobbySeat seat in _seats)
            {
                if (!seat.IsReady || !ValidProfile(seat.Name, seat.Gender))
                    return false;
            }

            return true;
        }

        internal void Start() => State = LobbySessionState.InMatch;

        private bool CanEditHuman(int index) =>
            State == LobbySessionState.HostingLobby && index >= 0 && !_seats[index].IsBot;

        private int FindSeat(PlayerId id) => _seats.FindIndex(seat => seat.Id == id);

        private static bool ValidProfile(string name, LobbyGender gender) =>
            !string.IsNullOrWhiteSpace(name) && (gender == LobbyGender.Female || gender == LobbyGender.Male);
    }
}
