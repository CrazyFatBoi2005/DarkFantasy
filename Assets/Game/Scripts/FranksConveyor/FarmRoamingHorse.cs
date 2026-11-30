using System;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed class FarmRoamingHorse : MonoBehaviour
    {
        [SerializeField] private Animator horse;
        [SerializeField] private AnimationClip walk;
        [SerializeField] private Vector3[] route;
        private float[] lengths;
        private HorseFootsteps footsteps;
        private const float Speed = .58f / 1.5f;

        public void Configure(Animator rig, AnimationClip clip, Vector3[] path)
        {
            horse = rig;
            walk = clip;
            route = path;
            lengths = null;
        }

        private void Update()
        {
            var network = NetworkManager.Singleton;
            Vector3 before = transform.position;
            ApplyTime(network && network.IsListening ? network.ServerTime.Time : Time.timeAsDouble);
            footsteps.Advance(gameObject, before);
        }

        public void ApplyTime(double elapsed)
        {
            if (lengths == null)
            {
                lengths = new float[route.Length];
                for (int n = 1; n < route.Length; n++)
                    lengths[n] = lengths[n - 1] + Vector3.Distance(route[n - 1], route[n]);
            }
            float distance = (float)((elapsed * Speed) % lengths[^1]);
            int index = Array.BinarySearch(lengths, distance);
            index = Mathf.Clamp(index < 0 ? ~index : index, 1, route.Length - 1);
            float t = Mathf.InverseLerp(lengths[index - 1], lengths[index], distance);
            Vector3 p = Vector3.Lerp(route[index - 1], route[index], t);
            var before = route[index - 1] - route[(index + route.Length - 3) % (route.Length - 1)];
            var after = route[(index + 1) % (route.Length - 1)] - route[index - 1];
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.Slerp(before.normalized, after.normalized, t)));
            float frame = (float)(Math.Floor(elapsed * 8) / 8 % walk.length);
            walk.SampleAnimation(horse.gameObject, frame);
        }
    }
}
