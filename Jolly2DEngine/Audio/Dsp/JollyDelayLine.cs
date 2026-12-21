namespace Jolly2DEngine.Audio.Dsp
{
    internal sealed class JollyDelayLine
    {
        private readonly double[] data;
        private int position;

        public JollyDelayLine(int size)
        {
            data = new double[size];
        }

        public double Read(double delay)
        {
            if (!double.IsFinite(delay))
            {
                throw new ArgumentOutOfRangeException(nameof(delay));
            }

            delay = System.Math.Clamp(delay, 1, data.Length - 2);

            int whole = (int)delay;
            double fraction = delay - whole;

            int newer = position - whole;

            if (newer < 0)
            {
                newer += data.Length;
            }

            int older = newer - 1;

            if (older < 0)
            {
                older += data.Length;
            }

            return data[newer] + (data[older] - data[newer]) * fraction;
        }

        public void Write(double value)
        {
            data[position] = value;
            position++;

            if (position == data.Length)
            {
                position = 0;
            }
        }

        public void Clear()
        {
            Array.Clear(data);
            position = 0;
        }
    }
}
