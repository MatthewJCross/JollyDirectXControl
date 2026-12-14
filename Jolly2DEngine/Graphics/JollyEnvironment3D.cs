using System.Numerics;

namespace Jolly2DEngine.Graphics
{
    public sealed class JollyEnvironment3D
    {
        public Vector3 SunDirection { get; set; } = Vector3.Normalize(new Vector3(1, 2, 3));
        public float Ambient { get; set; } = .3f;
        public float Diffuse { get; set; } = .8f;
        public bool SkyEnabled { get; set; } = true;
        public bool ContactShadows { get; set; } = true;
        private readonly JollyMesh sky = CreateSky(false);
        private readonly JollyMesh texturedSky = CreateSky(true);
        public JollyHdrEnvironment? HdrLighting { get; set; }
        public float HdrStrength { get; set; } = 1;
        public JollyTexture? SkyTexture { get; set; }

        public JollyMeshDraw Sky(Vector3 eye, Matrix4x4 viewProjection, float radius = 100)
        {
            return new JollyMeshDraw(SkyTexture == null ? sky : texturedSky, Matrix4x4.CreateScale(radius) * Matrix4x4.CreateTranslation(eye), viewProjection, Texture: SkyTexture, State: new JollyMeshState(DepthTest: false, DepthWrite: false));
        }

        public JollyMeshDraw Illuminate(JollyMeshDraw draw)
        {
            if (draw.Material is not { Lit: true } material)
            {
                return draw;
            }
            return draw with { Material = material with { LightDirection = SunDirection, Ambient = Ambient, Diffuse = Diffuse, Environment = HdrLighting, EnvironmentStrength = HdrStrength } };
        }

        private static JollyMesh CreateSky(bool textured)
        {
            var vertices = new List<JollyVertex3D>();
            var indices = new List<uint>();
            const int rings = 24;
            const int segments = 48;
            for (int y = 0; y <= rings; y++)
            {
                float latitude = MathF.PI * y / rings;
                float h = MathF.Cos(latitude);
                var horizon = new Vector3(.72f, .83f, .94f);
                var colour = Vector3.Lerp(horizon, h >= 0 ? new Vector3(.12f, .36f, .72f) : new Vector3(.35f, .42f, .48f), MathF.Abs(h));
                for (int x = 0; x <= segments; x++)
                {
                    float longitude = 2 * MathF.PI * x / segments;
                    var position = new Vector3(MathF.Sin(latitude) * MathF.Cos(longitude), h, MathF.Sin(latitude) * MathF.Sin(longitude));
                    vertices.Add(new JollyVertex3D(position, new Vector2(x / (float)segments, y / (float)rings), textured ? Vector4.One : new Vector4(colour, 1)));
                    if (y == rings || x == segments)
                    {
                        continue;
                    }
                    uint a = (uint)(y * (segments + 1) + x);
                    uint b = a + segments + 1;
                    indices.AddRange([a, b, a + 1, a + 1, b, b + 1]);
                }
            }
            return new JollyMesh(vertices, indices);
        }

        public JollyMeshDraw ContactShadow(JollyTerrain terrain, Vector3 position, Matrix4x4 viewProjection, float radius = .65f)
        {
            var vertices = new List<JollyVertex3D>();
            var indices = new List<uint>();
            float height = MathF.Max(0, position.Y - terrain.HeightAt(position.X, position.Z));
            float opacity = .38f / (1 + height);
            radius *= 1 + height * .2f;
            const int segments = 24;
            for (int ring = 0; ring <= 4; ring++)
            {
                float fraction = ring / 4f;
                for (int i = 0; i <= segments; i++)
                {
                    float angle = 2 * MathF.PI * i / segments;
                    float x = position.X + radius * fraction * MathF.Cos(angle);
                    float z = position.Z + radius * fraction * MathF.Sin(angle);
                    var p = new Vector3(x, terrain.HeightAt(x, z) + .025f, z);
                    vertices.Add(new JollyVertex3D(p, Vector2.Zero, new Vector4(0, 0, 0, opacity * (1 - fraction * fraction))));
                    if (ring == 4 || i == segments)
                    {
                        continue;
                    }
                    uint a = (uint)(ring * (segments + 1) + i);
                    uint b = a + segments + 1;
                    indices.AddRange([a, b, a + 1, a + 1, b, b + 1]);
                }
            }
            return new JollyMeshDraw(new JollyMesh(vertices, indices, transient: true), Matrix4x4.Identity, viewProjection, State: new JollyMeshState(DepthWrite: false, AlphaBlend: true));
        }
    }
}
