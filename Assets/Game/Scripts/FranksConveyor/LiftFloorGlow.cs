using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(Light))]
    public sealed class LiftFloorGlow : MonoBehaviour
    {
        [SerializeField] private RuneFreightLift lift;
        [SerializeField] private ParticleSystem motes;
        [SerializeField] private Renderer subfloor;
        [SerializeField] private Renderer wisps;
        private Light lamp;
        private MaterialPropertyBlock properties;
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        private static readonly int Charge = Shader.PropertyToID("_MagicPower");
        private float power;

        public void Configure(RuneFreightLift owner, ParticleSystem particles, Renderer floor)
        { lift = owner; motes = particles; subfloor = floor; }

        public void ConfigureWisps(Renderer flow) => wisps = flow;

        private void Awake()
        {
            lamp = GetComponent<Light>();
            properties = new MaterialPropertyBlock();
        }

        private void Update()
        {
            bool active = lift.IsMoving || FarmLiftNetwork.Active && FarmLiftNetwork.Active.Moving;
            power = Mathf.MoveTowards(power, active ? 1 : 0, Time.deltaTime * 2);
            float pulse = .9f + .1f * Mathf.Sin(Time.time * (2.2f + power));
            lamp.intensity = Mathf.Lerp(1.7f, 5.2f, power) * pulse;
            subfloor.GetPropertyBlock(properties);
            properties.SetColor(Emission, new Color(.16f, .44f, .69f) * (1.3f + 2.1f * power) * pulse);
            subfloor.SetPropertyBlock(properties);
            var emission = motes.emission;
            emission.rateOverTime = Mathf.Lerp(7, 36, power);
            if (wisps)
            {
                wisps.GetPropertyBlock(properties);
                properties.SetFloat(Charge, power);
                wisps.SetPropertyBlock(properties);
            }
        }
    }
}
