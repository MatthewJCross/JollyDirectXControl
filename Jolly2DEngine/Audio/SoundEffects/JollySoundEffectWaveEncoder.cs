using System.IO;
using System.Text;

namespace Jolly2DEngine.Audio.SoundEffects
{
    public static class JollySoundEffectWaveEncoder
    {
        public static byte[] Encode(double[] samples, int rate, int bits)
        {
            if (rate != 44100 && rate != 22050)
                throw new ArgumentOutOfRangeException(nameof(rate));

            if (bits != 8 && bits != 16)
                throw new ArgumentOutOfRangeException(nameof(bits));

            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            int step = 44100 / rate;
            int count = samples.Length / step;
            int size = count * bits / 8;
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + size + (size & 1));
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(rate);
            writer.Write(rate * bits / 8);
            writer.Write((short)(bits / 8));
            writer.Write((short)bits);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(size);
            for (int i = 0; i < count; i++)
            {
                double value = samples[i * step];
                if (step == 2)
                    value = (value + samples[i * step + 1]) / 2;

                value = System.Math.Clamp(value, -1.0, 1.0);
                if (bits == 16)
                    writer.Write((short)(value * 32000));
                else
                    writer.Write((byte)(value * 127 + 128));
            }

            if ((size & 1) != 0)
                writer.Write((byte)0);

            return stream.ToArray();
        }
    }
}
