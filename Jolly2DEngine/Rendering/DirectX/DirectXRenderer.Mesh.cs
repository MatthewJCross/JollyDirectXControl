using Jolly2DEngine.Graphics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
namespace Jolly2DEngine.Rendering.DirectX;

public sealed partial class DirectXRenderer
{
    private ID3D11VertexShader? meshVS, instanceVS;
    private ID3D11Buffer? instanceCB;
    private const int InstanceCapacity = 128;
    [StructLayout(LayoutKind.Sequential)]
    private struct InstanceData { public Matrix4x4 MVP; public Vector4 Tint; }
    [System.Runtime.CompilerServices.InlineArray(InstanceCapacity)]
    private struct InstanceBlock { private InstanceData first; }
    private const string InstanceShader = """
        struct InstanceData { row_major float4x4 MVP; float4 Tint; };
        cbuffer Instances : register(b1) { InstanceData Items[128]; };
        P VSInstance(V v, uint id:SV_InstanceID) { P o; o.p=mul(float4(v.p,1),Items[id].MVP); o.uv=v.uv; o.c=v.c*Items[id].Tint; o.n=v.n; o.w=v.p; return o; }
        """;
    private bool instanceUnavailable;
    private bool EnsureInstances()
    {
        if(instanceUnavailable) return false;
        if(instanceVS != null) return true;
        try {
            instanceVS = _device!.CreateVertexShader(CompileMesh("VSInstance","vs_4_0",MeshShader+"\n"+InstanceShader));
            instanceCB = _device.CreateConstantBuffer<InstanceBlock>();
            return true;
        } catch { instanceVS?.Dispose(); instanceVS=null; instanceCB?.Dispose(); instanceCB=null; instanceUnavailable=true; return false; }
    }
    private static bool CanInstance(JollyMeshDraw a, JollyMeshDraw b) =>
        a.LodFade == 0 && b.LodFade == 0 && a.Pbr == null && b.Pbr == null && a.SkinPose == null && b.SkinPose == null && a.Material == null && b.Material == null && !a.SampleOffscreen && !b.SampleOffscreen && a.SampleTarget == b.SampleTarget &&
        !(a.State??defaultMeshState).IsBlended && (a.State??defaultMeshState)==(b.State??defaultMeshState) &&
        ReferenceEquals(a.Mesh,b.Mesh) && ReferenceEquals(a.Texture,b.Texture) && ReferenceEquals(a.SecondTexture,b.SecondTexture) && ReferenceEquals(a.ThirdTexture,b.ThirdTexture) && ReferenceEquals(a.FourthTexture,b.FourthTexture);

    private ID3D11VertexShader? skinVS;
    private ID3D11InputLayout? skinLayout;
    private ID3D11Buffer? skinCB;
    private readonly Dictionary<JollyMesh, ID3D11Buffer> skinBuffers = new();
    [System.Runtime.CompilerServices.InlineArray(128)]
    private struct SkinMatrices { private Matrix4x4 first; }
    [StructLayout(LayoutKind.Sequential)]
    private struct SkinConstants
    {
        public SkinMatrices Palette;
        public SkinMatrices Normals;
        public Matrix4x4 Fallback;
    }
    private const string SkinShader = """
        cbuffer Skin : register(b2) { row_major float4x4 Bones[128]; row_major float4x4 BoneNormals[128]; row_major float4x4 Fallback; };
        P VSSkin(V v, float4 joints:BLENDINDICES, float4 weights:BLENDWEIGHT)
        {
            float3 p=0, n=0; float total=0;
            [unroll] for(int k=0;k<4;k++) {
                float w=weights[k];
                if(w>0) { uint j=(uint)joints[k]; p+=mul(float4(v.p,1),Bones[j]).xyz*w; n+=mul(float4(v.n,0),BoneNormals[j]).xyz*w; total+=w; }
            }
            v.p=total>0?p/total:mul(float4(v.p,1),Fallback).xyz;
            v.n=dot(n,n)>0?normalize(n):v.n;
            return VS(v);
        }
        """;
    private ID3D11VertexShader? crowdVS;
    private ID3D11Buffer? crowdBuffer;
    private ID3D11ShaderResourceView? crowdView;
    private Vector4[] crowdData = [];
    private bool crowdUnavailable;
    private const int CrowdCapacity = 256;
    private const string CrowdShader = """
        StructuredBuffer<float4> CrowdRows : register(t8);
        float4 CrowdTransform(float4 v, uint offset)
        {
            return v.x*CrowdRows[offset]+v.y*CrowdRows[offset+1]+v.z*CrowdRows[offset+2]+v.w*CrowdRows[offset+3];
        }
        P VSCrowd(V v, float4 joints:BLENDINDICES, float4 weights:BLENDWEIGHT, uint id:SV_InstanceID)
        {
            uint bones=(uint)CrowdRows[0].x;
            uint start=1+id*(17+8*bones);
            float3 p=0,n=0; float total=0;
            [unroll] for(int k=0;k<4;k++) {
                float w=weights[k]; uint j=(uint)joints[k];
                if(w>0 && j<bones) {
                    p+=CrowdTransform(float4(v.p,1),start+17+j*8).xyz*w;
                    n+=CrowdTransform(float4(v.n,0),start+21+j*8).xyz*w;
                    total+=w;
                }
            }
            v.p=total>0?p/total:CrowdTransform(float4(v.p,1),start+12).xyz;
            v.n=dot(n,n)>0?normalize(n):v.n;
            P o;
            o.p=CrowdTransform(float4(v.p,1),start);
            o.uv=v.uv;
            o.c=v.c*CrowdRows[start+16];
            o.n=CrowdTransform(float4(v.n,0),start+8).xyz;
            o.w=CrowdTransform(float4(v.p,1),start+4).xyz;
            return o;
        }
        """;
    private bool EnsureCrowd(int bones)
    {
        if (crowdUnavailable) return false;
        try
        {
            crowdVS ??= _device!.CreateVertexShader(CompileMesh("VSCrowd", "vs_5_0", MeshShader + "\n" + CrowdShader));
            int rows = 1 + CrowdCapacity * (17 + 8 * bones);
            if (crowdBuffer != null && crowdData.Length >= rows) return true;
            crowdView?.Dispose();
            crowdBuffer?.Dispose();
            crowdView = null;
            crowdBuffer = null;
            crowdData = new Vector4[rows];
            crowdBuffer = _device!.CreateBuffer(new BufferDescription
            {
                ByteWidth = checked((uint)(rows * 16)),
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.ShaderResource,
                MiscFlags = ResourceOptionFlags.BufferStructured,
                StructureByteStride = 16
            });
            crowdView = _device.CreateShaderResourceView(crowdBuffer);
            return true;
        }
        catch
        {
            crowdVS?.Dispose();
            crowdView?.Dispose();
            crowdBuffer?.Dispose();
            crowdVS = null;
            crowdView = null;
            crowdBuffer = null;
            crowdUnavailable = true;
            return false;
        }
    }
    private static bool CanCrowd(JollyMeshDraw a, JollyMeshDraw b) =>
        a.LodFade == 0 && b.LodFade == 0 && a.SkinPose != null && b.SkinPose != null && a.SkinPose.Palette.Length == b.SkinPose.Palette.Length && ReferenceEquals(a.SkinPose.Vertices,b.SkinPose.Vertices) &&
        ReferenceEquals(a.Mesh,b.Mesh) && !a.Mesh.Transient && a.Material?.Shader == null && a.Material == b.Material && a.Pbr == b.Pbr &&
        !(a.State??defaultMeshState).IsBlended && (a.State??defaultMeshState)==(b.State??defaultMeshState) &&
        !a.SampleOffscreen && !b.SampleOffscreen && a.SampleTarget == null && b.SampleTarget == null &&
        ReferenceEquals(a.Texture,b.Texture) && ReferenceEquals(a.SecondTexture,b.SecondTexture) && ReferenceEquals(a.ThirdTexture,b.ThirdTexture) && ReferenceEquals(a.FourthTexture,b.FourthTexture);
    private static void StoreCrowdMatrix(Vector4[] data, int offset, Matrix4x4 m)
    {
        data[offset] = new Vector4(m.M11, m.M12, m.M13, m.M14);
        data[offset+1] = new Vector4(m.M21, m.M22, m.M23, m.M24);
        data[offset+2] = new Vector4(m.M31, m.M32, m.M33, m.M34);
        data[offset+3] = new Vector4(m.M41, m.M42, m.M43, m.M44);
    }
    private unsafe void DrawCrowd(IReadOnlyList<JollyMeshDraw> draws, int start, int count)
    {
        int bones = draws[start].SkinPose!.Palette.Length;
        int stride = 17 + 8 * bones;
        crowdData[0] = new Vector4(bones, 0, 0, 0);
        for (int i = 0; i < count; i++)
        {
            var draw = draws[start+i];
            var pose = draw.SkinPose!;
            int offset = 1 + i * stride;
            Matrix4x4.Invert(draw.World, out var inv);
            StoreCrowdMatrix(crowdData, offset, draw.World * draw.ViewProjection);
            StoreCrowdMatrix(crowdData, offset+4, draw.World);
            StoreCrowdMatrix(crowdData, offset+8, Matrix4x4.Transpose(inv));
            StoreCrowdMatrix(crowdData, offset+12, pose.Fallback);
            crowdData[offset+16] = draw.Tint ?? Vector4.One;
            for (int j = 0; j < bones; j++)
            {
                StoreCrowdMatrix(crowdData, offset+17+j*8, pose.Palette[j]);
                StoreCrowdMatrix(crowdData, offset+21+j*8, pose.Normals[j]);
            }
        }
        var context = _context!;
        // UpdateSubresource on a default structured buffer; D3D11 buffer box is in bytes.
        // Native ABI follows ID3D11DeviceContext, as in the timestamp query implementation.
        var table = *(nint**)context.NativePointer;
        var update = (delegate* unmanaged[Stdcall]<nint,nint,uint,void*,void*,uint,uint,void>)table[48];
        uint* box = stackalloc uint[6] { 0, 0, 0, (uint)((1+count*stride)*16), 1, 1 };
        context.VSSetShaderResource(8, null!);
        fixed (Vector4* data = crowdData)
        {
            update(context.NativePointer, crowdBuffer!.NativePointer, 0, box, data, 0, 0);
        }
        context.VSSetShaderResource(8, crowdView!);
        context.VSSetShader(crowdVS);
        context.DrawIndexedInstanced((uint)draws[start].Mesh.Indices.Length, (uint)count, 0, 0, 0);
        context.VSSetShaderResource(8, null!);
    }
    private void BindSkin(JollyMeshDraw draw, bool upload)
    {
        var pose = draw.SkinPose!;
        if (skinVS == null)
        {
            var bytes = CompileMesh("VSSkin", "vs_4_0", MeshShader + "\n" + SkinShader);
            skinLayout = _device!.CreateInputLayout([new InputElementDescription("POSITION",0,Format.R32G32B32_Float,0,0),new InputElementDescription("TEXCOORD",0,Format.R32G32_Float,12,0),new InputElementDescription("COLOR",0,Format.R32G32B32A32_Float,20,0),new InputElementDescription("NORMAL",0,Format.R32G32B32_Float,36,0),new InputElementDescription("BLENDINDICES",0,Format.R32G32B32A32_Float,0,1),new InputElementDescription("BLENDWEIGHT",0,Format.R32G32B32A32_Float,16,1)],bytes);
            skinCB = _device.CreateConstantBuffer<SkinConstants>();
            skinVS = _device.CreateVertexShader(bytes);
        }
        if (!skinBuffers.TryGetValue(draw.Mesh, out var buffer))
        {
            buffer = _device!.CreateBuffer(pose.Vertices, BindFlags.VertexBuffer);
            skinBuffers.Add(draw.Mesh, buffer);
        }
        if (upload)
        {
        SkinConstants constants = default;
        constants.Fallback = pose.Fallback;
        for (int i = 0; i < pose.Palette.Length; i++)
        {
            constants.Palette[i] = pose.Palette[i];
            constants.Normals[i] = pose.Normals[i];
        }
        skinCB!.SetData(_context!, constants, MapMode.WriteDiscard);
        }
        _context!.IASetVertexBuffer(1, buffer, 32, 0);
        _context.IASetInputLayout(skinLayout);
        _context.VSSetShader(skinVS);
        _context.VSSetConstantBuffer(2, skinCB);
    }
    private ID3D11PixelShader? meshPS;
    private ID3D11InputLayout? meshLayout;
    private ID3D11Buffer? meshCB;
    private readonly Dictionary<JollyMesh, (ID3D11Buffer VB, ID3D11Buffer IB, long Used)> meshBuffers = new();
    private long meshFrame;
    private ID3D11DepthStencilView? meshDepth, offscreenDepth;
    private ID3D11Texture2D? offscreenTexture;
    private ID3D11RenderTargetView? offscreenTarget;
    private ID3D11ShaderResourceView? offscreenView;
    private int offscreenWidth, offscreenHeight;
    private readonly Dictionary<JollyMeshShader,(ID3D11VertexShader VS, ID3D11PixelShader PS, ID3D11InputLayout Layout)> customMeshShaders = new();
    private int meshWidth, meshHeight;
    private readonly Dictionary<JollyMeshState,(ID3D11DepthStencilState Depth,ID3D11RasterizerState Raster,ID3D11SamplerState Sampler)> meshStates = new();
    private readonly Dictionary<JollyBlendMode, ID3D11BlendState> meshBlendStates = new();
    private ID3D11BlendState? GetMeshBlend(JollyMeshState state)
    {
        if (!state.IsBlended) return null;
        if (state.BlendMode is JollyBlendMode.Default or JollyBlendMode.Alpha) return _blendState;
        if (meshBlendStates.TryGetValue(state.BlendMode, out var cached)) return cached;
        BlendDescription description = new();
        description.RenderTarget[0].BlendEnable = true;
        description.RenderTarget[0].SourceBlend = state.BlendMode switch { JollyBlendMode.Additive => Blend.SourceAlpha, JollyBlendMode.Multiply => Blend.DestinationColor, _ => Blend.One };
        description.RenderTarget[0].DestinationBlend = state.BlendMode switch { JollyBlendMode.Additive => Blend.One, JollyBlendMode.Multiply => Blend.Zero, _ => Blend.InverseSourceAlpha };
        description.RenderTarget[0].BlendOperation = BlendOperation.Add;
        description.RenderTarget[0].SourceBlendAlpha = Blend.One;
        description.RenderTarget[0].DestinationBlendAlpha = Blend.InverseSourceAlpha;
        description.RenderTarget[0].BlendOperationAlpha = BlendOperation.Add;
        description.RenderTarget[0].RenderTargetWriteMask = ColorWriteEnable.All;
        cached = _device!.CreateBlendState(description);
        meshBlendStates.Add(state.BlendMode, cached);
        return cached;
    }
    private static readonly JollyMeshState defaultMeshState = new();
    [StructLayout(LayoutKind.Sequential)]
    private struct MeshConstants { public Matrix4x4 MVP; public Vector4 Tint; public Vector4 Options; public Matrix4x4 World, NormalMatrix; public Vector4 Light, Lighting, Emissive, Eye, PointPosition, PointColour, PointPosition2, PointColour2; public Vector4 PbrFactors, PbrMaps, PbrEmission; public Vector4 EnvPX, EnvNX, EnvPY, EnvNY, EnvPZ, EnvNZ, LodFade; }
    private readonly ID3D11Texture2D?[] cascadeTextures = new ID3D11Texture2D?[2];
    private readonly ID3D11RenderTargetView?[] cascadeTargets = new ID3D11RenderTargetView?[2];
    private readonly ID3D11ShaderResourceView?[] cascadeViews = new ID3D11ShaderResourceView?[2];
    private ID3D11Texture2D? shadowTexture;
    private ID3D11RenderTargetView? shadowTarget;
    private ID3D11ShaderResourceView? shadowView;
    private ID3D11DepthStencilView? shadowDepth;
    private ID3D11PixelShader? shadowPS;
    private ID3D11Buffer? shadowCB;
    private bool shadowUnavailable;
    private const int ShadowSize = 2048;
    [StructLayout(LayoutKind.Sequential)]
    private struct ShadowConstants
    {
        public Matrix4x4 LightVP, NearVP, MidVP;
        public Vector4 Settings, CascadeSettings;
    }
    private bool EnsureShadowMap()
    {
        if (shadowUnavailable) return false;
        if (shadowTarget != null) return true;
        try
        {
            shadowPS = _device!.CreatePixelShader(CompileMesh("PSDepth", "ps_4_0"));
            shadowCB = _device.CreateConstantBuffer<ShadowConstants>();
            shadowTexture = _device.CreateTexture2D(new Texture2DDescription { Width = ShadowSize, Height = ShadowSize, MipLevels = 1, ArraySize = 1, Format = Format.R32_Float, SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Default, BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource });
            shadowTarget = _device.CreateRenderTargetView(shadowTexture);
            shadowView = _device.CreateShaderResourceView(shadowTexture);
            for (int i = 0; i < 2; i++)
            {
                cascadeTextures[i] = _device.CreateTexture2D(new Texture2DDescription { Width = ShadowSize, Height = ShadowSize, MipLevels = 1, ArraySize = 1, Format = Format.R32_Float, SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Default, BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource });
                cascadeTargets[i] = _device.CreateRenderTargetView(cascadeTextures[i]!);
                cascadeViews[i] = _device.CreateShaderResourceView(cascadeTextures[i]!);
            }
            using var depth = _device.CreateTexture2D(new Texture2DDescription { Width = ShadowSize, Height = ShadowSize, MipLevels = 1, ArraySize = 1, Format = Format.D24_UNorm_S8_UInt, SampleDescription = new SampleDescription(1, 0), Usage = ResourceUsage.Default, BindFlags = BindFlags.DepthStencil });
            shadowDepth = _device.CreateDepthStencilView(depth);
            return true;
        }
        catch
        {
            DisposeShadowMap();
            shadowUnavailable = true;
            return false;
        }
    }
    private void DisposeShadowMap()
    {
        for (int i = 0; i < 2; i++)
        {
            cascadeViews[i]?.Dispose();
            cascadeTargets[i]?.Dispose();
            cascadeTextures[i]?.Dispose();
            cascadeViews[i] = null;
            cascadeTargets[i] = null;
            cascadeTextures[i] = null;
        }
        shadowDepth?.Dispose(); shadowDepth = null;
        shadowView?.Dispose(); shadowView = null;
        shadowTarget?.Dispose(); shadowTarget = null;
        shadowTexture?.Dispose(); shadowTexture = null;
        shadowPS?.Dispose(); shadowPS = null;
        shadowCB?.Dispose(); shadowCB = null;
    }
    private JollyHdrEnvironment? uploadedEnvironment;
    private ID3D11ShaderResourceView? hdrView;

    private ID3D11ShaderResourceView? GetHdrView(JollyHdrEnvironment? environment)
    {
        if (environment == null || environment.MipPixels.Length == 0) return null;
        if (ReferenceEquals(uploadedEnvironment, environment)) return hdrView;
        hdrView?.Dispose();
        hdrView = null;
        uploadedEnvironment = environment;
        var handles = new GCHandle[environment.MipPixels.Length];
        try
        {
            var data = new SubresourceData[handles.Length];
            for (int i = 0; i < handles.Length; i++)
            {
                handles[i] = GCHandle.Alloc(environment.MipPixels[i], GCHandleType.Pinned);
                data[i] = new SubresourceData(handles[i].AddrOfPinnedObject(), (uint)(System.Math.Max(1, environment.Width >> i) * 16), 0);
            }
            using var texture = _device!.CreateTexture2D(new Texture2DDescription { Width = (uint)environment.Width, Height = (uint)environment.Height, MipLevels = (uint)data.Length, ArraySize = 1, Format = Format.R32G32B32A32_Float, SampleDescription = new SampleDescription(1,0), Usage = ResourceUsage.Immutable, BindFlags = BindFlags.ShaderResource }, data);
            hdrView = _device.CreateShaderResourceView(texture);
        }
        catch
        {
            hdrView?.Dispose();
            hdrView = null;
        }
        finally
        {
            foreach (var handle in handles)
            {
                if (handle.IsAllocated) handle.Free();
            }
        }
        return hdrView;
    }
    private const string MeshShader = """
        cbuffer Constants : register(b0) { row_major float4x4 MVP; float4 Tint; float4 Options; row_major float4x4 World; row_major float4x4 NormalMatrix; float4 Light; float4 Lighting; float4 Emissive; float4 Eye; float4 PointPosition; float4 PointColour; float4 PointPosition2; float4 PointColour2; float4 PbrFactors; float4 PbrMaps; float4 PbrEmission; float4 EnvPX; float4 EnvNX; float4 EnvPY; float4 EnvNY; float4 EnvPZ; float4 EnvNZ; float4 LodFade; };
        Texture2D Tex : register(t0); Texture2D MR : register(t4); Texture2D NM : register(t5); Texture2D AO : register(t6); Texture2D EM : register(t7); SamplerState Samp : register(s0);
        struct V { float3 p:POSITION; float2 uv:TEXCOORD0; float4 c:COLOR0; float3 n:NORMAL; };
        struct P { float4 p:SV_POSITION; float2 uv:TEXCOORD0; float4 c:COLOR0; float3 n:TEXCOORD1; float3 w:TEXCOORD2; };
        P VS(V v) { P o; o.p=mul(float4(v.p,1),MVP); o.uv=v.uv; o.c=v.c*Tint; o.n=mul(float4(v.n,0),NormalMatrix).xyz; o.w=mul(float4(v.p,1),World).xyz; return o; }
        cbuffer ShadowConstants : register(b3) { row_major float4x4 LightVP; row_major float4x4 NearVP; row_major float4x4 MidVP; float4 ShadowSettings; float4 CascadeSettings; };
        Texture2D<float> ShadowMap : register(t9);
        Texture2D<float> NearMap : register(t10);
        Texture2D<float> MidMap : register(t11);
        Texture2D<float4> HdrMap : register(t12);
        float PSDepth(P p):SV_TARGET { if(Options.w>0) clip(p.c.a*(Options.x>0.5?Tex.Sample(Samp,p.uv).a:1)-Options.w); return p.p.z; }
        float SampleShadow(float3 world, row_major float4x4 lightMatrix, int level, out float edge) {
            float4 q=mul(float4(world,1),lightMatrix);
            float3 ndc=q.xyz/q.w;
            float2 uv=ndc.xy*float2(.5,-.5)+.5;
            edge=min(min(min(uv.x,uv.y),min(1-uv.x,1-uv.y)),min(ndc.z,1-ndc.z));
            if(edge<=0) return 1;
            int2 pixel=int2(uv*ShadowSettings.y); float sum=0;
            [unroll] for(int y=-1;y<=1;y++) [unroll] for(int x=-1;x<=1;x++) {
                int2 at=clamp(pixel+int2(x,y),int2(0,0),int2(ShadowSettings.y-1,ShadowSettings.y-1));
                float depth=level==0?NearMap.Load(int3(at,0)):level==1?MidMap.Load(int3(at,0)):ShadowMap.Load(int3(at,0));
                sum+=ndc.z-ShadowSettings.z<=depth?1:0;
            }
            return lerp(1,sum/9,ShadowSettings.w);
        }
        float ShadowVisibility(float3 world) {
            if(ShadowSettings.x<0.5) return 1;
            float edge;
            float farValue=SampleShadow(world,LightVP,2,edge);
            if(CascadeSettings.x<0.5) return farValue;
            float midValue=SampleShadow(world,MidVP,1,edge);
            float result=lerp(farValue,midValue,saturate(edge*20));
            float nearValue=SampleShadow(world,NearVP,0,edge);
            return lerp(result,nearValue,saturate(edge*20));
        }
        float3 PointContribution(float3 n,float3 w,float4 pos,float4 col) { float3 delta=pos.xyz-w; float dist=length(delta); float a=saturate(1-dist/max(pos.w,.0001)); return col.rgb*col.w*a*a*saturate(dot(n,delta/max(dist,.0001))); }
        float3 Linear(float3 c) { return lerp(c/12.92,pow(max((c+.055)/1.055,0),2.4),step(.04045,c)); }
        float3 Gamma(float3 c) { return lerp(c*12.92,1.055*pow(max(c,0),1.0/2.4)-.055,step(.0031308,c)); }
        float3 EnvironmentRadiance(float3 d) {
            float3 w=d*d;
            return w.x*(d.x>=0?EnvPX.rgb:EnvNX.rgb)+w.y*(d.y>=0?EnvPY.rgb:EnvNY.rgb)+w.z*(d.z>=0?EnvPZ.rgb:EnvNZ.rgb);
        }
        float3 PbrLight(P p,float3 base) {
            float3 n=normalize(p.n); float3 dp1=ddx(p.w),dp2=ddy(p.w); float2 du1=ddx(p.uv),du2=ddy(p.uv);
            float det=du1.x*du2.y-du1.y*du2.x;
            if(PbrMaps.y>0.5 && abs(det)>1e-8) {
                float3 t=(dp1*du2.y-dp2*du1.y)/det; t-=n*dot(n,t);
                if(dot(t,t)>1e-10) { t=normalize(t); float3 b=normalize(cross(n,t)); float3 rawB=(dp2*du1.x-dp1*du2.x)/det; b*=dot(b,rawB)<0?-1:1; float3 map=NM.Sample(Samp,p.uv).xyz*2-1; map.xy*=PbrFactors.z; n=normalize(t*map.x+b*map.y+n*map.z); }
            }
            float4 mr=PbrMaps.x>0.5?MR.Sample(Samp,p.uv):float4(1,1,1,1);
            float metal=saturate(PbrFactors.x*mr.b), rough=clamp(PbrFactors.y*mr.g,.045,1);
            float3 l=normalize(Light.xyz),v=normalize(Eye.xyz-p.w),h=normalize(l+v);
            float nl=saturate(dot(n,l)),nv=max(saturate(dot(n,v)),.0001),nh=saturate(dot(n,h)),vh=saturate(dot(v,h));
            float a=rough*rough,a2=a*a,d=nh*nh*(a2-1)+1; float D=a2/max(3.14159265*d*d,1e-7);
            float k=(rough+1)*(rough+1)/8; float G=nv/(nv*(1-k)+k)*nl/max(nl*(1-k)+k,1e-6);
            float3 f0=lerp(float3(.04,.04,.04),base,metal), F=f0+(1-f0)*pow(1-vh,5);
            float3 direct=((1-F)*(1-metal)*base/3.14159265+D*G*F/max(4*nv*nl,.0001))*nl*Lighting.y*3.14159265;
            float ao=PbrMaps.z>0.5?lerp(1,AO.Sample(Samp,p.uv).r,PbrFactors.w):1;
            float3 emission=PbrEmission.rgb*(PbrMaps.w>0.5?Linear(EM.Sample(Samp,p.uv).rgb):float3(1,1,1));
            float3 ambient=base*(1-metal)*Lighting.x*ao;
            if(EnvPX.w>0) {
                float3 fresnel=f0+(1-f0)*pow(1-nv,5);
                float3 average=(EnvPX.rgb+EnvNX.rgb+EnvPY.rgb+EnvNY.rgb+EnvPZ.rgb+EnvNZ.rgb)/6;
                float3 reflected=lerp(EnvironmentRadiance(reflect(-v,n)),average,rough*rough);
                if(EnvNX.w>0) {
                    float3 r=reflect(-v,n);
                    float2 uv=float2(frac(atan2(r.z,r.x)/6.2831853+1),acos(clamp(r.y,-1,1))/3.14159265);
                    reflected=HdrMap.SampleLevel(Samp,uv,rough*rough*EnvNX.w).rgb;
                }
                ambient=((1-fresnel)*(1-metal)*base*EnvironmentRadiance(n)+fresnel*reflected)*ao*EnvPX.w;
                float3 hdr=max(direct*ShadowVisibility(p.w)+ambient+emission,0);
                return Gamma(hdr/(1+hdr));
            }
            return Gamma(max(direct*ShadowVisibility(p.w)+ambient+emission,0));
        }
        float4 PS(P p):SV_TARGET {
            if(LodFade.x!=0) {
                float noise=frac(52.9829189*frac(dot(floor(p.p.xy),float2(.06711056,.00583715))));
                clip(LodFade.x>0?LodFade.x-noise:noise+LodFade.x);
            }
            float4 c=p.c*(Options.x>0.5 ? Tex.Sample(Samp,p.uv) : float4(1,1,1,1));
            if(Options.w>0) clip(c.a-Options.w);
            if(PbrEmission.w>0.5) { c.rgb=PbrLight(p,p.c.rgb*(Options.x>0.5?Linear(Tex.Sample(Samp,p.uv).rgb):float3(1,1,1))); }
            else if(Options.y>0.5 && dot(p.n,p.n)>0.00001) { float3 n=normalize(p.n); float3 l=normalize(Light.xyz); float d=saturate(dot(n,l)); float3 h=normalize(l+normalize(Eye.xyz-p.w)); float spec=d>0?pow(saturate(dot(n,h)),max(1,Lighting.w))*Lighting.z:0; c.rgb=c.rgb*(Lighting.x+Lighting.y*d*ShadowVisibility(p.w)+PointContribution(n,p.w,PointPosition,PointColour)+PointContribution(n,p.w,PointPosition2,PointColour2))+spec*ShadowVisibility(p.w)+Emissive.xyz; }
            if(Options.z==1) c.rgb=dot(c.rgb,float3(.299,.587,.114));
            if(Options.z==2) c.rgb*=lerp(.55,1,fmod(floor(p.p.y),2));
            if(Options.z==3) c.rgb*=float3(.6,1,.7);
            return saturate(c); }
        """;
    [DllImport("d3dcompiler_47.dll", CallingConvention=CallingConvention.StdCall)]
    private static extern int D3DCompile(byte[] source, nuint length, IntPtr name, IntPtr defines, IntPtr include, [MarshalAs(UnmanagedType.LPStr)] string entry, [MarshalAs(UnmanagedType.LPStr)] string target, uint flags, uint flags2, out IntPtr code, out IntPtr errors);
    private static unsafe byte[] CompileMesh(string entry,string target,string? shaderSource=null)
    {
        byte[] source=Encoding.UTF8.GetBytes(shaderSource??MeshShader);
        int hr=D3DCompile(source,(nuint)source.Length,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,entry,target,0,0,out var code,out var errors);
        try { if(hr<0 && errors!=IntPtr.Zero) { var ev=*(IntPtr**)errors; var ep=((delegate* unmanaged[Stdcall]<IntPtr,IntPtr>)ev[3])(errors); throw new InvalidOperationException(Marshal.PtrToStringAnsi(ep)); } Marshal.ThrowExceptionForHR(hr); var vt=*(IntPtr**)code; var ptr=((delegate* unmanaged[Stdcall]<IntPtr,IntPtr>)vt[3])(code); var size=((delegate* unmanaged[Stdcall]<IntPtr,nuint>)vt[4])(code); return new ReadOnlySpan<byte>((void*)ptr,checked((int)size)).ToArray(); }
        finally { if(code!=IntPtr.Zero) Marshal.Release(code); if(errors!=IntPtr.Zero) Marshal.Release(errors); }
    }
    private void InitMeshes()
    {
        if(meshVS!=null) return;
        var vs=CompileMesh("VS","vs_4_0"); var ps=CompileMesh("PS","ps_4_0");
        meshVS=_device!.CreateVertexShader(vs); meshPS=_device.CreatePixelShader(ps);
        meshLayout=_device.CreateInputLayout([new InputElementDescription("POSITION",0,Format.R32G32B32_Float,0,0),new InputElementDescription("TEXCOORD",0,Format.R32G32_Float,12,0),new InputElementDescription("COLOR",0,Format.R32G32B32A32_Float,20,0),new InputElementDescription("NORMAL",0,Format.R32G32B32_Float,36,0)],vs);
        meshCB=_device.CreateConstantBuffer<MeshConstants>();
    }
    private void EnsureMeshDepth(int width,int height)
    {
        if(meshDepth!=null && meshWidth==width && meshHeight==height) return;
        meshDepth?.Dispose();
        using var tex=_device!.CreateTexture2D(new Texture2DDescription { Width=(uint)width,Height=(uint)height,MipLevels=1,ArraySize=1,Format=Format.D24_UNorm_S8_UInt,SampleDescription=new SampleDescription(1,0),Usage=ResourceUsage.Default,BindFlags=BindFlags.DepthStencil });
        meshDepth=_device.CreateDepthStencilView(tex); meshWidth=width; meshHeight=height;
    }
    private (ID3D11DepthStencilState Depth,ID3D11RasterizerState Raster,ID3D11SamplerState Sampler) GetMeshState(JollyMeshState s)
    {
        if(meshStates.TryGetValue(s,out var result)) return result;
        var depth=DepthStencilDescription.Default; depth.DepthEnable=s.DepthTest; depth.DepthWriteMask=s.DepthWrite?DepthWriteMask.All:DepthWriteMask.Zero; depth.DepthFunc=s.DepthComparison switch { JollyDepthComparison.Less=>ComparisonFunction.Less, JollyDepthComparison.Equal=>ComparisonFunction.Equal, JollyDepthComparison.Always=>ComparisonFunction.Always, JollyDepthComparison.Greater=>ComparisonFunction.Greater, JollyDepthComparison.GreaterEqual=>ComparisonFunction.GreaterEqual, JollyDepthComparison.Never=>ComparisonFunction.Never, JollyDepthComparison.NotEqual=>ComparisonFunction.NotEqual, _=>ComparisonFunction.LessEqual };
        var raster=new RasterizerDescription { FillMode=s.Wireframe?FillMode.Wireframe:FillMode.Solid,CullMode=s.CullBack?CullMode.Back:CullMode.None,FrontCounterClockwise=true,DepthClipEnable=true };
        var sampler=s.LinearFilter?SamplerDescription.LinearClamp:SamplerDescription.PointClamp;
        sampler.AddressU=sampler.AddressV=sampler.AddressW=s.Address switch { JollyTextureAddress.Wrap=>TextureAddressMode.Wrap,JollyTextureAddress.Mirror=>TextureAddressMode.Mirror,_=>TextureAddressMode.Clamp };
        if(s.Stencil is { } stencil) {
            depth.StencilEnable=true; depth.StencilReadMask=stencil.ReadMask; depth.StencilWriteMask=stencil.WriteMask;
            depth.FrontFace=StencilFace(stencil.Front ?? new()); depth.BackFace=StencilFace(stencil.Back ?? stencil.Front ?? new());
        }
        result=(_device!.CreateDepthStencilState(depth),_device.CreateRasterizerState(raster),_device.CreateSamplerState(sampler)); meshStates.Add(s,result); return result;
    }
    private ID3D11Buffer? streamVB, streamIB;
    private int streamVertexCapacity, streamIndexCapacity;
    private ID3D11Buffer EnsureStream(ref ID3D11Buffer? buffer, ref int capacity, int count, int stride, BindFlags bind)
    {
        if (buffer != null && capacity >= count) return buffer;
        int next = System.Math.Max(256, capacity);
        while (next < count) next = checked(next * 2);
        var replacement = _device!.CreateBuffer(new BufferDescription { ByteWidth = checked((uint)(next * stride)), Usage = ResourceUsage.Dynamic, BindFlags = bind, CPUAccessFlags = CpuAccessFlags.Write });
        buffer?.Dispose(); buffer = replacement; capacity = next;
        return replacement;
    }
    private unsafe void UploadStream<T>(ID3D11Buffer buffer, T[] data) where T : unmanaged
    {
        var mapped = _context!.Map(buffer, 0, MapMode.WriteDiscard);
        try { data.AsSpan().CopyTo(new Span<T>((void*)mapped.DataPointer, data.Length)); }
        finally { _context.Unmap(buffer, 0); }
    }
    private (ID3D11Buffer VB, ID3D11Buffer IB, long Used) StreamMesh(JollyMesh mesh)
    {
        var vb = EnsureStream(ref streamVB, ref streamVertexCapacity, mesh.Vertices.Length, Marshal.SizeOf<JollyVertex3D>(), BindFlags.VertexBuffer);
        var ib = EnsureStream(ref streamIB, ref streamIndexCapacity, mesh.Indices.Length, sizeof(uint), BindFlags.IndexBuffer);
        UploadStream(vb, mesh.Vertices); UploadStream(ib, mesh.Indices);
        return (vb, ib, meshFrame);
    }
    private (ID3D11Buffer VB, ID3D11Buffer IB, long Used) GetMeshBuffers(JollyMesh mesh)
    {
        if (!meshBuffers.TryGetValue(mesh, out var buffers))
        {
            var vb = _device!.CreateBuffer(mesh.Vertices, BindFlags.VertexBuffer);
            try { buffers = (vb, _device.CreateBuffer(mesh.Indices, BindFlags.IndexBuffer), meshFrame); }
            catch { vb.Dispose(); throw; }
        }
        buffers.Used = meshFrame;
        meshBuffers[mesh] = buffers;
        return buffers;
    }
    private readonly List<JollyMesh> expiredMeshes = new();
    private void TrimMeshBuffers()
    {
        expiredMeshes.Clear();
        try
        {
            foreach (var entry in meshBuffers)
            {
                if (meshFrame - entry.Value.Used > 120)
                {
                    expiredMeshes.Add(entry.Key);
                }
            }

            foreach (var mesh in expiredMeshes)
            {
                var buffers = meshBuffers[mesh];
                buffers.VB.Dispose();
                buffers.IB.Dispose();
                meshBuffers.Remove(mesh);
                if (skinBuffers.Remove(mesh, out var skinBuffer)) skinBuffer.Dispose();
            }
        }
        finally
        {
            expiredMeshes.Clear();
        }
    }
    private JollyRenderFrame? lastExecutedTargetFrame;
    private void RenderMeshes(JollyRenderFrame frame)
    {
        meshFrame++;
        if(meshFrame % 60 == 0) TrimMeshBuffers();
        if(frame.Meshes.Count==0 && frame.OffscreenMeshes.Count==0 && frame.TargetPasses.Count==0) return;
        InitMeshes();
        if(frame.OffscreenMeshes.Count>0) {
            bool newTarget = false;
            if(offscreenTexture==null || offscreenWidth!=frame.OffscreenWidth || offscreenHeight!=frame.OffscreenHeight) {
                _context!.PSSetShaderResource(0,null!);
                offscreenDepth?.Dispose(); offscreenDepth=null; offscreenView?.Dispose(); offscreenTarget?.Dispose(); offscreenTexture?.Dispose();
                newTarget = true; offscreenWidth=frame.OffscreenWidth; offscreenHeight=frame.OffscreenHeight;
                offscreenTexture=_device!.CreateTexture2D(new Texture2DDescription { Width=(uint)offscreenWidth,Height=(uint)offscreenHeight,MipLevels=1,ArraySize=1,Format=Format.R8G8B8A8_UNorm,SampleDescription=new SampleDescription(1,0),Usage=ResourceUsage.Default,BindFlags=BindFlags.RenderTarget|BindFlags.ShaderResource });
                offscreenTarget=_device.CreateRenderTargetView(offscreenTexture); offscreenView=_device.CreateShaderResourceView(offscreenTexture);
            }
            _context!.PSSetShaderResource(0,null!);
            if(newTarget || frame.ClearOffscreenColour) _context.ClearRenderTargetView(offscreenTarget!,new Color4(frame.OffscreenClearColour.X,frame.OffscreenClearColour.Y,frame.OffscreenClearColour.Z,frame.OffscreenClearColour.W));
            RenderMeshPass(OrderMeshes(frame.OffscreenMeshes, frame.SortTransparentMeshes),offscreenTarget!,offscreenWidth,offscreenHeight,false,newTarget || frame.ClearOffscreenDepth,clearStencil:newTarget || frame.ClearStencil);
        }
        if (!frame.QueueTargetPasses && (!frame.ExecuteTargetPassesOnce || !ReferenceEquals(lastExecutedTargetFrame, frame)))
        {
            foreach(var pass in frame.TargetPasses) RenderNamedTarget(pass);
            lastExecutedTargetFrame = frame;
        }
        if(frame.Meshes.Count>0)
        {
            var shadow = frame.DirectionalShadow;
            bool enabled = shadow != null && EnsureShadowMap();
            if (enabled && shadow != null)
            {
                var casters = frame.Meshes.Where(d => d.CastShadow && d.Material?.Shader == null && !(d.State ?? defaultMeshState).IsBlended && (d.State ?? defaultMeshState).DepthWrite).Select(d => d with { ViewProjection = shadow.LightViewProjection, State = (d.State ?? defaultMeshState) with { Wireframe = false, DepthTest = true, DepthWrite = true, DepthComparison = JollyDepthComparison.LessEqual, Stencil = null } }).ToArray();
                _context!.PSSetShaderResource(9, null!);
                _context.PSSetShaderResource(10, null!);
                _context.PSSetShaderResource(11, null!);
                if (shadow.NearViewProjection.HasValue && shadow.MidViewProjection.HasValue)
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var matrix = i == 0 ? shadow.NearViewProjection.Value : shadow.MidViewProjection.Value;
                        _context.ClearRenderTargetView(cascadeTargets[i]!, new Color4(1,1,1,1));
                        RenderMeshPass(casters.Select(d => d with { ViewProjection = matrix }).ToArray(), cascadeTargets[i]!, ShadowSize, ShadowSize, false, customDepth: shadowDepth, shadowPass: true);
                    }
                }
                _context.ClearRenderTargetView(shadowTarget!, new Color4(1,1,1,1));
                RenderMeshPass(casters, shadowTarget!, ShadowSize, ShadowSize, false, customDepth: shadowDepth, shadowPass: true);
                shadowCB!.SetData(_context, new ShadowConstants { LightVP = shadow.LightViewProjection, NearVP = shadow.NearViewProjection ?? Matrix4x4.Identity, MidVP = shadow.MidViewProjection ?? Matrix4x4.Identity, CascadeSettings = new Vector4(shadow.NearViewProjection.HasValue && shadow.MidViewProjection.HasValue ? 1 : 0,0,0,0), Settings = new Vector4(1, ShadowSize, shadow.Bias, shadow.Strength) }, MapMode.WriteDiscard);
                _context.PSSetShaderResource(9, shadowView!);
                _context.PSSetShaderResource(10, cascadeViews[0]!);
                _context.PSSetShaderResource(11, cascadeViews[1]!);
            }
            else if (shadowCB != null)
            {
                shadowCB.SetData(_context!, default(ShadowConstants), MapMode.WriteDiscard);
            }
            _context!.PSSetConstantBuffer(3, enabled ? shadowCB : null!);
            try { RenderMeshPass(OrderMeshes(frame.Meshes, frame.SortTransparentMeshes),_renderTargetView!,_width,_height,true,clearStencil:frame.ClearStencil); }
            finally { _context.PSSetShaderResource(10, null!); _context.PSSetShaderResource(11, null!); _context.PSSetShaderResource(9, null!); _context.PSSetConstantBuffer(3, null!); }
        }
    }
    // Opt-in: preserve submission order for callers that require exact blending order.
    private static IReadOnlyList<JollyMeshDraw> OrderMeshes(IReadOnlyList<JollyMeshDraw> draws, bool sort)
    {
        if (!sort || !draws.Any(d => d.State?.IsBlended == true)) return draws;
        static float Depth(JollyMeshDraw d)
        {
            var p = Vector4.Transform(new Vector4(0,0,0,1), d.World * d.ViewProjection);
            return p.W != 0 ? p.Z / p.W : p.Z;
        }
        return draws.Where(d => d.State?.IsBlended != true)
            .Concat(draws.Where(d => d.State?.IsBlended == true).OrderByDescending(Depth)).ToArray();
    }

    private sealed record PendingCapture(ID3D11Texture2D Staging, int Width, int Height, TaskCompletionSource<JollyPixelCapture> Completion, long Started);
    private readonly List<PendingCapture> pendingCaptures = new();
    public Task<JollyPixelCapture> CaptureOffscreenAsync(string? targetName = null)
    {
        var completion = new TaskCompletionSource<JollyPixelCapture>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Capture()
        {
            ID3D11Texture2D? staging = null;
            try {
                var source=offscreenTexture; int width=offscreenWidth,height=offscreenHeight;
                if(targetName!=null) { if(!namedTargets.TryGetValue(targetName,out var named)) throw new InvalidOperationException("Unknown target."); source=named.Texture; width=named.Width; height=named.Height; }
                if (_disposed || source == null || _device == null || _context == null) throw new InvalidOperationException("No offscreen frame is available.");
                if (pendingCaptures.Count >= 3) throw new InvalidOperationException("Capture queue is full.");
                staging = _device.CreateTexture2D(new Texture2DDescription { Width=(uint)width, Height=(uint)height, MipLevels=1, ArraySize=1, Format=Format.R8G8B8A8_UNorm, SampleDescription=new SampleDescription(1,0), Usage=ResourceUsage.Staging, CPUAccessFlags=CpuAccessFlags.Read });
                _context.CopyResource(staging, source);
                pendingCaptures.Add(new(staging,width,height,completion,Environment.TickCount64));
                staging = null;
            } catch(Exception ex) { staging?.Dispose(); completion.TrySetException(ex); }
        }
        if (IsRenderThread) Capture();
        else if (_renderThreadRunning) QueueRenderCommand(Capture);
        else completion.TrySetException(new InvalidOperationException("Renderer is not running."));
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }
    private void PollCaptures()
    {
        for(int i=pendingCaptures.Count-1;i>=0;i--) {
            var p=pendingCaptures[i];
            try {
                if(Environment.TickCount64-p.Started>=5000) throw new TimeoutException("GPU capture timed out.");
                var result=_context!.Map(p.Staging,0,MapMode.Read,Vortice.Direct3D11.MapFlags.DoNotWait,out var mapped);
                if(result.Code==unchecked((int)0x887A000A)) continue; // DXGI_ERROR_WAS_STILL_DRAWING
                result.CheckError();
                try {
                    int stride=checked(p.Width*4); var pixels=new byte[checked(stride*p.Height)];
                    for(int y=0;y<p.Height;y++) Marshal.Copy(IntPtr.Add(mapped.DataPointer,checked(y*(int)mapped.RowPitch)),pixels,y*stride,stride);
                    p.Completion.TrySetResult(new JollyPixelCapture(p.Width,p.Height,pixels));
                } finally { _context.Unmap(p.Staging,0); }
            } catch(Exception ex) { p.Completion.TrySetException(ex); }
            p.Staging.Dispose(); pendingCaptures.RemoveAt(i);
        }
    }
    private void CancelCaptures()
    {
        foreach(var p in pendingCaptures) { p.Staging.Dispose(); p.Completion.TrySetCanceled(); }
        pendingCaptures.Clear();
    }

    private void RenderMeshPass(IReadOnlyList<JollyMeshDraw> draws, ID3D11RenderTargetView target,int width,int height,bool allowOffscreen,bool clearDepth=true, ID3D11DepthStencilView? customDepth=null, bool clearStencil=true, string? activeTarget=null, bool shadowPass=false)
    {
        if(customDepth!=null) { }
        else if(allowOffscreen) EnsureMeshDepth(width,height);
        else if(offscreenDepth==null) {
            using var tex=_device!.CreateTexture2D(new Texture2DDescription { Width=(uint)width,Height=(uint)height,MipLevels=1,ArraySize=1,Format=Format.D24_UNorm_S8_UInt,SampleDescription=new SampleDescription(1,0),Usage=ResourceUsage.Default,BindFlags=BindFlags.DepthStencil });
            offscreenDepth=_device.CreateDepthStencilView(tex);
        }
        var depthView=customDepth ?? (allowOffscreen?meshDepth:offscreenDepth);
        var ctx=_context!;
        ctx.OMSetRenderTargets(target,depthView);
        ctx.RSSetViewport(new Viewport(0,0,width,height,0,1));
        if(clearDepth || clearStencil) ctx.ClearDepthStencilView(depthView!, (clearDepth?DepthStencilClearFlags.Depth:0) | (clearStencil?DepthStencilClearFlags.Stencil:0),1,0);
        try {
            ctx.PSSetShaderResource(0,null!); ctx.IASetInputLayout(meshLayout); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); ctx.VSSetShader(meshVS); ctx.PSSetShader(shadowPass ? shadowPS : meshPS); ctx.VSSetConstantBuffer(0,meshCB); ctx.PSSetConstantBuffer(0,meshCB);
            JollyMesh? previousMesh = null;
            JollyMeshState? previousState = null;
            JollyMeshShader? previousShader = null;
            bool previousSkin = false;
            JollyGpuPose? uploadedPose = null;
            ID3D11ShaderResourceView? previousView = null;
            for(int drawIndex=0;drawIndex<draws.Count;drawIndex++) {
                var draw=draws[drawIndex];
                int batch=1;
                while(batch<InstanceCapacity && drawIndex+batch<draws.Count && CanInstance(draw,draws[drawIndex+batch])) batch++;
                if(batch>1 && !EnsureInstances()) batch=1;
                bool crowd = false;
                if (draw.SkinPose != null && CanCrowd(draw,draw))
                {
                    while(batch<CrowdCapacity && drawIndex+batch<draws.Count && CanCrowd(draw,draws[drawIndex+batch])) batch++;
                    crowd = batch>1 && EnsureCrowd(draw.SkinPose.Palette.Length);
                    if (!crowd) batch=1;
                }
                var s=draw.State??defaultMeshState; var state=GetMeshState(s);
                ID3D11ShaderResourceView? view=null;
                if(draw.Texture!=null && (draw.Texture.RendererTexture is not DirectXTexture tex || !_textureViews.TryGetValue(tex,out view))) continue;
                if(draw.SampleTarget is { } name) { if(name==activeTarget || !namedTargets.TryGetValue(name,out var sampled)) continue; view=sampled.View; }
                if(draw.SampleOffscreen) { if(!allowOffscreen || offscreenView==null) continue; view=offscreenView; }
                if (!ReferenceEquals(previousMesh, draw.Mesh)) {
                    var buffers = draw.Mesh.Transient ? StreamMesh(draw.Mesh) : GetMeshBuffers(draw.Mesh);
                    ctx.IASetVertexBuffer(0,buffers.VB,48,0); ctx.IASetIndexBuffer(buffers.IB,Format.R32_UInt,0);
                    previousMesh = draw.Mesh;
                }
                var m=draw.Material;
                var pbr=draw.Pbr;
                var environmentView = shadowPass ? null : GetHdrView(m?.Environment);
                ctx.PSSetShaderResource(12, environmentView!);
                ID3D11ShaderResourceView? PbrView(JollyTexture? texture)
                {
                    return texture?.RendererTexture is DirectXTexture dx && _textureViews.TryGetValue(dx, out var resource) ? resource : null;
                }
                var mrView=PbrView(pbr?.MetallicRoughness);
                var normalView=PbrView(pbr?.Normal);
                var aoView=PbrView(pbr?.Occlusion);
                var emissionView=PbrView(pbr?.EmissiveTexture);
                ctx.PSSetShaderResource(4,mrView!);
                ctx.PSSetShaderResource(5,normalView!);
                ctx.PSSetShaderResource(6,aoView!);
                ctx.PSSetShaderResource(7,emissionView!);
                if (m?.Shader != previousShader || previousSkin) {
                    if(m?.Shader is { } shader) { var custom=GetCustomMeshShader(shader); ctx.VSSetShader(custom.VS); ctx.PSSetShader(custom.PS); ctx.IASetInputLayout(custom.Layout); }
                    else { ctx.VSSetShader(meshVS); ctx.PSSetShader(shadowPass ? shadowPS : meshPS); ctx.IASetInputLayout(meshLayout); }
                    previousShader = m?.Shader;
                }
                if (draw.SkinPose != null)
                {
                    BindSkin(draw, !crowd && !ReferenceEquals(uploadedPose, draw.SkinPose));
                    if (!crowd) uploadedPose = draw.SkinPose;
                }
                previousSkin = draw.SkinPose != null;
                Matrix4x4.Invert(draw.World,out var inv);
                meshCB!.SetData(ctx,new MeshConstants { MVP=draw.World*draw.ViewProjection,Tint=draw.Tint??Vector4.One,Options=new Vector4(view!=null?1:0,m?.Lit==true?1:0,(float)(m?.Effect??JollyMeshEffect.None),m?.AlphaCutoff??0),World=draw.World,NormalMatrix=Matrix4x4.Transpose(inv),Light=new Vector4(m?.LightDirection??new Vector3(1,2,3),0),Lighting=new Vector4(m?.Ambient??0,m?.Diffuse??0,m?.Specular??0,m?.Shininess??1),Emissive=new Vector4(m?.Emissive??Vector3.Zero,0),Eye=new Vector4(m?.Eye??new Vector3(0,0,5),1),PointPosition=PointPosition(m?.PointLight),PointColour=PointColour(m?.PointLight),PointPosition2=PointPosition(m?.SecondPointLight),PointColour2=PointColour(m?.SecondPointLight), PbrFactors=new Vector4(pbr?.Metallic??0,pbr?.Roughness??1,pbr?.NormalScale??1,pbr?.OcclusionStrength??1), PbrMaps=new Vector4(mrView!=null?1:0,normalView!=null?1:0,aoView!=null?1:0,emissionView!=null?1:0), PbrEmission=new Vector4(pbr?.Emissive??Vector3.Zero,pbr!=null?1:0),
                    EnvPX = new Vector4(m?.Environment?.PositiveX ?? Vector3.Zero, m?.Environment != null ? MathF.Max(0, m.EnvironmentStrength) : 0),
                    EnvNX = new Vector4(m?.Environment?.NegativeX ?? Vector3.Zero, environmentView != null ? m!.Environment!.MipPixels.Length - 1 : 0),
                    EnvPY = new Vector4(m?.Environment?.PositiveY ?? Vector3.Zero, 0),
                    EnvNY = new Vector4(m?.Environment?.NegativeY ?? Vector3.Zero, 0),
                    EnvPZ = new Vector4(m?.Environment?.PositiveZ ?? Vector3.Zero, 0),
                    EnvNZ = new Vector4(m?.Environment?.NegativeZ ?? Vector3.Zero, 0), LodFade = new Vector4(draw.LodFade,0,0,0) },MapMode.WriteDiscard);
                if (previousState != s) {
                    ctx.OMSetDepthStencilState(state.Depth,(uint)(s.Stencil?.Reference ?? 0)); ctx.OMSetBlendState(GetMeshBlend(s)); ctx.RSSetState(state.Raster); ctx.PSSetSampler(0,state.Sampler); ctx.PSSetSampler(1,state.Sampler); ctx.PSSetSampler(2,state.Sampler); ctx.PSSetSampler(3,state.Sampler); previousState = s;
                }
                if (!ReferenceEquals(previousView, view)) { ctx.PSSetShaderResource(0,view!); previousView = view; }
                ID3D11ShaderResourceView? secondView = null;
                if (draw.SecondTexture?.RendererTexture is DirectXTexture second) _textureViews.TryGetValue(second, out secondView);
                ctx.PSSetShaderResource(1, secondView!);
                ID3D11ShaderResourceView? thirdView=null, fourthView=null;
                if(draw.ThirdTexture?.RendererTexture is DirectXTexture third) _textureViews.TryGetValue(third,out thirdView);
                if(draw.FourthTexture?.RendererTexture is DirectXTexture fourth) _textureViews.TryGetValue(fourth,out fourthView);
                ctx.PSSetShaderResource(2,thirdView!); ctx.PSSetShaderResource(3,fourthView!);
                if(crowd) {
                    DrawCrowd(draws,drawIndex,batch);
                    drawIndex+=batch-1;
                } else if(batch>1) {
                    InstanceBlock block=default;
                    for(int i=0;i<batch;i++) { var item=draws[drawIndex+i]; block[i]=new InstanceData { MVP=item.World*item.ViewProjection,Tint=item.Tint??Vector4.One }; }
                    instanceCB!.SetData(ctx,block,MapMode.WriteDiscard);
                    ctx.VSSetConstantBuffer(1,instanceCB); ctx.VSSetShader(instanceVS);
                    ctx.DrawIndexedInstanced((uint)draw.Mesh.Indices.Length,(uint)batch,0,0,0);
                    ctx.VSSetShader(meshVS);
                    drawIndex+=batch-1;
                } else ctx.DrawIndexed((uint)draw.Mesh.Indices.Length,0,0);
                _renderDrawCallCount++;
            }
        } finally { ctx.PSSetShaderResource(12,null!); for(int slot=4;slot<8;slot++) ctx.PSSetShaderResource((uint)slot,null!); ctx.PSSetShaderResource(3,null!); ctx.PSSetShaderResource(2,null!); ctx.PSSetShaderResource(1,null!); ctx.PSSetShaderResource(0,null!); ctx.OMSetRenderTargets(_renderTargetView!); ctx.OMSetDepthStencilState(null); ctx.OMSetBlendState(_blendState); ctx.RSSetState(null); ctx.RSSetViewport(new Viewport(0,0,_width,_height,0,1)); }
    }
    private static Vector4 PointPosition(JollyPointLight? p) => p==null?Vector4.Zero:new Vector4(p.Position,p.Range);
    private static Vector4 PointColour(JollyPointLight? p) => p==null?Vector4.Zero:new Vector4(p.Colour,p.Intensity);
    private (ID3D11VertexShader VS, ID3D11PixelShader PS, ID3D11InputLayout Layout) GetCustomMeshShader(JollyMeshShader shader)
    {
        if(customMeshShaders.TryGetValue(shader,out var cached)) return cached;
        var vs=CompileMesh("VS","vs_4_0",shader.Source); var ps=CompileMesh("PS","ps_4_0",shader.Source);
        var layout=_device!.CreateInputLayout([new InputElementDescription("POSITION",0,Format.R32G32B32_Float,0,0),new InputElementDescription("TEXCOORD",0,Format.R32G32_Float,12,0),new InputElementDescription("COLOR",0,Format.R32G32B32A32_Float,20,0),new InputElementDescription("NORMAL",0,Format.R32G32B32_Float,36,0)],vs);
        cached=(_device.CreateVertexShader(vs),_device.CreatePixelShader(ps),layout); customMeshShaders.Add(shader,cached); return cached;
    }
    private void DisposeMeshes()
    {
        hdrView?.Dispose();
        hdrView = null;
        uploadedEnvironment = null;
        DisposeShadowMap();
        CancelCaptures();
        DisposeTiming();
        foreach (var buffer in skinBuffers.Values) buffer.Dispose();
        skinBuffers.Clear();
        crowdVS?.Dispose(); crowdView?.Dispose(); crowdBuffer?.Dispose();
        skinVS?.Dispose(); skinLayout?.Dispose(); skinCB?.Dispose();
        foreach (var blend in meshBlendStates.Values) blend.Dispose(); meshBlendStates.Clear();
        streamVB?.Dispose(); streamIB?.Dispose(); streamVB=null; streamIB=null; streamVertexCapacity=streamIndexCapacity=0;
        foreach(var b in meshBuffers.Values) { b.VB.Dispose(); b.IB.Dispose(); } meshBuffers.Clear();
        foreach(var shader in customMeshShaders.Values) { shader.VS.Dispose(); shader.PS.Dispose(); shader.Layout.Dispose(); } customMeshShaders.Clear();
        foreach(var t in namedTargets.Values) t.Dispose(); namedTargets.Clear();
        offscreenDepth?.Dispose(); offscreenView?.Dispose(); offscreenTarget?.Dispose(); offscreenTexture?.Dispose();
        instanceVS?.Dispose(); instanceCB?.Dispose(); meshVS?.Dispose(); meshPS?.Dispose(); meshLayout?.Dispose();  meshCB?.Dispose(); meshDepth?.Dispose();
        foreach(var s in meshStates.Values) { s.Depth.Dispose(); s.Raster.Dispose(); s.Sampler.Dispose(); } meshStates.Clear();
    }
}
