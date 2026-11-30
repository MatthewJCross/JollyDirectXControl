using System.Numerics;
using System.Windows;
using System.Windows.Threading;
using Jolly2DEngine.Graphics;
using Jolly2DEngine.Rendering.DirectX;

namespace Jolly3DDemo
{
    public partial class MainWindow : Window
    {
        private DirectXJollyRenderer? renderer;
        private JollyTexture? checker;
        private JollySprite? overlay;
        private readonly JollyMesh cube = JollyMesh.CreateCube();
        private readonly JollyMesh triangle = new([new(new(-1, -1, 0), new(0, 1), new(1, 0, 0, 1)), new(new(1, -1, 0), new(2, 1), new(0, 1, 0, 1)), new(new(0, 1, 0), new(1, -1), new(0, 0, 1, 1))], [0, 1, 2]);
        private readonly JollyCamera3D camera = new();
        private sealed class DemoLoop(Action tick) : Jolly2DEngine.Core.JollyGame
        {
            protected override void OnUpdate(Jolly2DEngine.Core.JollyGameTime gameTime) => tick();
        }
        private DemoLoop? loop;
        private int drawPending;
        private readonly Jolly2DEngine.Diagnostics.JollyDiagnostics diagnostics = new();

        private readonly JollyTriangleBatch streaming = new();
        private int previousScene = -1;
        private float angle;
        private float objectYaw, objectPitch;
        private Vector3 cameraTarget;
        private Vector3 OrbitDirection => new(MathF.Sin((float)Yaw.Value)*MathF.Cos((float)Pitch.Value), MathF.Sin((float)Pitch.Value), MathF.Cos((float)Yaw.Value)*MathF.Cos((float)Pitch.Value));
        private void Drag(int dx, int dy, int buttons)
        {
            if ((buttons & 2) != 0)
            {
                Yaw.Value = Math.IEEERemainder(Yaw.Value - dx * .008, 2 * Math.PI);
                Pitch.Value = Math.Clamp(Pitch.Value + dy * .008, Pitch.Minimum, Pitch.Maximum);
            }
            else if ((buttons & 4) != 0)
            {
                var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, OrbitDirection));
                var up = Vector3.Cross(OrbitDirection, right);
                cameraTarget += (-dx * right + dy * up) * (float)(Distance.Value / Math.Max(1, GameView.ActualHeight));
            }
            else if ((buttons & 1) != 0)
            {
                Rotate.IsChecked = false;
                objectYaw += dx * .008f;
                objectPitch += dy * .008f;
            }
        }
        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        private double lastTime;
        private bool closed;

        public MainWindow()
        {
            InitializeComponent();
            Loaded += Ready;
            Closed += (_, _) => { closed = true; (loop as IDisposable)?.Dispose(); };
            GameView.PointerDragged += Drag;
            GameView.PointerWheel += delta => Distance.Value = Math.Clamp(Distance.Value * Math.Pow(.85, delta / 120.0), Distance.Minimum, Distance.Maximum);
        }

        private async void Ready(object sender, RoutedEventArgs e)
        {
            await GameView.WaitForReadyAsync();
            if (closed)
                return;

            renderer = GameView.CreateJollyRenderer();
            renderer.ClearColor = System.Windows.Media.Color.FromRgb(16, 24, 32);
            byte[] pixels = new byte[64 * 64 * 4];
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    int i = (y * 64 + x) * 4;
                    byte c = (byte)(((x / 8 + y / 8) % 2 == 0) ? 230 : 45);
                    pixels[i] = c;
                    pixels[i + 1] = c;
                    pixels[i + 2] = c;
                    pixels[i + 3] = 255;
                }
            }

            checker = renderer.CreateTextureFromBgraPixels(64, 64, pixels);
            overlay = renderer.CreateSprite(checker);
            overlay.Position = new Jolly2DEngine.Math.JollyVector2(-100, -100);
            renderer.Diagnostics = diagnostics;
            lastTime = clock.Elapsed.TotalSeconds;
            loop = new DemoLoop(() => {
                if (System.Threading.Interlocked.Exchange(ref drawPending, 1) != 0) return;
                Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() => {
                    try { if (!closed) Draw(); }
                    finally { System.Threading.Volatile.Write(ref drawPending, 0); }
                }));
            }) { GameLoopFPS = 60 };
            loop.Start();
        }

        private async void Capture_Click(object sender, RoutedEventArgs e)
        {
            if (renderer == null) return;
            try {
                var capture = await renderer.CaptureOffscreenAsync(Scene.SelectedIndex==15 ? "demo-a" : null);
                var dialog = new Microsoft.Win32.SaveFileDialog { Filter="PNG image|*.png", FileName="offscreen.png" };
                if (dialog.ShowDialog(this) != true) return;
                var bgra = capture.RgbaPixels;
                for (int i=0;i<bgra.Length;i+=4) (bgra[i],bgra[i+2])=(bgra[i+2],bgra[i]);
                var bitmap = System.Windows.Media.Imaging.BitmapSource.Create(capture.Width,capture.Height,96,96,System.Windows.Media.PixelFormats.Bgra32,null,bgra,capture.Width*4);
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using var stream = System.IO.File.Create(dialog.FileName);
                encoder.Save(stream);
            } catch(Exception ex) { System.Windows.MessageBox.Show(this,ex.Message,"Capture"); }
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            Yaw.Value = 0;
            Pitch.Value = .3;
            Distance.Value = 6;
            angle = objectYaw = objectPitch = 0;
            cameraTarget = Vector3.Zero;
        }

        private void Draw()
        {
            if (renderer == null)
                return;

            double now = clock.Elapsed.TotalSeconds;
            float dt = (float)Math.Clamp(now-lastTime,0,.1); lastTime=now;
            if (Rotate.IsChecked == true) angle = (angle + dt * (float)Speed.Value * MathF.PI / 180) % (2*MathF.PI);

            
            var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, OrbitDirection));
            var forward = Vector3.Normalize(new Vector3(-OrbitDirection.X, 0, -OrbitDirection.Z));
            if (IsActive && !System.Windows.Input.Keyboard.IsKeyDown(System.Windows.Input.Key.LeftCtrl) && !System.Windows.Input.Keyboard.IsKeyDown(System.Windows.Input.Key.RightCtrl))
            {
                var move = Vector3.Zero;
                bool Down(System.Windows.Input.Key key) => System.Windows.Input.Keyboard.IsKeyDown(key);
                if (Down(System.Windows.Input.Key.W)) move += forward;
                if (Down(System.Windows.Input.Key.S)) move -= forward;
                if (Down(System.Windows.Input.Key.A)) move -= right;
                if (Down(System.Windows.Input.Key.D)) move += right;
                if (Down(System.Windows.Input.Key.Q)) move -= Vector3.UnitY;
                if (Down(System.Windows.Input.Key.E)) move += Vector3.UnitY;
                if (move.LengthSquared() > 0) cameraTarget += Vector3.Normalize(move) * dt * 3;
                if (Down(System.Windows.Input.Key.R)) Reset_Click(this, new RoutedEventArgs());
            }
            camera.Target = cameraTarget;
            camera.Position = cameraTarget + OrbitDirection * (float)Distance.Value;
            camera.OrthographicHeight = (float)Distance.Value * 5 / 6;
            camera.Orthographic = Ortho.IsChecked == true;
            var vp = camera.ViewProjection((float)(Math.Max(1, GameView.ActualWidth) / Math.Max(1, GameView.ActualHeight)));
            int scene = Scene.SelectedIndex;
            bool alpha = Blend.IsChecked == true || scene == 4;
            var state = new JollyMeshState(Depth.IsChecked == true, !alpha, alpha, Cull.IsChecked == true, Wire.IsChecked == true, Linear.IsChecked == true, (JollyTextureAddress)Address.SelectedIndex);
            long buildStart = System.Diagnostics.Stopwatch.GetTimestamp();
            var draws = new List<JollyMeshDraw>();
            var offscreen = new List<JollyMeshDraw>();
            var passes = new List<JollyTargetPass>();
            var material = new JollyMaterial(Eye:camera.Position, Ambient:(float)Ambient.Value, Specular:(float)Specular.Value, Effect:(JollyMeshEffect)Effect.SelectedIndex);
            var rotation = Matrix4x4.CreateRotationY(angle + objectYaw) * Matrix4x4.CreateRotationX(angle * .6f + objectPitch);
            void Add(JollyMesh mesh, Matrix4x4 world, JollyTexture? tex, Vector4 tint) => draws.Add(new(mesh, world, vp, tex, state, tint));
            if (scene == 0 || scene == 1 || scene == 5)
                Add(triangle, Matrix4x4.CreateRotationY(objectYaw) * Matrix4x4.CreateRotationX(objectPitch), scene == 0 ? null : checker, Vector4.One);

            else if (scene == 3 || scene == 4)
            {
                Add(cube, rotation * Matrix4x4.CreateTranslation(-.45f, 0, -.6f), checker, new(1, .4f, .4f, alpha ? .55f : 1));
                Add(cube, rotation * Matrix4x4.CreateTranslation(.45f, 0, .6f), checker, new(.4f, .8f, 1, alpha ? .55f : 1));
            }
            else if (scene == 7)
            {
                int n = Math.Min(10000, (int)Count.Value);
                int side = (int)Math.Ceiling(Math.Pow(n, 1.0 / 3));
                for (int i = 0; i < n; i++)
                    Add(cube, Matrix4x4.CreateScale(.22f) * rotation * Matrix4x4.CreateTranslation((i % side - (side-1)*.5f) * .5f, (i / side % side - (side-1)*.5f) * .5f, -(i / (side*side)) * .5f), checker, Vector4.One);
            }
            else if(scene==8 || scene==9)
                draws.Add(new(cube,rotation,vp,checker,state,Vector4.One,material));
            else if(scene==11) {
                var lit=material with { Diffuse=0, PointLight=new JollyPointLight(new Vector3(2,1,2),new Vector3(1,.1f,.1f),5,(float)PointIntensity.Value), SecondPointLight=new JollyPointLight(new Vector3(-2,1,2),new Vector3(.1f,.4f,1),5,(float)PointIntensity.Value) };
                draws.Add(new(cube,rotation,vp,checker,state,Vector4.One,lit));
            }
            else if(scene==17 && BenchmarkMode.SelectedIndex!=2) {
                int n=Math.Min(10000,(int)Count.Value), side=(int)Math.Ceiling(Math.Sqrt(n));
                for(int i=0;i<n;i++) {
                    var world=Matrix4x4.CreateScale(.12f)*Matrix4x4.CreateTranslation((i%side-side*.5f)*.18f,(i/side-side*.5f)*.18f,0);
                    draws.Add(new(triangle,world,vp,checker,state with { AlphaBlend=false,BlendMode=JollyBlendMode.Opaque },Material:BenchmarkMode.SelectedIndex==0?new JollyMaterial(Lit:false):null));
                }
            }
            else if(scene==12 || scene==17) {
                int n = (int)Count.Value;
                int side = (int)Math.Ceiling(Math.Sqrt(n));
                for (int i=0;i<n;i++) {
                    float x=(i%side-(side-1)*.5f)*.18f, y=(i/side-(side-1)*.5f)*.18f;
                    float z=.3f*MathF.Sin(angle*2+x*3+y*2);
                    streaming.Add(new(new(x-.08f,y-.08f,z),new(0,1),new(1,.3f,.2f,1)),new(new(x+.08f,y-.08f,z),new(1,1),new(.2f,1,.4f,1)),new(new(x,y+.08f,z),new(.5f,0),new(.3f,.5f,1,1)),vp,checker,state);
                }
                draws.AddRange(streaming.Finish());
            }
            else if(scene==13) {
                Add(cube,rotation*Matrix4x4.CreateTranslation(-.4f,0,-.5f),checker,Vector4.One);
                draws.Add(new(cube,rotation*Matrix4x4.CreateTranslation(.4f,0,.5f),vp,checker,state with { BlendMode=(JollyBlendMode)BlendMode.SelectedIndex, AlphaBlend=true, DepthWrite=false },new Vector4(.3f,.7f,1,.5f)));
            }
            else if(scene==15) {
                var secondary=new JollyCamera3D { Position=new(2,2,4) }; var svp=secondary.ViewProjection(1);
                bool clear=previousScene!=scene || PreserveTarget.IsChecked!=true;
                passes.Add(new("demo-a",512,512,[new(cube,rotation,svp,checker,state,new Vector4(1,.3f,.2f,1))],clear,clear,clear));
                passes.Add(new("demo-b",256,256,[new(cube,rotation,svp,checker,state,new Vector4(.2f,.5f,1,1))],clear,clear,clear));
                draws.Add(new(cube,rotation*Matrix4x4.CreateTranslation(-.8f,0,0),vp,State:state,SampleTarget:"demo-a"));
                draws.Add(new(cube,rotation*Matrix4x4.CreateTranslation(.8f,0,0),vp,State:state,SampleTarget:"demo-b"));
            }
            else if(scene==16) {
                var write=new JollyStencilState(1,Front:new(Pass:JollyStencilOperation.Replace));
                var test=new JollyStencilState(1,WriteMask:0,Front:new(Comparison:JollyDepthComparison.Equal));
                draws.Add(new(triangle,Matrix4x4.Identity,vp,State:state with { DepthTest=false,DepthWrite=false,Stencil=write }));
                draws.Add(new(cube,rotation,vp,checker,state with { DepthTest=false,DepthWrite=false,Stencil=test },Vector4.One));
            }
            else if(scene==10 || scene==14) {
                var secondary = new JollyCamera3D { Position = new(2,2,4) };
                offscreen.Add(new(cube,rotation,secondary.ViewProjection(1),checker,new JollyMeshState(),new Vector4(1,.6f,.3f,1),material with { Eye=secondary.Position, Effect=JollyMeshEffect.None }));
                draws.Add(new(cube,rotation,vp,null,state,Vector4.One,material with { Lit=false },true));
            }
            else
                Add(cube, rotation, checker, Vector4.One);

            double buildMs = System.Diagnostics.Stopwatch.GetElapsedTime(buildStart).TotalMilliseconds;
            renderer.SubmitFrame(new JollyRenderFrame(scene == 6 && overlay != null ? [overlay] : [], null, null, draws, offscreen, 256 << TargetSize.SelectedIndex, 256 << TargetSize.SelectedIndex, sortTransparentMeshes: scene != 12 && scene != 13 && scene != 16 && scene != 17, clearOffscreenColour: scene != 14 || previousScene != scene || PreserveTarget.IsChecked != true, clearOffscreenDepth: scene != 14 || previousScene != scene || PreserveTarget.IsChecked != true, targetPasses:passes));
            previousScene = scene;
            var stats = diagnostics.GetSnapshot();
            Stats.Text = $"{GameView.FPS:F0} FPS | {draws.Sum(d => d.Mesh.TriangleCount)} triangles | {draws.Count} batches | {stats.RenderDrawCallCount} GPU calls | {stats.RenderTimeMilliseconds:F2} ms render | {buildMs:F2} ms build | GPU mesh {renderer.GpuMeshMilliseconds:F2} ms (avg {renderer.GpuMeshAverageMilliseconds:F2}, peak {renderer.GpuMeshPeakMilliseconds:F2})";
        }
    }
}