using System;
using NAudio.Wave;

namespace JollyControlsDemo
{
    // A deliberately simple test tone, not a synthesiser engine.
    internal sealed class ToneProvider : ISampleProvider
    {
        private readonly object gate = new();
        private readonly double[] phase = new double[128];
        private readonly double[] step = new double[128];
        private readonly double[] level = new double[128];
        private readonly double[] target = new double[128];
        private double volume = 0.25;
        private double pan;

        public WaveFormat WaveFormat { get; } = NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(48000, 2);

        public double Volume
        {
            get
            {
                lock (gate)
                {
                    return volume;
                }
            }
            set
            {
                lock (gate)
                {
                    volume = value;
                }
            }
        }

        public double Pan
        {
            get
            {
                lock (gate)
                {
                    return pan;
                }
            }
            set
            {
                lock (gate)
                {
                    pan = value;
                }
            }
        }

        public ToneProvider()
        {
            for (int note = 0; note < step.Length; note++)
            {
                step[note] = 2 * Math.PI * 440 * Math.Pow(2, (note - 69) / 12.0) / WaveFormat.SampleRate;
            }
        }

        public void NoteOn(int note, int velocity)
        {
            lock (gate)
            {
                target[note] = velocity / 127.0;
            }
        }

        public void NoteOff(int note)
        {
            lock (gate)
            {
                target[note] = 0;
            }
        }

        public void AllNotesOff()
        {
            lock (gate)
            {
                Array.Clear(target);
            }
        }

        public int Read(Span<float> buffer)
        {
            buffer.Clear();
            lock (gate)
            {
                double left = Math.Sqrt((1 - pan) * 0.5);
                double right = Math.Sqrt((1 + pan) * 0.5);
                for (int i = 0; i + 1 < buffer.Length; i += 2)
                {
                    double mix = 0;
                    for (int note = 0; note < 128; note++)
                    {
                        if (level[note] < 0.0001 && target[note] == 0)
                        {
                            level[note] = 0;
                            phase[note] = 0;
                            continue;
                        }

                        level[note] += (target[note] - level[note]) * 0.006;
                        mix += Math.Sin(phase[note]) * level[note] * 0.18;
                        phase[note] += step[note];
                        if (phase[note] >= Math.PI * 2)
                        {
                            phase[note] -= Math.PI * 2;
                        }
                    }

                    double sample = Math.Tanh(mix) * volume;
                    buffer[i] = (float)(sample * left);
                    buffer[i + 1] = (float)(sample * right);
                }
            }

            return buffer.Length;
        }
    }
}
