using System.Numerics;
using System.IO;

namespace Jolly2DEngine.Graphics
{
    public sealed class JollyTerrainData
    {
        public int Width { get; set; }
        public int Depth { get; set; }
        public float Spacing { get; set; }
        public float[] Heights { get; set; } = [];
        public Vector4[] Colours { get; set; } = [];

        public void Validate()
        {
            if (Width < 2 || Width > 257 || Depth < 2 || Depth > 257 || !float.IsFinite(Spacing) || Spacing < .1f || Spacing > 100 || Heights == null || Colours == null || Heights.Length != Width * Depth || Colours.Length != Heights.Length || Heights.Any(h => !float.IsFinite(h) || MathF.Abs(h) > 1000) || Colours.Any(c => !float.IsFinite(c.X) || !float.IsFinite(c.Y) || !float.IsFinite(c.Z) || !float.IsFinite(c.W)))
                throw new InvalidDataException("Invalid terrain data.");
        }
    }
}
