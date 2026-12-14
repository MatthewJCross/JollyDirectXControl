using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Jolly2DEngine.Core;
using Jolly2DEngine.Graphics;
using Jolly2DEngine.Rendering.DirectX;

namespace JollyOutpost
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
        private readonly OutpostVisuals visuals = new();
        private readonly Dictionary<string, JollyModel> assetModels = new(StringComparer.OrdinalIgnoreCase);
        private bool defaultOutpost = true;
        private bool powerRestored;
        private readonly List<(string Name, Vector3 Position, Vector3 Size, float Heading)> colony = new();
        private JollyTexture? groundTexture;
        private bool overview, overviewHeld;
        private readonly List<(string Name, Vector3 Position, Vector3 Size, float Heading)> detail = new();
        private readonly JollyCamera3D overviewCamera = new() { Position = new Vector3(32, 36, 38), Target = new Vector3(0, 0, -5), FieldOfView = .85f };
        private float playerPhase;
        private float npcPhase;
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
            var samples = new float[129,129];
            for (int z = 0; z < 129; z++)
            {
                for (int x = 0; x < 129; x++)
                {
                    float radius = MathF.Sqrt((x-64)*(x-64)+(z-64)*(z-64));
                    float ridge = System.Math.Clamp((radius-24)/24,0,1);
                    samples[x,z] = ridge * (6 + 4*MathF.Sin(x*.16f)*MathF.Cos(z*.13f) + 1.4f*MathF.Sin(x*.71f)*MathF.Cos(z*.63f));
                }
            }
            terrain = new JollyTerrain(samples,1);
            var painted = terrain.Capture();
            var random = new Random(42);
            for (int i = 0; i < painted.Colours.Length; i++)
            {
                float shade = .92f + .08f * random.NextSingle();
                painted.Colours[i] = new Vector4(shade, shade, shade, 1);
            }
            terrain.Restore(painted);
            defaultTerrain = terrain.Capture();
            scene = new JollyScene3D(terrain);
            BuildColony();
            BuildDetail();
            for (int i = 0; i < 4; i++)
            {
                scene.Agents.Add(new JollyPatrolAgent(terrain, new Vector2(-12+i*8, 5), new Vector2(-12+i*8, 12)));
            }
            spawn = new Vector3(0,0,20);
            player.Reset(spawn);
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
        private void Place(string name, float x, float z, float width, float height, float depth, float heading = 0, bool solid = false)
        {
            float y = terrain.HeightAt(x, z);
            colony.Add(("Space/" + name + ".glb", new Vector3(x, y, z), new Vector3(width, height, depth), heading));
            if (solid)
            {
                AddBlock(x, y, z, width, height, depth);
            }
        }

        private void BuildColony()
        {
            Place("hangar_roundGlass", 0, -17, 12, 7, 12, solid: true);
            Place("hangar_largeB", -13, -10, 10, 5, 9, solid: true);
            Place("hangar_roundA", 13, -10, 10, 5, 9, solid: true);
            Place("corridor_window", -6.5f, -10, 3, 3, 5, solid: true);
            Place("corridor_window", 6.5f, -10, 3, 3, 5, solid: true);
            Place("corridor_detailed", 0, -8, 4, 3, 6, solid: true);
            Place("hangar_smallB", -17, 2, 6, 4, 6, solid: true);
            Place("hangar_smallA", 17, 2, 6, 4, 6, solid: true);
            Place("satelliteDish_large", -20, -15, 5, 7, 5, solid: true);
            Place("satelliteDish_detailed", 20, -15, 4, 5, 4, solid: true);
            Place("machine_generatorLarge", 8, 2, 3, 3, 3, solid: true);
            Place("machine_barrelLarge", 13, 5, 3, 4, 3, solid: true);
            Place("machine_wireless", -8, 2, 2, 3, 2, solid: true);
            Place("platform_large", -12, 13, 11, .35f, 11);
            Place("craft_cargoB", -12, 13, 6, 3, 6);
            Place("rover", 11, 13, 3, 2, 4, solid: true);
            Place("barrels", 17, 8, 2, 2, 2, solid: true);
            Place("structure_detailed", -20, 9, 3, 5, 3, solid: true);
            Place("machine_barrelLarge", 19, -4, 2, 4, 2, solid: true);
            Place("machine_generator", 12, 2, 2, 2, 2, solid: true);
            Place("satelliteDish", -9, -20, 3, 4, 3, solid: true);
            Place("craft_speederA", -19, 16, 3, 1.5f, 4);
            Place("platform_small", 11, 13, 5, .15f, 6);
            Place("machine_wirelessCable", 19, 12, 2, 2, 2, solid: true);
            var random = new Random(170);
            for (int i = 0; i < 110; i++)
            {
                float x = random.NextSingle() * 110 - 55;
                float z = random.NextSingle() * 110 - 55;
                if (MathF.Abs(x) < 24 && MathF.Abs(z) < 25) continue;
                float size = .6f + random.NextSingle() * 3;
                string name = i % 5 == 0 ? "rock_crystalsLargeA" : i % 2 == 0 ? "rock_largeA" : "rock_largeB";
                Place(name, x, z, size, size * .9f, size, random.NextSingle() * MathF.Tau);
            }
        }

        private void BuildDetail()
        {
            var random = new Random(501);
            for (int i = 0; i < 220; i++)
            {
                float x = random.NextSingle() * 54 - 27;
                float z = random.NextSingle() * 54 - 27;
                if (MathF.Abs(x) < 3 || scene.Obstacles.Any(o => x > o.Minimum.X - 1 && x < o.Maximum.X + 1 && z > o.Minimum.Z - 1 && z < o.Maximum.Z + 1))
                {
                    continue;
                }
                if (colony.Any(o => MathF.Abs(x - o.Position.X) < o.Size.X * .5f + 1 && MathF.Abs(z - o.Position.Z) < o.Size.Z * .5f + 1))
                {
                    continue;
                }
                float size = .15f + random.NextSingle() * .65f;
                string name = i % 3 == 0 ? "rock_crystals" : i % 2 == 0 ? "rocks_smallA" : "rocks_smallB";
                detail.Add(("Space/" + name + ".glb", new Vector3(x, terrain.HeightAt(x, z), z), new Vector3(0, size, 0), random.NextSingle() * MathF.Tau));
            }
        }

        private void AddBlock(float x, float y, float z, float width, float height, float depth)
        {
            scene.Obstacles.Add(new JollyBounds3D(new Vector3(x-width/2,y,z-depth/2),new Vector3(x+width/2,y+height,z+depth/2)));
        }

        private async void Ready(object sender, RoutedEventArgs e)
        {
            await GameView.WaitForReadyAsync();
            if (closed) return;
            renderer = GameView.CreateJollyRenderer();
            LoadOutpostAssets();
            groundTexture = renderer.LoadTexture(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Ground.png"));
            environment.SkyTexture = renderer.LoadTexture(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "AlienSky.png"));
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
                defaultOutpost = false;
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
        private void LoadOutpostAssets()
        {
            if (renderer == null) return;
            var failures = new List<string>();
            foreach (string name in colony.Concat(detail).Select(item => item.Name).Concat(new[] { "Space/astronautA.glb", "Space/astronautB.glb" }).Distinct())
            {
                try
                {
                    assetModels[name] = JollyModelLoader.Load(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", name), renderer);
                }
                catch (Exception ex)
                {
                    failures.Add(name + ": " + ex.Message);
                }
            }
            if (failures.Count > 0) System.Windows.MessageBox.Show(this, string.Join(Environment.NewLine, failures), "Outpost asset loading");
        }

        private bool DrawAsset(List<JollyMeshDraw> draws, string name, Vector3 position, Vector3 size, float heading, Matrix4x4 vp, Vector3 eye)
        {
            if (!assetModels.TryGetValue(name, out var asset)) return false;
            Vector3 extent = Vector3.Max(asset.Maximum - asset.Minimum, new Vector3(.0001f));
            Vector3 center = (asset.Minimum + asset.Maximum) * .5f;
            Vector3 scale = size.X == 0 ? new Vector3(size.Y / extent.Y) : size / extent;
            Matrix4x4 world = Matrix4x4.CreateTranslation(-center.X, -asset.Minimum.Y, -center.Z) * Matrix4x4.CreateScale(scale) * Matrix4x4.CreateRotationY(heading) * Matrix4x4.CreateTranslation(position);
            foreach (var draw in asset.Draws(world, vp, eye))
            {
                draws.Add(defaultOutpost && draw.Pbr is { } pbr ? draw with { Pbr = pbr with { Metallic = System.Math.Min(pbr.Metallic, .15f), Roughness = System.Math.Max(pbr.Roughness, .55f) } } : draw);
            }
            return true;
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
            bool overviewKey = Down(0x56);
            if (overviewKey && !overviewHeld) overview = !overview;
            overviewHeld = overviewKey;
            var activeCamera = overview ? overviewCamera : follow.Camera;
            var eye = activeCamera.Position;
            var vp = activeCamera.ViewProjection((float)(System.Math.Max(1,GameView.ActualWidth)/System.Math.Max(1,GameView.ActualHeight)));
            var material = new JollyMaterial(Eye:eye);
            var draws = new List<JollyMeshDraw> { new(terrain.Mesh, Matrix4x4.Identity, vp, Texture: defaultOutpost ? groundTexture : null, State: new JollyMeshState(LinearFilter: true, Address: JollyTextureAddress.Wrap), Material: material) { Pbr = new JollyPbrMaterial(Metallic: 0, Roughness: .95f) } };
            if (defaultOutpost)
            {
                foreach (var item in colony)
                {
                    DrawAsset(draws, item.Name, item.Position, item.Size, item.Heading, vp, eye);
                }
                if (GroundDetail.IsChecked == true)
                {
                    foreach (var item in detail)
                    {
                        if (Vector3.DistanceSquared(eye, item.Position) < (overview ? 10000 : 900))
                        {
                            DrawAsset(draws, item.Name, item.Position, item.Size, item.Heading, vp, eye);
                        }
                    }
                }
                if (Down(0x45) && Vector3.Distance(player.Position, new Vector3(8, 0, 2)) < 3.5f)
                {
                    powerRestored = true;
                }
            }
            else
            {
                foreach (var obstacle in scene.Obstacles)
                {
                    visuals.Building(draws, obstacle.Minimum, obstacle.Maximum, vp, material);
                }
            }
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
            {
                bool moving = movement.LengthSquared() > .001f;
                if (moving) playerPhase += dt * (running ? 12 : 7);
                if (!DrawAsset(draws, "Space/astronautA.glb", player.Position, new Vector3(0, 1.8f, 0), player.Heading, vp, eye))
                visuals.Character(draws, Matrix4x4.CreateRotationY(player.Heading) * Matrix4x4.CreateTranslation(player.Position), vp, material, playerPhase, moving && player.Grounded ? (running ? .65f : .4f) : 0, false);
            }
            npcPhase += dt * 7;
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
                    if (!DrawAsset(draws, "Space/astronautB.glb", agent.Character.Position, new Vector3(0, 1.8f, 0), agent.Character.Heading, vp, eye))
                    visuals.Character(draws, world, vp, material, npcPhase + i * 1.3f, agent.Moving ? .4f : 0, true);
                }
            }
            environment.SkyEnabled = SkyEnabled.IsChecked == true;
            environment.ContactShadows = ShadowsEnabled.IsChecked == true;
            float angle = (float)SunAngle.Value * MathF.PI / 180;
            environment.SunDirection = Vector3.Normalize(new Vector3(MathF.Cos(angle), .8f, MathF.Sin(angle)));
            environment.Ambient = (float)AmbientLevel.Value;
            environment.Diffuse = (float)SunIntensity.Value;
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
            bool hit = scene.Raycast(eye, Vector3.Normalize(activeCamera.Target - eye), 100, out float hitDistance);
            renderer.SubmitFrame(new JollyRenderFrame([],null,null,draws,sortTransparentMeshes:true) { DirectionalShadow = MapShadows.IsChecked == true ? JollyDirectionalShadow.CreateCascades(overview ? overviewCamera.Target : player.Position, environment.SunDirection) with { Strength = (float)ShadowStrength.Value } : null });
            Stats.Text = (defaultOutpost ? (powerRestored ? "Power restored | " : "Mission: restore generator (E nearby) | ") : "") + $"DirectX 11 | {GameView.FPS:F0} FPS | {player.Position:F2} | {(player.Grounded ? "Grounded" : "Airborne")} | {(overview ? "Overview" : follow.FirstPerson ? "First person" : "Third person")} | {draws.Count} mesh draws | {scene.Agents.Count} NPCs | Bodies: {scene.Physics.Bodies.Count} | Sim: {simulationMs:F2} ms | Ray: {(hit ? hitDistance.ToString("F2") : "clear")}";
        }
    }
}
