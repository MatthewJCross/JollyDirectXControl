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
        a.Material == null && b.Material == null && !a.SampleOffscreen && !b.SampleOffscreen &&
        !(a.State??defaultMeshState).AlphaBlend && (a.State??defaultMeshState)==(b.State??defaultMeshState) &&
        ReferenceEquals(a.Mesh,b.Mesh) && ReferenceEquals(a.Texture,b.Texture);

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
    private static readonly JollyMeshState defaultMeshState = new();
    [StructLayout(LayoutKind.Sequential)]
    private struct MeshConstants { public Matrix4x4 MVP; public Vector4 Tint; public Vector4 Options; public Matrix4x4 World, NormalMatrix; public Vector4 Light, Lighting, Emissive, Eye, PointPosition, PointColour, PointPosition2, PointColour2; }
    private const string MeshShader = """
        cbuffer Constants : register(b0) { row_major float4x4 MVP; float4 Tint; float4 Options; row_major float4x4 World; row_major float4x4 NormalMatrix; float4 Light; float4 Lighting; float4 Emissive; float4 Eye; float4 PointPosition; float4 PointColour; float4 PointPosition2; float4 PointColour2; };
        Texture2D Tex : register(t0); SamplerState Samp : register(s0);
        struct V { float3 p:POSITION; float2 uv:TEXCOORD0; float4 c:COLOR0; float3 n:NORMAL; };
        struct P { float4 p:SV_POSITION; float2 uv:TEXCOORD0; float4 c:COLOR0; float3 n:TEXCOORD1; float3 w:TEXCOORD2; };
        P VS(V v) { P o; o.p=mul(float4(v.p,1),MVP); o.uv=v.uv; o.c=v.c*Tint; o.n=mul(float4(v.n,0),NormalMatrix).xyz; o.w=mul(float4(v.p,1),World).xyz; return o; }
        float3 PointContribution(float3 n,float3 w,float4 pos,float4 col) { float3 delta=pos.xyz-w; float dist=length(delta); float a=saturate(1-dist/max(pos.w,.0001)); return col.rgb*col.w*a*a*saturate(dot(n,delta/max(dist,.0001))); }
        float4 PS(P p):SV_TARGET { float4 c=p.c*(Options.x>0.5 ? Tex.Sample(Samp,p.uv) : float4(1,1,1,1));
            if(Options.w>0) clip(c.a-Options.w);
            if(Options.y>0.5 && dot(p.n,p.n)>0.00001) { float3 n=normalize(p.n); float3 l=normalize(Light.xyz); float d=saturate(dot(n,l)); float3 h=normalize(l+normalize(Eye.xyz-p.w)); float spec=d>0?pow(saturate(dot(n,h)),max(1,Lighting.w))*Lighting.z:0; c.rgb=c.rgb*(Lighting.x+Lighting.y*d+PointContribution(n,p.w,PointPosition,PointColour)+PointContribution(n,p.w,PointPosition2,PointColour2))+spec+Emissive.xyz; }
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
        var depth=DepthStencilDescription.Default; depth.DepthEnable=s.DepthTest; depth.DepthWriteMask=s.DepthWrite?DepthWriteMask.All:DepthWriteMask.Zero; depth.DepthFunc=ComparisonFunction.LessEqual;
        var raster=new RasterizerDescription { FillMode=s.Wireframe?FillMode.Wireframe:FillMode.Solid,CullMode=s.CullBack?CullMode.Back:CullMode.None,FrontCounterClockwise=true,DepthClipEnable=true };
        var sampler=s.LinearFilter?SamplerDescription.LinearClamp:SamplerDescription.PointClamp;
        sampler.AddressU=sampler.AddressV=sampler.AddressW=s.Address switch { JollyTextureAddress.Wrap=>TextureAddressMode.Wrap,JollyTextureAddress.Mirror=>TextureAddressMode.Mirror,_=>TextureAddressMode.Clamp };
        result=(_device!.CreateDepthStencilState(depth),_device.CreateRasterizerState(raster),_device.CreateSamplerState(sampler)); meshStates.Add(s,result); return result;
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
    private void TrimMeshBuffers()
    {
        foreach (var mesh in meshBuffers.Where(x => meshFrame - x.Value.Used > 120).Select(x => x.Key).ToArray())
        {
            var b = meshBuffers[mesh]; b.VB.Dispose(); b.IB.Dispose(); meshBuffers.Remove(mesh);
        }
    }
    private void RenderMeshes(JollyRenderFrame frame)
    {
        meshFrame++;
        if(meshFrame % 60 == 0) TrimMeshBuffers();
        if(frame.Meshes.Count==0 && frame.OffscreenMeshes.Count==0) return;
        InitMeshes();
        if(frame.OffscreenMeshes.Count>0) {
            if(offscreenTexture==null || offscreenWidth!=frame.OffscreenWidth || offscreenHeight!=frame.OffscreenHeight) {
                _context!.PSSetShaderResource(0,null!);
                offscreenDepth?.Dispose(); offscreenDepth=null; offscreenView?.Dispose(); offscreenTarget?.Dispose(); offscreenTexture?.Dispose();
                offscreenWidth=frame.OffscreenWidth; offscreenHeight=frame.OffscreenHeight;
                offscreenTexture=_device!.CreateTexture2D(new Texture2DDescription { Width=(uint)offscreenWidth,Height=(uint)offscreenHeight,MipLevels=1,ArraySize=1,Format=Format.R8G8B8A8_UNorm,SampleDescription=new SampleDescription(1,0),Usage=ResourceUsage.Default,BindFlags=BindFlags.RenderTarget|BindFlags.ShaderResource });
                offscreenTarget=_device.CreateRenderTargetView(offscreenTexture); offscreenView=_device.CreateShaderResourceView(offscreenTexture);
            }
            _context!.PSSetShaderResource(0,null!);
            _context.ClearRenderTargetView(offscreenTarget!,new Color4(.08f,.15f,.25f,1));
            RenderMeshPass(OrderMeshes(frame.OffscreenMeshes, frame.SortTransparentMeshes),offscreenTarget!,offscreenWidth,offscreenHeight,false);
        }
        if(frame.Meshes.Count>0) RenderMeshPass(OrderMeshes(frame.Meshes, frame.SortTransparentMeshes),_renderTargetView!,_width,_height,true);
    }
    // Opt-in: preserve submission order for callers that require exact blending order.
    private static IReadOnlyList<JollyMeshDraw> OrderMeshes(IReadOnlyList<JollyMeshDraw> draws, bool sort)
    {
        if (!sort || !draws.Any(d => d.State?.AlphaBlend == true)) return draws;
        static float Depth(JollyMeshDraw d)
        {
            var p = Vector4.Transform(new Vector4(0,0,0,1), d.World * d.ViewProjection);
            return p.W != 0 ? p.Z / p.W : p.Z;
        }
        return draws.Where(d => d.State?.AlphaBlend != true)
            .Concat(draws.Where(d => d.State?.AlphaBlend == true).OrderByDescending(Depth)).ToArray();
    }

    public Task<JollyPixelCapture> CaptureOffscreenAsync()
    {
        var completion = new TaskCompletionSource<JollyPixelCapture>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Capture()
        {
            try
            {
                if (_disposed || offscreenTexture == null || _device == null || _context == null)
                    throw new InvalidOperationException("No offscreen frame is available.");
                using var staging = _device.CreateTexture2D(new Texture2DDescription {
                    Width=(uint)offscreenWidth, Height=(uint)offscreenHeight, MipLevels=1, ArraySize=1,
                    Format=Format.R8G8B8A8_UNorm, SampleDescription=new SampleDescription(1,0),
                    Usage=ResourceUsage.Staging, CPUAccessFlags=CpuAccessFlags.Read });
                _context.CopyResource(staging, offscreenTexture);
                var mapped = _context.Map(staging, 0, MapMode.Read);
                try {
                    int stride = checked(offscreenWidth * 4);
                    var pixels = new byte[checked(stride * offscreenHeight)];
                    for (int y=0; y<offscreenHeight; y++)
                        Marshal.Copy(IntPtr.Add(mapped.DataPointer, checked(y * (int)mapped.RowPitch)), pixels, y*stride, stride);
                    completion.TrySetResult(new JollyPixelCapture(offscreenWidth,offscreenHeight,pixels));
                } finally { _context.Unmap(staging,0); }
            } catch(Exception ex) { completion.TrySetException(ex); }
        }
        if (IsRenderThread) Capture();
        else if (_renderThreadRunning) QueueRenderCommand(Capture);
        else completion.TrySetException(new InvalidOperationException("Renderer is not running."));
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private void RenderMeshPass(IReadOnlyList<JollyMeshDraw> draws, ID3D11RenderTargetView target,int width,int height,bool allowOffscreen)
    {
        if(allowOffscreen) EnsureMeshDepth(width,height);
        else if(offscreenDepth==null) {
            using var tex=_device!.CreateTexture2D(new Texture2DDescription { Width=(uint)width,Height=(uint)height,MipLevels=1,ArraySize=1,Format=Format.D24_UNorm_S8_UInt,SampleDescription=new SampleDescription(1,0),Usage=ResourceUsage.Default,BindFlags=BindFlags.DepthStencil });
            offscreenDepth=_device.CreateDepthStencilView(tex);
        }
        var depthView=allowOffscreen?meshDepth:offscreenDepth;
        var ctx=_context!;
        ctx.OMSetRenderTargets(target,depthView);
        ctx.RSSetViewport(new Viewport(0,0,width,height,0,1));
        ctx.ClearDepthStencilView(depthView!,DepthStencilClearFlags.Depth,1,0);
        try {
            ctx.PSSetShaderResource(0,null!); ctx.IASetInputLayout(meshLayout); ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList); ctx.VSSetShader(meshVS); ctx.PSSetShader(meshPS); ctx.VSSetConstantBuffer(0,meshCB); ctx.PSSetConstantBuffer(0,meshCB);
            JollyMesh? previousMesh = null;
            JollyMeshState? previousState = null;
            JollyMeshShader? previousShader = null;
            ID3D11ShaderResourceView? previousView = null;
            for(int drawIndex=0;drawIndex<draws.Count;drawIndex++) {
                var draw=draws[drawIndex];
                int batch=1;
                while(batch<InstanceCapacity && drawIndex+batch<draws.Count && CanInstance(draw,draws[drawIndex+batch])) batch++;
                if(batch>1 && !EnsureInstances()) batch=1;
                var s=draw.State??defaultMeshState; var state=GetMeshState(s);
                ID3D11ShaderResourceView? view=null;
                if(draw.Texture!=null && (draw.Texture.RendererTexture is not DirectXTexture tex || !_textureViews.TryGetValue(tex,out view))) continue;
                if(draw.SampleOffscreen) { if(!allowOffscreen || offscreenView==null) continue; view=offscreenView; }
                if (!ReferenceEquals(previousMesh, draw.Mesh)) {
                    var buffers = GetMeshBuffers(draw.Mesh);
                    ctx.IASetVertexBuffer(0,buffers.VB,48,0); ctx.IASetIndexBuffer(buffers.IB,Format.R32_UInt,0);
                    previousMesh = draw.Mesh;
                }
                var m=draw.Material;
                if (m?.Shader != previousShader) {
                    if(m?.Shader is { } shader) { var custom=GetCustomMeshShader(shader); ctx.VSSetShader(custom.VS); ctx.PSSetShader(custom.PS); ctx.IASetInputLayout(custom.Layout); }
                    else { ctx.VSSetShader(meshVS); ctx.PSSetShader(meshPS); ctx.IASetInputLayout(meshLayout); }
                    previousShader = m?.Shader;
                }
                Matrix4x4.Invert(draw.World,out var inv);
                meshCB!.SetData(ctx,new MeshConstants { MVP=draw.World*draw.ViewProjection,Tint=draw.Tint??Vector4.One,Options=new Vector4(view!=null?1:0,m?.Lit==true?1:0,(float)(m?.Effect??JollyMeshEffect.None),m?.AlphaCutoff??0),World=draw.World,NormalMatrix=Matrix4x4.Transpose(inv),Light=new Vector4(m?.LightDirection??new Vector3(1,2,3),0),Lighting=new Vector4(m?.Ambient??0,m?.Diffuse??0,m?.Specular??0,m?.Shininess??1),Emissive=new Vector4(m?.Emissive??Vector3.Zero,0),Eye=new Vector4(m?.Eye??new Vector3(0,0,5),1),PointPosition=PointPosition(m?.PointLight),PointColour=PointColour(m?.PointLight),PointPosition2=PointPosition(m?.SecondPointLight),PointColour2=PointColour(m?.SecondPointLight) },MapMode.WriteDiscard);
                if (previousState != s) {
                    ctx.OMSetDepthStencilState(state.Depth); ctx.OMSetBlendState(s.AlphaBlend?_blendState:null); ctx.RSSetState(state.Raster); ctx.PSSetSampler(0,state.Sampler); previousState = s;
                }
                if (!ReferenceEquals(previousView, view)) { ctx.PSSetShaderResource(0,view!); previousView = view; }
                if(batch>1) {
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
        } finally { ctx.PSSetShaderResource(0,null!); ctx.OMSetRenderTargets(_renderTargetView!); ctx.OMSetDepthStencilState(null); ctx.OMSetBlendState(_blendState); ctx.RSSetState(null); ctx.RSSetViewport(new Viewport(0,0,_width,_height,0,1)); }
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
        foreach(var b in meshBuffers.Values) { b.VB.Dispose(); b.IB.Dispose(); } meshBuffers.Clear();
        foreach(var shader in customMeshShaders.Values) { shader.VS.Dispose(); shader.PS.Dispose(); shader.Layout.Dispose(); } customMeshShaders.Clear();
        offscreenDepth?.Dispose(); offscreenView?.Dispose(); offscreenTarget?.Dispose(); offscreenTexture?.Dispose();
        instanceVS?.Dispose(); instanceCB?.Dispose(); meshVS?.Dispose(); meshPS?.Dispose(); meshLayout?.Dispose();  meshCB?.Dispose(); meshDepth?.Dispose();
        foreach(var s in meshStates.Values) { s.Depth.Dispose(); s.Raster.Dispose(); s.Sampler.Dispose(); } meshStates.Clear();
    }
}
