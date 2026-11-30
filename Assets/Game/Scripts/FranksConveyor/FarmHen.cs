using System;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    /// <summary>Ambient yard motion driven by the shared clock so peers see the same pose and position.</summary>
    public sealed class FarmHen : MonoBehaviour
    {
        public static readonly Vector3 ModelForward = new(.7071068f, 0f, .7071068f);
        public static readonly Vector3 ModelRight = new(.7071068f, 0f, -.7071068f);

        [SerializeField] private Transform body, neck, leftFoot, rightFoot;
        [SerializeField, Min(.1f)] private float walkSpeed = .43f;
        [SerializeField, Min(.1f)] private float stride = .23f;
        [SerializeField] private Vector3[] waypoints = Array.Empty<Vector3>();
        [SerializeField] private float phaseOffset;
        private Vector3 bodyRest, neckRest, leftRest, rightRest;
        private float scale;
        private AnimalFootsteps footsteps;
        private float[] starts;
        private const float TurnTime = .42f;
        private const float PeckTime = .43f;

        public void SetRig(Transform torso, Transform head, Transform left, Transform right)
        {
            body = torso;
            neck = head;
            leftFoot = left;
            rightFoot = right;
        }

        public void SetRoute(Vector3[] route, float offset)
        {
            waypoints = route;
            phaseOffset = offset;
        }

        private void Awake()
        {
            bodyRest = body.localPosition;
            neckRest = neck.localPosition;
            leftRest = leftFoot.localPosition;
            rightRest = rightFoot.localPosition;
            scale = Mathf.Max(.01f, transform.lossyScale.x);
            starts = new float[waypoints.Length + 1];
            for (int i = 0; i < waypoints.Length; i++)
                starts[i + 1] = starts[i] + TurnTime + Segment(i).magnitude / walkSpeed + Pause(i);
        }

        private Vector3 Segment(int index) => waypoints[(index + 1) % waypoints.Length] - waypoints[index];

        private float Pause(int index) => .34f + PeckTime * (2 + index % 2) + .38f;

        private void Update()
        {
            var network = NetworkManager.Singleton;
            ApplyTime(network && network.IsListening ? network.ServerTime.Time : Time.timeAsDouble);
        }

        public void ApplyTime(double seconds)
        {
            var duration = starts[^1];
            if (waypoints.Length < 2 || duration <= 0f)
            {
                var idle = (float)((seconds + phaseOffset) % 3d);
                Pose(0f, 0f, PeckPulse(idle - .4f, 2));
                return;
            }

            float time = (float)((seconds + phaseOffset) % duration);
            int leg = Array.BinarySearch(starts, time);
            leg = Mathf.Clamp(leg < 0 ? ~leg - 1 : leg, 0, waypoints.Length - 1);
            var segment = Segment(leg);
            var facing = Heading(segment);
            float elapsed = time - starts[leg];
            float walkTime = segment.magnitude / walkSpeed;
            float walk = Mathf.Clamp(elapsed - TurnTime, 0f, walkTime);
            if (elapsed < TurnTime)
                facing = Quaternion.Slerp(Heading(Segment((leg + waypoints.Length - 1) % waypoints.Length)),
                    facing, Mathf.SmoothStep(0f, 1f, elapsed / TurnTime));
            var position = waypoints[leg] + segment * (walk / walkTime);
            float distance = Vector3.Distance(transform.position, position);
            transform.SetPositionAndRotation(position, facing);
            if (walk > 0f && walk < walkTime)
                footsteps.Advance(gameObject, distance, stride * .5f, "Hen");
            float gait = Mathf.Clamp01(Mathf.Min(walk, walkTime - walk) / .13f);
            float phase = (walk * walkSpeed / stride) % 1f;
            float peck = PeckPulse(elapsed - TurnTime - walkTime - .34f, 2 + leg % 2);
            Pose(gait, phase, peck);
        }

        private static Quaternion Heading(Vector3 delta)
        {
            delta.y = 0f;
            return Quaternion.LookRotation(delta, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(ModelForward));
        }

        private static float PeckPulse(float time, int count)
        {
            if (time < 0f || time >= count * PeckTime) return 0f;
            float elapsed = time % PeckTime;
            return elapsed < .16f ? Mathf.SmoothStep(0f, 1f, elapsed / .16f)
                : 1f - Mathf.SmoothStep(0f, 1f, (elapsed - .20f) / .23f);
        }

        private void Pose(float gait, float phase, float peck)
        {
            float wobble = Mathf.Sin(phase * 2f * Mathf.PI) * gait;
            body.localPosition = bodyRest + Vector3.up * (.008f * Mathf.Abs(wobble) - .043f * peck);
            body.localRotation = Quaternion.AngleAxis(8f * peck, ModelRight) *
                Quaternion.AngleAxis(4f * wobble, ModelForward);
            neck.localPosition = neckRest + ModelForward * (.011f * wobble + .017f * peck);
            neck.localRotation = Quaternion.AngleAxis(88f * peck + 5f * wobble, ModelRight);
            leftFoot.localPosition = leftRest + FootOffset(phase, gait);
            rightFoot.localPosition = rightRest + FootOffset((phase + .5f) % 1f, gait);
        }

        private Vector3 FootOffset(float t, float weight)
        {
            const float stance = .58f;
            float swing = Mathf.InverseLerp(stance, 1f, t);
            float forward = t < stance ? stance * .5f - t : Mathf.Lerp(-stance * .5f, stance * .5f, swing);
            float lift = t < stance ? 0f : Mathf.Sin(swing * Mathf.PI) * .043f;
            return (ModelForward * (forward * stride / scale) + Vector3.up * lift) * weight;
        }
    }
}
