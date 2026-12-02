namespace Jolly2DEngine.Core
{
    /// <summary>Single producer, single consumer, latest-value exchange. Callbacks must not retain or mutate consumer-owned data.</summary>
    public sealed class JollyTripleBuffer<T> where T : class
    {
        private readonly T[] _slots;
        private int _middle = 1;
        private int _writer;
        private int _reader = 2;
        private readonly object _sync = new();
        private bool _pending;

        public JollyTripleBuffer(Func<T> factory)
        {
            ArgumentNullException.ThrowIfNull(factory);
            _slots = new[] { factory(), factory(), factory() };
            if (_slots.Any(slot => slot == null) || ReferenceEquals(_slots[0], _slots[1]) || ReferenceEquals(_slots[0], _slots[2]) || ReferenceEquals(_slots[1], _slots[2]))
            {
                throw new ArgumentException("Factory must return three distinct objects.", nameof(factory));
            }
        }

        public void Publish(Action<T> write)
        {
            ArgumentNullException.ThrowIfNull(write);
            write(_slots[_writer]);
            lock (_sync)
            {
                (_writer, _middle) = (_middle, _writer);
                _pending = true;
            }
        }

        public bool TryConsume(Action<T> read)
        {
            ArgumentNullException.ThrowIfNull(read);
            lock (_sync)
            {
                if (!_pending)
                {
                    return false;
                }
                (_reader, _middle) = (_middle, _reader);
                _pending = false;
            }
            read(_slots[_reader]);
            return true;
        }
    }
}
