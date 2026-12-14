using Jolly2DEngine.Audio.SoundEffects;
using System.ComponentModel;
using System.Reflection;

namespace JollySoundEffectsDemo
{
    public sealed class Parameter : INotifyPropertyChanged
    {
        private readonly JollySoundEffectParameters synth;
        private readonly FieldInfo parameterField;
        public string Name { get; }
        public double Minimum { get; }
        public double Value
        {
            get => (double)parameterField.GetValue(synth)!;
            set
            {
                parameterField.SetValue(synth, value);
                Refresh();
            }
        }

        public Parameter(JollySoundEffectParameters synth, string fieldName, string name, double minimum)
        {
            this.synth = synth;
            parameterField = typeof(JollySoundEffectParameters).GetField(fieldName)!;
            Name = name;
            Minimum = minimum;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
    }

    public sealed class ViewModel
    {
        public JollySoundEffectParameters Synth { get; } = new();
        public List<Parameter> Parameters { get; }

        public ViewModel()
        {
            Parameters = new()
            {
                new(Synth, "p_env_attack", "Attack Time", 0),
                new(Synth, "p_env_sustain", "Sustain Time", 0),
                new(Synth, "p_env_punch", "Sustain Punch", 0),
                new(Synth, "p_env_decay", "Decay Time", 0),
                new(Synth, "p_base_freq", "Start Frequency", 0),
                new(Synth, "p_freq_limit", "Min Frequency", 0),
                new(Synth, "p_freq_ramp", "Slide", -1),
                new(Synth, "p_freq_dramp", "Delta Slide", -1),
                new(Synth, "p_vib_strength", "Vibrato Depth", 0),
                new(Synth, "p_vib_speed", "Vibrato Speed", 0),
                new(Synth, "p_arp_mod", "Change Amount", -1),
                new(Synth, "p_arp_speed", "Change Speed", 0),
                new(Synth, "p_duty", "Square Duty", 0),
                new(Synth, "p_duty_ramp", "Duty Sweep", -1),
                new(Synth, "p_repeat_speed", "Repeat Speed", 0),
                new(Synth, "p_pha_offset", "Phaser Offset", -1),
                new(Synth, "p_pha_ramp", "Phaser Sweep", -1),
                new(Synth, "p_lpf_freq", "Lp Filter Cutoff", 0),
                new(Synth, "p_lpf_ramp", "Lp Filter Cutoff Sweep", -1),
                new(Synth, "p_lpf_resonance", "Lp Filter Resonance", 0),
                new(Synth, "p_hpf_freq", "Hp Filter Cutoff", 0),
                new(Synth, "p_hpf_ramp", "Hp Filter Cutoff Sweep", -1),
                new(Synth, "sound_vol", "Volume", 0)
            };
        }

        public void Refresh()
        {
            foreach (var parameter in Parameters)
                parameter.Refresh();
        }
    }
}
