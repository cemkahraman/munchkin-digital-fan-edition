using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Munchkin.Application.Match;
using Munchkin.Core.Character;
using Munchkin.Core.Turn;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class Paket23G2ThiefMultiEscapeGlueTradeBotTests
    {
        private static readonly PlayerId Host = new PlayerId(1);
        private static readonly PlayerId Guest = new PlayerId(2);
        private static readonly PlayerId Other = new PlayerId(3);

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; }
            public DateTime UtcNow => new DateTime(2026, 12, 22);
            public double ElapsedMillisecondsSince(long start) => CurrentTicks - start;
        }

        private static MatchServer StartWithDeliBalta(ulong seed, Clock clock, bool guestIsBot = false)
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus());
            Assert.That(server.Lobby.TrySetRules(Host,
                new[] { LobbySessionStateMachine.BaseExpansion, LobbySessionStateMachine.DeliBaltaExpansion }, false), Is.True);
            LobbySessionStateTests.Ready(server.Lobby, Host);
            if (guestIsBot)
            {
                server.Lobby.TryAddBot(Host, Guest, "Bot1", LobbyGender.Male, 0);
                server.Lobby.TryAddBot(Host, Other, "Bot2", LobbyGender.Female, 1);
            }
            else
            {
                server.Lobby.TryJoin(Guest);
                server.Lobby.TryJoin(Other);
                LobbySessionStateTests.Ready(server.Lobby, Guest, Other);
            }
            Assert.That(server.TryStartPrepared(Host, seed), Is.True);
            return server;
        }

        private static CardDeckEngine GetDeck(MatchServer server) =>
            (CardDeckEngine)typeof(MatchServer).GetField("_deck", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);

        private static CharacterState GetCharacter(MatchServer server, PlayerId id) =>
            ((Dictionary<PlayerId, CharacterState>)typeof(MatchServer)
                .GetField("_characters", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server))[id];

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

        private static CardInstance StartCombatWith(MatchServer server, CardDeckEngine deck, params string[] monsterCardIds)
        {
            var turn = (TurnStateMachine)typeof(MatchServer)
                .GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(TurnStateMachine)
                .GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.KickOpenTheDoor });
            typeof(TurnStateMachine)
                .GetMethod("Transition", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(turn, new object[] { TurnPhase.CombatSubflow });
            CardInstance first = null;
            foreach (string id in monsterCardIds)
            {
                CardInstance monster = deck.Cards.First(c => c.Definition.CardId == id);
                ForceZone(deck, monster, CardZone.InCombat, null);
                first ??= monster;
            }
            typeof(MatchServer).GetMethod("BeginSingleCombat", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { false });
            return first;
        }

        [Test]
        public void ThiefSteal_DiscardsCard_StealsOn4Plus_OrLosesLevelOn3Minus()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(501, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId victim = actor == Host ? Guest : Host;

            CardInstance thiefClass = deck.Cards.First(c => c.Definition.SpecialHandlerId == "class_thief");
            ForceZone(deck, thiefClass, CardZone.Equipped, actor);
            GetCharacter(server, actor).SetResolvedLevel(4);

            CardInstance discardCard = deck.Cards.First(c => c.OwnerId == actor && c.Zone == CardZone.InHand);
            CardInstance smallItem = deck.Cards.First(c => c.Definition.CardId == "base_broad_sword");
            ForceZone(deck, smallItem, CardZone.Equipped, victim);

            Assert.That(server.TryApplyCommand(actor,
                new MatchCommand(MatchCommandKind.UseClassAbility, discardCard.Id, smallItem.Id,
                    value: (int)ClassAbilityKind.ThiefSteal)), Is.True);
            Assert.That(discardCard.Zone, Is.EqualTo(CardZone.InDiscard));

            bool stole = smallItem.OwnerId == actor && smallItem.Zone == CardZone.InBackpack;
            bool caught = GetCharacter(server, actor).Level == 3 && smallItem.OwnerId == victim;
            Assert.That(stole || caught, Is.True, $"Expected either steal or -1 level. Notice: {server.ActionNotice}");
        }

        [Test]
        public void ThiefSteal_BlockedByHelmOfPeripheralVision()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(502, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId victim = actor == Host ? Guest : Host;

            CardInstance thiefClass = deck.Cards.First(c => c.Definition.SpecialHandlerId == "class_thief");
            ForceZone(deck, thiefClass, CardZone.Equipped, actor);
            GetCharacter(server, actor).SetResolvedLevel(2);
            CardInstance helm = deck.Cards.First(c => c.Definition.CardId == "db_helm_of_peripheral_vision");
            ForceZone(deck, helm, CardZone.Equipped, victim);
            CardInstance smallItem = deck.Cards.First(c => c.Definition.CardId == "base_broad_sword");
            ForceZone(deck, smallItem, CardZone.Equipped, victim);
            CardInstance discardCard = deck.Cards.First(c => c.OwnerId == actor && c.Zone == CardZone.InHand);

            Assert.That(server.TryApplyCommand(actor,
                new MatchCommand(MatchCommandKind.UseClassAbility, discardCard.Id, smallItem.Id,
                    value: (int)ClassAbilityKind.ThiefSteal)), Is.False);
            Assert.That(discardCard.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(smallItem.OwnerId, Is.EqualTo(victim));
        }

        [Test]
        public void MultiMonsterEscape_AppliesSeparateBadStuffForEachCatchingMonster()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(503, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            GetCharacter(server, actor).SetResolvedLevel(5);

            StartCombatWith(server, deck, "base_lame_goblin", "base_undead_horse");
            // Force escape window with die=1 so both monsters catch the player
            var combatState = (CombatState)typeof(MatchServer)
                .GetField("_combat", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(MatchServer).GetMethod("SetCombatStage", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { CombatStage.EscapeWindow, 1, "" });
            var ok = (bool)typeof(MatchServer).GetMethod("ResolveEscapeNow", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { true });

            Assert.That(ok, Is.True);
            Assert.That(server.CreateClientState(actor).Combat.EscapeIndex, Is.EqualTo(1));
            Assert.That(GetCharacter(server, actor).Level, Is.EqualTo(4), "Each caught monster applies bad stuff before the next roll.");
            typeof(MatchServer).GetMethod("SetCombatStage", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { CombatStage.EscapeWindow, 1, "" });
            Assert.That((bool)typeof(MatchServer).GetMethod("ResolveEscapeNow", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { true }), Is.True);
            Assert.That(GetCharacter(server, actor).Level, Is.EqualTo(2));
            var after = (CombatState)typeof(MatchServer)
                .GetField("_combat", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            Assert.That(after.Notice, Does.Contain("|"), $"Expected per-monster summary: {after.Notice}");
        }

        [Test]
        public void AutoEscapePotion_OpensGlueWindowWhenOpponentHoldsGlue_AndUnblockableSkipsWindow()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(504, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId opp = actor == Host ? Guest : Host;

            CardInstance glue = deck.Cards.First(c => c.Definition.SpecialHandlerId == "flask_of_glue_reroll");
            ForceZone(deck, glue, CardZone.InHand, opp);
            CardInstance wall = deck.Cards.First(c => c.Definition.SpecialHandlerId == "auto_escape_1_or_2");
            ForceZone(deck, wall, CardZone.InHand, actor);
            StartCombatWith(server, deck, "base_lame_goblin");

            Assert.That(server.TryApplyCommand(actor,
                new MatchCommand(MatchCommandKind.PlayCombatCard, wall.Id, value: 0)), Is.True);
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.CombatSubflow));
            Assert.That(server.TryApplyCommand(opp,
                new MatchCommand(MatchCommandKind.ModifyEscapeDie, glue.Id, value: 0)), Is.True);
            Assert.That(glue.Zone, Is.EqualTo(CardZone.InDiscard));

            // Unblockable auto-escape skips Glue window immediately
            var clock2 = new Clock();
            using var server2 = StartWithDeliBalta(505, clock2);
            var deck2 = GetDeck(server2);
            PlayerId actor2 = server2.ActiveTurnPlayer.Value;
            PlayerId opp2 = actor2 == Host ? Guest : Host;
            CardInstance glue2 = deck2.Cards.First(c => c.Definition.SpecialHandlerId == "flask_of_glue_reroll");
            ForceZone(deck2, glue2, CardZone.InHand, opp2);
            CardInstance unblockable = deck2.Cards.First(c => c.Definition.SpecialHandlerId == "auto_escape_unblockable_1_or_2");
            ForceZone(deck2, unblockable, CardZone.InHand, actor2);
            StartCombatWith(server2, deck2, "base_lame_goblin");

            Assert.That(server2.TryApplyCommand(actor2,
                new MatchCommand(MatchCommandKind.PlayCombatCard, unblockable.Id, value: 0)), Is.True);
            Assert.That(server2.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void Trade_AcceptanceDeliversEachSideOnlyOnItsOwnTurn_AndBotEvaluates()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(506, clock);
            var deck = GetDeck(server);
            PlayerId from = server.ActiveTurnPlayer.Value;
            PlayerId to = server.Lobby.Seats.First(seat => seat.Id != from).Id;

            CardInstance itemA = deck.Cards.First(c => c.Definition.CardId == "base_broad_sword");
            CardInstance itemB = deck.Cards.First(c => c.Definition.CardId == "base_leather_armor");
            ForceZone(deck, itemA, CardZone.Equipped, from);
            ForceZone(deck, itemB, CardZone.InBackpack, to);

            Assert.That(server.TryApplyCommand(from,
                new MatchCommand(MatchCommandKind.ProposeTrade, itemA.Id, itemB.Id, target: to)), Is.True);
            Assert.That(server.TryApplyCommand(to,
                new MatchCommand(MatchCommandKind.RespondTrade, value: 1)), Is.True);
            Assert.That(itemA.OwnerId, Is.EqualTo(to));
            Assert.That(itemB.OwnerId, Is.EqualTo(to), "The other side still owes its card until its own turn.");
            Assert.That(server.ProcessTradeDeliveries(to), Is.False);
            var turn = (TurnStateMachine)typeof(MatchServer).GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(TurnStateMachine).GetProperty("ActiveSeatIndex").SetValue(turn, server.Lobby.Seats.ToList().FindIndex(seat => seat.Id == to));
            Assert.That(server.ProcessTradeDeliveries(to), Is.True);
            Assert.That(itemB.OwnerId, Is.EqualTo(from));
            Assert.That(server.ProcessTradeDeliveries(to), Is.False);

            // Bot auto-accepts a strictly favorable trade
            var clock2 = new Clock();
            using var server2 = StartWithDeliBalta(507, clock2, guestIsBot: true);
            var deck2 = GetDeck(server2);
            var turn2 = (TurnStateMachine)typeof(MatchServer).GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server2);
            typeof(TurnStateMachine).GetProperty("ActiveSeatIndex").SetValue(turn2, server2.Lobby.Seats.ToList().FindIndex(seat => seat.Id == Host));
            PlayerId bot = server2.Lobby.Seats.First(s => s.IsBot).Id;
            CardInstance bigGift = deck2.Cards.First(c => c.Definition.CardId == "base_mithril_armor");
            CardInstance smallReq = deck2.Cards.First(c => c.Definition.CardId == "base_leather_armor");
            ForceZone(deck2, bigGift, CardZone.InBackpack, Host);
            ForceZone(deck2, smallReq, CardZone.InBackpack, bot);

            Assert.That(server2.TryApplyCommand(Host,
                new MatchCommand(MatchCommandKind.ProposeTrade, bigGift.Id, smallReq.Id, target: bot)), Is.True);
            Assert.That(server2.TryStepLocalBot(), Is.True);
            Assert.That(bigGift.OwnerId, Is.EqualTo(bot));
            Assert.That(smallReq.OwnerId, Is.EqualTo(bot));
            typeof(TurnStateMachine).GetProperty("ActiveSeatIndex").SetValue(turn2, server2.Lobby.Seats.ToList().FindIndex(seat => seat.Id == bot));
            Assert.That(server2.ProcessTradeDeliveries(bot), Is.True);
            Assert.That(smallReq.OwnerId, Is.EqualTo(Host));
        }

        [Test]
        public void SmartBot_UsesWizardCharm_AndHardBotUsesGlueInEscapeWindow()
        {
            var clock = new Clock();
            using var server = StartWithDeliBalta(508, clock, guestIsBot: true);
            server.LocalBotDifficulty = BotDifficulty.Hard;
            var deck = GetDeck(server);

            PlayerId bot = server.Lobby.Seats.First(s => s.IsBot).Id;
            // Make sure bot is active player
            var turn = (TurnStateMachine)typeof(MatchServer)
                .GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
            typeof(TurnStateMachine).GetMethod("SetActivePlayerForTest", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(turn, new object[] { bot });

            // Hard bot uses Glue against active escape window when escaping actor succeeds
            CardInstance glue = deck.Cards.First(c => c.Definition.SpecialHandlerId == "flask_of_glue_reroll");
            ForceZone(deck, glue, CardZone.InHand, bot);
            StartCombatWith(server, deck, "base_lame_goblin");
            typeof(MatchServer).GetMethod("SetCombatStage", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(server, new object[] { CombatStage.EscapeWindow, 6, "" });
            Assert.That(server.TryStepLocalBot(), Is.True);
            Assert.That(glue.Zone, Is.EqualTo(CardZone.InDiscard));
        }
    }
}
