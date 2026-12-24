using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Contracts;
using Munchkin.Presentation.Tabletop;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
namespace Munchkin.Tests.PlayMode.Networking
{
    public sealed class Package567ViewTests
    {
        private sealed class Commands : IMatchCommandGateway, ILocalizationService
        {
            public MatchCommand Last;
            public bool TrySend(MatchCommand command) { Last = command; return true; }
            public string Get(string key) => key;
        }
        [UnityTest]
        public IEnumerator BallotVisibilityAndHelperEscapeButtonsFollowLiveAuthority()
        {
            var obj = new GameObject("P567 state UI");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            try
            {
                var doc = obj.AddComponent<UIDocument>(); doc.panelSettings = panel;
                yield return null;
                var root = doc.rootVisualElement;
                var commands = new Commands();
                var a = new PlayerId(1); var b = new PlayerId(2); var c = new PlayerId(3);
                var wizard = new CardDefinition("wizard", "base_game", CardDeckType.Door, CardCategory.Class,
                    titleTr: "Wizard", specialHandlerId: "class_wizard");
                var cost = new CardDefinition("cost", "base_game", CardDeckType.Door, CardCategory.Curse, titleTr: "Cost");
                var monster = new CardDefinition("monster", "base_game", CardDeckType.Door, CardCategory.Monster,
                    titleTr: "Monster", monsterData: new CardMonsterData(12, 2, 1, 0, false, null, null, false, default));
                var defs = new Dictionary<string, CardDefinition> { [wizard.CardId] = wizard, [cost.CardId] = cost, [monster.CardId] = monster };
                var cards = new[] {
                    new VisibleCard(new CardInstanceId(1), "wizard", b, CardZone.Equipped, CardDeckType.Door),
                    new VisibleCard(new CardInstanceId(2), "cost", b, CardZone.InHand, CardDeckType.Door),
                    new VisibleCard(new CardInstanceId(3), "monster", null, CardZone.InCombat, CardDeckType.Door) };
                using var view = new TabletopView(root, Resources.Load<VisualTreeAsset>("Tabletop"), commands,
                    commands, new DomainEventBus(), card => defs[card.CardId], () => { });
                void Render(bool ballot, PlayerId escaping, int index)
                {
                    var seats = new[] {
                        new ClientSeatState(a, "A", false, 1, true, 3, 0, false, 0),
                        new ClientSeatState(b, "B", false, 1, true, 3, 0, false, 0),
                        new ClientSeatState(c, "C", false, 1, true, 3, 0, false, ballot ? 0 : 1, hasTakeoverVote: ballot) };
                    var projection = new ClientViewState(b, cards, new Dictionary<PlayerId, int> { [a] = 0, [b] = 1, [c] = 0 }, Array.Empty<VisibleCard>());
                    var combat = new CombatState(1, a, cards[2].Id, CombatStage.EscapeWindow, 1, 12, false, 0, 2, 1, 2,
                        helper: b, escapingPlayer: escaping, escapeMonster: cards[2].Id, escapeIndex: index, escapeCount: 2,
                        escapeMonsterTitle: "Monster");
                    view.Render(new ClientMatchState(projection, seats, TurnPhase.CombatSubflow, a, 1, 0, 10000, combat: combat));
                }
                Render(false, a, 0);
                Assert.That(root.Q<Button>("vote-bot-3"), Is.Null);
                Assert.That(root.Q<Button>("ability-wizard-flight"), Is.Null);
                Render(true, b, 1);
                Assert.That(root.Q<Button>("ability-wizard-flight"), Is.Not.Null);
                var vote = root.Q<Button>("vote-bot-3"); Assert.That(vote, Is.Not.Null);
                using var evt = NavigationSubmitEvent.GetPooled(); evt.target = vote; vote.SendEvent(evt);
                Assert.That(commands.Last.Kind, Is.EqualTo(MatchCommandKind.VoteForBot));
                Assert.That(commands.Last.Target, Is.EqualTo(c));
                Assert.That(root.Q<Button>("vote-wait-3"), Is.Not.Null);
            }
            finally { UnityEngine.Object.Destroy(obj); UnityEngine.Object.Destroy(panel); }
            yield return null;
        }
    }
}
