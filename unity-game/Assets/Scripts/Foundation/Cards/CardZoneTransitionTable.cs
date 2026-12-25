using Munchkin.Foundation.Contracts;

namespace Munchkin.Foundation.Cards
{
    /// <summary>The supported source and destination pairs for ordinary card movement.</summary>
    public static class CardZoneTransitionTable
    {
        /// <summary>Checks a zone pair before ownership, phase and card-type checks are applied.</summary>
        public static bool Allows(CardZone source, CardZone destination)
        {
            switch (source)
            {
                case CardZone.InDeck:
                    return destination is CardZone.InHand or CardZone.RevealedOnTable;
                case CardZone.InHand:
                    return destination is CardZone.Equipped or CardZone.InBackpack or CardZone.Resolving
                        or CardZone.InCombat or CardZone.InHand or CardZone.InDiscard or CardZone.RevealedOnTable;
                case CardZone.RevealedOnTable:
                    return destination is CardZone.InCombat or CardZone.Resolving or CardZone.Equipped
                        or CardZone.InHand or CardZone.InDiscard or CardZone.ExiledFromMatch;
                case CardZone.Equipped:
                    return destination is CardZone.InBackpack or CardZone.InHand or CardZone.InDiscard
                        or CardZone.ExiledFromMatch or CardZone.RevealedOnTable;
                case CardZone.InBackpack:
                    return destination is CardZone.Equipped or CardZone.InHand or CardZone.InBackpack
                        or CardZone.InDiscard or CardZone.ExiledFromMatch or CardZone.RevealedOnTable;
                case CardZone.InCombat:
                    return destination is CardZone.InDiscard or CardZone.Equipped or CardZone.ExiledFromMatch;
                case CardZone.Resolving:
                    return destination is CardZone.InDiscard or CardZone.Equipped or CardZone.InCombat
                        or CardZone.ExiledFromMatch;
                case CardZone.InDiscard:
                    return destination is CardZone.InDeck or CardZone.InHand or CardZone.Equipped
                        or CardZone.RevealedOnTable or CardZone.InCombat;
                default:
                    return false;
            }
        }
    }
}
