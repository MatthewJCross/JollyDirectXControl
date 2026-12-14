using System.Numerics;

namespace Jolly2DEngine.Graphics
{
    public readonly record struct JollyBounds3D(Vector3 Minimum, Vector3 Maximum)
    {
        public bool Intersects(JollyBounds3D other)
        {
            return Minimum.X < other.Maximum.X && Maximum.X > other.Minimum.X && Minimum.Y < other.Maximum.Y && Maximum.Y > other.Minimum.Y && Minimum.Z < other.Maximum.Z && Maximum.Z > other.Minimum.Z;
        }
    }

    public sealed class JollyTerrain
    {
        private float[,] heights;
        private Vector4[,] colours;
        public float Spacing { get; private set; }
        public Vector2 Origin { get; private set; }
        public JollyMesh Mesh { get; private set; } = null!;

        public JollyTerrain(float[,] samples, float spacing)
        {
            if (samples.GetLength(0) < 2 || samples.GetLength(1) < 2 || !float.IsFinite(spacing) || spacing <= 0) throw new ArgumentException("Invalid terrain.");
            heights = (float[,])samples.Clone();
            colours = new Vector4[samples.GetLength(0), samples.GetLength(1)];
            for (int z = 0; z < samples.GetLength(1); z++)
                for (int x = 0; x < samples.GetLength(0); x++)
                    colours[x,z] = new Vector4(.24f,.45f,.23f,1);
            Spacing = spacing;
            Rebuild();
        }

        private void Rebuild()
        {
            float spacing = Spacing;
            int width = heights.GetLength(0);
            int depth = heights.GetLength(1);
            Origin = new Vector2(-(width - 1) * spacing / 2, -(depth - 1) * spacing / 2);
            var vertices = new List<JollyVertex3D>();
            var indices = new List<uint>();
            for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
            {
                float dx = heights[System.Math.Min(x + 1, width - 1), z] - heights[System.Math.Max(x - 1, 0), z];
                float dz = heights[x, System.Math.Min(z + 1, depth - 1)] - heights[x, System.Math.Max(z - 1, 0)];
                var normal = Vector3.Normalize(new Vector3(-dx, 2 * spacing, -dz));
                float shade = ((x + z) % 2 == 0) ? .95f : 1f;
                vertices.Add(new JollyVertex3D(new Vector3(Origin.X + x * spacing, heights[x,z], Origin.Y + z * spacing), new Vector2(x,z), colours[x,z] * new Vector4(shade,shade,shade,1), normal));
                if (x == width - 1 || z == depth - 1) continue;
                uint a = (uint)(z * width + x);
                uint b = a + (uint)width;
                indices.AddRange([a,b,a+1,a+1,b,b+1]);
            }
            Mesh = new JollyMesh(vertices, indices);
        }

        public JollyTerrainData Capture()
        {
            int width = heights.GetLength(0);
            int depth = heights.GetLength(1);
            var data = new JollyTerrainData { Width = width, Depth = depth, Spacing = Spacing, Heights = new float[width * depth], Colours = new Vector4[width * depth] };
            for (int z = 0; z < depth; z++)
                for (int x = 0; x < width; x++)
                {
                    data.Heights[z * width + x] = heights[x,z];
                    data.Colours[z * width + x] = colours[x,z];
                }
            return data;
        }

        public void Restore(JollyTerrainData data)
        {
            data.Validate();
            heights = new float[data.Width,data.Depth];
            colours = new Vector4[data.Width,data.Depth];
            Spacing = data.Spacing;
            for (int z = 0; z < data.Depth; z++)
                for (int x = 0; x < data.Width; x++)
                {
                    heights[x,z] = data.Heights[z * data.Width + x];
                    colours[x,z] = data.Colours[z * data.Width + x];
                }
            Rebuild();
        }

        public void Brush(Vector2 centre, float radius, float strength, float falloff, string mode, float target, Vector4 colour)
        {
            var original = (float[,])heights.Clone();
            int width = heights.GetLength(0);
            int depth = heights.GetLength(1);
            for (int z = 0; z < depth; z++)
                for (int x = 0; x < width; x++)
                {
                    float distance = Vector2.Distance(centre, Origin + new Vector2(x,z) * Spacing);
                    if (distance >= radius) continue;
                    float weight = MathF.Pow(1 - distance / radius, falloff) * strength;
                    float old = original[x,z];
                    float average = (original[System.Math.Max(0,x-1),z] + original[System.Math.Min(width-1,x+1),z] + original[x,System.Math.Max(0,z-1)] + original[x,System.Math.Min(depth-1,z+1)]) / 4;
                    heights[x,z] = System.Math.Clamp(mode switch { "Raise" => old + weight, "Lower" => old - weight, "Flatten" => old + (target-old)*System.Math.Clamp(weight,0,1), "Smooth" => old + (average-old)*System.Math.Clamp(weight,0,1), _ => old }, -1000,1000);
                    if (mode == "Paint") colours[x,z] = Vector4.Lerp(colours[x,z],colour,System.Math.Clamp(weight,0,1));
                }
            Rebuild();
        }

        public Vector2 ClampPosition(Vector2 p, float margin)
        {
            return Vector2.Clamp(p, Origin + new Vector2(margin), -Origin - new Vector2(margin));
        }

        public float HeightAt(float x, float z)
        {
            float u = System.Math.Clamp((x - Origin.X) / Spacing, 0, heights.GetLength(0) - 1);
            float v = System.Math.Clamp((z - Origin.Y) / Spacing, 0, heights.GetLength(1) - 1);
            int i = System.Math.Min((int)u, heights.GetLength(0) - 2);
            int j = System.Math.Min((int)v, heights.GetLength(1) - 2);
            float a = u - i;
            float b = v - j;
            return a+b <= 1 ? heights[i,j] + a*(heights[i+1,j]-heights[i,j]) + b*(heights[i,j+1]-heights[i,j]) : heights[i+1,j+1] + (1-a)*(heights[i,j+1]-heights[i+1,j+1]) + (1-b)*(heights[i+1,j]-heights[i+1,j+1]);
        }
    }

    public sealed class JollyCharacterController
    {
        public Vector3 Position { get; private set; }
        public float Heading { get; private set; }
        public bool Grounded { get; private set; } = true;
        public float Radius { get; set; } = .35f;
        public float Height { get; set; } = 1.8f;
        private float verticalSpeed;
        public void Reset(Vector3 position)
        {
            Position = position;
            verticalSpeed = 0;
            Grounded = true;
        }
        public void Update(Vector2 movement, bool run, bool jump, float dt, JollyTerrain terrain, IReadOnlyList<JollyBounds3D> obstacles)
        {
            dt = System.Math.Clamp(dt, 0, .05f);
            if (movement.LengthSquared() > 1) movement = Vector2.Normalize(movement);
            if (movement.LengthSquared() > .0001f) Heading = MathF.Atan2(movement.X, movement.Y);
            if (jump && Grounded) { verticalSpeed = 5; Grounded = false; }
            Vector2 step = movement * (run ? 5 : 2.5f) * dt;
            Vector3 p = Position;
            bool Blocked(Vector3 candidate) => obstacles.Any(o => JollyCollisionQueries3D.CapsuleIntersectsBox(candidate, Radius, Height, o));
            foreach (var axis in new[] { new Vector2(step.X,0), new Vector2(0,step.Y) })
            {
                Vector2 next = terrain.ClampPosition(new Vector2(p.X,p.Z) + axis, Radius);
                var candidate = new Vector3(next.X,p.Y,next.Y);
                if (!Blocked(candidate)) p = candidate;
            }
            verticalSpeed -= 12 * dt;
            p.Y += verticalSpeed * dt;
            float floor = terrain.HeightAt(p.X,p.Z);
            foreach (var o in obstacles)
            {
                if (p.X + Radius <= o.Minimum.X || p.X - Radius >= o.Maximum.X || p.Z + Radius <= o.Minimum.Z || p.Z - Radius >= o.Maximum.Z) continue;
                if (verticalSpeed <= 0 && Position.Y >= o.Maximum.Y && p.Y <= o.Maximum.Y) floor = MathF.Max(floor,o.Maximum.Y);
                if (verticalSpeed > 0 && Position.Y + Height <= o.Minimum.Y && p.Y + Height >= o.Minimum.Y) { p.Y = o.Minimum.Y - Height; verticalSpeed = 0; }
            }
            Grounded = p.Y <= floor;
            if (Grounded) { p.Y = floor; verticalSpeed = 0; }
            Position = p;
        }
    }

    public sealed class JollyThirdPersonCamera
    {
        public JollyCamera3D Camera { get; } = new();
        public float Yaw { get; set; }
        public float Pitch { get; set; } = .35f;
        public float Distance { get; set; } = 6;
        public bool FirstPerson { get; set; }
        public Vector2 Movement(float right, float forward)
        {
            return new Vector2(MathF.Cos(Yaw)*right - MathF.Sin(Yaw)*forward, -MathF.Sin(Yaw)*right - MathF.Cos(Yaw)*forward);
        }
        public void Update(Vector3 feet, JollyScene3D? scene = null)
        {
            var target = feet + Vector3.UnitY * 1.5f;
            var direction = new Vector3(MathF.Sin(Yaw)*MathF.Cos(Pitch),MathF.Sin(Pitch),MathF.Cos(Yaw)*MathF.Cos(Pitch));
            Camera.Position = FirstPerson ? target : target + direction * Distance;
            Camera.Target = FirstPerson ? target - direction : target;
            if (!FirstPerson && scene != null)
            {
                float allowed = Distance;
                foreach (var obstacle in scene.Obstacles)
                {
                    var expanded = new JollyBounds3D(obstacle.Minimum - new Vector3(.15f), obstacle.Maximum + new Vector3(.15f));
                    if (JollyRaycast3D.Intersect(target, direction, expanded, allowed, out float hit))
                    {
                        allowed = MathF.Max(0, hit - .1f);
                    }
                }
                // Sample the terrain along the camera arm, not just at its endpoint.
                for (float d = .1f; d <= allowed; d += .1f)
                {
                    Vector3 point = target + direction * d;
                    if (point.Y < scene.Terrain.HeightAt(point.X, point.Z) + .15f)
                    {
                        allowed = MathF.Max(0, d - .1f);
                        break;
                    }
                }
                Camera.Position = target + direction * MathF.Max(.02f, allowed);
            }
        }
    }
}
