namespace Jolly2DEngine.Rendering
{
    public readonly record struct JollyFrameSubmissionStatistics(
        long SubmittedFrames,
        long StalePublications,
        long UniquePresentedFrames,
        long RepeatedPresentedFrames,
        long LastPresentedSequence,
        double LastSubmissionLatencyMilliseconds);
}
