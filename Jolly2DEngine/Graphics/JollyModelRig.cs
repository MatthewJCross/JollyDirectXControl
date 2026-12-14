using System.Numerics;
using System.IO;

namespace Jolly2DEngine.Graphics
{
    public sealed class JollyAnimationClip
    {
        public string Name { get; }
        public float Duration { get; }
        internal IReadOnlyList<JollyAnimationChannel> Channels { get; }

        internal JollyAnimationClip(string name, List<JollyAnimationChannel> channels)
        {
            Name = name;
            Channels = channels.AsReadOnly();
            Duration = channels.Count == 0 ? 0 : channels.Max(c => c.Times[^1]);
        }
    }

    internal sealed record JollySkin(int[] Joints, Matrix4x4[] Inverse);
    internal sealed record JollyModelBinding(JollyModelPart Part, int Node, int Skin);
    internal sealed record JollyAnimationChannel(int Node, string Path, float[] Times, Vector4[] Values, string Interpolation)
    {
        internal Vector4 Sample(float time)
        {
            int stride = Interpolation == "CUBICSPLINE" ? 3 : 1;
            int offset = stride == 3 ? 1 : 0;
            int hi = Array.BinarySearch(Times, time);
            if (hi >= 0) return Values[hi * stride + offset];
            hi = ~hi;
            if (hi == 0) return Values[offset];
            if (hi == Times.Length) return Values[(hi - 1) * stride + offset];
            int lo = hi - 1;
            float dt = Times[hi] - Times[lo];
            float t = (time - Times[lo]) / dt;
            Vector4 a = Values[lo * stride + offset];
            Vector4 b = Values[hi * stride + offset];
            if (Interpolation == "STEP") return a;
            if (stride == 3)
            {
                float t2 = t * t;
                float t3 = t2 * t;
                return (2 * t3 - 3 * t2 + 1) * a + (t3 - 2 * t2 + t) * dt * Values[lo * 3 + 2] + (-2 * t3 + 3 * t2) * b + (t3 - t2) * dt * Values[hi * 3];
            }
            if (Path == "rotation")
            {
                var q = Quaternion.Slerp(new(a.X, a.Y, a.Z, a.W), new(b.X, b.Y, b.Z, b.W), t);
                return new(q.X, q.Y, q.Z, q.W);
            }
            return Vector4.Lerp(a, b, t);
        }
    }

    internal sealed class JollyModelRig(Matrix4x4[] locals, int[] parents, List<JollySkin> skins, List<JollyAnimationClip> clips, List<JollyModelBinding> bindings, Dictionary<JollyMesh, (Vector4[] Joints, Vector4[] Weights)> influences)
    {
        private readonly Dictionary<JollyMesh, JollySkinVertex[]> gpuVertices = new();
        internal List<JollyModelPart> EvaluateGpu(int animation, float time, int previous, float previousTime, float previousWeight)
        {
            return EvaluateBlend(animation, time, previous, previousTime, previousWeight, true);
        }

        internal List<JollyModelPart> Evaluate(int animation, float time) => EvaluateBlend(animation, time, -1, 0, 0);

        private Matrix4x4[] SampleLocals(int animation, float time)
        {
            var local = (Matrix4x4[])locals.Clone();
            if (animation >= 0 && animation < clips.Count)
            {
                foreach (var group in clips[animation].Channels.GroupBy(c => c.Node))
                {
                    if (!Matrix4x4.Decompose(local[group.Key], out var scale, out var rotation, out var translation)) throw new InvalidDataException("Invalid animated transform.");
                    foreach (var channel in group)
                    {
                        var v = channel.Sample(time);
                        if (channel.Path == "scale") scale = new(v.X, v.Y, v.Z);
                        if (channel.Path == "translation") translation = new(v.X, v.Y, v.Z);
                        if (channel.Path == "rotation") rotation = Quaternion.Normalize(new(v.X, v.Y, v.Z, v.W));
                    }
                    local[group.Key] = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(translation);
                }
            }
            return local;
        }

        internal List<JollyModelPart> EvaluateBlend(int animation, float time, int previous, float previousTime, float previousWeight, bool gpu = false)
        {
            var local = SampleLocals(animation, time);
            if (previousWeight > 0)
            {
                var source = SampleLocals(previous, previousTime);
                for (int i = 0; i < local.Length; i++)
                {
                    if (local[i] == source[i]) continue;
                    if (!Matrix4x4.Decompose(local[i], out var scale, out var rotation, out var translation)) continue;
                    if (!Matrix4x4.Decompose(source[i], out var oldScale, out var oldRotation, out var oldTranslation)) continue;
                    local[i] = Matrix4x4.CreateScale(Vector3.Lerp(scale, oldScale, previousWeight)) * Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(rotation, oldRotation, previousWeight)) * Matrix4x4.CreateTranslation(Vector3.Lerp(translation, oldTranslation, previousWeight));
                }
            }
            var world = new Matrix4x4[local.Length];
            var state = new byte[local.Length];
            Matrix4x4 World(int i)
            {
                if (state[i] == 2) return world[i];
                if (state[i] == 1) throw new InvalidDataException("Cyclic node hierarchy.");
                state[i] = 1;
                world[i] = parents[i] < 0 ? local[i] : local[i] * World(parents[i]);
                state[i] = 2;
                return world[i];
            }
            var result = new List<JollyModelPart>();
            foreach (var binding in bindings)
            {
                var part = binding.Part;
                if (binding.Skin < 0)
                {
                    result.Add(part with { Transform = World(binding.Node) });
                    continue;
                }
                var skin = skins[binding.Skin];
                if (!influences.TryGetValue(part.Mesh, out var weights)) throw new InvalidDataException("Missing skin weights.");
                var palette = skin.Joints.Select((j, i) => skin.Inverse[i] * World(j)).ToArray();
                var normalPalette = palette.Select(m => Matrix4x4.Invert(m, out var inverse) ? Matrix4x4.Transpose(inverse) : m).ToArray();
                if (gpu && palette.Length <= 128)
                {
                    if (!gpuVertices.TryGetValue(part.Mesh, out var packed))
                    {
                        packed = new JollySkinVertex[part.Mesh.Vertices.Length];
                        for (int i = 0; i < packed.Length; i++)
                        {
                            var joints = weights.Joints[i];
                            var values = weights.Weights[i];
                            for (int k = 0; k < 4; k++)
                            {
                                if (values[k] <= 0) joints[k] = 0;
                                else if ((uint)joints[k] >= palette.Length) throw new InvalidDataException("Invalid joint index.");
                            }
                            packed[i] = new JollySkinVertex(joints, values);
                        }
                        gpuVertices.Add(part.Mesh, packed);
                    }
                    result.Add(part with { Transform = Matrix4x4.Identity, SkinPose = new JollyGpuPose(packed, palette, normalPalette, World(binding.Node)) });
                    continue;
                }
                var vertices = new JollyVertex3D[part.Mesh.Vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    var vertex = part.Mesh.Vertices[i];
                    Vector3 position = Vector3.Zero;
                    Vector3 normal = Vector3.Zero;
                    float total = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        float w = weights.Weights[i][k];
                        if (w <= 0) continue;
                        int j = (int)weights.Joints[i][k];
                        if ((uint)j >= palette.Length) throw new InvalidDataException("Invalid joint index.");
                        position += Vector3.Transform(vertex.Position, palette[j]) * w;
                        normal += Vector3.TransformNormal(vertex.Normal, normalPalette[j]) * w;
                        total += w;
                    }
                    if (total > 0) position /= total;
                    else position = Vector3.Transform(vertex.Position, World(binding.Node));
                    vertices[i] = vertex with { Position = position, Normal = normal.LengthSquared() > 0 ? Vector3.Normalize(normal) : vertex.Normal };
                }
                result.Add(part with { Mesh = new JollyMesh(vertices, part.Mesh.Indices, transient: animation >= 0 || previousWeight > 0), Transform = Matrix4x4.Identity });
            }
            return result;
        }
    }
}
