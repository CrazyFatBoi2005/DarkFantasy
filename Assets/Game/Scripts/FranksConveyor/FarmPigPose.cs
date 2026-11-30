using System;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed class FarmPigPose : MonoBehaviour
    {
        [Serializable]
        public struct ContactPoint
        {
            public Transform joint;
            public Vector3 local;
        }

        public const float Duration = 7.8f;
        [SerializeField] private Transform body, head;
        [SerializeField] private Transform[] legs;
        [SerializeField] private ContactPoint[] contacts;
        private Vector3 bodyRest;
        private readonly Vector3[] feet = new Vector3[4];
        private static readonly float[] FootPhases = { .25f,.75f,0f,.5f };
        public Vector3 HullCenter => body.localPosition + body.localRotation * new Vector3(0f,-.038f,.026f);

        public void Bind(Transform torso, Transform neck, Transform[] joints, ContactPoint[] support)
        {
            body = torso; head = neck; legs = joints; contacts = support;
        }

        private void Awake()
        {
            bodyRest = body.localPosition;
            for (int i = 0; i < feet.Length; i++) feet[i] = legs[i].localPosition;
        }

        public void Apply(float age, bool rightShoulder, float distance, float gait)
        {
            float hand = rightShoulder ? -1f : 1f;
            float tuckFore = Window(age,.15f,.95f,6.7f,7.5f);
            float tuckHind = Window(age,.56f,1.28f,6.2f,7.12f);
            float side = Window(age,.84f,1.65f,6.10f,7.04f);
            float back = Window(age,1.64f,2.56f,5.28f,6.16f);
            float play = Window(age,2.45f,2.85f,4.98f,5.55f);
            float wriggle = (.63f * Mathf.Sin(age * 5.9f) + .37f * Mathf.Sin(age * 8.2f + 1f)) * play;
            float phase = distance / .48f;
            if (age >= 0f) gait = 0f;
            float beat = Mathf.Sin(phase * 2f * Mathf.PI) * gait;
            float roll = 73f * side + 100f * back + 12f * wriggle;
            // The body travels sideways as first the shoulder, then the back takes its weight.
            body.localPosition = bodyRest + new Vector3(-hand * (.115f * side + .16f * back),
                .006f * beat * beat, .023f * wriggle);
            body.localRotation = Quaternion.Euler(1.4f * beat + 8f * (tuckFore - tuckHind) + 3.5f * wriggle,
                4f * wriggle, hand * roll + 2f * beat);
            head.localRotation = Quaternion.Euler(3f * beat + 24f * tuckFore - 16f * back,
                hand * (13f * side + 9f * wriggle), -hand * (9f * side + 9f * wriggle));

            for (int i = 0; i < legs.Length; i++)
            {
                float footPhase = Mathf.Repeat(phase + FootPhases[i], 1f);
                float swing = Mathf.InverseLerp(.61f, 1f, footPhase);
                float reach = footPhase < .61f ? .305f - footPhase : Mathf.Lerp(-.305f, .305f, swing);
                float tuck = i < 2 ? tuckFore : tuckHind;
                float kick = Mathf.Sin((age - 2.48f) * (6.8f + .38f * i) + i * 2.3f) * play;
                legs[i].localPosition = feet[i] + new Vector3(0f,.043f * Mathf.Sin(swing * Mathf.PI),
                    reach * .48f / transform.lossyScale.z) * gait + Vector3.up * (.038f * tuck - .035f * kick);
                float bend = i < 2 ? 52f : -46f;
                legs[i].localRotation = Quaternion.Euler(bend * tuck * (1f - .68f * back) + 40f * kick,
                    0f, (i % 2 == 0 ? -1f : 1f) * (9f * back + 6f * kick));
            }

            if (tuckFore <= 0f && tuckHind <= 0f) return;
            float lowest = float.PositiveInfinity;
            foreach (var point in contacts) lowest = Mathf.Min(lowest, point.joint.TransformPoint(point.local).y);
            float correction = (transform.position.y - lowest) / transform.lossyScale.y - .009f * side;
            body.localPosition += Vector3.up * correction * Mathf.Clamp01((tuckFore + tuckHind) * 4f);
        }

        internal static float Window(float t, float start, float end, float release, float done) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, t)) *
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(release, done, t)));
    }
}
