using System.Numerics;

namespace Jolly2DEngine.Graphics
{
    // Convex polygon mesh with shared-edge adjacency. Input polygons must be convex.
    public sealed class JollyPolygonNavigation
    {
        private readonly Vector3[][] polygons;
        private readonly Vector3[] centres;
        private readonly List<int>[] neighbours;

        public JollyPolygonNavigation(IEnumerable<Vector3[]> source)
        {
            polygons = source.Select(p => p.ToArray()).ToArray();
            if (polygons.Any(p => p.Length < 3))
            {
                throw new ArgumentException("Navigation polygons require at least three vertices.");
            }
            centres = polygons.Select(p => p.Aggregate(Vector3.Zero, (a, b) => a + b) / p.Length).ToArray();
            neighbours = polygons.Select(_ => new List<int>()).ToArray();
            for (int i = 0; i < polygons.Length; i++)
            {
                for (int j = i + 1; j < polygons.Length; j++)
                {
                    if (SharesEdge(polygons[i], polygons[j]))
                    {
                        neighbours[i].Add(j);
                        neighbours[j].Add(i);
                    }
                }
            }
        }

        public static JollyPolygonNavigation Build(JollyScene3D scene, float radius)
        {
            Vector2 min = scene.Terrain.Origin + new Vector2(radius + .02f);
            Vector2 max = -min;
            var xs = new SortedSet<float> { min.X, max.X };
            var zs = new SortedSet<float> { min.Y, max.Y };
            foreach (var o in scene.Obstacles)
            {
                xs.Add(System.Math.Clamp(o.Minimum.X - radius - .02f, min.X, max.X));
                xs.Add(System.Math.Clamp(o.Maximum.X + radius + .02f, min.X, max.X));
                zs.Add(System.Math.Clamp(o.Minimum.Z - radius - .02f, min.Y, max.Y));
                zs.Add(System.Math.Clamp(o.Maximum.Z + radius + .02f, min.Y, max.Y));
            }
            var x = xs.ToArray();
            var z = zs.ToArray();
            var cells = new List<Vector3[]>();
            for (int i = 0; i < x.Length - 1; i++)
            {
                for (int j = 0; j < z.Length - 1; j++)
                {
                    float cx = (x[i] + x[i+1]) / 2;
                    float cz = (z[j] + z[j+1]) / 2;
                    if (scene.Obstacles.Any(o => cx > o.Minimum.X-radius-.02f && cx < o.Maximum.X+radius+.02f && cz > o.Minimum.Z-radius-.02f && cz < o.Maximum.Z+radius+.02f))
                    {
                        continue;
                    }
                    cells.Add(new[] { new Vector3(x[i],0,z[j]), new Vector3(x[i+1],0,z[j]), new Vector3(x[i+1],0,z[j+1]), new Vector3(x[i],0,z[j+1]) });
                }
            }
            return new JollyPolygonNavigation(cells);
        }

        private int Locate(Vector2 point)
        {
            for (int i = 0; i < polygons.Length; i++)
            {
                var p = polygons[i];
                if (point.X >= p.Min(v => v.X) && point.X <= p.Max(v => v.X) && point.Y >= p.Min(v => v.Z) && point.Y <= p.Max(v => v.Z))
                {
                    return i;
                }
            }
            return -1;
        }

        public List<Vector2> FindPath(Vector2 start, Vector2 goal)
        {
            int a = Locate(start);
            int b = Locate(goal);
            if (a < 0 || b < 0)
            {
                return new();
            }
            if (a == b)
            {
                return new() { goal };
            }
            var route = FindPath(a,b);
            if (route.Count == 0)
            {
                return new();
            }
            var result = route.Select(v => new Vector2(v.X,v.Z)).ToList();
            result.Add(goal);
            return result;
        }

        private static bool SharesEdge(Vector3[] a, Vector3[] b)
        {
            for (int i = 0; i < a.Length; i++)
            {
                for (int j = 0; j < b.Length; j++)
                {
                    if (Vector3.DistanceSquared(a[i], b[(j + 1) % b.Length]) < .000001f && Vector3.DistanceSquared(a[(i + 1) % a.Length], b[j]) < .000001f)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public IReadOnlyList<Vector3> FindPath(int start, int goal)
        {
            if ((uint)start >= (uint)polygons.Length || (uint)goal >= (uint)polygons.Length)
            {
                return Array.Empty<Vector3>();
            }
            var open = new PriorityQueue<int, float>();
            var costs = new Dictionary<int, float> { [start] = 0 };
            var previous = new Dictionary<int, int>();
            open.Enqueue(start, 0);
            while (open.TryDequeue(out int current, out _))
            {
                if (current == goal)
                {
                    var path = new List<Vector3> { centres[current] };
                    while (previous.TryGetValue(current, out int parent))
                    {
                        current = parent;
                        path.Add(centres[current]);
                    }
                    path.Reverse();
                    return path;
                }
                foreach (int next in neighbours[current])
                {
                    float cost = costs[current] + Vector3.Distance(centres[current], centres[next]);
                    if (!costs.TryGetValue(next, out float old) || cost < old)
                    {
                        costs[next] = cost;
                        previous[next] = current;
                        open.Enqueue(next, cost + Vector3.Distance(centres[next], centres[goal]));
                    }
                }
            }
            return Array.Empty<Vector3>();
        }
    }
}
