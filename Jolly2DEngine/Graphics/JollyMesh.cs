using System.Numerics;
using System.Runtime.InteropServices;
namespace Jolly2DEngine.Graphics;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct JollyVertex3D(Vector3 Position, Vector2 UV, Vector4 Colour, Vector3 Normal = default);
public enum JollyTextureAddress { Clamp, Wrap, Mirror }
public enum JollyBlendMode { Default, Opaque, Alpha, Additive, Premultiplied, Multiply }
public sealed record JollyMeshState(bool DepthTest = true, bool DepthWrite = true, bool AlphaBlend = false, bool CullBack = false, bool Wireframe = false, bool LinearFilter = false, JollyTextureAddress Address = JollyTextureAddress.Clamp, JollyDepthComparison DepthComparison = JollyDepthComparison.LessEqual, JollyBlendMode BlendMode = JollyBlendMode.Default, JollyStencilState? Stencil = null)
{
    public bool IsBlended => BlendMode == JollyBlendMode.Default ? AlphaBlend : BlendMode != JollyBlendMode.Opaque;
}
public enum JollyDepthComparison { LessEqual, Less, Equal, Always, Greater, GreaterEqual, Never, NotEqual }
public sealed class JollyMesh
{
    internal readonly JollyVertex3D[] Vertices;
    internal readonly uint[] Indices;
    public bool Transient { get; }
    public int TriangleCount => Indices.Length / 3;
    public JollyMesh(IEnumerable<JollyVertex3D> vertices, IEnumerable<uint> indices, bool transient = false)
    {
        Transient = transient;
        Vertices = vertices.ToArray();
        Indices = indices.ToArray();
        if (Vertices.Length == 0 || Indices.Length == 0 || Indices.Length % 3 != 0 || Indices.Any(i => i >= Vertices.Length)) throw new ArgumentException("Invalid triangle mesh.");
    }
    internal static JollyMesh CreateSequentialTriangles(List<JollyVertex3D> vertices)
    {
        var indices = new uint[vertices.Count];
        for (int i = 0; i < indices.Length; i++)
        {
            indices[i] = (uint)i;
        }

        return new JollyMesh(vertices.ToArray(), indices);
    }

    private JollyMesh(JollyVertex3D[] ownedVertices, uint[] ownedIndices)
    {
        if (ownedVertices.Length == 0 || ownedVertices.Length % 3 != 0 || ownedVertices.Length != ownedIndices.Length)
        {
            throw new ArgumentException("Invalid sequential triangle mesh.");
        }

        Transient = true;
        Vertices = ownedVertices;
        Indices = ownedIndices;
    }

    public static JollyMesh CreateCube(float size = 1)
    {
        var v = new List<JollyVertex3D>(); var ix = new List<uint>();
        Vector3[] normals = [Vector3.UnitX,-Vector3.UnitX,Vector3.UnitY,-Vector3.UnitY,Vector3.UnitZ,-Vector3.UnitZ];
        foreach(var n in normals)
        {
            var u = Vector3.Normalize(Vector3.Cross(System.Math.Abs(n.Y) > .5f ? Vector3.UnitZ : Vector3.UnitY,n)); var w = Vector3.Cross(n,u); uint b = (uint)v.Count;
            Vector2[] uv = [new(0,1),new(1,1),new(1,0),new(0,0)];
            foreach(var t in uv) v.Add(new((n+u*(2*t.X-1)+w*(1-2*t.Y))*size*.5f,t,Vector4.One,n));
            ix.AddRange([b,b+1,b+2,b,b+2,b+3]);
        }
        return new(v,ix);
    }
}
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct JollySkinVertex(Vector4 Joints, Vector4 Weights);
internal sealed record JollyGpuPose(JollySkinVertex[] Vertices, Matrix4x4[] Palette, Matrix4x4[] Normals, Matrix4x4 Fallback);
public sealed record JollyMeshDraw(JollyMesh Mesh, Matrix4x4 World, Matrix4x4 ViewProjection, JollyTexture? Texture = null, JollyMeshState? State = null, Vector4? Tint = null, JollyMaterial? Material = null, bool SampleOffscreen = false, JollyTexture? SecondTexture = null, JollyTexture? ThirdTexture = null, JollyTexture? FourthTexture = null, string? SampleTarget = null)
{
    public bool CastShadow { get; init; } = true;
    public float LodFade { get; init; }
    internal JollyGpuPose? SkinPose { get; init; }
    public JollyPbrMaterial? Pbr { get; init; }
}
public sealed class JollyCamera3D
{
    public Vector3 Position {get;set;} = new(0,2,5);
    public Vector3 Target {get;set;} = Vector3.Zero;
    public bool Orthographic {get;set;}
    public float FieldOfView {get;set;} = MathF.PI/3;
    public float OrthographicHeight {get;set;} = 5;
    public float Near {get;set;} = .1f;
    public float Far {get;set;} = 1000;
    public Matrix4x4 ViewProjection(float aspect) => Matrix4x4.CreateLookAt(Position,Target,Vector3.UnitY) * (Orthographic ? Matrix4x4.CreateOrthographic(OrthographicHeight*aspect,OrthographicHeight,Near,Far) : Matrix4x4.CreatePerspectiveFieldOfView(FieldOfView,aspect,Near,Far));
}

public enum JollyMeshEffect { None, Greyscale, Scanlines, Tint }
public sealed record JollyMaterial(bool Lit = true, Vector3? LightDirection = null, float Ambient = .25f, float Diffuse = .75f, float Specular = .25f, float Shininess = 24, Vector3? Emissive = null, Vector3? Eye = null, JollyMeshEffect Effect = JollyMeshEffect.None, float AlphaCutoff = 0, JollyPointLight? PointLight = null, JollyPointLight? SecondPointLight = null, JollyMeshShader? Shader = null, JollyHdrEnvironment? Environment = null, float EnvironmentStrength = 1);
public sealed record JollyPbrMaterial(float Metallic = 1, float Roughness = 1, float NormalScale = 1, float OcclusionStrength = 1, Vector3 Emissive = default, JollyTexture? MetallicRoughness = null, JollyTexture? Normal = null, JollyTexture? Occlusion = null, JollyTexture? EmissiveTexture = null);
public sealed record JollyPointLight(Vector3 Position, Vector3 Colour, float Range = 5, float Intensity = 1);
// Shader source must implement VS and PS with the standard mesh input and constants ABI.
public sealed record JollyMeshShader(string Source);

public enum JollyStencilOperation { Keep, Zero, Replace, IncrementSaturate, DecrementSaturate, Invert, Increment, Decrement }
public sealed record JollyStencilFace(JollyDepthComparison Comparison = JollyDepthComparison.Always, JollyStencilOperation Fail = JollyStencilOperation.Keep, JollyStencilOperation DepthFail = JollyStencilOperation.Keep, JollyStencilOperation Pass = JollyStencilOperation.Keep);
public sealed record JollyStencilState(byte Reference = 1, byte ReadMask = 255, byte WriteMask = 255, JollyStencilFace? Front = null, JollyStencilFace? Back = null);
