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
        a.Material == null && b.Material == null && !a.SampleOffscreen && !b.SampleOffscreen && a.SampleTarget == b.SampleTarget &&
        !(a.State??defaultMeshState).IsBlended && (a.State??defaultMeshState)==(b.State??defaultMeshState) &&
        ReferenceEquals(a.Mesh,b.Mesh) && ReferenceEquals(a.Texture,b.Texture) && ReferenceEquals(a.SecondTexture,b.SecondTexture) && ReferenceEquals(a.ThirdTexture,b.ThirdTexture) && ReferenceEquals(a.FourthTexture,b.FourthTexture);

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
        if(frame.Meshes.Count>0) RenderMeshPass(OrderMeshes(frame.Meshes, frame.SortTransparentMeshes),_renderTargetView!,_width,_height,true,clearStencil:frame.ClearStencil);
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

    private void RenderMeshPass(IReadOnlyList<JollyMeshDraw> draws, ID3D11RenderTargetView target,int width,int height,bool allowOffscreen,bool clearDepth=true, ID3D11DepthStencilView? customDepth=null, bool clearStencil=true, string? activeTarget=null)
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
                if(draw.SampleTarget is { } name) { if(name==activeTarget || !namedTargets.TryGetValue(name,out var sampled)) continue; view=sampled.View; }
                if(draw.SampleOffscreen) { if(!allowOffscreen || offscreenView==null) continue; view=offscreenView; }
                if (!ReferenceEquals(previousMesh, draw.Mesh)) {
                    var buffers = draw.Mesh.Transient ? StreamMesh(draw.Mesh) : GetMeshBuffers(draw.Mesh);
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
        } finally { ctx.PSSetShaderResource(3,null!); ctx.PSSetShaderResource(2,null!); ctx.PSSetShaderResource(1,null!); ctx.PSSetShaderResource(0,null!); ctx.OMSetRenderTargets(_renderTargetView!); ctx.OMSetDepthStencilState(null); ctx.OMSetBlendState(_blendState); ctx.RSSetState(null); ctx.RSSetViewport(new Viewport(0,0,_width,_height,0,1)); }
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
        CancelCaptures();
        DisposeTiming();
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
