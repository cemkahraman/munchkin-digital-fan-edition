using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Cards
{
    public sealed class PostCombatWindow8sTests
    {
        private static readonly PlayerId Host = new PlayerId(1);
        private static readonly PlayerId Remote = new PlayerId(2);
        private static readonly PlayerId Third = new PlayerId(3);

        [TestCase(2050, 2090)]
        [TestCase(19950, 20000)]
        public void RttCompensation_SelectsTheEarlierReactionAndLeavesTheOtherCardInHand(int hostMs, int remoteMs)
        {
            var fixture = Create();
            var host = fixture.Give("host", Host);
            var remote = fixture.Give("remote", Remote);
            var arbiter = Arbiter(fixture);
            Assert.That(arbiter.TrySubmit(host.Id, Play(Host), hostMs, 0), Is.EqualTo(PostCombatSubmission.Contending));
            Assert.That(arbiter.TrySubmit(remote.Id, Play(Remote), remoteMs, 120), Is.EqualTo(PostCombatSubmission.Contending));
            Assert.That(arbiter.Advance(hostMs + 150), Is.EqualTo(PostCombatWindowState.PostCombatLockedSingle));
            Assert.That(arbiter.AcceptedCardId, Is.EqualTo(remote.Id));
            Assert.That(remote.Zone, Is.EqualTo(CardZone.Resolving));
            Assert.That(host.Zone, Is.EqualTo(CardZone.InHand));
        }

        [Test]
        public void FlightBuffer_RejectsExactLocalDeadlineAndAcceptsCompensatedArrival()
        {
            var fixture = Create();
            var host = fixture.Give("host", Host);
            var remote = fixture.Give("remote", Remote);
            var arbiter = Arbiter(fixture);
            Assert.That(arbiter.TrySubmit(host.Id, Play(Host), 20000, 0), Is.EqualTo(PostCombatSubmission.TooLate));
            Assert.That(arbiter.GetRemainingMs(20000), Is.Zero);
            Assert.That(arbiter.TrySubmit(remote.Id, Play(Remote), 20040, 120), Is.EqualTo(PostCombatSubmission.Contending));
            Assert.That(arbiter.Advance(20149), Is.EqualTo(PostCombatWindowState.Open));
            Assert.That(arbiter.Advance(20150), Is.EqualTo(PostCombatWindowState.PostCombatLockedSingle));
            Assert.That(arbiter.AcceptedCardId, Is.EqualTo(remote.Id));
        }

        [Test]
        public void EmptyWindow_OnlyResolvesVictoryAtTheEndOfTheBuffer()
        {
            var arbiter = Arbiter(Create());
            Assert.That(arbiter.Advance(20149), Is.EqualTo(PostCombatWindowState.Open));
            Assert.That(arbiter.Advance(20150), Is.EqualTo(PostCombatWindowState.VictoryResolution));
            Assert.That(arbiter.AcceptedCardCount, Is.Zero);
        }

        [Test]
        public void ExactTies_UseTheSeededDrawAndAcceptOnlyOneCard()
        {
            var winners = new System.Collections.Generic.HashSet<PlayerId>();
            for (ulong seed = 1; seed <= 16; seed++)
            {
                var fixture = Create();
                var host = fixture.Give("host", Host);
                var remote = fixture.Give("remote", Remote);
                var arbiter = new PostCombatWindowArbiter(
                    fixture.Deck, new CardPlayLegalityValidator(), new SeededRng(seed), 0);

                arbiter.TrySubmit(host.Id, Play(Host), 2000, 0);
                arbiter.TrySubmit(remote.Id, Play(Remote), 2060, 120);
                arbiter.Advance(2150);
                var expected = new SeededRng(seed).NextInt(2) == 0 ? Host : Remote;
                Assert.That(arbiter.AcceptedCardCount, Is.EqualTo(1));
                Assert.That(arbiter.AcceptedCardId, Is.EqualTo(expected == Host ? host.Id : remote.Id));
                winners.Add(expected);
            }

            Assert.That(winners, Is.EquivalentTo(new[] { Host, Remote }));
        }

        [Test]
        public void WinningSideAndWrongTiming_DoNotSpendTheLock()
        {
            var fixture = Create();
            var host = fixture.Give("host", Host);
            var wrong = fixture.Give("wrong", Remote);
            var remote = fixture.Give("remote", Remote);
            var arbiter = Arbiter(fixture);
            var winning = new CardPlayContext(Host, Host, CardPlayWindow.PostCombatWindow8s, isWinningCombatSide: true);
            Assert.That(arbiter.TrySubmit(host.Id, winning, 100, 0), Is.EqualTo(PostCombatSubmission.IllegalCard));
            Assert.That(arbiter.TrySubmit(wrong.Id, Play(Remote), 200, 0), Is.EqualTo(PostCombatSubmission.IllegalCard));
            Assert.That(arbiter.AcceptedCardCount, Is.Zero);
            Assert.That(arbiter.TrySubmit(remote.Id, Play(Remote), 1100, 0), Is.EqualTo(PostCombatSubmission.Contending));
            Assert.That(arbiter.Advance(1250), Is.EqualTo(PostCombatWindowState.PostCombatLockedSingle));
            Assert.That(arbiter.TrySubmit(host.Id, Play(Host), 1251, 0), Is.EqualTo(PostCombatSubmission.Closed));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CancellingTheAcceptedCurse_LeavesTheLockSpent(bool exile)
        {
            var fixture = Create();
            var curse = fixture.Give("remote", Remote);
            var counter = fixture.Give(exile ? "exile" : "ring", Third);
            var arbiter = Arbiter(fixture);
            Assert.That(arbiter.TrySubmit(curse.Id, Play(Remote), 100, 0), Is.EqualTo(PostCombatSubmission.Contending));
            arbiter.Advance(250);
            var locked = Play(Third, CardPlayWindow.PostCombatLockedSingle);
            if (exile)
                Assert.That(arbiter.TryExile(Resolver(fixture), counter.Id, curse.Id, in locked).Applied, Is.True);
            else
                Assert.That(arbiter.TryCancelAcceptedCurse(counter.Id, in locked), Is.True);

            Assert.That(curse.Zone, Is.EqualTo(exile ? CardZone.ExiledFromMatch : CardZone.InDiscard));
            Assert.That(counter.Zone, Is.EqualTo(CardZone.InDiscard));
            Assert.That(arbiter.AcceptedCardCount, Is.EqualTo(1));
            Assert.That(arbiter.State, Is.EqualTo(PostCombatWindowState.VictoryResolution));
        }

        [TestCase(CardPlayWindow.ActiveCombatFifo, 0)]
        [TestCase(CardPlayWindow.EscapeRollWindow, 10000)]
        public void ExilingACombatMonster_SuppressesLootAndResetsEscapeWhenApplicable(CardPlayWindow window, int resetMs)
        {
            var fixture = Create();
            var monster = fixture.Give("monster", Host);
            Assert.That(fixture.Deck.TryMove(monster.Id, CardZone.InCombat, null), Is.True);
            var counter = fixture.Give("exile", Remote);
            var result = Resolver(fixture).TryResolve(counter.Id, monster.Id, Play(Remote, window));
            Assert.That(result.Applied, Is.True);
            Assert.That(result.SuppressesLootTheRoom, Is.True);
            Assert.That(result.NextTurnPhase, Is.EqualTo(TurnPhase.PostActionAndTradeGate));
            Assert.That(result.EscapeWindowResetMs, Is.EqualTo(resetMs));
            Assert.That(fixture.Deck.TryMove(monster.Id, CardZone.InHand, Host), Is.False);
        }

        [Test]
        public void ExilingDivineIntervention_PreventsItFromResolving()
        {
            var fixture = Create();
            var divine = fixture.Give("divine", Host);
            Assert.That(fixture.Deck.TryMove(divine.Id, CardZone.Resolving, Host), Is.True);
            var counter = fixture.Give("exile", Remote);
            var resolver = Resolver(fixture);
            var dead = new CardPlayContext(Remote, Host, CardPlayWindow.NormalTurnFifo, isDead: true);
            Assert.That(resolver.TryResolve(counter.Id, divine.Id, in dead).Applied, Is.False);
            Assert.That(divine.Zone, Is.EqualTo(CardZone.Resolving));
            Assert.That(resolver.TryResolve(counter.Id, divine.Id, Play(Remote, CardPlayWindow.NormalTurnFifo)).Applied, Is.True);
            Assert.That(divine.Zone, Is.EqualTo(CardZone.ExiledFromMatch));
        }

        private static CardPlayContext Play(PlayerId actor, CardPlayWindow window = CardPlayWindow.PostCombatWindow8s) =>
            new CardPlayContext(actor, Host, window);

        private static PostCombatWindowArbiter Arbiter(CardRulesTestDeck fixture) =>
            new PostCombatWindowArbiter(fixture.Deck, new CardPlayLegalityValidator(), new SeededRng(17), 0);

        private static ExileCancelResolver Resolver(CardRulesTestDeck fixture) =>
            new ExileCancelResolver(fixture.Deck, new CardPlayLegalityValidator());

        private static CardRulesTestDeck Create() => new CardRulesTestDeck(
            Define("host", CardCategory.Curse, CardTimingWindow.PostCombatWindow),
            Define("remote", CardCategory.Curse, CardTimingWindow.PostCombatWindow),
            Define("wrong", CardCategory.Curse, CardTimingWindow.Anytime),
            Define("ring", CardCategory.Special, CardTimingWindow.AnytimeCurseCancel),
            Define("exile", CardCategory.Special, CardTimingWindow.AnytimeExileCancel),
            Define("monster", CardCategory.Monster, CardTimingWindow.AnyCombat),
            Define("divine", CardCategory.Special, CardTimingWindow.ImmediateOnDraw, "divine_intervention"));

        private static CardDefinition Define(string id, CardCategory category, CardTimingWindow timing, string handler = null) =>
            new CardDefinition(id, "base_game", CardDeckType.Treasure, category, timingWindow: timing, specialHandlerId: handler);
    }
}
