using System;
using UnityEngine;

namespace DarkFantasy.Hints
{
    /// <summary>
    /// A small black vent hatch with a hinged flap, like a pet door. For hints in closed locations the raven pushes the flap with its
    /// head, speaks from the opening and withdraws. The hatch is NOT a passage for players: it has no collider.
    /// Designer sets: where the hatch is (this transform, forward = out into the room), the bird spot, the volume the flap needs, the exit path.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HintVentHatch : MonoBehaviour
    {
        [SerializeField] private string id = "hatch";
        [Tooltip("Where the raven's feet stand while it speaks: behind the hatch plane, body hidden in the wall. The head comes out on its neck. Forward = looking into the room.")]
        [SerializeField] private Transform birdSpot;
        [Tooltip("Hidden start point behind the flap, inside the vent duct.")]
        [SerializeField] private Transform insidePoint;
        [Tooltip("Points inside the duct the raven withdraws along after the speech.")]
        [SerializeField] private Transform[] exitPath = Array.Empty<Transform>();
        [Tooltip("Free volume the flap swings through, in this transform's local space (centre is local to the hatch).")]
        [SerializeField] private Vector3 flapClearanceCenter = new Vector3(0f, -.12f, .22f);
        [SerializeField] private Vector3 flapClearanceSize = new Vector3(.55f, .4f, .45f);
        [Tooltip("Flap hinge (top edge). Rotates about local X; negative = swings into the room.")]
        [SerializeField] private Transform flapHinge;
        [SerializeField, Range(10f, 80f)] private float openAngle = 55f;
        [Tooltip("How far the neck stretches so the head clears the flap while the body stays behind the wall (metres).")]
        [SerializeField, Range(0f, .8f)] private float neckReach = .32f;
        [SerializeField, Min(.2f)] private float emergeSeconds = 1.4f;
        [SerializeField, Min(.2f)] private float withdrawSeconds = 1.1f;
        [Tooltip("Build the black frame and flap from primitives at runtime when no art is assigned.")]
        [SerializeField] private bool buildPlaceholder = true;

        private float openFraction;
        private float velocity;
        private float target;
        private bool springing;

        public string Id => id;
        public Transform BirdSpot => birdSpot != null ? birdSpot : transform;
        public Transform InsidePoint => insidePoint != null ? insidePoint : transform;
        public Transform[] ExitPath => exitPath;
        public float NeckReach => neckReach;
        public float EmergeSeconds => emergeSeconds;
        public float WithdrawSeconds => withdrawSeconds;
        public float OpenFraction => openFraction;
        public Vector3 ClearanceCenterWorld => transform.TransformPoint(flapClearanceCenter);
        public Vector3 ClearanceHalfExtents => flapClearanceSize * .5f;

        private void Awake()
        {
            if (flapHinge == null && buildPlaceholder) BuildPlaceholder();
            ApplyFlap(0f);
        }

        private void BuildPlaceholder()
        {
            var black = HintMaterials.Opaque(new Color(.015f, .015f, .02f), .1f);
            var flapMat = HintMaterials.Opaque(new Color(.05f, .05f, .06f), .2f);
            const float w = .5f, h = .34f, t = .04f;
            HintMaterials.Primitive(PrimitiveType.Cube, "frame top", transform, new Vector3(0, h * .5f + t * .5f, 0), new Vector3(w + 2 * t, t, t * 2f), black);
            HintMaterials.Primitive(PrimitiveType.Cube, "frame bottom", transform, new Vector3(0, -h * .5f - t * .5f, 0), new Vector3(w + 2 * t, t, t * 2f), black);
            HintMaterials.Primitive(PrimitiveType.Cube, "frame left", transform, new Vector3(-w * .5f - t * .5f, 0, 0), new Vector3(t, h, t * 2f), black);
            HintMaterials.Primitive(PrimitiveType.Cube, "frame right", transform, new Vector3(w * .5f + t * .5f, 0, 0), new Vector3(t, h, t * 2f), black);
            HintMaterials.Primitive(PrimitiveType.Quad, "dark inside", transform, new Vector3(0, 0, .02f), new Vector3(w, h, 1f), black).transform.localRotation = Quaternion.Euler(0, 180, 0);
            var hinge = new GameObject("flap hinge").transform; hinge.SetParent(transform, false); hinge.localPosition = new Vector3(0, h * .5f, -.01f);
            HintMaterials.Primitive(PrimitiveType.Cube, "flap", hinge, new Vector3(0, -h * .5f, 0), new Vector3(w - .02f, h - .01f, .025f), flapMat);
            flapHinge = hinge;
        }

        /// <summary>Sets the flap target: 0 closed, 1 fully pushed open. The flap follows it as a damped spring, so it swings and settles.</summary>
        public void SetTarget(float value) { target = Mathf.Clamp01(value); springing = true; }

        /// <summary>Immediate flap pose, no spring (used when a run is torn down).</summary>
        public void SnapClosed() { target = 0f; openFraction = 0f; velocity = 0f; springing = false; ApplyFlap(0f); }

        private void Update()
        {
            if (!springing) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            // Critically-underdamped spring: pushed open it follows the head; released it swings back with a small rebound.
            const float stiffness = 90f, damping = 9f;
            velocity += ((target - openFraction) * stiffness - velocity * damping) * dt;
            openFraction += velocity * dt;
            openFraction = Mathf.Clamp(openFraction, -.12f, 1.08f);
            ApplyFlap(openFraction);
            if (Mathf.Abs(target - openFraction) < .002f && Mathf.Abs(velocity) < .01f) { openFraction = target; ApplyFlap(openFraction); springing = false; }
        }

        private void ApplyFlap(float fraction)
        {
            if (flapHinge != null) flapHinge.localRotation = Quaternion.Euler(-openAngle * fraction, 0f, 0f);
        }

        /// <summary>Checks that the volume in front of the flap is free of geometry (triggers and this hatch's own children ignored).</summary>
        public bool ValidateClearance(out string report, int layerMask = ~0)
        {
            var hits = Physics.OverlapBox(ClearanceCenterWorld, ClearanceHalfExtents, transform.rotation, layerMask, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h.transform.IsChildOf(transform)) continue;
                report = "Hatch '" + id + "': flap volume is blocked by '" + h.name + "'.";
                return false;
            }
            report = "Hatch '" + id + "': flap volume is clear.";
            return true;
        }

        /// <summary>Creates a hatch whose forward axis points along <paramref name="rotation"/>; spots and exit path are generated.</summary>
        public static HintVentHatch Create(string hatchId, Vector3 position, Quaternion rotation, Transform parent = null, float exitLength = 1.5f)
        {
            var go = new GameObject("Vent hatch " + hatchId);
            go.SetActive(false);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var hatch = go.AddComponent<HintVentHatch>();
            hatch.id = hatchId;
            hatch.birdSpot = Child(go.transform, "bird spot", new Vector3(0f, -.31f, -.34f));
            hatch.insidePoint = Child(go.transform, "inside", new Vector3(0f, -.31f, -.84f));
            hatch.exitPath = new[] { Child(go.transform, "exit 1", new Vector3(0f, -.31f, -.84f - exitLength)) };
            go.SetActive(true);
            return hatch;
        }

        private static Transform Child(Transform parent, string name, Vector3 localPosition)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = localPosition; return t;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, .4f, .4f, .5f);
            Gizmos.matrix = Matrix4x4.TRS(transform.TransformPoint(flapClearanceCenter), transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, flapClearanceSize);
        }
    }
}
