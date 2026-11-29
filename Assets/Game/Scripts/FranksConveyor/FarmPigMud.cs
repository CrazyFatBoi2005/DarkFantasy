using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed class FarmPigMud : MonoBehaviour
    {
        [SerializeField] private Texture2D leftCoat, rightCoat;
        [SerializeField] private ParticleSystem clods;
        private SkinnedMeshRenderer skin;
        private MaterialPropertyBlock properties;
        private float lastCoat = -1f, previousAge = -1f;
        private int lastHoof;
        private static readonly int DetailMap = Shader.PropertyToID("_DetailAlbedoMap");
        private static readonly int Coating = Shader.PropertyToID("_DetailAlbedoMapScale");
        private static readonly float[] SplashTimes = { 1.36f, 2.18f, 3.02f, 3.83f, 4.72f, 5.91f, 6.95f };
        private static readonly int[] SplashSizes = { 19, 15, 5, 8, 6, 12, 7 };
        public float Coverage => lastCoat;
        public int Airborne => clods.particleCount;

        public void Bind(Texture2D left, Texture2D right, ParticleSystem spray)
        {
            leftCoat = left; rightCoat = right; clods = spray;
        }

        private void Awake()
        {
            skin = GetComponent<SkinnedMeshRenderer>();
            properties = new MaterialPropertyBlock();
        }

        public void Present(float age, bool right, bool alreadyCoated, float distance, float step, Vector3 bath)
        {
            float coat = alreadyCoated ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.05f, 3.4f, age));
            if (Mathf.Abs(coat - lastCoat) > .005f || coat != lastCoat && (coat == 0f || coat == 1f))
            {
                skin.GetPropertyBlock(properties);
                properties.SetTexture(DetailMap, right ? rightCoat : leftCoat);
                properties.SetFloat(Coating, coat);
                skin.SetPropertyBlock(properties);
                lastCoat = coat;
            }

            if (age >= 0f && previousAge >= 0f && age >= previousAge && age - previousAge < .6f)
            {
                for (int i = 0; i < SplashTimes.Length; i++)
                    if (previousAge < SplashTimes[i] && age >= SplashTimes[i])
                        Splash(bath, right, i, SplashSizes[i]);
            }
            int hoof = Mathf.FloorToInt(distance / .235f);
            if (age < 0f && step > .0001f && hoof != lastHoof &&
                Vector3.ProjectOnPlane(transform.position - bath, Vector3.up).sqrMagnitude < .7f * .7f)
                Splash(transform.position, hoof % 2 == 0, hoof, 4);
            lastHoof = hoof;
            previousAge = age;
        }

        private void Splash(Vector3 surface, bool right, int beat, int count)
        {
            var outward = transform.right * (right ? 1f : -1f);
            Vector3 origin = transform.position + outward * (count >= 10 ? .34f : .24f) + transform.forward * (.1f * Mathf.Cos(beat));
            origin.y = surface.y + .045f;
            if (!clods.isPlaying) clods.Play();
            for (int i = 0; i < count; i++)
            {
                // Stable clumps on each peer without consuming the pasture's random stream.
                float fan = Mathf.Repeat(.618034f * i + .17f * beat, 1f);
                float power = Mathf.Repeat(.414214f * i + .23f * beat, 1f);
                float jump = Mathf.Lerp(1.7f, 3.35f, power) * (count < 6 ? .62f : 1f);
                float size = Mathf.Lerp(.05f, .11f, 1f - power) * (count < 6 ? .67f : 1f);
                var direction = Quaternion.AngleAxis(Mathf.Lerp(-86f,86f,fan), Vector3.up) * outward;
                var particle = new ParticleSystem.EmitParams
                {
                    position = origin + transform.forward * ((fan - .5f) * .29f),
                    velocity = direction * Mathf.Lerp(.85f, 2.15f, fan) + Vector3.up * jump,
                    startSize3D = new Vector3(size * 1.15f,size * .74f,size),
                    rotation3D = new Vector3(beat * 29f, i * 56f, fan * 180f),
                    angularVelocity3D = new Vector3(i * 9f, 65f, -96f),
                    startLifetime = (jump + Mathf.Sqrt(jump * jump + 2f * 9.81f * .045f)) / 9.81f
                };
                clods.Emit(particle, 1);
            }
        }
    }
}
