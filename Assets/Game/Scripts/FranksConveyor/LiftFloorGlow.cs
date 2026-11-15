using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(Light))]
    public sealed class LiftFloorGlow : MonoBehaviour
    {
        [SerializeField] private RuneFreightLift lift;
        [SerializeField] private ParticleSystem motes;
        [SerializeField] private Renderer subfloor;
        private Light lamp;
        private MaterialPropertyBlock properties;
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        private float power;

        public void Configure(RuneFreightLift owner, ParticleSystem particles, Renderer floor)
        { lift = owner; motes = particles; subfloor = floor; }

        private void Awake()
        {
            lamp = GetComponent<Light>();
            properties = new MaterialPropertyBlock();
            subfloor.GetPropertyBlock(properties);
        }

        private void Update()
        {
            bool active = lift.IsMoving || FarmLiftNetwork.Active && FarmLiftNetwork.Active.Moving;
            power = Mathf.MoveTowards(power, active ? 1 : 0, Time.deltaTime * 2);
            float pulse = .9f + .1f * Mathf.Sin(Time.time * (2.2f + power));
            lamp.intensity = Mathf.Lerp(1.5f, 4.5f, power) * pulse;
            properties.SetColor(Emission, new Color(.16f, .44f, .69f) * (1.3f + 2.1f * power) * pulse);
            subfloor.SetPropertyBlock(properties);
            var emission = motes.emission;
            emission.rateOverTime = Mathf.Lerp(4, 28, power);
        }
    }
}
