using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.Map
{
    [DefaultExecutionOrder(205), DisallowMultipleComponent]
    public sealed class WatcherMapPose : MonoBehaviour
    {
        public const int PoseHz = 8, ReadKey = 10;
        const float Width = .42f, Height = .28f, Panel = Width / 3f;
        [SerializeField] private WatcherMapGrip grip;
        [SerializeField] private Texture2D paper;
        private readonly List<Joint> output = new List<Joint>(40);
        private readonly List<Mesh> meshes = new List<Mesh>(3);
        private readonly Transform[] leaves = new Transform[2];
        private Arm left, right;
        private Transform head, neck, chest, sheet;
        private Material printedPaper, plainPaper;
        private float timeline;
        private bool open;
        public int PoseKey { get; private set; }
        public bool Playing => open || timeline > 0;
        public bool MapReady => open && PoseKey == ReadKey;
        public bool IsBound => left != null && right != null;
        public Transform Sheet => sheet;
        public WatcherMapGrip Grip => grip;
        public Vector2 GripError { get; private set; }
        public void SetOpen(bool value) { if (left != null && right != null) open = value; }
        public void Cancel()
        {
            open = false;
            timeline = 0;
            PoseKey = 0;
            Restore();
            if (sheet) sheet.gameObject.SetActive(false);
        }
        public void Configure(WatcherMapGrip profile, Texture2D texture) { grip = profile; paper = texture; }

        struct Joint
        {
            public Transform bone;
            public Quaternion clean, written;
        }

        sealed class Arm
        {
            public Transform upper, lower, wrist, indexTip, thumbTip;
            public readonly Transform[] fingers = new Transform[15];
            public readonly Quaternion[] straight = new Quaternion[15];
            public readonly Vector3[] axes = new Vector3[15];
            public Quaternion basis;
        }

        void Awake()
        {
            var animator = GetComponentInChildren<Animator>(true);
            if (!animator || !animator.isHuman) return;
            Transform Bone(HumanBodyBones id) => animator.GetBoneTransform(id);
            chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest);
            neck = Bone(HumanBodyBones.Neck);
            head = Bone(HumanBodyBones.Head);
            left = BindArm(animator, true);
            right = BindArm(animator, false);
        }

        static Arm BindArm(Animator animator, bool leftHand)
        {
            Transform Bone(HumanBodyBones left, HumanBodyBones right) => animator.GetBoneTransform(leftHand ? left : right);
            var arm = new Arm
            {
                upper = Bone(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm),
                lower = Bone(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm),
                wrist = Bone(HumanBodyBones.LeftHand, HumanBodyBones.RightHand)
            };
            if (!arm.upper || !arm.lower || !arm.wrist) return null;
            var starts = leftHand ? new[] { HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftMiddleProximal,
                HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftThumbProximal }
                : new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightRingProximal,
                    HumanBodyBones.RightLittleProximal, HumanBodyBones.RightThumbProximal };
            for (int i = 0; i < arm.fingers.Length; i++)
                arm.fingers[i] = animator.GetBoneTransform((HumanBodyBones)((int)starts[i / 3] + i % 3));
            var index = arm.fingers[0]; var middle = arm.fingers[3]; var little = arm.fingers[9];
            if (!index || !middle || !little) return null;
            Vector3 forward = (middle.position - arm.wrist.position).normalized;
            Vector3 palm = (leftHand ? 1f : -1f) * Vector3.Cross(index.position - little.position, forward).normalized;
            arm.basis = Quaternion.Inverse(arm.wrist.rotation) * Quaternion.LookRotation(forward, palm);
            arm.indexTip = arm.fingers[2]; arm.thumbTip = arm.fingers[14];
            for (int i = 0; i < arm.fingers.Length; i++)
            {
                var finger = arm.fingers[i];
                if (!finger) continue;
                arm.straight[i] = finger.localRotation;
                int first = i - i % 3;
                if (!arm.fingers[first + 1] || !arm.fingers[first]) continue;
                Vector3 direction = arm.fingers[first + 1].position - arm.fingers[first].position;
                Vector3 inward = i >= 12 ? index.position - finger.position : palm;
                arm.axes[i] = finger.InverseTransformDirection(Vector3.Cross(direction, inward).normalized);
            }
            return arm;
        }

        void Update() => Restore();
        void OnDisable() => Cancel();
        void OnDestroy()
        {
            if (sheet) Destroy(sheet.gameObject);
            if (printedPaper) Destroy(printedPaper);
            if (plainPaper) Destroy(plainPaper);
            foreach (Mesh mesh in meshes) Destroy(mesh);
        }

        public static int Sample(float seconds) => Mathf.Clamp(Mathf.FloorToInt(seconds * PoseHz + .0001f), 0, ReadKey);
        static float Ease(float from, float to, float time) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, time));

        void LateUpdate()
        {
            if (!Playing || left == null || right == null) return;
            timeline = Mathf.Clamp(timeline + Time.deltaTime * (open ? ReadKey / (PoseHz * (grip ? grip.OpeningSeconds : WatcherMapGrip.DefaultOpeningSeconds)) : -1f), 0, ReadKey / (float)PoseHz);
            PoseKey = Sample(timeline);
            if (PoseKey == 0)
            {
                if (sheet) sheet.gameObject.SetActive(false);
                return;
            }
            if (!sheet) CreateSheet();
            float t = PoseKey / (float)PoseHz;
            float raise = Ease(.25f, .75f, t), reach = Ease(0, .25f, t);
            float assist = Ease(.50f, .875f, t), look = Ease(.50f, 1.25f, t);
            float unfoldLeft = Ease(.75f, 1f, t), unfoldRight = Ease(1f, 1.25f, t);
            Tilt(chest, 4 * look); Tilt(neck, 9 * look); Tilt(head, 17 * look);
            Vector3 readAt = grip ? grip.readingPosition : new Vector3(.007f, 1.14f, .35f);
            Vector3 center = Vector3.Lerp(new Vector3(.239f, .948f, .090f), readAt, raise);
            sheet.SetPositionAndRotation(transform.TransformPoint(center),
                transform.rotation * Quaternion.Euler(Mathf.Lerp(-70, -43, raise), Mathf.Lerp(18, 0, raise), Mathf.Lerp(-8, 0, raise)));
            leaves[0].localRotation = Quaternion.Euler(0, 0, 155 * (1 - unfoldLeft));
            leaves[1].localRotation = Quaternion.Euler(0, 0, -151 * (1 - unfoldRight));
            sheet.gameObject.SetActive(t >= .25f);
            var r = grip ? grip.right : new WatcherMapGrip.Hand { contact = new Vector3(.188f, 0, -.08f), squeeze = .38f };
            var l = grip ? grip.left : new WatcherMapGrip.Hand { contact = new Vector3(-.188f, 0, -.08f), squeeze = .38f };
            Vector3 folded = sheet.TransformPoint(new Vector3(Panel * .45f, 0, -.10f));
            Vector3 rightEdge = leaves[1].TransformPoint(r.contact - Vector3.right * Panel * .5f);
            Vector3 rightMiss = PlaceHand(right, Vector3.Lerp(folded, rightEdge, unfoldRight), r, 1, reach, raise);
            if (sheet.gameObject.activeSelf) sheet.position += rightMiss * (1 - assist);
            Vector3 leftMiss = PlaceHand(left, leaves[0].TransformPoint(l.contact + Vector3.right * Panel * .5f), l, -1, assist, raise);
            GripError = new Vector2(leftMiss.magnitude, rightMiss.magnitude);
        }

        void Tilt(Transform bone, float degrees)
        {
            if (!bone || degrees == 0) return;
            Quaternion clean = bone.localRotation;
            bone.rotation = Quaternion.AngleAxis(degrees, transform.right) * bone.rotation;
            Track(bone, clean);
        }

        Vector3 PlaceHand(Arm arm, Vector3 contact, WatcherMapGrip.Hand settings, float side, float weight, float raise)
        {
            if (weight < .001f) return Vector3.zero;
            Quaternion upper = arm.upper.localRotation, lower = arm.lower.localRotation, wrist = arm.wrist.localRotation;
            Vector3 before = arm.wrist.position;
            for (int i = 0; i < arm.fingers.Length; i++)
            {
                var finger = arm.fingers[i];
                if (!finger) continue;
                Quaternion clean = finger.localRotation;
                float bend = (i >= 12 ? new Vector3(40, 45, 20) : new Vector3(52, 65, 27))[i % 3] * settings.squeeze;
                finger.localRotation = Quaternion.Slerp(clean, arm.straight[i] * Quaternion.AngleAxis(bend, arm.axes[i]), weight);
                Track(finger, clean);
            }
            Quaternion sheetPose = Quaternion.LookRotation(sheet.forward, -sheet.up) * Quaternion.Euler(settings.rotation);
            Quaternion beltPose = Quaternion.LookRotation(transform.forward, transform.right * -side);
            Quaternion desired = Quaternion.Slerp(arm.wrist.rotation,
                Quaternion.Slerp(beltPose, sheetPose, raise) * Quaternion.Inverse(arm.basis), weight);
            Vector3 pinch = arm.wrist.rotation * Vector3.forward * .09f + before;
            if (arm.indexTip && arm.thumbTip) pinch = (arm.indexTip.position + arm.thumbTip.position) * .5f;
            Vector3 offset = Quaternion.Inverse(arm.wrist.rotation) * (pinch - before);
            Vector3 target = Vector3.Lerp(before, contact - desired * offset, weight);
            ItemCarryPose.SolveArm(arm.upper, arm.lower, arm.wrist, target,
                transform.right * side * .8f - transform.up * .65f - transform.forward * .05f);
            ItemCarryPose.ShareWristTwist(arm.lower, arm.wrist, desired, .35f);
            Track(arm.upper, upper); Track(arm.lower, lower); Track(arm.wrist, wrist);
            return arm.wrist.position - target;
        }

        void Track(Transform bone, Quaternion clean) => output.Add(new Joint { bone = bone, clean = clean, written = bone.localRotation });
        void Restore()
        {
            foreach (var joint in output)
                if (joint.bone && Mathf.Abs(Quaternion.Dot(joint.bone.localRotation, joint.written)) > .999999f)
                    joint.bone.localRotation = joint.clean;
            output.Clear();
        }

        void CreateSheet()
        {
            plainPaper = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            plainPaper.SetColor("_BaseColor", new Color(.38f, .32f, .24f));
            plainPaper.SetFloat("_Smoothness", .04f);
            printedPaper = new Material(plainPaper);
            if (paper)
            {
                printedPaper.SetTexture("_BaseMap", paper);
                printedPaper.SetColor("_BaseColor", Color.white);
            }
            sheet = new GameObject("Watcher · Field map").transform;
            sheet.SetParent(transform, false);
            AddPanel(sheet, -Panel / 2, Panel / 2, 1f / 3f, 2f / 3f);
            for (int i = 0; i < leaves.Length; i++)
            {
                var leaf = new GameObject(i == 0 ? "Left fold" : "Right fold").transform;
                leaf.SetParent(sheet, false);
                leaf.localPosition = new Vector3((i == 0 ? -.5f : .5f) * Panel, i * .0015f, 0);
                leaves[i] = leaf;
                AddPanel(leaf, i == 0 ? -Panel : 0, i == 0 ? 0 : Panel, i == 0 ? 0 : 2f / 3f, i == 0 ? 1f / 3f : 1);
            }
        }

        void AddPanel(Transform parent, float x0, float x1, float u0, float u1)
        {
            var mesh = new Mesh { name = "Folded paper panel" };
            float z = Height * .5f;
            var nearLeft = new Vector3(x0, 0, -z);
            var nearRight = new Vector3(x1, 0, -z);
            var farRight = new Vector3(x1, 0, z);
            var farLeft = new Vector3(x0, 0, z);
            mesh.vertices = new[] { nearLeft, nearRight, farRight, farLeft, nearLeft, nearRight, farRight, farLeft };
            mesh.uv = new[] {
                new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u1, 1), new Vector2(u0, 1),
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up
            };
            // Keep the drawing on the +Y face, which points back toward the reader when tilted.
            mesh.subMeshCount = 2;
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.SetTriangles(new[] { 4, 5, 6, 4, 6, 7 }, 1);
            mesh.RecalculateNormals();
            meshes.Add(mesh);
            parent.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            parent.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { printedPaper, plainPaper };
        }
    }
}
