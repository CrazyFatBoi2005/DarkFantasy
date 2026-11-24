using System;
using DarkFantasy.EventFocus;
using DarkFantasy.Cadence;
using DarkFantasy.Locomotion;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using UnityEngine;

namespace DarkFantasy.Frank
{
    [DefaultExecutionOrder(180), DisallowMultipleComponent, RequireComponent(typeof(Animator))]
    public sealed class FrankGrabPose : MonoBehaviour
    {
        private const SkeletonSlot GrabShoulder = SkeletonSlot.LeftArm;
        private const int PunchChamberFrame = FrankCharacter.FaceHitFrame - 2;
        private const float ChamberPhase = (float)(PunchChamberFrame - FrankCharacter.GrabFrame)
            / (FrankCharacter.FaceHitFrame - FrankCharacter.GrabFrame);

        private Transform victimShoulder, victimHead, victimModel, hunter, hunterHead, hunterChest;
        private Arm holdingArm, strikingArm, wristBrace, forearmBrace;
        private FrankCharacter character;
        private Vector3 gripStart, gripPull, fistWindup, fistContact, strokeDirection, gazeTarget;
        private Quaternion wristRest;
        private bool initializedGrip, sampledWindup, followingStroke;
        private SkeletonBody victim;
        private WatcherGrabReaction reaction;
        private WatcherFloatingSkull floatingSkull;
        private readonly CameraWallClamp eyeClamp = new();
        private Camera victimCamera;
        private PoseCadenceHold victimCadence;
        private Vector3 eyeAtGrab;
        private float eyeStarted;
        private IDisposable actionLock;
        private Vector3 modelPosition;
        private Quaternion modelRotation;
        private float progress;
        private bool applied;

        private void Awake()
        {
            var animator = GetComponent<Animator>();
            if (!animator.isHuman) return;
            character = GetComponent<FrankCharacter>();
            hunterHead = animator.GetBoneTransform(HumanBodyBones.Head);
            hunterChest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (!hunterChest) hunterChest = animator.GetBoneTransform(HumanBodyBones.Spine);
            holdingArm = new Arm(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            strikingArm = new Arm(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
        }

        public bool CanHold(Transform member) => holdingArm.Ready && strikingArm.Ready && member.TryGetComponent<SkeletonBody>(out var body) &&
            body.Model && body.Model.transform != member && body.Socket(GrabShoulder);

        public void Present(Transform member, Transform facing, float phase, bool followThrough)
        {
            if (victim && victim.AshDead)
            {
                followingStroke = sampledWindup;
                member = null;
            }
            if (!member)
            {
                if (followThrough && sampledWindup) followingStroke = true;
                ReleaseVictim();
                return;
            }
            if (!victim || victim.transform != member)
            {
                Release();
                if (!CanHold(member) || !member.TryGetComponent(out victim) || victim.AshDead) return;
                victimModel = victim.Model.transform;
                reaction = victim.GetComponent<WatcherGrabReaction>();
                floatingSkull = victim.Model.GetComponent<WatcherFloatingSkull>();
                victimShoulder = victim.Socket(GrabShoulder);
                victimHead = victim.Socket(SkeletonSlot.Skull);
                wristBrace = new Arm(victim.Model, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
                forearmBrace = new Arm(victim.Model, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
                victimCamera = victim.Local ? victim.PlayerView : null;
                victimCadence = victim.GetComponent<PoseCadenceHold>();
                if (victimCadence) victimCadence.PoseAlreadyStepped = true;
                var gate = member.GetComponent<PlayerActionLocks>() ?? member.gameObject.AddComponent<PlayerActionLocks>();
                actionLock = gate.Acquire();
            }
            hunter = facing;
            progress = phase;
        }

        private void Update() => RestorePose();

        private void LateUpdate()
        {
            if (!victim || victim.AshDead || !hunter || !holdingArm.Ready || !victimShoulder)
            {
                if (actionLock != null) ReleaseVictim();
                if (followingStroke && character && hunter) PosePunchRecovery();
                return;
            }

            PlaceHeldVictim(progress);
            if (!sampledWindup && progress >= ChamberPhase && character)
                PlanStraightPunch();

            PoseWatcherHands(SmoothProgress(.08f, .34f, progress));
            if (floatingSkull) floatingSkull.SnapToLivingPose();
            PoseStraightPunch();

            if (victimCamera && victimCamera.isActiveAndEnabled)
                PositionFirstPersonEye();
        }

        private void PlaceHeldVictim(float phase)
        {
            victimModel.GetLocalPositionAndRotation(out modelPosition, out modelRotation);
            applied = true;
            if (reaction) reaction.Sample(victim.Model, phase, 1f);
            Quaternion faceHunter = Quaternion.LookRotation(-hunter.forward);
            victimModel.rotation = faceHunter * Quaternion.Euler(-8f, 0f, 9f) * modelRotation;
            if (!initializedGrip) InitializeGrip();
            float lift = SmoothProgress(.04f, .72f, phase);
            float draw = SmoothProgress(.10f, .65f, phase);
            Vector3 wristTarget = hunter.TransformPoint(gripStart + Vector3.up * (.19f * lift) + gripPull * draw);
            float followTorso = .45f * SmoothProgress(.35f, 1f, phase);
            wristTarget = Vector3.Lerp(wristTarget, holdingArm.Wrist.position, followTorso);
            FrankCoatClearance.Aim(hunterChest, holdingArm.Shoulder, holdingArm.Elbow, holdingArm.Wrist, wristTarget);
            holdingArm.Wrist.rotation = hunter.rotation * wristRest;

            Vector3 palm = holdingArm.Wrist.position + hunter.forward * .035f;
            victimModel.position += palm - victimShoulder.position;
            // Rotate about the secured shoulder so the skull stays in front of the collar through the lift.
            Vector3 crown = FacePoint() - palm;
            Vector3 clearCrown = hunterChest.up + hunterChest.forward * .45f - hunterChest.right * .30f;
            Quaternion liftTurn = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(crown, clearCrown), 80f * lift);
            victimModel.rotation = liftTurn * victimModel.rotation;
            victimModel.position += palm - victimShoulder.position;
        }

        private Vector3 PunchSide => Vector3.ProjectOnPlane(strikingArm.Shoulder.position - holdingArm.Shoulder.position, hunter.up).normalized;
        private Vector3 ElbowPole => -hunter.up + PunchSide * .35f;

        private void ChamberFist(float weight)
        {
            Vector3 chamber = strikingArm.Shoulder.position + hunter.forward * .24f - PunchSide * .045f - hunter.up * .15f;
            Vector3 wrist = Vector3.Lerp(strikingArm.Wrist.position, chamber, weight);
            FrankCoatClearance.Aim(hunterChest, strikingArm.Shoulder, strikingArm.Elbow, strikingArm.Wrist, wrist, ElbowPole);
        }

        private void PlanStraightPunch()
        {
            // Sample the pair at contact so the final target stays fixed while Frank steps through the strike.
            if (!character.ApplyStrikePose(PunchChamberFrame)) return;
            ChamberFist(1f);
            Vector3 start = strikingArm.Wrist.position;

            RestorePose();
            character.ApplyStrikePose(FrankCharacter.FaceHitFrame);
            PlaceHeldVictim(1f);
            Vector3 face = FacePoint();
            Vector3 end = face - (face - start).normalized * .105f;
            FrankCoatClearance.Aim(hunterChest, strikingArm.Shoulder, strikingArm.Elbow, strikingArm.Wrist, end, ElbowPole);
            fistWindup = hunter.InverseTransformPoint(start);
            fistContact = hunter.InverseTransformPoint(strikingArm.Wrist.position);
            strokeDirection = (fistContact - fistWindup).normalized;
            sampledWindup = true;

            RestorePose();
            character.ApplyStrikePose(character.AttackFrame);
            PlaceHeldVictim(progress);
        }

        private void PoseStraightPunch()
        {
            Vector3 direction;
            if (sampledWindup)
            {
                float extension = SmoothProgress(ChamberPhase, 1f, progress);
                FrankCoatClearance.AimOnLine(hunterChest, strikingArm.Shoulder, strikingArm.Elbow, strikingArm.Wrist,
                    hunter.TransformPoint(fistWindup), hunter.TransformPoint(fistContact), extension, ElbowPole);
                direction = hunter.TransformDirection(strokeDirection);
            }
            else
            {
                ChamberFist(SmoothProgress(.20f, ChamberPhase, progress));
                direction = (FacePoint() - strikingArm.Wrist.position).normalized;
            }
            if (progress >= .38f && direction.sqrMagnitude > .001f)
                strikingArm.Wrist.rotation = FrankPunchFist.WristFacing(direction, hunter.up);
        }

        private void PosePunchRecovery()
        {
            int frames = character.AttackFrame - FrankCharacter.FaceHitFrame;
            if (frames < 0 || frames > 3) return;
            Vector3 direction = hunter.TransformDirection(strokeDirection);
            Vector3 contact = hunter.TransformPoint(fistContact);
            Vector3 through = contact + direction * (frames > 0 ? .065f : 0f);
            float easeBack = Mathf.InverseLerp(1f, 4f, frames);
            Vector3 wrist = Vector3.Lerp(through, strikingArm.Wrist.position, easeBack);
            FrankCoatClearance.Aim(hunterChest, strikingArm.Shoulder, strikingArm.Elbow, strikingArm.Wrist, wrist, ElbowPole);
            strikingArm.Wrist.rotation = Quaternion.Slerp(FrankPunchFist.WristFacing(direction, hunter.up), strikingArm.Wrist.rotation, easeBack);
        }

        private void InitializeGrip()
        {
            initializedGrip = true;
            gripStart = hunter.InverseTransformPoint(holdingArm.Wrist.position);
            wristRest = Quaternion.Inverse(hunter.rotation) * holdingArm.Wrist.rotation;
            gazeTarget = HunterFace();
            if (victimCamera) eyeAtGrab = victimCamera.transform.position;
            eyeStarted = Time.time;
            Vector3 raisedPalm = holdingArm.Wrist.position + Vector3.up * .19f + hunter.forward * .035f;
            Vector3 raisedFace = FacePoint() + raisedPalm - victimShoulder.position - hunter.forward * .12f;
            var offset = raisedFace - strikingArm.Shoulder.position;
            var excess = offset - Vector3.ClampMagnitude(offset, strikingArm.Reach * .77f);
            // Solve the pull once at contact. Re-solving it from the moving torso bends the holding arm in both directions.
            Vector3 pull = Vector3.ClampMagnitude(-excess, .55f);
            // Keep the shoulder contact in front of the coat as the punching arm closes in.
            Vector3 front = hunter.forward;
            gripPull = hunter.InverseTransformDirection(Vector3.ProjectOnPlane(pull, front) + front * Mathf.Max(Vector3.Dot(pull, front), -.10f));
        }

        private void PoseWatcherHands(float weight)
        {
            if (!reaction || !reaction.IsConfigured || weight <= 0f) return;
            var wrist = holdingArm.Wrist.position;
            var forearm = holdingArm.Elbow.position;
            Vector3 along = (forearm - wrist).normalized;
            if (victim.World && victim.World.Installed(victim.BodyId, SkeletonSlot.RightArm))
                Brace(wristBrace, Vector3.Lerp(wrist, forearm, .13f), along, weight);
            if (victim.World && victim.World.Installed(victim.BodyId, SkeletonSlot.LeftArm))
                Brace(forearmBrace, Vector3.Lerp(wrist, forearm, .57f), along, weight);
        }

        private void Brace(Arm arm, Vector3 contact, Vector3 along, float weight)
        {
            if (!arm.Ready) return;
            Vector3 side = Vector3.ProjectOnPlane(arm.Shoulder.position - contact, along).normalized;
            Vector3 wristTarget = contact + side * .045f;
            arm.Aim(Vector3.Lerp(arm.Wrist.position, wristTarget, weight), side - hunter.up);
        }

        private Vector3 FacePoint()
        {
            if (floatingSkull && floatingSkull.TryGetLivingPose(out var living, out _)) return living;
            return victimHead ? victimHead.position : victimModel.position + Vector3.up;
        }

        private Vector3 HunterFace() => hunterHead ? hunterHead.position : hunter.position + Vector3.up * 1.3f;

        private void PositionFirstPersonEye()
        {
            // The wrist lifts the skeleton, not its first-person camera.
            var camera = victimCamera.transform;
            float elapsed = Time.time - eyeStarted;
            float sway = Mathf.Sin(elapsed * 7f) * .012f;
            float dip = Mathf.Sin(elapsed * 10f) * .009f;
            Vector3 desired = eyeAtGrab + hunter.right * sway + Vector3.up * dip;
            Vector3 eye = eyeClamp.Resolve(victim.transform, eyeAtGrab, desired, CameraWallClamp.NearPlaneRadius(victimCamera), ~0);
            Vector3 look = gazeTarget - eye;
            var gaze = Quaternion.LookRotation(look.sqrMagnitude > .001f ? look : -hunter.forward);
            camera.SetPositionAndRotation(eye, gaze * Quaternion.Euler(0f, 0f, sway * 54f));
        }

        public Vector3 SkullLaunch(Vector3 forward) =>
            StrikeLaunch(sampledWindup && hunter ? hunter.TransformDirection(strokeDirection) : forward, forward);

        public static Vector3 StrikeLaunch(Vector3 stroke, Vector3 facing)
        {
            var direction = Vector3.ProjectOnPlane(stroke, Vector3.up);
            var forward = Vector3.ProjectOnPlane(facing, Vector3.up).normalized;
            if (direction.sqrMagnitude < .01f || Vector3.Dot(direction.normalized, forward) <= .05f)
                direction = forward;
            return direction.normalized * 7f + Vector3.up * 1.2f;
        }

        private static float SmoothProgress(float from, float to, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        public void Release()
        {
            ReleaseVictim();
            sampledWindup = followingStroke = false;
        }

        private void ReleaseVictim()
        {
            RestorePose();
            actionLock?.Dispose();
            actionLock = null;
            victim = null;
            reaction = null;
            floatingSkull = null;
            victimShoulder = null;
            victimHead = null;
            victimModel = null;
            victimCamera = null;
            if (victimCadence) victimCadence.PoseAlreadyStepped = false;
            victimCadence = null;
            initializedGrip = false;
        }

        private void RestorePose()
        {
            if (reaction) reaction.Restore();
            if (applied && victimModel) victimModel.SetLocalPositionAndRotation(modelPosition, modelRotation);
            applied = false;
        }

        private readonly struct Arm
        {
            public readonly Transform Shoulder, Wrist;
            public readonly Transform Elbow;

            public Arm(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand)
            {
                Shoulder = CharacterBones.Resolve(animator, upper);
                Elbow = CharacterBones.Resolve(animator, lower);
                Wrist = CharacterBones.Resolve(animator, hand);
            }

            public bool Ready => Shoulder && Elbow && Wrist;
            public float Reach => Vector3.Distance(Shoulder.position, Elbow.position) + Vector3.Distance(Elbow.position, Wrist.position);
            public void Aim(Vector3 goal, Vector3 pole) => ItemCarryPose.SolveArm(Shoulder, Elbow, Wrist, goal, pole);
        }

        private void OnDisable() => Release();
    }
}
