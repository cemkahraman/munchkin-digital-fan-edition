namespace Munchkin.Core.Character
{
    /// <summary>Rules for retrieving passive equipment without reopening the discard or Charity paths.</summary>
    public static class BackpackPickupPolicy
    {
        /// <summary>Checks ownership context and hand capacity for a passive item pickup.</summary>
        public static bool Allows(CharacterState state, in CharacterActionContext context, int handCount) =>
            context.AllowsVoluntaryAction(state.Id) && handCount >= 0 && handCount < state.HandLimit;
    }
}
