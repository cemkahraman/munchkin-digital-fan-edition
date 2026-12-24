using System;
using System.Linq;
using Munchkin.Application.Match;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class CharacterPreparationTests
    {
        private static MatchServer Start(int count, bool bots = false)
        {
            var host = new PlayerId(1);
            var server = LobbySessionStateTests.CreateServer();
            LobbySessionStateTests.Ready(server.Lobby, host);
            for (int i = 2; i <= count; i++)
            {
                var seat = new PlayerId(i);
                if (bots)
                    Assert.That(server.Lobby.TryAddBot(host, seat, "Bot " + i, LobbyGender.Female), Is.True);
                else
                {
                    Assert.That(server.Lobby.TryJoin(seat), Is.True);
                    LobbySessionStateTests.Ready(server.Lobby, seat);
                }
            }
            Assert.That(server.TryStart(host, 23), Is.True);
            return server;
        }

        [TestCase(3)]
        [TestCase(6)]
        public void OpeningHandsArePrivateAndFirstDoorWaitsForEverySeparatePreparationApproval(int count)
        {
            using var server = Start(count);
            var first = server.ActiveTurnPlayer.Value;
            foreach (var seat in server.Lobby.Seats)
            {
                var state = server.CreateClientState(seat.Id);
                Assert.That(state.Phase, Is.EqualTo(TurnPhase.CharacterPreparation));
                Assert.That(state.ActivePlayer, Is.Null);
                Assert.That(state.Seats.All(s => !s.Ready), Is.True, "Lobby readiness must not approve the unseen hand.");
                Assert.That(state.View.Cards.Count(c => c.Zone == CardZone.InHand), Is.EqualTo(8));
                Assert.That(state.View.Cards.Any(c => c.Zone == CardZone.InHand && c.OwnerId != seat.Id), Is.False);
                Assert.That(server.TryApplyCommand(seat.Id, new MatchCommand(MatchCommandKind.KickDoor)), Is.False);
                Assert.That(server.TryApplyCommand(seat.Id, new MatchCommand(MatchCommandKind.EndTurn)), Is.False);
            }
            for (int i = 0; i < count - 1; i++)
            {
                Assert.That(server.TryApplyCommand(server.Lobby.Seats[i].Id,
                    new MatchCommand(MatchCommandKind.SetReady, value: 1)), Is.True);
                Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.CharacterPreparation));
            }
            Assert.That(server.TryApplyCommand(server.Lobby.Seats[count - 1].Id,
                new MatchCommand(MatchCommandKind.SetReady, value: 1)), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.StartOfTurnPrep));
            Assert.That(server.ActiveTurnPlayer, Is.EqualTo(first));
            Assert.That(server.CurrentTurnNumber, Is.EqualTo(1));
            Assert.That(server.TrySetPreparationReady(first, false), Is.False);
            Assert.That(server.TryKickOpenTheDoor(first), Is.True);
        }

        [Test]
        public void AnotherSeatCanBuildItsCharacterAndAcceptedChangesRevokeOnlyItsOwnApproval()
        {
            using var server = Start(6);
            var seat = server.Lobby.Seats.First(s => s.Id != server.ActiveTurnPlayer &&
                server.CreateClientState(s.Id).View.Cards.Any(c => c.OwnerId == s.Id &&
                    c.Zone == CardZone.InHand && Definition(c).Category == CardCategory.Equipment)).Id;
            var item = server.CreateClientState(seat).View.Cards.First(c => c.Zone == CardZone.InHand &&
                Definition(c).Category == CardCategory.Equipment);
            var other = server.Lobby.Seats.First(s => s.Id != seat).Id;
            Assert.That(server.TrySetPreparationReady(seat, true), Is.True);
            Assert.That(server.TrySetPreparationReady(other, true), Is.True);
            Assert.That(server.TryApplyCommand(seat, new MatchCommand(MatchCommandKind.Stow, item.Id)), Is.True);
            var state = server.CreateClientState(seat);
            Assert.That(state.View.Cards.Single(c => c.Id == item.Id).Zone, Is.EqualTo(CardZone.InBackpack));
            Assert.That(state.Seats.Single(s => s.Id == seat).Ready, Is.False);
            Assert.That(state.Seats.Single(s => s.Id == other).Ready, Is.True);
            Assert.That(server.TrySetPreparationReady(seat, true), Is.True);
            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.Equip, item.Id)), Is.False);
            Assert.That(server.CreateClientState(other).Seats.Single(s => s.Id == other).Ready, Is.True);

            var identitySeat = server.Lobby.Seats.First(s => s.Id != server.ActiveTurnPlayer &&
                server.CreateClientState(s.Id).View.Cards.Any(c => c.Zone == CardZone.InHand &&
                    Definition(c).Category is CardCategory.Race or CardCategory.Class)).Id;
            var identity = server.CreateClientState(identitySeat).View.Cards.First(c => c.Zone == CardZone.InHand &&
                Definition(c).Category is CardCategory.Race or CardCategory.Class);
            Assert.That(server.TryApplyCommand(identitySeat, new MatchCommand(MatchCommandKind.PlayIdentity, identity.Id)), Is.True);
            Assert.That(server.CreateClientState(identitySeat).View.Cards.Single(c => c.Id == identity.Id).Zone, Is.EqualTo(CardZone.Equipped));
        }

        [Test]
        public void WithdrawingReadinessAndWireRoundtripPreserveTheSharedSetupState()
        {
            using var server = Start(3);
            var host = new PlayerId(1);
            Assert.That(server.TrySetPreparationReady(host, true), Is.True);
            Assert.That(server.TrySetPreparationReady(host, false), Is.True);
            Assert.That(server.TrySetPreparationReady(new PlayerId(99), true), Is.False);
            var state = server.CreateClientState(host);
            Assert.That(MatchWireCodec.TryReadState(MatchWireCodec.WriteState(state), out var copy), Is.True);
            Assert.That(copy.Phase, Is.EqualTo(TurnPhase.CharacterPreparation));
            Assert.That(copy.ActivePlayer, Is.Null);
            Assert.That(copy.Seats.All(s => !s.Ready), Is.True);
        }

        [TestCase(3)]
        [TestCase(6)]
        public void BotsBuildAndApproveBeforeTheHumanStartsTheFirstTurn(int count)
        {
            using var server = Start(count, bots: true);
            for (int i = 0; i < 150 && server.TryStepLocalBot(); i++) { }
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.CharacterPreparation));
            var state = server.CreateClientState(new PlayerId(1));
            Assert.That(state.Seats.Where(s => s.IsBot).All(s => s.Ready), Is.True);
            Assert.That(state.Seats.Single(s => !s.IsBot).Ready, Is.False);
            Assert.That(state.View.Cards.Any(c => c.OwnerId != state.View.Viewer && c.Zone == CardZone.Equipped), Is.True);
            Assert.That(server.TryApplyCommand(state.View.Viewer, new MatchCommand(MatchCommandKind.SetReady, value: 1)), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.StartOfTurnPrep));
        }

        [Test]
        public void DisconnectPausesPreparationAndReturningSeatRetainsItsReadiness()
        {
            using var server = Start(3);
            var guest = new PlayerId(2);
            Assert.That(server.TrySetPreparationReady(guest, true), Is.True);
            var token = server.GetSeatSessionToken(guest);
            Assert.That(server.NotifySeatDisconnected(guest), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.TurnPaused));
            Assert.That(server.TrySetPreparationReady(new PlayerId(1), true), Is.False);
            Assert.That(server.TryReconnect(guest, token), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.CharacterPreparation));
            Assert.That(server.CreateClientState(guest).Seats.Single(s => s.Id == guest).Ready, Is.True);
        }

        [Test]
        public void HumanCanEquipSwissArmyPolearmAndPlayGoUpLevelDuringPreparation()
        {
            using var server = Start(3);
            var host = new PlayerId(1);
            var deck = (Munchkin.Foundation.Cards.CardDeckEngine)typeof(MatchServer)
                .GetField("_deck", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(server);
            Munchkin.Foundation.Cards.CardInstance Give(string cardId)
            {
                var card = deck.Cards.First(c => c.Definition.CardId == cardId);
                var pile = typeof(Munchkin.Foundation.Cards.CardDeckEngine)
                    .GetField(card.DeckType == CardDeckType.Door ? "_door" : "_treasure",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .GetValue(deck);
                ((System.Collections.Generic.List<Munchkin.Foundation.Cards.CardInstance>)pile.GetType()
                    .GetField("_deck", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .GetValue(pile)).Remove(card);
                ((System.Collections.Generic.List<Munchkin.Foundation.Cards.CardInstance>)pile.GetType()
                    .GetField("_discard", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .GetValue(pile)).Remove(card);
                typeof(Munchkin.Foundation.Cards.CardInstance)
                    .GetMethod("Move", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(card, new object[] { CardZone.InHand, (PlayerId?)host, card.Definition });
                return card;
            }

            var polearm = Give("base_swiss_army_polearm");
            Assert.That(server.TryApplyCommand(host, new MatchCommand(MatchCommandKind.Equip, polearm.Id)), Is.True);
            Assert.That(server.CreateClientState(host).Seats.Single(s => s.Id == host).GearBonus, Is.GreaterThanOrEqualTo(4));

            var elf = Give("base_elf");
            var elfChar = ((System.Collections.Generic.Dictionary<PlayerId, Munchkin.Core.Character.CharacterState>)typeof(MatchServer)
                .GetField("_characters", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(server))[host];
            Assert.That(Munchkin.Foundation.Cards.CardBonusCalculator.RestrictionsMet(polearm.Definition, elfChar.BonusIdentity), Is.True);
            Assert.That(server.TryApplyCommand(host, new MatchCommand(MatchCommandKind.PlayIdentity, elf.Id)), Is.True);
            Assert.That(Munchkin.Foundation.Cards.CardBonusCalculator.RestrictionsMet(polearm.Definition, elfChar.BonusIdentity), Is.False);

            var halfBreed = Give("base_half_breed");
            Assert.That(server.TryApplyCommand(host, new MatchCommand(MatchCommandKind.PlayIdentity, halfBreed.Id)), Is.True);
            Assert.That(Munchkin.Foundation.Cards.CardBonusCalculator.RestrictionsMet(polearm.Definition, elfChar.BonusIdentity), Is.True);

            var gual = deck.Cards.First(c => c.Definition.Category == CardCategory.GoUpLevel &&
                string.IsNullOrEmpty(c.Definition.SpecialHandlerId));
            var gualCard = Give(gual.Definition.CardId);
            Assert.That(server.TrySetPreparationReady(host, true), Is.True);
            Assert.That(server.TryApplyCommand(host, new MatchCommand(MatchCommandKind.PlayGoUpLevel, gualCard.Id)), Is.True);
            var seatState = server.CreateClientState(host).Seats.Single(s => s.Id == host);
            Assert.That(seatState.Level, Is.EqualTo(2));
            Assert.That(seatState.Ready, Is.False);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.CharacterPreparation));
        }

        private static LoadedCardCatalog _catalog;
        private static CardDefinition Definition(VisibleCard card) =>
            (_catalog ??= new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath))
                .LoadAndValidate(new[] { "base_game" }, true)).CardsById[card.CardId];
    }
}
