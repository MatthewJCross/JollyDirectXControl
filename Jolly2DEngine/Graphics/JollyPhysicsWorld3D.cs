using System.Numerics;

namespace Jolly2DEngine.Graphics
{
    public sealed class JollyRigidBody3D
    {
        public Vector3 Position { get; set; }
        public Vector3 Velocity { get; set; }
        public Quaternion Orientation { get; set; } = Quaternion.Identity;
        public Vector3 AngularVelocity { get; set; }
        public Vector3 InverseInertia => new(
            3 * InverseMass / (HalfExtents.Y * HalfExtents.Y + HalfExtents.Z * HalfExtents.Z),
            3 * InverseMass / (HalfExtents.X * HalfExtents.X + HalfExtents.Z * HalfExtents.Z),
            3 * InverseMass / (HalfExtents.X * HalfExtents.X + HalfExtents.Y * HalfExtents.Y));

        public void ApplyImpulse(Vector3 impulse, Vector3 worldPoint)
        {
            Velocity += impulse * InverseMass;
            Vector3 torque = Vector3.Cross(worldPoint - Position, impulse);
            Vector3 local = Vector3.Transform(torque, Quaternion.Conjugate(Orientation));
            AngularVelocity += Vector3.Transform(local * InverseInertia, Orientation);
        }
        public Vector3 HalfExtents { get; }
        public float InverseMass { get; }
        public float Restitution { get; set; } = .1f;
        public float Friction { get; set; } = .6f;
        public JollyBounds3D Bounds
        {
            get
            {
                Matrix4x4 r = Matrix4x4.CreateFromQuaternion(Orientation);
                Vector3 e = new(
                    MathF.Abs(r.M11) * HalfExtents.X + MathF.Abs(r.M21) * HalfExtents.Y + MathF.Abs(r.M31) * HalfExtents.Z,
                    MathF.Abs(r.M12) * HalfExtents.X + MathF.Abs(r.M22) * HalfExtents.Y + MathF.Abs(r.M32) * HalfExtents.Z,
                    MathF.Abs(r.M13) * HalfExtents.X + MathF.Abs(r.M23) * HalfExtents.Y + MathF.Abs(r.M33) * HalfExtents.Z);
                return new(Position - e, Position + e);
            }
        }

        public JollyRigidBody3D(Vector3 position, Vector3 halfExtents, float mass = 1)
        {
            if (!float.IsFinite(mass) || mass < 0 || !float.IsFinite(halfExtents.X) || !float.IsFinite(halfExtents.Y) || !float.IsFinite(halfExtents.Z) || halfExtents.X <= 0 || halfExtents.Y <= 0 || halfExtents.Z <= 0)
            {
                throw new ArgumentException("Invalid rigid body dimensions or mass.");
            }
            Position = position;
            HalfExtents = halfExtents;
            InverseMass = mass == 0 ? 0 : 1 / mass;
        }
    }

    public sealed class JollyPhysicsWorld3D
    {
        private float accumulator;
        public List<JollyRigidBody3D> Bodies { get; } = new();
        public Vector3 Gravity { get; set; } = new(0, -9.81f, 0);
        public const float FixedStep = 1f / 120f;

        public void Update(float elapsed, JollyTerrain terrain, IReadOnlyList<JollyBounds3D> obstacles)
        {
            if (!float.IsFinite(elapsed) || elapsed <= 0)
            {
                return;
            }
            accumulator += MathF.Min(elapsed, .1f);
            while (accumulator >= FixedStep)
            {
                Step(terrain, obstacles);
                accumulator -= FixedStep;
            }
        }

        private void Step(JollyTerrain terrain, IReadOnlyList<JollyBounds3D> obstacles)
        {
            foreach (var body in Bodies)
            {
                if (body.InverseMass == 0)
                {
                    continue;
                }
                body.Velocity += Gravity * FixedStep;
                body.Position += body.Velocity * FixedStep;
                float angularSpeed = body.AngularVelocity.Length();
                if (angularSpeed > .00001f)
                {
                    Quaternion delta = Quaternion.CreateFromAxisAngle(body.AngularVelocity / angularSpeed, angularSpeed * FixedStep);
                    body.Orientation = Quaternion.Normalize(delta * body.Orientation);
                }
                body.AngularVelocity *= MathF.Exp(-.5f * FixedStep);
            }
            for (int iteration = 0; iteration < 4; iteration++)
            {
                foreach (var body in Bodies)
                {
                    if (body.InverseMass == 0)
                    {
                        continue;
                    }
                    float floor = terrain.HeightAt(body.Position.X, body.Position.Z);
                    float penetration = floor - body.Bounds.Minimum.Y;
                    if (penetration > 0)
                    {
                        Resolve(body, null, Vector3.UnitY, penetration);
                    }
                    foreach (var obstacle in obstacles)
                    {
                        if (Contact(body.Bounds, obstacle, out var normal, out float depth))
                        {
                            Resolve(body, null, normal, depth);
                        }
                    }
                }
                // Sweep and prune on X; rebuild after each solver iteration.
                var ordered = Bodies.OrderBy(body => body.Bounds.Minimum.X).ToArray();
                for (int i = 0; i < ordered.Length; i++)
                {
                    var a = ordered[i];
                    for (int j = i + 1; j < ordered.Length; j++)
                    {
                        var b = ordered[j];
                        if (b.Bounds.Minimum.X >= a.Bounds.Maximum.X)
                        {
                            break;
                        }
                        if (a.InverseMass + b.InverseMass > 0 && Contact(a.Bounds, b.Bounds, out var normal, out float depth))
                        {
                            Resolve(a, b, normal, depth);
                        }
                    }
                }
            }
        }

        private static bool Contact(JollyBounds3D a, JollyBounds3D b, out Vector3 normal, out float depth)
        {
            normal = Vector3.Zero;
            depth = 0;
            if (!a.Intersects(b))
            {
                return false;
            }
            Vector3 positive = b.Maximum - a.Minimum;
            Vector3 negative = a.Maximum - b.Minimum;
            depth = positive.X;
            normal = Vector3.UnitX;
            if (negative.X < depth)
            {
                depth = negative.X;
                normal = -Vector3.UnitX;
            }
            if (positive.Y < depth)
            {
                depth = positive.Y;
                normal = Vector3.UnitY;
            }
            if (negative.Y < depth)
            {
                depth = negative.Y;
                normal = -Vector3.UnitY;
            }
            if (positive.Z < depth)
            {
                depth = positive.Z;
                normal = Vector3.UnitZ;
            }
            if (negative.Z < depth)
            {
                depth = negative.Z;
                normal = -Vector3.UnitZ;
            }
            return true;
        }

        private static void Resolve(JollyRigidBody3D a, JollyRigidBody3D? b, Vector3 normal, float depth)
        {
            float wa = a.InverseMass;
            float wb = b?.InverseMass ?? 0;
            float total = wa + wb;
            if (total == 0)
            {
                return;
            }
            a.Position += normal * (depth * wa / total);
            if (b != null)
            {
                b.Position -= normal * (depth * wb / total);
            }
            Vector3 relative = a.Velocity - (b?.Velocity ?? Vector3.Zero);
            float speed = Vector3.Dot(relative, normal);
            if (speed >= 0)
            {
                return;
            }
            float bounce = speed < -1 ? System.Math.Clamp(MathF.Min(a.Restitution, b?.Restitution ?? a.Restitution), 0, 1) : 0;
            float impulse = -(1 + bounce) * speed / total;
            Vector3 tangent = relative - normal * speed;
            float friction = System.Math.Clamp(MathF.Min(a.Friction, b?.Friction ?? a.Friction), 0, 1);
            Vector3 change = normal * impulse;
            if (tangent.LengthSquared() > .000001f)
            {
                change -= Vector3.Normalize(tangent) * MathF.Min(tangent.Length() / total, impulse * friction);
            }
            a.Velocity += change * wa;
            if (b != null)
            {
                b.Velocity -= change * wb;
            }
        }
    }
}
