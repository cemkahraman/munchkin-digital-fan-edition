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
using Munchkin.Infrastructure.Networking;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class Paket3MechanicsTests
    {
        private static readonly PlayerId Host = new PlayerId(1);
        private static readonly PlayerId Guest = new PlayerId(2);
        private static readonly PlayerId Other = new PlayerId(3);
        private static readonly PlayerId[] Seats = { Host, Guest, Other };

        private sealed class Clock : IMonotonicClock, IServerClock
        {
            public long CurrentTicks { get; set; }
            public DateTime UtcNow => new DateTime(2026, 12, 21);
            public double ElapsedMillisecondsSince(long start) => CurrentTicks - start;
        }

        private static MatchServer Start(ulong seed, Clock clock)
        {
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var server = new MatchServer(Host, loader, clock, clock, new DomainEventBus());
            LobbySessionStateTests.Ready(server.Lobby, Host);
            server.Lobby.TryJoin(Guest);
            server.Lobby.TryJoin(Other);
            LobbySessionStateTests.Ready(server.Lobby, Guest, Other);
            Assert.That(server.TryStartPrepared(Host, seed), Is.True);
            return server;
        }

        private static CardDeckEngine GetDeck(MatchServer server) =>
            (CardDeckEngine)typeof(MatchServer).GetField("_deck", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);

        private static TurnStateMachine GetTurn(MatchServer server) =>
            (TurnStateMachine)typeof(MatchServer).GetField("_turn", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);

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

        private static CardInstance PlaceInHand(CardDeckEngine deck, PlayerId owner, Func<CardDefinition, bool> predicate)
        {
            CardInstance card = deck.Cards.First(c => predicate(c.Definition));
            if (card.Zone == CardZone.InHand && card.OwnerId == owner) return card;
            ForceZone(deck, card, CardZone.InHand, owner);
            return card;
        }

        private static CardInstance EquipCard(CardDeckEngine deck, PlayerId owner, Func<CardDefinition, bool> predicate)
        {
            CardInstance card = deck.Cards.First(c => predicate(c.Definition));
            ForceZone(deck, card, CardZone.Equipped, owner);
            return card;
        }

        private static void StartCombatWithMonster(MatchServer server, CardDeckEngine deck, PlayerId actor,
            Func<CardDefinition, bool> monsterPredicate, out CardInstance monster)
        {
            monster = PlaceInHand(deck, actor, monsterPredicate);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.KickDoor)), Is.True);
            if (server.CurrentTurnPhase == TurnPhase.KickOpenTheDoor)
                Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ResolveDoor)), Is.True);
            if (server.CurrentTurnPhase == TurnPhase.CombatSubflow)
            {
                // Move revealed monster out and start clean combat with target monster
                foreach (CardInstance existing in deck.Cards.Where(c => c.Zone == CardZone.InCombat).ToArray())
                    deck.TryMove(existing.Id, CardZone.InDiscard, null);
                Assert.That(deck.TryMove(monster.Id, CardZone.InCombat, actor), Is.True);
                typeof(MatchServer).GetMethod("BeginSingleCombat", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(server, new object[] { false });
            }
            else
            {
                Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.LookForTrouble, monster.Id)), Is.True);
            }
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.CombatSubflow));
        }

        [Test]
        public void LookForTrouble_StartsCombatFromHandMonster_AndRejectsWrongPhase()
        {
            var clock = new Clock();
            using var server = Start(42, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            CardInstance monster = PlaceInHand(deck, actor, d => d.Category == CardCategory.Monster);

            // Wrong phase: StartOfTurnPrep
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.LookForTrouble, monster.Id)), Is.False);

            // Find a seed where KickDoor does not reveal a monster
            using var clean = FindNonMonsterDoorServer(out PlayerId active);
            var cleanDeck = GetDeck(clean);
            CardInstance handMonster = PlaceInHand(cleanDeck, active, d => d.Category == CardCategory.Monster);
            Assert.That(clean.CurrentTurnPhase, Is.EqualTo(TurnPhase.LookForTroubleOrLootTheRoom));
            Assert.That(clean.TryApplyCommand(active, new MatchCommand(MatchCommandKind.LookForTrouble, handMonster.Id)), Is.True);
            Assert.That(clean.CurrentTurnPhase, Is.EqualTo(TurnPhase.CombatSubflow));
            Assert.That(clean.CreateClientState(active).Combat.Monster, Is.EqualTo(handMonster.Id));
        }

        private static MatchServer FindNonMonsterDoorServer(out PlayerId actor)
        {
            for (ulong seed = 1; seed <= 200; seed++)
            {
                var s = Start(seed, new Clock());
                actor = s.ActiveTurnPlayer.Value;
                if (s.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.KickDoor)) &&
                    s.CurrentTurnPhase == TurnPhase.KickOpenTheDoor &&
                    s.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ResolveDoor)) &&
                    s.CurrentTurnPhase == TurnPhase.LookForTroubleOrLootTheRoom)
                    return s;
                s.Dispose();
            }
            Assert.Fail("Could not find a seed with non-monster door.");
            actor = default;
            return null;
        }

        [Test]
        public void SellItems_GrantsLevelsFor1000Gold_RejectsUnder1000_AndBlocksLevel9To10()
        {
            var clock = new Clock();
            using var server = Start(10, clock);
            var deck = GetDeck(server);
            var chars = GetCharacters(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;

            var goldCards = deck.Cards.Where(c => (c.Definition.GoldValue ?? 0) > 0)
                .OrderByDescending(c => c.Definition.GoldValue.Value).Take(5).ToArray();
            foreach (CardInstance c in goldCards)
                ForceZone(deck, c, CardZone.InHand, actor);

            CardInstance cheap = deck.Cards.First(c => (c.Definition.GoldValue ?? 0) > 0 && c.Definition.GoldValue.Value < 500);
            ForceZone(deck, cheap, CardZone.InHand, actor);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.SellItems,
                cards: new[] { new MatchCardSelection(cheap.Id) })), Is.False);

            var bundle = new List<CardInstance>();
            int sum = 0;
            foreach (CardInstance c in goldCards)
            {
                bundle.Add(c);
                sum += c.Definition.GoldValue.Value;
                if (sum >= 1000) break;
            }
            Assert.That(sum, Is.GreaterThanOrEqualTo(1000));

            int levelBefore = server.GetPlayerLevel(actor).Value;
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.SellItems,
                cards: bundle.Select(c => new MatchCardSelection(c.Id)))), Is.True);
            Assert.That(server.GetPlayerLevel(actor).Value, Is.EqualTo(levelBefore + sum / 1000));
            Assert.That(bundle.All(c => c.Zone == CardZone.InDiscard), Is.True);

            // Level 9 -> 10 by selling must be rejected
            chars[actor].SetResolvedLevel(9);
            var moreGold = deck.Cards.Where(c => c.Zone == CardZone.InDeck && (c.Definition.GoldValue ?? 0) > 0)
                .OrderByDescending(c => c.Definition.GoldValue.Value).Take(6).ToArray();
            int moreSum = 0;
            var l9Bundle = new List<CardInstance>();
            foreach (CardInstance c in moreGold)
            {
                ForceZone(deck, c, CardZone.InHand, actor);
                l9Bundle.Add(c);
                moreSum += c.Definition.GoldValue.Value;
                if (moreSum >= 1000) break;
            }
            Assert.That(moreSum, Is.GreaterThanOrEqualTo(1000));
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.SellItems,
                cards: l9Bundle.Select(c => new MatchCardSelection(c.Id)))), Is.False);
            Assert.That(server.GetPlayerLevel(actor).Value, Is.EqualTo(9));
        }

        [Test]
        public void PlayCurse_AppliesLoseLevelAndCancelsCombatVictoryIfPowerDrops()
        {
            var clock = new Clock();
            using var server = Start(15, clock);
            var deck = GetDeck(server);
            var chars = GetCharacters(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId other = Seats.First(p => p != actor);

            chars[actor].SetResolvedLevel(5);
            StartCombatWithMonster(server, deck, actor, d => d.CardId == "base_undead_horse", out _);

            Assert.That(server.CreateClientState(actor).Combat.CanWin, Is.True);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ClaimCombatVictory,
                value: server.CreateClientState(actor).Combat.EncounterId)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.VictoryWindow));

            CardInstance duck = PlaceInHand(deck, other, d => d.CardId == "base_duck_of_doom");
            Assert.That(server.TryApplyCommand(other, new MatchCommand(MatchCommandKind.PlayCurse, duck.Id, target: actor)), Is.True);
            Assert.That(server.GetPlayerLevel(actor).Value, Is.EqualTo(3));
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.Decision));
            Assert.That(duck.Zone, Is.EqualTo(CardZone.InDiscard));
        }

        [Test]
        public void DoorCurse_ResolvesSupportedCurseOnKickDoor()
        {
            var clock = new Clock();
            using var server = Start(21, clock);
            var deck = GetDeck(server);
            var chars = GetCharacters(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            chars[actor].SetResolvedLevel(4);

            CardInstance curse = deck.Cards.First(c => c.Definition.CardId == "base_lose_a_level");
            var turn = GetTurn(server);
            ForceZone(deck, curse, CardZone.RevealedOnTable, null);
            typeof(MatchServer).GetField("_revealedDoor", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(server, (CardInstanceId?)curse.Id);
            typeof(TurnStateMachine).GetProperty("Phase").SetValue(turn, TurnPhase.KickOpenTheDoor);

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ResolveDoor)), Is.True);
            Assert.That(server.GetPlayerLevel(actor).Value, Is.EqualTo(3));
            Assert.That(curse.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.LookForTroubleOrLootTheRoom));
        }

        [Test]
        public void WarriorBerserk_AddsPlus1UpToThreeTimes()
        {
            var clock = new Clock();
            using var server = Start(31, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            EquipCard(deck, actor, d => d.SpecialHandlerId == "class_warrior");
            StartCombatWithMonster(server, deck, actor, d => d.CardId == "base_lame_goblin", out _);

            int basePower = server.CreateClientState(actor).Combat.PlayerPower;
            var discards = deck.Cards.Where(c => c.Zone == CardZone.InDeck).Take(4).ToArray();
            foreach (CardInstance c in discards)
                ForceZone(deck, c, CardZone.InHand, actor);

            for (int i = 0; i < 3; i++)
                Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility,
                    discards[i].Id, value: (int)ClassAbilityKind.WarriorBerserk)), Is.True);

            Assert.That(server.CreateClientState(actor).Combat.PlayerPower, Is.EqualTo(basePower + 3));
            // 4th discard must fail
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility,
                discards[3].Id, value: (int)ClassAbilityKind.WarriorBerserk)), Is.False);
        }

        [Test]
        public void ClericTurning_AddsPlus3AgainstUndead_AndRejectsNonUndead()
        {
            var clock = new Clock();
            using var server = Start(33, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            EquipCard(deck, actor, d => d.SpecialHandlerId == "class_cleric");
            StartCombatWithMonster(server, deck, actor, d => d.CardId == "base_undead_horse", out _);

            int basePower = server.CreateClientState(actor).Combat.PlayerPower;
            CardInstance discard = deck.Cards.First(c => c.Zone == CardZone.InDeck);
            ForceZone(deck, discard, CardZone.InHand, actor);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility,
                discard.Id, value: (int)ClassAbilityKind.ClericTurning)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.PlayerPower, Is.EqualTo(basePower + 3));

            using var server2 = Start(34, new Clock());
            var deck2 = GetDeck(server2);
            PlayerId actor2 = server2.ActiveTurnPlayer.Value;
            EquipCard(deck2, actor2, d => d.SpecialHandlerId == "class_cleric");
            StartCombatWithMonster(server2, deck2, actor2, d => d.CardId == "base_lame_goblin", out _);
            CardInstance discard2 = deck2.Cards.First(c => c.Zone == CardZone.InDeck);
            ForceZone(deck2, discard2, CardZone.InHand, actor2);
            Assert.That(server2.TryApplyCommand(actor2, new MatchCommand(MatchCommandKind.UseClassAbility,
                discard2.Id, value: (int)ClassAbilityKind.ClericTurning)), Is.False);
        }

        [Test]
        public void WizardCharm_DiscardsFullHand3Plus_AwardsTreasuresWithoutLevels()
        {
            var clock = new Clock();
            using var server = Start(35, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            EquipCard(deck, actor, d => d.SpecialHandlerId == "class_wizard");
            StartCombatWithMonster(server, deck, actor, d => d.CardId == "base_undead_horse", out _);

            int levelBefore = server.GetPlayerLevel(actor).Value;
            int treasures = server.CreateClientState(actor).Combat.Treasures;
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand), Is.GreaterThanOrEqualTo(3));

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility,
                value: (int)ClassAbilityKind.WizardCharm)), Is.True);
            Assert.That(server.GetPlayerLevel(actor).Value, Is.EqualTo(levelBefore));
            Assert.That(deck.Cards.Count(c => c.OwnerId == actor && c.Zone == CardZone.InHand), Is.EqualTo(treasures));
            Assert.That(server.CurrentTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
        }

        [Test]
        public void WizardFlight_AddsEscapeBonus()
        {
            var clock = new Clock();
            using var server = Start(36, clock);
            var deck = GetDeck(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            EquipCard(deck, actor, d => d.SpecialHandlerId == "class_wizard");
            StartCombatWithMonster(server, deck, actor, d => d.CardId == "base_lame_goblin", out _);

            var encounter = server.CreateClientState(actor).Combat;
            Assert.That(server.TryChooseCombatEscape(actor, encounter.EncounterId), Is.True);
            int escapeBefore = server.CreateClientState(actor).Combat.EscapeModifier;
            CardInstance discard = deck.Cards.First(c => c.Zone == CardZone.InDeck);
            ForceZone(deck, discard, CardZone.InHand, actor);
            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.UseClassAbility,
                discard.Id, value: (int)ClassAbilityKind.WizardFlight)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.EscapeModifier, Is.EqualTo(escapeBefore + 1));
        }

        [Test]
        public void ThiefBackstab_AppliesMinus2OncePerTarget_AndCancelsVictoryWindow()
        {
            var clock = new Clock();
            using var server = Start(37, clock);
            var deck = GetDeck(server);
            var chars = GetCharacters(server);
            PlayerId actor = server.ActiveTurnPlayer.Value;
            PlayerId thief = Seats.First(p => p != actor);
            EquipCard(deck, thief, d => d.SpecialHandlerId == "class_thief");
            chars[actor].SetResolvedLevel(5);
            StartCombatWithMonster(server, deck, actor, d => d.CardId == "base_undead_horse", out _);

            Assert.That(server.TryApplyCommand(actor, new MatchCommand(MatchCommandKind.ClaimCombatVictory,
                value: server.CreateClientState(actor).Combat.EncounterId)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.VictoryWindow));

            var d1 = deck.Cards.Where(c => c.Zone == CardZone.InDeck).Take(2).ToArray();
            ForceZone(deck, d1[0], CardZone.InHand, thief);
            ForceZone(deck, d1[1], CardZone.InHand, thief);

            Assert.That(server.TryApplyCommand(thief, new MatchCommand(MatchCommandKind.UseClassAbility,
                d1[0].Id, target: actor, value: (int)ClassAbilityKind.ThiefBackstab)), Is.True);
            Assert.That(server.CreateClientState(actor).Combat.Stage, Is.EqualTo(CombatStage.Decision));
            Assert.That(server.CreateClientState(actor).Combat.PlayerPower, Is.EqualTo(3));

            // Second backstab on same target must fail
            Assert.That(server.TryApplyCommand(thief, new MatchCommand(MatchCommandKind.UseClassAbility,
                d1[1].Id, target: actor, value: (int)ClassAbilityKind.ThiefBackstab)), Is.False);
        }

        [Test]
        public void WireCodec_RoundTrips_SellItems_PlayCurse_And_UseClassAbility()
        {
            var sell = new MatchCommand(MatchCommandKind.SellItems,
                cards: new[] { new MatchCardSelection(new CardInstanceId(7)), new MatchCardSelection(new CardInstanceId(12)) });
            byte[] sellBytes = MatchWireCodec.WriteCommand(sell, 1, Seats);
            Assert.That(MatchWireCodec.TryReadCommand(sellBytes, Seats, out MatchCommand sellOut, out uint s1), Is.True);
            Assert.That(s1, Is.EqualTo(1));
            Assert.That(sellOut.Kind, Is.EqualTo(MatchCommandKind.SellItems));
            Assert.That(sellOut.Cards.Select(c => c.Card.Value).ToArray(), Is.EqualTo(new ushort[] { 7, 12 }));

            var curse = new MatchCommand(MatchCommandKind.PlayCurse, new CardInstanceId(19), target: Guest);
            byte[] curseBytes = MatchWireCodec.WriteCommand(curse, 2, Seats);
            Assert.That(MatchWireCodec.TryReadCommand(curseBytes, Seats, out MatchCommand curseOut, out uint s2), Is.True);
            Assert.That(s2, Is.EqualTo(2));
            Assert.That(curseOut.Kind, Is.EqualTo(MatchCommandKind.PlayCurse));
            Assert.That(curseOut.Card.Value, Is.EqualTo(19));
            Assert.That(curseOut.Target, Is.EqualTo(Guest));

            var ability = new MatchCommand(MatchCommandKind.UseClassAbility, new CardInstanceId(23), target: Host,
                value: (int)ClassAbilityKind.ThiefBackstab);
            byte[] abilityBytes = MatchWireCodec.WriteCommand(ability, 3, Seats);
            Assert.That(MatchWireCodec.TryReadCommand(abilityBytes, Seats, out MatchCommand abilityOut, out uint s3), Is.True);
            Assert.That(s3, Is.EqualTo(3));
            Assert.That(abilityOut.Kind, Is.EqualTo(MatchCommandKind.UseClassAbility));
            Assert.That(abilityOut.Card.Value, Is.EqualTo(23));
            Assert.That(abilityOut.Target, Is.EqualTo(Host));
            Assert.That(abilityOut.Value, Is.EqualTo((int)ClassAbilityKind.ThiefBackstab));
        }
    }
}
