namespace Munchkin.Core.Turn
{
    /// <summary>Applies the caller-provided count without depending on the trade feature.</summary>
    public static class TradeDeliveryGate
    {
        /// <summary>Only a verified zero delivery count permits Charity.</summary>
        public static bool AllowsCharity(int pendingDeliveries) => pendingDeliveries == 0;
    }
}
