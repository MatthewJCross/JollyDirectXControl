using NAudio.Wave;

namespace Jolly2DEngine.Audio
{
    public sealed class JollyChorusSampleProvider(ISampleProvider source, JollyChorus chorus) : ISampleProvider
    {
        private readonly ISampleProvider _source = source ?? throw new ArgumentNullException(nameof(source));
        private readonly JollyChorus _chorus = chorus ?? throw new ArgumentNullException(nameof(chorus));

        public WaveFormat WaveFormat => _source.WaveFormat;

        public int Read(Span<float> buffer)
        {
            int read = _source.Read(buffer);

            _chorus.Process(buffer[..read]);

            return read;
        }
    }
}
