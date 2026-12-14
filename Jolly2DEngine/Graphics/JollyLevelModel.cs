using System.Numerics;
using System.Text.Json.Serialization;

namespace Jolly2DEngine.Graphics
{
    public sealed record JollyLevelModel(string Asset, string Name, Vector3 Position, Vector3 Rotation, Vector3 Scale, Vector4 Tint, float Metallic = -1, float Roughness = -1)
    {
        [JsonIgnore]
        public Matrix4x4 World => Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateFromYawPitchRoll(Rotation.Y * MathF.PI / 180, Rotation.X * MathF.PI / 180, Rotation.Z * MathF.PI / 180) * Matrix4x4.CreateTranslation(Position);

        public IEnumerable<JollyMeshDraw> Draws(JollyModel model, Matrix4x4 vp, Vector3 eye)
        {
            foreach (var draw in model.Draws(World, vp, eye))
            {
                var pbr = draw.Pbr;
                if (pbr != null)
                {
                    pbr = pbr with { Metallic = Metallic < 0 ? pbr.Metallic : Metallic, Roughness = Roughness < 0 ? pbr.Roughness : Roughness };
                }
                yield return draw with { Tint = (draw.Tint ?? Vector4.One) * Tint, Pbr = pbr };
            }
        }
    }
}
