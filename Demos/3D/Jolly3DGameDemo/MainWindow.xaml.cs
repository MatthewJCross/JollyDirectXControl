using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Jolly2DEngine.Core;
using Jolly2DEngine.Graphics;
using Jolly2DEngine.Rendering.DirectX;

namespace Jolly3DGameDemo
{
    public partial class MainWindow : Window
    {
        private sealed class DemoLoop(Action tick) : JollyGame
        {
            protected override void OnUpdate(JollyGameTime gameTime) => tick();
        }
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);
        private bool Down(int key) => IsActive && (GetAsyncKeyState(key) & 0x8000) != 0;
        private readonly JollyCharacterController player = new();
        private readonly JollyThirdPersonCamera follow = new();
        private readonly JollyTerrain terrain;
        private readonly JollyTerrainData defaultTerrain;
        private readonly JollyScene3D scene;
        private readonly List<JollyAnimationController> npcAnimations = new();
        private bool cameraCollision = true;
        private readonly JollyEnvironment3D environment = new();
        private readonly JollyMesh cube = JollyMesh.CreateCube();
        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        private DirectXJollyRenderer? renderer;
        private List<(JollyLevelModel Item, JollyModel Model)> placedModels = new();
        private DemoLoop? loop;
        private JollyModel? model;
        private JollyAnimationController? animation;
        private Matrix4x4 normalization;
        private int idle = -1, walk = -1, run = -1, pending;
        private bool closed, jumpHeld, cameraHeld, spawnHeld;
        private double last;
        private Vector3 spawn;
        public MainWindow()
        {
            InitializeComponent();
            var samples = new float[65,65];
            for (int z = 0; z < 65; z++)
            for (int x = 0; x < 65; x++)
                samples[x,z] = .55f * MathF.Sin((x-32)*.15f) * MathF.Sin((z-32)*.15f);
            terrain = new JollyTerrain(samples,1);
            defaultTerrain = terrain.Capture();
            scene = new JollyScene3D(terrain);
            for (int i = 0; i < 6; i++)
            {
                float x = -15 + i * 6;
                scene.Agents.Add(new JollyPatrolAgent(terrain, new Vector2(x,12), new Vector2(x,20), new Vector2(x+2,20), new Vector2(x+2,12)));
            }
            foreach (var p in new Vector2[] { new(4,4),new(-5,-4),new(8,-6),new(-8,7),new(0,-9) })
            {
                float y = terrain.HeightAt(p.X,p.Y);
                scene.Obstacles.Add(new JollyBounds3D(new Vector3(p.X-1,y-.2f,p.Y-1),new Vector3(p.X+1,y+2,p.Y+1)));
            }
            player.Reset(Vector3.Zero);
            Loaded += Ready;
            Closed += (_,_) => { closed = true; (loop as IDisposable)?.Dispose(); };
            GameView.PointerDragged += (dx,dy,buttons) =>
            {
                if ((buttons & 2) == 0) return;
                follow.Yaw -= dx*.008f;
                follow.Pitch = System.Math.Clamp(follow.Pitch + dy*.008f,-.2f,1.2f);
            };
            GameView.PointerWheel += delta => follow.Distance = System.Math.Clamp(follow.Distance*MathF.Pow(.85f,delta/120f),2,20);
        }
        private async void Ready(object sender, RoutedEventArgs e)
        {
            await GameView.WaitForReadyAsync();
            if (closed) return;
            renderer = GameView.CreateJollyRenderer();
            renderer.ClearColor = System.Windows.Media.Color.FromRgb(100,150,195);
            loop = new DemoLoop(() =>
            {
                if (Interlocked.Exchange(ref pending,1) != 0) return;
                Dispatcher.BeginInvoke(DispatcherPriority.Render,new Action(() =>
                {
                    try { if (!closed) Draw(); }
                    finally { Volatile.Write(ref pending,0); }
                }));
            }) { GameLoopFPS = 60 };
            loop.Start();
            string[] args = Environment.GetCommandLineArgs();
            if (args.Length > 1) LoadLevel(args[1]);
        }
        private void Open_Click(object sender,RoutedEventArgs e)
        {
            if (renderer == null) return;
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "GLB models (*.glb)|*.glb" };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                var loaded = JollyModelLoader.Load(dialog.FileName,renderer);
                var center = (loaded.Minimum+loaded.Maximum)*.5f;
                float scale = 1.8f / MathF.Max(.0001f,loaded.Maximum.Y-loaded.Minimum.Y);
                normalization = Matrix4x4.CreateTranslation(-center.X,-loaded.Minimum.Y,-center.Z)*Matrix4x4.CreateScale(scale);
                model = loaded;
                animation = new JollyAnimationController(loaded);
                npcAnimations.Clear();
                foreach (var agent in scene.Agents)
                {
                    npcAnimations.Add(new JollyAnimationController(loaded));
                }
                int Find(string name) => Enumerable.Range(0,loaded.Animations.Count).FirstOrDefault(i => loaded.Animations[i].Name.Contains(name,StringComparison.OrdinalIgnoreCase),-1);
                idle = Find("idle");
                walk = Find("walk");
                run = Find("run");
                if (walk < 0 && loaded.Animations.Count > 0) walk = 0;
                if (run < 0) run = walk;
            }
            catch (Exception ex) { System.Windows.MessageBox.Show(this,ex.Message,"Model loading failed"); }
        }
        private void HdrLighting_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Radiance HDR (*.hdr)|*.hdr" };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }
            try
            {
                environment.HdrLighting = JollyHdrEnvironment.Load(dialog.FileName);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(this, ex.Message, "HDR loading failed");
            }
        }
        private void ClearHdr_Click(object sender, RoutedEventArgs e)
        {
            environment.HdrLighting = null;
        }
        private void SkyTexture_Click(object sender, RoutedEventArgs e)
        {
            if (renderer == null)
            {
                return;
            }
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Panorama images (*.png;*.jpg)|*.png;*.jpg" };
            if (dialog.ShowDialog(this) == true)
            {
                try
                {
                    environment.SkyTexture = renderer.LoadTexture(dialog.FileName);
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show(this,ex.Message);
                }
            }
        }
        private void OpenLevel_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Jolly level (*.json)|*.json" };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }
            LoadLevel(dialog.FileName);
        }

        private void LoadLevel(string path)
        {
            try
            {
                var level = JollyLevel3D.Load(path);
                if (renderer == null) return;
                var cache = new Dictionary<string, JollyModel>(StringComparer.OrdinalIgnoreCase);
                var loadedModels = new List<(JollyLevelModel Item, JollyModel Model)>();
                foreach (var item in level.Models)
                {
                    if (!cache.TryGetValue(item.Asset, out var asset))
                    {
                        asset = JollyModelLoader.Load(item.Asset, renderer);
                        cache[item.Asset] = asset;
                    }
                    loadedModels.Add((item, asset));
                }
                terrain.Restore(level.Terrain ?? defaultTerrain);
                scene.InvalidateNavigation();
                placedModels = loadedModels;
                scene.Physics.Bodies.Clear();
                scene.Obstacles.Clear();
                scene.Obstacles.AddRange(level.Obstacles);
                var settings = level.Settings;
                spawn = settings?.PlayerSpawn ?? Vector3.Zero;
                player.Reset(spawn);
                if (settings != null)
                {
                    SkyEnabled.IsChecked = settings.Sky;
                    MapShadows.IsChecked = settings.Shadows;
                    SunAngle.Value = settings.SunAzimuth;
                    AmbientLevel.Value = settings.Ambient;
                    environment.HdrLighting = settings.HdrAsset == null ? null : JollyHdrEnvironment.Load(settings.HdrAsset);
                    if (settings.Patrols != null)
                    {
                        scene.Agents.Clear();
                        npcAnimations.Clear();
                        foreach (var route in settings.Patrols)
                        {
                            scene.Agents.Add(new JollyPatrolAgent(terrain, route));
                            if (model != null) npcAnimations.Add(new JollyAnimationController(model));
                        }
                    }
                }
                foreach (var agent in scene.Agents)
                {
                    agent.InvalidatePath();
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(this,ex.Message);
            }
        }
        private void CameraCollision_Click(object sender, RoutedEventArgs e)
        {
            cameraCollision = CameraCollision.IsChecked == true;
        }
        private void Reset_Click(object sender,RoutedEventArgs e)
        {
            player.Reset(spawn);
            follow.Yaw = 0;
            follow.Pitch = .35f;
            follow.Distance = 6;
            follow.FirstPerson = false;
        }
        private void Draw()
        {
            if (renderer == null) return;
            double now = clock.Elapsed.TotalSeconds;
            float dt = (float)System.Math.Clamp(now-last,0,.05);
            last = now;
            var movement = follow.Movement((Down(0x44)?1:0)-(Down(0x41)?1:0),(Down(0x57)?1:0)-(Down(0x53)?1:0));
            bool running = Down(0x10);
            bool jump = Down(0x20);
            bool camera = Down(0x43);
            if (camera && !cameraHeld) follow.FirstPerson = !follow.FirstPerson;
            cameraHeld = camera;
            player.Update(movement,running,jump && !jumpHeld,dt,terrain,scene.Obstacles);
            jumpHeld = jump;
            bool spawn = Down(0x42);
            if (spawn && !spawnHeld && scene.Physics.Bodies.Count < 128)
            {
                scene.Physics.Bodies.Add(new JollyRigidBody3D(player.Position + Vector3.UnitY * 4, new Vector3(.35f)) { AngularVelocity = new Vector3(1, 2, .5f) });
            }
            spawnHeld = spawn;
            var simulationTimer = System.Diagnostics.Stopwatch.StartNew();
            scene.Update(dt);
            double simulationMs = simulationTimer.Elapsed.TotalMilliseconds;
            follow.Update(player.Position, cameraCollision ? scene : null);
            var eye = follow.Camera.Position;
            var vp = follow.Camera.ViewProjection((float)(System.Math.Max(1,GameView.ActualWidth)/System.Math.Max(1,GameView.ActualHeight)));
            var material = new JollyMaterial(Eye:eye);
            var draws = new List<JollyMeshDraw> { new(terrain.Mesh,Matrix4x4.Identity,vp,Material:material) };
            foreach (var o in scene.Obstacles)
                draws.Add(new JollyMeshDraw(cube,Matrix4x4.CreateScale(o.Maximum-o.Minimum)*Matrix4x4.CreateTranslation((o.Minimum+o.Maximum)*.5f),vp,Tint:new Vector4(.65f,.55f,.4f,1),Material:material));
            foreach (var item in placedModels)
            {
                draws.AddRange(item.Item.Draws(item.Model, vp, eye));
            }
            foreach (var body in scene.Physics.Bodies)
            {
                draws.Add(new JollyMeshDraw(cube, Matrix4x4.CreateScale(body.HalfExtents * 2) * Matrix4x4.CreateFromQuaternion(body.Orientation) * Matrix4x4.CreateTranslation(body.Position), vp, Tint: new Vector4(.9f,.25f,.2f,1), Material: material));
            }
            if (animation != null && model != null)
            {
                animation.Play(movement.LengthSquared() < .001f ? idle : running ? run : walk,.2f);
                animation.Update(dt);
                if (!follow.FirstPerson) draws.AddRange(model.Draws(normalization*Matrix4x4.CreateRotationY(player.Heading)*Matrix4x4.CreateTranslation(player.Position),vp,eye,animation:animation.Clip,time:animation.Time,previous:animation.PreviousClip,previousTime:animation.PreviousTime,previousWeight:animation.PreviousWeight,gpuSkinning:true));
            }
            else if (!follow.FirstPerson)
                draws.Add(new JollyMeshDraw(cube,Matrix4x4.CreateScale(.7f,1.8f,.7f)*Matrix4x4.CreateTranslation(player.Position+Vector3.UnitY*.9f),vp,Tint:new Vector4(.3f,.7f,1,1),Material:material));
            for (int i = 0; i < scene.Agents.Count; i++)
            {
                var agent = scene.Agents[i];
                var world = Matrix4x4.CreateRotationY(agent.Character.Heading) * Matrix4x4.CreateTranslation(agent.Character.Position);
                if (model != null && i < npcAnimations.Count)
                {
                    var controller = npcAnimations[i];
                    controller.Play(agent.Moving ? walk : idle, .2f);
                    controller.Update(dt);
                    var modelWorld = normalization * world;
                    int lod = controller.SelectLod(model.Minimum, model.Maximum, modelWorld, follow.Camera, (float)System.Math.Max(1, GameView.ActualHeight));
                    draws.AddRange(controller.DrawThrottled(modelWorld, vp, eye, Vector3.Distance(eye, agent.Character.Position), lod));
                }
                else
                {
                    draws.Add(new JollyMeshDraw(cube, Matrix4x4.CreateScale(.7f,1.8f,.7f) * Matrix4x4.CreateTranslation(Vector3.UnitY*.9f) * world, vp, Tint: new Vector4(.9f,.5f,.2f,1), Material: material));
                }
            }
            environment.SkyEnabled = SkyEnabled.IsChecked == true;
            environment.ContactShadows = ShadowsEnabled.IsChecked == true;
            float angle = (float)SunAngle.Value * MathF.PI / 180;
            environment.SunDirection = Vector3.Normalize(new Vector3(MathF.Cos(angle), .8f, MathF.Sin(angle)));
            environment.Ambient = (float)AmbientLevel.Value;
            for (int i = 0; i < draws.Count; i++)
            {
                draws[i] = environment.Illuminate(draws[i]);
            }
            if (environment.SkyEnabled)
            {
                draws.Insert(0, environment.Sky(eye, vp) with { CastShadow = false });
            }
            if (environment.ContactShadows && MapShadows.IsChecked != true)
            {
                draws.Add(environment.ContactShadow(terrain, player.Position, vp));
                foreach (var agent in scene.Agents)
                {
                    draws.Add(environment.ContactShadow(terrain, agent.Character.Position, vp));
                }
            }
            bool hit = scene.Raycast(eye, Vector3.Normalize(follow.Camera.Target - eye), 100, out float hitDistance);
            renderer.SubmitFrame(new JollyRenderFrame([],null,null,draws,sortTransparentMeshes:true) { DirectionalShadow = MapShadows.IsChecked == true ? JollyDirectionalShadow.CreateCascades(player.Position, environment.SunDirection) : null });
            Stats.Text = $"DirectX 11 | {GameView.FPS:F0} FPS | {player.Position:F2} | {(player.Grounded ? "Grounded" : "Airborne")} | {(follow.FirstPerson ? "First person" : "Third person")} | {draws.Count} mesh draws | {scene.Agents.Count} NPCs | Bodies: {scene.Physics.Bodies.Count} | Sim: {simulationMs:F2} ms | Ray: {(hit ? hitDistance.ToString("F2") : "clear")}";
        }
    }
}
