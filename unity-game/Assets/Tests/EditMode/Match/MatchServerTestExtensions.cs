using System.Linq;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Application.Match
{
    // Existing rule fixtures start after setup; preparation itself is tested separately.
    internal static class MatchServerTestExtensions
    {
        internal static bool TryStartPrepared(this MatchServer server, PlayerId organizer, ulong seed)
        {
            if (!server.TryStart(organizer, seed)) return false;
            return server.Lobby.Seats.All(seat => server.TrySetPreparationReady(seat.Id, true));
        }
    }
}
