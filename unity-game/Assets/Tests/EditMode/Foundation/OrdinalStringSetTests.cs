using Munchkin.Foundation.Contracts;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode.Foundation
{
    public sealed class OrdinalStringSetTests
    {
        [Test]
        public void Contains_DistinguishesTurkishICodePointsAndDeduplicatesExactValues()
        {
            string[] input = { "I", "ı", "İ", "I" };
            var values = new OrdinalStringSet(input);
            input[0] = "modified";

            Assert.That(values.Count, Is.EqualTo(3));
            Assert.That(values.Contains("I"), Is.True);
            Assert.That(values.Contains("ı"), Is.True);
            Assert.That(values.Contains("İ"), Is.True);
            Assert.That(values.Contains("i"), Is.False);
            Assert.That(values.Contains("modified"), Is.False);
        }

        [Test]
        public void EffectValue_PreservesEachPayloadKindAndSnapshotsStringLists()
        {
            EffectValue none = default;
            EffectValue integer = EffectValue.FromInt(long.MaxValue);
            EffectValue floatingPoint = EffectValue.FromDouble(1.25);
            EffectValue boolean = EffectValue.FromBool(true);
            EffectValue text = EffectValue.FromString("İ");
            string[] input = { "a", "b" };
            EffectValue list = EffectValue.FromStringList(input);
            EffectValue json = EffectValue.FromRawJson("{\"amount\":2}");
            input[0] = "modified";

            Assert.That(none.Kind, Is.EqualTo(EffectValueKind.None));
            Assert.That(integer.Kind, Is.EqualTo(EffectValueKind.Int));
            Assert.That(integer.IntValue, Is.EqualTo(long.MaxValue));
            Assert.That(floatingPoint.Kind, Is.EqualTo(EffectValueKind.Double));
            Assert.That(floatingPoint.DoubleValue, Is.EqualTo(1.25));
            Assert.That(boolean.Kind, Is.EqualTo(EffectValueKind.Bool));
            Assert.That(boolean.BoolValue, Is.True);
            Assert.That(text.Kind, Is.EqualTo(EffectValueKind.String));
            Assert.That(text.StringValue, Is.EqualTo("İ"));
            Assert.That(list.Kind, Is.EqualTo(EffectValueKind.StringList));
            Assert.That(list.StringListValue, Is.EqualTo(new[] { "a", "b" }));
            Assert.That(json.Kind, Is.EqualTo(EffectValueKind.RawJson));
            Assert.That(json.StringValue, Is.EqualTo("{\"amount\":2}"));
        }

        [Test]
        public void CardChangeEvent_ReportsBothOwnersAndZones()
        {
            var bus = new DomainEventBus();
            CardOwnershipOrZoneChangedEvent received = default;
            bus.Subscribe((in CardOwnershipOrZoneChangedEvent change) => received = change);

            bus.Publish(new CardOwnershipOrZoneChangedEvent(
                new CardInstanceId(17),
                new PlayerId(1),
                new PlayerId(2),
                CardZone.Equipped,
                CardZone.InHand,
                CardZoneChangeReason.Stolen));

            Assert.That(received.CardId, Is.EqualTo(new CardInstanceId(17)));
            Assert.That(received.PreviousOwnerId, Is.EqualTo(new PlayerId(1)));
            Assert.That(received.NewOwnerId, Is.EqualTo(new PlayerId(2)));
            Assert.That(received.PreviousZone, Is.EqualTo(CardZone.Equipped));
            Assert.That(received.NewZone, Is.EqualTo(CardZone.InHand));
            Assert.That(received.Reason, Is.EqualTo(CardZoneChangeReason.Stolen));
        }
    }
}
