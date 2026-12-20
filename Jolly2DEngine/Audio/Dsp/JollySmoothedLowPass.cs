namespace Jolly2DEngine.Audio.Dsp
{
    /// <summary>Two-pole Butterworth low-pass with coefficient interpolation (one instance per channel/voice).</summary>
    public struct JollySmoothedLowPass
    {
        private double b0;
        private double b1;
        private double b2;
        private double a1;
        private double a2;
        private double wet;
        private double targetB0;
        private double targetB1;
        private double targetB2;
        private double targetA1;
        private double targetA2;
        private double targetWet;
        private double z1;
        private double z2;
        private int remaining;

        public void Start(int sampleRate, double cutoffHz, bool bypass = false)
        {
            z1 = 0;
            z2 = 0;
            SetTarget(sampleRate, cutoffHz, bypass, 1);
            b0 = targetB0;
            b1 = targetB1;
            b2 = targetB2;
            a1 = targetA1;
            a2 = targetA2;
            wet = targetWet;
            remaining = 0;
        }

        public void SetTarget(int sampleRate, double cutoffHz, bool bypass = false, int smoothFrames = 128)
        {
            if (sampleRate < 100 || !double.IsFinite(cutoffHz))
            {
                throw new ArgumentOutOfRangeException(nameof(cutoffHz));
            }

            double cutoff = System.Math.Clamp(cutoffHz, 20, sampleRate * 0.45);
            double omega = 2 * System.Math.PI * cutoff / sampleRate;
            double cosine = System.Math.Cos(omega);
            double alpha = System.Math.Sin(omega) / System.Math.Sqrt(2);
            double norm = 1 / (1 + alpha);
            targetB0 = (1 - cosine) * 0.5 * norm;
            targetB1 = (1 - cosine) * norm;
            targetB2 = targetB0;
            targetA1 = -2 * cosine * norm;
            targetA2 = (1 - alpha) * norm;
            targetWet = bypass ? 0 : 1;
            remaining = System.Math.Max(1, smoothFrames);
        }

        public double Process(double input)
        {
            if (remaining > 0)
            {
                double fraction = 1.0 / remaining;
                b0 += (targetB0 - b0) * fraction;
                b1 += (targetB1 - b1) * fraction;
                b2 += (targetB2 - b2) * fraction;
                a1 += (targetA1 - a1) * fraction;
                a2 += (targetA2 - a2) * fraction;
                wet += (targetWet - wet) * fraction;
                remaining--;
            }

            double filtered = b0 * input + z1;
            z1 = b1 * input - a1 * filtered + z2;
            z2 = b2 * input - a2 * filtered;
            return input + (filtered - input) * wet;
        }

        public void Clear()
        {
            z1 = 0;
            z2 = 0;
        }
    }

    public struct JollyOnePoleLowPass
    {
        private double coefficient;
        private double state;
        private bool enabled;

        public void Configure(int sampleRate, double cutoffHz, bool bypass = false)
        {
            if (sampleRate < 100 || !double.IsFinite(cutoffHz))
            {
                throw new ArgumentOutOfRangeException(nameof(cutoffHz));
            }

            double hz = System.Math.Clamp(cutoffHz, 1, sampleRate * 0.45);
            coefficient = 1 - System.Math.Exp(-2 * System.Math.PI * hz / sampleRate);
            enabled = !bypass;
        }

        public double Process(double input)
        {
            state = enabled ? state + coefficient * (input - state) : input;
            return state;
        }

        public void Clear()
        {
            state = 0;
        }
    }
}
