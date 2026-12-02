using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Jolly2DEngine.Core
{
    internal static class JollyDeadlineWait
    {
        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint period);
        [DllImport("winmm.dll")]
        private static extern uint timeEndPeriod(uint period);

        internal static void SleepUntil(long deadline, double spinMilliseconds)
        {
            double remaining = (deadline - Stopwatch.GetTimestamp()) * 1000.0 / Stopwatch.Frequency;
            if (remaining <= spinMilliseconds + 1)
            {
                Thread.SpinWait(50);
                return;
            }
            int delay = (int)System.Math.Clamp(remaining - spinMilliseconds, 1, 10);
            bool requested = OperatingSystem.IsWindows() && timeBeginPeriod(1) == 0;
            try
            {
                Thread.Sleep(delay);
            }
            finally
            {
                if (requested)
                {
                    timeEndPeriod(1);
                }
            }
        }
    }
}
