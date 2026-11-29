using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    /// <summary>Ambient pen pig. The placed root marks its resting spot in the mud and the initial walk tangent.</summary>
    public sealed class FarmPig : MonoBehaviour
    {
        [SerializeField] private Transform body, head;
        [SerializeField] private Transform[] legs; // front left, front right, hind left, hind right
        [SerializeField, Min(0f)] private float walkRadius;
        [SerializeField] private bool clockwise;
        [SerializeField] private float phaseOffset;
        [SerializeField, Min(.1f)] private float walkSpeed = .49f;

        private const float RampTime = .55f;
        private const float WallowTime = 7.4f;
        private const float Stride = .46f;
        private static readonly float[] FootPhases = { .25f, .75f, 0f, .5f };
        private Vector3 anchor, bodyRest;
        private Quaternion tangent;
        private readonly Vector3[] legRest = new Vector3[4];
        private float scale;

        public void SetRig(Transform torso, Transform neck, Transform[] feet)
        {
            body = torso;
            head = neck;
            legs = feet;
        }

        public void SetRoute(float radius, bool turnRight, float offset)
        {
            walkRadius = radius;
            clockwise = turnRight;
            phaseOffset = offset;
        }

        private void Awake()
        {
            anchor = transform.position;
            tangent = transform.rotation;
            scale = Mathf.Max(.01f, transform.lossyScale.z);
            bodyRest = body.localPosition;
            for (int i = 0; i < legs.Length; i++) legRest[i] = legs[i].localPosition;
        }

        private void Update()
        {
            var network = NetworkManager.Singleton;
            ApplyTime(network && network.IsListening ? network.ServerTime.Time : Time.timeAsDouble);
        }

        public void ApplyTime(double seconds)
        {
            if (walkRadius <= 0f) return;
            float distance = 2f * Mathf.PI * walkRadius;
            float speed = Mathf.Min(walkSpeed, distance / RampTime);
            float walkTime = distance / speed + RampTime;
            float time = (float)((seconds + phaseOffset) % (walkTime + WallowTime));
            float t = Mathf.Min(time, walkTime);
            float ramp = Mathf.Clamp01(Mathf.Min(t, walkTime - t) / RampTime);
            float travelled = t < RampTime ? speed * t * t / (2f * RampTime)
                : t > walkTime - RampTime ? distance - speed * (walkTime - t) * (walkTime - t) / (2f * RampTime)
                : speed * (t - RampTime * .5f);

            float angle = travelled / walkRadius;
            float hand = clockwise ? 1f : -1f;
            Vector3 offset = new Vector3(hand * (1f - Mathf.Cos(angle)), 0f, Mathf.Sin(angle)) * walkRadius;
            transform.SetPositionAndRotation(anchor + tangent * offset,
                tangent * Quaternion.Euler(0f, hand * angle * Mathf.Rad2Deg - 9f, 0f));

            float restTime = Mathf.Max(0f, time - walkTime);
            float down = SmoothWindow(restTime, .35f, 1.95f, 5.75f, 7.05f);
            float rub = Mathf.Sin((restTime - 2f) * 4.1f) * SmoothWindow(restTime, 1.9f, 2.65f, 5.1f, 5.85f);
            float gait = travelled / Stride;
            float beat = Mathf.Sin(gait * 2f * Mathf.PI) * ramp;
            float roll = 83f * down + 14f * rub;
            // Pivot over the lower hoof, then the flank. The sculpt carries its weight off centre.
            float radians = roll * Mathf.Deg2Rad;
            float cosine = Mathf.Cos(radians);
            float lift = .145f * Mathf.Sin(radians)
                - .241f * (1f - cosine) + (clockwise ? .37f : .55f) * Mathf.Max(0f, -cosine);
            body.localPosition = bodyRest + new Vector3(hand * (.055f * down + .016f * rub),
                lift - .004f * down + .007f * beat * beat, .012f * rub);
            body.localRotation = Quaternion.Euler(1.5f * beat + 4f * rub, 0f, hand * roll + 2f * beat);
            head.localRotation = Quaternion.Euler(4f * beat + 9f * down - 6f * rub, 7f * rub, -hand * 9f * down);

            for (int i = 0; i < legs.Length; i++)
            {
                float cycle = Mathf.Repeat(gait + FootPhases[i], 1f);
                const float stance = .62f;
                float swing = Mathf.InverseLerp(stance, 1f, cycle);
                float reach = cycle < stance ? stance * .5f - cycle : Mathf.Lerp(-stance * .5f, stance * .5f, swing);
                legs[i].localPosition = legRest[i] + new Vector3(0f,
                    .045f * Mathf.Sin(swing * Mathf.PI), reach * Stride / scale) * ramp;
                float tuck = i < 2 ? 42f : -34f;
                legs[i].localRotation = Quaternion.Euler(tuck * down + (i % 2 == 0 ? 13f : -13f) * rub, 0f, 0f);
            }
        }

        private static float SmoothWindow(float t, float start, float peak, float release, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, peak, t))
            * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(release, end, t)));
    }
}
