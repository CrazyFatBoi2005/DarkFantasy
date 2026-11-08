using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Skeleton
{
    [DefaultExecutionOrder(300)]
    public sealed class SkeletonPartView : MonoBehaviour
    {
        [Header("Bounded detached physics")]
        [SerializeField, Min(0f)] private float linearDamping = 1.5f;
        [SerializeField, Min(0f)] private float angularDamping = 2f;
        [SerializeField, Min(.1f)] private float maximumSpeed = 6f;
        [SerializeField, Min(.1f)] private float separationSpeed = 1f;
        private readonly List<(Collider part, Collider body)> ignoredBodyShapes = new List<(Collider, Collider)>();
        private SkeletonArmRagdoll arm;
        private SkeletonWorld world;
        private SkeletonBody original;
        private Renderer source;
        private GameObject appearance;
        private SkinnedMeshRenderer skin;
        private Transform[] sourceBones;
        private bool initialized, applied;
        private Vector3 safePosition;
        private Collider shape;
        private readonly List<Transform> attachments = new List<Transform>();
        private readonly List<Transform> attachmentParents = new List<Transform>();
        private readonly List<Vector3> attachmentPositions = new List<Vector3>();
        private readonly List<Quaternion> attachmentRotations = new List<Quaternion>();
        private readonly List<Vector3> attachmentScales = new List<Vector3>();
        public ulong Id { get; private set; }
        public ulong Target { get; private set; }
        public uint Revision { get; private set; }
        public SkeletonSlot Slot { get; private set; }
        public PartLocation Location { get; private set; }
        public Rigidbody PhysicsBody { get; private set; }
        public void Initialize(SkeletonWorld coordinator, SkeletonBody owner, ulong id, SkeletonSlot slot, Renderer visual)
        {
            world = coordinator; original = owner; Id = id; Slot = slot; source = visual;
            transform.SetPositionAndRotation(owner.Socket(slot).position, owner.Socket(slot).rotation);
            safePosition = owner.transform.position;
            PhysicsBody = gameObject.AddComponent<Rigidbody>(); PhysicsBody.isKinematic = true;
            PhysicsBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            PhysicsBody.interpolation = RigidbodyInterpolation.Interpolate;
            PhysicsBody.linearDamping = linearDamping; PhysicsBody.angularDamping = angularDamping;
            PhysicsBody.maxLinearVelocity = maximumSpeed; PhysicsBody.maxAngularVelocity = maximumSpeed;
            PhysicsBody.maxDepenetrationVelocity = separationSpeed;
            if (slot == SkeletonSlot.Skull)
            {
                var collider = gameObject.AddComponent<SphereCollider>(); collider.radius = .16f; shape = collider;
            }
            else shape = gameObject.AddComponent<CapsuleCollider>();
            shape.enabled = false;
            if (source)
            {
                if (source is SkinnedMeshRenderer sourceSkin)
                {
                    appearance = new GameObject("Arm appearance"); appearance.transform.SetParent(transform, false);
                    skin = appearance.AddComponent<SkinnedMeshRenderer>();
                    skin.sharedMesh = sourceSkin.sharedMesh; skin.sharedMaterials = sourceSkin.sharedMaterials;
                    sourceBones = sourceSkin.bones; skin.bones = sourceBones; skin.rootBone = sourceSkin.rootBone;
                    skin.updateWhenOffscreen = true;
                    arm = gameObject.AddComponent<SkeletonArmRagdoll>();
                }
                else
                {
                    appearance = Instantiate(source.gameObject, transform);
                    foreach (var socket in appearance.GetComponentsInChildren<DarkFantasy.Wardrobe.WardrobeSocket>(true)) Destroy(socket.gameObject);
                    foreach (var t in appearance.GetComponentsInChildren<Transform>(true))
                        if (t.name.StartsWith("ToothSockets_")) Destroy(t.gameObject);
                    foreach (var behaviour in appearance.GetComponentsInChildren<MonoBehaviour>()) Destroy(behaviour);
                    foreach (var colliderInClone in appearance.GetComponentsInChildren<Collider>()) Destroy(colliderInClone);
                    foreach (var t in appearance.GetComponentsInChildren<Transform>()) t.gameObject.layer = 0;
                }
                source.enabled = false;
                // Jaw meshes are part of the skull, while sockets retain their original equipment identities.
                if (!(source is SkinnedMeshRenderer))
                    foreach (var renderer in source.GetComponentsInChildren<Renderer>())
                        if (renderer == source || renderer.name == "Watcher_Jaw") renderer.enabled = false;
            }
            initialized = true;
        }
        public void Apply(SkeletonPartSnapshot value, bool authority)
        {
            bool transition = !applied || value.Revision != Revision;
            if (transition && initialized)
            {
                if (value.Location != PartLocation.Installed && (!applied || Location == PartLocation.Installed))
                {
                    // A late joiner may first see a part on the floor: bake before applying its world pose.
                    if (!applied) { Location = PartLocation.Installed; Target = original.BodyId; applied = true; BindSkin(original); }
                    Freeze();
                }
                bool separating = Location == PartLocation.Installed;
                var previousBody = world.Body(Target);
                Location = value.Location; Target = value.Target; Revision = value.Revision;
                if (Location == PartLocation.Installed) BindSkin(world.Body(Target));
                PhysicsBody.isKinematic = !authority || Location != PartLocation.World;
                if (!PhysicsBody.isKinematic)
                {
                    Vector3 direction = previousBody ? Vector3.ProjectOnPlane(transform.position - previousBody.transform.position, Vector3.up) : Vector3.zero;
                    if (direction.sqrMagnitude < .01f && previousBody) direction = previousBody.transform.forward;
                    PhysicsBody.linearVelocity = separating ? direction.normalized * separationSpeed : Vector3.zero;
                    PhysicsBody.angularVelocity = Vector3.zero;
                }
                shape.enabled = Location == PartLocation.World;
                if (arm && arm.Ready)
                    arm.SetState(authority && Location == PartLocation.World, Location == PartLocation.World,
                        PhysicsBody.isKinematic ? Vector3.zero : PhysicsBody.linearVelocity);
                RestoreCollisions();
                if (authority && Location == PartLocation.World && previousBody)
                    foreach (var collider in previousBody.GetComponentsInChildren<Collider>(true))
                    {
                        if (!collider.enabled || !collider.gameObject.activeInHierarchy) continue;
                        foreach (var partShape in CollisionShapes())
                        {
                            Physics.IgnoreCollision(partShape, collider, true);
                            ignoredBodyShapes.Add((partShape, collider));
                        }
                    }
                applied = true;
                UpdatePose();
                RefreshSkullLayer();
            }
            if (!authority)
            {
                if (value.Location == PartLocation.World) transform.SetPositionAndRotation(value.Position, value.Rotation);
                if (arm && value.Location != PartLocation.Installed) arm.ReadPose(value);
            }
        }
        private void Freeze()
        {
            UpdatePose();
            if (arm) arm.Capture(skin, PhysicsBody, (CapsuleCollider)shape, original, world.Body(Target), Slot, sourceBones);
        }
        public void WriteArticulation(ref SkeletonPartSnapshot value)
        {
            if (arm && Location != PartLocation.Installed) arm.WritePose(ref value);
        }
        private IEnumerable<Collider> CollisionShapes()
        {
            if (arm && arm.Ready)
            {
                foreach (var collider in arm.Shapes) if (collider) yield return collider;
            }
            else yield return shape;
        }
        private void FixedUpdate()
        {
            for (int i = ignoredBodyShapes.Count - 1; i >= 0; i--)
            {
                var pair = ignoredBodyShapes[i];
                if (pair.part && pair.body && pair.body.enabled && pair.body.gameObject.activeInHierarchy
                    && Physics.ComputePenetration(pair.part, pair.part.transform.position, pair.part.transform.rotation,
                        pair.body, pair.body.transform.position, pair.body.transform.rotation, out _, out _)) continue;
                if (pair.part && pair.body) Physics.IgnoreCollision(pair.part, pair.body, false);
                ignoredBodyShapes.RemoveAt(i);
            }
        }
        private void RestoreCollisions()
        {
            foreach (var pair in ignoredBodyShapes)
                if (pair.part && pair.body) Physics.IgnoreCollision(pair.part, pair.body, false);
            ignoredBodyShapes.Clear();
        }
        public bool CompatibleWith(SkeletonBody body)
        {
            if (!body) return false;
            if (!skin) return true;
            foreach (var bone in sourceBones) if (!MapBone(bone, body)) return false;
            return true;
        }
        private void BindSkin(SkeletonBody body)
        {
            if (!skin || !body) return;
            var bones = new Transform[sourceBones.Length];
            for (int i = 0; i < bones.Length; i++) bones[i] = MapBone(sourceBones[i], body);
            if (arm && arm.Ready) arm.SetState(false, false, Vector3.zero);
            skin.sharedMesh = ((SkinnedMeshRenderer)source).sharedMesh;
            skin.bones = bones; skin.rootBone = MapBone((source as SkinnedMeshRenderer).rootBone, body);
            skin.localBounds = ((SkinnedMeshRenderer)source).localBounds;
            skin.enabled = true;
        }
        private Transform MapBone(Transform bone, SkeletonBody target)
        {
            if (!bone || !target || !original.Model || !target.Model) return bone;
            if (bone == original.Model.transform) return target.Model.transform;
            if (Slot == SkeletonSlot.Skull && (bone == source.transform || bone.IsChildOf(source.transform)))
            {
                if (bone == source.transform) return target.Socket(Slot);
                string suffix = bone.name; var ancestor = bone.parent;
                while (ancestor && ancestor != source.transform) { suffix = ancestor.name + "/" + suffix; ancestor = ancestor.parent; }
                return target.Socket(Slot).Find(suffix);
            }
            if (original == target) return bone;
            string path = bone.name; var parent = bone.parent;
            while (parent && parent != original.Model.transform) { path = parent.name + "/" + path; parent = parent.parent; }
            return target.Model.transform.Find(path);
        }
        private int skullLayer = -1;
        private void RefreshSkullLayer()
        {
            if (!appearance || Slot != SkeletonSlot.Skull) return;
            int layer = Location == PartLocation.Installed && (Target == original.BodyId || original.Controls) && original.Local
                ? source.gameObject.layer : 0;
            if (skullLayer == layer) return;
            skullLayer = layer;
            foreach (var t in appearance.GetComponentsInChildren<Transform>()) t.gameObject.layer = layer;
        }
        private void LateUpdate() { if (initialized && applied) { UpdatePose(); FollowEquipment(); RefreshSkullLayer(); } }
        private void UpdatePose()
        {
            if (!applied) return;
            if (Location == PartLocation.Installed)
            {
                var body = world.Body(Target); if (!body) return;
                var socket = body.Socket(Slot); transform.SetPositionAndRotation(socket.position, socket.rotation);
                if (appearance && source)
                {
                    if (skin)
                    {
                        appearance.transform.SetPositionAndRotation(body.Model.transform.TransformPoint(original.Model.transform.InverseTransformPoint(source.transform.position)),
                            body.Model.transform.rotation * Quaternion.Inverse(original.Model.transform.rotation) * source.transform.rotation);
                        appearance.transform.localScale = source.transform.lossyScale;
                    }
                    else
                    {
                        appearance.transform.localPosition = Vector3.zero;
                        appearance.transform.localRotation = Quaternion.identity;
                        appearance.transform.localScale = source.transform.lossyScale;
                    }
                }
            }
            else if (Location == PartLocation.Carried)
            {
                var carrier = world.Body(Target); if (carrier && carrier.Grip) transform.SetPositionAndRotation(carrier.Grip.position, carrier.Grip.rotation);
            }
        }
        private void FollowEquipment()
        {
            // Sockets (and their equipped instances) move together, never copied or re-equipped.
            if (attachments.Count == 0)
            {
                var root = Slot == SkeletonSlot.Skull ? source.transform : original.Socket(Slot);
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.GetComponent<DarkFantasy.Wardrobe.WardrobeSocket>() && !t.name.StartsWith("ToothSockets_")) continue; attachments.Add(t); attachmentParents.Add(t.parent);
                    attachmentPositions.Add(t.localPosition); attachmentRotations.Add(t.localRotation); attachmentScales.Add(t.localScale);
                }
            }
            for (int i = 0; i < attachments.Count; i++)
            {
                var t = attachments[i]; if (!t) continue;
                Transform parent = Location == PartLocation.Installed ? MapBone(attachmentParents[i], world.Body(Target))
                    : arm && arm.Ready ? arm.EquipmentParent(attachmentParents[i]) : transform;
                if (!parent) continue;
                if (t.parent != parent)
                {
                    t.SetParent(parent, true);
                    if (Location == PartLocation.Installed) { t.localPosition = attachmentPositions[i]; t.localRotation = attachmentRotations[i]; t.localScale = attachmentScales[i]; }
                }
            }
        }
        public bool Grounded(LayerMask mask)
        {
            foreach (var hit in Physics.RaycastAll(transform.position + Vector3.up * .04f, Vector3.down, .3f, mask, QueryTriggerInteraction.Ignore))
                if (hit.collider != shape && !hit.collider.GetComponentInParent<SkeletonPartView>()
                    && !hit.collider.GetComponentInParent<SkeletonBody>() && hit.normal.y > .5f) return true;
            return false;
        }
        public void CheckSafeGround(LayerMask mask)
        {
            if (Grounded(mask)) safePosition = transform.position + Vector3.up * .05f;
        }
        public void ReturnFromSky(float height, LayerMask mask)
        {
            Vector3 destination = safePosition + Vector3.up * height;
            if (Physics.Raycast(safePosition + Vector3.up * .2f, Vector3.up, out var ceiling, height, mask, QueryTriggerInteraction.Ignore))
                destination = ceiling.point - Vector3.up * .3f;
            if (arm && arm.Ready) arm.Teleport(destination);
            else
            {
                transform.position = destination; PhysicsBody.position = destination;
                PhysicsBody.linearVelocity = Vector3.zero; PhysicsBody.angularVelocity = Vector3.zero;
            }
        }
        public void Restore()
        {
            RestoreCollisions();
            for (int i = 0; i < attachments.Count; i++)
                if (attachments[i] && attachmentParents[i])
                {
                    attachments[i].SetParent(attachmentParents[i], false);
                    attachments[i].localPosition = attachmentPositions[i]; attachments[i].localRotation = attachmentRotations[i];
                    attachments[i].localScale = attachmentScales[i];
                }
            if (source)
            {
                source.enabled = true;
                if (!(source is SkinnedMeshRenderer))
                    foreach (var renderer in source.GetComponentsInChildren<Renderer>())
                        if (renderer.name == "Watcher_Jaw") renderer.enabled = true;
            }
        }

    }
}
