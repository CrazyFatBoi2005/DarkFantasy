using UnityEngine;

namespace DarkFantasy.Items
{
    [CreateAssetMenu(menuName = "Dark Fantasy/Items/Grip pose")]
    public sealed class GripPoseProfile : ScriptableObject
    {
        [Header("Item relative to hand socket (metres / degrees)")]
        [SerializeField] private Vector3 itemPosition;
        [SerializeField] private Vector3 itemEuler;
        [Header("Arm (shoulder-relative arm lengths)")]
        [SerializeField] private Vector3 wristOffset = new Vector3(.25f, .08f, .93f);
        [SerializeField] private Vector3 wristEuler;
        [SerializeField] private Vector3 elbowPole = new Vector3(1, -.55f, -.2f);
        [SerializeField] private bool eyeHeight = true;
        [SerializeField] private float eyeOffset = -.25f;
        [Header("Camera display anchor")]
        [SerializeField] private bool displayAnchorEnabled;
        [SerializeField] private Vector3 displayPoint, displayTrim, displaySocketEuler;
        public bool DisplayAnchorEnabled => displayAnchorEnabled;
        public Vector3 DisplayPoint => displayPoint;
        public Vector3 DisplayTrim => displayTrim;
        public Quaternion DisplaySocketRotation => Quaternion.Euler(displaySocketEuler);
        public void SetDisplayEnabled(bool enabled) => displayAnchorEnabled = enabled;
        public void SetDisplayTrim(Vector3 trim) => displayTrim = trim;
        public void SetDisplayPoint(Vector3 point) => displayPoint = point;
        public void CaptureDisplay(Vector3 point, Quaternion socketInCamera)
        {
            displayPoint = point; displaySocketEuler = SignedEuler(socketInCamera.eulerAngles);
            displayAnchorEnabled = true;
        }
        [Header("Watcher right-hand joints: index, middle, ring, little, thumb")]
        [SerializeField] private bool authoredFingers;
        [SerializeField, Tooltip("Local bone rotations, three joints per finger. Calibrated for the Watcher rig.")]
        private Vector3[] fingerEuler = new Vector3[15];
        [SerializeField, Min(.02f)] private float closeSeconds = .22f;
        [SerializeField, Min(.02f)] private float openSeconds = .18f;
        [Header("Palm and item contact frames")]
        [SerializeField] private bool contactFramesReady;
        [SerializeField] private Vector3 palmPoint, palmEuler, objectPoint, objectEuler;
        [SerializeField] private Vector3 contactOffset, contactAngles;
        [SerializeField] private Vector3[] squeezeBase, squeezeOpen, squeezeClosed;
        [SerializeField] private float[] squeeze = new float[5];
        [SerializeField] private int squeezeCalibrationVersion;
        public bool SqueezeCalibrated => SqueezeReady && squeezeCalibrationVersion >= 2;
        public bool ContactFramesReady => contactFramesReady;
        public Vector3 PalmPoint => palmPoint;
        public Quaternion PalmRotation => Quaternion.Euler(palmEuler);
        public Vector3 ObjectPoint => objectPoint;
        public Quaternion ObjectRotation => Quaternion.Euler(objectEuler);
        public Vector3 ContactOffset => contactOffset;
        public Vector3 ContactAngles => contactAngles;
        public bool SqueezeReady => squeezeBase != null && squeezeBase.Length == 15;
        public void InitializeContacts(Vector3 palm, Quaternion frame, Vector3 scale)
        {
            if (contactFramesReady) return;
            palmPoint = palm; palmEuler = SignedEuler(frame.eulerAngles);
            var point = Quaternion.Inverse(ItemRotation) * (palm - itemPosition);
            objectPoint = new Vector3(point.x / scale.x, point.y / scale.y, point.z / scale.z);
            objectEuler = SignedEuler((Quaternion.Inverse(ItemRotation) * frame).eulerAngles);
            contactOffset = contactAngles = Vector3.zero; contactFramesReady = true;
        }
        public void SetObjectContact(Vector3 point, Quaternion rotation) { objectPoint = point; objectEuler = SignedEuler(rotation.eulerAngles); }
        public void SetPalmContact(Vector3 point, Quaternion rotation) { palmPoint = point; palmEuler = SignedEuler(rotation.eulerAngles); }
        public void SetContactTrim(Vector3 offset, Vector3 angles) { contactOffset = offset; contactAngles = angles; }
        public void RotateInWorld(Quaternion worldDelta, Quaternion socketWorldRotation, Vector3 scale)
        {
            var pivot = itemPosition + ItemRotation * Vector3.Scale(objectPoint, scale);
            var rotation = Quaternion.Inverse(socketWorldRotation) * worldDelta * socketWorldRotation * ItemRotation;
            SetItemPose(pivot - rotation * Vector3.Scale(objectPoint, scale), SignedEuler(rotation.eulerAngles));
            // Subsequent alignment must preserve the newly authored orientation.
            objectEuler = SignedEuler((Quaternion.Inverse(rotation) * PalmRotation * Quaternion.Euler(contactAngles)).eulerAngles);
        }
        public void AlignContacts(Vector3 scale)
        {
            SolveContactPose(palmPoint + PalmRotation * contactOffset, PalmRotation * Quaternion.Euler(contactAngles),
                objectPoint, ObjectRotation, scale, out var position, out var rotation);
            SetItemPose(position, SignedEuler(rotation.eulerAngles));
        }
        public static void SolveContactPose(Vector3 palm, Quaternion palmFrame, Vector3 itemPoint, Quaternion itemFrame,
            Vector3 scale, out Vector3 position, out Quaternion rotation)
        {
            rotation = palmFrame * Quaternion.Inverse(itemFrame);
            position = palm - rotation * Vector3.Scale(itemPoint, scale);
        }
        public void InitializeSqueeze(Vector3[] open, Vector3[] closed)
        {
            // Refresh legacy bend targets without changing the authored pose.
            if (SqueezeCalibrated) return;
            if (SqueezeReady && squeezeCalibrationVersion == 1)
            {
                // Only the thumb range changed; keep the other four controls intact.
                for (int i = 12; i < 15; i++)
                {
                    squeezeOpen[i] = open[i];
                    squeezeBase[i] = GetFinger(i);
                }
                squeeze[4] = 0;
                squeezeCalibrationVersion = 2;
                return;
            }
            squeezeCalibrationVersion = 2;
            squeezeBase = new Vector3[15]; squeezeOpen = (Vector3[])open.Clone(); squeezeClosed = (Vector3[])closed.Clone();
            for (int i = 0; i < 15; i++) squeezeBase[i] = GetFinger(i);
            squeeze = new float[5];
        }
        public float GetSqueeze(int finger) => squeeze != null && finger >= 0 && finger < squeeze.Length ? squeeze[finger] : 0;
        public void SetSqueeze(int finger, float value)
        {
            if (!SqueezeReady || finger < 0 || finger >= 5) return;
            if (squeeze == null || squeeze.Length != 5) squeeze = new float[5];
            squeeze[finger] = Mathf.Clamp(value, -1, 1);
            for (int j = 0; j < 3; j++)
            {
                int i = finger * 3 + j;
                SetFinger(i, SignedEuler(Quaternion.Slerp(Quaternion.Euler(squeezeBase[i]),
                    Quaternion.Euler(value < 0 ? squeezeOpen[i] : squeezeClosed[i]), Mathf.Abs(squeeze[finger])).eulerAngles));
            }
        }
        public void RebaseSqueeze()
        {
            if (!SqueezeReady) return;
            for (int i = 0; i < 15; i++) squeezeBase[i] = GetFinger(i);
            squeeze = new float[5];
        }
        public Vector3 ItemPosition => itemPosition;
        public Quaternion ItemRotation => Quaternion.Euler(itemEuler);
        public Vector3 ItemEuler => itemEuler;
        public Vector3 WristOffset => wristOffset;
        public Vector3 WristEuler => wristEuler;
        public Vector3 ElbowPole => elbowPole;
        public bool EyeHeight => eyeHeight;
        public float EyeOffset => eyeOffset;
        public bool AuthoredFingers => authoredFingers;
        public float CloseSeconds => Mathf.Max(.02f, closeSeconds);
        public float OpenSeconds => Mathf.Max(.02f, openSeconds);
        public void SetItemPose(Vector3 position, Vector3 rotation) { itemPosition = position; itemEuler = rotation; }
        public void SetArm(Vector3 offset, Vector3 rotation, Vector3 elbow, bool eye, float height)
        { wristOffset = offset; wristEuler = rotation; elbowPole = elbow; eyeHeight = eye; eyeOffset = height; }
        public void SetTiming(float close, float open) { closeSeconds = Mathf.Max(.02f, close); openSeconds = Mathf.Max(.02f, open); }
        public Vector3 GetFinger(int index) => fingerEuler != null && index >= 0 && index < fingerEuler.Length ? fingerEuler[index] : Vector3.zero;
        public void SetFinger(int index, Vector3 value)
        {
            if (index < 0 || index >= 15) return;
            if (fingerEuler == null || fingerEuler.Length != 15) System.Array.Resize(ref fingerEuler, 15);
            fingerEuler[index] = value; authoredFingers = true;
        }
        public void UseAutomaticFingers() => authoredFingers = false;
        public static Vector3 SignedEuler(Vector3 value) => new Vector3(Mathf.DeltaAngle(0, value.x), Mathf.DeltaAngle(0, value.y), Mathf.DeltaAngle(0, value.z));
    }
}
