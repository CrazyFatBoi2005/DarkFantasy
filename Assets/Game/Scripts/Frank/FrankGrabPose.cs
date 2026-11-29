using System;
using System.Collections.Generic;
using DarkFantasy.EventFocus;
using DarkFantasy.Cadence;
using DarkFantasy.Locomotion;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using UnityEngine;
using UnityEngine.Rendering;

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
        private readonly List<Renderer> hiddenRenderers = new();
        private Renderer[] victimRenderers = Array.Empty<Renderer>();
        private Transform victimHips, victimSpine, victimChest, victimNeck, victimHeadBone;
        private Arm leftLeg, rightLeg;
        private Arm holdingArm, strikingArm, wristBrace, forearmBrace;
        private FrankCharacter character;
        private Vector3 gripStart, fistWindup, fistContact, strokeDirection, headForward;
        private Quaternion wristRest;
        private bool initializedGrip, sampledWindup, followingStroke;
        private SkeletonBody victim;
        private WatcherGrabReaction reaction;
        private WatcherFloatingSkull floatingSkull;
        private readonly CameraWallClamp eyeClamp = new();
        private Camera victimCamera;
        private PoseCadenceHold victimCadence;
        private Vector3 eyeAtGrab;
        [Tooltip("Fraction of the normal field of view at the top of the lift.")]
        [SerializeField, Range(.5f, 1f)] private float raisedGripFieldOfView = .72f;

        [Header("Night capture camera")]
        [SerializeField, Min(.01f)] private float nightEyeResponse = .14f;
        [SerializeField, Min(.01f)] private float nightAimResponse = .095f;
        [Header("Night capture grip")]
        [SerializeField, Range(0f, 60f)] private float nightWristLimit = 29f;
        [SerializeField, Range(0f, 100f)] private float nightGripClosure = 52f;

        private float eyeStarted, followedEyeHeight, eyeFieldOfView;
        private IDisposable actionLock;
        private Vector3 modelPosition;
        private Quaternion modelRotation;
        private float progress;
        private int strikeTick;
        private bool applied;
        private SkinnedMeshRenderer frankSkin;
        private bool gripFramed, cameraSkinningActive, originalSkinRecalculation;
        private bool nightEscort;
        private float escortGrip, nightStrike;
        private bool windowPull, windowChestPosed;
        private bool nightEyeInitialized;
        private Vector3 nightEyePosition, nightEyeVelocity, nightAimPoint;
        private Vector3 windowShoulder, windowBrace, windowCatch;
        private Quaternion windowChestRest, nightWristBind;
        private PlayerRagdoll windowDrag;
        private EventFocusPlayer captiveFocus;
        private Transform windowFocusTarget;
        private float windowReach, windowLift, windowAcross, windowSettle;
        private Quaternion shoulderBeforeCamera, elbowBeforeCamera, wristBeforeCamera;

        private void Awake()
        {
            var animator = GetComponent<Animator>();
            if (!animator.isHuman) return;
            character = GetComponent<FrankCharacter>();
            frankSkin = GetComponentInChildren<SkinnedMeshRenderer>();
            hunterHead = animator.GetBoneTransform(HumanBodyBones.Head);
            if (hunterHead) headForward = hunterHead.InverseTransformDirection(transform.forward);
            hunterChest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (!hunterChest) hunterChest = animator.GetBoneTransform(HumanBodyBones.Spine);
            holdingArm = new Arm(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            if (holdingArm.Ready)
                nightWristBind = FrankPunchFist.WristBindRotation(frankSkin, holdingArm.Elbow, holdingArm.Wrist);
            strikingArm = new Arm(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
        }

        public bool CanHold(Transform member) => holdingArm.Ready && strikingArm.Ready && member.TryGetComponent<SkeletonBody>(out var body) &&
            body.Model && body.Model.transform != member && body.Socket(GrabShoulder);

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += PresentForVictimCamera;
            RenderPipelineManager.endCameraRendering += RestoreAfterCamera;
        }

        public void Present(Transform member, Transform facing, float phase, int tick, bool followThrough)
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
                victimHips = CharacterBones.Resolve(victim.Model, HumanBodyBones.Hips);
                victimSpine = CharacterBones.Resolve(victim.Model, HumanBodyBones.Spine);
                victimChest = CharacterBones.Resolve(victim.Model, HumanBodyBones.Chest);
                victimNeck = CharacterBones.Resolve(victim.Model, HumanBodyBones.Neck);
                victimHeadBone = CharacterBones.Resolve(victim.Model, HumanBodyBones.Head);
                leftLeg = new Arm(victim.Model, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
                rightLeg = new Arm(victim.Model, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
                wristBrace = new Arm(victim.Model, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
                forearmBrace = new Arm(victim.Model, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
                victimCamera = victim.Local ? victim.PlayerView : null;
                windowDrag = victim.GetComponent<PlayerRagdoll>();
                captiveFocus = victim.Local ? victim.GetComponent<EventFocusPlayer>() : null;
                if (victimCamera) victimRenderers = victimModel.GetComponentsInChildren<Renderer>();
                victimCadence = victim.GetComponent<PoseCadenceHold>();
                if (victimCadence) victimCadence.PoseAlreadyStepped = true;
                var gate = member.GetComponent<PlayerActionLocks>() ?? member.gameObject.AddComponent<PlayerActionLocks>();
                actionLock = gate.Acquire();
            }
            hunter = facing;
            progress = phase;
            strikeTick = tick;
        }

        public void PresentNightEscort(Transform member, Transform facing, float grip, float strike)
        {
            Present(member, facing, 0f, FrankCharacter.GrabFrame, false);
            if (!victim) return;
            nightEscort = true;
            windowPull = false;
            escortGrip = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(grip));
            nightStrike = strike;
        }

        public void PresentNightWindowPull(Transform member, Transform facing, float reach, float lift,
            float across, float settle, Vector3 shoulder, Vector3 brace, Transform focusTarget)
        {
            PresentNightEscort(member, facing, reach, -1f);
            if (!victim) return;
            windowPull = true;
            windowShoulder = shoulder;
            windowFocusTarget = focusTarget;
            windowBrace = brace;
            windowReach = reach;
            windowLift = lift;
            windowAcross = across;
            windowSettle = settle;
        }

        internal bool WindowDragCleared(Transform opening, float clearance) =>
            !windowDrag || !windowDrag.CaptureDragActive || windowDrag.CaptureClearedWindow(opening, clearance);

        public void ReleaseNightEscort()
        {
            if (!nightEscort) return;
            nightEscort = false;
            Release();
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

            if (nightEscort)
            {
                PlaceEscortedVictim();
                return;
            }
            PlaceHeldVictim(progress, strikeTick);
            if (!sampledWindup && progress >= ChamberPhase && character)
                PlanStraightPunch();

            if (character) character.CloseHoldingHand();
            PoseWatcherHands(SmoothProgress(.08f, .34f, progress));
            if (floatingSkull) floatingSkull.SnapToLivingPose();
            PoseStraightPunch();
            FaceHeldWatcher();

            if (victimCamera && victimCamera.isActiveAndEnabled)
                PositionFirstPersonEye();
        }

        private void PlaceHeldVictim(float phase, int tick)
        {
            victimModel.GetLocalPositionAndRotation(out modelPosition, out modelRotation);
            applied = true;
            if (reaction) reaction.Sample(victim.Model, phase, 1f);
            Quaternion faceHunter = Quaternion.LookRotation(-hunter.forward);
            victimModel.rotation = faceHunter * modelRotation;
            if (reaction && reaction.IsConfigured) HangVertically();
            if (!initializedGrip) InitializeGrip();
            float lift = SmoothProgress(FrankCharacter.GrabFrame, FrankCharacter.RaisedGripTick, tick);
            Vector3 shoulder = holdingArm.Shoulder.position;
            float strikeStep = SmoothProgress(FrankCharacter.RaisedGripTick + 1, FrankCharacter.ImpactTick, tick);
            Vector3 highWrist = shoulder + PunchSide * Mathf.Lerp(.12f, .43f, strikeStep) + hunter.forward * .15f;
            highWrist.y = HunterFace().y + Mathf.Lerp(.36f, -.065f, strikeStep);
            Vector3 wristTarget = Vector3.Lerp(hunter.TransformPoint(gripStart), highWrist, lift);
            FrankCoatClearance.Aim(hunterChest, holdingArm.Shoulder, holdingArm.Elbow, holdingArm.Wrist, wristTarget,
                -PunchSide + hunter.forward * .55f);
            Vector3 fingers = (hunter.forward + hunter.up * (.30f * lift)).normalized;
            Quaternion holdingRotation = FrankPunchFist.WristFacing(fingers, hunter.up, left: true);
            holdingArm.Wrist.rotation = Quaternion.Slerp(hunter.rotation * wristRest, holdingRotation, .80f);
            Vector3 palm = holdingArm.Wrist.position + fingers * .080f + hunter.up * (.05f * lift);
            victimModel.position += palm - ClavicleContact();
        }

        private void PlaceEscortedVictim()
        {
            if (windowPull)
            {
                PoseWindowPull();
                return;
            }

            if (windowDrag && windowDrag.CaptureDragActive)
            {
                if (nightStrike >= 0f)
                {
                    windowDrag.DriveCaptureDrag(windowShoulder, Quaternion.identity);
                    PoseNightHoldingHand(windowDrag.CaptureGripPosition, 1f, 1f);
                    PoseNightKnockout();
                    return;
                }

                // The screen is now dark. Return the living rig before the basement escort.
                windowDrag.EndCaptureDrag();
            }

            victimModel.GetLocalPositionAndRotation(out modelPosition, out modelRotation);
            applied = true;
            if (reaction) reaction.Sample(victim.Model, .2f, escortGrip);
            var escortFacing = Quaternion.LookRotation(-hunter.forward);
            victimModel.rotation = Quaternion.Slerp(victimModel.rotation, escortFacing * modelRotation, escortGrip);
            if (reaction && reaction.IsConfigured) HangVertically();

            Vector3 wrist = Vector3.Lerp(holdingArm.Wrist.position, ClavicleContact(), escortGrip);
            Vector3 carryWrist = holdingArm.Shoulder.position - hunter.right * .20f
                - hunter.up * .32f - hunter.forward * .20f;
            if (nightStrike >= 0f) carryWrist += hunter.forward * .66f;
            wrist = Vector3.Lerp(wrist, carryWrist, escortGrip);
            FrankCoatClearance.Aim(hunterChest, holdingArm.Shoulder, holdingArm.Elbow, holdingArm.Wrist,
                wrist, -hunter.right - hunter.forward * .3f);
            Vector3 fingers = (hunter.right - hunter.up * .2f).normalized;
            holdingArm.Wrist.rotation = FrankPunchFist.WristFacing(fingers, hunter.up, left: true);
            Vector3 palm = holdingArm.Wrist.position + fingers * .08f;
            victimModel.position += (palm - ClavicleContact()) * escortGrip;
            if (character) character.CloseHoldingHand();
            if (floatingSkull) floatingSkull.SnapToLivingPose();
            if (nightStrike >= 0f) PoseNightKnockout();
        }

        private void PoseWindowPull()
        {
            Vector3 contact = victimNeck ? Vector3.Lerp(victimShoulder.position, victimNeck.position, .23f)
                : victimShoulder.position;
            if (windowDrag && !windowDrag.CaptureDragActive && windowReach >= .995f &&
                windowDrag.BeginCaptureDrag(contact, victim.Model, hunter))
                windowCatch = contact;
            if (windowDrag && windowDrag.CaptureDragActive)
            {
                float bend = 52f * windowAcross * (1f - windowSettle);
                var lean = Quaternion.AngleAxis(bend, -hunter.right);
                windowDrag.DriveCaptureDrag(Vector3.Lerp(windowCatch, windowShoulder, windowLift), lean);
                contact = windowDrag.CaptureGripPosition;
            }

            if (hunterChest)
            {
                windowChestRest = hunterChest.localRotation;
                windowChestPosed = true;
                float lean = Mathf.Lerp(24f, -13f, windowAcross) * windowReach * (1f - .8f * windowSettle);
                hunterChest.rotation = Quaternion.AngleAxis(lean, hunter.right) * hunterChest.rotation;
            }

            PoseNightHoldingHand(contact, windowReach, windowLift);

            float brace = windowReach * (1f - Mathf.SmoothStep(0f, 1f, windowAcross * 1.7f));
            Vector3 support = Vector3.Lerp(strikingArm.Wrist.position, windowBrace, brace);
            FrankCoatClearance.Aim(hunterChest, strikingArm.Shoulder, strikingArm.Elbow, strikingArm.Wrist,
                support, hunter.right - hunter.up * .35f);

            if (floatingSkull) floatingSkull.SnapToLivingPose();
            if (victimCamera && victimCamera.isActiveAndEnabled)
            {
                Vector3 eye = victimCamera.transform.position;
                if (windowDrag && windowDrag.CaptureDragActive)
                {
                    Vector3 draggedEye = (victimHeadBone ? victimHeadBone.position : FacePoint()) + Vector3.up * .08f;
                    eye = Vector3.Lerp(draggedEye, NightKnockoutEye(), windowSettle);
                }
                MoveNightCamera(eye, moveEye: windowDrag && windowDrag.CaptureDragActive);

                // The witness still looks at the window. Only the captive's own focus follows Frank.
                if (captiveFocus) captiveFocus.AimAtDuring(windowFocusTarget, nightAimPoint);
            }
        }

        private void PoseNightHoldingHand(Vector3 contact, float reach, float lifted)
        {
            Vector3 fingers = (hunter.forward - hunter.up * .32f).normalized;
            Vector3 wrist = Vector3.Lerp(holdingArm.Wrist.position, contact - fingers * .065f, reach);
            FrankCoatClearance.Aim(hunterChest, holdingArm.Shoulder, holdingArm.Elbow, holdingArm.Wrist,
                wrist, -hunter.right - hunter.up * .45f);

            // The cuff shares skin weights with the hand. Keep its swing and twist close to the bind pose.
            Quaternion neutral = holdingArm.Elbow.rotation * nightWristBind;
            Quaternion aimed = FrankPunchFist.WristFacing(fingers, hunter.up, left: true);
            Quaternion grip = Quaternion.RotateTowards(neutral, aimed, nightWristLimit);
            holdingArm.Wrist.rotation = Quaternion.Slerp(holdingArm.Wrist.rotation, grip, reach);
            if (character) character.SetNightHoldingHand(reach * Mathf.Lerp(18f, nightGripClosure, lifted));
        }

        private void MoveNightCamera(Vector3 eye, bool moveEye)
        {
            Vector3 aim = HunterFace() + hunter.up * .14f;
            float dt = Time.deltaTime;
            if (!nightEyeInitialized)
            {
                nightEyeInitialized = true;
                nightEyePosition = victimCamera.transform.position;
                nightEyeVelocity = Vector3.zero;
                nightAimPoint = aim;
            }

            // Render a damped eye motion over the physics pose. Joint contact can move the skull within one frame.
            if (moveEye)
            {
                nightEyePosition = Vector3.SmoothDamp(nightEyePosition, eye, ref nightEyeVelocity,
                    nightEyeResponse, Mathf.Infinity, dt);
                victimCamera.transform.position = nightEyePosition;
            }
            else
            {
                nightEyePosition = eye;
                nightEyeVelocity = Vector3.zero;
            }
            nightAimPoint = Vector3.Lerp(nightAimPoint, aim, 1f - Mathf.Exp(-dt / nightAimResponse));
        }

        private Vector3 NightKnockoutEye() =>
            HunterFace() + hunter.forward * .76f + hunter.right * .07f - hunter.up * .11f;

        private void PoseNightKnockout()
        {
            // Frame the cued hand and Frank's face above the held body's shoulder, away from the coat.
            Vector3 eye = NightKnockoutEye();
            Vector3 shoulder = strikingArm.Shoulder.position;
            Vector3 windup = shoulder + hunter.right * .27f - hunter.forward * .14f + hunter.up * .12f;
            Vector3 contact = eye - hunter.forward * .10f;
            float stroke = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.44f, 1f, nightStrike));
            Vector3 wrist = nightStrike < .44f
                ? Vector3.Lerp(strikingArm.Wrist.position, windup, nightStrike / .44f)
                : Vector3.Lerp(windup, contact, stroke);
            FrankCoatClearance.Aim(hunterChest, strikingArm.Shoulder, strikingArm.Elbow, strikingArm.Wrist,
                wrist, hunter.right - hunter.up * .4f);
            strikingArm.Wrist.rotation = FrankPunchFist.WristFacing((contact - windup).normalized, hunter.up);
            if (victimCamera && victimCamera.isActiveAndEnabled)
            {
                MoveNightCamera(eye, moveEye: true);
                Vector3 look = nightAimPoint - nightEyePosition;
                if (look.sqrMagnitude > .001f)
                    victimCamera.transform.rotation = Quaternion.LookRotation(look) *
                        Quaternion.Euler(stroke * 8f, 0f, stroke * 13f);
            }
        }

        private Vector3 ClavicleContact()
        {
            Vector3 skull = FacePoint();
            Vector3 clavicle = victimNeck ? Vector3.Lerp(victimShoulder.position, victimNeck.position, .62f) : victimShoulder.position;
            // Keep the contact below the skull on the inner clavicle while the legs hang from the hold.
            return skull + hunter.up * Vector3.Dot(clavicle - skull, hunter.up);
        }

        private void HangVertically()
        {
            Vector3 down = -hunter.up;
            Vector3 facing = -hunter.forward;
            // The flinch clip includes a curled falling pose. Align the weight-bearing chain before pinning the shoulder.
            Align(victimHips, victimSpine, -down);
            Align(victimSpine, victimChest, -down);
            Align(victimChest, victimNeck, -down);
            Align(victimNeck, victimHeadBone, -down + facing * .06f);
            Dangle(leftLeg, facing * .055f);
            Dangle(rightLeg, -facing * .045f);

            void Dangle(Arm leg, Vector3 stagger)
            {
                if (leg.Ready) leg.Aim(leg.Shoulder.position + down * (.96f * leg.Reach) + stagger, facing);
            }

        }

        private static void Align(Transform bone, Transform tip, Vector3 direction, float weight = 1f)
        {
            if (!bone || !tip || !tip.IsChildOf(bone) || weight <= 0f) return;
            Vector3 current = tip.position - bone.position;
            if (current.sqrMagnitude > .0001f)
                bone.rotation = Quaternion.Slerp(Quaternion.identity,
                    Quaternion.FromToRotation(current, direction), weight) * bone.rotation;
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
            PlaceHeldVictim(1f, FrankCharacter.ImpactTick);
            Vector3 face = FacePoint();
            Vector3 end = face - (face - strikingArm.Shoulder.position).normalized * .12f;
            FrankCoatClearance.Aim(hunterChest, strikingArm.Shoulder, strikingArm.Elbow, strikingArm.Wrist, end, ElbowPole);
            fistWindup = hunter.InverseTransformPoint(start);
            fistContact = hunter.InverseTransformPoint(strikingArm.Wrist.position);
            strokeDirection = (fistContact - fistWindup).normalized;
            sampledWindup = true;

            RestorePose();
            character.ApplyStrikePose(character.AttackFrame);
            PlaceHeldVictim(progress, strikeTick);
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
            if (victimCamera)
            {
                eyeAtGrab = victimCamera.transform.position;
                followedEyeHeight = eyeAtGrab.y;
                eyeFieldOfView = victimCamera.fieldOfView;
                if (frankSkin)
                {
                    originalSkinRecalculation = frankSkin.forceMatrixRecalculationPerRender;
                    // Extra cameras in the same frame must skin the restored third-person arm pose.
                    frankSkin.forceMatrixRecalculationPerRender = true;
                    cameraSkinningActive = true;
                }
            }
            eyeStarted = Time.time;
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

        private void FaceHeldWatcher()
        {
            if (!hunterHead) return;

            // Lift the brim with Frank's gaze as Watcher rises above him.
            Vector3 toSkull = FacePoint() - hunterHead.position;
            Vector3 right = hunter.right;
            Vector3 forward = Vector3.ProjectOnPlane(hunterHead.TransformDirection(headForward), right);
            Vector3 direction = Vector3.ProjectOnPlane(toSkull, right);
            float lift = Mathf.Clamp(Vector3.SignedAngle(forward, direction, -right), 0f, 60f);
            hunterHead.rotation = Quaternion.AngleAxis(lift, -right) * hunterHead.rotation;
        }

        private void PositionFirstPersonEye()
        {
            var camera = victimCamera.transform;
            float elapsed = Time.time - eyeStarted;
            float sway = Mathf.Sin(elapsed * 7f) * .012f;
            float dip = Mathf.Sin(elapsed * 10f) * .009f;
            // Keep the point of view above the clavicle while the body rises along the original horizontal anchor.
            float skullEye = FacePoint().y + .070f;
            followedEyeHeight = Mathf.Lerp(followedEyeHeight, Mathf.Max(eyeAtGrab.y, skullEye),
                1f - Mathf.Exp(-26f * Time.deltaTime));
            Vector3 desired = eyeAtGrab + hunter.right * sway;
            desired.y = followedEyeHeight + dip;
            // Tighten the portrait as the eye rises, so the winding arm stays below frame until it comes forward.
            float portrait = SmoothProgress(.25f, .70f, followedEyeHeight - eyeAtGrab.y);
            victimCamera.fieldOfView = eyeFieldOfView * Mathf.Lerp(1f, raisedGripFieldOfView, portrait);
            Vector3 eye = eyeClamp.Resolve(victim.transform, eyeAtGrab, desired, CameraWallClamp.NearPlaneRadius(victimCamera), ~0);

            Vector3 look = HunterFace() + hunter.up * .13f - eye;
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
            if (nightEscort) return;
            ReleaseVictim();
            sampledWindup = followingStroke = false;
        }

        private void ReleaseVictim()
        {
            RestorePose();
            if (windowDrag) windowDrag.EndCaptureDrag();
            windowDrag = null;
            captiveFocus = null;
            windowFocusTarget = null;
            nightEyeInitialized = false;
            nightEscort = false;
            actionLock?.Dispose();
            actionLock = null;
            victim = null;
            reaction = null;
            floatingSkull = null;
            victimShoulder = null;
            victimHead = null;
            victimModel = null;
            RestoreCameraVisibility();
            if (victimCamera && initializedGrip) victimCamera.fieldOfView = eyeFieldOfView;
            if (cameraSkinningActive && frankSkin) frankSkin.forceMatrixRecalculationPerRender = originalSkinRecalculation;
            cameraSkinningActive = false;
            victimCamera = null;
            victimRenderers = Array.Empty<Renderer>();
            if (victimCadence) victimCadence.PoseAlreadyStepped = false;
            victimCadence = null;
            initializedGrip = false;
        }

        private void FrameHoldingArm(Camera camera)
        {
            Vector3 wrist = camera.WorldToViewportPoint(holdingArm.Wrist.position);
            const float gripHeightInView = .18f;
            if (wrist.z <= camera.nearClipPlane || wrist.y <= gripHeightInView) return;

            shoulderBeforeCamera = holdingArm.Shoulder.localRotation;
            elbowBeforeCamera = holdingArm.Elbow.localRotation;
            wristBeforeCamera = holdingArm.Wrist.localRotation;
            gripFramed = true;

            // The first-person pose frames the holding wrist near the lower edge without moving the camera toward Frank.
            Vector3 target = camera.ViewportToWorldPoint(new Vector3(wrist.x, gripHeightInView, wrist.z));
            FrankCoatClearance.Aim(hunterChest, holdingArm.Shoulder, holdingArm.Elbow, holdingArm.Wrist, target,
                -PunchSide + hunter.forward * .55f);
            holdingArm.Wrist.localRotation = wristBeforeCamera;
        }

        private void PresentForVictimCamera(ScriptableRenderContext _, Camera camera)
        {
            if (camera != victimCamera || !victim || victim.AshDead) return;
            if (!gripFramed && cameraSkinningActive && hunter && initializedGrip) FrameHoldingArm(camera);
            foreach (Renderer renderer in victimRenderers) HideRenderer(renderer);
            if (victim.World)
                foreach (Renderer renderer in victim.InstalledArms()) HideRenderer(renderer);
        }

        private void HideRenderer(Renderer renderer)
        {
            if (!renderer || renderer.forceRenderingOff) return;
            renderer.forceRenderingOff = true;
            hiddenRenderers.Add(renderer);
        }

        private void RestoreAfterCamera(ScriptableRenderContext _, Camera camera)
        {
            if (camera == victimCamera) RestoreCameraVisibility();
        }

        private void RestoreCameraVisibility()
        {
            if (gripFramed)
            {
                holdingArm.Shoulder.localRotation = shoulderBeforeCamera;
                holdingArm.Elbow.localRotation = elbowBeforeCamera;
                holdingArm.Wrist.localRotation = wristBeforeCamera;
                gripFramed = false;
            }
            foreach (Renderer renderer in hiddenRenderers)
                if (renderer) renderer.forceRenderingOff = false;
            hiddenRenderers.Clear();
        }

        private void RestorePose()
        {
            if (windowChestPosed && hunterChest) hunterChest.localRotation = windowChestRest;
            windowChestPosed = false;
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

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= PresentForVictimCamera;
            RenderPipelineManager.endCameraRendering -= RestoreAfterCamera;
            nightEscort = false;
            Release();
        }
    }
}
