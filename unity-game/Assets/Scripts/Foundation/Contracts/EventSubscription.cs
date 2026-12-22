using System;

namespace Munchkin.Foundation.Contracts
{
    /// <summary>Identifies one event subscription and can be disposed without boxing.</summary>
    public readonly struct EventSubscription : IDisposable
    {
        private readonly IDomainEventBus _bus;
        private readonly int _channelId;
        private readonly int _listenerId;

        internal EventSubscription(IDomainEventBus bus, int channelId, int listenerId)
        {
            _bus = bus;
            _channelId = channelId;
            _listenerId = listenerId;
        }

        /// <summary>Removes the subscription. Copies and repeated disposal are safe.</summary>
        public void Dispose() => _bus?.Unsubscribe(_channelId, _listenerId);
    }
}
