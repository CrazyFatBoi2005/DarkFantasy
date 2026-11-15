using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.Map
{
    [DefaultExecutionOrder(350)]
    [DisallowMultipleComponent]
    public sealed class MapReadingPresentation : MonoBehaviour
    {
        [Header("Reading sequence")]
        [SerializeField, Min(.01f)] private float liftSeconds = .18f;
        [SerializeField, Min(.01f)] private float unfoldSeconds = .30f;
        [SerializeField, Min(.01f)] private float settleSeconds = .17f;
        [SerializeField, Min(.01f)] private float closeSeconds = .35f;
        [Header("Folded field sheet A")]
        [SerializeField, Min(.1f)] private float sheetWidth = .42f;
        [SerializeField, Min(.1f)] private float sheetHeight = .28f;
        [Tooltip("Left wrist at the supporting edge: XY are fractions of sheet size, Z is metres below the paper.")]
        [SerializeField] private Vector3 leftGripPoint = new Vector3(-.54f, -.30f, -.022f);
        [Tooltip("Direction of the left fingers along the paper, in sheet XY coordinates.")]
        [SerializeField] private Vector2 leftFingerDirection = new Vector2(1f, .2f);
        [Tooltip("Shared physical position for the owner and observers; never rotates the gameplay camera.")]
        [SerializeField] private Vector2 headOffset = new Vector2(.36f, -.06f);
        [SerializeField, Range(.7f, .99f)] private float reachFraction = .96f;
        [Tooltip("Frames the same world sheet from the head during reading without rotating the gameplay camera.")]
        [SerializeField] private bool frameFirstPerson = true;
        [SerializeField, Tooltip("Frames the sheet while preserving the direction of the player's view.")]
        private float cameraHeightOverSheet = .02f;
        [SerializeField, Range(0, 30)] private float headPitch = 12f;
        private readonly MapReadingMotion motion = new MapReadingMotion();
        private readonly Transform[] bones = new Transform[7];
        private readonly Quaternion[] baseline = new Quaternion[7], written = new Quaternion[7];
        private bool applied;
        private SkinnedMeshRenderer[] skins;
        private bool[] skinUpdates;
        private bool boundsApplied, cameraApplied;
        private MapReadingBodyMask firstPersonBody;
        private Vector3 cameraBase, cameraWritten;
        private Animator animator;
        private Quaternion leftPalmBasis;
        private bool hasLeftPalmBasis;
        private Camera eye;
        private ItemHands items;
        private ItemThrowMotion throwMotion;
        private ZombieRagdoll ragdoll;
        private ProceduralRig rig;
        private MapSession session, networkSource;
        private MapReadingState networkState;
        private bool hasNetworkState;
        private Transform sheet, topFold, rightBottomFold, rightTopFold;
        private readonly Mesh[] meshes = new Mesh[4];
        private readonly MeshRenderer[] panels = new MeshRenderer[4];
        public bool IsReading => motion.Requested;
        public bool ScreenReady => motion.ScreenReady;
        public float Progress => motion.Progress;
        public bool HasSheet => sheet != null;
        // Sample the posed frame, before Update restores bones for the next animation pass.
        public float MaximumGripError { get; private set; } = float.PositiveInfinity;
        public int SelectedFloor { get; private set; } = -1;
        public void SetReading(MapSession source, bool value, bool immediate = false, int floor = -1)
        {
            if (value) GetComponent<MapPingGesture>()?.Cancel();
            session = source;
            SelectedFloor = floor;
            motion.SetReading(value, immediate);
            if (!value && immediate)
            {
                MaximumGripError = float.PositiveInfinity;
                RemovePose(); RestoreCamera(); RestoreBounds(); firstPersonBody?.SetEnabled(false);
                if (sheet) sheet.gameObject.SetActive(false);
            }
        }
        public void ApplyNetworkState(MapSession source, MapReadingState state)
        {
            if (hasNetworkState && networkSource == source && networkState.Equals(state)) return;
            networkSource = source; networkState = state; hasNetworkState = true;
            SetReading(source, state.IsReading, state.Immediate, state.Floor);
        }
        private void Awake()
        {
            eye = GetComponentInChildren<Camera>(true);
            items = GetComponent<ItemHands>(); throwMotion = GetComponent<ItemThrowMotion>();
            ragdoll = GetComponent<ZombieRagdoll>(); rig = GetComponentInChildren<ProceduralRig>();
            foreach (var candidate in GetComponentsInChildren<Animator>(true))
                if (candidate.isHuman && candidate.avatar && candidate.avatar.isValid) { animator = candidate; break; }
            if (!animator) return;
            var ids = new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
                HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.Head };
            for (int i = 0; i < bones.Length; i++) bones[i] = animator.GetBoneTransform(ids[i]);
            var middle = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            var index = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            var little = animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
            if (bones[2] && middle && index && little)
            {
                Vector3 fingers = bones[2].InverseTransformDirection(middle.position - bones[2].position);
                Vector3 normal = bones[2].InverseTransformDirection(-Vector3.Cross(index.position - bones[2].position,
                    little.position - bones[2].position));
                hasLeftPalmBasis = fingers.sqrMagnitude > .000001f && normal.sqrMagnitude > .000001f;
                if (hasLeftPalmBasis) leftPalmBasis = Quaternion.LookRotation(fingers, normal);
            }
        }
        private void Update() { RemovePose(); RestoreCamera(); }
        private bool PoseUnavailable => (ragdoll && (ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising)) ||
            (rig && rig.CrawlWeight > .1f) || (throwMotion && throwMotion.ControlsArmPose) ||
            (TryGetComponent<MapPingGesture>(out var gesture) && gesture.ControlsArmPose);
        private void LateUpdate()
        {
            if (!IsReading && motion.Progress <= 0f) return;
            if (!throwMotion) throwMotion = GetComponent<ItemThrowMotion>();
            if (!session || !session.Definition || session.Exploration == null || PoseUnavailable)
            {
                if (IsReading) GetComponent<PlayerMapView>()?.NotifyDamage();
                SetReading(session, false, true); return;
            }
            if (!items) items = GetComponent<ItemHands>();
            float duration = liftSeconds + unfoldSeconds + settleSeconds;
            motion.Step(Time.unscaledDeltaTime, duration, closeSeconds);
            if (motion.Progress <= 0f) { RestoreBounds(); firstPersonBody?.SetEnabled(false); if (sheet) sheet.gameObject.SetActive(false); return; }
            if (!EnsureSheet()) return;
            EnsureBounds();
            int floor = SelectedFloor >= 0 ? SelectedFloor : Mathf.Max(0, session.Definition.FloorAt(transform.position.y));
            var localView = GetComponent<PlayerMapView>();
            if (localView && localView.IsOpen) floor = localView.SelectedFloor;
            var surface = session.GetComponent<MapPaperSurface>();
            if (!surface) surface = session.gameObject.AddComponent<MapPaperSurface>();
            var material = surface.Get(session, floor);
            if (!material) { sheet.gameObject.SetActive(false); return; }
            foreach (var panel in panels) if (panel.sharedMaterial != material) panel.sharedMaterial = material;
            sheet.gameObject.SetActive(true);
            float lift = MapReadingMotion.Segment(motion.Progress, 0, liftSeconds / duration);
            float first = MapReadingMotion.Segment(motion.Progress, liftSeconds / duration, (liftSeconds + unfoldSeconds * .5f) / duration);
            float second = MapReadingMotion.Segment(motion.Progress, (liftSeconds + unfoldSeconds * .5f) / duration, (liftSeconds + unfoldSeconds) / duration);
            Vector3 head = bones[6] ? bones[6].position : transform.position + Vector3.up * 1.62f;
            Vector3 target = head + transform.forward * headOffset.x + Vector3.up * headOffset.y;
            Vector3 unfolding = head + transform.forward * .26f - Vector3.up * .18f;
            Vector3 pocket = transform.position + Vector3.up * .78f + transform.forward * .28f;
            Vector3 normal = (Vector3.up * .88f - transform.forward * .48f).normalized;
            sheet.SetPositionAndRotation(Vector3.Lerp(pocket, Vector3.Lerp(unfolding, target, second), lift) +
                transform.right * (sheetWidth * .25f * (1f-second)),
                PaperRotation(normal, transform.forward));
            topFold.localRotation = Quaternion.Euler(180f * (1f - first), 0, 0);
            rightBottomFold.localRotation = rightTopFold.localRotation = Quaternion.Euler(0, 180f * (1f - second), 0);
            FitSheet();
            bool ownCamera = UsesOwnerCamera;
            if (ownCamera && animator && firstPersonBody == null) firstPersonBody = new MapReadingBodyMask(animator);
            firstPersonBody?.SetEnabled(ownCamera);
            FrameCamera(IsReading ? lift : motion.Progress);
            // ItemHands resumes immediately on close, so decorative folding cannot own its wrists.
            if (!animator || !animator.isActiveAndEnabled || (!IsReading && items && items.Held)) return;
            for (int i = 0; i < bones.Length; i++) if (bones[i]) baseline[i] = bones[i].localRotation;
            SolveArm(0, Grip(0), lift, -1, sheet.up);
            SolveArm(3, Grip(3), lift, 1, rightTopFold.up);
            if (bones[6]) bones[6].rotation = Quaternion.AngleAxis(headPitch * MapReadingMotion.Segment(motion.Progress,
                (liftSeconds + unfoldSeconds) / duration, 1f), transform.right) * bones[6].rotation;
            for (int i = 0; i < bones.Length; i++) if (bones[i]) written[i] = bones[i].localRotation;
            applied = true;
            MaximumGripError = bones[2] && bones[5]
                ? Mathf.Max(Vector3.Distance(bones[2].position, Grip(0)), Vector3.Distance(bones[5].position, Grip(3)))
                : float.PositiveInfinity;
        }
        private Vector3 Grip(int offset) => offset == 0
            ? sheet.TransformPoint(new Vector3(sheetWidth * leftGripPoint.x, sheetHeight * leftGripPoint.y, leftGripPoint.z))
            : rightTopFold.TransformPoint(new Vector3(sheetWidth * .46f, sheetHeight * .22f, .004f));
        private void FitSheet()
        {
            for (int pass = 0; pass < 4; pass++)
                for (int offset = 0; offset <= 3; offset += 3)
                {
                    if (!bones[offset] || !bones[offset+1] || !bones[offset+2]) continue;
                    float reach = (Vector3.Distance(bones[offset].position, bones[offset+1].position) +
                        Vector3.Distance(bones[offset+1].position, bones[offset+2].position)) * reachFraction;
                    sheet.position += ReachCorrection(bones[offset].position, Grip(offset), reach);
                }
        }
        public static Vector3 ReachCorrection(Vector3 shoulder, Vector3 wrist, float reach)
        {
            Vector3 delta = wrist - shoulder; float length = delta.magnitude;
            return length > reach && length > .00001f ? delta * (Mathf.Max(0, reach) / length - 1f) : Vector3.zero;
        }
        private bool UsesOwnerCamera => frameFirstPerson && eye && eye.isActiveAndEnabled &&
            (!TryGetComponent<DarkFantasy.Net.NetPlayer>(out var player) || !player.IsSpawned || player.IsOwner);
        private void FrameCamera(float weight)
        {
            if (!UsesOwnerCamera || !bones[6] || firstPersonBody == null || !firstPersonBody.Available) return;
            cameraBase = eye.transform.localPosition;
            float forward = Vector3.Dot(eye.transform.position - bones[6].position, transform.forward);
            Vector3 framed = eye.transform.position - transform.forward * Mathf.Max(0, forward);
            framed.y = bones[6].position.y + headOffset.y + cameraHeightOverSheet;
            eye.transform.position = Vector3.Lerp(eye.transform.position, framed, weight);
            cameraWritten = eye.transform.localPosition; cameraApplied = true;
        }
        private void RestoreCamera()
        {
            if (!cameraApplied) return;
            if (eye) eye.transform.localPosition = RestoreCameraPosition(eye.transform.localPosition, cameraBase, cameraWritten);
            cameraApplied = false;
        }
        public static Vector3 RestoreCameraPosition(Vector3 current, Vector3 baseline, Vector3 written)
        {
            // Step smoothing owns height independently of the reading camera's forward offset.
            if (Mathf.Abs(current.x - written.x) < .0001f) current.x = baseline.x;
            if (Mathf.Abs(current.y - written.y) < .0001f) current.y = baseline.y;
            if (Mathf.Abs(current.z - written.z) < .0001f) current.z = baseline.z;
            return current;
        }
        private void EnsureBounds()
        {
            if (boundsApplied || !animator) return;
            if (skins == null)
            {
                skins = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                skinUpdates = new bool[skins.Length];
            }
            for (int i = 0; i < skins.Length; i++) if (skins[i])
            { skinUpdates[i] = skins[i].updateWhenOffscreen; skins[i].updateWhenOffscreen = true; }
            boundsApplied = true;
        }
        private void RestoreBounds()
        {
            if (!boundsApplied) return;
            for (int i = 0; i < skins.Length; i++)
                if (skins[i] && skins[i].updateWhenOffscreen) skins[i].updateWhenOffscreen = skinUpdates[i];
            boundsApplied = false;
        }
        private void SolveArm(int offset, Vector3 target, float weight, float side, Vector3 handDirection)
        {
            var upper = bones[offset]; var lower = bones[offset + 1]; var hand = bones[offset + 2];
            if (!upper || !lower || !hand) return;
            Vector3 a = lower.position - upper.position, b = hand.position - lower.position;
            if (a.sqrMagnitude < .00001f || b.sqrMagnitude < .00001f) return;
            TwoBoneIk.Solve(upper.position, a.magnitude, b.magnitude, target,
                transform.right * side - transform.up, out Vector3 elbow, out Vector3 end);
            RotateToward(upper, a, elbow - upper.position, weight);
            RotateToward(lower, hand.position - lower.position, end - elbow, weight);
            if (offset == 0 && hasLeftPalmBasis)
            {
                Vector2 direction = leftFingerDirection.sqrMagnitude > .000001f ? leftFingerDirection : Vector2.right;
                // A finger direction alone leaves wrist roll unconstrained and exposes an upright palm.
                hand.rotation = Quaternion.Slerp(hand.rotation, PalmRotation(leftPalmBasis,
                    sheet.TransformDirection(new Vector3(direction.x, direction.y, 0)), sheet.forward), weight);
                return;
            }
            var finger = animator.GetBoneTransform(offset == 0 ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            RotateToward(hand, finger ? finger.position - hand.position : hand.position - lower.position, handDirection, weight);
        }
        public static Quaternion PalmRotation(Quaternion localBasis, Vector3 fingerDirection, Vector3 palmNormal)
            => Quaternion.LookRotation(fingerDirection, palmNormal) * Quaternion.Inverse(localBasis);
        public static Quaternion PaperRotation(Vector3 normal, Vector3 playerForward)
            // Facing the player makes paper +X agree with the character's right, avoiding crossed arms.
            => Quaternion.LookRotation(normal, Vector3.ProjectOnPlane(-playerForward, normal));
        private static void RotateToward(Transform bone, Vector3 from, Vector3 to, float weight)
        {
            if (from.sqrMagnitude > .00001f && to.sqrMagnitude > .00001f)
                bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, to), weight) * bone.rotation;
        }
        private bool EnsureSheet()
        {
            if (sheet) return true;
            sheet = new GameObject("Reading map A · folded field sheet").transform; sheet.SetParent(transform, false);
            topFold = new GameObject("First fold").transform; topFold.SetParent(sheet, false);
            rightBottomFold = new GameObject("Second fold bottom").transform; rightBottomFold.SetParent(sheet, false);
            rightTopFold = new GameObject("Second fold top").transform; rightTopFold.SetParent(topFold, false);
            MakePanel(0, sheet, -1, -1); MakePanel(1, rightBottomFold, 1, -1);
            MakePanel(2, topFold, -1, 1); MakePanel(3, rightTopFold, 1, 1);
            return true;
        }
        private void MakePanel(int index, Transform parent, int x, int y)
        {
            var part = new GameObject("Paper panel " + index); part.transform.SetParent(parent, false);
            float left = x < 0 ? -sheetWidth * .5f : 0, right = x < 0 ? 0 : sheetWidth * .5f;
            float bottom = y < 0 ? -sheetHeight * .5f : 0, top = y < 0 ? 0 : sheetHeight * .5f;
            var mesh = new Mesh { name = "Field sheet quadrant " + index };
            float z = index * .00035f;
            mesh.vertices = new[] { new Vector3(left,bottom,z), new Vector3(right,bottom,z), new Vector3(right,top,z), new Vector3(left,top,z) };
            // Paper +Y points toward the reader; printed north stays at the far edge.
            mesh.uv = new[] { new Vector2(left/sheetWidth+.5f,.5f-bottom/sheetHeight), new Vector2(right/sheetWidth+.5f,.5f-bottom/sheetHeight),
                new Vector2(right/sheetWidth+.5f,.5f-top/sheetHeight), new Vector2(left/sheetWidth+.5f,.5f-top/sheetHeight) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 }; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            meshes[index] = mesh; part.AddComponent<MeshFilter>().sharedMesh = mesh;
            panels[index] = part.AddComponent<MeshRenderer>();
            panels[index].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            panels[index].receiveShadows = false;
        }
        private void RemovePose()
        {
            if (!applied) return;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] && Mathf.Abs(Quaternion.Dot(bones[i].localRotation, written[i])) > .999999f)
                    bones[i].localRotation = baseline[i];
            applied = false;
        }
        private void OnDisable() { GetComponent<PlayerMapView>()?.NotifyDamage(); hasNetworkState = false; RemovePose(); RestoreCamera(); RestoreBounds(); firstPersonBody?.SetEnabled(false); motion.SetReading(false, true); if (sheet) sheet.gameObject.SetActive(false); }
        private void OnDestroy()
        {
            RemovePose(); RestoreCamera(); RestoreBounds();
            firstPersonBody?.Dispose();
            if (sheet) Destroy(sheet.gameObject);
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
        }
    }
}
