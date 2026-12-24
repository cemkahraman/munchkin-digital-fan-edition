using System;
using System.Linq;
using Munchkin.Application.Match;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class PrivacyGateTests
    {
        [TestCase(1)]
        [TestCase(2)]
        public void FourSeats_GetOnlyTheirOwnHandAndAddressedPreview(int ownerId)
        {
            var server = LobbySessionStateTests.CreateServer();
            var seats = Enumerable.Range(1, 4).Select(id => new PlayerId(id)).ToArray();
            foreach (PlayerId seat in seats.Skip(1))
                Assert.That(server.Lobby.TryJoin(seat), Is.True);

            LobbySessionStateTests.Ready(server.Lobby, seats);
            Assert.That(server.TryStartPrepared(seats[0], 118), Is.True);
            var owner = new PlayerId(ownerId);
            var target = seats[2];
            var selected = server.GetClientUpdate(owner).View.Cards.First(card => card.Zone == CardZone.InHand);
            var preview = server.CreateTradePreview(owner, target, selected.Id);
            Assert.That(preview, Is.Not.Null);

            foreach (PlayerId seat in seats)
            {
                var update = server.GetClientUpdate(seat, preview);
                Assert.That(update.View.Cards.Count, Is.EqualTo(8));
                Assert.That(update.View.Cards.All(card => card.Zone == CardZone.InHand && card.OwnerId == seat), Is.True);
                Assert.That(update.View.HandCounts.Values, Is.All.EqualTo(8));
                if (seat == owner || seat == target)
                    Assert.That(update.TradePreview.CardId, Is.EqualTo(selected.CardId));
                else
                    Assert.That(update.TradePreview, Is.Null);
            }

            Assert.That(server.GetPublicTable().Cards, Is.Empty);
            Assert.That(server.CreateTradePreview(seats[3], target, selected.Id), Is.Null);
            Assert.Throws<InvalidOperationException>(() => server.GetClientUpdate(new PlayerId(99), preview));

            var otherMatch = LobbySessionStateTests.CreateServer();
            foreach (PlayerId seat in seats.Skip(1))
                Assert.That(otherMatch.Lobby.TryJoin(seat), Is.True);
            LobbySessionStateTests.Ready(otherMatch.Lobby, seats);
            Assert.That(otherMatch.TryStartPrepared(seats[0], 118), Is.True);
            Assert.That(otherMatch.GetClientUpdate(target, preview).TradePreview, Is.Null);
        }
    }
}
