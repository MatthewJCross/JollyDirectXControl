using Jolly2DEngine.Diagnostics;
using Jolly2DEngine.Input;
using Jolly2DEngine.Scene;
using System.Diagnostics;

namespace Jolly2DEngine.Core
{
    public abstract class JollyGame : IDisposable
    {
        private Thread? _gameThread;
        private volatile bool _running;
        private bool _disposed;
        private double _gameLoopTargetFPS = 0.0;
        private double _gameLoopActualFPS;
        private double _gameLoopFpsAccumulator;
        private int _gameLoopFpsFrameCount;
        private int _scheduleRevision;
        private double _renderFPS;
        private double _gameLoopSpinMilliseconds = 2.0;
  
        private JollyProfile? _profileScenes;
        private JollyProfile? _profileGame;

        protected JollyGame()
        {
            Scenes = new JollySceneManager();
            Input = new JollyInput();
            Diagnostics = new JollyDiagnostics();
            _profileScenes = Diagnostics.RegisterProfile("Scenes");
            _profileGame = Diagnostics.RegisterProfile("Game");
        }

        public JollySceneManager Scenes { get; }

        public JollyInput Input { get; }

        public JollyGameTime GameTime { get; } = new JollyGameTime();

        public JollyDiagnostics Diagnostics { get; }

        public double GameLoopFPS
        {
            get => Volatile.Read(ref _gameLoopTargetFPS);
            set
            {
                double newValue = double.IsFinite(value) ? System.Math.Clamp(value, 0.0, 100000.0) : 0.0;
                Volatile.Write(ref _gameLoopTargetFPS, newValue);
                Interlocked.Increment(ref _scheduleRevision);
            }
        }

        public double GameLoopSpinMilliseconds
        {
            get => Volatile.Read(ref _gameLoopSpinMilliseconds);
            set => Volatile.Write(ref _gameLoopSpinMilliseconds, double.IsFinite(value) ? System.Math.Clamp(value, 1.0, 16.0) : 2.0);
        }

        public double GameLoopActualFPS => Volatile.Read(ref _gameLoopActualFPS);

        public double GameFrameTime => GameTime.FrameTime;

        public double RenderFPS
        {
            get => Volatile.Read(ref _renderFPS);
            set
            {
                double newValue = System.Math.Max(0.0, value);
                Volatile.Write(ref _renderFPS, newValue);
                OnRenderFPSChanged(newValue);
            }
        }

        public bool IsRunning => _running;

        public void Start()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_running)
            {
                return;
            }

            _running = true;
            _gameThread = new Thread(GameLoop);
            _gameThread.IsBackground = true;
            _gameThread.Name = "Jolly2D Game Thread";
            _gameThread.Priority = ThreadPriority.AboveNormal;
            _gameThread.Start();
        }

        public void Stop()
        {
            _running = false;

            if (_gameThread != null && _gameThread.IsAlive && !ReferenceEquals(Thread.CurrentThread, _gameThread))
            {
                _gameThread.Join();
            }

            _gameThread = null;
        }

        private void GameLoop()
        {
            OnInitialize();

            long previousTimestamp = Stopwatch.GetTimestamp();
            long nextTimestamp = previousTimestamp;
            int revision = Volatile.Read(ref _scheduleRevision);
            long fpsTimestamp = previousTimestamp;

            double totalSeconds = 0.0;
            long frameCount = 0;

            _gameLoopFpsAccumulator = 0.0;
            _gameLoopFpsFrameCount = 0;
            _gameLoopActualFPS = 0.0;

            while (_running)
            {
                int currentRevision = Volatile.Read(ref _scheduleRevision);
                double targetFPS = Volatile.Read(ref _gameLoopTargetFPS);
                if (currentRevision != revision)
                {
                    revision = currentRevision;
                    nextTimestamp = Stopwatch.GetTimestamp();
                }

                if (targetFPS > 0.0)
                {
                    if (!WaitForGameLoopTimestamp(nextTimestamp, revision))
                    {
                        continue;
                    }
                }

                long frameTimestamp = Stopwatch.GetTimestamp();
                double elapsedSeconds = (frameTimestamp - previousTimestamp) / (double)Stopwatch.Frequency;
                previousTimestamp = frameTimestamp;
                double deltaSeconds = targetFPS > 0.0 ? 1.0 / targetFPS : elapsedSeconds;
                GameTime.RealDeltaSeconds = elapsedSeconds;

                if (targetFPS > 0.0)
                {
                    long targetTicks = (long)System.Math.Clamp(Stopwatch.Frequency / targetFPS, 1.0, Stopwatch.Frequency * 86400.0);
                    nextTimestamp += targetTicks;
                    if (nextTimestamp < frameTimestamp)
                    {
                        nextTimestamp = frameTimestamp + targetTicks;
                    }
                }
                else
                {
                    nextTimestamp = frameTimestamp;
                }

                if (deltaSeconds < 0.0)
                {
                    deltaSeconds = 0.0;
                }

                if (deltaSeconds > 0.25)
                {
                    deltaSeconds = 0.25;
                }

                totalSeconds += deltaSeconds;
                frameCount++;

                GameTime.DeltaSeconds = deltaSeconds;
                GameTime.TotalSeconds = totalSeconds;
                GameTime.FrameCount = frameCount;

                _gameLoopFpsAccumulator = (frameTimestamp - fpsTimestamp) / (double)Stopwatch.Frequency;
                _gameLoopFpsFrameCount++;

                if (_gameLoopFpsAccumulator >= 0.25)
                {
                    double actualFPS = _gameLoopFpsFrameCount / _gameLoopFpsAccumulator;
                    Volatile.Write(ref _gameLoopActualFPS, actualFPS);
                    GameTime.FPS = actualFPS;
                    _gameLoopFpsAccumulator = 0.0;
                    fpsTimestamp = frameTimestamp;
                    _gameLoopFpsFrameCount = 0;
                }

                Input.Update();

                using (JollyDiagnosticScope updateProfile = Diagnostics.MeasureUpdate())
                {
                    using (JollyProfileScope profile = new(_profileScenes))
                    {
                        Scenes.Update(GameTime);
                    }

                    using (JollyProfileScope profile = new(_profileGame))
                    {
                        OnUpdate(GameTime);
                    }
                }

                Diagnostics.SetEntityCount(Scenes.EntityCount);
                Diagnostics.RecordUpdate();
                Input.EndFrame();
            }

            OnShutdown();
            Scenes.Shutdown();
        }

        private bool WaitForGameLoopTimestamp(long targetTimestamp, int revision)
        {
            while (_running && revision == Volatile.Read(ref _scheduleRevision))
            {
                long currentTimestamp = Stopwatch.GetTimestamp();
                long remainingTicks = targetTimestamp - currentTimestamp;

                if (remainingTicks <= 0)
                {
                    return true;
                }

                double remainingMilliseconds = remainingTicks * 1000.0 / Stopwatch.Frequency;

                double spinMilliseconds = GameLoopSpinMilliseconds;
                if (remainingMilliseconds > spinMilliseconds)
                {
                    JollyDeadlineWait.SleepUntil(targetTimestamp, spinMilliseconds);
                }
                else
                {
                    Thread.SpinWait(100);
                }
            }

            return false;
        }

        protected virtual void OnRenderFPSChanged(double renderFPS)
        {
        }

        protected virtual void OnInitialize()
        {
        }

        protected virtual void OnUpdate(JollyGameTime gameTime)
        {
        }

        protected virtual void OnShutdown()
        {
        }

        void IDisposable.Dispose()
        {
            if (_disposed)
            {
                return;
            }

            Stop();
            _disposed = true;
        }
    }
}
