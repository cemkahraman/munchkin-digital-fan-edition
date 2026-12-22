using System;
using NUnit.Framework;

namespace Munchkin.Tests.EditMode
{
    public sealed class EnvironmentSmokeTests
    {
        [Test]
        public void OrdinalStringComparison_TreatsAsciiCaseDeterministically()
        {
            // Arrange
            const string cardIdLower = "item_viking_helmet";
            const string cardIdUpper = "ITEM_VIKING_HELMET";

            // Act
            bool exactMatch = StringComparer.Ordinal.Equals(cardIdLower, "item_viking_helmet");
            bool caseDiffers = StringComparer.Ordinal.Equals(cardIdLower, cardIdUpper);

            // Assert
            Assert.That(exactMatch, Is.True);
            Assert.That(caseDiffers, Is.False);
        }
    }
}
