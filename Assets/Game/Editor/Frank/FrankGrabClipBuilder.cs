using System.Linq;
using DarkFantasy.Frank;
using DarkFantasy.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DarkFantasy.EditorTools
{
    public static class FrankGrabClipBuilder
    {
        internal const string PosePath = "Assets/Game/Art/Frank/FrankStrikePoses.asset";

        // Positions are offsets from the grounded idle in metres. Positive roll puts weight on the left leg.
        private readonly struct Key
        {
            public readonly float Step, Lift, Hips, Sink, Roll, Turn, Lean, Reach, Strike;
            public Key(float step, float lift, float hips, float sink, float roll, float turn, float lean, float reach, float strike)
            {
                Step = step; Lift = lift; Hips = hips; Sink = sink; Roll = roll;
                Turn = turn; Lean = lean; Reach = reach; Strike = strike;
            }
        }

        private static readonly Key[] Keys =
        {
            // Anticipation, anticipation, snap.
            new Key(0, 0, -.025f, .035f, .02f, 10, -5, 0, 0),
            new Key(0, 0, -.035f, .055f, .03f, 17, -8, .16f, 0),
            new Key(0, 0, .04f, .05f, .02f, -6, 9, 1, 0),
            // Turn and step back with the right foot. The left foot remains the pivot.
            new Key(-.15f, .085f, -.025f, .045f, .085f, 15, 3, 1, .25f),
            new Key(-.32f, 0, -.105f, .085f, .075f, 25, -5, 1, .78f),
            new Key(-.32f, 0, -.115f, .092f, .045f, 29, -6, 1, 1),
            new Key(-.06f, .10f, .035f, .085f, .055f, 11, 7, 1, .80f),
            // The right foot lands as the punch makes contact. The next pose carries it through.
            new Key(.25f, 0, .115f, .07f, -.035f, -24, 17, 1, 2),
            new Key(.25f, 0, .185f, .095f, -.05f, -28, 24, .65f, 2.25f),
            new Key(.25f, 0, .17f, .075f, -.035f, -25, 19, .40f, 2),
            new Key(.25f, 0, .12f, .055f, -.02f, -21, 12, .20f, 1.70f),
            new Key(.25f, 0, .08f, .05f, .015f, -13, 7, .10f, 1.40f),
            new Key(.12f, .065f, .045f, .045f, .06f, -7, 4, 0, .55f),
            new Key(0, 0, .02f, .025f, .03f, -3, 2, 0, .18f),
            new Key(0, 0, .01f, .018f, .018f, -2, 1, 0, 0),
            new Key(0, 0, 0, .006f, 0, 0, 0, 0, 0),
            new Key(0, 0, 0, 0, 0, 0, 0, 0, 0),
        };

        [MenuItem("Dark Fantasy/Frank/Bake Grab Poses")]
        public static void Bake()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var graph = PlayableGraph.Create("Frank planted strike bake");
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FrankCharacterBuilder.PrefabPath);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var animator = instance.GetComponentInChildren<Animator>();
                var root = animator.transform;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var idle = AssetDatabase.LoadAllAssetsAtPath(FrankCharacterBuilder.IdleClipPath)
                    .OfType<AnimationClip>().First(clip => !clip.name.StartsWith("__preview__"));
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "Grounded idle", animator);
                var motion = AnimationClipPlayable.Create(graph, idle);
                motion.SetSpeed(0d);
                motion.SetTime(idle.length * .20f);
                output.SetSourcePlayable(motion);
                Transform Bone(HumanBodyBones id) => animator.GetBoneTransform(id);
                var hips = Bone(HumanBodyBones.Hips);
                var leftSupport = Bone(HumanBodyBones.LeftFoot);
                var rightSupport = Bone(HumanBodyBones.RightFoot);
                // The retargeted idle crosses Frank's boot tracks. Read the support geometry from his own rig first.
                Vector3 leftFoot = leftSupport.position, rightFoot = rightSupport.position, centre = hips.position;
                Quaternion leftBoot = leftSupport.rotation, rightBoot = rightSupport.rotation;
                graph.Evaluate(0f);
                var spine = Bone(HumanBodyBones.Spine);
                var torso = Bone(HumanBodyBones.Chest);
                var neck = Bone(HumanBodyBones.Neck);
                var leftLeg = new Limb(Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.LeftFoot));
                var rightLeg = new Limb(Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.RightFoot));
                var left = new Limb(Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.LeftLowerArm), Bone(HumanBodyBones.LeftHand));
                var right = new Limb(Bone(HumanBodyBones.RightUpperArm), Bone(HumanBodyBones.RightLowerArm), Bone(HumanBodyBones.RightHand));
                var bones = new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest,
                    HumanBodyBones.Neck, HumanBodyBones.Head,
                    HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
                    HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                    HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
                    HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot }
                    .Where(id => Bone(id)).ToArray();
                var joints = bones.Select(Bone).ToArray();
                var rotations = new Quaternion[joints.Length * Keys.Length];
                var hipPositions = new Vector3[Keys.Length];
                Vector3 forward = root.forward;
                Vector3 side = Vector3.ProjectOnPlane(right.Upper.position - left.Upper.position, Vector3.up).normalized;
                // The imported arm names are mirrored in this rig. Use their actual side for the shoulder turn.
                Vector3 turnAxis = Vector3.Cross(forward, side).normalized;
                Vector3 pitchAxis = root.right;
                Vector3 restPalm = left.Upper.position - side * .12f + forward * .055f - Vector3.up * .50f;
                Vector3 restFist = right.Upper.position + side * .12f + forward * .055f - Vector3.up * .50f;
                Vector3 shoulderContact = left.Upper.position + forward * (.76f * left.Length) - Vector3.up * (.37f * left.Length);

                for (int i = 0; i < Keys.Length; i++)
                {
                    graph.Evaluate(0f);
                    Key key = Keys[i];
                    hips.position = centre + forward * key.Hips - Vector3.up * (.72f * key.Sink) - side * key.Roll;
                    hips.rotation = Quaternion.AngleAxis(key.Turn * .37f, turnAxis) * hips.rotation;
                    Turn(spine, turnAxis, key.Turn * .43f);
                    Turn(torso, turnAxis, key.Turn * .20f);
                    Turn(spine, pitchAxis, key.Lean * .68f);
                    Turn(torso, pitchAxis, key.Lean * .32f);
                    Turn(neck, turnAxis, -key.Turn * .53f);
                    Turn(neck, pitchAxis, -key.Lean * .36f);

                    Vector3 footTarget = rightFoot + forward * key.Step + Vector3.up * key.Lift;
                    hips.position -= Vector3.up * Mathf.Max(leftLeg.HeightBeyondReach(leftFoot), rightLeg.HeightBeyondReach(footTarget));
                    leftLeg.Plant(leftFoot, forward, leftBoot);
                    rightLeg.Plant(footTarget, forward, Quaternion.AngleAxis(-key.Lift * 105f, pitchAxis) * rightBoot);

                    Vector3 palm = shoulderContact + Vector3.up * (i >= 3 ? .055f : 0f);
                    left.Place(Vector3.Lerp(restPalm, palm, key.Reach), -side - Vector3.up);
                    Vector3 cock = right.Upper.position + side * .19f - forward * .11f - Vector3.up * .12f;
                    Vector3 through = shoulderContact + side * .12f + forward * .14f + Vector3.up * .27f;
                    Vector3 fist = key.Strike <= 1f ? Vector3.Lerp(restFist, cock, key.Strike)
                        : Vector3.Lerp(cock, through, Mathf.InverseLerp(1f, 2f, key.Strike)) + forward * Mathf.Max(0f, key.Strike - 2f) * .19f;
                    right.Place(fist, side - Vector3.up);

                    hipPositions[i] = hips.localPosition;
                    for (int joint = 0; joint < joints.Length; joint++) rotations[i * joints.Length + joint] = joints[joint].localRotation;
                }

                var poses = AssetDatabase.LoadAssetAtPath<FrankStrikePoses>(PosePath);
                if (!poses)
                {
                    poses = ScriptableObject.CreateInstance<FrankStrikePoses>();
                    AssetDatabase.CreateAsset(poses, PosePath);
                }
                poses.SetFrames(bones, hipPositions, rotations);
                EditorUtility.SetDirty(poses);
                AssetDatabase.SaveAssetIfDirty(poses);
                FrankPresentationSetup.Bind();
                Debug.Log("[DarkFantasy] Baked two anticipation frames, a snap grip, right-foot backstep and forward punch at 8 fps.");
            }
            finally
            {
                graph.Destroy();
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void Turn(Transform bone, Vector3 axis, float angle)
        {
            if (bone) bone.rotation = Quaternion.AngleAxis(angle, axis) * bone.rotation;
        }

        private readonly struct Limb
        {
            public readonly Transform Upper, Lower, Tip;
            public readonly float Length;
            public Limb(Transform upper, Transform lower, Transform tip)
            {
                Upper = upper; Lower = lower; Tip = tip;
                Length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, tip.position);
            }

            public void Place(Vector3 point, Vector3 pole) => ItemCarryPose.SolveArm(Upper, Lower, Tip, point, pole);

            public float HeightBeyondReach(Vector3 point)
            {
                Vector3 delta = Upper.position - point;
                float horizontal = Vector3.ProjectOnPlane(delta, Vector3.up).sqrMagnitude;
                float reach = Length - .006f;
                return Mathf.Max(0f, delta.y - Mathf.Sqrt(Mathf.Max(0f, reach * reach - horizontal)));
            }

            public void Plant(Vector3 point, Vector3 pole, Quaternion rotation)
            {
                Place(point, pole);
                Tip.rotation = rotation;
            }
        }
    }
}
