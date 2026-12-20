namespace Jolly2DEngine.Audio.Dsp
{
    public enum JollyEnvelopeCurve
    {
        Linear,
        Exponential,
        Logarithmic,
        Bezier
    }

    public readonly record struct JollyEnvelopeSegment(double Target, double Seconds,
        JollyEnvelopeCurve Curve = JollyEnvelopeCurve.Linear, double Tension = 0.2);

    public static class JollyEnvelopeCurves
    {
        public static double Evaluate(double progress, JollyEnvelopeCurve curve, double tension = 0.2)
        {
            double t = System.Math.Clamp(progress, 0, 1);
            double u = 1 - t;
            double c = System.Math.Clamp(tension, 0, 1);
            return curve switch
            {
                JollyEnvelopeCurve.Exponential => t * t * t,
                JollyEnvelopeCurve.Logarithmic => 1 - u * u * u,
                JollyEnvelopeCurve.Bezier => 3 * u * u * t * c + 3 * u * t * t * (1 - c) + t * t * t,
                _ => t
            };
        }
    }

    /// <summary>Sample-clock envelope with up to eight signed segments, a held level and note-off release.</summary>
    public sealed class JollySegmentEnvelope
    {
        private readonly JollyEnvelopeSegment[] segments = new JollyEnvelopeSegment[8];
        private JollyEnvelopeSegment release;
        private JollyEnvelopeSegment active;
        private int count;
        private int index;
        private int rate;
        private int duration;
        private int elapsed;
        private double start;
        private bool releasing;

        public double Value { get; private set; }
        public bool Moving { get; private set; }
        public bool Finished { get; private set; } = true;

        public void Start(double initial, ReadOnlySpan<JollyEnvelopeSegment> stages,
            JollyEnvelopeSegment releaseStage, int sampleRate)
        {
            if (sampleRate <= 0 || stages.Length > segments.Length || !double.IsFinite(initial))
            {
                throw new ArgumentException("Invalid envelope configuration.");
            }

            foreach (JollyEnvelopeSegment segment in stages)
            {
                Validate(segment);
            }

            Validate(releaseStage);
            stages.CopyTo(segments);
            release = releaseStage;
            count = stages.Length;
            rate = sampleRate;
            index = 0;
            releasing = false;
            Value = initial;
            Finished = false;
            Moving = count > 0;

            if (Moving)
            {
                Begin(segments[0]);
            }
        }

        private static void Validate(JollyEnvelopeSegment value)
        {
            if (!double.IsFinite(value.Target) || !double.IsFinite(value.Seconds) ||
                value.Seconds < 0 || value.Seconds > 120 || !double.IsFinite(value.Tension))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
        }

        private void Begin(JollyEnvelopeSegment segment)
        {
            active = segment;
            start = Value;
            duration = System.Math.Max(1, (int)System.Math.Min(int.MaxValue, System.Math.Round(rate * segment.Seconds)));
            elapsed = 0;
            Moving = true;
        }

        public void Release()
        {
            if (Finished || releasing)
            {
                return;
            }

            releasing = true;
            Begin(release);
        }

        public double Next()
        {
            if (!Moving)
            {
                return Value;
            }

            elapsed++;
            double progress = JollyEnvelopeCurves.Evaluate(elapsed / (double)duration, active.Curve, active.Tension);
            Value = start + (active.Target - start) * progress;

            if (elapsed >= duration)
            {
                Value = active.Target;
                index++;

                if (releasing || index >= count)
                {
                    Moving = false;
                    Finished = releasing;
                }
                else
                {
                    Begin(segments[index]);
                }
            }

            return Value;
        }

        public void Clear()
        {
            Value = 0;
            Moving = false;
            Finished = true;
            releasing = false;
        }
    }
}
