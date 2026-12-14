using System.IO;

namespace Jolly2DEngine.Audio.SoundEffects
{
    public sealed class Jolly2DSoundEffects : IDisposable
    {
        private readonly JollyAudioManager audio;
        private readonly bool ownsAudio;
        private readonly HashSet<string> keys = new(StringComparer.OrdinalIgnoreCase);
        private readonly string prefix = "sfx_" + Guid.NewGuid().ToString("N") + "_";
        private bool disposed;

        public Jolly2DSoundEffects(JollyAudioManager? audioManager = null)
        {
            audio = audioManager ?? new JollyAudioManager();
            ownsAudio = audioManager == null;
        }

        public static JollySoundEffectParameters CreatePreset(JollySoundEffectPreset preset)
        {
            if (!Enum.IsDefined(preset))
                throw new ArgumentOutOfRangeException(nameof(preset));

            JollySoundEffectParameters parameters = new();
            if (preset == JollySoundEffectPreset.Random)
                parameters.Randomize();
            else
                parameters.Preset((int)preset);

            return parameters;
        }

        private string Key(string name)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            return prefix + Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(name.ToUpperInvariant()));
        }

        public void Generate(string name, JollySoundEffectPreset preset)
        {
            Generate(name, CreatePreset(preset));
        }

        public void Generate(string name, JollySoundEffectParameters parameters, float volume = 1, float pitch = 1, float pan = 0)
        {
            ArgumentNullException.ThrowIfNull(parameters);
            Cache(name, parameters.Render(), volume, pitch, pan);
        }

        public void Cache(string name, double[] samples, float volume = 1, float pitch = 1, float pan = 0)
        {
            string key = Key(name);
            ArgumentNullException.ThrowIfNull(samples);
            if (!float.IsFinite(volume) || !float.IsFinite(pitch) || !float.IsFinite(pan) || pitch < 0.25f || pitch > 4f || volume < 0 || volume > 1 || pan < -1 || pan > 1)
                throw new ArgumentOutOfRangeException(nameof(pitch), "Invalid volume, pitch or pan.");

            int count = System.Math.Max(1, (int)System.Math.Ceiling(samples.Length / (double)pitch));
            float[] pcm = new float[checked(count * 2)];
            for (int i = 0; i < count && samples.Length > 0; i++)
            {
                double position = System.Math.Min(i * (double)pitch, samples.Length - 1);
                int left = (int)position;
                int right = System.Math.Min(left + 1, samples.Length - 1);
                double value = samples[left] + (samples[right] - samples[left]) * (position - left);
                float sample = double.IsFinite(value) ? (float)System.Math.Clamp(value, -1, 1) * volume : 0;
                pcm[i * 2] = sample * (1 - System.Math.Max(0, pan));
                pcm[i * 2 + 1] = sample * (1 + System.Math.Min(0, pan));
            }

            audio.LoadSoundSamples(key, pcm, 44100, 2);
            keys.Add(key);
        }

        public void ImportWave(string name, string path)
        {
            string key = Key(name);
            audio.UnloadSound(key);
            audio.LoadSound(key, path);
            keys.Add(key);
        }

        public JollySoundPlayback Play(string name)
        {
            return audio.PlaySound(Key(name));
        }

        public JollySoundPlayback Play(JollySoundEffectPreset preset)
        {
            string name = "preset:" + preset;
            if (!keys.Contains(Key(name)))
                Generate(name, preset);

            return Play(name);
        }

        public void StopAll()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            audio.StopAllSounds();
        }

        public void Dispose()
        {
            if (disposed)
                return;

            foreach (string key in keys)
                audio.UnloadSound(key);

            keys.Clear();
            if (ownsAudio)
                audio.Dispose();

            disposed = true;
        }
    }
}
