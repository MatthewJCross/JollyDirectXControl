using Jolly2DEngine.Audio.Dsp;

namespace JollyAudioDspChecks
{
    internal static class Program
    {
        private const int Rate = 48000;

        private static void Main()
        {
            JollyStereoEffect effect = new(Rate);
            effect.Process(0.25, -0.5, out double l, out double r);
            Check(l == 0.25 && r == -0.5, "Disabled effect preserves input");

            CheckDelay(effect, 10, 480);
            CheckDelay(effect, 1500, 72000);

            foreach (JollyEffectKind kind in Enum.GetValues<JollyEffectKind>())
            {
                effect.Configure(new JollyEffectSettings(kind), true);

                for (int i = 0; i < Rate; i++)
                {
                    effect.Process(i == 0 ? 0.5 : 0, 0, out l, out r);

                    if (!double.IsFinite(l) || !double.IsFinite(r))
                    {
                        throw new InvalidOperationException($"Non-finite output: {kind}");
                    }
                }
            }

            Check(true, "All effect types produce finite output");

            JollyEffectRack rack = new(Rate, 4);
            float[] stereo = [0.1f, -0.2f, 0.3f, 0.4f];
            rack.Process(stereo);
            Check(stereo[0] == 0.1f && stereo[1] == -0.2f, "Empty rack preserves dry stereo");
            JollyEffectSettings eq = new(JollyEffectKind.Equalizer, MixLeft: 100, MixRight: 100);
            rack.Configure([eq, eq], false, true);
            rack.Process(stereo);
            Check(System.Math.Abs(stereo[2] - 0.3f) < 0.000001, "Parallel unity-gain effects");

            JollySegmentEnvelope envelope = new();
            envelope.Start(0, [new(-1, 0.01), new(0.5, 0.01)], new(0, 0.01), Rate);

            for (int i = 0; i < 480; i++)
            {
                envelope.Next();
            }

            Check(envelope.Value == -1, "Signed envelope segment");

            for (int i = 0; i < 480; i++)
            {
                envelope.Next();
            }

            Check(envelope.Value == 0.5 && !envelope.Moving && !envelope.Finished, "Sustain hold");
            envelope.Release();

            for (int i = 0; i < 480; i++)
            {
                envelope.Next();
            }

            Check(envelope.Value == 0 && envelope.Finished, "Envelope release");

            foreach (JollyEnvelopeCurve curve in Enum.GetValues<JollyEnvelopeCurve>())
            {
                Check(JollyEnvelopeCurves.Evaluate(0, curve) == 0 &&
                    JollyEnvelopeCurves.Evaluate(1, curve) == 1, $"Curve endpoints: {curve}");
            }

            JollyOnePoleLowPass onePole = new();
            onePole.Configure(Rate, 1000);
            double first = onePole.Process(1);
            Check(first > 0 && first < 1, "One-pole filter response");
            JollySmoothedLowPass twoPole = new();
            twoPole.Start(Rate, 1000);
            first = twoPole.Process(1);
            Check(first > 0 && first < 1, "Two-pole filter response");
            Check(System.Math.Abs(JollyLfo.Sample(0.25, JollyLfoWaveform.Sine) - 1) < 0.000001, "LFO sine peak");
            Console.WriteLine("All DSP checks passed.");
        }

        private static void CheckDelay(JollyStereoEffect effect, double delayMs, int frames)
        {
            effect.Configure(new JollyEffectSettings(JollyEffectKind.StereoDelay,
                MixLeft: 100, MixRight: 100, DelayLeft: delayMs, DelayRight: delayMs,
                Feedback: 0, FeedbackRight: 0), true);

            for (int i = 0; i <= frames; i++)
            {
                effect.Process(i == 0 ? 1 : 0, 0, out double l, out double r);
                double expected = i == frames ? 1 : 0;

                if (System.Math.Abs(l - expected) > 0.000001 || System.Math.Abs(r) > 0.000001)
                {
                    throw new InvalidOperationException($"Delay impulse mismatch at {i} for {delayMs} ms.");
                }
            }

            Check(true, $"Delay impulse: {delayMs} ms");
        }

        private static void Check(bool result, string name)
        {
            if (!result)
            {
                throw new InvalidOperationException(name);
            }

            Console.WriteLine($"PASS: {name}");
        }
    }
}
