using System.Diagnostics;

namespace Jolly2DEngine.Core
{
    /// <summary>Optional single-producer presentation throttle. Zero means unlimited.</summary>
    public sealed class JollySubmissionGate
    {
        private double _fps;
        private long _next;
        public double FramesPerSecond
        {
            get => Volatile.Read(ref _fps);
            set => Volatile.Write(ref _fps, double.IsFinite(value) ? System.Math.Clamp(value, 0, 100000) : 0);
        }
        public bool TryAcquire()
        {
            double fps = FramesPerSecond;
            if (fps == 0)
            {
                _next = 0;
                return true;
            }
            long now = Stopwatch.GetTimestamp();
            if (now < _next)
            {
                return false;
            }
            _next = now + System.Math.Max(1, (long)System.Math.Min(Stopwatch.Frequency / fps, Stopwatch.Frequency * 86400.0));
            return true;
        }
    }
}
