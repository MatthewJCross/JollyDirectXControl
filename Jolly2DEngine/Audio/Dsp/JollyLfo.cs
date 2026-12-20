namespace Jolly2DEngine.Audio.Dsp
{
    public enum JollyLfoWaveform
    {
        Sine,
        Triangle,
        Square,
        SawUp,
        SawDown
    }

    public struct JollyLfo
    {
        public double Phase { get; private set; }

        public void Reset(double phase = 0)
        {
            Phase = phase - System.Math.Floor(phase);
        }

        public static double Sample(double phase, JollyLfoWaveform waveform)
        {
            phase -= System.Math.Floor(phase);
            return waveform switch
            {
                JollyLfoWaveform.Triangle => 1 - 4 * System.Math.Abs(phase - 0.5),
                JollyLfoWaveform.Square => phase < 0.5 ? 1 : -1,
                JollyLfoWaveform.SawUp => 2 * phase - 1,
                JollyLfoWaveform.SawDown => 1 - 2 * phase,
                _ => System.Math.Sin(2 * System.Math.PI * phase)
            };
        }

        public double Next(double rateHz, int sampleRate, JollyLfoWaveform waveform = JollyLfoWaveform.Sine)
        {
            double value = Sample(Phase, waveform);
            Reset(Phase + System.Math.Max(0, rateHz) / System.Math.Max(1, sampleRate));
            return value;
        }
    }
}
