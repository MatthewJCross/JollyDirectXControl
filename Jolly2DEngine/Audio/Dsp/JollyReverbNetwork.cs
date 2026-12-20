namespace Jolly2DEngine.Audio.Dsp
{
    internal sealed class JollyReverbNetwork
    {
        private readonly JollyDelayLine[] combs;
        private readonly JollyDelayLine[] allpasses;
        private readonly double[] dampState = new double[4];
        private readonly double[] delay = new double[4];
        private readonly double[] gain = new double[4];
        private readonly int rate;
        private readonly int spread;
        private double damping;

        public JollyReverbNetwork(int sampleRate, int stereoSpread)
        {
            rate = sampleRate;
            spread = stereoSpread;
            combs = Enumerable.Range(0, 4).Select(_ => new JollyDelayLine(rate / 8)).ToArray();
            allpasses = Enumerable.Range(0, 2).Select(_ => new JollyDelayLine(rate / 40)).ToArray();
        }

        public void Configure(double seconds, double highDamp, double size)
        {
            for (int i = 0; i < combs.Length; i++)
            {
                delay[i] = rate * (0.0297 + 0.0041 * i + spread * 0.00053) * size;
                gain[i] = System.Math.Min(0.97, System.Math.Pow(0.001, delay[i] / (rate * System.Math.Clamp(seconds, 0.1, 9.9))));
            }

            damping = System.Math.Clamp(highDamp / 100, 0, 0.95);
        }

        public double Process(double input)
        {
            double sum = 0;

            for (int i = 0; i < combs.Length; i++)
            {
                double value = combs[i].Read(delay[i]);
                dampState[i] = value * (1 - damping) + dampState[i] * damping;
                combs[i].Write(input + dampState[i] * gain[i]);
                sum += value * 0.25;
            }

            for (int i = 0; i < allpasses.Length; i++)
            {
                double value = allpasses[i].Read(rate * (0.005 + i * 0.0017 + spread * 0.00023));
                double output = value - sum * 0.5;
                allpasses[i].Write(sum + value * 0.5);
                sum = output;
            }

            return sum * 0.65;
        }

        public void Clear()
        {
            foreach (JollyDelayLine line in combs)
            {
                line.Clear();
            }

            foreach (JollyDelayLine line in allpasses)
            {
                line.Clear();
            }

            Array.Clear(dampState);
        }
    }
}
