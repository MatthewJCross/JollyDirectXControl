using Jolly2DEngine.Graphics;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
namespace Jolly2DEngine.Rendering.DirectX;
public sealed partial class DirectXRenderer
{
    private sealed record NamedTarget(int Width,int Height,ID3D11Texture2D Texture,ID3D11RenderTargetView Target,ID3D11ShaderResourceView View,ID3D11DepthStencilView Depth) : IDisposable
    {
        public void Dispose() { Depth.Dispose(); View.Dispose(); Target.Dispose(); Texture.Dispose(); }
    }
    private readonly Dictionary<string,NamedTarget> namedTargets = new(StringComparer.Ordinal);
    private void RenderNamedTarget(JollyTargetPass pass)
    {
        bool fresh=!namedTargets.TryGetValue(pass.Name,out var t) || t.Width!=pass.Width || t.Height!=pass.Height;
        if(fresh) {
            if(t!=null) { namedTargets.Remove(pass.Name); t.Dispose(); }
            var desc=new Texture2DDescription { Width=(uint)pass.Width,Height=(uint)pass.Height,MipLevels=1,ArraySize=1,Format=Format.R8G8B8A8_UNorm,SampleDescription=new SampleDescription(1,0),Usage=ResourceUsage.Default,BindFlags=BindFlags.RenderTarget|BindFlags.ShaderResource };
            var texture=_device!.CreateTexture2D(desc);
            var target=_device.CreateRenderTargetView(texture); var view=_device.CreateShaderResourceView(texture);
            desc.Format=Format.D24_UNorm_S8_UInt; desc.BindFlags=BindFlags.DepthStencil;
            using var depthTexture=_device.CreateTexture2D(desc);
            t=new(pass.Width,pass.Height,texture,target,view,_device.CreateDepthStencilView(depthTexture)); namedTargets.Add(pass.Name,t);
        }
        if(fresh || pass.ClearColour) _context!.ClearRenderTargetView(t!.Target,new Color4(pass.Colour.X,pass.Colour.Y,pass.Colour.Z,pass.Colour.W));
        RenderMeshPass(pass.Draws,t!.Target,t.Width,t.Height,false,fresh||pass.ClearDepth,t.Depth,fresh||pass.ClearStencil,pass.Name);
    }
    public void ReleaseTarget(string name)
    {
        void Release() { if(namedTargets.Remove(name,out var target)) target.Dispose(); }
        if(IsRenderThread) Release(); else if(_renderThreadRunning) QueueRenderCommand(Release);
    }
    private static DepthStencilOperationDescription StencilFace(JollyStencilFace face) => new(StencilOp(face.Fail), StencilOp(face.DepthFail), StencilOp(face.Pass), face.Comparison switch { JollyDepthComparison.Less=>ComparisonFunction.Less,JollyDepthComparison.LessEqual=>ComparisonFunction.LessEqual,JollyDepthComparison.Equal=>ComparisonFunction.Equal,JollyDepthComparison.Greater=>ComparisonFunction.Greater,JollyDepthComparison.GreaterEqual=>ComparisonFunction.GreaterEqual,JollyDepthComparison.NotEqual=>ComparisonFunction.NotEqual,JollyDepthComparison.Never=>ComparisonFunction.Never,_=>ComparisonFunction.Always });
    private static StencilOperation StencilOp(JollyStencilOperation op) => (StencilOperation)((int)op+1);
}
