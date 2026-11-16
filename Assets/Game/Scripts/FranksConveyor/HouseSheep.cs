using DarkFantasy.Items;
using DarkFantasy.Noise;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(Rigidbody), typeof(NetworkArtifactCarry), typeof(AudioSource))]
    public sealed class HouseSheep : NetworkBehaviour
    {
        [SerializeField] private NoiseChannel noise;
        [SerializeField] private AudioClip bleat;
        [SerializeField, Min(.1f)] private float impactSpeed = 4.8f;
        private Rigidbody body;
        private Collider shape;
        private HeldItem item;
        private NavMeshPath path;
        private Vector3[] corners;
        private int corner;
        private bool released, settled;
        private float nextPath, nextBleat;

        public void Configure(NoiseChannel channel, AudioClip voice) { noise = channel; bleat = voice; }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            shape = GetComponent<Collider>();
            item = GetComponent<HeldItem>();
            path = new NavMeshPath();
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer) return;
            if (item.IsHeld)
            {
                released = true;
                settled = false;
                corners = null;
                body.constraints = RigidbodyConstraints.None;
                return;
            }
            if (!released || body.isKinematic || Mathf.Abs(body.linearVelocity.y) > .45f ||
                !Physics.Raycast(body.position, Vector3.down, out var ground, shape.bounds.extents.y + .16f,
                    ~0, QueryTriggerInteraction.Ignore) || ground.normal.y < .65f) return;
            if (!settled)
            {
                if (body.linearVelocity.sqrMagnitude > .45f || body.angularVelocity.sqrMagnitude > 2f) return;
                settled = true;
                body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                body.rotation = Quaternion.Euler(0, body.rotation.eulerAngles.y, 0);
            }

            if (corners == null || corner >= corners.Length)
            {
                if (Time.time < nextPath) return;
                nextPath = Time.time + .30f;
                PickPath(ground.point);
                if (corners == null) return;
            }

            var direction = Vector3.ProjectOnPlane(corners[corner] - body.position, Vector3.up);
            if (direction.sqrMagnitude < .055f)
            {
                ++corner;
                return;
            }
            direction.Normalize();
            if (body.SweepTest(direction, out var obstacle, .14f, QueryTriggerInteraction.Ignore) && obstacle.normal.y < .55f)
            {
                corners = null;
                body.linearVelocity = Vector3.up * body.linearVelocity.y;
                return;
            }
            body.MoveRotation(Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(direction),
                220f * Time.fixedDeltaTime));
            body.linearVelocity = direction * .95f + Vector3.up * body.linearVelocity.y;
        }

        private void PickPath(Vector3 feet)
        {
            corners = null;
            if (!NavMesh.SamplePosition(feet, out var start, .72f, NavMesh.AllAreas)) return;
            for (int attempt = 0; attempt < 18; ++attempt)
            {
                var direction = Random.insideUnitCircle.normalized;
                float distance = Random.Range(1.15f, 3.7f);
                var sample = start.position + new Vector3(direction.x, 0, direction.y) * distance;
                if (!NavMesh.SamplePosition(sample, out var end, .55f, NavMesh.AllAreas) ||
                    Mathf.Abs(end.position.y - start.position.y) > .45f ||
                    (end.position - start.position).sqrMagnitude < .95f ||
                    !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) ||
                    path.status != NavMeshPathStatus.PathComplete) continue;
                corners = path.corners;
                corner = corners.Length > 1 && Vector3.Distance(feet, start.position) < .21f ? 1 : 0;
                return;
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!IsSpawned || !IsServer || item.IsHeld || Time.time < nextBleat ||
                collision.relativeVelocity.sqrMagnitude < impactSpeed * impactSpeed) return;
            nextBleat = Time.time + 1.1f;
            BleatRpc();
            if (noise) noise.Confirm(new NoiseEvent(name, transform.position, NetworkManager.ServerTime.Time,
                Mathf.Clamp01(.56f + (collision.relativeVelocity.magnitude - impactSpeed) * .06f), NoiseKind.Creature));
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BleatRpc()
        {
            if (bleat) GetComponent<AudioSource>().PlayOneShot(bleat);
        }
    }
}
