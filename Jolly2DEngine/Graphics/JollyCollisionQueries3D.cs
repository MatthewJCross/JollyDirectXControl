using System.Numerics;

namespace Jolly2DEngine.Graphics
{
    public static class JollyCollisionQueries3D
    {
        public static bool CapsuleIntersectsBox(Vector3 feet, float radius, float height, JollyBounds3D box)
        {
            float low = feet.Y + radius;
            float high = feet.Y + MathF.Max(radius,height-radius);
            float y = System.Math.Clamp(box.Minimum.Y,low,high);
            var axis = new Vector3(feet.X,y,feet.Z);
            return Vector3.DistanceSquared(axis,Vector3.Clamp(axis,box.Minimum,box.Maximum)) < radius*radius;
        }
        public static bool RayTriangle(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c, out float distance)
        {
            distance = 0;
            var e1 = b-a;
            var e2 = c-a;
            var p = Vector3.Cross(direction,e2);
            float determinant = Vector3.Dot(e1,p);
            if (MathF.Abs(determinant) < 1e-7f)
            {
                return false;
            }
            var t = origin-a;
            float u = Vector3.Dot(t,p)/determinant;
            var q = Vector3.Cross(t,e1);
            float v = Vector3.Dot(direction,q)/determinant;
            distance = Vector3.Dot(e2,q)/determinant;
            return u >= 0 && v >= 0 && u+v <= 1 && distance >= 0;
        }
    }
}
