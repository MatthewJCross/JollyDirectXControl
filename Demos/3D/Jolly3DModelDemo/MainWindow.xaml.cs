using System.Numerics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Jolly2DEngine.Graphics;
using Jolly2DEngine.Rendering.DirectX;
using Jolly2DEngine.Core;

namespace Jolly3DModelDemo
{
    public partial class MainWindow : Window
    {
        private sealed class DemoLoop(Action tick) : JollyGame
        {
            protected override void OnUpdate(JollyGameTime gameTime) => tick();
        }
        private DirectXJollyRenderer? renderer;
        private JollyModel? model;
        private DemoLoop? loop;
        private readonly JollyCamera3D camera = new();
        private readonly Dictionary<string, JollyModel> cache = new(StringComparer.OrdinalIgnoreCase);
        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        private double lastTime;
        private JollyAnimationController? controller;
        private bool updatingTimeline;
        private void Animation_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            controller?.Play(Animation.SelectedIndex, (float)(Fade?.Value ?? 0));
        }
        private void Timeline_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!updatingTimeline) controller?.Seek((float)e.NewValue);
        }
        private int pending;
        private int benchmarkIndex = -1;
        private double benchmarkStart;
        private readonly List<string> benchmarkRows = new();
        private void Benchmark_Click(object sender, RoutedEventArgs e)
        {
            if (benchmarkIndex >= 0) return;
            benchmarkRows.Clear();
            benchmarkRows.Add("models,visible,fps,draw_calls,cpu_ms,gpu_ms,gpu_skinning,pbr,shared_pose,culling,unlimited,lod,triangles");
            benchmarkIndex = 3;
            Crowd.SelectedIndex = benchmarkIndex;
            Reset_Click(this, new RoutedEventArgs());
            benchmarkStart = clock.Elapsed.TotalSeconds;
        }
        private static bool Visible(Matrix4x4 transform, Vector3 min, Vector3 max)
        {
            int outside = 63;
            for (int i = 0; i < 8; i++)
            {
                var p = Vector4.Transform(new Vector4((i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z, 1), transform);
                int mask = (p.X < -p.W ? 1 : 0) | (p.X > p.W ? 2 : 0) | (p.Y < -p.W ? 4 : 0) | (p.Y > p.W ? 8 : 0) | (p.Z < 0 ? 16 : 0) | (p.Z > p.W ? 32 : 0);
                outside &= mask;
            }
            return outside == 0;
        }
        private bool closed;
        private float yaw, pitch = .3f, distance = 5, angle;
        private Vector3 target;
        private Matrix4x4 normalization = Matrix4x4.Identity;
        private Vector3 Direction => new(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));

        public MainWindow()
        {
            InitializeComponent();
            Loaded += Ready;
            Closed += (_, _) =>
            {
                closed = true;
                (loop as IDisposable)?.Dispose();
            };
            GameView.PointerDragged += Drag;
            GameView.PointerWheel += delta => distance = Math.Clamp(distance * MathF.Pow(.85f, delta / 120f), .1f, 500f);
        }

        private async void Ready(object sender, RoutedEventArgs e)
        {
            await GameView.WaitForReadyAsync();
            if (closed) return;
            renderer = GameView.CreateJollyRenderer();
            renderer.ClearColor = System.Windows.Media.Color.FromRgb(16, 24, 32);
            LoadModel(Path.Combine(AppContext.BaseDirectory, "Models", "Sample.glb"));
            loop = new DemoLoop(() =>
            {
                if (Interlocked.Exchange(ref pending, 1) != 0) return;
                Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() =>
                {
                    try { if (!closed) Draw(); }
                    finally { Volatile.Write(ref pending, 0); }
                }));
            }) { GameLoopFPS = 60 };
            loop.Start();
        }

        private void Open_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "GLB models (*.glb)|*.glb" };
            if (dialog.ShowDialog(this) == true) LoadModel(dialog.FileName);
        }

        private void LoadModel(string path)
        {
            if (renderer == null) return;
            try
            {
                if (!cache.TryGetValue(path, out var loaded))
                {
                    loaded = JollyModelLoader.Load(path, renderer);
                    cache.Add(path, loaded);
                }
                model = loaded;
                controller = null;
                Animation.ItemsSource = model.Animations;
                Animation.SelectedIndex = model.Animations.Count > 0 ? 0 : -1;
                controller = new JollyAnimationController(model);
                controller.Play(Animation.SelectedIndex, 0);
                var center = (model.Minimum + model.Maximum) * .5f;
                var size = model.Maximum - model.Minimum;
                float scale = 2 / MathF.Max(.00001f, MathF.Max(size.X, MathF.Max(size.Y, size.Z)));
                normalization = Matrix4x4.CreateTranslation(-center) * Matrix4x4.CreateScale(scale);
                ModelInfo.Text = $"{Path.GetFileName(path)}\n\nVertices: {model.VertexCount:N0}\nTriangles: {model.TriangleCount:N0}\nDraw parts: {model.Parts.Count}";
                Reset_Click(this, new RoutedEventArgs());
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(this, ex.Message, "Model loading failed");
            }
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            yaw = 0;
            pitch = .3f;
            distance = Crowd?.SelectedIndex switch { 1 => 14, 2 => 28, 3 => 36, 4 => 58, 5 => 80, 6 => 112, 7 => 155, _ => 5 };
            angle = 0;
            target = Vector3.Zero;
        }

        private void Drag(int dx, int dy, int buttons)
        {
            if ((buttons & 2) != 0)
            {
                yaw -= dx * .008f;
                pitch = Math.Clamp(pitch + dy * .008f, -1.4f, 1.4f);
            }
            else if ((buttons & 4) != 0)
            {
                var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, Direction));
                var up = Vector3.Cross(Direction, right);
                target += (-dx * right + dy * up) * distance / (float)Math.Max(1, GameView.ActualHeight);
            }
        }

        private void Benchmark_Changed(object sender, RoutedEventArgs e)
        {
            if (GameView == null) return;
            GameView.VSync = Unlimited.IsChecked != true;
            GameView.MaxFPS = Unlimited.IsChecked == true ? 0 : 144;
        }

        private void Draw()
        {
            if (renderer == null || model == null) return;
            double now = clock.Elapsed.TotalSeconds;
            if (Rotate.IsChecked == true) angle += (float)Math.Clamp(now - lastTime, 0, .1);
            float delta = (float)Math.Clamp(now - lastTime, 0, .1);
            lastTime = now;
            if (controller == null) return;
            controller.Playing = Playing.IsChecked == true;
            controller.Speed = (float)Speed.Value;
            controller.Update(delta);
            int clip = controller.Clip;
            float duration = clip >= 0 ? model.Animations[clip].Duration : 0;
            updatingTimeline = true;
            Timeline.Maximum = duration;
            Timeline.Value = controller.Time;
            updatingTimeline = false;
            AnimationTime.Text = clip >= 0 ? $"{controller.Time:F2} / {duration:F2} s" : "Bind pose";
            camera.Target = target;
            camera.Position = target + Direction * distance;
            camera.Near = .01f;
            var vp = camera.ViewProjection((float)(Math.Max(1, GameView.ActualWidth) / Math.Max(1, GameView.ActualHeight)));
            int count = Crowd.SelectedIndex switch { 1 => 10, 2 => 50, 3 => 100, 4 => 250, 5 => 500, 6 => 1000, 7 => 2000, _ => 1 };
            int columns = (int)MathF.Ceiling(MathF.Sqrt(count));
            int rows = (count + columns - 1) / columns;
            var worlds = new Matrix4x4[count];
            for (int i = 0; i < count; i++)
            {
                var offset = new Vector3((i % columns - (columns - 1) * .5f) * 2.5f, 0, (i / columns - (rows - 1) * .5f) * 2.5f);
                worlds[i] = normalization * Matrix4x4.CreateRotationY(angle) * Matrix4x4.CreateTranslation(offset);
            }
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var visible = Enumerable.Range(0, count).Where(i => Cull.IsChecked != true || Visible(worlds[i] * vp, model.Minimum - (model.Maximum-model.Minimum), model.Maximum + (model.Maximum-model.Minimum))).ToArray();
            bool wire = Wire.IsChecked == true;
            bool textures = Textures.IsChecked == true;
            bool lighting = Lighting.IsChecked == true;
            var levels = worlds.Select(w => Lod.IsChecked == true && GpuSkinning.IsChecked == true ? JollyModelLod.Select(model.Minimum, model.Maximum, w, camera, (float)GameView.ActualHeight) : 0).ToArray();
            var draws = SharedPose.IsChecked == true
                ? visible.GroupBy(i => levels[i]).SelectMany(group => model.DrawSharedPose(group.Select(i => worlds[i]).ToArray(), vp, camera.Position, wire, textures, lighting, clip, controller.Time, controller.PreviousClip, controller.PreviousTime, controller.PreviousWeight, GpuSkinning.IsChecked == true, Pbr.IsChecked == true).Select(draw => JollyModelLod.Apply(draw, group.Key))).ToArray()
                : visible.OrderBy(i => levels[i]).SelectMany(index => model.Draws(worlds[index], vp, camera.Position, wire, textures, lighting, clip, duration > 0 ? (controller.Time + index * duration / count) % duration : 0, controller.PreviousClip, controller.PreviousClip >= 0 && model.Animations[controller.PreviousClip].Duration > 0 ? (controller.PreviousTime + index * model.Animations[controller.PreviousClip].Duration / count) % model.Animations[controller.PreviousClip].Duration : 0, controller.PreviousWeight, GpuSkinning.IsChecked == true, Pbr.IsChecked == true).Select(draw => JollyModelLod.Apply(draw, levels[index]))).ToArray();
            timer.Stop();
            renderer.SubmitFrame(new JollyRenderFrame([], null, null, draws, sortTransparentMeshes: true));
            Stats.Text = $"DirectX 11 | {GameView.FPS:F0} FPS | {visible.Length}/{count} visible models | {draws.Length} submitted mesh draws | {GameView.RenderDrawCalls} render draw calls | {draws.Sum(d => (long)d.Mesh.TriangleCount):N0} triangles | LOD {string.Join("/", Enumerable.Range(0, 5).Select(l => visible.Count(i => levels[i] == l)))} | CPU preparation {timer.Elapsed.TotalMilliseconds:F2} ms | GPU mesh {renderer.GpuMeshMilliseconds:F2} ms";
            if (benchmarkIndex >= 0 && now - benchmarkStart >= 5)
            {
                benchmarkRows.Add(FormattableString.Invariant($"{count},{visible.Length},{GameView.FPS:F2},{GameView.RenderDrawCalls},{timer.Elapsed.TotalMilliseconds:F3},{renderer.GpuMeshMilliseconds:F3},{GpuSkinning.IsChecked},{Pbr.IsChecked},{SharedPose.IsChecked},{Cull.IsChecked},{Unlimited.IsChecked},{Lod.IsChecked},{draws.Sum(d => (long)d.Mesh.TriangleCount)}"));
                benchmarkIndex++;
                if (benchmarkIndex > 7)
                {
                    benchmarkIndex = -1;
                    var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Jolly3DModelBenchmark-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
                    try
                    {
                        File.WriteAllLines(path, benchmarkRows);
                        System.Windows.MessageBox.Show(this, path, "Benchmark saved");
                    }
                    catch (Exception ex)
                    {
                        System.Windows.MessageBox.Show(this, ex.Message, "Benchmark save failed");
                    }
                }
                else
                {
                    Crowd.SelectedIndex = benchmarkIndex;
                    Reset_Click(this, new RoutedEventArgs());
                    benchmarkStart = now;
                }
            }
        }
    }
}
