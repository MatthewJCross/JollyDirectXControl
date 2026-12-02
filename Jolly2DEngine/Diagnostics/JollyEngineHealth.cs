using Jolly2DEngine.Audio;
using Jolly2DEngine.Rendering;
using Jolly2DEngine.Rendering.DirectX;

namespace Jolly2DEngine.Diagnostics
{
    public sealed record JollyEngineHealth(JollyDiagnosticsSnapshot Engine, JollyFrameSubmissionStatistics? Frames, JollyPcmStatistics? Audio, JollyLogSnapshot? Logging)
    {
        // Independent subsystem samples, not an atomic cross-thread snapshot.
        public static JollyEngineHealth Capture(JollyDiagnostics diagnostics, DirectXJollyRenderer? renderer = null, JollyAudioManager? audio = null, JollyLogger? logger = null)
        {
            ArgumentNullException.ThrowIfNull(diagnostics);
            return new JollyEngineHealth(diagnostics.GetSnapshot(), renderer?.FrameSubmissionStatistics, audio?.PcmStatistics, (logger ?? JollyLogger.Current)?.GetSnapshot());
        }
    }
}
