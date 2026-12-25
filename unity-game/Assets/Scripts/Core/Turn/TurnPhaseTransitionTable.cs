using Munchkin.Foundation.Contracts;

namespace Munchkin.Core.Turn
{
    /// <summary>Lists ordinary legal phase edges. Commands enforce each edge's conditions.</summary>
    internal static class TurnPhaseTransitionTable
    {
        internal static bool Allows(TurnPhase current, TurnPhase next) => current switch
        {
            TurnPhase.MatchInit => next is TurnPhase.CharacterPreparation or TurnPhase.StartOfTurnPrep,
            TurnPhase.CharacterPreparation => next == TurnPhase.StartOfTurnPrep,
            TurnPhase.StartOfTurnPrep => next == TurnPhase.KickOpenTheDoor,
            TurnPhase.KickOpenTheDoor => next is TurnPhase.LookForTroubleOrLootTheRoom or TurnPhase.CombatSubflow or TurnPhase.MatchWon,
            TurnPhase.LookForTroubleOrLootTheRoom => next is TurnPhase.CombatSubflow or TurnPhase.PostActionAndTradeGate,
            TurnPhase.CombatSubflow => next is TurnPhase.PostActionAndTradeGate or TurnPhase.DeathLooting
                or TurnPhase.TurnEndAutosave or TurnPhase.MatchWon or TurnPhase.LookForTroubleOrLootTheRoom,
            TurnPhase.DeathLooting => next is TurnPhase.TurnEndAutosave or TurnPhase.PostActionAndTradeGate,
            TurnPhase.PostActionAndTradeGate => next == TurnPhase.Charity,
            TurnPhase.Charity => next == TurnPhase.TurnEndAutosave,
            TurnPhase.TurnEndAutosave => next == TurnPhase.StartOfTurnPrep,
            _ => false
        };
    }
}
