namespace Jolly2DEngine.Graphics
{
    public sealed class JollyRenderFrame
    {
        private readonly List<JollySpriteSnapshot> _sprites;
        private readonly List<JollyLineSnapshot> _lines;
        private readonly List<JollyTriangleSnapshot> _triangles;

        public IReadOnlyList<JollyTargetPass> TargetPasses { get; }
        public bool ExecuteTargetPassesOnce { get; init; }
        // Ordered passes are queued independently of the replaceable presentation frame.
        public bool QueueTargetPasses { get; init; }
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

        public JollyRenderFrame(IEnumerable<JollySprite> sprites, IEnumerable<JollyLineSnapshot>? lines = null, IEnumerable<JollyTriangleSnapshot>? triangles = null) : this(sprites, lines, triangles, null) { }

        public JollyRenderFrame(IEnumerable<JollySprite> sprites, IEnumerable<JollyLineSnapshot>? lines, IEnumerable<JollyTriangleSnapshot>? triangles, IEnumerable<JollyMeshDraw>? meshes, IEnumerable<JollyMeshDraw>? offscreenMeshes = null, int offscreenWidth = 512, int offscreenHeight = 512, bool sortTransparentMeshes = false, bool clearOffscreenColour = true, bool clearOffscreenDepth = true, System.Numerics.Vector4? offscreenClearColour = null, IEnumerable<JollyTargetPass>? targetPasses = null, bool clearStencil = true)
        {
            ArgumentNullException.ThrowIfNull(sprites);

            TargetPasses = Array.AsReadOnly(targetPasses?.ToArray() ?? []);
            ClearStencil = clearStencil;
            ClearOffscreenColour = clearOffscreenColour;
            ClearOffscreenDepth = clearOffscreenDepth;
            OffscreenClearColour = offscreenClearColour ?? new System.Numerics.Vector4(.08f,.15f,.25f,1);
            SortTransparentMeshes = sortTransparentMeshes;
            OffscreenWidth = System.Math.Clamp(offscreenWidth, 1, 4096);
            OffscreenHeight = System.Math.Clamp(offscreenHeight, 1, 4096);
            OffscreenMeshes = Array.AsReadOnly(offscreenMeshes?.ToArray() ?? []);
            Meshes = Array.AsReadOnly(meshes?.ToArray() ?? []);
            _sprites = sprites.Where(static sprite => sprite.Visible).OrderBy(static sprite => sprite.Layer).Select(static sprite => sprite.CreateSnapshot()).ToList();
            _lines = lines?.Where(static line => line.Thickness > 0.0f).ToList() ?? [];
            _triangles = triangles?.ToList() ?? [];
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
            Draws=Array.AsReadOnly(draws.ToArray()); ClearColour=clearColour; ClearDepth=clearDepth; ClearStencil=clearStencil; Colour=colour ?? new(.08f,.15f,.25f,1);
        }
    }
}
