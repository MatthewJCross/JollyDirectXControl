using System.Numerics;

namespace Jolly2DEngine.Graphics
{
    public sealed class JollyAnimationController(JollyModel model)
    {
        public JollyModel Model { get; } = model;
        public int Clip { get; private set; } = -1;
        public float Time { get; private set; }
        public int PreviousClip { get; private set; } = -1;
        public float PreviousTime { get; private set; }
        public float PreviousWeight => duration > 0 ? System.Math.Clamp(1 - elapsed / duration, 0, 1) : 0;
        public bool Playing { get; set; } = true;
        public float Speed { get; set; } = 1;
        private JollyMeshDraw[]? cachedPose;
        private float poseAge;
        private int cachedClip = int.MinValue;
        private int lodLevel = -1;
        private int previousLod = -1;
        private float lodAge = 1;

        public int SelectLod(Vector3 minimum, Vector3 maximum, Matrix4x4 world, JollyCamera3D camera, float viewportHeight)
        {
            int oldLevel = lodLevel;
            int desired = JollyModelLod.Select(minimum, maximum, world, camera, viewportHeight);
            if (lodLevel < 0)
            {
                lodLevel = desired;
            }
            else if (desired > lodLevel && JollyModelLod.Select(minimum, maximum, world, camera, viewportHeight * 1.15f) > lodLevel)
            {
                lodLevel = desired;
            }
            else if (desired < lodLevel && JollyModelLod.Select(minimum, maximum, world, camera, viewportHeight * .85f) < lodLevel)
            {
                lodLevel = desired;
            }
            if (oldLevel >= 0 && oldLevel != lodLevel)
            {
                previousLod = oldLevel;
                lodAge = 0;
            }
            return lodLevel;
        }

        public IEnumerable<JollyMeshDraw> DrawThrottled(Matrix4x4 world, Matrix4x4 viewProjection, Vector3 eye, float distance, int lod = 0)
        {
            float interval = distance < 12 ? 0 : distance < 25 ? 1f / 30 : distance < 45 ? 1f / 15 : 1f / 8;
            if (cachedPose == null || cachedClip != Clip || poseAge >= interval || PreviousWeight > 0)
            {
                cachedPose = Model.Draws(Matrix4x4.Identity, Matrix4x4.Identity, Vector3.Zero, animation: Clip, time: Time, previous: PreviousClip, previousTime: PreviousTime, previousWeight: PreviousWeight, gpuSkinning: true).ToArray();
                cachedClip = Clip;
                poseAge = 0;
            }
            foreach (var draw in cachedPose)
            {
                var transformed = draw with { World = draw.World * world, ViewProjection = viewProjection, Material = draw.Material is null ? null : draw.Material with { Eye = eye } };
                if (previousLod >= 0 && previousLod != lod && lodAge < .25f && lodAge > 0)
                {
                    float weight = lodAge / .25f;
                    yield return JollyModelLod.Apply(transformed, previousLod) with { LodFade = -weight, CastShadow = weight < .5f && transformed.CastShadow };
                    yield return JollyModelLod.Apply(transformed, lod) with { LodFade = weight, CastShadow = weight >= .5f && transformed.CastShadow };
                }
                else
                {
                    yield return JollyModelLod.Apply(transformed, lodAge == 0 && previousLod >= 0 ? previousLod : lod);
                }
            }
        }

        private float duration;
        private float elapsed;

        public void Play(int clip, float fadeSeconds = .25f)
        {
            if (clip < -1 || clip >= Model.Animations.Count) throw new ArgumentOutOfRangeException(nameof(clip));
            if (clip == Clip) return;
            PreviousClip = Clip;
            PreviousTime = Time;
            Clip = clip;
            Time = 0;
            duration = System.Math.Max(0, fadeSeconds);
            elapsed = 0;
        }

        public void Seek(float time)
        {
            cachedPose = null;
            Time = Clip < 0 ? 0 : System.Math.Clamp(time, 0, Model.Animations[Clip].Duration);
            elapsed = duration;
        }

        public void Update(float delta)
        {
            if (!Playing || delta <= 0) return;
            poseAge += delta;
            lodAge += delta;
            Time = Advance(Clip, Time, delta * Speed);
            PreviousTime = Advance(PreviousClip, PreviousTime, delta * Speed);
            elapsed = System.Math.Min(duration, elapsed + delta);
        }

        private float Advance(int clip, float time, float delta)
        {
            if (clip < 0) return 0;
            float length = Model.Animations[clip].Duration;
            return length > 0 ? ((time + delta) % length + length) % length : 0;
        }
    }
}
