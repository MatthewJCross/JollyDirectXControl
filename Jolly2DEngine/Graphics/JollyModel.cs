using System.Numerics;
using System.IO;
using System.Text.Json;
using System.Buffers.Binary;
using PixelFormats = System.Windows.Media.PixelFormats;
using System.Windows.Media.Imaging;
using Jolly2DEngine.Rendering.DirectX;

namespace Jolly2DEngine.Graphics
{
    public sealed record JollyModelPart(JollyMesh Mesh, Matrix4x4 Transform, JollyTexture? Texture, Vector4 Tint, string AlphaMode, float AlphaCutoff, bool Unlit)
    {
        internal JollyGpuPose? SkinPose { get; init; }
        public JollyPbrMaterial Pbr { get; init; } = new();
    }

    public sealed class JollyModel
    {
        public IReadOnlyList<JollyModelPart> Parts { get; }
        public IReadOnlyList<JollyAnimationClip> Animations { get; internal set; } = Array.Empty<JollyAnimationClip>();
        internal Func<int, float, List<JollyModelPart>>? Pose { get; set; }
        internal Func<int, float, int, float, float, List<JollyModelPart>>? BlendPose { get; set; }
        internal Func<int, float, int, float, float, List<JollyModelPart>>? GpuPose { get; set; }
        public Vector3 Minimum { get; }
        public Vector3 Maximum { get; }
        public int VertexCount => Parts.Sum(p => p.Mesh.Vertices.Length);
        public int TriangleCount => Parts.Sum(p => p.Mesh.TriangleCount);

        internal JollyModel(List<JollyModelPart> parts)
        {
            if (parts.Count == 0) throw new InvalidDataException("No triangle meshes in scene.");
            Parts = parts.AsReadOnly();
            Vector3 min = new(float.PositiveInfinity);
            Vector3 max = new(float.NegativeInfinity);
            foreach (var part in parts)
            foreach (var vertex in part.Mesh.Vertices)
            {
                var p = Vector3.Transform(vertex.Position, part.Transform);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            Minimum = min;
            Maximum = max;
        }

        public IEnumerable<JollyMeshDraw> Draws(Matrix4x4 world, Matrix4x4 viewProjection, Vector3 eye, bool wireframe = false, bool textures = true, bool lighting = true, int animation = -1, float time = 0, int previous = -1, float previousTime = 0, float previousWeight = 0, bool gpuSkinning = false, bool pbr = true)
        {
            foreach (var part in (gpuSkinning && GpuPose != null ? GpuPose(animation, time, previous, previousTime, System.Math.Clamp(previousWeight, 0, 1)) : previousWeight > 0 && BlendPose != null ? BlendPose(animation, time, previous, previousTime, System.Math.Clamp(previousWeight, 0, 1)) : animation >= 0 && Pose != null ? Pose(animation, time) : Parts))
            {
                bool blend = part.AlphaMode == "BLEND";
                yield return new JollyMeshDraw(part.Mesh, part.Transform * world, viewProjection, textures ? part.Texture : null,
                    new JollyMeshState(DepthWrite: !blend, AlphaBlend: blend, Wireframe: wireframe, LinearFilter: true, Address: JollyTextureAddress.Wrap),
                    part.Tint, new JollyMaterial(Lit: lighting && !part.Unlit, Eye: eye, AlphaCutoff: part.AlphaMode == "MASK" ? part.AlphaCutoff : 0)) { SkinPose = part.SkinPose, Pbr = pbr && lighting && !part.Unlit ? (textures ? part.Pbr : part.Pbr with { MetallicRoughness = null, Normal = null, Occlusion = null, EmissiveTexture = null }) : null };
            }
        }
        /// <summary>Evaluates one pose and shares its mesh data across multiple world transforms.</summary>
        public IEnumerable<JollyMeshDraw> DrawSharedPose(IReadOnlyList<Matrix4x4> worlds, Matrix4x4 viewProjection, Vector3 eye, bool wireframe = false, bool textures = true, bool lighting = true, int animation = -1, float time = 0, int previous = -1, float previousTime = 0, float previousWeight = 0, bool gpuSkinning = false, bool pbr = true)
        {
            if (worlds.Count == 0) yield break;
            foreach (var draw in Draws(Matrix4x4.Identity, viewProjection, eye, wireframe, textures, lighting, animation, time, previous, previousTime, previousWeight, gpuSkinning, pbr))
            {
                // The existing instance shader supports unlit opaque meshes only.
                var material = draw.Material;
                if (draw.SkinPose == null && !lighting && material?.AlphaCutoff == 0 && draw.State?.IsBlended != true)
                {
                    material = null;
                }
                foreach (var world in worlds)
                {
                    yield return draw with { World = draw.World * world, Material = material };
                }
            }
        }

    }

    public static class JollyModelLoader
    {
        public static JollyModel Load(string path, DirectXJollyRenderer renderer)
        {
            byte[] file = File.ReadAllBytes(path);
            if (file.Length < 20 || U32(file, 0) != 0x46546C67 || U32(file, 4) != 2 || U32(file, 8) != file.Length)
                throw new InvalidDataException("Expected a GLB 2.0 file.");
            byte[]? json = null;
            byte[]? bin = null;
            for (int offset = 12; offset < file.Length;)
            {
                int length = checked((int)U32(file, offset));
                uint type = U32(file, offset + 4);
                offset += 8;
                var chunk = file.AsSpan(offset, length).ToArray();
                if (type == 0x4E4F534A) json = chunk;
                if (type == 0x004E4942) bin = chunk;
                offset = checked(offset + length);
            }
            using var document = JsonDocument.Parse(json ?? throw new InvalidDataException("Missing JSON chunk."));
            var root = document.RootElement;
            if (root.TryGetProperty("extensionsRequired", out var required) && required.GetArrayLength() != 0)
                throw new NotSupportedException("Required glTF extensions are not supported in this release.");
            byte[] data = bin ?? throw new InvalidDataException("Missing binary chunk.");
            var buffers = root.GetProperty("buffers");
            if (buffers.GetArrayLength() != 1 || buffers[0].TryGetProperty("uri", out _)) throw new NotSupportedException("Only embedded GLB buffers are supported.");
            var views = root.GetProperty("bufferViews");
            var accessors = root.GetProperty("accessors");
            var textures = new Dictionary<int, JollyTexture>();
            var meshes = new Dictionary<int, List<JollyModelPart>>();
            var parts = new List<JollyModelPart>();
            var influences = new Dictionary<JollyMesh, (Vector4[] Joints, Vector4[] Weights)>();

            (int start, int stride, int count, int type, int components, bool normalized) Access(int index)
            {
                var a = accessors[index];
                if (a.TryGetProperty("sparse", out _)) throw new NotSupportedException("Sparse accessors are not supported.");
                var v = views[a.GetProperty("bufferView").GetInt32()];
                int type = a.GetProperty("componentType").GetInt32();
                int size = type switch { 5120 or 5121 => 1, 5122 or 5123 => 2, 5125 or 5126 => 4, _ => throw new InvalidDataException("Invalid component type.") };
                int components = a.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, "MAT4" => 16, _ => throw new NotSupportedException("Accessor type.") };
                int start = Int(v, "byteOffset") + Int(a, "byteOffset");
                int stride = Int(v, "byteStride", size * components);
                int count = Int(a, "count");
                long end = (long)start + (long)(count - 1) * stride + size * components;
                if (count <= 0 || start < Int(v, "byteOffset") || stride < size * components || end > data.Length || end > (long)Int(v, "byteOffset") + Int(v, "byteLength")) throw new InvalidDataException("Accessor outside buffer view.");
                return (start, stride, count, type, components, a.TryGetProperty("normalized", out var n) && n.GetBoolean());
            }

            Vector4[] Vectors(int index)
            {
                var a = Access(index);
                int size = a.type is 5120 or 5121 ? 1 : a.type is 5122 or 5123 ? 2 : 4;
                var result = new Vector4[a.count];
                for (int i = 0; i < a.count; i++)
                {
                    var value = new Vector4(0, 0, 0, 1);
                    for (int c = 0; c < a.components; c++)
                    {
                        int p = a.start + i * a.stride + c * size;
                        float f = a.type switch
                        {
                            5126 => BitConverter.Int32BitsToSingle((int)U32(data, p)),
                            5121 => a.normalized ? data[p] / 255f : data[p],
                            5123 => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(p)) / (a.normalized ? 65535f : 1f),
                            5120 => a.normalized ? MathF.Max(-1, (sbyte)data[p] / 127f) : (sbyte)data[p],
                            5122 => a.normalized ? MathF.Max(-1, BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(p)) / 32767f) : BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(p)),
                            _ => throw new NotSupportedException("Vertex component type.")
                        };
                        if (!float.IsFinite(f)) throw new InvalidDataException("Non-finite vertex.");
                        value[c] = f;
                    }
                    result[i] = value;
                }
                return result;
            }

            JollyTexture Texture(int index)
            {
                if (textures.TryGetValue(index, out var cached)) return cached;
                var image = root.GetProperty("images")[root.GetProperty("textures")[index].GetProperty("source").GetInt32()];
                if (!image.TryGetProperty("bufferView", out var view)) throw new NotSupportedException("Only embedded images are supported.");
                var v = views[view.GetInt32()];
                using var stream = new MemoryStream(data, Int(v, "byteOffset"), Int(v, "byteLength"));
                var bitmap = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
                var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
                byte[] pixels = new byte[checked(converted.PixelWidth * converted.PixelHeight * 4)];
                converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);
                var texture = renderer.CreateTextureFromBgraPixels(converted.PixelWidth, converted.PixelHeight, pixels);
                textures.Add(index, texture);
                return texture;
            }

            List<JollyModelPart> Mesh(int index)
            {
                if (meshes.TryGetValue(index, out var cached)) return cached;
                var result = new List<JollyModelPart>();
                foreach (var primitive in root.GetProperty("meshes")[index].GetProperty("primitives").EnumerateArray())
                {
                    if (Int(primitive, "mode", 4) != 4) throw new NotSupportedException("Only triangle lists are supported.");
                    var attrs = primitive.GetProperty("attributes");
                    var positions = Vectors(Int(attrs, "POSITION", -1));
                    Vector4[]? Optional(string name) => attrs.TryGetProperty(name, out var a) ? Vectors(a.GetInt32()) : null;
                    var normals = Optional("NORMAL");
                    var uv = Optional("TEXCOORD_0");
                    var colours = Optional("COLOR_0");
                    uint[] indices;
                    if (primitive.TryGetProperty("indices", out var ix))
                    {
                        var a = Access(ix.GetInt32());
                        if (a.components != 1) throw new InvalidDataException("Invalid index accessor.");
                        indices = new uint[a.count];
                        for (int i = 0; i < indices.Length; i++)
                        {
                            int p = a.start + i * a.stride;
                            indices[i] = a.type switch { 5121 => data[p], 5123 => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(p)), 5125 => U32(data, p), _ => throw new InvalidDataException("Invalid index type.") };
                        }
                    }
                    else indices = Enumerable.Range(0, positions.Length).Select(i => (uint)i).ToArray();
                    if (indices.Length % 3 != 0 || indices.Any(i => i >= positions.Length)) throw new InvalidDataException("Invalid triangle indices.");
                    Vector3 Pos(int i) => new(positions[i].X, positions[i].Y, positions[i].Z);
                    var generated = new Vector3[positions.Length];
                    if (normals == null)
                    {
                        for (int i = 0; i < indices.Length; i += 3)
                        {
                            int a = (int)indices[i];
                            int b = (int)indices[i + 1];
                            int c = (int)indices[i + 2];
                            var n = Vector3.Cross(Pos(b) - Pos(a), Pos(c) - Pos(a));
                            generated[a] += n;
                            generated[b] += n;
                            generated[c] += n;
                        }
                    }
                    var vertices = new JollyVertex3D[positions.Length];
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        var n = normals == null ? generated[i] : new Vector3(normals[i].X, normals[i].Y, normals[i].Z);
                        vertices[i] = new(Pos(i), uv == null ? Vector2.Zero : new Vector2(uv[i].X, uv[i].Y), colours == null ? Vector4.One : colours[i], n.LengthSquared() > 0 ? Vector3.Normalize(n) : Vector3.UnitY);
                    }
                    Vector4 tint = Vector4.One;
                    JollyTexture? texture = null;
                    string alpha = "OPAQUE";
                    float cutoff = .5f;
                    bool unlit = false;
                    JollyPbrMaterial surface = new();
                    JollyTexture? Map(JsonElement owner, string name)
                    {
                        if (!owner.TryGetProperty(name, out var info)) return null;
                        if (Int(info, "texCoord") != 0) throw new NotSupportedException("Only TEXCOORD_0 is supported.");
                        return Texture(Int(info, "index"));
                    }
                    float Factor(JsonElement owner, string name, float fallback) => owner.TryGetProperty(name, out var value) ? value.GetSingle() : fallback;
                    if (primitive.TryGetProperty("material", out var mi))
                    {
                        var m = root.GetProperty("materials")[mi.GetInt32()];
                        if (m.TryGetProperty("alphaMode", out var am)) alpha = am.GetString() ?? "OPAQUE";
                        if (m.TryGetProperty("alphaCutoff", out var ac)) cutoff = ac.GetSingle();
                        unlit = m.TryGetProperty("extensions", out var ext) && ext.TryGetProperty("KHR_materials_unlit", out _);
                        surface = surface with { Normal = Map(m, "normalTexture"), Occlusion = Map(m, "occlusionTexture"), EmissiveTexture = Map(m, "emissiveTexture"), NormalScale = m.TryGetProperty("normalTexture", out var nt) ? Factor(nt, "scale", 1) : 1, OcclusionStrength = m.TryGetProperty("occlusionTexture", out var ot) ? Factor(ot, "strength", 1) : 1, Emissive = m.TryGetProperty("emissiveFactor", out var ef) ? new Vector3(ef[0].GetSingle(), ef[1].GetSingle(), ef[2].GetSingle()) : Vector3.Zero };
                        if (m.TryGetProperty("pbrMetallicRoughness", out var pbr))
                        {
                            surface = surface with { Metallic = Factor(pbr, "metallicFactor", 1), Roughness = Factor(pbr, "roughnessFactor", 1), MetallicRoughness = Map(pbr, "metallicRoughnessTexture") };
                            if (pbr.TryGetProperty("baseColorFactor", out var f)) tint = new(f[0].GetSingle(), f[1].GetSingle(), f[2].GetSingle(), f[3].GetSingle());
                            if (pbr.TryGetProperty("baseColorTexture", out var t))
                            {
                                if (Int(t, "texCoord") != 0) throw new NotSupportedException("Only TEXCOORD_0 is supported.");
                                texture = Texture(Int(t, "index"));
                            }
                        }
                    }
                    var mesh = new JollyMesh(vertices, indices);
                    var joints = Optional("JOINTS_0");
                    var weights = Optional("WEIGHTS_0");
                    if (joints != null && weights != null)
                    {
                        if (joints.Length != vertices.Length || weights.Length != vertices.Length) throw new InvalidDataException("Invalid skin attributes.");
                        influences.Add(mesh, (joints, weights));
                    }
                    result.Add(new(mesh, Matrix4x4.Identity, texture, tint, alpha, cutoff, unlit) { Pbr = surface });
                }
                meshes.Add(index, result);
                return result;
            }

            var nodes = root.GetProperty("nodes").EnumerateArray().ToArray();
            var locals = nodes.Select(Local).ToArray();
            var parents = Enumerable.Repeat(-1, nodes.Length).ToArray();
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].TryGetProperty("children", out var children))
                    foreach (var child in children.EnumerateArray()) parents[child.GetInt32()] = i;
            }
            var skins = new List<JollySkin>();
            if (root.TryGetProperty("skins", out var skinArray))
            foreach (var skin in skinArray.EnumerateArray())
            {
                var joints = skin.GetProperty("joints").EnumerateArray().Select(x => x.GetInt32()).ToArray();
                var inverse = Enumerable.Repeat(Matrix4x4.Identity, joints.Length).ToArray();
                if (skin.TryGetProperty("inverseBindMatrices", out var ib))
                {
                    var a = Access(ib.GetInt32());
                    if (a.components != 16 || a.type != 5126 || a.count != joints.Length) throw new InvalidDataException("Invalid inverse bind matrices.");
                    for (int i = 0; i < joints.Length; i++)
                    {
                        var f = Enumerable.Range(0, 16).Select(c => BitConverter.Int32BitsToSingle((int)U32(data, a.start + i * a.stride + c * 4))).ToArray();
                        inverse[i] = new(f[0], f[1], f[2], f[3], f[4], f[5], f[6], f[7], f[8], f[9], f[10], f[11], f[12], f[13], f[14], f[15]);
                    }
                }
                skins.Add(new(joints, inverse));
            }
            var clips = new List<JollyAnimationClip>();
            if (root.TryGetProperty("animations", out var animations))
            foreach (var animation in animations.EnumerateArray())
            {
                var channels = new List<JollyAnimationChannel>();
                foreach (var channel in animation.GetProperty("channels").EnumerateArray())
                {
                    var target = channel.GetProperty("target");
                    string pathName = target.GetProperty("path").GetString()!;
                    if (pathName is not ("translation" or "rotation" or "scale")) continue;
                    var sampler = animation.GetProperty("samplers")[Int(channel, "sampler")];
                    var times = Vectors(Int(sampler, "input")).Select(v => v.X).ToArray();
                    var values = Vectors(Int(sampler, "output"));
                    string interpolation = sampler.TryGetProperty("interpolation", out var mode) ? mode.GetString()! : "LINEAR";
                    if (interpolation is not ("LINEAR" or "STEP" or "CUBICSPLINE") || values.Length != times.Length * (interpolation == "CUBICSPLINE" ? 3 : 1)) throw new InvalidDataException("Invalid animation sampler.");
                    channels.Add(new(Int(target, "node"), pathName, times, values, interpolation));
                }
                clips.Add(new(animation.TryGetProperty("name", out var name) ? name.GetString()! : $"Animation {clips.Count + 1}", channels));
            }
            var bindings = new List<JollyModelBinding>();
            var active = new HashSet<int>();
            void Visit(int index)
            {
                if (!active.Add(index) || active.Count > 256) throw new InvalidDataException("Invalid node hierarchy.");
                var node = nodes[index];
                if (node.TryGetProperty("mesh", out var m))
                    foreach (var part in Mesh(m.GetInt32())) bindings.Add(new(part, index, Int(node, "skin", -1)));
                if (node.TryGetProperty("children", out var children))
                    foreach (var child in children.EnumerateArray()) Visit(child.GetInt32());
                active.Remove(index);
            }
            var scene = root.GetProperty("scenes")[Int(root, "scene")];
            foreach (var node in scene.GetProperty("nodes").EnumerateArray()) Visit(node.GetInt32());
            var rig = new JollyModelRig(locals, parents, skins, clips, bindings, influences);
            var model = new JollyModel(rig.Evaluate(-1, 0));
            model.Animations = clips.AsReadOnly();
            if (clips.Count > 0) model.Pose = rig.Evaluate;
            model.BlendPose = (a, t, p, pt, w) => rig.EvaluateBlend(a, t, p, pt, w);
            model.GpuPose = rig.EvaluateGpu;
            return model;
        }

        private static int Int(JsonElement e, string name, int fallback = 0) => e.TryGetProperty(name, out var v) ? v.GetInt32() : fallback;
        private static uint U32(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
        private static Matrix4x4 Local(JsonElement node)
        {
            if (node.TryGetProperty("matrix", out var m))
            {
                var a = m.EnumerateArray().Select(x => x.GetSingle()).ToArray();
                return new(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7], a[8], a[9], a[10], a[11], a[12], a[13], a[14], a[15]);
            }
            Vector3 V(string name, Vector3 fallback) => node.TryGetProperty(name, out var v) ? new(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle()) : fallback;
            Quaternion q = node.TryGetProperty("rotation", out var r) ? new(r[0].GetSingle(), r[1].GetSingle(), r[2].GetSingle(), r[3].GetSingle()) : Quaternion.Identity;
            return Matrix4x4.CreateScale(V("scale", Vector3.One)) * Matrix4x4.CreateFromQuaternion(q) * Matrix4x4.CreateTranslation(V("translation", Vector3.Zero));
        }
    }
}
