using System.Numerics;

namespace Jolly2DEngine.Graphics
{
    public static class JollyRaycast3D
    {
        // Direction need not be normalized; distance is in units of direction.
        public static bool Intersect(Vector3 origin, Vector3 direction, JollyBounds3D bounds, float maximum, out float distance)
        {
            distance = 0;
            float exit = maximum;
            return maximum >= 0 && Axis(origin.X, direction.X, bounds.Minimum.X, bounds.Maximum.X, ref distance, ref exit)
                && Axis(origin.Y, direction.Y, bounds.Minimum.Y, bounds.Maximum.Y, ref distance, ref exit)
                && Axis(origin.Z, direction.Z, bounds.Minimum.Z, bounds.Maximum.Z, ref distance, ref exit);
        }

        private static bool Axis(float origin, float direction, float minimum, float maximum, ref float enter, ref float exit)
        {
            if (MathF.Abs(direction) < 0.000001f)
            {
                return origin >= minimum && origin <= maximum;
            }
            float a = (minimum - origin) / direction;
            float b = (maximum - origin) / direction;
            enter = MathF.Max(enter, MathF.Min(a, b));
            exit = MathF.Min(exit, MathF.Max(a, b));
            return enter <= exit;
        }
    }

    public sealed class JollyScene3D
    {
        private JollyBounds3D[] navigationObstacles = Array.Empty<JollyBounds3D>();
        private readonly Dictionary<float, JollyPolygonNavigation> navigation = new();

        public void InvalidateNavigation()
        {
            navigation.Clear();
        }

        public bool UsePolygonNavigation { get; set; } = true;
        public List<Vector2> FindPath(Vector2 start, Vector2 goal, float radius)
        {
            if (!UsePolygonNavigation || Obstacles.Count > 24)
            {
                return JollyNavigationGrid.FindPath(this,start,goal,radius);
            }
            if (!navigationObstacles.SequenceEqual(Obstacles))
            {
                navigation.Clear();
                navigationObstacles = Obstacles.ToArray();
            }
            if (!navigation.TryGetValue(radius,out var mesh))
            {
                mesh = JollyPolygonNavigation.Build(this,radius);
                navigation.Add(radius,mesh);
            }
            var path = mesh.FindPath(start,goal);
            return path.Count > 0 ? path : JollyNavigationGrid.FindPath(this,start,goal,radius);
        }
        public JollyTerrain Terrain { get; }
        public JollyPhysicsWorld3D Physics { get; } = new();
        public List<JollyBounds3D> Obstacles { get; } = new();
        public List<JollyPatrolAgent> Agents { get; } = new();

        public JollyScene3D(JollyTerrain terrain)
        {
            Terrain = terrain;
        }

        public bool Raycast(Vector3 origin, Vector3 direction, float maximum, out float distance)
        {
            distance = maximum;
            bool hit = false;
            foreach (var obstacle in Obstacles)
            {
                if (JollyRaycast3D.Intersect(origin, direction, obstacle, distance, out float candidate))
                {
                    distance = candidate;
                    hit = true;
                }
            }
            return hit;
        }

        public void Update(float dt)
        {
            Physics.Update(dt, Terrain, Obstacles);
            foreach (var agent in Agents)
            {
                agent.Update(dt, this);
            }
        }
    }

    public sealed class JollyPatrolAgent
    {
        private readonly Vector2[] waypoints;
        private int next;
        private float stalled;
        private List<Vector2> path = new();
        private int pathIndex;
        private float retry;
        public JollyCharacterController Character { get; } = new();
        public bool Moving { get; private set; }

        public JollyPatrolAgent(JollyTerrain terrain, params Vector2[] points)
        {
            if (points.Length < 2)
            {
                throw new ArgumentException("A patrol requires at least two waypoints.");
            }
            waypoints = (Vector2[])points.Clone();
            Character.Reset(new Vector3(points[0].X, terrain.HeightAt(points[0].X, points[0].Y), points[0].Y));
            next = 1;
        }

        public void InvalidatePath()
        {
            path.Clear();
            pathIndex = 0;
            retry = 0;
        }

        public void Update(float dt, JollyScene3D scene)
        {
            Vector3 before = Character.Position;
            var position = new Vector2(before.X,before.Z);
            retry -= dt;
            if (Vector2.DistanceSquared(position,waypoints[next]) < .16f)
            {
                next = (next + 1) % waypoints.Length;
                path.Clear();
                retry = 0;
            }
            if ((path.Count == 0 || stalled > 1f) && retry <= 0)
            {
                path = scene.FindPath(position,waypoints[next],Character.Radius);
                pathIndex = 0;
                retry = 1;
                stalled = 0;
            }
            while (pathIndex < path.Count && Vector2.DistanceSquared(position,path[pathIndex]) < .09f)
            {
                pathIndex++;
            }
            Vector2 delta = pathIndex < path.Count ? path[pathIndex]-position : Vector2.Zero;
            Vector2 movement = delta.LengthSquared() > .0001f ? Vector2.Normalize(delta) : Vector2.Zero;
            Vector2 avoidance = Vector2.Zero;
            foreach (var other in scene.Agents)
            {
                if (ReferenceEquals(other, this))
                {
                    continue;
                }
                Vector2 separation = position - new Vector2(other.Character.Position.X, other.Character.Position.Z);
                float distance = separation.Length();
                float range = Character.Radius + other.Character.Radius + .35f;
                if (distance > .001f && distance < range)
                {
                    avoidance += separation / distance * (1 - distance / range);
                }
            }
            movement += avoidance;
            if (movement.LengthSquared() > 1)
            {
                movement = Vector2.Normalize(movement);
            }
            Character.Update(movement, false, false, dt, scene.Terrain, scene.Obstacles);
            Moving = Vector2.DistanceSquared(new Vector2(before.X, before.Z), new Vector2(Character.Position.X, Character.Position.Z)) > .000001f;
            stalled = Moving ? 0 : stalled + dt;
        }
    }
}
