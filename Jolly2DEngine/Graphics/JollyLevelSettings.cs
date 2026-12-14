using System.IO;
using System.Numerics;

namespace Jolly2DEngine.Graphics
{
    public sealed record JollyLevelSettings
    {
        public Vector3 PlayerSpawn { get; init; }
        public bool Sky { get; init; } = true;
        public bool Shadows { get; init; } = true;
        public float SunAzimuth { get; init; } = 60;
        public float Ambient { get; init; } = .3f;
        public string? HdrAsset { get; init; }
        public List<Vector2[]>? Patrols { get; init; }

        public void Validate()
        {
            if (!float.IsFinite(PlayerSpawn.X) || !float.IsFinite(PlayerSpawn.Y) || !float.IsFinite(PlayerSpawn.Z) || !float.IsFinite(SunAzimuth) || SunAzimuth < 0 || SunAzimuth > 360 || !float.IsFinite(Ambient) || Ambient < 0 || Ambient > 1)
                throw new InvalidDataException("Invalid scene settings.");
            if (Patrols != null && Patrols.Any(p => p == null || p.Length < 2 || p.Any(v => !float.IsFinite(v.X) || !float.IsFinite(v.Y))))
                throw new InvalidDataException("Invalid patrol route.");
        }
    }
}
