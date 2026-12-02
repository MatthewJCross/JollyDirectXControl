using System.Diagnostics;

namespace Jolly2DEngine.Audio
{
    public static class JollyPcmBenchmark
    {
        public static (double Seconds, JollyPcmStatistics Statistics) Run(CancellationToken token = default)
        {
            var stream = new JollyPcmStream(48000);
            var samples = new short[960];
            var output = new float[960];
            for (int i = 0; i < 10; i++)
            {
                stream.Submit(samples);
            }
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < 10000; i++)
            {
                token.ThrowIfCancellationRequested();
                stream.Submit(samples);
                stream.Read(output);
            }
            return (clock.Elapsed.TotalSeconds, stream.Statistics);
        }
    }
}
