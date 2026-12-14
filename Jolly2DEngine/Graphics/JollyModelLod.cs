using System.Numerics;
using System.Runtime.CompilerServices;

namespace Jolly2DEngine.Graphics
{
    /// <summary>Cached, approximate vertex-cluster LOD for static and GPU-skinned meshes.</summary>
    public static class JollyModelLod
    {
        private sealed record Level(JollyMesh Mesh, int[] Sources);
        private sealed class Cache
        {
            public readonly Dictionary<(int, JollySkinVertex[]?), Level> Levels = new();
            public readonly Dictionary<(int, JollySkinVertex[]), JollySkinVertex[]> Skin = new();
        }
        private static readonly ConditionalWeakTable<JollyMesh, Cache> Caches = new();

        public static int Select(Vector3 minimum, Vector3 maximum, Matrix4x4 world, JollyCamera3D camera, float viewportHeight)
        {
            var center = Vector3.Transform((minimum + maximum) * .5f, world);
            var half = (maximum - minimum) * .5f;
            float radius = Vector3.TransformNormal(new Vector3(half.X, 0, 0), world).Length()
                + Vector3.TransformNormal(new Vector3(0, half.Y, 0), world).Length()
                + Vector3.TransformNormal(new Vector3(0, 0, half.Z), world).Length();
            float depth = Vector3.Dot(center - camera.Position, Vector3.Normalize(camera.Target - camera.Position));
            float pixels = camera.Orthographic ? 2 * radius * viewportHeight / MathF.Max(.001f, camera.OrthographicHeight)
                : radius * viewportHeight / (MathF.Max(.001f, depth - radius) * MathF.Tan(camera.FieldOfView * .5f));
            return pixels >= 350 ? 0 : pixels >= 160 ? 1 : pixels >= 80 ? 2 : pixels >= 35 ? 3 : 4;
        }

        public static JollyMeshDraw Apply(JollyMeshDraw draw, int level)
        {
            if (level <= 0 || draw.Mesh.Transient || draw.Mesh.TriangleCount < 128) return draw;
            level = System.Math.Clamp(level, 1, 4);
            var cache = Caches.GetValue(draw.Mesh, _ => new Cache());
            lock (cache)
            {
                var geometryKey = (level, draw.SkinPose?.Vertices);
                if (!cache.Levels.TryGetValue(geometryKey, out var reduced))
                {
                    reduced = Build(draw.Mesh, draw.SkinPose?.Vertices, level);
                    cache.Levels.Add(geometryKey, reduced);
                }
                if (ReferenceEquals(reduced.Mesh, draw.Mesh)) return draw;
                var pose = draw.SkinPose;
                if (pose != null)
                {
                    var key = (level, pose.Vertices);
                    if (!cache.Skin.TryGetValue(key, out var skin))
                    {
                        skin = reduced.Sources.Select(i => pose.Vertices[i]).ToArray();
                        cache.Skin.Add(key, skin);
                    }
                    pose = pose with { Vertices = skin };
                }
                return draw with { Mesh = reduced.Mesh, SkinPose = pose };
            }
        }

        private static Level Build(JollyMesh mesh, JollySkinVertex[]? skin, int level)
        {
            var min = new Vector3(float.PositiveInfinity);
            var max = new Vector3(float.NegativeInfinity);
            foreach (var v in mesh.Vertices)
            {
                min = Vector3.Min(min, v.Position);
                max = Vector3.Max(max, v.Position);
            }
            int cells = 128 >> level;
            float step = MathF.Max(.000001f, MathF.Max(max.X-min.X, MathF.Max(max.Y-min.Y, max.Z-min.Z)) / cells);
            var clusters = new Dictionary<(int,int,int,int,int,int,int,int,int), int>();
            var sources = new List<int>();
            var remap = new uint[mesh.Vertices.Length];
            for (int i = 0; i < remap.Length; i++)
            {
                var v = mesh.Vertices[i];
                var p = (v.Position - min) / step;
                int joint = -1;
                if (skin != null)
                {
                    int dominant = 0;
                    for (int k = 1; k < 4; k++)
                    {
                        if (skin[i].Weights[k] > skin[i].Weights[dominant]) dominant = k;
                    }
                    joint = (int)skin[i].Joints[dominant];
                }
                var key = ((int)p.X, (int)p.Y, (int)p.Z, (int)MathF.Round(v.Normal.X*2), (int)MathF.Round(v.Normal.Y*2), (int)MathF.Round(v.Normal.Z*2), (int)MathF.Floor(v.UV.X*cells), (int)MathF.Floor(v.UV.Y*cells), joint);
                if (!clusters.TryGetValue(key, out int index))
                {
                    index = sources.Count;
                    clusters.Add(key, index);
                    sources.Add(i);
                }
                remap[i] = (uint)index;
            }
            var indices = new List<uint>();
            var seen = new HashSet<(uint,uint,uint)>();
            for (int i = 0; i < mesh.Indices.Length; i += 3)
            {
                uint a = remap[mesh.Indices[i]];
                uint b = remap[mesh.Indices[i+1]];
                uint c = remap[mesh.Indices[i+2]];
                if (a == b || b == c || a == c) continue;
                var key = a <= b && a <= c ? (a,b,c) : b <= c ? (b,c,a) : (c,a,b);
                if (!seen.Add(key)) continue;
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }
            if (indices.Count == 0 || indices.Count >= mesh.Indices.Length) return new Level(mesh, Array.Empty<int>());
            return new Level(new JollyMesh(sources.Select(i => mesh.Vertices[i]), indices), sources.ToArray());
        }
    }
}
