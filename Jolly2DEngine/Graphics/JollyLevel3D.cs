using System.Numerics;
using System.IO;
using System.Text.Json;

namespace Jolly2DEngine.Graphics
{
    public sealed class JollyLevel3D
    {
        public JollyLevelSettings? Settings { get; set; }
        public JollyTerrainData? Terrain { get; set; }
        public List<JollyBounds3D> Obstacles { get; set; } = new();
        public List<JollyLevelModel> Models { get; set; } = new();
        private static readonly JsonSerializerOptions Options = new() { IncludeFields = true, WriteIndented = true };
        public void Save(string path)
        {
            string fullPath = Path.GetFullPath(path);
            string root = Path.GetDirectoryName(fullPath)!;
            string assets = Path.Combine(root, "Assets", "Models");
            var portable = new JollyLevel3D { Obstacles = Obstacles.ToList(), Terrain = Terrain, Settings = Settings };
            if (Settings != null)
            {
                portable.Settings = Settings with { HdrAsset = CopyEnvironment(Settings.HdrAsset, root) };
            }
            foreach (var model in Models)
            {
                string source = Path.GetFullPath(model.Asset);
                Directory.CreateDirectory(assets);
                using var stream = File.OpenRead(source);
                string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
                string target = Path.Combine(assets, hash + ".glb");
                if (!File.Exists(target)) File.Copy(source, target);
                portable.Models.Add(model with { Asset = Path.GetRelativePath(root, target) });
            }
            File.WriteAllText(fullPath, JsonSerializer.Serialize(portable, Options));
        }
        public static JollyLevel3D Load(string path)
        {
            var level = JsonSerializer.Deserialize<JollyLevel3D>(File.ReadAllText(path), Options) ?? throw new InvalidDataException("Empty level.");
            if (level.Obstacles == null || level.Obstacles.Any(o => !Valid(o.Minimum) || !Valid(o.Maximum) || o.Minimum.X >= o.Maximum.X || o.Minimum.Y >= o.Maximum.Y || o.Minimum.Z >= o.Maximum.Z))
            {
                throw new InvalidDataException("Invalid obstacle bounds.");
            }
            if (level.Models == null || level.Models.Any(m => m == null || string.IsNullOrWhiteSpace(m.Asset) || !Valid(m.Position) || !Valid(m.Rotation) || !Valid(m.Scale) || m.Scale.X <= 0 || m.Scale.Y <= 0 || m.Scale.Z <= 0))
            {
                throw new InvalidDataException("Invalid model placement.");
            }
            level.Terrain?.Validate();
            string root = Path.GetDirectoryName(Path.GetFullPath(path))!;
            if (level.Settings != null)
            {
                level.Settings.Validate();
                if (!string.IsNullOrWhiteSpace(level.Settings.HdrAsset))
                    level.Settings = level.Settings with { HdrAsset = Path.GetFullPath(level.Settings.HdrAsset, root) };
            }
            level.Models = level.Models.Select(m => m with { Asset = Path.GetFullPath(m.Asset, root) }).ToList();
            return level;
        }
        private static string? CopyEnvironment(string? source, string root)
        {
            if (string.IsNullOrWhiteSpace(source)) return null;
            string folder = Path.Combine(root, "Assets", "Environment");
            Directory.CreateDirectory(folder);
            using var stream = File.OpenRead(source);
            string target = Path.Combine(folder, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)) + ".hdr");
            if (!File.Exists(target)) File.Copy(source, target);
            return Path.GetRelativePath(root, target);
        }

        private static bool Valid(Vector3 p) => float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z);
    }
}
