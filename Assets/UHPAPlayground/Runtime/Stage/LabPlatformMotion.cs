using UnityEngine;
namespace UHPA.Playground
{
    public sealed class LabPlatformMotion : MonoBehaviour
    {
        [Header("Scenario motion")]
        [SerializeField] private Vector3 origin;
        [SerializeField] private Vector3 travel = new Vector3(2, 0, 0);
        [SerializeField, Min(.1f)] private float cycleSeconds = 8;
        [SerializeField, Tooltip("Maximum horizontal rotation, degrees.")] private float yaw = 35;
        [SerializeField] private bool automatic = true;
        private double started;
        public bool Automatic
        {
            get => automatic; set => automatic = value;
        }
        public void Configure(Vector3 basePosition, Vector3 displacement, float seconds, float degrees)
        {
            origin = basePosition;
            travel = displacement;
            cycleSeconds = Mathf.Max(.1f, seconds);
            yaw = degrees;
        }
        private void OnEnable()
        {
            started = Time.timeAsDouble;
        }
        public Pose EvaluatePose(double scenarioSeconds)
        {
            float phase = (float)(scenarioSeconds * Mathf.PI * 2 / cycleSeconds);
            return new Pose(origin + travel * Mathf.Sin(phase), Quaternion.Euler(0, yaw * Mathf.Sin(phase * .5f), 0));
        }
        public void Step(double scenarioSeconds)
        {
            var p = EvaluatePose(scenarioSeconds);
            transform.SetPositionAndRotation(p.position, p.rotation);
        }
        private void Update()
        {
            if (automatic)
                Step(Time.timeAsDouble - started);
        }
    }
}
