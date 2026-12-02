using NAudio.Wave;

namespace Jolly2DEngine.Audio
{
    public readonly record struct JollyPcmStatistics(long SubmittedFrames, long PlayedFrames, long DroppedFrames, long Underruns, int BufferedFrames, int TargetFrames, int SampleRate);

    internal sealed class JollyPcmStream : ISampleProvider
    {
        private readonly Lock _gate = new();
        private readonly short[] _ring;
        private int _read;
        private int _write;
        private int _count;
        private int _target;
        private int _stableReads;
        private bool _priming = true;
        private long _submitted;
        private long _played;
        private long _dropped;
        private long _underruns;
        private readonly int _rate;

        public WaveFormat WaveFormat { get; }

        public JollyPcmStream(int rate)
        {
            _rate = rate;
            _ring = new short[rate * 2 / 5 * 2];
            _target = rate / 10 * 2;
            WaveFormat = NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(rate, 2);
        }

        public void Submit(ReadOnlySpan<short> samples)
        {
            lock (_gate)
            {
                _submitted += samples.Length / 2;
                int accepted = System.Math.Min(samples.Length, _ring.Length - _count);
                int first = System.Math.Min(accepted, _ring.Length - _write);
                samples[..first].CopyTo(_ring.AsSpan(_write));
                samples.Slice(first, accepted - first).CopyTo(_ring);
                _write = (_write + accepted) % _ring.Length;
                _count += accepted;
                _dropped += (samples.Length - accepted) / 2;
            }
        }

        public int Read(Span<float> buffer)
        {
            buffer.Clear();
            lock (_gate)
            {
                int requested = buffer.Length & ~1;
                if (requested == 0)
                {
                    return buffer.Length;
                }
                if (_priming && _count < System.Math.Min(_ring.Length, System.Math.Max(_target, requested)))
                {
                    return buffer.Length;
                }
                _priming = false;
                int available = System.Math.Min(requested, _count);
                int first = System.Math.Min(available, _ring.Length - _read);
                for (int i = 0; i < first; i++)
                {
                    buffer[i] = _ring[_read + i] / 32768f;
                }
                for (int i = first; i < available; i++)
                {
                    buffer[i] = _ring[i - first] / 32768f;
                }
                _read = (_read + available) % _ring.Length;
                _count -= available;
                _played += available / 2;
                if (available < requested)
                {
                    _underruns++;
                    _priming = true;
                    _stableReads = 0;
                    _target = System.Math.Min(_rate / 4 * 2, _target + _rate / 50 * 2);
                }
                else if (++_stableReads >= 200)
                {
                    _stableReads = 0;
                    _target = System.Math.Max(_rate / 10 * 2, _target - _rate / 100 * 2);
                }
                return buffer.Length;
            }
        }

        public JollyPcmStatistics Statistics
        {
            get
            {
                lock (_gate)
                {
                    return new(_submitted, _played, _dropped, _underruns, _count / 2, _target / 2, _rate);
                }
            }
        }
    }
}
