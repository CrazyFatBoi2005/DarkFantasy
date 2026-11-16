using System.Collections.Generic;
using DarkFantasy.Dialogue;
using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.Frank
{
    /// <summary>
    /// While someone talks with Frank, he turns his head to the nearest player and tilts it to the side, the way a person
    /// listens with interest. The tilt changes side now and then and adds a small nod, so a long conversation does not
    /// freeze into one pose. It reacts to both kinds of conversation on the farm: the one-player greeting
    /// (<see cref="WorkerDialogueNpc"/>, talking while it has an owner) and the group dialogue (<see cref="DialogueSource"/>
    /// near Frank, running in the <see cref="DialogueDirector"/>). A thin layer on the neck and head after the clips.
    /// </summary>
    [DefaultExecutionOrder(115), DisallowMultipleComponent, RequireComponent(typeof(Animator))]
    public sealed class FrankDialogueHead : MonoBehaviour
    {
        [SerializeField, Range(0f, 30f)] private float tiltDegrees = 16f;
        [SerializeField, Range(0f, 90f)] private float maxYaw = 60f;
        [SerializeField, Range(0f, 45f)] private float maxPitch = 25f;
        [SerializeField] private Vector2 tiltChangeSeconds = new Vector2(2.2f, 4f);
        [SerializeField, Min(.05f)] private float blendSeconds = .45f;
        [SerializeField, Min(1f)] private float sourceRadius = 6f;
        [SerializeField] private bool forceTalking;

        public bool ForceTalking { get => forceTalking; set => forceTalking = value; }
        public bool Talking { get; private set; }
        public float Weight { get; private set; }
        public float Tilt { get; private set; }

        private Animator animator;
        private Transform neck, head;
        private WorkerDialogueNpc npc;
        private readonly List<string> sources = new List<string>();
        private float tiltTarget, nextTiltChange, yaw, pitch;
        private int side = 1;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            if (animator.isHuman)
            {
                neck = animator.GetBoneTransform(HumanBodyBones.Neck);
                head = animator.GetBoneTransform(HumanBodyBones.Head);
            }
            npc = GetComponentInParent<WorkerDialogueNpc>();
        }

        private void Start()
        {
            foreach (var source in FindObjectsByType<DialogueSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!string.IsNullOrEmpty(source.SourceId) && Vector3.Distance(source.transform.position, transform.position) <= sourceRadius)
                    sources.Add(source.SourceId);
        }

        /// <summary>Editor captures: the listening tilt at full weight, looking straight ahead.</summary>
        public void PreviewTilt(float degrees)
        {
            if (animator == null) Awake();
            if (head == null) return;
            head.rotation = Quaternion.AngleAxis(degrees, transform.forward) * head.rotation;
        }

        private bool AnyTalk()
        {
            if (forceTalking) return true;
            if (npc != null && npc.Owner != null) return true;
            var director = DialogueDirector.Instance;
            if (director == null) return false;
            foreach (string id in sources) if (director.IsSourceRunning(id)) return true;
            return false;
        }

        private Vector3? Listener()
        {
            Vector3? best = null; float bestDistance = 10f;
            foreach (var cam in FindObjectsByType<PlayerHeadCamera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                float d = Vector3.Distance(cam.transform.position, transform.position);
                if (d < bestDistance) { bestDistance = d; best = cam.transform.position; }
            }
            return best;
        }

        private void LateUpdate()
        {
            if (head == null) return;
            float dt = Time.deltaTime;
            Talking = AnyTalk();
            Weight = Mathf.MoveTowards(Weight, Talking ? 1f : 0f, dt / blendSeconds);
            if (Weight <= 0f) { Tilt = 0f; return; }

            if (Time.time >= nextTiltChange)
            {
                side = -side;
                tiltTarget = side * tiltDegrees * Random.Range(.7f, 1f);
                nextTiltChange = Time.time + Random.Range(tiltChangeSeconds.x, tiltChangeSeconds.y);
            }
            Tilt = Mathf.Lerp(Tilt, tiltTarget, 1f - Mathf.Exp(-4f * dt));

            var listener = Listener();
            float wantYaw = 0f, wantPitch = 0f;
            if (listener.HasValue)
            {
                Vector3 to = listener.Value - head.position;
                Vector3 flat = Vector3.ProjectOnPlane(to, Vector3.up);
                if (flat.sqrMagnitude > 1e-4f)
                {
                    wantYaw = Mathf.Clamp(Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.forward, Vector3.up), flat, Vector3.up), -maxYaw, maxYaw);
                    wantPitch = Mathf.Clamp(Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg, -maxPitch, maxPitch);
                }
            }
            yaw = Mathf.Lerp(yaw, wantYaw, 1f - Mathf.Exp(-5f * dt));
            pitch = Mathf.Lerp(pitch, wantPitch, 1f - Mathf.Exp(-5f * dt));
            float nod = Mathf.Sin(Time.time * 2.1f) * 2.5f;

            float w = Weight;
            Vector3 up = Vector3.up, right = transform.right;
            if (neck != null)
            {
                neck.rotation = Quaternion.AngleAxis(yaw * .4f * w, up) * neck.rotation;
                neck.rotation = Quaternion.AngleAxis(-pitch * .4f * w, right) * neck.rotation;
            }
            head.rotation = Quaternion.AngleAxis(yaw * .6f * w, up) * head.rotation;
            head.rotation = Quaternion.AngleAxis((-pitch * .6f + nod) * w, right) * head.rotation;
            Vector3 facing = Quaternion.AngleAxis(yaw * w, up) * transform.forward;
            head.rotation = Quaternion.AngleAxis(Tilt * w, facing) * head.rotation;
        }
    }
}
