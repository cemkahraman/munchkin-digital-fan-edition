using System.Collections.Generic;
using System.Linq;
using Munchkin.Application.Match;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class Paket2EquipmentCommandTests
    {
        [Test]
        public void PickupCannotHidePublicEquipmentDuringPreparationOrTheNormalTurn()
        {
            var seats = new[] { new PlayerId(1), new PlayerId(2), new PlayerId(3) };
            using var server = new MatchServer(seats[0], new Catalog(), new ServerClock(), new MonotonicClock(), new DomainEventBus());
            foreach (var seat in seats.Skip(1)) Assert.That(server.Lobby.TryJoin(seat), Is.True);
            LobbySessionStateTests.Ready(server.Lobby, seats);
            Assert.That(server.TryStart(seats[0], 29), Is.True);
            var card = server.CreateClientState(seats[0]).View.Cards.First(c => c.DeckType == CardDeckType.Treasure);
            Assert.That(server.TryApplyCommand(seats[0], new MatchCommand(MatchCommandKind.Stow, card.Id)), Is.True);
            Assert.That(server.TryApplyCommand(seats[0], new MatchCommand(MatchCommandKind.Pickup, card.Id)), Is.False);
            Assert.That(server.CreateClientState(seats[0]).View.Cards.Single(c => c.Id == card.Id).Zone, Is.EqualTo(CardZone.InBackpack));
            foreach (var seat in seats) Assert.That(server.TrySetPreparationReady(seat, true), Is.True);
            var active = server.ActiveTurnPlayer.Value;
            var equipment = server.CreateClientState(active).View.Cards.First(c => c.DeckType == CardDeckType.Treasure);
            Assert.That(server.TryApplyCommand(active, new MatchCommand(MatchCommandKind.Equip, equipment.Id)), Is.True);
            Assert.That(server.TryApplyCommand(active, new MatchCommand(MatchCommandKind.Pickup, equipment.Id)), Is.False);
            Assert.That(server.CreateClientState(active).View.Cards.Single(c => c.Id == equipment.Id).Zone, Is.EqualTo(CardZone.Equipped));
        }

        [Test]
        public void CheatCanChooseAnItemStillInHandAndEquipsBothCardsOnce()
        {
            var seats = new[] { new PlayerId(1), new PlayerId(2), new PlayerId(3) };
            using var server = new MatchServer(seats[0], new Catalog(), new ServerClock(), new MonotonicClock(), new DomainEventBus());
            foreach (var seat in seats.Skip(1)) Assert.That(server.Lobby.TryJoin(seat), Is.True);
            LobbySessionStateTests.Ready(server.Lobby, seats);
            Assert.That(server.TryStart(seats[0], 29), Is.True);
            var hand = server.CreateClientState(seats[0]).View.Cards;
            var cheat = hand.First(c => c.CardId == "cheat");
            var item = hand.First(c => c.CardId == "item");
            Assert.That(server.TryApplyCommand(seats[0], new MatchCommand(MatchCommandKind.AttachCheat, cheat.Id, item.Id)), Is.True);
            var state = server.CreateClientState(seats[0]);
            Assert.That(state.View.Cards.Single(c => c.Id == cheat.Id).Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(state.View.Cards.Single(c => c.Id == item.Id).Cheated, Is.True);
            Assert.That(state.View.Cards.Single(c => c.Id == item.Id).Zone, Is.EqualTo(CardZone.Equipped));
            Assert.That(server.TryApplyCommand(seats[0], new MatchCommand(MatchCommandKind.AttachCheat, cheat.Id, item.Id)), Is.False);
        }

        private sealed class Catalog : ICardCatalogLoader
        {
            public LoadedCardCatalog LoadAndValidate(IReadOnlyCollection<string> expansions, bool validate)
            {
                var definitions = new Dictionary<string, CardDefinition>
                {
                    ["cheat"] = new CardDefinition("cheat", "base_game", CardDeckType.Door, CardCategory.Special,
                        copyCount: 40, specialHandlerId: "cheat_attach_to_item"),
                    ["item"] = new CardDefinition("item", "base_game", CardDeckType.Treasure, CardCategory.Equipment,
                        copyCount: 40)
                };
                return new LoadedCardCatalog(expansions, definitions, new byte[32], 80);
            }
        }
    }
}
