namespace Jolly2DEngine.Graphics
{
    public sealed class JollyRenderFrame
    {
        private readonly IReadOnlyList<JollySpriteSnapshot> _sprites;
        private readonly IReadOnlyList<JollyLineSnapshot> _lines;
        private readonly IReadOnlyList<JollyTriangleSnapshot> _triangles;

        public IReadOnlyList<JollyTargetPass> TargetPasses { get; }
        public bool ExecuteTargetPassesOnce { get; init; }
        // Ordered passes are queued independently of the replaceable presentation frame.
        public bool QueueTargetPasses { get; init; }
        public JollyDirectionalShadow? DirectionalShadow { get; init; }
        public bool ClearStencil { get; }
        public bool ClearOffscreenColour { get; }
        public bool ClearOffscreenDepth { get; }
        public System.Numerics.Vector4 OffscreenClearColour { get; }
        public bool SortTransparentMeshes { get; }
        public int OffscreenWidth { get; }
        public int OffscreenHeight { get; }
        public IReadOnlyList<JollyMeshDraw> OffscreenMeshes { get; }
        public IReadOnlyList<JollyMeshDraw> Meshes { get; }
        public IReadOnlyList<JollySpriteSnapshot> Sprites => _sprites;
        public IReadOnlyList<JollyLineSnapshot> Lines => _lines;
        public IReadOnlyList<JollyTriangleSnapshot> Triangles => _triangles;

        internal static IReadOnlyList<T> Freeze<T>(IEnumerable<T>? source)
        {
            if (source is null)
            {
                return Array.Empty<T>();
            }

            T[] items = source.ToArray();
            return items.Length == 0 ? Array.Empty<T>() : Array.AsReadOnly(items);
        }

        // Small immutable chunks avoid large-object-heap allocations for ordinary sprite frames.
        private sealed class SnapshotChunks : IReadOnlyList<JollySpriteSnapshot>
        {
            private const int ChunkSize = 256;
            private readonly JollySpriteSnapshot[][] _chunks;
            public int Count { get; }
            public SnapshotChunks(int count)
            {
                Count = count;
                _chunks = new JollySpriteSnapshot[(count - 1) / ChunkSize + 1][];
                for (int i = 0; i < _chunks.Length; i++)
                {
                    _chunks[i] = new JollySpriteSnapshot[System.Math.Min(ChunkSize, count - i * ChunkSize)];
                }
            }
            public JollySpriteSnapshot this[int index]
            {
                get
                {
                    ArgumentOutOfRangeException.ThrowIfNegative(index);
                    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
                    return _chunks[index / ChunkSize][index % ChunkSize];
                }
                set => _chunks[index / ChunkSize][index % ChunkSize] = value;
            }
            public IEnumerator<JollySpriteSnapshot> GetEnumerator()
            {
                for (int i = 0; i < Count; i++)
                {
                    yield return this[i];
                }
            }
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }

        private static IReadOnlyList<JollySpriteSnapshot> FreezeSprites(IEnumerable<JollySprite> sprites)
        {
            if (sprites is IReadOnlyList<JollySprite> list)
            {
                bool ordered = true;
                int visibleCount = 0;
                int previousLayer = int.MinValue;
                for (int i = 0; i < list.Count; i++)
                {
                    JollySprite sprite = list[i];
                    if (!sprite.Visible)
                    {
                        continue;
                    }
                    ordered &= sprite.Layer >= previousLayer;
                    previousLayer = sprite.Layer;
                    visibleCount++;
                }
                if (ordered)
                {
                    if (visibleCount == 0)
                    {
                        return Array.Empty<JollySpriteSnapshot>();
                    }
                    var snapshots = new SnapshotChunks(visibleCount);
                    int index = 0;
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i].Visible)
                        {
                            snapshots[index++] = list[i].CreateSnapshot();
                        }
                    }
                    return snapshots;
                }
            }
            return Freeze(sprites.Where(static sprite => sprite.Visible).OrderBy(static sprite => sprite.Layer).Select(static sprite => sprite.CreateSnapshot()));
        }

        public JollyRenderFrame(IEnumerable<JollySprite> sprites, IEnumerable<JollyLineSnapshot>? lines = null, IEnumerable<JollyTriangleSnapshot>? triangles = null) : this(sprites, lines, triangles, null) { }

        public JollyRenderFrame(IEnumerable<JollySprite> sprites, IEnumerable<JollyLineSnapshot>? lines, IEnumerable<JollyTriangleSnapshot>? triangles, IEnumerable<JollyMeshDraw>? meshes, IEnumerable<JollyMeshDraw>? offscreenMeshes = null, int offscreenWidth = 512, int offscreenHeight = 512, bool sortTransparentMeshes = false, bool clearOffscreenColour = true, bool clearOffscreenDepth = true, System.Numerics.Vector4? offscreenClearColour = null, IEnumerable<JollyTargetPass>? targetPasses = null, bool clearStencil = true)
        {
            ArgumentNullException.ThrowIfNull(sprites);

            TargetPasses = Freeze(targetPasses);
            ClearStencil = clearStencil;
            ClearOffscreenColour = clearOffscreenColour;
            ClearOffscreenDepth = clearOffscreenDepth;
            OffscreenClearColour = offscreenClearColour ?? new System.Numerics.Vector4(.08f,.15f,.25f,1);
            SortTransparentMeshes = sortTransparentMeshes;
            OffscreenWidth = System.Math.Clamp(offscreenWidth, 1, 4096);
            OffscreenHeight = System.Math.Clamp(offscreenHeight, 1, 4096);
            OffscreenMeshes = Freeze(offscreenMeshes);
            Meshes = Freeze(meshes);
            _sprites = FreezeSprites(sprites);
            _lines = Freeze(lines?.Where(static line => line.Thickness > 0.0f));
            _triangles = Freeze(triangles);
        }
    }
}

namespace Jolly2DEngine.Graphics
{
    public sealed class JollyTargetPass
    {
        public string Name { get; }
        public int Width { get; }
        public int Height { get; }
        public IReadOnlyList<JollyMeshDraw> Draws { get; }
        public bool ClearColour { get; }
        public bool ClearDepth { get; }
        public bool ClearStencil { get; }
        public System.Numerics.Vector4 Colour { get; }
        public JollyTargetPass(string name, int width, int height, IEnumerable<JollyMeshDraw> draws, bool clearColour = true, bool clearDepth = true, bool clearStencil = true, System.Numerics.Vector4? colour = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            Name=name; Width=System.Math.Clamp(width,1,4096); Height=System.Math.Clamp(height,1,4096);
            Draws=JollyRenderFrame.Freeze(draws); ClearColour=clearColour; ClearDepth=clearDepth; ClearStencil=clearStencil; Colour=colour ?? new(.08f,.15f,.25f,1);
        }
    }
}
