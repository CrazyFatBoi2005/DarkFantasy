using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace UHPA.Anatomy
{
    [Serializable]
    public sealed class BoneDefinition
    {
        [SerializeField] private BoneRole role;
        [SerializeField] private string path;
        [SerializeField] private Vector3 restPosition;
        [SerializeField] private Quaternion restRotation;
        [SerializeField, Tooltip("Local axis pointing toward the next anatomical joint.")] private Vector3 primaryAxis = Vector3.up;
        [SerializeField, Tooltip("Local reference bend direction, independent of the bone name.")] private Vector3 bendAxis = Vector3.forward;
        [SerializeField] private Vector2 flexionLimits = new Vector2(0, 155);
        [SerializeField, Tooltip("Bone-local vector from the joint to the sole/palm contact; includes model scale through TransformVector.")] private Vector3 supportOffset;
        [SerializeField, Tooltip("Calibrated bone-local collision sphere: xyz center, w radius. Zero radius means uncalibrated.")] private Vector4 physicsSphere;
        [SerializeField, Tooltip("Heel, Toe (ball), Inner, Outer in bone-local model units. Empty means uncalibrated.")] private Vector3[] solePoints = Array.Empty<Vector3>();
        public IReadOnlyList<Vector3> SolePoints => Array.AsReadOnly(solePoints ?? Array.Empty<Vector3>());
        public BoneRole Role => role;
        public string Path => path;
        public Vector3 RestPosition => restPosition;
        public Quaternion RestRotation => restRotation;
        public Vector3 PrimaryAxis => primaryAxis;
        public Vector3 BendAxis => bendAxis;
        public Vector2 FlexionLimits => flexionLimits;
        public Vector3 SupportOffset => supportOffset;
        public Vector3 PhysicsCenter => new Vector3(physicsSphere.x, physicsSphere.y, physicsSphere.z);
        public float PhysicsRadius => physicsSphere.w;
        public BoneDefinition(BoneRole semanticRole, string relativePath, Vector3 position, Quaternion rotation, Vector3 primary = default, Vector3 bend = default, Vector3 contactOffset = default)
        {
            role = semanticRole;
            path = relativePath;
            restPosition = position;
            restRotation = rotation;
            primaryAxis = primary.sqrMagnitude > 0 ? primary.normalized : Vector3.up;
            bendAxis = bend.sqrMagnitude > 0 ? bend.normalized : Vector3.forward;
            supportOffset = contactOffset;
        }
        public BoneDefinition Copy() =>
            new BoneDefinition(role, path, restPosition, restRotation, primaryAxis, bendAxis, supportOffset)
            {
                flexionLimits = flexionLimits,
                physicsSphere = physicsSphere,
                solePoints = solePoints == null ? Array.Empty<Vector3>() : (Vector3[])solePoints.Clone()
            };
        public BoneDefinition WithSolePoints(Vector3[] points)
        {
            if (points == null)
                throw new ArgumentNullException(nameof(points));
            if (points.Length != 0 && points.Length != 4)
                throw new ArgumentException("Sole points must be empty or Heel, Toe, Inner, Outer.", nameof(points));
            foreach (var point in points)
                if (!Finite(point.x) || !Finite(point.y) || !Finite(point.z))
                    throw new ArgumentException("Sole points must be finite.", nameof(points));
            var result = Copy();
            result.solePoints = (Vector3[])points.Clone();
            return result;
        }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        public BoneDefinition WithPhysicsSphere(Vector3 center, float radius)
        {
            if (radius <= 0 || float.IsNaN(radius) || float.IsInfinity(radius))
                throw new ArgumentOutOfRangeException(nameof(radius));
            var result = Copy();
            result.physicsSphere = new Vector4(center.x, center.y, center.z, radius);
            return result;
        }
        public BoneDefinition WithSupportOffset(Vector3 offset)
        {
            var result = Copy();
            result.supportOffset = offset;
            return result;
        }
        public BoneDefinition WithAxes(Vector3 primary, Vector3 bend)
        {
            if (primary.sqrMagnitude < 1e-8f || bend.sqrMagnitude < 1e-8f)
                throw new ArgumentException("Calibration axes cannot be zero.");
            var result = Copy();
            result.primaryAxis = primary.normalized;
            result.bendAxis = bend.normalized;
            return result;
        }
    }
    [CreateAssetMenu(menuName = "UHPA/Rig Definition")]
    public sealed class RigDefinition : ScriptableObject
    {
        private static readonly BoneRole[] required = { BoneRole.Hips, BoneRole.Spine, BoneRole.Head, BoneRole.LeftUpperArm, BoneRole.LeftLowerArm, BoneRole.LeftHand, BoneRole.RightUpperArm, BoneRole.RightLowerArm, BoneRole.RightHand, BoneRole.LeftUpperLeg, BoneRole.LeftLowerLeg, BoneRole.LeftFoot, BoneRole.RightUpperLeg, BoneRole.RightLowerLeg, BoneRole.RightFoot };
        public static IReadOnlyList<BoneRole> RequiredRoles => Array.AsReadOnly(required);
        [SerializeField] private int schemaVersion = UHPAVersion.ProfileSchema;
        [SerializeField] private int revision = 1;
        [SerializeField] private string fingerprint;
        [SerializeField] private string provenance;
        [SerializeField] private List<BoneDefinition> bones = new List<BoneDefinition>();
        [SerializeField, Tooltip("Roles explicitly protected from automatic authoring revisions.")] private List<BoneRole> pinnedRoles = new List<BoneRole>();
        [SerializeField] private ArmClearanceProfile leftArmClearance, rightArmClearance;
        public ArmClearanceProfile LeftArmClearance => leftArmClearance.Copy();
        public ArmClearanceProfile RightArmClearance => rightArmClearance.Copy();
        public void SetArmClearance(ArmClearanceProfile left, ArmClearanceProfile right)
        {
            leftArmClearance = left.Copy(); rightArmClearance = right.Copy();
            provenance = "Mesh silhouette arm clearance calibration";
            revision++;
        }
        [SerializeField, Tooltip("Crawl contact depths in metres at bind scale: x/y left/right palm (wrist to palm-side mesh extent along the palm normal), z/w left/right knee (knee joint to front-of-shin extent). Zero means uncalibrated.")]
        private Vector4 crawlContactDepths;
        [SerializeField, Tooltip("Kneeling foot: ankle height (model-root units) that keeps the whole foot mesh above the floor when the shin lies flat and the ankle is plantar-flexed. x left, y right; zero means uncalibrated.")]
        private Vector2 kneelingAnkleHeights;
        public Vector4 CrawlContactDepths => crawlContactDepths;
        public Vector2 KneelingAnkleHeights => kneelingAnkleHeights;
        public void SetCrawlContactDepths(Vector4 depths, Vector2 ankleHeights)
        {
            crawlContactDepths = depths;
            kneelingAnkleHeights = ankleHeights;
            provenance = "Mesh crawl contact depth calibration";
            revision++;
        }
        public int SchemaVersion => schemaVersion;
        public int Revision => revision;
        public string Fingerprint => fingerprint;
        public string Provenance => provenance;
        public IReadOnlyList<BoneDefinition> Bones => bones.AsReadOnly();
        public IReadOnlyList<BoneRole> PinnedRoles => pinnedRoles.AsReadOnly();
        public void PinRole(BoneRole role, bool pinned)
        {
            if (pinned && !pinnedRoles.Contains(role))
                pinnedRoles.Add(role);
            else if (!pinned)
                pinnedRoles.Remove(role);
            revision++;
        }
        public void Configure(IEnumerable<BoneDefinition> mappings, string sourceFingerprint, string rationale = "Explicit mapping")
        {
            if (mappings == null)
                throw new ArgumentNullException(nameof(mappings));
            var previous = bones;
            var incoming = mappings.Select(b => b?.Copy()).ToList();
            foreach (var role in pinnedRoles)
            {
                var pinned = previous.FirstOrDefault(b => b != null && b.Role == role);
                if (pinned == null)
                    continue;
                incoming.RemoveAll(b => b != null && b.Role == role);
                incoming.Add(pinned.Copy());
            }
            bones = incoming;
            fingerprint = sourceFingerprint;
            provenance = rationale;
            revision++;
        }
    }
}
