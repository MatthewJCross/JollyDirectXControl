using System.Numerics;
using Jolly2DEngine.Graphics;

namespace JollyOutpost
{
    internal sealed class OutpostVisuals
    {
        private readonly JollyMesh cube = JollyMesh.CreateCube();
        private readonly Vector4 steel = new(.34f, .43f, .48f, 1);
        private readonly Vector4 dark = new(.09f, .13f, .17f, 1);
        private readonly Vector4 amber = new(1, .55f, .08f, 1);

        private void Part(List<JollyMeshDraw> draws, Vector3 size, Vector3 position, Matrix4x4 world, Matrix4x4 vp, JollyMaterial material, Vector4 colour, float metal = .4f, bool glow = false)
        {
            draws.Add(new JollyMeshDraw(cube, Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(position) * world, vp, Tint: colour, Material: material) { Pbr = new JollyPbrMaterial(Metallic: metal, Roughness: .65f, Emissive: glow ? new Vector3(colour.X, colour.Y, colour.Z) * .8f : Vector3.Zero) });
        }

        public void Building(List<JollyMeshDraw> draws, Vector3 min, Vector3 max, Matrix4x4 vp, JollyMaterial material)
        {
            Vector3 s = max - min;
            Matrix4x4 world = Matrix4x4.CreateTranslation((min.X + max.X) / 2, min.Y, (min.Z + max.Z) / 2);
            Part(draws, s, new Vector3(0, s.Y / 2, 0), world, vp, material, steel);
            Part(draws, new Vector3(s.X + .12f, .15f, s.Z + .12f), new Vector3(0, s.Y - .08f, 0), world, vp, material, dark);
            Part(draws, new Vector3(s.X + .08f, .18f, s.Z + .08f), new Vector3(0, .12f, 0), world, vp, material, dark);
            foreach (float x in new[] { -s.X / 2, s.X / 2 })
            {
                foreach (float z in new[] { -s.Z / 2, s.Z / 2 })
                {
                    Part(draws, new Vector3(.18f, s.Y, .18f), new Vector3(x, s.Y / 2, z), world, vp, material, dark);
                }
            }
            if (s.X < 4 || s.Y < 2.5f)
            {
                Part(draws, new Vector3(s.X * .8f, .12f, .06f), new Vector3(0, s.Y * .7f, s.Z / 2 + .04f), world, vp, material, amber);
                return;
            }
            Part(draws, new Vector3(1.5f, 2.2f, .1f), new Vector3(0, 1.1f, s.Z / 2 + .06f), world, vp, material, dark);
            Part(draws, new Vector3(1.7f, .12f, .15f), new Vector3(0, 2.25f, s.Z / 2 + .1f), world, vp, material, amber, glow: true);
            foreach (float x in new[] { -s.X * .3f, s.X * .3f })
            {
                Part(draws, new Vector3(s.X * .18f, .55f, .1f), new Vector3(x, s.Y * .72f, s.Z / 2 + .06f), world, vp, material, new Vector4(.12f, .65f, .85f, 1), glow: true);
            }
            Part(draws, new Vector3(s.X * .35f, .4f, s.Z * .25f), new Vector3(0, s.Y + .2f, 0), world, vp, material, dark);
            Part(draws, new Vector3(.09f, 1.5f, .09f), new Vector3(0, s.Y + 1.15f, 0), world, vp, material, steel);
            Part(draws, new Vector3(.2f), new Vector3(0, s.Y + 1.95f, 0), world, vp, material, amber, glow: true);
        }

        public void Character(List<JollyMeshDraw> draws, Matrix4x4 world, Matrix4x4 vp, JollyMaterial material, float phase, float stride, bool robot)
        {
            Vector4 armour = robot ? amber : new Vector4(.18f, .48f, .68f, 1);
            Part(draws, new Vector3(.55f, .55f, .34f), new Vector3(0, 1.15f, 0), world, vp, material, armour);
            Part(draws, new Vector3(.38f, .32f, .35f), new Vector3(0, 1.62f, 0), world, vp, material, steel);
            Part(draws, new Vector3(.31f, .1f, .04f), new Vector3(0, 1.65f, .19f), world, vp, material, robot ? new Vector4(1, .08f, .03f, 1) : new Vector4(.1f, .9f, 1, 1), glow: true);
            Part(draws, new Vector3(.35f, .4f, .18f), new Vector3(0, 1.17f, -.25f), world, vp, material, dark);
            foreach (int side in new[] { -1, 1 })
            {
                float swing = MathF.Sin(phase) * stride * side;
                Matrix4x4 leg = Matrix4x4.CreateRotationX(swing) * Matrix4x4.CreateTranslation(side * .16f, .85f, 0) * world;
                Part(draws, new Vector3(.23f, .63f, .24f), new Vector3(0, -.32f, 0), leg, vp, material, dark);
                Part(draws, new Vector3(.26f, .18f, .36f), new Vector3(0, -.75f, .06f), leg, vp, material, armour);
                Matrix4x4 arm = Matrix4x4.CreateRotationX(-swing) * Matrix4x4.CreateTranslation(side * .39f, 1.37f, 0) * world;
                Part(draws, new Vector3(.22f, .54f, .24f), new Vector3(0, -.24f, 0), arm, vp, material, armour);
                Part(draws, new Vector3(.19f, .18f, .2f), new Vector3(0, -.57f, 0), arm, vp, material, dark);
            }
        }
    }
}
