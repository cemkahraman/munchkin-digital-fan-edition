using System;
using System.Collections.Generic;

namespace Munchkin.Foundation.Contracts
{
    /// <summary>Receives an event by readonly reference.</summary>
    public delegate void DomainEventHandler<TEvent>(in TEvent domainEvent) where TEvent : struct;

    /// <summary>Publishes value-type domain events to subscribers.</summary>
    public interface IDomainEventBus
    {
        /// <summary>Invokes the subscribers for the event type synchronously.</summary>
        void Publish<TEvent>(in TEvent domainEvent) where TEvent : struct;

        /// <summary>Subscribes to an event type and returns a disposable subscription.</summary>
        EventSubscription Subscribe<TEvent>(DomainEventHandler<TEvent> handler) where TEvent : struct;

        /// <summary>Removes the identified subscription if it still exists.</summary>
        void Unsubscribe(int channelId, int listenerId);
    }

    /// <summary>Owns the event channels for one simulation. Use it from the simulation thread.</summary>
    public sealed class DomainEventBus : IDomainEventBus
    {
        private readonly Dictionary<Type, EventChannel> _channelsByType = new Dictionary<Type, EventChannel>();
        private readonly List<EventChannel> _channels = new List<EventChannel>();
        private int _publishDepth;
        private bool _hasPendingChanges;

        /// <inheritdoc />
        public EventSubscription Subscribe<TEvent>(DomainEventHandler<TEvent> handler) where TEvent : struct
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            if (!_channelsByType.TryGetValue(typeof(TEvent), out EventChannel existingChannel))
            {
                existingChannel = new EventChannel<TEvent>(_channels.Count);
                _channelsByType.Add(typeof(TEvent), existingChannel);
                _channels.Add(existingChannel);
            }

            var channel = (EventChannel<TEvent>)existingChannel;
            bool defer = _publishDepth != 0;
            int listenerId = channel.Subscribe(handler, defer);
            _hasPendingChanges |= defer;
            return new EventSubscription(this, channel.Id, listenerId);
        }

        /// <inheritdoc />
        public void Unsubscribe(int channelId, int listenerId)
        {
            if ((uint)channelId >= (uint)_channels.Count)
                return;

            bool defer = _publishDepth != 0;
            _channels[channelId].Unsubscribe(listenerId, defer);
            _hasPendingChanges |= defer;
        }

        /// <inheritdoc />
        public void Publish<TEvent>(in TEvent domainEvent) where TEvent : struct
        {
            if (!_channelsByType.TryGetValue(typeof(TEvent), out EventChannel existingChannel))
                return;

            _publishDepth++;
            try
            {
                ((EventChannel<TEvent>)existingChannel).Publish(in domainEvent);
            }
            finally
            {
                _publishDepth--;
                // Nested publishes see the same subscriptions until the outermost publish returns.
                if (_publishDepth == 0 && _hasPendingChanges)
                {
                    _hasPendingChanges = false;
                    foreach (EventChannel channel in _channels)
                        channel.ApplyPendingChanges();
                }
            }
        }

        private abstract class EventChannel
        {
            protected EventChannel(int id) => Id = id;

            public int Id { get; }
            public abstract void Unsubscribe(int listenerId, bool defer);
            public abstract void ApplyPendingChanges();
        }

        private sealed class EventChannel<TEvent> : EventChannel where TEvent : struct
        {
            private readonly List<Listener> _listeners = new List<Listener>();
            private readonly List<Listener> _pendingChanges = new List<Listener>();
            private int _lastListenerId;

            public EventChannel(int id) : base(id) { }

            public int Subscribe(DomainEventHandler<TEvent> handler, bool defer)
            {
                int listenerId = checked(++_lastListenerId);
                var listener = new Listener(listenerId, handler);
                if (defer)
                    _pendingChanges.Add(listener);
                else
                    _listeners.Add(listener);

                return listenerId;
            }

            public override void Unsubscribe(int listenerId, bool defer)
            {
                if (defer)
                    _pendingChanges.Add(new Listener(listenerId, null));
                else
                    Remove(listenerId);
            }

            public void Publish(in TEvent domainEvent)
            {
                for (int index = 0; index < _listeners.Count; index++)
                    _listeners[index].Handler(in domainEvent);
            }

            public override void ApplyPendingChanges()
            {
                foreach (Listener change in _pendingChanges)
                {
                    if (change.Handler == null)
                        Remove(change.Id);
                    else
                        _listeners.Add(change);
                }

                _pendingChanges.Clear();
            }

            private void Remove(int listenerId)
            {
                for (int index = 0; index < _listeners.Count; index++)
                {
                    if (_listeners[index].Id != listenerId)
                        continue;

                    _listeners.RemoveAt(index);
                    return;
                }
            }

            private readonly struct Listener
            {
                public Listener(int id, DomainEventHandler<TEvent> handler)
                {
                    Id = id;
                    Handler = handler;
                }

                public int Id { get; }
                public DomainEventHandler<TEvent> Handler { get; }
            }
        }
    }
}
