using System;
using System.Linq;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Feature.Combat
{
    /// <summary>The first supported monster effects use catalog handlers, never translated prose.</summary>
    public static class SingleMonsterRules
    {
        public const string LoseLevel = "bad_stuff_lose_one_level";
        public const string LoseFootwear = "bad_stuff_lose_footwear_or_level";

        public static bool Supports(CardDefinition monster) => monster?.MonsterData != null;

        public static bool SupportsAutomaticEquipment(CardDefinition equipment) => equipment != null;

        public static bool Escapes(int die, int modifier)
        {
            if (die < 1 || die > 6)
                throw new ArgumentOutOfRangeException(nameof(die));
            return die + modifier >= 5;
        }
    }
}
