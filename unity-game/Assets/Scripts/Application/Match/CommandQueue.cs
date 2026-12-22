using System;
using System.Collections.Generic;

namespace Munchkin.Application.Match
{
    /// <summary>Serializes main-thread commands, including commands enqueued by event listeners.</summary>
    public sealed class CommandQueue
    {
        private readonly Queue<Action> _commands = new Queue<Action>();
        private bool _draining;

        public int PendingCount => _commands.Count;

        public void Enqueue(Action command) =>
            _commands.Enqueue(command ?? throw new ArgumentNullException(nameof(command)));

        public void Drain()
        {
            if (_draining)
                return;

            _draining = true;
            try
            {
                while (_commands.Count != 0)
                    _commands.Dequeue()();
            }
            finally
            {
                _draining = false;
            }
        }
    }
}
