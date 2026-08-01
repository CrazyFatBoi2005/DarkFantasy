using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the procedural locomotion test bench in the open scene.
    ///
    /// Idempotent, like everything under Dark Fantasy/*: run it again and it updates the existing
    /// bench rather than adding a second one, so re-running after a failure or after a code change
    /// is the expected way to use it.
    ///
    /// Every size here is measured off the rig at build time — capsule height, capsule radius, the
    /// child's local offset — because this character is not human-proportioned and any number typed
    /// in from a human is wrong by roughly a factor of two. See design/12.
    /// </summary>
    public static class ProceduralBenchSetup
    {
        private const string BenchName = "ProceduralBench";
        private const string ModelPath = "Assets/Game/Art/Models/zombie-rigged.fbx";

        /// <summary>Lane the bench is parked on. Long, flat and empty, so the first thing anyone
        /// tries is a straight walk rather than an obstacle.</summary>
        private const string SpawnLane = "Sprint_Runway";

        [MenuItem("Dark Fantasy/Build Procedural Bench")]
        public static void Build()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null)
            {
                Debug.LogError($"Procedural bench: model not found at {ModelPath}.");
                return;
            }

            GameObject bench = GameObject.Find(BenchName);
            if (bench == null)
            {
                bench = new GameObject(BenchName);
                Undo.RegisterCreatedObjectUndo(bench, "Build Procedural Bench");
            }

            // Rebuild the rig child from scratch. Cheaper than reconciling a stale hierarchy, and
            // it guarantees the bone references below point into the instance actually in the scene.
            //
            // The old child's local placement is kept and re-applied to the fresh instance: the
            // tester nudged the model inside the bench by eye until it stood level, and a rebuild
            // that silently snaps it back to the derived RootToSole would throw that work away.
            Vector3? handPlacedPosition = null;
            Quaternion? handPlacedRotation = null;
            Transform stale = bench.transform.childCount > 0 ? bench.transform.GetChild(0) : null;
            if (stale != null)
            {
                handPlacedPosition = stale.localPosition;
                handPlacedRotation = stale.localRotation;
            }

            while (stale != null)
            {
                Undo.DestroyObjectImmediate(stale.gameObject);
                stale = bench.transform.childCount > 0 ? bench.transform.GetChild(0) : null;
            }

            var rig = (GameObject)PrefabUtility.InstantiatePrefab(model);
            Undo.RegisterCreatedObjectUndo(rig, "Build Procedural Bench");
            rig.transform.SetParent(bench.transform, false);
            rig.transform.localPosition = Vector3.zero;
            rig.transform.localRotation = Quaternion.identity;

            var animator = rig.GetComponent<Animator>();
            var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (animator == null || skin == null)
            {
                Debug.LogError("Procedural bench: the model instance has no Animator or no SkinnedMeshRenderer.");
                return;
            }

            // Measured before anything is placed. RootToSole and Height are both differences within
            // the model, so they do not depend on where the object currently sits.
            RigMetrics metrics = RigMetrics.Measure(animator, skin);
            if (!metrics.IsValid)
            {
                Debug.LogError("Procedural bench: RigMetrics came back invalid. Is Read/Write enabled on the model?");
                return;
            }

            var controller = bench.GetComponent<CharacterController>();
            if (controller == null)
            {
                controller = Undo.AddComponent<CharacterController>(bench);
            }

            Undo.RecordObject(controller, "Build Procedural Bench");
            controller.height = metrics.Height;
            // Same rule as PlayerZombieSetup: the skull is the widest part of this creature, and
            // a capsule that does not cover it lets heads pass through walls and other bodies.
            controller.radius = Mathf.Max(metrics.StanceWidth * 0.5f, metrics.HeadSize * 0.5f);

            // Capped like PlayerZombieSetup and for the same reason: the controller rests
            // hovering about one skin width off the floor, and past ~0.06 m of hover the
            // planner's surface-drift grace reads every frame as "the body left the ground" and
            // Resets the gait per frame — feet glued to a gliding body.
            controller.skinWidth = Mathf.Min(controller.radius * 0.1f, 0.02f);
            // Puts the capsule's contact plane on the bench object's own origin, which is the frame
            // CapsuleGround.Point reports and therefore the frame the whole rig reasons in.
            controller.center = new Vector3(0f, metrics.Height * 0.5f - controller.skinWidth, 0f);
            controller.stepOffset = Mathf.Min(controller.stepOffset, metrics.Scaled(0.35f));

            // The model's pivot sits at the waist on this rig — RootToSole is 0.9264 m — so parking
            // the child at local zero would bury the mesh by exactly that. The derived value is the
            // default; a hand-placed offset from a previous build wins over it, because the tester
            // levels the model by eye and a rebuild must not undo that.
            rig.transform.localPosition = handPlacedPosition ?? new Vector3(0f, metrics.RootToSole, 0f);
            rig.transform.localRotation = handPlacedRotation ?? Quaternion.identity;

            var mover = bench.GetComponent<DebugMover>();
            if (mover == null)
            {
                mover = Undo.AddComponent<DebugMover>(bench);
            }

            var moverSo = new SerializedObject(mover);
            SetRef(moverSo, "rigAnimator", animator);
            SetRef(moverSo, "rigSkin", skin);
            moverSo.ApplyModifiedPropertiesWithoutUndo();

            var procedural = bench.GetComponent<ProceduralRig>();
            if (procedural == null)
            {
                procedural = Undo.AddComponent<ProceduralRig>(bench);
            }

            var rigSo = new SerializedObject(procedural);
            SetRef(rigSo, "animator", animator);
            SetRef(rigSo, "skin", skin);
            SetRef(rigSo, "sourceBehaviour", mover);

            SerializedProperty mask = rigSo.FindProperty("groundMask");
            if (mask != null)
            {
                mask.intValue = ~0;
            }

            WriteSprings(rigSo, animator);
            rigSo.ApplyModifiedPropertiesWithoutUndo();

            Undo.RecordObject(bench.transform, "Build Procedural Bench");
            bench.transform.position = SpawnPoint(metrics, controller.skinWidth);
            bench.transform.rotation = Quaternion.identity;

            EditorUtility.SetDirty(bench);
            EditorSceneManagerBridge.MarkActiveSceneDirty();
            Selection.activeGameObject = bench;

            Debug.Log(
                $"Procedural bench ready at {bench.transform.position:F2}.\n" +
                $"  capsule  height {controller.height:F3}  radius {controller.radius:F3}  " +
                $"skin {controller.skinWidth:F3}  centre {controller.center:F3}\n" +
                $"  rig child local Y {metrics.RootToSole:F4} (the pivot sits at the waist)\n" +
                $"  metrics  LegLength {metrics.LegLength:F4}  LegChain {metrics.LegChain:F4}  " +
                $"ReachLimit {metrics.ReachLimit:F4}  AnkleHeight {metrics.AnkleHeight:F4}\n" +
                "  springs left with a zero lever on purpose: SpringChain.DeriveLever measures one " +
                "off the bone and logs it on the first play. Read it there and type it in if you " +
                "want it pinned.",
                bench);
        }

        /// <summary>
        /// Four springs. The head is deliberately the softest of them: it is 38% of this character's
        /// height, so its lag is the most visible thing the system produces.
        ///
        /// SwingLever is left at zero. SpringChain.DeriveLever then measures a 45-degree split off
        /// the bone itself, which is the one angle that does not silently prefer the walk's
        /// horizontal response over the jump's vertical one — and it logs what it measured, in the
        /// bone's own local frame, so the value can be pinned later from evidence rather than guessed
        /// here against a bone-axis convention nothing on this rig has recorded.
        /// </summary>
        /// <summary>
        /// Adds table rows whose bone is not yet in the springs array, touching nothing that
        /// exists — hand-tuned entries survive, newly designed ones arrive. This is how a scene
        /// picks up a NEW spring (the acceleration-deaf head, a future tail) without a rebuild:
        /// re-run Possess, the merge fills the gap.
        /// </summary>
        internal static void MergeMissingSprings(SerializedObject rigSo, Animator animator)
        {
            SerializedProperty springs = rigSo.FindProperty("springs");
            if (springs == null)
            {
                return;
            }

            foreach (var row in SpringTable())
            {
                Transform bone = FindBone(animator, row.bone);
                if (bone == null)
                {
                    continue;
                }

                bool present = false;
                for (int i = 0; i < springs.arraySize; i++)
                {
                    var existing = springs.GetArrayElementAtIndex(i)
                        .FindPropertyRelative("Bone").objectReferenceValue as Transform;
                    if (existing != null && existing.name == bone.name)
                    {
                        present = true;
                        break;
                    }
                }

                if (present)
                {
                    continue;
                }

                int index = springs.arraySize;
                springs.arraySize++;
                WriteSpringRow(springs.GetArrayElementAtIndex(index), bone, row);
                Debug.Log($"[DarkFantasy] Spring merge: added '{bone.name}' from the builder table.");
            }
        }

        internal static void WriteSprings(SerializedObject rigSo, Animator animator)
        {
            SerializedProperty springs = rigSo.FindProperty("springs");
            if (springs == null)
            {
                return;
            }

            // Damping sits at ~0.9 of critical (2*sqrt(stiffness)) on every spring. The first
            // table shipped visibly underdamped — arm 14 against a critical of 19 — and each
            // footfall's impulse rang on for two or three cycles: the eighth play test's
            // "туловище, голова и руки дергаются". 0.9 keeps one soft organic overshoot and no
            // visible ring; exactly 1.0 reads sterile.
            //
            // The gait columns are the walking pump (see SpringChain.BoneSpring.GaitSwingDegrees):
            // without them a fresh build walks with a dead upper body until someone types the
            // numbers back in by hand. Arms oppose each other (offset 0 / 0.5) once per stride;
            // the head nods gently on every footfall (frequency 2); the chest counter-sways
            // against the arms.
            //
            // The Head row is deliberately DEAF to acceleration: perAccel 0 means jumps,
            // landings and turns do not nod the skull — the sixteenth play test ruled the head
            // belongs to the player's camera (HeadYawLook), full stop. What survives is a small
            // walking nod from the gait pump, so the skull is not embalmed while the body walks.
            var table = SpringTable();
            springs.arraySize = table.Length;
            for (int i = 0; i < table.Length; i++)
            {
                Transform bone = FindBone(animator, table[i].bone);
                if (bone == null)
                {
                    Debug.LogWarning($"Procedural bench: no {table[i].bone} on this rig, spring {i} left empty.");
                }

                WriteSpringRow(springs.GetArrayElementAtIndex(i), bone, table[i]);
            }
        }

        private static (HumanBodyBones bone, float stiffness, float damping, float perAccel,
            float maxDeg, float gaitDeg, float gaitOffset, float gaitFreq)[] SpringTable()
        {
            return new[]
            {
                (HumanBodyBones.LeftUpperArm, 90f, 17f, 1.6f, 45f, 11f, 0f, 1f),
                (HumanBodyBones.RightUpperArm, 90f, 17f, 1.6f, 45f, 11f, 0.5f, 1f),
                (HumanBodyBones.Head, 55f, 8f, 0f, 12f, 2f, 0.25f, 2f),
                (HumanBodyBones.Chest, 120f, 20f, 0.8f, 12f, 3.5f, 0.25f, 1f),
            };
        }

        private static void WriteSpringRow(
            SerializedProperty entry, Transform bone,
            (HumanBodyBones bone, float stiffness, float damping, float perAccel, float maxDeg,
                float gaitDeg, float gaitOffset, float gaitFreq) row)
        {
            SetProp(entry, "Bone", p => p.objectReferenceValue = bone);
            SetProp(entry, "Stiffness", p => p.floatValue = row.stiffness);
            SetProp(entry, "Damping", p => p.floatValue = row.damping);
            SetProp(entry, "DegreesPerAcceleration", p => p.floatValue = row.perAccel);
            SetProp(entry, "MaxDegrees", p => p.floatValue = row.maxDeg);
            SetProp(entry, "SwingAxis", p => p.vector3Value = Vector3.right);
            SetProp(entry, "SwingLever", p => p.vector3Value = Vector3.zero);
            SetProp(entry, "GaitSwingDegrees", p => p.floatValue = row.gaitDeg);
            SetProp(entry, "GaitPhaseOffset", p => p.floatValue = row.gaitOffset);
            SetProp(entry, "GaitFrequency", p => p.floatValue = row.gaitFreq);
            SetProp(entry, "RestOffsetDegrees", p => p.floatValue = 0f);

            // The jump pose (design/23): rising presses the arms to the torso, falling reaches
            // them toward the head. Signed for THIS rig's axes, where positive swings
            // down-and-in on both shoulders. Raise magnitudes differ because the rest poses
            // do: the left hangs at +75 and needs the longer road up. The chest gets a small
            // pair too — vertical acceleration no longer drives any spring (see
            // AirPose.SpringDrive), so this is what keeps a touchdown nodding the torso.
            float press, raise;
            switch (row.bone)
            {
                case HumanBodyBones.LeftUpperArm: press = 15f; raise = -130f; break;
                case HumanBodyBones.RightUpperArm: press = 50f; raise = -55f; break;
                case HumanBodyBones.Chest: press = 6f; raise = -6f; break;
                default: press = 0f; raise = 0f; break;
            }

            SetProp(entry, "AirbornePressDegrees", p => p.floatValue = press);
            SetProp(entry, "AirborneRaiseDegrees", p => p.floatValue = raise);
        }

        /// <summary>
        /// Humanoid slot first, then the bone's own name.
        ///
        /// The fallback is not paranoia: this rig's avatar maps 18 of its 19 bones and the one it
        /// misses is <c>Chest</c>, so <c>GetBoneTransform(HumanBodyBones.Chest)</c> returns null
        /// while the transform sits right there in the hierarchy. A spring only needs a Transform,
        /// not a humanoid slot, so there is no reason for the mapping gap to cost it its bone.
        ///
        /// Mapping Chest in the Avatar Configure window is still worth doing separately — Mixamo
        /// drives Spine/Spine1/Spine2 and with no Chest the whole torso rotation collapses into
        /// Spine on every retargeted clip.
        /// </summary>
        internal static Transform FindBone(Animator animator, HumanBodyBones slot)
        {
            Transform mapped = animator.GetBoneTransform(slot);
            if (mapped != null)
            {
                return mapped;
            }

            string wanted = slot.ToString();
            foreach (Transform t in animator.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == wanted)
                {
                    return t;
                }
            }

            return null;
        }

        /// <summary>
        /// Top of the sprint runway if the movement testbed is in the scene, otherwise just above
        /// the origin. Parked a little in from the lane's end so the first thing the tester does is
        /// walk in a straight line, not fall off something.
        ///
        /// The capsule's contact plane is the bench object's own origin, so the spawn sits on the
        /// lane's surface plus the skin width — not plus an ankle height, which would drop the
        /// character on frame one and fire a landing impulse before anyone had pressed a key.
        /// </summary>
        private static Vector3 SpawnPoint(RigMetrics metrics, float skinWidth)
        {
            GameObject lane = GameObject.Find(SpawnLane);
            if (lane == null)
            {
                return new Vector3(0f, metrics.Height, 0f);
            }

            Collider collider = lane.GetComponent<Collider>();
            Bounds bounds = collider != null
                ? collider.bounds
                : new Bounds(lane.transform.position, Vector3.one);

            return new Vector3(
                bounds.center.x,
                bounds.max.y + skinWidth,
                bounds.min.z + metrics.Height);
        }

        private static void SetRef(SerializedObject so, string path, Object value)
        {
            SerializedProperty p = so.FindProperty(path);
            if (p != null)
            {
                p.objectReferenceValue = value;
            }
            else
            {
                Debug.LogWarning($"Procedural bench: no serialized field '{path}' on {so.targetObject.GetType().Name}.");
            }
        }

        private static void SetProp(SerializedProperty parent, string name, System.Action<SerializedProperty> set)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p != null)
            {
                set(p);
            }
        }
    }

    /// <summary>Keeps the UnityEditor.SceneManagement using out of the file above, which already
    /// carries both UnityEditor and UnityEngine and would otherwise need a qualified call.</summary>
    internal static class EditorSceneManagerBridge
    {
        public static void MarkActiveSceneDirty()
        {
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }
    }
}
