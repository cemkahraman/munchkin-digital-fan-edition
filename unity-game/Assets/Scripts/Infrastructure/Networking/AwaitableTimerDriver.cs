using System;
using System.Threading;
using System.Threading.Tasks;
using Munchkin.Foundation.Contracts;
using UnityEngine;

namespace Munchkin.Infrastructure.Networking
{
    public sealed class AwaitableTimerDriver : MonoBehaviour, ITimerDriver
    {
        private IMonotonicClock _clock;

        public void Initialize(IMonotonicClock clock) => _clock = clock ?? throw new ArgumentNullException(nameof(clock));

        public async Task DelayAsync(int milliseconds, CancellationToken cancellationToken)
        {
            if (_clock == null)
                throw new InvalidOperationException("The timer driver has not been initialized.");
            if (milliseconds < 0)
                throw new ArgumentOutOfRangeException(nameof(milliseconds));
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, destroyCancellationToken);
            long started = _clock.CurrentTicks;
            while (_clock.ElapsedMillisecondsSince(started) < milliseconds)
            {
                linked.Token.ThrowIfCancellationRequested();
                await Awaitable.NextFrameAsync(linked.Token);
            }
            linked.Token.ThrowIfCancellationRequested();
        }
    }
}
