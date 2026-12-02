using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Jolly2DEngine.Audio;
using Jolly2DEngine.Diagnostics;
using Jolly2DEngine.Interop;

namespace Jolly2DEngineLab
{
    public partial class MainWindow
    {
        private CancellationTokenSource? _benchmarkCancellation;

        private void CancelBenchmarkButton_Click(object sender, RoutedEventArgs e)
        {
            _benchmarkCancellation?.Cancel();
        }

        private async void BenchmarkButton_Click(object sender, RoutedEventArgs e)
        {
            var game = _engineAnimation;
            if (game == null || !game.IsRunning || _benchmarkCancellation != null)
            {
                return;
            }

            using var cancellation = new CancellationTokenSource();
            _benchmarkCancellation = cancellation;
            var token = cancellation.Token;
            BenchmarkButton.IsEnabled = false;
            LogTestButton.IsEnabled = false;
            CancelBenchmarkButton.IsEnabled = true;
            var results = new List<object>();
            double previousTarget = game.GameLoopFPS;
            double previousSubmission = game.SubmissionFPS;
            double previousSpin = game.GameLoopSpinMilliseconds;
            try
            {
                game.GameLoopSpinMilliseconds = 4.0;
                game.SubmissionFPS = 0;
                foreach (var test in new[] { (Mode: 0, Target: 60), (Mode: 1, Target: 60), (Mode: 2, Target: 60), (Mode: 1, Target: 0), (Mode: 2, Target: 0), (Mode: 3, Target: 0), (Mode: 4, Target: 0) })
                {
                    int mode = test.Mode;
                    game.BenchmarkMode = mode;
                    game.SubmissionFPS = mode > 2 ? 120 : 0;
                    game.GameLoopFPS = test.Target;
                    string name = mode == 0 ? "Animation" : (mode == 1 || mode == 3) ? "1000 sprites" : "400 cubes (4800 triangles)";
                    if (test.Target == 0)
                    {
                        name += mode > 2 ? " (uncapped updates, limited submissions, rebuilt frame)" : " (uncapped updates, cached frame)";
                    }
                    BenchmarkStatus.Text = $"Measuring {name}...";
                    await Task.Delay(1500, token);
                    var start = AnimationView.FrameSubmissionStatistics;
                    var timing = game.BenchmarkTiming;
                    var memory = JollyMemoryStatistics.Capture();
                    var clock = Stopwatch.StartNew();
                    await Task.Delay(5000, token);
                    double seconds = clock.Elapsed.TotalSeconds;
                    var end = AnimationView.FrameSubmissionStatistics;
                    var finish = game.BenchmarkTiming;
                    var after = JollyMemoryStatistics.Capture();
                    long updates = finish.Updates - timing.Updates;
                    double mean = updates > 0 ? (finish.Ticks - timing.Ticks) / (double)updates : 0;
                    double variance = updates > 0 ? (finish.SquaredMicroseconds - timing.SquaredMicroseconds) / (double)updates - mean * mean : 0;
                    results.Add(new { name, seconds, updateTarget = test.Target, submissionTarget = game.SubmissionFPS, spinMilliseconds = game.GameLoopSpinMilliseconds, p95IntervalMs = Percentile(timing.Histogram, finish.Histogram, updates, 0.95), p99IntervalMs = Percentile(timing.Histogram, finish.Histogram, updates, 0.99), updateFps = updates / seconds, uniqueFps = (end.UniquePresentedFrames - start.UniquePresentedFrames) / seconds, repeatedFrames = end.RepeatedPresentedFrames - start.RepeatedPresentedFrames, presentFps = (end.UniquePresentedFrames - start.UniquePresentedFrames + end.RepeatedPresentedFrames - start.RepeatedPresentedFrames) / seconds, submitted = end.SubmittedFrames - start.SubmittedFrames, stale = end.StalePublications - start.StalePublications, meanIntervalMs = mean / 1000, jitterMs = Math.Sqrt(Math.Max(0, variance)) / 1000, allocatedBytes = after.AllocatedBytes - memory.AllocatedBytes, gen0 = after.Gen0Collections - memory.Gen0Collections, gen1 = after.Gen1Collections - memory.Gen1Collections, gen2 = after.Gen2Collections - memory.Gen2Collections });
                }
                game.BenchmarkMode = 0;
                game.GameLoopFPS = 60;
                BenchmarkStatus.Text = "Measuring native memory and logging...";
                results.Add(await Task.Run(() => MeasureNative(token), token));
                var pcm = await Task.Run(() => JollyPcmBenchmark.Run(token), token);
                results.Add(new { name = "Offline PCM ring buffer", seconds = pcm.Seconds, statistics = pcm.Statistics });
                string folder = Path.Combine(AppContext.BaseDirectory, "Benchmarks");
                Directory.CreateDirectory(folder);
                results.Add(await Task.Run(() => MeasureLogging(Path.Combine(AppContext.BaseDirectory, "Logs"), token, JollyLogOverflowPolicy.Drop), token));
                results.Add(await Task.Run(() => MeasureLogging(Path.Combine(AppContext.BaseDirectory, "Logs"), token, JollyLogOverflowPolicy.Wait), token));
                results.Add(await Task.Run(() => MeasureLogging(Path.Combine(AppContext.BaseDirectory, "Logs"), token, JollyLogOverflowPolicy.Drop, true), token));
                token.ThrowIfCancellationRequested();
                string path = Path.Combine(folder, $"benchmark-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.json");
                string report = JsonSerializer.Serialize(new { version = "2.0.0", executableDirectory = AppContext.BaseDirectory, loggingDirectory = Path.Combine(AppContext.BaseDirectory, "Logs"), utc = DateTime.UtcNow, machine = Environment.MachineName, os = Environment.OSVersion.ToString(), runtime = Environment.Version.ToString(), processors = Environment.ProcessorCount, renderTarget = game.RenderFPS, results }, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(path, report);
                BenchmarkStatus.Text = $"Completed. Results:\n{path}\n\n{report}";
            }
            catch (OperationCanceledException)
            {
                BenchmarkStatus.Text = "Benchmark cancelled.";
            }
            catch (Exception exception)
            {
                BenchmarkStatus.Text = exception.ToString();
            }
            finally
            {
                game.BenchmarkMode = 0;
                game.GameLoopFPS = previousTarget;
                game.GameLoopSpinMilliseconds = previousSpin;
                game.SubmissionFPS = previousSubmission;
                _benchmarkCancellation = null;
                BenchmarkButton.IsEnabled = true;
                LogTestButton.IsEnabled = true;
                CancelBenchmarkButton.IsEnabled = false;
            }
        }

        private static double? Percentile(long[] start, long[] end, long count, double percentile)
        {
            if (count <= 0)
            {
                return null;
            }
            long rank = (long)System.Math.Ceiling(count * percentile);
            long cumulative = 0;
            for (int i = 0; i < end.Length; i++)
            {
                cumulative += end[i] - start[i];
                if (cumulative >= rank)
                {
                    return i * 0.1;
                }
            }
            return null;
        }

        private static unsafe object MeasureNative(CancellationToken token)
        {
            using var buffer = new JollyNativeBuffer<int>(1024);
            JollyNativeBufferAction<int> action = (pointer, length) => pointer[0]++;
            buffer.Access(action);
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < 1000000; i++)
            {
                if ((i & 4095) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }
                buffer.Access(action);
            }
            double seconds = clock.Elapsed.TotalSeconds;
            buffer.Access((pointer, length) =>
            {
                if (pointer[0] != 1000001)
                {
                    throw new InvalidOperationException("Native buffer verification failed.");
                }
            });
            return new { name = "Scoped unmanaged buffer access (no DLL call)", seconds, operations = 1000000, operationsPerSecond = 1000000 / seconds };
        }

        private static async Task<object> MeasureLogging(string folder, CancellationToken token, JollyLogOverflowPolicy policy, bool sustained = false)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, $"logging-{Guid.NewGuid():N}.log");
            var logger = new JollyLogger(new JollyLogOptions(path, MaxFileBytes: 32 * 1024 * 1024) { OverflowPolicy = policy });
            var clock = Stopwatch.StartNew();
            await using (logger)
            {
                await Task.WhenAll(Enumerable.Range(0, 4).Select(worker => Task.Run(async () =>
                {
                    int count = sustained ? 5000 : 25000;
                    for (int i = 0; i < count; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        logger.TryLog(JollyLogLevel.Information, "Benchmark", "Fixed message");
                        if (sustained && (i + 1) % 100 == 0)
                        {
                            await Task.Delay(100, token);
                        }
                    }
                }, token)));
            }
            var stats = logger.GetSnapshot();
            return new { name = $"Concurrent logging ({policy}, {(sustained ? "paced" : "burst")}) including drain", attempted = sustained ? 20000 : 100000, seconds = clock.Elapsed.TotalSeconds, messagesPerSecond = stats.Written / clock.Elapsed.TotalSeconds, stats.Accepted, stats.Written, stats.Dropped, stats.LastError, logPath = path };
        }
    }
}
