using System;
using System.Collections.Generic;
using System.Linq;
using Munchkin.Foundation.Cards;
using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Character
{
    /// <summary>Conditions supplied by the authoritative match for a voluntary action.</summary>
    public readonly struct CharacterActionContext
    {
        /// <summary>Captures the active seat, phase and player's eligibility.</summary>
        public CharacterActionContext(PlayerId activePlayer, TurnPhase phase, bool isAlive = true, bool inCombat = false)
        {
            ActivePlayer = activePlayer;
            Phase = phase;
            IsAlive = isAlive;
            InCombat = inCombat || phase == TurnPhase.CombatSubflow;
        }

        public PlayerId ActivePlayer { get; }
        public TurnPhase Phase { get; }
        public bool IsAlive { get; }
        public bool InCombat { get; }

        /// <summary>Checks all non-combat active-turn phases where voluntary actions are allowed.</summary>
        public bool AllowsVoluntaryAction(PlayerId actor) =>
            IsAlive && !InCombat && (Phase == TurnPhase.CharacterPreparation ||
                (ActivePlayer == actor && Phase is TurnPhase.StartOfTurnPrep or TurnPhase.KickOpenTheDoor
                    or TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.PostActionAndTradeGate));

        /// <summary>Checks whether voluntary identity card play (Race/Class/Half-Breed/Super Munchkin) is allowed, including during Charity.</summary>
        public bool AllowsIdentityPlay(PlayerId actor) =>
            AllowsVoluntaryAction(actor) || (IsAlive && !InCombat && ActivePlayer == actor && Phase == TurnPhase.Charity);
    }

    /// <summary>Server-side identity derived from the physical cards equipped by a player.</summary>
    public sealed class CharacterState
    {
        internal const string HalfBreed = "half_breed";
        internal const string SuperMunchkin = "super_munchkin";
        internal const string FakeBeard = "fake_beard_dwarf_weapons_and_monsters";
        private const int GenderCursePenalty = -5;
        private CardDeckEngine _deck;

        /// <summary>Creates a level-one character with their lobby gender.</summary>
        public CharacterState(PlayerId id, string gender, CardDeckEngine deck = null)
        {
            if (gender != "female" && gender != "male")
                throw new ArgumentException("Expected a selected lobby gender.", nameof(gender));

            Id = id;
            Gender = gender;
            _deck = deck;
        }

        public PlayerId Id { get; }
        public string Gender { get; private set; }
        public int Level { get; private set; } = 1;
        public int PendingCombatPenalty { get; private set; }
        public int ActiveCombatPenalty { get; private set; }
        public OrdinalStringSet Races => ReadIdentity(CardCategory.Race);
        public OrdinalStringSet Classes => ReadIdentity(CardCategory.Class);
        public bool HasHalfBreed => HasEquippedHandler(HalfBreed);
        public bool HasSuperMunchkin => HasEquippedHandler(SuperMunchkin);
        public bool IsDwarf => Races.Contains("dwarf");
        public bool IsElf => Races.Contains("elf");
        public bool IsCleric => Classes.Contains("cleric");
        public bool CountsAsDwarfForMonsters => IsDwarf || HasEquippedHandler(FakeBeard);
        public int HandLimit => IsDwarf ? 6 : 5;
        public bool NeedsRaceChoice => Races.Count > 1 && !HasHalfBreed;
        public bool NeedsClassChoice => Classes.Count > 1 && !HasSuperMunchkin;
        public CardBonusIdentity BonusIdentity
        {
            get
            {
                var races = Races;
                var classes = Classes;
                return new CardBonusIdentity(races, classes, Gender, HasEquippedHandler(FakeBeard),
                    ignoresForbiddenRaces: HasHalfBreed && races.Count == 1,
                    ignoresForbiddenClasses: HasSuperMunchkin && classes.Count == 1);
            }
        }

        /// <summary>Applies a level already resolved by the turn and victory rules.</summary>
        public void SetResolvedLevel(int level)
        {
            if (level < 1 || level > 10)
                throw new ArgumentOutOfRangeException(nameof(level));

            Level = level;
        }

        /// <summary>Changes gender and records the curse penalty for the appropriate combat.</summary>
        public void FlipGender(bool inCombat)
        {
            Gender = Gender == "female" ? "male" : "female";
            if (inCombat)
                ActiveCombatPenalty = GenderCursePenalty;
            else
                PendingCombatPenalty = GenderCursePenalty;
        }

        /// <summary>Applies the pending penalty to the next combat.</summary>
        public void EnterCombat()
        {
            ActiveCombatPenalty = PendingCombatPenalty;
            PendingCombatPenalty = 0;
        }

        /// <summary>Clears the penalty applied to the resolved combat.</summary>
        public void CleanupCombat() => ActiveCombatPenalty = 0;

        public bool TryClearGenderPenalty()
        {
            bool changed = PendingCombatPenalty != 0 || ActiveCombatPenalty != 0;
            PendingCombatPenalty = 0;
            ActiveCombatPenalty = 0;
            return changed;
        }

        public void RestorePenalty(int pending)
        {
            if (pending != 0 && pending != GenderCursePenalty)
                throw new ArgumentOutOfRangeException(nameof(pending));
            PendingCombatPenalty = pending;
            ActiveCombatPenalty = 0;
        }

        /// <summary>Whether normal race disadvantages can apply to this character.</summary>
        public bool HasMonsterRaceDisadvantages => !HasHalfBreed || Races.Count != 1;

        /// <summary>Checks the voluntary Elf assistance restriction.</summary>
        public bool CanOfferHelp(int activeMonsters) => !IsElf || activeMonsters < 10 - Level;

        internal void Bind(CardDeckEngine deck)
        {
            if (_deck != null && !ReferenceEquals(_deck, deck))
                throw new InvalidOperationException("The character already belongs to another deck.");

            _deck = deck;
        }

        internal IEnumerable<CardInstance> Equipped() => _deck == null
            ? Enumerable.Empty<CardInstance>()
            : _deck.Cards.Where(card => card.OwnerId == Id && card.Zone == CardZone.Equipped);

        internal static string IdentityKey(CardDefinition definition, CardCategory category)
        {
            string prefix = category == CardCategory.Race ? "race_" : "class_";
            string handler = definition.SpecialHandlerId;
            return definition.Category == category && handler != null &&
                handler.Length > prefix.Length && handler.StartsWith(prefix, StringComparison.Ordinal)
                ? handler.Substring(prefix.Length)
                : null;
        }

        private OrdinalStringSet ReadIdentity(CardCategory category) => new OrdinalStringSet(
            Equipped().Select(card => IdentityKey(card.Definition, category)).Where(key => key != null));

        private bool HasEquippedHandler(string handler) =>
            Equipped().Any(card => card.Definition.SpecialHandlerId == handler);
    }
}
