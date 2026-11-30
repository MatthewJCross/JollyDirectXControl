using Vortice.Direct3D11;
namespace Jolly2DEngine.Rendering.DirectX;
public sealed partial class DirectXRenderer
{
    private sealed record TimingSlot(ID3D11Query Disjoint, ID3D11Query Start, ID3D11Query End) : IDisposable
    {
        public bool Pending;
        public void Dispose() { Disjoint.Dispose(); Start.Dispose(); End.Dispose(); }
    }
    private readonly List<TimingSlot> timingSlots = new();
    private TimingSlot? activeTiming;
    private double gpuMilliseconds = -1, gpuAverage = -1, gpuPeak;
    private bool timingUnavailable;
    public double GpuMeshMilliseconds => Volatile.Read(ref gpuMilliseconds);
    public double GpuMeshAverageMilliseconds => Volatile.Read(ref gpuAverage);
    public double GpuMeshPeakMilliseconds => Volatile.Read(ref gpuPeak);
    private void BeginMeshTiming()
    {
        if(timingUnavailable) return;
        try {
            var slot=timingSlots.FirstOrDefault(s=>!s.Pending);
            if(slot==null && timingSlots.Count<4) {
                slot=new(_device!.CreateQuery(new QueryDescription(QueryType.TimestampDisjoint)),_device.CreateQuery(new QueryDescription(QueryType.Timestamp)),_device.CreateQuery(new QueryDescription(QueryType.Timestamp))); timingSlots.Add(slot);
            }
            if(slot==null) return;
            _context!.Begin(slot.Disjoint); _context.End(slot.Start); activeTiming=slot;
        } catch { timingUnavailable=true; }
    }
    private void EndMeshTiming()
    {
        if(activeTiming is not { } slot) return;
        activeTiming=null; _context!.End(slot.End); _context.End(slot.Disjoint); slot.Pending=true;
    }
    // ID3D11DeviceContext::GetData, native ABI; flag 1 = D3D11_ASYNC_GETDATA_DONOTFLUSH.
    private unsafe int ReadQuery<T>(ID3D11Query query,out T value) where T:unmanaged
    {
        T data=default; var context=_context!.NativePointer;
        var table=*(nint**)context;
        var get=(delegate* unmanaged[Stdcall]<nint,nint,void*,uint,uint,int>)table[29];
        int result=get(context,query.NativePointer,&data,(uint)sizeof(T),1); value=data; return result;
    }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct DisjointData { public ulong Frequency; public int Disjoint; }
    private void PollMeshTiming()
    {
        foreach(var slot in timingSlots) {
            if(!slot.Pending) continue;
            int a=ReadQuery(slot.Disjoint,out DisjointData d), b=ReadQuery(slot.Start,out ulong start), c=ReadQuery(slot.End,out ulong end);
            if(a<0 || b<0 || c<0) { slot.Pending=false; timingUnavailable=true; continue; }
            if(a!=0 || b!=0 || c!=0) continue;
            slot.Pending=false;
            if(d.Disjoint!=0 || d.Frequency==0 || end<start) continue;
            double ms=(end-start)*1000.0/d.Frequency;
            Volatile.Write(ref gpuMilliseconds,ms); Volatile.Write(ref gpuAverage,gpuAverage<0?ms:gpuAverage*.95+ms*.05); Volatile.Write(ref gpuPeak,System.Math.Max(gpuPeak,ms));
        }
    }
    private void DisposeTiming() { foreach(var slot in timingSlots) slot.Dispose(); timingSlots.Clear(); activeTiming=null; }
}
