using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Cards
{
    public sealed class CardTimingAndWindowTests
    {
        private static readonly PlayerId Active = new PlayerId(1);
        private static readonly PlayerId Other = new PlayerId(2);
        private static readonly PlayerId Third = new PlayerId(3);

        [Test]
        public void CombatFifo_AppliesPotionButSuppressesTheCurseCancelledByWishingRing()
        {
            var fixture = new CardRulesTestDeck(
                Define("potion", CardCategory.OneShot, CardTimingWindow.AnyCombat, 5),
                Define("curse", CardCategory.Curse, CardTimingWindow.Anytime),
                Define("ring", CardCategory.OneShot, CardTimingWindow.AnytimeCurseCancel),
                Define("another", CardCategory.OneShot, CardTimingWindow.AnyCombat, 2));
            var effects = new List<CardEffectRequestedEvent>();
            fixture.Events.Subscribe((in CardEffectRequestedEvent effect) => effects.Add(effect));
            var queue = new CardResolutionQueue(fixture.Deck, new CardPlayLegalityValidator(), fixture.Events);
            var potion = fixture.Give("potion", Active);
            var curse = fixture.Give("curse", Other);
            var ring = fixture.Give("ring", Third);
            var another = fixture.Give("another", Active);
            Assert.That(queue.TryEnqueue(potion.Id, Combat(Active)), Is.EqualTo(CardPlayRejection.None));
            Assert.That(queue.TryEnqueue(curse.Id, Combat(Other)), Is.EqualTo(CardPlayRejection.None));
            Assert.That(queue.TryEnqueue(ring.Id, Combat(Third), curse.Id), Is.EqualTo(CardPlayRejection.None));
            Assert.That(queue.TryEnqueue(another.Id, Combat(Active)), Is.EqualTo(CardPlayRejection.None));

            queue.ResolveAll(System.Array.Empty<CardResolutionPlayer>());

            Assert.That(effects.Select(effect => effect.CardId), Is.EqualTo(new[] { potion.Id, another.Id }));
            Assert.That(effects.Sum(effect => effect.Definition.Bonus.BaseBonus), Is.EqualTo(7));
            Assert.That(curse.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(ring.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(queue.PendingCount, Is.Zero);
        }

        [TestCase(CardTimingWindow.Anytime, CardPlayWindow.NormalTurnFifo, false, CardPlayRejection.None)]
        [TestCase(CardTimingWindow.ImmediateOnDraw, CardPlayWindow.NormalTurnFifo, true, CardPlayRejection.WrongWindow)]
        [TestCase(CardTimingWindow.ImmediateOnDrawOrOwnTurn, CardPlayWindow.NormalTurnFifo, true, CardPlayRejection.None)]
        [TestCase(CardTimingWindow.ImmediateOnDrawOrOwnTurn, CardPlayWindow.NormalTurnFifo, false, CardPlayRejection.WrongWindow)]
        [TestCase(CardTimingWindow.ImmediateOnDrawOrOwnTurn, CardPlayWindow.ActiveCombatFifo, true, CardPlayRejection.WrongWindow)]
        [TestCase(CardTimingWindow.OwnTurn, CardPlayWindow.NormalTurnFifo, true, CardPlayRejection.None)]
        [TestCase(CardTimingWindow.AfterEscapeRoll, CardPlayWindow.EscapeRollWindow, false, CardPlayRejection.None)]
        [TestCase(CardTimingWindow.PostCombatWindow, CardPlayWindow.PostCombatLockedSingle, false, CardPlayRejection.WrongWindow)]
        [TestCase(CardTimingWindow.AnytimeCurseCancel, CardPlayWindow.EscapeRollWindow, false, CardPlayRejection.None)]
        [TestCase(CardTimingWindow.AnytimeExileCancel, CardPlayWindow.PostCombatLockedSingle, false, CardPlayRejection.None)]
        public void Validate_AppliesDeclaredTimingWindow(
            CardTimingWindow timing, CardPlayWindow window, bool ownTurn, CardPlayRejection expected)
        {
            var card = new CardInstance(new CardInstanceId(1), Define("card", CardCategory.Special, timing), CardZone.InHand, Other);
            Assert.That(new CardPlayLegalityValidator().Validate(card,
                new CardPlayContext(Other, ownTurn ? Other : Active, window)), Is.EqualTo(expected));
        }

        [TestCase(CardTimingWindow.Anytime)]
        [TestCase(CardTimingWindow.AnyCombat)]
        [TestCase(CardTimingWindow.PostCombatWindow)]
        [TestCase(CardTimingWindow.AnytimeCurseCancel)]
        [TestCase(CardTimingWindow.AnytimeExileCancel)]
        [TestCase(CardTimingWindow.AfterEscapeRoll)]
        public void DeadPlayer_CannotQueueAndKeepsCardInHand(CardTimingWindow timing)
        {
            var fixture = new CardRulesTestDeck(Define("card", CardCategory.Special, timing));
            var card = fixture.Give("card", Other);
            var queue = new CardResolutionQueue(fixture.Deck, new CardPlayLegalityValidator(), fixture.Events);
            Assert.That(queue.TryEnqueue(card.Id, new CardPlayContext(Other, Active, CardPlayWindow.ActiveCombatFifo,
                isDead: true)), Is.EqualTo(CardPlayRejection.DeadPlayer));
            Assert.That(queue.PendingCount, Is.Zero);
            Assert.That(card.Zone, Is.EqualTo(CardZone.InHand));
        }

        [Test]
        public void CombatSetup_MovesHandMonsterAndEnhancerToCombat()
        {
            var fixture = new CardRulesTestDeck(
                Define("monster", CardCategory.Monster, CardTimingWindow.ImmediateOnDraw),
                Define("enhancer", CardCategory.Enhancer, CardTimingWindow.AnyCombat));
            var monster = fixture.Give("monster", Active);
            var enhancer = fixture.Give("enhancer", Active);
            var queue = new CardResolutionQueue(fixture.Deck, new CardPlayLegalityValidator(), fixture.Events);
            Assert.That(queue.TryEnqueue(monster.Id, new CardPlayContext(Active, Active, CardPlayWindow.NormalTurnFifo,
                mayPlayMonsterFromHand: true)), Is.EqualTo(CardPlayRejection.None));
            Assert.That(queue.TryEnqueue(enhancer.Id, Combat(Active), monster.Id), Is.EqualTo(CardPlayRejection.None));
            queue.ResolveAll(System.Array.Empty<CardResolutionPlayer>());
            Assert.That(monster.Zone, Is.EqualTo(CardZone.InCombat));
            Assert.That(enhancer.Zone, Is.EqualTo(CardZone.InCombat));
        }

        [Test]
        public void WinningLevel_RejectsOrdinaryCardAndRequestsDivineInterventionForBothClerics()
        {
            var bus = new DomainEventBus();
            var deck = new CardDeckEngine(17, new[]
            {
                Define("level", CardCategory.GoUpLevel, CardTimingWindow.OwnTurn),
                new CardDefinition("divine", "base_game", CardDeckType.Door, CardCategory.Special,
                    timingWindow: CardTimingWindow.ImmediateOnDraw, specialHandlerId: "divine_intervention")
            }, bus);
            var gains = new List<CardLevelIncreaseRequestedEvent>();
            bus.Subscribe((in CardLevelIncreaseRequestedEvent gain) => gains.Add(gain));
            var queue = new CardResolutionQueue(deck, new CardPlayLegalityValidator(), bus);
            var normal = deck.Draw(CardDeckType.Treasure, Active, 1).Single();
            Assert.That(queue.TryEnqueue(normal.Id, new CardPlayContext(Active, Active, CardPlayWindow.NormalTurnFifo,
                actorLevel: 9)), Is.EqualTo(CardPlayRejection.WinningLevel));
            Assert.That(normal.Zone, Is.EqualTo(CardZone.InHand));
            Assert.That(deck.TryRevealDoor(out CardInstance divine), Is.True);
            Assert.That(queue.TryEnqueue(divine.Id, new CardPlayContext(Active, Active, CardPlayWindow.NormalTurnFifo,
                actorLevel: 9, isAutomaticDoorDraw: true)), Is.EqualTo(CardPlayRejection.None));
            var cleric = new OrdinalStringSet(new[] { "cleric" });
            queue.ResolveAll(new[]
            {
                new CardResolutionPlayer(Active, cleric), new CardResolutionPlayer(Other, cleric),
                new CardResolutionPlayer(Third, new OrdinalStringSet(new[] { "Cleric" }))
            });
            Assert.That(gains.Select(gain => gain.PlayerId), Is.EqualTo(new[] { Active, Other }));
            Assert.That(gains.All(gain => gain.CanGrantWinningLevel), Is.True);
        }

        private static CardPlayContext Combat(PlayerId actor) => new CardPlayContext(actor, Active, CardPlayWindow.ActiveCombatFifo);

        private static CardDefinition Define(string id, CardCategory category, CardTimingWindow timing, int bonus = 0) =>
            new CardDefinition(id, "base_game", CardDeckType.Treasure, category, timingWindow: timing, bonus: new CardBonus(bonus));
    }

    internal sealed class CardRulesTestDeck
    {
        private static readonly PlayerId Staging = new PlayerId(100);

        public CardRulesTestDeck(params CardDefinition[] definitions)
        {
            Events = new DomainEventBus();
            Deck = new CardDeckEngine(17, definitions, Events);
            foreach (CardDeckType type in new[] { CardDeckType.Door, CardDeckType.Treasure })
                Deck.Draw(type, Staging, Deck.DeckCount(type));
        }

        public DomainEventBus Events { get; }
        public CardDeckEngine Deck { get; }

        public CardInstance Give(string name, PlayerId owner)
        {
            CardInstance card = Deck.Cards.Single(item => item.Definition.CardId == name);
            Assert.That(Deck.TryMove(card.Id, CardZone.InHand, owner), Is.True);
            return card;
        }
    }
}
