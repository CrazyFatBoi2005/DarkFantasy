using UnityEngine;

namespace DarkFantasy.Items
{
    /// <summary>Shared active-hand grasp layered after locomotion and item release.</summary>
    [DefaultExecutionOrder(185)]
    [DisallowMultipleComponent]
    public sealed class HeldItemGrasp : MonoBehaviour
    {
        [Header("Grip")]
        [SerializeField, Min(.01f)] private float closeSeconds = .22f;
        [SerializeField, Min(.01f)] private float openSeconds = .18f;
        [Tooltip("Maximum bend at the base, middle and tip joint.")]
        [SerializeField] private Vector3 fingerBend = new Vector3(55f, 80f, 50f);
        [SerializeField] private Vector3 thumbBend = new Vector3(35f, 45f, 40f);
        [Tooltip("Shallower hook around narrow handles; avoids folding the fingertip through the palm.")]
        [SerializeField] private Vector3 handleFingerBend = new Vector3(54f, 70f, 34f);
        [SerializeField] private Vector3 handleThumbBend = new Vector3(48f, 34f, 20f);
        [Tooltip("Thumb opposition below a palm-mounted ring instead of across the back of the fingers.")]
        [SerializeField] private Vector3 palmThumbBend = new Vector3(80f, 24f, 10f);
        [SerializeField, Range(0f, 1.5f)] private float palmThumbDepth = 1f;
        [Tooltip("Skin thickness around the finger bones for contact against held bounds.")]
        [SerializeField, Min(0f)] private float skinMargin = .006f;

        [SerializeField, Tooltip("Extra thumb opening beyond the imported rest pose, per joint in degrees.")]
        private Vector3 workshopThumbOpening = new Vector3(30f, 10f, 0f);

        private ItemHands hands;
        private ItemThrowMotion throwMotion;
        private Transform hand, leftHand;
        private bool gripLeft, gripRight = true;
        private HeldItem item;
        private readonly Transform[] bones = new Transform[30];
        private readonly Quaternion[] clean = new Quaternion[30];
        private readonly Quaternion[] output = new Quaternion[30];
        private readonly Quaternion[] grip = new Quaternion[30];
        private readonly Vector3[] curlAxes = new Vector3[10];
        private bool applied;
        private GripPoseProfile lastProfile;
        private readonly Quaternion[] restFingers = new Quaternion[15];
        public void CaptureRestTo(GripPoseProfile profile)
        {
            if (!profile) return;
            for (int i = 0; i < 15; i++) profile.SetFinger(i, GripPoseProfile.SignedEuler(restFingers[i].eulerAngles));
        }
        public void GetPalmFrame(Transform socket, out Vector3 position, out Quaternion rotation)
        {
            var centre = (bones[0].position + bones[3].position + bones[9].position) / 3f;
            var along = (centre - hand.position).normalized;
            var across = Vector3.ProjectOnPlane(bones[0].position - bones[9].position, along).normalized;
            var normal = Vector3.Cross(across, along).normalized;
            position = socket.InverseTransformPoint(Vector3.Lerp(hand.position, centre, .95f));
            rotation = Quaternion.Inverse(socket.rotation) * Quaternion.LookRotation(normal, along);
        }
        public void PrepareSqueeze(GripPoseProfile profile)
        {
            if (!profile || profile.SqueezeCalibrated) return;
            var original = new Quaternion[15]; var open = new Vector3[15]; var closed = new Vector3[15];
            for (int i = 0; i < 15; i++)
            {
                if (!bones[i]) continue;
                original[i] = bones[i].localRotation; bones[i].localRotation = restFingers[i];
                open[i] = GripPoseProfile.SignedEuler(restFingers[i].eulerAngles);
            }
            var normal = Vector3.Cross(bones[0].position - hand.position, bones[9].position - hand.position).normalized;
            for (int f = 0; f < 5; f++)
            {
                int root = f * 3; if (!bones[root] || !bones[root+1]) continue;
                var direction = bones[root+1].position - bones[root].position;
                // On the right hand this cross product points out of the palm.
                var toward = f == 4 ? bones[3].position - bones[root].position : -normal;
                var axis = Vector3.Cross(direction, toward).normalized;
                var angles = f == 4 ? new Vector3(30,35,20) : new Vector3(45,55,25);
                for (int j = 0; j < 3; j++)
                {
                    int i = root+j; if (!bones[i]) continue;
                    if (f == 4)
                        open[i] = GripPoseProfile.SignedEuler((restFingers[i] * Quaternion.AngleAxis(-workshopThumbOpening[j], bones[i].InverseTransformDirection(axis))).eulerAngles);
                    closed[i] = GripPoseProfile.SignedEuler((restFingers[i] * Quaternion.AngleAxis(angles[j], bones[i].InverseTransformDirection(axis))).eulerAngles);
                }
            }
            for (int i = 0; i < 15; i++) if (bones[i]) bones[i].localRotation = original[i];
            profile.InitializeSqueeze(open, closed);
        }
        public void CaptureTo(GripPoseProfile profile)
        {
            if (!profile) return;
            for (int i = 0; i < 15; i++)
                if (bones[i]) profile.SetFinger(i, GripPoseProfile.SignedEuler(bones[i].localEulerAngles));
        }
        public void RebuildAutomaticGrip() { Restore(); if (item != null) BuildGrip(); }
        private float blend;
        private static readonly HumanBodyBones[] ids = {
            HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
            HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
            HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
            HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal,
            HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal,
            HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
            HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
            HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
            HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal,
            HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal
        };

        private void Awake()
        {
            hands = GetComponent<ItemHands>();
            throwMotion = GetComponent<ItemThrowMotion>();
            var animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return;
            hand = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightHand);
            leftHand = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftHand);
            for (int i = 0; i < bones.Length; i++) bones[i] = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, ids[i]);
            for (int i = 0; i < 15; i++)
            {
                restFingers[i] = bones[i] ? bones[i].localRotation : Quaternion.identity;
                if (!bones[i]) continue;
                foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!skin.sharedMesh) continue;
                    int child = System.Array.IndexOf(skin.bones,bones[i]), parent = System.Array.IndexOf(skin.bones,bones[i].parent);
                    var poses=skin.sharedMesh.bindposes;
                    if (child < 0 || parent < 0 || child >= poses.Length || parent >= poses.Length) continue;
                    restFingers[i]=(poses[parent]*poses[child].inverse).rotation; break;
                }
            }
        }

        // Remove only our own previous output before an Animator or procedural layer writes.
        private void Update() { Restore(); }
        private void OnDisable() { Restore(); blend = 0f; item = null; }
        private void Restore()
        {
            if (!applied) return;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && Quaternion.Angle(bones[i].localRotation, output[i]) < .01f)
                    bones[i].localRotation = clean[i];
            applied = false;
        }

        private void LateUpdate() { Tick(Time.deltaTime); }

        public void Tick(float deltaTime)
        {
            if (hand == null || hands == null) return;
            Restore();
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null) clean[i] = bones[i].localRotation;
            var next = hands.Held;
            if (next != item)
            {
                item = next;
                if (item != null) { gripLeft = item.HandCount == 2 || hands.UsesLeftHand; gripRight = item.HandCount == 2 || !hands.UsesLeftHand; BuildGrip(); }
            }
            if (item != null) lastProfile = item.GripProfile;
            if (item != null && item.GripProfile && item.GripProfile.AuthoredFingers)
                for (int i = 0; i < 15; i++) grip[i] = Quaternion.Euler(item.GripProfile.GetFinger(i));
            blend = Mathf.MoveTowards(blend, item != null ? 1f : 0f,
                Mathf.Max(0f, deltaTime) / (item != null ? (lastProfile ? lastProfile.CloseSeconds : closeSeconds) : (lastProfile ? lastProfile.OpenSeconds : openSeconds)));
            if (blend <= 0f) return;
            float weight = blend * blend * (3f - 2f * blend);
            if (throwMotion != null) weight *= 1f - throwMotion.OpenFraction;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && (i < 15 ? gripRight : gripLeft))
                {
                    output[i] = Quaternion.Slerp(clean[i], grip[i], weight);
                    bones[i].localRotation = output[i];
                }
            applied = true;
        }

        private void BuildGrip()
        {
            Vector3 localCentre;
            float radius;
            bool bounds = item.TryGetCarryBounds(out localCentre, out radius);
            Vector3 centre = bounds ? item.transform.TransformPoint(localCentre) : hand.position;
            if (item.HandCount == 1 && item.GripContactRadius > 0f)
            {
                centre = item.Grip.position;
                radius = item.GripContactRadius;
                bounds = true;
            }
            // Cache one axis per finger before curling any joint. Recomputing it after the
            // middle joint passes the palm normal reverses the distal bend and opens the tip.
            for (int finger = 0; finger < curlAxes.Length; finger++)
            {
                int first = finger < 5 ? 0 : 15;
                int root = finger * 3;
                Transform palm = finger < 5 ? hand : leftHand;
                if (palm == null || bones[root] == null) continue;
                Vector3 normal = bones[first] != null && bones[first + 9] != null
                    ? Vector3.Cross(bones[first].position - palm.position, bones[first + 9].position - palm.position).normalized
                    : palm.forward;
                if (item.GripContactRadius <= 0f && Vector3.Dot(normal, centre - palm.position) < 0f) normal = -normal;
                Transform next = bones[root + 1] != null ? bones[root + 1] : bones[root + 2];
                Vector3 direction = next != null ? next.position - bones[root].position : bones[root].position - palm.position;
                Vector3 toward = finger % 5 == 4 ? centre - bones[root].position : normal;
                if (finger % 5 == 4 && item.HandCount == 1 && item.UsePalmContact && bones[first] != null)
                    toward += normal * Vector3.Distance(palm.position, bones[first].position) * palmThumbDepth;
                curlAxes[finger] = Vector3.Cross(direction.normalized, toward.normalized).normalized;
            }
            for (int i = 0; i < bones.Length; i++)
            {
                if (i < 15 ? !gripRight : !gripLeft) continue;
                Transform palmHand = i < 15 ? hand : leftHand;
                if (palmHand == null) continue;
                var bone = bones[i];
                if (bone == null) continue;
                int joint = i % 3;
                Vector3 axis = bone.InverseTransformDirection(curlAxes[i / 3]);
                float maximum = i % 15 >= 12 ? thumbBend[joint] : fingerBend[joint];
                if (item.HandCount == 1 && item.GripContactRadius > 0f)
                    maximum = i % 15 >= 12 ? handleThumbBend[joint] : handleFingerBend[joint];
                if (item.HandCount == 1 && item.UsePalmContact && i % 15 >= 12)
                    maximum = palmThumbBend[joint];
                Quaternion start = clean[i];
                // Stop before the finger skeleton enters the conservative held volume.
                for (float angle = 2f; angle <= maximum; angle += 2f)
                {
                    bone.localRotation = start * Quaternion.AngleAxis(angle, axis);
                    // A thin authored handle sits inside the closing palm. Testing its entire
                    // conservative item volume would stop every finger at its initial joint.
                    if (bounds && item.GripContactRadius <= 0f && IntersectsFinger(i, centre, radius + skinMargin))
                    {
                        bone.localRotation = start * Quaternion.AngleAxis(Mathf.Max(0f, angle - 2f), axis);
                        break;
                    }
                }
                grip[i] = bone.localRotation;
            }
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null) bones[i].localRotation = clean[i];
        }

        private bool IntersectsFinger(int first, Vector3 centre, float radius)
        {
            int end = first - first % 3 + 2;
            for (int i = first; i <= end; i++)
            {
                if (bones[i] == null) continue;
                Vector3 a = bones[i].position;
                Vector3 b = i < end && bones[i + 1] != null ? bones[i + 1].position
                    : a + (a - bones[i].parent.position) * .7f;
                Vector3 segment = b - a;
                float t = segment.sqrMagnitude > .0000001f
                    ? Mathf.Clamp01(Vector3.Dot(centre - a, segment) / segment.sqrMagnitude) : 0f;
                if (item.HandCount == 2)
                {
                    Bounds bounds = item.CarryLocalBounds;
                    float scale = Mathf.Max(.001f, Mathf.Min(Mathf.Abs(item.transform.lossyScale.x),
                        Mathf.Min(Mathf.Abs(item.transform.lossyScale.y), Mathf.Abs(item.transform.lossyScale.z))));
                    bounds.Expand(skinMargin * 2f / scale);
                    for (int sample = 0; sample <= 4; sample++)
                        if (bounds.Contains(item.transform.InverseTransformPoint(Vector3.Lerp(a, b, sample / 4f)))) return true;
                }
                else if ((a + segment * t - centre).sqrMagnitude < radius * radius) return true;
            }
            return false;
        }
    }
}
