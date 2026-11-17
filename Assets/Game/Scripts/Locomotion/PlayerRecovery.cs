using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace DarkFantasy.Locomotion
{
    /// <summary>Owns get-up clip playback; ragdoll retains ownership of control-state restoration.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "DarkFantasy.Locomotion", sourceAssembly: "Assembly-CSharp", sourceClassName: "ZombieRecovery")]
    public sealed class PlayerRecovery : MonoBehaviour
    {
        [SerializeField] private AnimationClip[] clips = new AnimationClip[0];
        [SerializeField, Min(1f)] private float duration = 3f;
        private readonly RaycastHit[] floors = new RaycastHit[24];
        private readonly Collider[] blockers = new Collider[32];
        private PlayableGraph graph;
        private AnimationClipPlayable playable;
        private Animator activeAnimator;
        private bool previousRootMotion;
        private AnimatorCullingMode previousCulling;
        public float Duration => duration;
        public string LastClipName { get; private set; }
        public bool HasClips => clips != null && clips.Length > 0;

        public bool TryFindPlacement(Vector3 pelvis, CharacterController capsule, out Vector3 point)
        {
            // Try the landing first, then nearby clear floor. Never stand through a low ceiling.
            Physics.SyncTransforms();
            GetCapsuleShape(capsule, out Vector3 centre, out float half, out float radius);
            for (int candidate = 0; candidate < 9; candidate++)
            {
                float angle = (candidate - 1) * Mathf.PI / 4f;
                Vector3 offset = candidate == 0 ? Vector3.zero
                    : new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * .45f;
                Vector3 start = pelvis + offset + Vector3.up * 1.5f;
                int count = Physics.RaycastNonAlloc(start, Vector3.down, floors, 5f, ~0,
                    QueryTriggerInteraction.Ignore);
                float nearest = float.MaxValue;
                Vector3 found = default;
                bool valid = false;
                for (int i = 0; i < count; i++)
                {
                    if (floors[i].collider.transform.IsChildOf(transform)
                        || floors[i].normal.y < .65f || floors[i].point.y > pelvis.y + .25f
                        || floors[i].distance >= nearest) continue;
                    nearest = floors[i].distance;
                    Vector3 normal = floors[i].normal;
                    // The bottom sphere touches the slope uphill of the ray. Clear its
                    // support plane before asking PhysX whether the body fits.
                    float lift = half + (radius - Vector3.Dot(centre, normal)) / normal.y;
                    found = floors[i].point + Vector3.up * (lift + .002f);
                    valid = true;
                }
                if (!valid || count == floors.Length) continue;
                if (!CanStandAt(found, capsule)) continue;
                point = found;
                return true;
            }
            point = default;
            return false;
        }

        public bool CanStandAt(Vector3 point, CharacterController capsule)
        {
            if (capsule == null) return true;
            Physics.SyncTransforms();
            GetCapsuleShape(capsule, out Vector3 offset, out float half, out float radius);
            Vector3 centre = point + offset;
            int count = Physics.OverlapCapsuleNonAlloc(centre - Vector3.up * half,
                centre + Vector3.up * half, radius, blockers, ~0, QueryTriggerInteraction.Ignore);
            if (count == blockers.Length) return false;
            for (int i = 0; i < count; i++)
                if (!blockers[i].transform.IsChildOf(transform)) return false;
            return true;
        }

        private void GetCapsuleShape(CharacterController capsule, out Vector3 centre, out float half, out float radius)
        {
            centre = Vector3.zero;
            half = radius = 0f;
            if (capsule == null) return;
            Vector3 scale = transform.lossyScale;
            centre = transform.rotation * Vector3.Scale(capsule.center, scale);
            half = Mathf.Max(0f, (capsule.height * .5f - capsule.radius) * Mathf.Abs(scale.y));
            radius = Mathf.Max(.02f, (capsule.radius - capsule.skinWidth)
                * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
        }

        public IEnumerator Play(Animator animator, Transform head, Camera camera, PlayerHeadCamera eye,
            Transform[] bones, Vector3[] standingPositions, Quaternion[] standingRotations,
            Vector3 rootPosition, bool allowPlayerLook = false)
        {
            Vector3 cameraPosition = camera != null ? camera.transform.position : Vector3.zero;
            Quaternion cameraRotation = camera != null ? camera.transform.rotation : Quaternion.identity;
            int count = bones.Length;
            var fromWorldPositions = new Vector3[count];
            var fromWorldRotations = new Quaternion[count];
            var fromRotations = new Quaternion[count];
            var fromPositions = new Vector3[count];
            var finalRotations = new Quaternion[count];
            var finalPositions = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                fromWorldPositions[i] = bones[i].position;
                fromWorldRotations[i] = bones[i].rotation;
            }
            bool animated = animator != null && animator.isHuman && HasClips;
            bool oldRootMotion = animator != null && animator.applyRootMotion;
            AnimatorCullingMode oldCulling = animator != null ? animator.cullingMode : AnimatorCullingMode.AlwaysAnimate;
            PlayerRagdoll ragdoll = GetComponent<PlayerRagdoll>();
            Transform neck = animated ? DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Neck) : null;
            Transform hips = animated ? DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Hips) : null;
            Transform leftFoot = animated ? DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftFoot) : null;
            Transform rightFoot = animated ? DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightFoot) : null;
            Transform leftHand = animated ? DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftHand) : null;
            Transform rightHand = animated ? DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightHand) : null;
            Vector3 pelvisBefore = hips != null ? hips.position : transform.position;
            Quaternion hipsBeforeRotation = hips != null ? hips.rotation : transform.rotation;
            Vector3 bodyBefore = head != null ? head.position - pelvisBefore : transform.forward;
            var lookMover = GetComponent<PlayerBodyMover>();
            Quaternion modelRestRotation = animator != null ? animator.transform.localRotation : Quaternion.identity;
            Vector3 modelForward = animator != null ? animator.transform.forward : transform.forward;
            if (animated && GetComponent<ProceduralRig>() is ProceduralRig referenceRig)
            {
                // Compare the clip end with the real neutral BODY, not a bone/import axis.
                referenceRig.SampleRecoveryIdle(bones, standingPositions, standingRotations);
                modelRestRotation = animator.transform.localRotation;
                Transform referenceChest = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Chest) ?? neck ?? head;
                Transform referenceLeft = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftUpperArm);
                Transform referenceRight = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightUpperArm);
                if (referenceChest != null && referenceLeft != null && referenceRight != null)
                    modelForward = Vector3.Cross(referenceRight.position - referenceLeft.position,
                        referenceChest.position - hips.position);
                for (int i = 0; i < count; i++)
                    bones[i].SetPositionAndRotation(fromWorldPositions[i], fromWorldRotations[i]);
            }
            float endYaw = 0f;
            bool compensateHeading = animated && animator.transform.parent == transform;
            Quaternion originalRootRotation = transform.rotation;
            Quaternion chosenRotation = originalRootRotation;
            AnimationClip chosen = null;
            float bestScore = float.MaxValue;
            if (animated)
            {
                activeAnimator = animator;
                previousRootMotion = oldRootMotion;
                previousCulling = oldCulling;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                graph = PlayableGraph.Create("Player get up");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "Recovery", animator);
                foreach (AnimationClip clip in clips)
                {
                    if (clip == null) continue;
                    if (playable.IsValid()) graph.DestroyPlayable(playable);
                    playable = AnimationClipPlayable.Create(graph, clip);
                    playable.SetSpeed(0d);
                    output.SetSourcePlayable(playable);
                    playable.SetTime(0d);
                    graph.Evaluate(0f);
                    Vector3 clipBody = head != null ? head.position - hips.position : transform.forward;
                    Quaternion yaw = RecoveryYaw(clipBody, bodyBefore);
                    float score = Quaternion.Angle(yaw * hips.rotation, hipsBeforeRotation) + clip.length * .5f;
                    if (score < bestScore) { bestScore = score; chosen = clip; chosenRotation = yaw * originalRootRotation; }
                }
                if (chosen != null)
                {
                    graph.DestroyPlayable(playable);
                    playable = AnimationClipPlayable.Create(graph, chosen);
                    playable.SetSpeed(0d);
                    output.SetSourcePlayable(playable);
                    LastClipName = chosen.name;
                    // A native get-up may finish facing sideways. Preserve that heading through the idle handoff.
                    playable.SetTime(chosen.length);
                    graph.Evaluate(0f);
                    Transform chest = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Chest) ?? neck ?? head;
                    Transform leftArm = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftUpperArm);
                    Transform rightArm = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightUpperArm);
                    if (chest != null && leftArm != null && rightArm != null)
                        endYaw = EndHeadingOffset(modelForward, rightArm.position - leftArm.position,
                            chest.position - hips.position);
                }
                else animated = false;
            }
            Quaternion clipRootRotation = chosenRotation;
            if (animated && compensateHeading)
            {
                bool playerView = allowPlayerLook && lookMover != null && !lookMover.Autopilot && camera != null;
                chosenRotation = playerView
                    ? Quaternion.Euler(0f, cameraRotation.eulerAngles.y, 0f)
                    : Quaternion.AngleAxis(endYaw, Vector3.up) * clipRootRotation;
            }
            Quaternion startModelRotation = Quaternion.Inverse(chosenRotation) * clipRootRotation * modelRestRotation;
            Quaternion endModelRotation = Quaternion.AngleAxis(-endYaw, Vector3.up) * modelRestRotation;
            // Rebase the root without moving a single visible bone in world space.
            transform.SetPositionAndRotation(rootPosition, chosenRotation);
            // Generate the destination at the actual landing position AND heading, so the
            // live planter resumes from these feet rather than the pre-fall walking targets.
            GetComponent<ProceduralRig>()?.SampleRecoveryIdle(bones, standingPositions, standingRotations);
            for (int i = 0; i < count; i++) bones[i].SetPositionAndRotation(fromWorldPositions[i], fromWorldRotations[i]);
            if (camera != null) camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            for (int i = 0; i < count; i++)
            {
                fromPositions[i] = bones[i].localPosition;
                fromRotations[i] = bones[i].localRotation;
            }
            var visibleLook = GetComponent<HeadYawLook>();
            if (allowPlayerLook && camera != null && lookMover != null)
                lookMover.BeginRecoveryLook(cameraRotation);
            Vector3 cameraVelocity = Vector3.zero;
            // Rotation-only mount ignores the model's import scale and owner skull hiding.
            Vector3 headMount = head != null ? Quaternion.Inverse(head.rotation) * (cameraPosition - head.position) : Vector3.zero;
            Quaternion headCameraRotation = head != null ? Quaternion.Inverse(head.rotation) * cameraRotation : Quaternion.identity;
            const float gather = .3f, settle = .25f;
            float seconds = Mathf.Max(1f, duration);
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.deltaTime)
            {
                float blendIn = Smooth01(elapsed / gather);
                float blendOut = Smooth01((elapsed - (seconds - settle)) / settle);
                if (animated)
                {
                    // The second source has a long idle tail after the completed rise.
                    float activeLength = chosen.name == "Zombie_Stand_Up_2" ? Mathf.Min(3.1f, chosen.length) : chosen.length;
                    double clipTime = Mathf.Clamp01((elapsed - gather) / (seconds - gather - settle)) * activeLength;
                    playable.SetTime(clipTime);
                    graph.Evaluate(0f);
                    if (compensateHeading)
                    {
                        float turn = Smooth01((float)(clipTime / Mathf.Max(activeLength, .001f)) / .45f);
                        animator.transform.localRotation = Quaternion.Slerp(startModelRotation, endModelRotation, turn);
                    }
                    // Retargeted Mixamo clips assume their own model origin; this project's
                    // model is lifted inside the controller. Ground the lowest support rather
                    // than letting that authored offset levitate the entire get-up animation.
                    float supportY = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
                    supportY = Mathf.Min(supportY, Mathf.Min(leftHand.position.y, rightHand.position.y));
                    if (ragdoll != null && ragdoll.GetHeadSphere(out Vector3 skullCentre, out float skullRadius))
                        supportY = Mathf.Min(supportY, skullCentre.y - skullRadius);
                    hips.position += Vector3.up * (rootPosition.y + .035f - supportY);
                }
                for (int i = 0; i < count; i++)
                {
                    finalPositions[i] = animated ? bones[i].localPosition : standingPositions[i];
                    finalRotations[i] = animated ? bones[i].localRotation : standingRotations[i];
                    // The local player owns head aim as soon as get-up starts; do not add
                    // the clip's unrelated head turn underneath the player's chosen gaze.
                    if (bones[i] == head && lookMover != null && lookMover.RecoveryLookActive)
                        finalRotations[i] = standingRotations[i];
                    // Imported get-up head turns must not twist this differently-proportioned neck.
                    if (bones[i] == head || bones[i] == neck)
                        finalRotations[i] = Quaternion.RotateTowards(standingRotations[i], finalRotations[i],
                            bones[i] == head ? 30f : 20f);
                    bool translates = bones[i] == hips || (animator != null && bones[i] == animator.transform);
                    Vector3 targetPosition = bones[i] == hips ? finalPositions[i] : standingPositions[i];
                    bones[i].localPosition = translates
                        ? Vector3.Lerp(Vector3.Lerp(fromPositions[i], targetPosition, blendIn), standingPositions[i], blendOut)
                        : FixedLengthBlend(fromPositions[i], targetPosition, blendIn);
                    bones[i].localRotation = Quaternion.Slerp(Quaternion.Slerp(fromRotations[i], finalRotations[i], blendIn), standingRotations[i], blendOut);
                }
                if (lookMover != null && lookMover.RecoveryLookActive) visibleLook?.ApplyRecoveryGaze();
                if (camera != null && head != null)
                {
                    Vector3 target = head.position + head.rotation * headMount;
                    Quaternion rotation = lookMover != null && lookMover.RecoveryLookActive
                        ? lookMover.RecoveryViewRotation : head.rotation * headCameraRotation;
                    if (eye != null && blendOut > 0f && eye.TryGetStandingEyePose(out Vector3 standingEye, out Quaternion standingRotation))
                    {
                        target = Vector3.Lerp(target, standingEye, blendOut);
                        rotation = Quaternion.Slerp(rotation, standingRotation, blendOut);
                    }
                    cameraPosition = Vector3.SmoothDamp(cameraPosition, target, ref cameraVelocity, .055f);
                    cameraRotation = Quaternion.Slerp(cameraRotation, rotation, 1f - Mathf.Exp(-Time.deltaTime / .065f));
                    camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
                }
                yield return null;
            }
            CleanupGraph();

            for (int i = 0; i < count; i++)
            {
                bones[i].localPosition = standingPositions[i];
                bones[i].localRotation = standingRotations[i];
            }
            if (camera != null && eye != null && eye.TryGetStandingEyePose(out Vector3 finalEye, out Quaternion finalEyeRotation))
            {
                // Drain the smoothing filter before live head control resumes. The final
                // assignment is sub-millimetre rather than a last-frame camera teleport.
                for (float tail = 0f; tail < .3f; tail += Time.deltaTime)
                {
                    eye.TryGetStandingEyePose(out finalEye, out finalEyeRotation);
                    if (lookMover != null && lookMover.RecoveryLookActive) visibleLook?.ApplyRecoveryGaze();
                    cameraPosition = Vector3.SmoothDamp(cameraPosition, finalEye, ref cameraVelocity, .035f);
                    cameraRotation = Quaternion.Slerp(cameraRotation, finalEyeRotation, 1f - Mathf.Exp(-Time.deltaTime / .035f));
                    camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
                    if (Vector3.Distance(cameraPosition, finalEye) < .001f && Quaternion.Angle(cameraRotation, finalEyeRotation) < .1f) break;
                    yield return null;
                }
                camera.transform.SetPositionAndRotation(finalEye, finalEyeRotation);
            }
        }

        public static float EndHeadingOffset(Vector3 modelForward, Vector3 shoulderAcross, Vector3 torsoUp)
        {
            Vector3 forward = Vector3.ProjectOnPlane(Vector3.Cross(shoulderAcross, torsoUp), Vector3.up);
            Vector3 reference = Vector3.ProjectOnPlane(modelForward, Vector3.up);
            return forward.sqrMagnitude > .00001f && reference.sqrMagnitude > .00001f
                ? Vector3.SignedAngle(reference, forward, Vector3.up) : 0f;
        }

        public static Quaternion RecoveryYaw(Vector3 clipBody, Vector3 fallenBody)
        {
            clipBody.y = fallenBody.y = 0f;
            if (clipBody.sqrMagnitude < .001f || fallenBody.sqrMagnitude < .001f) return Quaternion.identity;
            return Quaternion.AngleAxis(Vector3.SignedAngle(clipBody, fallenBody, Vector3.up), Vector3.up);
        }

        public static Vector3 FixedLengthBlend(Vector3 from, Vector3 to, float weight)
        {
            if (to.sqrMagnitude < 1e-12f) return Vector3.zero;
            if (from.sqrMagnitude < 1e-12f) return to;
            return Vector3.Slerp(from.normalized, to.normalized, weight).normalized * to.magnitude;
        }
        private static float Smooth01(float value) { value = Mathf.Clamp01(value); return value * value * (3f - 2f * value); }
        private void CleanupGraph()
        {
            if (graph.IsValid()) graph.Destroy();
            if (activeAnimator != null)
            {
                activeAnimator.applyRootMotion = previousRootMotion;
                activeAnimator.cullingMode = previousCulling;
                activeAnimator = null;
            }
        }
        internal void CancelPlayback()
        {
            CleanupGraph();
            GetComponent<PlayerBodyMover>()?.EndRecoveryLook();
        }
        private void OnDisable() => CancelPlayback();
        private void OnDestroy() => CleanupGraph();
    }
}
