using System.Globalization;
using System.IO;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Jolly2DEngine.Graphics;
using Jolly2DEngine.Rendering.DirectX;

namespace Jolly3DLevelEditor
{
    public partial class MainWindow : Window
    {
        private JollyLevel3D level = new();
        private string? hdrPath;
        private string? savedPath;
        private readonly Stack<(JollyBounds3D[] Boxes, JollyLevelModel[] Models, JollyTerrainData Terrain)> undo = new();
        private readonly Stack<(JollyBounds3D[] Boxes, JollyLevelModel[] Models, JollyTerrainData Terrain)> redo = new();
        private readonly JollyCamera3D camera = new();
        private readonly JollyMesh cube = JollyMesh.CreateCube();
        private readonly JollyTerrain terrain;
        private readonly JollyTerrainData defaultTerrain;
        private bool terrainStroke;
        private readonly JollyEnvironment3D environment = new();
        private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
        private DirectXJollyRenderer? renderer;
        private JollyModel? preview;
        private readonly Dictionary<string, JollyModel> models = new(StringComparer.OrdinalIgnoreCase);
        private bool ModelSelected => selected >= level.Obstacles.Count && selected < level.Obstacles.Count + level.Models.Count;
        private int ModelIndex => selected - level.Obstacles.Count;
        private JollyLevelModel? dragModel;
        private int selected = -1;
        private bool refreshing, closed, dragging;
        private float yaw = .7f, pitch = .75f, distance = 65;
        private double mouseX, mouseY;
        private string mode = "Select";
        private JollyBounds3D dragStart;
        private Vector3 dragDelta;
        private Vector3 activeAxis;
        private Point assetDown;
        private string? dragAsset;

        private Vector3 SelectionCentre => ModelSelected ? level.Models[ModelIndex].Position : (level.Obstacles[selected].Minimum + level.Obstacles[selected].Maximum) / 2;
        private float HandleLength => MathF.Max(.4f, distance * .07f);
        private static readonly Vector3[] Axes = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];
        private static readonly Vector4[] AxisColours = [new(1,.15f,.15f,1), new(.15f,1,.2f,1), new(.2f,.45f,1,1)];

        private JollyBounds3D HandleBounds(Vector3 axis)
        {
            var centre = SelectionCentre + axis * HandleLength * .65f;
            var half = new Vector3(HandleLength * .07f) + axis * HandleLength * .35f;
            return new JollyBounds3D(centre - half, centre + half);
        }

        private Vector2 Project(Vector3 point)
        {
            var clip = Vector4.Transform(new Vector4(point, 1), CameraMatrix());
            return new Vector2((clip.X / clip.W + 1) * GameView.PointerWidth / 2, (1 - clip.Y / clip.W) * GameView.PointerHeight / 2);
        }

        public MainWindow()
        {
            InitializeComponent();
            var samples = new float[65,65];
            for (int z = 0; z < 65; z++)
            for (int x = 0; x < 65; x++)
            {
                samples[x,z] = .55f * MathF.Sin((x-32)*.15f) * MathF.Sin((z-32)*.15f);
            }
            terrain = new JollyTerrain(samples,1);
            defaultTerrain = terrain.Capture();
            Loaded += Ready;
            Closed += (_,_) => { closed = true; timer.Stop(); };
            timer.Tick += (_, _) =>
            {
                try
                {
                    Draw();
                }
                catch (Exception ex)
                {
                    ReportRenderFailure(ex);
                }
            };
            GameView.RenderFailed += ReportRenderFailure;
            GameView.MouseMoved += (x,y) => { mouseX = x; mouseY = y; };
            GameView.MouseButtonDown += Pick;
            GameView.MouseButtonUp += () => { dragging = false; activeAxis = Vector3.Zero; terrainStroke = false; };
            GameView.PointerDragged += Drag;
            GameView.AcceptFileDrops = true;
            GameView.FilesDropped += DropFiles;
            GameView.PointerWheel += delta => distance = System.Math.Clamp(distance*MathF.Pow(.85f,delta/120f),3,150);
            Refresh();
        }
        private bool renderFailureReported;

        private void ReportRenderFailure(Exception ex)
        {
            timer.Stop();
            App.Log(ex.ToString());
            if (closed || renderFailureReported)
            {
                return;
            }
            renderFailureReported = true;
            Stats.Text = "Rendering stopped. See startup.log.";
            MessageBox.Show(this, $"{ex.Message}\n\nLog: {App.LogPath}", "DirectX error");
        }

        private async void Ready(object sender, RoutedEventArgs e)
        {
            try
            {
                App.Log("Waiting for DirectX viewport");
                await GameView.WaitForReadyAsync();
                if (closed) return;
                renderer = GameView.CreateJollyRenderer();
                renderer.ClearColor = System.Windows.Media.Color.FromRgb(100,150,195);
                App.Log("DirectX ready; starting frame submission");
                if (!renderFailureReported) timer.Start();
            }
            catch (Exception ex)
            {
                ReportRenderFailure(ex);
            }
        }
        private Matrix4x4 CameraMatrix()
        {
            camera.Position = camera.Target + distance * new Vector3(MathF.Cos(pitch)*MathF.Sin(yaw),MathF.Sin(pitch),MathF.Cos(pitch)*MathF.Cos(yaw));
            camera.OrthographicHeight = distance;
            return camera.ViewProjection((float)System.Math.Max(1, GameView.PointerWidth)/System.Math.Max(1, GameView.PointerHeight));
        }
        private void Draw()
        {
            if (renderer == null) return;
            var vp = CameraMatrix();
            var material = new JollyMaterial(Eye:camera.Position);
            var draws = new List<JollyMeshDraw> { new(terrain.Mesh,Matrix4x4.Identity,vp,Material:material) };
            for (int i = 0; i < level.Obstacles.Count; i++)
            {
                var box = level.Obstacles[i];
                var world = Matrix4x4.CreateScale(box.Maximum-box.Minimum)*Matrix4x4.CreateTranslation((box.Minimum+box.Maximum)/2);
                draws.Add(new JollyMeshDraw(cube,world,vp,Tint:i==selected?new Vector4(1,.75f,.2f,1):new Vector4(.65f,.55f,.4f,1),Material:material));
            }
            foreach (var item in level.Models)
            {
                if (models.TryGetValue(item.Asset, out var model))
                {
                    draws.AddRange(item.Draws(model, vp, camera.Position).Select(d => selected == level.Obstacles.Count + level.Models.IndexOf(item) ? d with { Tint = (d.Tint ?? Vector4.One) * new Vector4(1, .85f, .55f, 1) } : d));
                }
            }
            if (preview != null)
            {
                var centre = (preview.Minimum+preview.Maximum)/2;
                float scale = 3/MathF.Max(.001f,preview.Maximum.Y-preview.Minimum.Y);
                var world = Matrix4x4.CreateTranslation(-centre.X,-preview.Minimum.Y,-centre.Z)*Matrix4x4.CreateScale(scale);
                draws.AddRange(preview.Draws(world,vp,camera.Position));
            }
            float angle = (float)Sun.Value*MathF.PI/180;
            environment.SunDirection = Vector3.Normalize(new Vector3(MathF.Cos(angle),.8f,MathF.Sin(angle)));
            environment.Ambient = (float)Ambient.Value;
            for (int i = 0; i < draws.Count; i++)
            {
                draws[i] = environment.Illuminate(draws[i]);
            }
            if (Sky.IsChecked == true)
            {
                draws.Insert(0,environment.Sky(camera.Position,vp) with { CastShadow = false });
            }
            if (selected >= 0 && mode != "Terrain" && mode != "Select" && (mode != "Rotate" || ModelSelected))
            {
                for (int i = 0; i < Axes.Length; i++)
                {
                    var bounds = HandleBounds(Axes[i]);
                    var world = Matrix4x4.CreateScale(bounds.Maximum - bounds.Minimum) * Matrix4x4.CreateTranslation((bounds.Minimum + bounds.Maximum) / 2);
                    draws.Add(new JollyMeshDraw(cube, world, vp, Tint: AxisColours[i], Material: material) { CastShadow = false });
                }
            }
            renderer.SubmitFrame(new JollyRenderFrame([],null,null,draws,sortTransparentMeshes:true) { DirectionalShadow = Shadows.IsChecked == true ? JollyDirectionalShadow.CreateCascades(Vector3.Zero,environment.SunDirection) : null });
            Stats.Text = $"DirectX 11 | {GameView.FPS:F0} FPS | Objects: {level.Obstacles.Count} | {mode} | Undo: {undo.Count} | Redo: {redo.Count}";
        }
        private void ImportHeight_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Images (*.png;*.jpg;*.bmp)|*.png;*.jpg;*.bmp" };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                var image = new System.Windows.Media.Imaging.BitmapImage(new Uri(dialog.FileName));
                var current = terrain.Capture();
                var scaled = new System.Windows.Media.Imaging.TransformedBitmap(image, new System.Windows.Media.ScaleTransform((double)current.Width / image.PixelWidth, (double)current.Depth / image.PixelHeight));
                var gray = new System.Windows.Media.Imaging.FormatConvertedBitmap(scaled, System.Windows.Media.PixelFormats.Gray8, null, 0);
                int width = gray.PixelWidth;
                int depth = gray.PixelHeight;
                var pixels = new byte[width * depth];
                gray.CopyPixels(pixels,width,0);
                var data = new JollyTerrainData { Width = width, Depth = depth, Spacing = current.Spacing, Heights = pixels.Select(v => v / 255f * (float)ImportHeight.Value).ToArray(), Colours = Enumerable.Repeat(new Vector4(.24f,.45f,.23f,1),pixels.Length).ToArray() };
                data.Validate();
                Remember();
                terrain.Restore(data);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,ex.Message);
            }
        }

        private void ExportHeight_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "PNG image (*.png)|*.png", DefaultExt = ".png" };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                var data = terrain.Capture();
                float range = (float)ImportHeight.Value;
                byte[] pixels = data.Heights.Select(v => (byte)MathF.Round(System.Math.Clamp(v / range,0,1)*255)).ToArray();
                var image = System.Windows.Media.Imaging.BitmapSource.Create(data.Width,data.Depth,96,96,System.Windows.Media.PixelFormats.Gray8,null,pixels,data.Width);
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
                using var stream = File.Create(dialog.FileName);
                encoder.Save(stream);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,ex.Message);
            }
        }

        private void Sculpt()
        {
            if (GameView.PointerWidth <= 0 || GameView.PointerHeight <= 0 || !Matrix4x4.Invert(CameraMatrix(), out var inverse)) return;
            float x = (float)(2 * mouseX / GameView.PointerWidth - 1);
            float y = (float)(1 - 2 * mouseY / GameView.PointerHeight);
            var a = Vector4.Transform(new Vector4(x,y,0,1),inverse);
            var b = Vector4.Transform(new Vector4(x,y,1,1),inverse);
            var origin = new Vector3(a.X,a.Y,a.Z) / a.W;
            var direction = Vector3.Normalize(new Vector3(b.X,b.Y,b.Z) / b.W - origin);
            for (float t = 0; t < 300; t += .15f)
            {
                var point = origin + direction * t;
                var centre = new Vector2(point.X,point.Z);
                if (centre.X < terrain.Origin.X || centre.Y < terrain.Origin.Y || centre.X > -terrain.Origin.X || centre.Y > -terrain.Origin.Y || point.Y > terrain.HeightAt(point.X,point.Z)) continue;
                if (!terrainStroke)
                {
                    Remember();
                    terrainStroke = true;
                }
                string tool = ((ComboBoxItem)TerrainTool.SelectedItem).Content.ToString()!;
                string paint = ((ComboBoxItem)TerrainPaint.SelectedItem).Content.ToString()!;
                Vector4 colour = paint switch { "Rock" => new(.48f,.48f,.48f,1), "Sand" => new(.76f,.65f,.39f,1), "Dirt" => new(.38f,.23f,.13f,1), _ => new(.24f,.45f,.23f,1) };
                terrain.Brush(centre,(float)BrushRadius.Value,(float)BrushStrength.Value,(float)BrushFalloff.Value,tool,(float)FlattenHeight.Value,colour);
                break;
            }
        }

        private void Pick()
        {
            if (mode == "Terrain")
            {
                terrainStroke = false;
                Sculpt();
                return;
            }
            if (!Matrix4x4.Invert(CameraMatrix(),out var inverse)) return;
            float x = (float)(2*mouseX/GameView.PointerWidth-1);
            float y = (float)(1-2*mouseY/GameView.PointerHeight);
            var a = Vector4.Transform(new Vector4(x,y,0,1),inverse);
            var b = Vector4.Transform(new Vector4(x,y,1,1),inverse);
            var origin = new Vector3(a.X,a.Y,a.Z)/a.W;
            var end = new Vector3(b.X,b.Y,b.Z)/b.W;
            var direction = Vector3.Normalize(end-origin);
            activeAxis = Vector3.Zero;
            if (selected >= 0 && mode != "Terrain" && mode != "Select" && (mode != "Rotate" || ModelSelected))
            {
                float handleHit = 1000;
                foreach (var axis in Axes)
                {
                    if (JollyRaycast3D.Intersect(origin, direction, HandleBounds(axis), handleHit, out float hit))
                    {
                        handleHit = hit;
                        activeAxis = axis;
                    }
                }
                if (activeAxis != Vector3.Zero) return;
            }
            selected = -1;
            float nearest = 1000;
            for (int i = 0; i < level.Obstacles.Count; i++)
            {
                if (JollyRaycast3D.Intersect(origin,direction,level.Obstacles[i],nearest,out float hit))
                {
                    nearest = hit;
                    selected = i;
                }
            }
            for (int i = 0; i < level.Models.Count; i++)
            {
                var item = level.Models[i];
                if (!models.TryGetValue(item.Asset, out var model) || !Matrix4x4.Invert(item.World, out var local)) continue;
                var localOrigin = Vector3.Transform(origin, local);
                var localDirection = Vector3.TransformNormal(direction, local);
                float length = localDirection.Length();
                if (length > 0 && JollyRaycast3D.Intersect(localOrigin, localDirection / length, new JollyBounds3D(model.Minimum, model.Maximum), nearest * length, out float hit))
                {
                    nearest = hit / length;
                    selected = level.Obstacles.Count + i;
                }
            }
            dragging = false;
            dragDelta = Vector3.Zero;
            Refresh();
        }
        private void Drag(int dx,int dy,int buttons)
        {
            if ((buttons & 2) != 0)
            {
                camera.Orthographic = false;
                yaw -= dx*.008f;
                pitch = System.Math.Clamp(pitch+dy*.008f,.02f,1.55f);
                return;
            }
            if ((buttons & 1) != 0 && mode == "Terrain")
            {
                Sculpt();
                return;
            }
            if ((buttons & 1) == 0 || selected < 0 || mode == "Select") return;
            if (!dragging)
            {
                Remember();
                dragModel = ModelSelected ? level.Models[ModelIndex] : null;
                if (!ModelSelected) dragStart = level.Obstacles[selected];
                dragDelta = Vector3.Zero;
                dragging = true;
            }
            float factor = distance/GameView.PointerHeight;
            var right = new Vector3(MathF.Cos(yaw),0,-MathF.Sin(yaw));
            var forward = new Vector3(MathF.Sin(yaw),0,MathF.Cos(yaw));
            if (activeAxis != Vector3.Zero)
            {
                var projected = Project(SelectionCentre + activeAxis * HandleLength) - Project(SelectionCentre);
                float pixels = projected.Length();
                if (pixels > 2) dragDelta += activeAxis * Vector2.Dot(new Vector2(dx, dy), projected / pixels) * HandleLength / pixels;
            }
            else dragDelta += mode == "Move" ? (right*dx+forward*dy)*factor : new Vector3((dx-dy)*factor);
            if (dragModel != null)
            {
                var item = dragModel;
                level.Models[ModelIndex] = mode == "Move" ? item with { Position = Snapped(item.Position + dragDelta) } : mode == "Rotate" ? item with { Rotation = Snapped(item.Rotation + dragDelta * 30, AngleStep, 15) } : item with { Scale = Vector3.Max(new Vector3(.01f), Snapped(item.Scale + dragDelta, ScaleStep, .1f)) };
                Refresh();
                return;
            }
            if (mode == "Rotate") return;
            var centre = (dragStart.Minimum+dragStart.Maximum)/2;
            var size = dragStart.Maximum-dragStart.Minimum;
            if (mode == "Move") centre = Snapped(centre+dragDelta);
            else size = Vector3.Max(new Vector3(.1f),Snapped(size+dragDelta, ScaleStep, .1f));
            level.Obstacles[selected] = new JollyBounds3D(centre-size/2,centre+size/2);
            Refresh();
        }
        private Vector3 Snapped(Vector3 v, TextBox? field = null, float fallback = .5f)
        {
            if (Snap.IsChecked != true) return v;
            float step = float.TryParse((field ?? SnapStep).Text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && float.IsFinite(value) && value >= .0001f ? value : fallback;
            return new Vector3(MathF.Round(v.X / step), MathF.Round(v.Y / step), MathF.Round(v.Z / step)) * step;
        }

        private void AssetDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            assetDown = e.GetPosition(Assets);
            dragAsset = e.OriginalSource is DependencyObject source ? (ItemsControl.ContainerFromElement(Assets, source) as ListBoxItem)?.Content as string : null;
        }

        private void AssetMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed || dragAsset == null) return;
            if ((e.GetPosition(Assets) - assetDown).Length < 6) return;
            string path = dragAsset;
            dragAsset = null;
            DragDrop.DoDragDrop(Assets, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy);
        }

        private void DropFiles(string[] paths, int x, int y)
        {
            if (!Matrix4x4.Invert(CameraMatrix(), out var inverse)) return;
            float nx = 2f * x / GameView.PointerWidth - 1;
            float ny = 1 - 2f * y / GameView.PointerHeight;
            var a = Vector4.Transform(new Vector4(nx, ny, 0, 1), inverse);
            var b = Vector4.Transform(new Vector4(nx, ny, 1, 1), inverse);
            var origin = new Vector3(a.X, a.Y, a.Z) / a.W;
            var direction = Vector3.Normalize(new Vector3(b.X, b.Y, b.Z) / b.W - origin);
            Vector3 position = camera.Target;
            for (float t = 0; t < 300; t += .1f)
            {
                var point = origin + direction * t;
                if (point.Y > terrain.HeightAt(point.X, point.Z)) continue;
                position = point;
                break;
            }
            foreach (string path in paths.Where(p => string.Equals(Path.GetExtension(p), ".glb", StringComparison.OrdinalIgnoreCase)))
            {
                if (!Assets.Items.Contains(path)) Assets.Items.Add(path);
                PlaceModel(path, position);
                position.X += 3;
            }
        }
        private void Refresh()
        {
            refreshing = true;
            Hierarchy.ItemsSource = Enumerable.Range(1,level.Obstacles.Count).Select(i=>$"Building {i:00}").Concat(level.Models.Select(m => m.Name)).ToArray();
            Hierarchy.SelectedIndex = selected;
            if (ModelSelected)
            {
                var item = level.Models[ModelIndex];
                PositionText.Text = Format(item.Position);
                SizeText.Text = Format(item.Scale);
                RotationText.Text = Format(item.Rotation);
                NameText.Text = item.Name;
                MetallicText.Text = item.Metallic.ToString(CultureInfo.InvariantCulture);
                RoughnessText.Text = item.Roughness.ToString(CultureInfo.InvariantCulture);
            }
            else if (selected >= 0 && selected < level.Obstacles.Count)
            {
                var box = level.Obstacles[selected];
                PositionText.Text = Format((box.Minimum+box.Maximum)/2);
                SizeText.Text = Format(box.Maximum-box.Minimum);
            }
            else
            {
                PositionText.Clear();
                SizeText.Clear();
            }
            NameText.IsEnabled = RotationText.IsEnabled = MetallicText.IsEnabled = RoughnessText.IsEnabled = ModelSelected;
            if (!ModelSelected)
            {
                NameText.Clear();
                RotationText.Clear();
                MetallicText.Clear();
                RoughnessText.Clear();
            }
            refreshing = false;
        }
        private void Hierarchy_Changed(object sender,SelectionChangedEventArgs e)
        {
            if (refreshing) return;
            selected = Hierarchy.SelectedIndex;
            Refresh();
        }
        private void Remember()
        {
            undo.Push((level.Obstacles.ToArray(), level.Models.ToArray(), terrain.Capture()));
            redo.Clear();
        }
        private void Restore(Stack<(JollyBounds3D[] Boxes, JollyLevelModel[] Models, JollyTerrainData Terrain)> from,Stack<(JollyBounds3D[] Boxes, JollyLevelModel[] Models, JollyTerrainData Terrain)> to)
        {
            if (from.Count == 0) return;
            to.Push((level.Obstacles.ToArray(), level.Models.ToArray(), terrain.Capture()));
            var snapshot = from.Pop();
            level.Obstacles = snapshot.Boxes.ToList();
            level.Models = snapshot.Models.ToList();
            terrain.Restore(snapshot.Terrain);
            selected = -1;
            Refresh();
        }
        private void Undo_Click(object sender,RoutedEventArgs e) => Restore(undo,redo);
        private void Redo_Click(object sender,RoutedEventArgs e) => Restore(redo,undo);
        private void Mode_Click(object sender,RoutedEventArgs e) => mode = ((Button)sender).Content.ToString() ?? "Select";
        private void View_Click(object sender,RoutedEventArgs e)
        {
            string view = ((Button)sender).Content.ToString() ?? "Perspective";
            camera.Orthographic = view != "Perspective";
            yaw = view == "Side" ? MathF.PI/2 : view == "Perspective" ? .7f : 0;
            pitch = view == "Top" ? 1.569f : view == "Perspective" ? .75f : 0;
        }
        private void Add_Click(object sender,RoutedEventArgs e)
        {
            Remember();
            float x = level.Obstacles.Count*2;
            level.Obstacles.Add(new JollyBounds3D(new Vector3(x-1,0,-1),new Vector3(x+1,2,1)));
            selected = level.Obstacles.Count-1;
            Refresh();
        }
        private void Duplicate_Click(object sender,RoutedEventArgs e)
        {
            if (selected < 0) return;
            Remember();
            if (ModelSelected)
            {
                var item = level.Models[ModelIndex];
                level.Models.Add(item with { Name = item.Name + " copy", Position = item.Position + Vector3.UnitX });
                selected = level.Obstacles.Count + level.Models.Count - 1;
                Refresh();
                return;
            }
            var box = level.Obstacles[selected];
            var offset = Vector3.UnitX*(box.Maximum.X-box.Minimum.X+.5f);
            level.Obstacles.Add(new JollyBounds3D(box.Minimum+offset,box.Maximum+offset));
            selected = level.Obstacles.Count-1;
            Refresh();
        }
        private void Delete_Click(object sender,RoutedEventArgs e)
        {
            if (selected < 0) return;
            Remember();
            if (ModelSelected) level.Models.RemoveAt(ModelIndex);
            else level.Obstacles.RemoveAt(selected);
            selected = -1;
            Refresh();
        }
        private static string Format(Vector3 v) => FormattableString.Invariant($"{v.X:G6}, {v.Y:G6}, {v.Z:G6}");
        private static Vector3 Parse(string text)
        {
            var parts = text.Split(',');
            if (parts.Length != 3) throw new FormatException("Enter three comma-separated numbers.");
            var v = new Vector3(float.Parse(parts[0],CultureInfo.InvariantCulture),float.Parse(parts[1],CultureInfo.InvariantCulture),float.Parse(parts[2],CultureInfo.InvariantCulture));
            if (!float.IsFinite(v.X)||!float.IsFinite(v.Y)||!float.IsFinite(v.Z)) throw new FormatException("Values must be finite.");
            return v;
        }
        private void Apply_Click(object sender,RoutedEventArgs e)
        {
            if (selected < 0) return;
            try
            {
                var centre = Snapped(Parse(PositionText.Text));
                var size = Snapped(Parse(SizeText.Text), ScaleStep, .1f);
                if (size.X<=0||size.Y<=0||size.Z<=0) throw new FormatException("Size must be positive.");
                if (ModelSelected)
                {
                    var rotation = Snapped(Parse(RotationText.Text), AngleStep, 15);
                    float metallic = float.Parse(MetallicText.Text, CultureInfo.InvariantCulture);
                    float roughness = float.Parse(RoughnessText.Text, CultureInfo.InvariantCulture);
                    if (!float.IsFinite(metallic) || !float.IsFinite(roughness) || metallic < -1 || metallic > 1 || roughness < -1 || roughness > 1) throw new FormatException("Material values must be -1 (original) or 0 to 1.");
                    Remember();
                    level.Models[ModelIndex] = level.Models[ModelIndex] with { Name = NameText.Text, Position = centre, Scale = size, Rotation = rotation, Metallic = metallic, Roughness = roughness };
                    Refresh();
                    return;
                }
                Remember();
                level.Obstacles[selected] = new JollyBounds3D(centre-size/2,centre+size/2);
                Refresh();
            }
            catch (Exception ex) { MessageBox.Show(this,ex.Message); }
        }
        private void Open_Click(object sender,RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Jolly level (*.json)|*.json" };
            if (dialog.ShowDialog(this)!=true) return;
            try
            {
                var loaded = JollyLevel3D.Load(dialog.FileName);
                if (renderer == null) return;
                foreach (var item in loaded.Models)
                {
                    if (!models.ContainsKey(item.Asset)) models[item.Asset] = JollyModelLoader.Load(item.Asset, renderer);
                    if (!Assets.Items.Contains(item.Asset)) Assets.Items.Add(item.Asset);
                }
                terrain.Restore(loaded.Terrain ?? defaultTerrain);
                level = loaded;
                savedPath = dialog.FileName;
                var settings = loaded.Settings ?? new JollyLevelSettings();
                SpawnText.Text = Format(settings.PlayerSpawn);
                PatrolText.Text = string.Join(Environment.NewLine, (settings.Patrols ?? new()).Select(route => string.Join("; ", route.Select(v => FormattableString.Invariant($"{v.X}, {v.Y}")))));
                Sky.IsChecked = settings.Sky;
                Shadows.IsChecked = settings.Shadows;
                Sun.Value = settings.SunAzimuth;
                Ambient.Value = settings.Ambient;
                hdrPath = settings.HdrAsset;
                environment.HdrLighting = hdrPath == null ? null : JollyHdrEnvironment.Load(hdrPath);
                undo.Clear();
                redo.Clear();
                selected = -1;
                Refresh();
            }
            catch (Exception ex) { MessageBox.Show(this,ex.Message); }
        }
        private void Save_Click(object sender,RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "Jolly level (*.json)|*.json", DefaultExt = ".json" };
            if (dialog.ShowDialog(this)!=true) return;
            try { SaveScene(dialog.FileName); }
            catch (Exception ex) { MessageBox.Show(this,ex.Message); }
        }
        private void Import_Click(object sender,RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "GLB models (*.glb)|*.glb", Multiselect = true };
            if (dialog.ShowDialog(this)!=true) return;
            foreach (string path in dialog.FileNames)
            {
                if (!Assets.Items.Contains(path)) Assets.Items.Add(path);
            }
        }
        private void Preview_Click(object sender,RoutedEventArgs e)
        {
            if (renderer == null || Assets.SelectedItem is not string path) return;
            try { preview = JollyModelLoader.Load(path,renderer); }
            catch (Exception ex) { MessageBox.Show(this,ex.Message); }
        }
        private void Place_Click(object sender, RoutedEventArgs e)
        {
            if (Assets.SelectedItem is string path) PlaceModel(path, camera.Target);
        }

        private void PlaceModel(string path, Vector3 position)
        {
            if (renderer == null) return;
            try
            {
                if (!models.TryGetValue(path, out var model))
                {
                    model = JollyModelLoader.Load(path, renderer);
                    models[path] = model;
                }
                Remember();
                float scale = 3 / MathF.Max(.001f, model.Maximum.Y - model.Minimum.Y);
                level.Models.Add(new JollyLevelModel(path, Path.GetFileNameWithoutExtension(path), Snapped(position) - Vector3.UnitY * model.Minimum.Y * scale, Vector3.Zero, new Vector3(scale), Vector4.One));
                selected = level.Obstacles.Count + level.Models.Count - 1;
                preview = null;
                Refresh();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); }
        }

        private void Focus_Click(object sender, RoutedEventArgs e)
        {
            if (selected < 0) return;
            camera.Target = ModelSelected ? level.Models[ModelIndex].Position : (level.Obstacles[selected].Minimum + level.Obstacles[selected].Maximum) / 2;
            distance = 10;
        }

        private void ClearPreview_Click(object sender,RoutedEventArgs e) => preview = null;
        private void Hdr_Click(object sender,RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Radiance HDR (*.hdr)|*.hdr" };
            if (dialog.ShowDialog(this)!=true) return;
            try { environment.HdrLighting = JollyHdrEnvironment.Load(dialog.FileName); hdrPath = dialog.FileName; }
            catch (Exception ex) { MessageBox.Show(this,ex.Message); }
        }
        private void ClearHdr_Click(object sender,RoutedEventArgs e)
        {
            environment.HdrLighting = null;
            hdrPath = null;
        }

        private void SaveScene(string path)
        {
            var routes = new List<Vector2[]>();
            foreach (string line in PatrolText.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var route = new List<Vector2>();
                foreach (string pair in line.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var parts = pair.Split(',');
                    if (parts.Length != 2) throw new FormatException("Patrol points require X,Z pairs.");
                    route.Add(new Vector2(float.Parse(parts[0], CultureInfo.InvariantCulture), float.Parse(parts[1], CultureInfo.InvariantCulture)));
                }
                routes.Add(route.ToArray());
            }
            level.Settings = new JollyLevelSettings { PlayerSpawn = Parse(SpawnText.Text), Patrols = routes, Sky = Sky.IsChecked == true, Shadows = Shadows.IsChecked == true, SunAzimuth = (float)Sun.Value, Ambient = (float)Ambient.Value, HdrAsset = hdrPath };
            level.Settings.Validate();
            level.Terrain = terrain.Capture();
            level.Save(path);
            savedPath = path;
        }

        private void Spawn_Click(object sender, RoutedEventArgs e)
        {
            var point = camera.Target;
            point.Y = terrain.HeightAt(point.X, point.Z);
            SpawnText.Text = Format(point);
        }

        private void ResizeTerrain_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Vector3 dimensions = Parse(TerrainDimensions.Text);
                if (dimensions.X != MathF.Truncate(dimensions.X) || dimensions.Y != MathF.Truncate(dimensions.Y) || dimensions.X < 2 || dimensions.X > 257 || dimensions.Y < 2 || dimensions.Y > 257 || dimensions.Z < .1f || dimensions.Z > 100 || !float.IsFinite(dimensions.Z)) throw new ArgumentException("Width and depth must be integers from 2 to 257; spacing must be 0.1 to 100.");
                if (MessageBox.Show(this, "Replace terrain with a flat surface?", "Terrain", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                var data = new JollyTerrain(new float[(int)dimensions.X, (int)dimensions.Y], dimensions.Z).Capture();
                Remember();
                terrain.Restore(data);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); }
        }

        private void Play_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (savedPath == null)
                {
                    Save_Click(sender, e);
                    if (savedPath == null) return;
                }
                else SaveScene(savedPath);
                var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Game executable (Jolly3DGameDemo.exe)|Jolly3DGameDemo.exe" };
                if (dialog.ShowDialog(this) != true) return;
                var info = new System.Diagnostics.ProcessStartInfo(dialog.FileName) { WorkingDirectory = Path.GetDirectoryName(dialog.FileName)!, UseShellExecute = false };
                info.ArgumentList.Add(savedPath);
                System.Diagnostics.Process.Start(info);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); }
        }
    }
}
