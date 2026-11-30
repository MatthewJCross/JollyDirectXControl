using System.Numerics;
namespace Jolly2DEngine.Graphics;

/// <summary>Ordered, CPU-side triangle batching for frame-local geometry.</summary>
public sealed class JollyTriangleBatch
{
    private readonly List<JollyMeshDraw> draws = new();
    private readonly List<JollyVertex3D> vertices = new();
    private JollyTexture? texture;
    private JollyMeshState? state;
    private JollyMaterial? material;
    private Matrix4x4 transform;
    public void Add(JollyVertex3D a, JollyVertex3D b, JollyVertex3D c, Matrix4x4 viewProjection, JollyTexture? tex = null, JollyMeshState? renderState = null, JollyMaterial? mat = null)
    {
        if(vertices.Count != 0 && (!ReferenceEquals(texture,tex) || state != renderState || material != mat || transform != viewProjection || vertices.Count >= 65532)) Flush();
        texture=tex; state=renderState; material=mat; transform=viewProjection;
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
    }
    public void Flush()
    {
        if(vertices.Count==0)return;
        var indices=new uint[vertices.Count]; for(int i=0;i<indices.Length;i++)indices[i]=(uint)i;
        draws.Add(new JollyMeshDraw(new JollyMesh(vertices,indices,true),Matrix4x4.Identity,transform,texture,state,Material:material));
        vertices.Clear();
    }
    public JollyMeshDraw[] Finish() { Flush(); var result=draws.ToArray(); draws.Clear(); return result; }
}
