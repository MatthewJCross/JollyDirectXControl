using System.Numerics;

namespace Jolly2DEngine.Graphics
{
    public sealed record JollyDirectionalShadow(Matrix4x4 LightViewProjection, float Bias = .0015f, float Strength = .85f)
    {
        public Matrix4x4? NearViewProjection { get; init; }
        public Matrix4x4? MidViewProjection { get; init; }

        public static JollyDirectionalShadow CreateCascades(Vector3 centre, Vector3 direction)
        {
            return Create(centre, direction, 64) with
            {
                NearViewProjection = Create(centre, direction, 12).LightViewProjection,
                MidViewProjection = Create(centre, direction, 28).LightViewProjection
            };
        }

        public static JollyDirectionalShadow Create(Vector3 centre, Vector3 direction, float extent = 48, float bias = .0015f)
        {
            direction = Vector3.Normalize(direction);
            Vector3 up = MathF.Abs(Vector3.Dot(direction, Vector3.UnitY)) > .98f ? Vector3.UnitZ : Vector3.UnitY;
            Matrix4x4 view = Matrix4x4.CreateLookAt(centre + direction * extent, centre, up);
            Matrix4x4 projection = Matrix4x4.CreateOrthographic(extent * 2, extent * 2, .1f, extent * 2);
            return new JollyDirectionalShadow(view * projection, bias);
        }
    }
}
