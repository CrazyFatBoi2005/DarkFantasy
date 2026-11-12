using System.Collections.Generic;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the death physics as a PARALLEL skeleton, never as components on the model's own
    /// bones. This skeleton ships with the exporter's x100 unit compensation baked into a child
    /// scale, and PhysX on scaled bones is a catastrophe with a paper trail: colliders sized in
    /// bone-local units carry microscopic inertia tensors, joints correct them with enormous
    /// angular impulses, and the first two kills fired the whole corpse through the floor at
    /// 258-289 m/s. Nothing tunes that away — physics does not live on scaled transforms.
    ///
    /// So: <c>Ragdoll_Rig</c>, a scale-1 hierarchy of eleven plain GameObjects mirroring the
    /// bone tree, rigidbodies and metre-sized colliders THERE, and <see cref="PlayerRagdoll"/>
    /// copies the physics pose onto the visual bones world-space every frame after death —
    /// SetPositionAndRotation is scale-agnostic. Inactive until death; costs nothing alive.
    ///
    /// Sizes derive from the measured rig (bone spans, HeadSize, StanceWidth) — this creature is
    /// far from human-proportioned and borrowed ragdoll numbers are wrong by about two.
    /// </summary>
    public static class RagdollBuilder
    {
        public const string RootName = "Ragdoll_Rig";
        private const float TotalMass = 60f;

        private struct Piece
        {
            public HumanBodyBones Slot;
            public HumanBodyBones ChildSlot;   // capsule stretches toward it; None = head/torso
            public HumanBodyBones ParentSlot;  // joint target; None = root
            public float MassShare;
            public float Swing;
            public float Twist;
        }

        private static readonly Piece[] Pieces =
        {
            new() { Slot = HumanBodyBones.Hips, ChildSlot = HumanBodyBones.LastBone, ParentSlot = HumanBodyBones.LastBone, MassShare = 0.20f },
            new() { Slot = HumanBodyBones.Chest, ChildSlot = HumanBodyBones.LastBone, ParentSlot = HumanBodyBones.Hips, MassShare = 0.20f, Swing = 20f, Twist = 20f },
            new() { Slot = HumanBodyBones.Head, ChildSlot = HumanBodyBones.LastBone, ParentSlot = HumanBodyBones.Chest, MassShare = 0.12f, Swing = 30f, Twist = 30f },
            new() { Slot = HumanBodyBones.LeftUpperArm, ChildSlot = HumanBodyBones.LeftLowerArm, ParentSlot = HumanBodyBones.Chest, MassShare = 0.05f, Swing = 60f, Twist = 30f },
            new() { Slot = HumanBodyBones.LeftLowerArm, ChildSlot = HumanBodyBones.LeftHand, ParentSlot = HumanBodyBones.LeftUpperArm, MassShare = 0.04f, Swing = 45f, Twist = 25f },
            new() { Slot = HumanBodyBones.RightUpperArm, ChildSlot = HumanBodyBones.RightLowerArm, ParentSlot = HumanBodyBones.Chest, MassShare = 0.05f, Swing = 60f, Twist = 30f },
            new() { Slot = HumanBodyBones.RightLowerArm, ChildSlot = HumanBodyBones.RightHand, ParentSlot = HumanBodyBones.RightUpperArm, MassShare = 0.04f, Swing = 45f, Twist = 25f },
            new() { Slot = HumanBodyBones.LeftUpperLeg, ChildSlot = HumanBodyBones.LeftLowerLeg, ParentSlot = HumanBodyBones.Hips, MassShare = 0.07f, Swing = 50f, Twist = 20f },
            new() { Slot = HumanBodyBones.LeftLowerLeg, ChildSlot = HumanBodyBones.LeftFoot, ParentSlot = HumanBodyBones.LeftUpperLeg, MassShare = 0.05f, Swing = 45f, Twist = 15f },
            new() { Slot = HumanBodyBones.RightUpperLeg, ChildSlot = HumanBodyBones.RightLowerLeg, ParentSlot = HumanBodyBones.Hips, MassShare = 0.07f, Swing = 50f, Twist = 20f },
            new() { Slot = HumanBodyBones.RightLowerLeg, ChildSlot = HumanBodyBones.RightFoot, ParentSlot = HumanBodyBones.RightUpperLeg, MassShare = 0.05f, Swing = 45f, Twist = 15f },
        };

        public static void Build(GameObject player, Animator animator, RigMetrics metrics)
        {
            // Rebuilt from scratch every possess: the physics rig mirrors the CURRENT bind pose
            // and there is nothing hand-tuned on it worth keeping.
            Transform old = player.transform.Find(RootName);
            if (old != null)
            {
                Undo.DestroyObjectImmediate(old.gameObject);
            }

            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (animator.GetBoneTransform(HumanBodyBones.Hips) == null || head == null)
            {
                Debug.LogWarning("Ragdoll: no Hips or Head bone; skipped.");
                return;
            }

            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Labs/Apply Imported Humanoid Body");
            root.transform.SetParent(player.transform, false);

            var physBySlot = new Dictionary<HumanBodyBones, Rigidbody>();
            var physics = new List<Rigidbody>();
            var visuals = new List<Transform>();

            foreach (Piece piece in Pieces)
            {
                Transform bone = piece.Slot == HumanBodyBones.Chest
                    ? ProceduralBenchSetup.FindBone(animator, HumanBodyBones.Chest)
                    : animator.GetBoneTransform(piece.Slot);
                if (bone == null)
                {
                    continue;
                }

                Transform parent = piece.ParentSlot != HumanBodyBones.LastBone
                                   && physBySlot.TryGetValue(piece.ParentSlot, out Rigidbody parentBody)
                    ? parentBody.transform
                    : root.transform;

                var piecePhysics = new GameObject("Phys_" + bone.name);
                piecePhysics.transform.SetParent(parent, false);
                piecePhysics.transform.SetPositionAndRotation(bone.position, bone.rotation);

                var body = piecePhysics.AddComponent<Rigidbody>();
                body.mass = TotalMass * piece.MassShare;
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;

                AddCollider(piecePhysics, piece, animator, bone, metrics);

                if (parent != root.transform)
                {
                    var joint = piecePhysics.AddComponent<CharacterJoint>();
                    joint.connectedBody = parent.GetComponent<Rigidbody>();
                    joint.enablePreprocessing = false;
                    var low = joint.lowTwistLimit; low.limit = -piece.Twist; joint.lowTwistLimit = low;
                    var high = joint.highTwistLimit; high.limit = piece.Twist; joint.highTwistLimit = high;
                    var s1 = joint.swing1Limit; s1.limit = piece.Swing; joint.swing1Limit = s1;
                    var s2 = joint.swing2Limit; s2.limit = piece.Swing; joint.swing2Limit = s2;
                }

                physBySlot[piece.Slot] = body;
                physics.Add(body);
                visuals.Add(bone);
            }

            root.SetActive(false);

            var ragdoll = player.GetComponent<PlayerRagdoll>();
            if (ragdoll == null)
            {
                ragdoll = Undo.AddComponent<PlayerRagdoll>(player);
            }

            var so = new SerializedObject(ragdoll);
            WriteList(so, "physicsBones", physics);
            SerializedProperty visualList = so.FindProperty("visualBones");
            visualList.arraySize = visuals.Count;
            for (int i = 0; i < visuals.Count; i++)
            {
                visualList.GetArrayElementAtIndex(i).objectReferenceValue = visuals[i];
            }

            so.FindProperty("physicsRoot").objectReferenceValue = root;
            so.FindProperty("mover").objectReferenceValue = player.GetComponent<PlayerBodyMover>();
            so.FindProperty("rig").objectReferenceValue = player.GetComponent<ProceduralRig>();
            so.FindProperty("capsule").objectReferenceValue = player.GetComponent<CharacterController>();
            so.FindProperty("head").objectReferenceValue = head;
            Camera camera = player.GetComponentInChildren<Camera>(true);
            so.FindProperty("eyeCamera").objectReferenceValue = camera;
            so.FindProperty("eye").objectReferenceValue =
                camera != null ? camera.GetComponent<PlayerHeadCamera>() : null;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddCollider(
            GameObject host, Piece piece, Animator animator, Transform bone, RigMetrics metrics)
        {
            if (piece.Slot == HumanBodyBones.Head)
            {
                var skull = host.AddComponent<SphereCollider>();
                skull.radius = metrics.HeadSize * 0.45f;
                skull.center = Vector3.up * (metrics.HeadSize * 0.45f);
                return;
            }

            if (piece.ChildSlot == HumanBodyBones.LastBone)
            {
                // Torso block. Metres directly — the physics rig is scale 1 by construction.
                var box = host.AddComponent<BoxCollider>();
                box.size = new Vector3(
                    metrics.StanceWidth * 0.95f, metrics.Scaled(0.2f), metrics.StanceWidth * 0.55f);
                return;
            }

            Transform child = animator.GetBoneTransform(piece.ChildSlot);
            var capsule = host.AddComponent<CapsuleCollider>();
            if (child == null)
            {
                capsule.radius = 0.05f;
                capsule.height = 0.2f;
                return;
            }

            // World-space segment, expressed in the piece's own unscaled frame.
            Vector3 toChild = host.transform.InverseTransformPoint(child.position);
            float length = Mathf.Max(toChild.magnitude, 0.05f);
            capsule.center = toChild * 0.5f;
            capsule.height = length;
            capsule.radius = Mathf.Max(length * 0.22f, 0.03f);
            float x = Mathf.Abs(toChild.x), y = Mathf.Abs(toChild.y), z = Mathf.Abs(toChild.z);
            capsule.direction = x > y && x > z ? 0 : y > z ? 1 : 2;
        }

        private static void WriteList(SerializedObject so, string field, List<Rigidbody> items)
        {
            SerializedProperty list = so.FindProperty(field);
            list.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }
    }
}
