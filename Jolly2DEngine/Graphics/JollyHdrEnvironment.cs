using System.IO;
using System.Numerics;
using System.Text;

namespace Jolly2DEngine.Graphics
{
    // Six cosine-weighted radiance lobes in sky-sphere coordinates.
    public sealed record JollyHdrEnvironment(Vector3 PositiveX, Vector3 NegativeX, Vector3 PositiveY, Vector3 NegativeY, Vector3 PositiveZ, Vector3 NegativeZ)
    {
        public int Width { get; private init; }
        public int Height { get; private init; }
        public Vector4[][] MipPixels { get; private init; } = [];

        public static JollyHdrEnvironment Load(string path)
        {
            using var stream = File.OpenRead(path);
            string Line()
            {
                var bytes = new List<byte>();
                int c;
                while ((c = stream.ReadByte()) != 10)
                {
                    if (c < 0 || bytes.Count > 8192)
                    {
                        throw new InvalidDataException("Invalid HDR header.");
                    }
                    if (c != 13)
                    {
                        bytes.Add((byte)c);
                    }
                }
                return Encoding.ASCII.GetString(bytes.ToArray());
            }
            if (Line() is not ("#?RADIANCE" or "#?RGBE"))
            {
                throw new InvalidDataException("Expected Radiance RGBE image.");
            }
            bool format = false;
            string line;
            while ((line = Line()).Length != 0)
            {
                format |= line == "FORMAT=32-bit_rle_rgbe";
            }
            var size = Line().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (!format || size.Length != 4 || size[0] != "-Y" || size[2] != "+X" || !int.TryParse(size[1], out int height) || !int.TryParse(size[3], out int width) || width < 8 || width > 32767 || height < 1 || (long)width * height > 100_000_000)
            {
                throw new InvalidDataException("Unsupported HDR dimensions or orientation.");
            }
            var scan = new byte[width * 4];
            int mapWidth = 1;
            int mapHeight = 1;
            while (mapWidth * 2 <= System.Math.Min(width, 2048)) mapWidth *= 2;
            while (mapHeight * 2 <= System.Math.Min(height, 1024)) mapHeight *= 2;
            var pixels = new Vector4[mapWidth * mapHeight];
            var counts = new int[pixels.Length];
            var sums = new Vector3[6];
            var weights = new float[6];
            var axes = new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ };
            int Byte()
            {
                int value = stream.ReadByte();
                return value < 0 ? throw new EndOfStreamException() : value;
            }
            for (int y = 0; y < height; y++)
            {
                if (Byte() != 2 || Byte() != 2 || ((Byte() << 8) | Byte()) != width)
                {
                    throw new InvalidDataException("Only modern RGBE scanline RLE is supported.");
                }
                for (int channel = 0; channel < 4; channel++)
                {
                    int x = 0;
                    while (x < width)
                    {
                        int code = Byte();
                        int count = code > 128 ? code - 128 : code;
                        if (count == 0 || count > width - x)
                        {
                            throw new InvalidDataException("Invalid HDR run.");
                        }
                        if (code > 128)
                        {
                            scan.AsSpan(channel * width + x, count).Fill((byte)Byte());
                        }
                        else
                        {
                            stream.ReadExactly(scan.AsSpan(channel * width + x, count));
                        }
                        x += count;
                    }
                }
                float theta = MathF.PI * (y + .5f) / height;
                float sin = MathF.Sin(theta);
                for (int x = 0; x < width; x++)
                {
                    int exponent = scan[3 * width + x];
                    float scale = exponent == 0 ? 0 : MathF.Pow(2, exponent - 136);
                    var rgb = Vector3.Min(new Vector3(65504), new Vector3(scan[x], scan[width + x], scan[2 * width + x]) * scale);
                    int index = (y * mapHeight / height) * mapWidth + x * mapWidth / width;
                    pixels[index] += new Vector4(rgb, 1);
                    counts[index]++;
                    float phi = 2 * MathF.PI * (x + .5f) / width;
                    var direction = new Vector3(sin * MathF.Cos(phi), MathF.Cos(theta), sin * MathF.Sin(phi));
                    for (int i = 0; i < 6; i++)
                    {
                        float weight = MathF.Max(0, Vector3.Dot(direction, axes[i])) * sin;
                        sums[i] += rgb * weight;
                        weights[i] += weight;
                    }
                }
            }
            for (int i = 0; i < 6; i++)
            {
                sums[i] /= MathF.Max(weights[i], 1e-8f);
            }
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] /= System.Math.Max(1, counts[i]);
            }
            var mips = new List<Vector4[]> { pixels };
            int w = mapWidth;
            int h = mapHeight;
            while (w > 1 || h > 1)
            {
                int nw = System.Math.Max(1, w / 2);
                int nh = System.Math.Max(1, h / 2);
                var next = new Vector4[nw * nh];
                for (int y = 0; y < nh; y++)
                {
                    for (int x = 0; x < nw; x++)
                    {
                        int x0 = x * 2;
                        int y0 = y * 2;
                        int x1 = System.Math.Min(w - 1, x0 + 1);
                        int y1 = System.Math.Min(h - 1, y0 + 1);
                        next[y * nw + x] = (pixels[y0*w+x0] + pixels[y0*w+x1] + pixels[y1*w+x0] + pixels[y1*w+x1]) * .25f;
                    }
                }
                mips.Add(next);
                pixels = next;
                w = nw;
                h = nh;
            }
            return new JollyHdrEnvironment(sums[0], sums[1], sums[2], sums[3], sums[4], sums[5]) { Width = mapWidth, Height = mapHeight, MipPixels = mips.ToArray() };
        }
    }
}
