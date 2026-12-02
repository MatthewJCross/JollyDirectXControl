namespace Jolly2DEngine.Diagnostics
{
    /// <summary>Process-wide managed allocation and collection counters.</summary>
    public readonly record struct JollyMemoryStatistics(
        long AllocatedBytes,
        long ManagedBytes,
        long LastCollectionHeapBytes,
        int Gen0Collections,
        int Gen1Collections,
        int Gen2Collections)
    {
        public static JollyMemoryStatistics Capture()
        {
            return new JollyMemoryStatistics(
                GC.GetTotalAllocatedBytes(false),
                GC.GetTotalMemory(false),
                GC.GetGCMemoryInfo().HeapSizeBytes,
                GC.CollectionCount(0),
                GC.CollectionCount(1),
                GC.CollectionCount(2));
        }
    }
}
