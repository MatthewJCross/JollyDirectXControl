using System.Numerics;

namespace Jolly2DEngine.Graphics
{
    public sealed class JollyNavigationGrid
    {
        private static List<Vector2> Simplify(JollyScene3D scene, Vector2 start, List<Vector2> path, float radius)
        {
            var result = new List<Vector2>();
            int index = 0;
            while (index < path.Count)
            {
                int candidate = path.Count - 1;
                while (candidate > index && !ClearSegment(scene, start, path[candidate], radius))
                {
                    candidate--;
                }
                if (!ClearSegment(scene, start, path[candidate], radius))
                {
                    return new();
                }
                start = path[candidate];
                result.Add(start);
                index = candidate + 1;
            }
            return result;
        }

        private static bool ClearSegment(JollyScene3D scene, Vector2 start, Vector2 end, float radius)
        {
            var origin = new Vector3(start.X, 0, start.Y);
            var direction = new Vector3(end.X - start.X, 0, end.Y - start.Y);
            foreach (var obstacle in scene.Obstacles)
            {
                var expanded = new JollyBounds3D(new Vector3(obstacle.Minimum.X - radius, -1, obstacle.Minimum.Z - radius), new Vector3(obstacle.Maximum.X + radius, 1, obstacle.Maximum.Z + radius));
                if (JollyRaycast3D.Intersect(origin, direction, expanded, 1, out _))
                {
                    return false;
                }
            }
            return true;
        }

        public static List<Vector2> FindPath(JollyScene3D scene, Vector2 start, Vector2 goal, float radius = .35f)
        {
            var origin = scene.Terrain.Origin;
            var size = -origin * 2;
            int width = (int)MathF.Floor(size.X) + 1;
            int height = (int)MathF.Floor(size.Y) + 1;
            (int X, int Y) Cell(Vector2 p) => ((int)MathF.Round(p.X-origin.X), (int)MathF.Round(p.Y-origin.Y));
            Vector2 Point((int X,int Y) c) => origin + new Vector2(c.X,c.Y);
            bool Free((int X,int Y) c)
            {
                if (c.X < 1 || c.Y < 1 || c.X >= width-1 || c.Y >= height-1)
                {
                    return false;
                }
                var p = Point(c);
                return !scene.Obstacles.Any(o => p.X + radius > o.Minimum.X && p.X - radius < o.Maximum.X && p.Y + radius > o.Minimum.Z && p.Y - radius < o.Maximum.Z);
            }
            var a = Cell(start);
            var b = Cell(goal);
            if (!Free(a) || !Free(b))
            {
                return new();
            }
            var queue = new PriorityQueue<(int X,int Y),float>();
            var costs = new Dictionary<(int X,int Y),float> { [a] = 0 };
            var previous = new Dictionary<(int X,int Y),(int X,int Y)>();
            queue.Enqueue(a,0);
            while (queue.TryDequeue(out var current,out _))
            {
                if (current == b)
                {
                    var path = new List<Vector2>();
                    while (current != a)
                    {
                        path.Add(Point(current));
                        current = previous[current];
                    }
                    path.Reverse();
                    path.Add(goal);
                    return Simplify(scene, start, path, radius);
                }
                foreach (var offset in new (int X,int Y)[] { (1,0),(-1,0),(0,1),(0,-1) })
                {
                    var next = (current.X+offset.X,current.Y+offset.Y);
                    if (!Free(next))
                    {
                        continue;
                    }
                    float cost = costs[current]+1;
                    if (costs.TryGetValue(next,out float old) && old <= cost)
                    {
                        continue;
                    }
                    costs[next] = cost;
                    previous[next] = current;
                    queue.Enqueue(next,cost+Vector2.Distance(Point(next),Point(b)));
                }
            }
            return new();
        }
    }
}
