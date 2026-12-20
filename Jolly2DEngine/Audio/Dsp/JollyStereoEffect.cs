namespace Jolly2DEngine.Audio.Dsp
{
    public sealed class JollyStereoEffect
    {
        private readonly int rate;
        private readonly JollyDelayLine delayL;
        private readonly JollyDelayLine delayR;
        private readonly JollyDelayLine modL;
        private readonly JollyDelayLine modR;
        private readonly JollyDelayLine preL;
        private readonly JollyDelayLine preR;
        private readonly JollyReverbNetwork reverbL;
        private readonly JollyReverbNetwork reverbR;
        private readonly double[] allpassL = new double[6];
        private readonly double[] allpassR = new double[6];
        private JollyEffectSettings settings = JollyEffectSettings.Off;
        private double mixL;
        private double mixR;
        private double targetMixL;
        private double targetMixR;
        private double delayTimeL;
        private double delayTimeR;
        private double feedbackL;
        private double feedbackR;
        private double damp;
        private double delayStateL;
        private double delayStateR;
        private double phase;
        private double phaseStep;
        private double depth;
        private double preDelay;
        private double lowGain;
        private double highGain;
        private double lowL;
        private double lowR;
        private double highL;
        private double highR;
        private double phaseFeedbackL;
        private double phaseFeedbackR;

        public JollyStereoEffect(int sampleRate)
        {
            if (sampleRate is < 8000 or > 192000)
            {
                throw new ArgumentOutOfRangeException(nameof(sampleRate));
            }

            rate = sampleRate;
            delayL = new JollyDelayLine(rate * 2 + 4);
            delayR = new JollyDelayLine(rate * 2 + 4);
            modL = new JollyDelayLine(rate + 4);
            modR = new JollyDelayLine(rate + 4);
            preL = new JollyDelayLine(rate / 4 + 4);
            preR = new JollyDelayLine(rate / 4 + 4);
            reverbL = new JollyReverbNetwork(rate, 0);
            reverbR = new JollyReverbNetwork(rate, 7);
        }

        public bool Enabled => settings.Kind != JollyEffectKind.Off &&
            (settings.LeftEnabled || settings.RightEnabled);

        public void Configure(JollyEffectSettings value, bool reset = false)
        {
            bool changed = value.Kind != settings.Kind;
            settings = value;
            targetMixL = value.LeftEnabled ? System.Math.Clamp(value.MixLeft / 100, 0, 1) : 0;
            targetMixR = value.RightEnabled ? System.Math.Clamp(value.MixRight / 100, 0, 1) : 0;
            delayTimeL = System.Math.Clamp(value.DelayLeft, 1, 2000) * rate / 1000;
            delayTimeR = System.Math.Clamp(value.DelayRight, 1, 2000) * rate / 1000;
            feedbackL = System.Math.Clamp(value.Feedback / 100, -0.92, 0.92);
            feedbackR = System.Math.Clamp(value.FeedbackRight / 100, -0.92, 0.92);
            damp = System.Math.Clamp(value.Damping / 100, 0, 0.95);
            depth = System.Math.Clamp(value.Depth / 100, 0, 1);
            phaseStep = System.Math.Clamp(value.Rate, 0.03, 30) / rate;
            preDelay = System.Math.Clamp(value.PreDelay, 0, 200) * rate / 1000;
            lowGain = System.Math.Pow(10, System.Math.Clamp(value.LowGain, -12, 12) / 20);
            highGain = System.Math.Pow(10, System.Math.Clamp(value.HighGain, -12, 12) / 20);
            double size = value.Kind is JollyEffectKind.Room1 or JollyEffectKind.Room2 or JollyEffectKind.DelayRoom
                ? 0.65 : value.Kind == JollyEffectKind.LiveStage ? 0.85 : 1.0;
            reverbL.Configure(value.Decay, value.Damping, size);
            reverbR.Configure(value.Decay, value.Damping, size);

            if (reset || changed)
            {
                Clear();
                mixL = targetMixL;
                mixR = targetMixR;
            }
        }

        public void Process(double inputL, double inputR, out double outputL, out double outputR)
        {
            if (!Enabled)
            {
                outputL = inputL;
                outputR = inputR;
                return;
            }

            double wetL = inputL;
            double wetR = inputR;
            int code = (int)settings.Kind;

            if (code >= 25 && code <= 32 && code != 28)
            {
                ProcessDelay(inputL, inputR, false, out double echoL, out double echoR);
                wetL = 0.5 * (inputL + echoL);
                wetR = 0.5 * (inputR + echoR);
                code = code switch
                {
                    25 => 0,
                    26 => 3,
                    27 => 6,
                    29 => 11,
                    30 => 13,
                    31 => 15,
                    _ => 17
                };
            }

            switch (code)
            {
                case 0: case 1: case 2: case 3: case 4: case 5:
                    ProcessReverb(wetL, wetR, out wetL, out wetR);
                    break;
                case 6: case 7: case 8:
                    ProcessReflections(wetL, wetR, out wetL, out wetR);
                    break;
                case 9: case 10: case 28:
                    ProcessDelay(wetL, wetR, code == 10, out wetL, out wetR);
                    break;
                case 11: case 12: case 13: case 14: case 23: case 24:
                    ProcessModDelay(wetL, wetR, code, out wetL, out wetR);
                    break;
                case 15: case 16:
                    ProcessPhaser(wetL, wetR, out wetL, out wetR);
                    break;
                case 17: case 18:
                    wetL *= 1 - depth * (0.5 + 0.5 * Lfo(phase));
                    wetR *= 1 - depth * (0.5 + 0.5 * Lfo(phase + 0.5));
                    break;
                case 20: case 21:
                    double drive = 1 + depth * (code == 21 ? 28 : 8);
                    double gain = System.Math.Clamp(settings.OutputLevel / 99, 0, 1);
                    wetL = System.Math.Tanh(wetL * drive) * gain;
                    wetR = System.Math.Tanh(wetR * drive) * gain;
                    break;
                case 22:
                    wetL += depth * System.Math.Tanh((wetL - lowL) * 3) * 0.25;
                    wetR += depth * System.Math.Tanh((wetR - lowR) * 3) * 0.25;
                    break;
            }

            phase += phaseStep;

            if (phase >= 1)
            {
                phase -= 1;
            }

            wetL = Tone(wetL, ref lowL, ref highL);
            wetR = Tone(wetR, ref lowR, ref highR);
            mixL += (targetMixL - mixL) * 0.005;
            mixR += (targetMixR - mixR) * 0.005;
            outputL = inputL + (settings.AdditiveMix ? wetL : wetL - inputL) * mixL;
            outputR = inputR + (settings.AdditiveMix ? wetR : wetR - inputR) * mixR;
        }

        private double Tone(double x, ref double bass, ref double treble)
        {
            bass += 0.04 * (x - bass);
            treble += 0.35 * (x - treble);
            return x + (lowGain - 1) * bass + (highGain - 1) * (x - treble);
        }

        private double Lfo(double value)
        {
            return JollyLfo.Sample(value, settings.Triangle ? JollyLfoWaveform.Triangle : JollyLfoWaveform.Sine);
        }

        private void ProcessDelay(double l, double r, bool cross, out double x, out double y)
        {
            x = delayL.Read(delayTimeL);
            y = delayR.Read(delayTimeR);
            delayStateL = x * (1 - damp) + delayStateL * damp;
            delayStateR = y * (1 - damp) + delayStateR * damp;
            delayL.Write(l + feedbackL * (cross ? delayStateR : delayStateL));
            delayR.Write(r + feedbackR * (cross ? delayStateL : delayStateR));
        }

        private void ProcessReverb(double l, double r, out double x, out double y)
        {
            double a = preDelay < 1 ? l : preL.Read(preDelay);
            double b = preDelay < 1 ? r : preR.Read(preDelay);
            preL.Write(l);
            preR.Write(r);
            x = reverbL.Process(a * 0.75 + b * 0.25);
            y = reverbR.Process(b * 0.75 + a * 0.25);
        }

        private void ProcessReflections(double l, double r, out double x, out double y)
        {
            x = 0;
            y = 0;
            double span = System.Math.Clamp(settings.Decay, 0.1, 0.8) * rate;

            for (int i = 1; i <= 6; i++)
            {
                double t = preDelay + span * i / 7;
                double g = 0.38 / System.Math.Sqrt(i);
                x += modL.Read(t) * g;
                y += modR.Read(t * 0.97) * g;
            }

            modL.Write(l);
            modR.Write(r);
        }

        private void ProcessModDelay(double l, double r, int code, out double x, out double y)
        {
            bool flange = code is 13 or 14;
            double baseMs = flange ? System.Math.Clamp(settings.DelayLeft, 1, 12) :
                System.Math.Clamp(settings.DelayLeft, 10, 35);
            double excursion = (flange ? System.Math.Min(4, baseMs * 0.8) : 7) * depth;
            double a = Lfo(phase);
            double b = Lfo(phase + 0.5);
            x = modL.Read((baseMs + excursion * a) * rate / 1000);
            y = modR.Read((baseMs + excursion * b) * rate / 1000);
            modL.Write(l + (flange ? feedbackL * x : 0));
            modR.Write(r + (flange ? feedbackR * y : 0));

            if (code == 24)
            {
                x *= 0.75 + 0.25 * a;
                y *= 0.75 + 0.25 * b;
            }
        }

        private void ProcessPhaser(double l, double r, out double x, out double y)
        {
            x = l + phaseFeedbackL * feedbackL * 0.7;
            y = r + phaseFeedbackR * feedbackR * 0.7;
            double a = 0.5 + 0.43 * depth * Lfo(phase);
            double b = 0.5 + 0.43 * depth * Lfo(phase + 0.5);

            for (int i = 0; i < allpassL.Length; i++)
            {
                double nextL = -a * x + allpassL[i];
                double nextR = -b * y + allpassR[i];
                allpassL[i] = x + a * nextL;
                allpassR[i] = y + b * nextR;
                x = nextL;
                y = nextR;
            }

            phaseFeedbackL = System.Math.Clamp(x, -2, 2);
            phaseFeedbackR = System.Math.Clamp(y, -2, 2);
        }

        public void Process(Span<float> interleavedStereo)
        {
            if (interleavedStereo.Length % 2 != 0)
            {
                throw new ArgumentException("Stereo data must contain complete frames.", nameof(interleavedStereo));
            }

            for (int i = 0; i < interleavedStereo.Length; i += 2)
            {
                Process(interleavedStereo[i], interleavedStereo[i + 1], out double left, out double right);
                interleavedStereo[i] = (float)left;
                interleavedStereo[i + 1] = (float)right;
            }
        }

        public void Clear()
        {
            delayL.Clear();
            delayR.Clear();
            modL.Clear();
            modR.Clear();
            preL.Clear();
            preR.Clear();
            reverbL.Clear();
            reverbR.Clear();
            Array.Clear(allpassL);
            Array.Clear(allpassR);
            delayStateL = 0;
            delayStateR = 0;
            phaseFeedbackL = 0;
            phaseFeedbackR = 0;
            lowL = 0;
            lowR = 0;
            highL = 0;
            highR = 0;
            phase = 0;
        }
    }
}
