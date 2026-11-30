using System.Collections.Generic;
using DarkFantasy.Interaction;
using DarkFantasy.VFX;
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
        private InteractionVolume interactionVolume;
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
        public ulong OriginalBodyId => original ? original.BodyId : 0;
        public Rigidbody PhysicsBody { get; private set; }
        private DarkFantasy.Items.GripPoseProfile skullGripProfile;
        private SkeletonReviveVisual reviveVisual;
        public double ReviveStart { get; private set; }
        public float ReviveProgress => ReviveStart > 0d
            ? Mathf.Clamp01((float)((world.ReviveClock - ReviveStart) / SkeletonWorld.ReviveSeconds)) : 0f;
        internal float SampledReviveProgress => ReviveStart > 0d
            ? Mathf.Clamp01(SkeletonRevivePose.SamplePoseSeconds(world.ReviveClock - ReviveStart) / SkeletonWorld.ReviveSeconds) : 0f;
        internal void ResetDeathFlight()
        {
            deathFlight = DeathLanded = false;
            deathLaunch = null;
            RestoreFlightLimits();
        }
        internal void SetRevivePreview(double start, Vector3 position, Quaternion rotation)
        {
            if (start == ReviveStart) return;
            bool wasActive = ReviveStart > 0d;
            ReviveStart = start;
            if (start > 0d)
            {
                if (!reviveVisual) reviveVisual = gameObject.AddComponent<SkeletonReviveVisual>();
                reviveVisual.Begin(original, position, rotation);
            }
            else if (wasActive && reviveVisual)
                reviveVisual.End(Location == PartLocation.Installed && Target == OriginalBodyId);
        }
        private Vector3? deathLaunch;
        private bool deathFlight;
        public bool DeathLanded { get; private set; }
        public bool Returning { get; private set; }
        public Vector3 ReturnDirection { get; private set; }
        private float returnStarted, returnEnded = float.NegativeInfinity;
        private DarkFantasy.VFX.HeadBindingThreads skullThreads;
        private const float ReleaseVisualSeconds = .14f;
        private float pullPhaseAt, pullInputUntil, releaseUntil;
        private float? pullVisualYaw;
        private float lastPullVisualTime, pullVisualExtension;
        internal Vector3 PullInput { get; private set; }
        internal bool HasPullInput => Time.time < pullInputUntil && PullInput.sqrMagnitude > .001f;
        internal float HopReadyAt { get; private set; }
        internal bool HopPending => HopReadyAt > 0f;
        internal bool ShowingRelease => Time.time < releaseUntil;
        internal SkullPullPhase PullPhase { get; private set; }
        internal Vector3 PullDirection { get; private set; }

        public static float WindupCompression(float progress)
        {
            float t = Mathf.Clamp01(progress);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }

        public static float EasePullYaw(float current, float target, float deltaSeconds)
        {
            return current + Mathf.DeltaAngle(current, target) * (1f - Mathf.Exp(-16f * deltaSeconds));
        }

        public static float StepPullExtension(float extension, bool active, float deltaSeconds) =>
            Mathf.MoveTowards(extension, active ? 1f : 0f, deltaSeconds / (active ? .045f : .34f));

        internal void SetPullInput(Vector3 direction, float until) { PullInput = direction; pullInputUntil = until; }
        internal void QueueThreadHop(Vector3 direction, float readyAt)
        {
            HopReadyAt = readyAt;
            SetPullPresentation(SkullPullPhase.Windup, direction);
        }
        internal void ReleaseThreadHop()
        {
            HopReadyAt = 0f;
            releaseUntil = Time.time + ReleaseVisualSeconds;
            SetPullPresentation(SkullPullPhase.Release, PullDirection);
        }
        internal void ClearSkullPull()
        {
            HopReadyAt = releaseUntil = pullInputUntil = 0f;
            SetPullPresentation(SkullPullPhase.Idle, Vector3.zero);
        }
        internal void SetPullPresentation(SkullPullPhase phase, Vector3 direction)
        {
            if (PullPhase != phase) pullPhaseAt = Time.time;
            PullPhase = phase;
            PullDirection = direction;
        }
        internal void SetReturning(bool value, Vector3 direction)
        {
            if (value == Returning) return;
            Returning = value;
            ReturnDirection = direction;
            if (value) returnStarted = Time.unscaledTime;
            else { returnEnded = Time.unscaledTime; skullThreads?.Hide(); }
        }

        public float ReturnBlackout
        {
            get
            {
                float elapsed = Time.unscaledTime - returnStarted;
                // Time out locally if the connection drops before the completion snapshot.
                if (Returning) return elapsed < 2f ? Mathf.Clamp01((elapsed - .18f) / .16f) : 0f;
                return Mathf.Clamp01(1f - (Time.unscaledTime - returnEnded) / .22f);
            }
        }

        internal void LandFromReturn(Vector3 position, Collider[] transientOverlaps)
        {
            transform.position = PhysicsBody.position = position;
            PhysicsBody.linearVelocity = PhysicsBody.angularVelocity = Vector3.zero;
            safePosition = position;
            if (deathFlight) CompleteDeathFlight();
            // A reserve never ejects other players or items. Collision resumes as soon as the skull clears them.
            if (transientOverlaps == null || !shape || !shape.enabled) return;
            foreach (var other in transientOverlaps)
            {
                if (!other || other == shape || Physics.GetIgnoreCollision(shape, other)) continue;
                Physics.IgnoreCollision(shape, other, true);
                ignoredBodyShapes.Add((shape, other));
            }
        }

        public bool DeathFlightPending => deathFlight && !DeathLanded;
        internal Renderer ArmVisual => skin;
        internal void PrepareDeathFlight(Vector3 velocity, bool boosted)
        {
            deathFlight = true;
            deathLaunch = velocity;
            if (!boosted) return;
            // A heavy hit may exceed the loose skull's usual manipulation speed while airborne.
            PhysicsBody.maxLinearVelocity = Mathf.Max(maximumSpeed, velocity.magnitude + 2f);
            PhysicsBody.linearDamping = .35f;
        }

        private void CompleteDeathFlight()
        {
            DeathLanded = true;
            RestoreFlightLimits();
        }

        private void RestoreFlightLimits()
        {
            if (!PhysicsBody) return;
            PhysicsBody.maxLinearVelocity = maximumSpeed;
            PhysicsBody.linearDamping = linearDamping;
        }
        private void OnCollisionEnter(Collision collision) => DetectDeathLanding(collision);
        private void OnCollisionStay(Collision collision) => DetectDeathLanding(collision);
        private void DetectDeathLanding(Collision collision)
        {
            if (!DeathFlightPending || !world.Authority || Location != PartLocation.World ||
                !world.IsGroundLayer(collision.collider.gameObject.layer) ||
                collision.collider.GetComponentInParent<SkeletonPartView>() ||
                collision.collider.GetComponentInParent<SkeletonBody>()) return;
            for (int i = 0; i < collision.contactCount; i++)
                if (collision.GetContact(i).normal.y > .5f) { CompleteDeathFlight(); break; }
        }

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
                skullGripProfile = Resources.Load<DarkFantasy.Items.GripPoseProfile>("Skeleton/PlayerSkullGrip");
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
                if (Location == PartLocation.Installed)
                {
                    var installedBody = world.Body(Target);
                    BindSkin(installedBody);
                    if (skin && installedBody && installedBody.AshDead) skin.enabled = false;
                }
                PhysicsBody.isKinematic = !authority || Location != PartLocation.World;
                if (!PhysicsBody.isKinematic)
                {
                    Vector3 direction = previousBody ? Vector3.ProjectOnPlane(transform.position - previousBody.transform.position, Vector3.up) : Vector3.zero;
                    if (direction.sqrMagnitude < .01f && previousBody) direction = previousBody.transform.forward;
                    PhysicsBody.linearVelocity = deathLaunch ?? (separating ? direction.normalized * separationSpeed : Vector3.zero);
                    deathLaunch = null;
                    PhysicsBody.angularVelocity = Vector3.zero;
                }
                shape.enabled = Location == PartLocation.World;
                if (shape.enabled && !interactionVolume)
                {
                    interactionVolume = InteractionVolume.Ensure(this, shape);
                    interactionVolume.Shape.size += original.DetachedInteractionPadding;
                }
                if (interactionVolume) interactionVolume.Shape.enabled = shape.enabled;
                if (arm && arm.Ready)
                    arm.SetState(authority && Location == PartLocation.World, Location == PartLocation.World,
                        PhysicsBody.isKinematic ? Vector3.zero : PhysicsBody.linearVelocity);
                RestoreCollisions();
                if (authority && Location == PartLocation.World && previousBody)
                    foreach (var collider in previousBody.GetComponentsInChildren<Collider>(true))
                    {
                        if (!collider.enabled || !collider.gameObject.activeInHierarchy || InteractionVolume.FromHit(collider)) continue;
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
                SetReturning(value.Returning, value.ReturnDirection);
                SetPullPresentation(value.PullPhase, value.PullDirection);
                deathFlight = value.DeathStage != 0;
                DeathLanded = value.DeathStage == 2;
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
            bool closeDeathView = original.AshDead && original.DeathCameraBlend < .2f;
            int layer = original.Local && (closeDeathView ||
                (Location == PartLocation.Installed && (Target == original.BodyId || original.Controls)))
                ? source.gameObject.layer : 0;
            if (skullLayer == layer) return;
            skullLayer = layer;
            foreach (var t in appearance.GetComponentsInChildren<Transform>()) t.gameObject.layer = layer;
        }
        private void LateUpdate()
        {
            if (!initialized || !applied) return;
            UpdatePose(); FollowEquipment(); RefreshSkullLayer();
            if (reviveVisual) reviveVisual.Evaluate(SampledReviveProgress, transform.position);
            DrawSkullThreads();
        }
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
                var carrier = world.Body(Target);
                if (!carrier || !carrier.Grip) return;
                var grip = carrier.Grip;
                if (Slot == SkeletonSlot.Skull && skullGripProfile && carrier.CarrySlot == SkeletonSlot.RightArm)
                    transform.SetPositionAndRotation(grip.TransformPoint(skullGripProfile.ItemPosition),
                        grip.rotation * skullGripProfile.ItemRotation);
                else
                    transform.SetPositionAndRotation(grip.position, grip.rotation);
                if (ReviveStart > 0d && reviveVisual)
                {
                    // The skull and the reconstructed body must use the same pose frame when docking.
                    float progress = SampledReviveProgress;
                    float pull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.76f, .99f, progress));
                    if (pull > 0f && reviveVisual.TryHeadPose(progress, out var neck, out var neckRotation))
                        transform.SetPositionAndRotation(Vector3.Lerp(transform.position, neck, pull),
                            Quaternion.Slerp(transform.rotation, neckRotation, pull));
                }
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
        private void DrawSkullThreads()
        {
            float time = Time.unscaledTime;
            if (Slot != SkeletonSlot.Skull || Location != PartLocation.World ||
                (Application.isBatchMode && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null))
            {
                pullVisualYaw = null;
                pullVisualExtension = 0f;
                skullThreads?.Hide();
                return;
            }

            if (Returning) pullVisualExtension = 0f;
            else pullVisualExtension = StepPullExtension(pullVisualExtension, PullPhase != SkullPullPhase.Idle, Time.unscaledDeltaTime);
            if (Returning ? time - returnStarted > .5f : pullVisualExtension <= 0f)
            {
                if (Returning || time - lastPullVisualTime > .2f) pullVisualYaw = null;
                skullThreads?.Hide();
                return;
            }
            var tip = transform.position;
            if (skullThreads == null)
            {
                var material = Resources.Load<Material>("VFX/HeadBindingThreads");
                if (!material) return;
                skullThreads = new DarkFantasy.VFX.HeadBindingThreads(transform, material);
            }
            var direction = Returning ? ReturnDirection : PullDirection;
            var tint = NecromancerHeadVfx.IdentityColor(original);
            if (Returning)
            {
                pullVisualYaw = null;
                skullThreads.Update(tip + direction * .7f, tip, false, true, time * 1.7f, tint, 1f,
                    new Bounds(tip, Vector3.one * .26f), gameObject.layer, motion: .65f);
                return;
            }

            if (direction.sqrMagnitude > .001f)
            {
                float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                pullVisualYaw = pullVisualYaw.HasValue ? EasePullYaw(pullVisualYaw.Value, targetYaw, Time.deltaTime) : targetYaw;
                lastPullVisualTime = time;
            }
            if (pullVisualYaw.HasValue)
                direction = Quaternion.Euler(0f, pullVisualYaw.Value, 0f) * Vector3.forward;

            float phaseAge = Time.time - pullPhaseAt;
            var side = Vector3.Cross(Vector3.up, direction);
            float reach = .76f + .085f * Mathf.Sin(time * 11f);
            float height = .19f;
            float motion = 1f;
            float glow = 1f;
            if (PullPhase == SkullPullPhase.Windup)
            {
                float squeeze = WindupCompression(phaseAge / world.HopWindup);
                reach = Mathf.Lerp(1.05f, .09f, squeeze);
                height = Mathf.Lerp(.36f, .07f, squeeze);
                motion = Mathf.Lerp(1.3f, .08f, squeeze);
                glow = Mathf.Lerp(.8f, 1.65f, squeeze);
            }
            else if (PullPhase == SkullPullPhase.Release)
            {
                float settle = Mathf.Clamp01(phaseAge / ReleaseVisualSeconds);
                reach = Mathf.Lerp(1.25f, .75f, settle);
                height = Mathf.Lerp(.50f, .24f, settle);
                motion = Mathf.Lerp(1.15f, .35f, settle);
                glow = Mathf.Lerp(1.8f, .85f, settle);
            }

            float length = Mathf.SmoothStep(0f, 1f, pullVisualExtension);
            var offset = direction * reach + Vector3.up * height
                + side * (motion * .065f * Mathf.Sin(time * 13f));
            skullThreads.Update(tip + offset * length, tip, true, true, time * 2.6f, tint, glow,
                new Bounds(tip, Vector3.one * .26f), gameObject.layer, motion: motion * length,
                opacity: Mathf.Clamp01(pullVisualExtension * 2f));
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
