using System;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;
using Munchkin.Foundation.Data;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Match
{
    public sealed class ServerClockAuthorityTests
    {
        [Test]
        public void CardCalendarChecks_UseInjectedServerUtcDay()
        {
            var clock = new FixedCalendar { UtcNow = new DateTime(2026, 12, 19, 23, 59, 59, DateTimeKind.Utc) };
            var server = LobbySessionStateTests.CreateServer(clock);
            var loader = new CardCatalogLoader(new CatalogFileProvider(UnityEngine.Application.streamingAssetsPath));
            var catalog = loader.LoadAndValidate(new[] { "base_game", "unnatural_axe" }, true);
            var monster = catalog.CardsById["db_monster_the_gm_made_up_himself"];
            var identity = new CardBonusIdentity(null, null, "male");
            Assert.That(server.CalculateCardBonus(monster, in identity), Is.EqualTo(-2));
            clock.UtcNow = clock.UtcNow.AddSeconds(1);
            Assert.That(server.CalculateCardBonus(monster, in identity), Is.Zero);
        }

        private sealed class FixedCalendar : IServerClock
        {
            public DateTime UtcNow { get; set; }
        }
    }
}
