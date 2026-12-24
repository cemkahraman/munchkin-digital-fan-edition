using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Core.Character;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class Paket6SetupAndAiDifficultyTests
    {
        private static readonly PlayerId Host = new PlayerId(1);
        private static readonly PlayerId Bot2 = new PlayerId(2);
        private static readonly PlayerId Bot3 = new PlayerId(3);

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; }
            public DateTime UtcNow => new DateTime(2026, 12, 21);
            public double ElapsedMillisecondsSince(long start) => CurrentTicks - start;
        }

        private static MatchServer StartWithBots(ulong seed, BotDifficulty difficulty)
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var clock = new Clock();
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus())
            {
                LocalBotDifficulty = difficulty
            };
            LobbySessionStateTests.Ready(server.Lobby, Host);
            Assert.That(server.Lobby.TryAddBot(Host, Bot2, "Bot 2", LobbyGender.Male), Is.True);
            Assert.That(server.Lobby.TryAddBot(Host, Bot3, "Bot 3", LobbyGender.Female), Is.True);
            Assert.That(server.TryStartPrepared(Host, seed), Is.True);
            return server;
        }

        private static CardDeckEngine GetDeck(MatchServer server) =>
            (CardDeckEngine)typeof(MatchServer).GetField("_deck", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);

        private static Dictionary<PlayerId, CharacterState> GetCharacters(MatchServer server) =>
            (Dictionary<PlayerId, CharacterState>)typeof(MatchServer).GetField("_characters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);

        private static void ForceZone(CardDeckEngine deck, CardInstance card, CardZone zone, PlayerId? owner)
        {
            if (card.Zone == CardZone.InDeck)
            {
                var pileField = typeof(CardDeckEngine).GetField(
                    card.DeckType == CardDeckType.Door ? "_doorDeck" : "_treasureDeck",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (pileField != null)
                {
                    var pile = pileField.GetValue(deck);
                    var list = (List<CardInstanceId>)pile.GetType().GetField("_cards", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(pile);
                    list?.Remove(card.Id);
                }
            }
            typeof(CardInstance).GetMethod("Move", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(card, new object[] { zone, owner, card.Definition });
        }

        [Test]
        public void BotDifficulty_Hard_PlaysGoUpLevel_And_EasyDoesNot()
        {
            using var easy = StartWithBots(12, BotDifficulty.Easy);
            PlayerId easyBot = easy.ActiveTurnPlayer.Value;
            Assume.That(easyBot != Host);
            var easyDeck = GetDeck(easy);
            CardInstance easyGual = easyDeck.Cards.First(c => c.Definition.Category == CardCategory.GoUpLevel && string.IsNullOrEmpty(c.Definition.SpecialHandlerId));
            ForceZone(easyDeck, easyGual, CardZone.InHand, easyBot);
            easy.TryStepLocalBot();
            Assert.That(easy.GetPlayerLevel(easyBot).Value, Is.EqualTo(1));

            using var hard = StartWithBots(12, BotDifficulty.Hard);
            PlayerId hardBot = hard.ActiveTurnPlayer.Value;
            Assume.That(hardBot != Host);
            var hardDeck = GetDeck(hard);
            CardInstance hardGual = hardDeck.Cards.First(c => c.Definition.Category == CardCategory.GoUpLevel && string.IsNullOrEmpty(c.Definition.SpecialHandlerId));
            ForceZone(hardDeck, hardGual, CardZone.InHand, hardBot);
            Assert.That(hard.TryStepLocalBot(), Is.True);
            Assert.That(hard.GetPlayerLevel(hardBot).Value, Is.EqualTo(2));
        }

        [Test]
        public void BotDifficulty_Hard_DisruptsHumanVictoryWindowWithEnhancer()
        {
            // Find a seed where Host goes first and hits a monster
            for (ulong seed = 1; seed <= 500; seed++)
            {
                using var server = StartWithBots(seed, BotDifficulty.Hard);
                if (server.ActiveTurnPlayer != Host) continue;
                var deck = GetDeck(server);
                var chars = GetCharacters(server);
                chars[Host].SetResolvedLevel(5);
                if (!server.TryApplyCommand(Host, new MatchCommand(MatchCommandKind.KickDoor))) continue;
                var combat = server.CreateClientState(Host).Combat;
                if (combat == null || combat.Stage != CombatStage.Decision || !combat.CanWin) continue;

                // Give Bot2 a +5 monster enhancer
                CardInstance enh = deck.Cards.First(c => c.Definition.Category == CardCategory.Enhancer &&
                    c.Definition.EnhancerData != null && c.Definition.EnhancerData.MonsterLevelDelta > 0 &&
                    string.IsNullOrEmpty(c.Definition.SpecialHandlerId));
                ForceZone(deck, enh, CardZone.InHand, Bot2);

                Assert.That(server.TryApplyCommand(Host, new MatchCommand(MatchCommandKind.ClaimCombatVictory, value: combat.EncounterId)), Is.True);
                Assert.That(server.CreateClientState(Host).Combat.Stage, Is.EqualTo(CombatStage.VictoryWindow));
                int monsterBefore = server.CreateClientState(Host).Combat.MonsterPower;

                Assert.That(server.TryStepLocalBot(), Is.True);
                Assert.That(server.CreateClientState(Host).Combat.MonsterPower, Is.GreaterThan(monsterBefore));
                Assert.That(enh.Zone, Is.EqualTo(CardZone.InCombat));
                return;
            }
            Assert.Fail("Could not find a seed where Host starts first in combat.");
        }
    }
}
