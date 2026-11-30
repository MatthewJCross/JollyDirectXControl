namespace Jolly2DEngine.Graphics
{
    public sealed class JollyRenderFrame
    {
        private readonly List<JollySpriteSnapshot> _sprites;
        private readonly List<JollyLineSnapshot> _lines;
        private readonly List<JollyTriangleSnapshot> _triangles;

        public bool SortTransparentMeshes { get; }
        public int OffscreenWidth { get; }
        public int OffscreenHeight { get; }
        public IReadOnlyList<JollyMeshDraw> OffscreenMeshes { get; }
        public IReadOnlyList<JollyMeshDraw> Meshes { get; }
        public IReadOnlyList<JollySpriteSnapshot> Sprites => _sprites;
        public IReadOnlyList<JollyLineSnapshot> Lines => _lines;
        public IReadOnlyList<JollyTriangleSnapshot> Triangles => _triangles;

        public JollyRenderFrame(IEnumerable<JollySprite> sprites, IEnumerable<JollyLineSnapshot>? lines = null, IEnumerable<JollyTriangleSnapshot>? triangles = null) : this(sprites, lines, triangles, null) { }

        public JollyRenderFrame(IEnumerable<JollySprite> sprites, IEnumerable<JollyLineSnapshot>? lines, IEnumerable<JollyTriangleSnapshot>? triangles, IEnumerable<JollyMeshDraw>? meshes, IEnumerable<JollyMeshDraw>? offscreenMeshes = null, int offscreenWidth = 512, int offscreenHeight = 512, bool sortTransparentMeshes = false)
        {
            ArgumentNullException.ThrowIfNull(sprites);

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
