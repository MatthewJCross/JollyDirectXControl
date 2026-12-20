namespace Jolly2DEngine.Audio.Dsp
{
    /// <summary>Preallocated stereo effects slots. Configure and process on the same audio lock.</summary>
    public sealed class JollyEffectRack
    {
        private readonly JollyStereoEffect[] slots;
        private bool serial = true;
        private double bypassMix;
        private bool bypass;

        public JollyEffectRack(int sampleRate, int slotCount = 2)
        {
            if (slotCount is < 1 or > 8)
            {
                throw new ArgumentOutOfRangeException(nameof(slotCount));
            }

            slots = Enumerable.Range(0, slotCount).Select(_ => new JollyStereoEffect(sampleRate)).ToArray();
        }

        public int SlotCount => slots.Length;

        public void Configure(JollyEffectRackSettings settings, bool reset = false)
        {
            if (slots.Length < 2)
            {
                throw new InvalidOperationException("The two-slot preset requires at least two slots.");
            }

            Configure(new[] { settings.First, settings.Second }, settings.Serial, reset);
        }

        public void Configure(IReadOnlyList<JollyEffectSettings> settings, bool serialRouting = true, bool reset = false)
        {
            ArgumentNullException.ThrowIfNull(settings);

            if (settings.Count > slots.Length)
            {
                throw new ArgumentException("Too many effect settings for the rack.", nameof(settings));
            }

            serial = serialRouting;

            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].Configure(i < settings.Count ? settings[i] : JollyEffectSettings.Off, reset);
            }
        }

        public void SetBypass(bool value)
        {
            bypass = value;
        }

        public void Process(ref double left, ref double right)
        {
            double dryL = left;
            double dryR = right;
            int active = 0;
            double sumL = 0;
            double sumR = 0;

            foreach (JollyStereoEffect slot in slots)
            {
                if (!slot.Enabled)
                {
                    continue;
                }

                if (serial)
                {
                    slot.Process(left, right, out left, out right);
                }
                else
                {
                    slot.Process(dryL, dryR, out double l, out double r);
                    sumL += l;
                    sumR += r;
                }

                active++;
            }

            if (active == 0)
            {
                return;
            }

            if (!serial)
            {
                left = sumL / active;
                right = sumR / active;
            }

            bypassMix += ((bypass ? 1 : 0) - bypassMix) * 0.01;
            left += (dryL - left) * bypassMix;
            right += (dryR - right) * bypassMix;
        }

        public void Process(Span<float> interleavedStereo)
        {
            if (interleavedStereo.Length % 2 != 0)
            {
                throw new ArgumentException("Stereo data must contain complete frames.", nameof(interleavedStereo));
            }

            for (int i = 0; i < interleavedStereo.Length; i += 2)
            {
                double left = interleavedStereo[i];
                double right = interleavedStereo[i + 1];
                Process(ref left, ref right);
                interleavedStereo[i] = (float)left;
                interleavedStereo[i + 1] = (float)right;
            }
        }

        public void Clear()
        {
            foreach (JollyStereoEffect slot in slots)
            {
                slot.Clear();
            }
        }
    }
}
