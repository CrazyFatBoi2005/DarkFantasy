using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
using UnityEngine;

namespace DarkFantasy.UI
{
    // Only the inventory camera sees this pose; restore before any other camera or gameplay tick.
    public sealed class EquipmentPresentationPose
    {
        private struct SavedPose
        {
            public Transform Transform;
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 Scale;
        }
        private readonly List<SavedPose> saved = new List<SavedPose>(4);
        private readonly HashSet<Transform> savedSet = new HashSet<Transform>();
        private readonly Transform[] visualHierarchy;
        private readonly SavedPose[] frozen;
        private readonly Animator model;
        private readonly WatcherClipAnimation clips;
        private readonly ItemHands hands;
        private readonly HeadYawLook gaze;
        private readonly WatcherFloatingSkull skull;
        private readonly SkeletonBody body;
        private bool applied;
        private bool frozenReady, usedStanding;
        private HeldItem frozenItem;
        private Transform itemHand;
        private Vector3 itemOffset;
        private Quaternion itemRotation;
        public int Revision { get; private set; }
        public bool IsStanding => usedStanding;
        public EquipmentPresentationPose(Transform subject)
        {
            gaze = subject.GetComponentInChildren<HeadYawLook>(true);
            skull = subject.GetComponentInChildren<WatcherFloatingSkull>(true);
            body = subject.GetComponent<SkeletonBody>();
            model = body && body.Model ? body.Model : subject.GetComponentInChildren<Animator>(true);
            clips = subject.GetComponent<WatcherClipAnimation>();
            hands = subject.GetComponent<ItemHands>();
            var root = model ? model.transform : subject;
            var hierarchy = new HashSet<Transform>();
            void Include(Transform value)
            {
                for (var joint = value; joint && joint != subject; joint = joint.parent)
                {
                    hierarchy.Add(joint);
                    if (joint == root) break;
                }
            }
            foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.GetComponentInParent<HeldItem>()) continue;
                Include(skin.transform);
                foreach (var bone in skin.bones) if (bone) Include(bone);
            }
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                if (!renderer.GetComponentInParent<HeldItem>()) Include(renderer.transform);
            if (hierarchy.Count == 0)
                foreach (var bone in root.GetComponentsInChildren<Transform>(true))
                    if (bone != subject && !bone.GetComponent<Camera>() && !bone.GetComponent<Canvas>()
                        && !bone.GetComponentInParent<HeldItem>()) hierarchy.Add(bone);
            var ordered = new List<Transform>();
            foreach (var bone in root.GetComponentsInChildren<Transform>(true)) if (hierarchy.Contains(bone)) ordered.Add(bone);
            visualHierarchy = ordered.ToArray(); frozen = new SavedPose[visualHierarchy.Length];
        }
        private void Save(Transform value)
        {
            if (!savedSet.Add(value)) return;
            saved.Add(Snapshot(value));
        }
        private static SavedPose Snapshot(Transform value) => new SavedPose { Transform = value,
            Position = value.localPosition, Rotation = value.localRotation, Scale = value.localScale };
        private static void Put(SavedPose value)
        {
            if (!value.Transform) return;
            value.Transform.SetLocalPositionAndRotation(value.Position, value.Rotation);
            value.Transform.localScale = value.Scale;
        }
        public void Apply()
        {
            if (applied) return;
            applied = true;
            foreach (var bone in visualHierarchy) if (bone) Save(bone);
            var held = hands ? hands.Held : null;
            var hand = model && hands ? CharacterBones.Resolve(model, hands.UsesLeftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand) : null;
            if (held && hand && (held != frozenItem || hand != itemHand))
            {
                frozenItem = held; itemHand = hand;
                itemOffset = hand.InverseTransformPoint(held.transform.position);
                itemRotation = Quaternion.Inverse(hand.rotation) * held.transform.rotation;
            }
            if (!held) { frozenItem = null; itemHand = null; }
            if (!frozenReady || (!usedStanding && clips && clips.HasStandingPresentation))
            {
                usedStanding = clips && clips.TryApplyStandingPresentation();
                if (!usedStanding && gaze && gaze.TryGetNeutralPresentation(out var head, out var neutral)) head.localRotation = neutral;
                for (int i = 0; i < visualHierarchy.Length; i++) if (visualHierarchy[i]) frozen[i] = Snapshot(visualHierarchy[i]);
                frozenReady = true; Revision++;
            }
            else foreach (var pose in frozen) Put(pose);
            if (skull && skull.SkullRenderer && skull.TryGetLivingPose(out var position, out var rotation))
            {
                var target = skull.SkullRenderer.transform; Save(target);
                target.SetPositionAndRotation(position, rotation);
            }
            if (body && body.World)
                for (int i = 0; i < 3; i++)
                {
                    var part = body.World.Installed(body.BodyId, (SkeletonSlot)i);
                    var socket = body.Socket((SkeletonSlot)i);
                    if (!part || !socket) continue;
                    Save(part.transform); part.transform.SetPositionAndRotation(socket.position, socket.rotation);
                }
            if (held && hand)
            {
                Save(held.transform);
                held.transform.SetPositionAndRotation(hand.TransformPoint(itemOffset), hand.rotation * itemRotation);
            }
        }
        public void Restore()
        {
            for (int i = saved.Count - 1; i >= 0; i--)
                Put(saved[i]);
            saved.Clear(); savedSet.Clear(); applied = false;
        }
    }
}
