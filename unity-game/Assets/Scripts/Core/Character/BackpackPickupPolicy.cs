namespace Munchkin.Core.Character
{
    /// <summary>Table cards stay public; only an explicit card effect may return them to a hand.</summary>
    public static class BackpackPickupPolicy
    {
        public static bool Allows(CharacterState state, in CharacterActionContext context, int handCount) => false;
    }
}
