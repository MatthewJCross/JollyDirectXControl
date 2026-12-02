using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Channels;

namespace Jolly2DEngine.Diagnostics
{
    public enum JollyLogLevel { Trace, Debug, Information, Warning, Error, Critical, None }

    public enum JollyLogOverflowPolicy { Drop, Wait }

    public sealed record JollyLogOptions(string FilePath, int Capacity = 8192, long MaxFileBytes = 8 * 1024 * 1024, int RetainedFiles = 4, int RecentCapacity = 500, bool DebugOutput = false)
    {
        public JollyLogOverflowPolicy OverflowPolicy { get; init; } = JollyLogOverflowPolicy.Drop;
    }

    public sealed record JollyLogEntry(DateTimeOffset Timestamp, double ElapsedMilliseconds, int ThreadId, string? ThreadName, JollyLogLevel Level, string Category, string Message);

    public sealed record JollyLogSnapshot(long Accepted, long Dropped, long Written, string? LastError);

    public sealed class JollyLogger : IAsyncDisposable
    {
        private static JollyLogger? _current;
        private readonly Channel<JollyLogEntry> _queue;
        private readonly JollyLogOptions _options;
        private readonly string _path;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly ConcurrentDictionary<string, JollyLogLevel> _categories = new(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<JollyLogEntry> _recent = new();
        private readonly object _recentLock = new();
        private readonly Task _writer;
        private int _minimum = (int)JollyLogLevel.Information;
        private long _accepted;
        private long _dropped;
        private long _written;
        private string? _lastError;

        public static JollyLogger? Current => Volatile.Read(ref _current);

        public static JollyLogger? SetCurrent(JollyLogger? logger)
        {
            return Interlocked.Exchange(ref _current, logger);
        }

        public JollyLogger(JollyLogOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            if (options.Capacity < 1 || options.MaxFileBytes < 1 || options.RetainedFiles < 0 || options.RecentCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(options));
            }
            _options = options;
            _path = Path.GetFullPath(options.FilePath);
            _queue = Channel.CreateBounded<JollyLogEntry>(new BoundedChannelOptions(options.Capacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false,
                AllowSynchronousContinuations = false
            });
            _writer = Task.Run(WriterAsync);
        }

        public JollyLogLevel MinimumLevel
        {
            get => (JollyLogLevel)Volatile.Read(ref _minimum);
            set => Volatile.Write(ref _minimum, (int)value);
        }

        public void SetCategoryLevel(string category, JollyLogLevel level)
        {
            _categories[category] = level;
        }

        public bool IsEnabled(JollyLogLevel level, string category)
        {
            return (int)level < (int)JollyLogLevel.None && (int)level >= (int)(_categories.TryGetValue(category, out var minimum) ? minimum : MinimumLevel);
        }

        public bool TryLog(JollyLogLevel level, string category, string message)
        {
            if (!IsEnabled(level, category))
            {
                return false;
            }
            var entry = new JollyLogEntry(DateTimeOffset.Now, _clock.Elapsed.TotalMilliseconds, Environment.CurrentManagedThreadId, Thread.CurrentThread.Name, level, category, message);
            if (!Enqueue(entry))
            {
                Interlocked.Increment(ref _dropped);
                return false;
            }
            Interlocked.Increment(ref _accepted);
            return true;
        }

        private bool Enqueue(JollyLogEntry entry)
        {
            if (_queue.Writer.TryWrite(entry))
            {
                return true;
            }
            if (_options.OverflowPolicy != JollyLogOverflowPolicy.Wait)
            {
                return false;
            }
            try
            {
                _queue.Writer.WriteAsync(entry).AsTask().GetAwaiter().GetResult();
                return true;
            }
            catch (ChannelClosedException)
            {
                return false;
            }
        }

        public static void Trace(string category, string message) => Current?.TryLog(JollyLogLevel.Trace, category, message);
        public static void Debug(string category, string message) => Current?.TryLog(JollyLogLevel.Debug, category, message);
        public static void Information(string category, string message) => Current?.TryLog(JollyLogLevel.Information, category, message);
        public static void Warning(string category, string message) => Current?.TryLog(JollyLogLevel.Warning, category, message);
        public static void Error(string category, string message) => Current?.TryLog(JollyLogLevel.Error, category, message);
        public static void Critical(string category, string message) => Current?.TryLog(JollyLogLevel.Critical, category, message);
        public static void Error(string category, Exception exception)
        {
            var logger = Current;
            if (logger?.IsEnabled(JollyLogLevel.Error, category) == true)
            {
                logger.TryLog(JollyLogLevel.Error, category, exception.ToString());
            }
        }

        public JollyLogSnapshot GetSnapshot() => new(Interlocked.Read(ref _accepted), Interlocked.Read(ref _dropped), Interlocked.Read(ref _written), Volatile.Read(ref _lastError));

        public JollyLogEntry[] GetRecent()
        {
            lock (_recentLock)
            {
                return _recent.ToArray();
            }
        }

        public void LogDiagnostics(JollyDiagnosticsSnapshot snapshot)
        {
            if (IsEnabled(JollyLogLevel.Information, "Performance"))
            {
                TryLog(JollyLogLevel.Information, "Performance", $"FPS={snapshot.FPS:F2} Frame={snapshot.FrameTimeMilliseconds:F3}ms Update={snapshot.UpdateTimeMilliseconds:F3}ms Render={snapshot.RenderTimeMilliseconds:F3}ms DrawCalls={snapshot.RenderDrawCallCount}");
            }
        }

        private static string Clean(string value) => value.Replace("\r", "\\r").Replace("\n", "\\n");

        private async Task WriterAsync()
        {
            StreamWriter? output = null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                output = Open();
                long bytes = output.BaseStream.Length;
                while (await _queue.Reader.WaitToReadAsync().ConfigureAwait(false))
                {
                    while (_queue.Reader.TryRead(out var entry))
                    {
                        string line = FormattableString.Invariant($"{entry.Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} +{entry.ElapsedMilliseconds:F3}ms [{entry.Level}] [T{entry.ThreadId}:{Clean(entry.ThreadName ?? "")}] [{Clean(entry.Category)}] {Clean(entry.Message)}");
                        long size = Encoding.UTF8.GetByteCount(line) + Encoding.UTF8.GetByteCount(Environment.NewLine);
                        if (bytes > 0 && bytes + size > _options.MaxFileBytes)
                        {
                            await output.DisposeAsync().ConfigureAwait(false);
                            output = null;
                            Rotate();
                            output = Open();
                            bytes = 0;
                        }
                        output.WriteLine(line);
                        bytes += size;
                        Interlocked.Increment(ref _written);
                        if (_options.DebugOutput)
                        {
                            System.Diagnostics.Debug.WriteLine(line);
                        }
                        lock (_recentLock)
                        {
                            if (_options.RecentCapacity > 0)
                            {
                                _recent.Enqueue(entry);
                                while (_recent.Count > _options.RecentCapacity)
                                {
                                    _recent.Dequeue();
                                }
                            }
                        }
                    }
                    await output.FlushAsync().ConfigureAwait(false);
                }
            }
            catch (Exception exception)
            {
                Volatile.Write(ref _lastError, exception.ToString());
                _queue.Writer.TryComplete();
                while (_queue.Reader.TryRead(out _))
                {
                    Interlocked.Increment(ref _dropped);
                }
            }
            finally
            {
                if (output != null)
                {
                    try
                    {
                        await output.DisposeAsync().ConfigureAwait(false);
                    }
                    catch (Exception exception)
                    {
                        Volatile.Write(ref _lastError, exception.ToString());
                    }
                }
            }
        }

        private StreamWriter Open() => new(new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.Read, 65536, FileOptions.Asynchronous), new UTF8Encoding(false), 65536);

        private void Rotate()
        {
            if (_options.RetainedFiles == 0)
            {
                File.Delete(_path);
                return;
            }
            for (int i = _options.RetainedFiles; i > 1; i--)
            {
                string previous = $"{_path}.{i - 1}";
                if (File.Exists(previous))
                {
                    File.Move(previous, $"{_path}.{i}", true);
                }
            }
            File.Move(_path, $"{_path}.1", true);
        }

        public async ValueTask DisposeAsync()
        {
            Interlocked.CompareExchange(ref _current, null, this);
            _queue.Writer.TryComplete();
            await _writer.ConfigureAwait(false);
        }
    }
}
