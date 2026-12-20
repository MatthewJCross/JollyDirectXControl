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
            double index = position - System.Math.Clamp(delay, 1, data.Length - 2);

            if (index < 0)
            {
                index += data.Length;
            }

            int a = (int)index;
            int b = (a + 1) % data.Length;
            return data[a] + (data[b] - data[a]) * (index - a);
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
