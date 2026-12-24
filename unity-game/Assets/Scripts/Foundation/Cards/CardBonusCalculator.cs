using System;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Cards
{
    /// <summary>The carrier's real identity and the limited Fake Beard equipment permission.</summary>
    public readonly struct CardBonusIdentity
    {
        public CardBonusIdentity(OrdinalStringSet races, OrdinalStringSet classes, string gender,
            bool hasFakeBeard = false, bool ignoresForbiddenRaces = false, bool ignoresForbiddenClasses = false)
        {
            Races = races;
            Classes = classes;
            Gender = gender;
            HasFakeBeard = hasFakeBeard;
            IgnoresForbiddenRaces = ignoresForbiddenRaces;
            IgnoresForbiddenClasses = ignoresForbiddenClasses;
        }

        public OrdinalStringSet Races { get; }
        public OrdinalStringSet Classes { get; }
        public string Gender { get; }
        public bool HasFakeBeard { get; }
        public bool IgnoresForbiddenRaces { get; }
        public bool IgnoresForbiddenClasses { get; }
    }

    /// <summary>Evaluates the catalog-driven effective card bonus.</summary>
    public static class CardBonusCalculator
    {
        /// <summary>Combines active conditional and attached bonuses after checking restrictions and curses.</summary>
        public static int Calculate(CardDefinition definition, in CardBonusIdentity identity,
            bool ignoreRestrictions = false, bool hasCursedThingy = false, int attachedEnhancerBonus = 0,
            DayOfWeek? serverDay = null)
        {
            if (definition == null)
                throw new ArgumentNullException(nameof(definition));
            if (hasCursedThingy || (!ignoreRestrictions && !RestrictionsMet(definition, in identity)))
                return 0;

            CardBonus bonus = definition.Bonus;
            bool useMax = bonus.CombineMode == BonusCombineMode.Max;
            int sum = 0;
            int max = int.MinValue;
            bool matched = false;
            for (int index = 0; index < bonus.ConditionalBonuses.Count; index++)
            {
                CardConditionalBonus condition = bonus.ConditionalBonuses[index];
                if (!ConditionMet(condition, in identity, serverDay))
                    continue;
                if (useMax)
                    max = Math.Max(max, condition.Delta);
                else
                    sum += condition.Delta;
                matched = true;
            }

            return bonus.BaseBonus + (useMax && matched ? max : sum) + attachedEnhancerBonus;
        }

        /// <summary>Checks equipped-item restrictions with the current character identity.</summary>
        public static bool RestrictionsMet(CardDefinition definition, in CardBonusIdentity identity)
        {
            CardRestrictions restrictions = definition.Restrictions;
            bool isHuman = identity.Races == null || identity.Races.Count == 0 || identity.IgnoresForbiddenRaces;
            bool beardAllowsDwarfWeapon = identity.HasFakeBeard && IsWeapon(definition) &&
                restrictions.AllowedRaces.Contains("dwarf");
            return (restrictions.RequiredGender == null || Equal(restrictions.RequiredGender, identity.Gender)) &&
                (restrictions.AllowedClasses.Count == 0 || Overlaps(restrictions.AllowedClasses, identity.Classes)) &&
                (identity.IgnoresForbiddenClasses || !Overlaps(restrictions.ForbiddenClasses, identity.Classes)) &&
                (restrictions.AllowedRaces.Count == 0 || beardAllowsDwarfWeapon ||
                    (isHuman && restrictions.AllowedRaces.Contains("human")) ||
                    Overlaps(restrictions.AllowedRaces, identity.Races)) &&
                (identity.IgnoresForbiddenRaces ||
                    (!(isHuman && restrictions.ForbiddenRaces.Contains("human")) &&
                     !Overlaps(restrictions.ForbiddenRaces, identity.Races)));
        }

        private static bool ConditionMet(CardConditionalBonus condition, in CardBonusIdentity identity, DayOfWeek? serverDay)
        {
            switch (condition.ConditionType)
            {
                case "race":
                    return (Equal(condition.ConditionValue, "human") &&
                            (identity.Races == null || identity.Races.Count == 0 || identity.IgnoresForbiddenRaces)) ||
                        identity.Races?.Contains(condition.ConditionValue) == true;
                case "class": return identity.Classes?.Contains(condition.ConditionValue) == true;
                case "gender": return Equal(condition.ConditionValue, identity.Gender);
                case "server_day_of_week": return serverDay.HasValue && Equal(condition.ConditionValue, DayKey(serverDay.Value));
                default: return false;
            }
        }

        private static string DayKey(DayOfWeek day) => day switch
        {
            DayOfWeek.Sunday => "sunday",
            DayOfWeek.Monday => "monday",
            DayOfWeek.Tuesday => "tuesday",
            DayOfWeek.Wednesday => "wednesday",
            DayOfWeek.Thursday => "thursday",
            DayOfWeek.Friday => "friday",
            DayOfWeek.Saturday => "saturday",
            _ => null
        };

        private static bool IsWeapon(CardDefinition definition) => definition.Category == CardCategory.Equipment &&
            (definition.Slot == CardSlot.Hand0 || definition.Slot == CardSlot.Hand1 || definition.Slot == CardSlot.Hand2);

        private static bool Overlaps(OrdinalStringSet restriction, OrdinalStringSet identity)
        {
            foreach (string value in restriction)
            {
                if (identity?.Contains(value) == true)
                    return true;
            }
            return false;
        }

        private static bool Equal(string first, string second) => string.Equals(first, second, StringComparison.Ordinal);
    }
}
