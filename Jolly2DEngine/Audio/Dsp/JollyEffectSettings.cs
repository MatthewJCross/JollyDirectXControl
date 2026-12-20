namespace Jolly2DEngine.Audio.Dsp
{
    public enum JollyEffectKind
    {
        Hall1, Hall2, Hall3, Room1, Room2, LiveStage,
        EarlyReflection1, EarlyReflection2, EarlyReflection3,
        StereoDelay, CrossDelay, Chorus1, Chorus2, Flanger1, Flanger2,
        Phaser1, Phaser2, Tremolo1, Tremolo2, Equalizer, Overdrive, Distortion,
        Exciter, Ensemble, RotarySpeaker, DelayHall, DelayRoom, DelayReflection,
        DualDelay, DelayChorus, DelayFlanger, DelayPhaser, DelayTremolo, Off
    }

    public sealed record JollyEffectSettings(JollyEffectKind Kind = JollyEffectKind.Off,
        double MixLeft = 30, double MixRight = 30, double DelayLeft = 250,
        double DelayRight = 350, double Feedback = 30, double FeedbackRight = 30,
        double Rate = 0.6, double Depth = 50, double Damping = 30,
        double Decay = 1.5, double PreDelay = 20, double HighGain = 0,
        double LowGain = 0, double OutputLevel = 75, bool Triangle = false,
        bool LeftEnabled = true, bool RightEnabled = true, bool AdditiveMix = false)
    {
        public static JollyEffectSettings Off { get; } = new();
    }

    public sealed record JollyEffectRackSettings(JollyEffectSettings First, JollyEffectSettings Second, bool Serial)
    {
        public static JollyEffectRackSettings Off { get; } = new(JollyEffectSettings.Off, JollyEffectSettings.Off, true);
    }
}
