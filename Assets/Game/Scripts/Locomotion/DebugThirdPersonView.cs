using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Debug-only look at the possessed body from outside, for judging poses. F4 cycles
    /// first person → behind → right side → front → first person; the mouse wheel changes the distance.
    /// Exists only in the editor and development builds and needs no scene wiring: it creates itself.
    ///
    /// It never touches the gameplay camera. The outside view is a second camera drawn over the first-person
    /// one, so the ragdoll, the get-up and everything else that reads or writes the eye camera behave exactly
    /// as in first person. The orbit follows the player's look while the body is driven, and the mouse alone
    /// while it lies as a ragdoll or gets up (the eye camera is glued to the tumbling skull then).
    /// </summary>
    [DefaultExecutionOrder(250)]
    public class DebugThirdPersonView : MonoBehaviour
    {
        public enum View { FirstPerson, Behind, Side, Front }

        private const float MinDistance = 1f, MaxDistance = 6f, ProbeRadius = .15f, MouseDegreesPerPixel = .12f;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        private ZombieHeadCamera eye;
        private Camera eyeLens;
        private PlayerZombieMover body;
        private Transform hips;
        private HeadSelfHide headHide;
        private Camera outside;
        private float distance = 2.6f, yaw, pitch = 15f;

        public View Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            var host = new GameObject(nameof(DebugThirdPersonView));
            DontDestroyOnLoad(host);
            host.AddComponent<DebugThirdPersonView>();
        }

        /// <summary>Yaw around the body (degrees, from behind) for a view.</summary>
        public static float YawOffset(View view) => view == View.Side ? 90f : view == View.Front ? 180f : 0f;

        public static View Next(View view) => view == View.Front ? View.FirstPerson : view + 1;

        /// <summary>Lens pose for an outside view: on a sphere around the focus, looking at it.</summary>
        public static void Pose(Vector3 focus, Quaternion look, View view, float distance,
            out Vector3 position, out Quaternion rotation)
        {
            Vector3 flat = Vector3.ProjectOnPlane(look * Vector3.forward, Vector3.up);
            Quaternion heading = flat.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(flat, Vector3.up) : Quaternion.identity;
            float lookPitch = Mathf.Clamp(Mathf.DeltaAngle(0f, look.eulerAngles.x), -10f, 60f);
            Quaternion orbit = heading * Quaternion.Euler(0f, YawOffset(view), 0f) * Quaternion.Euler(lookPitch, 0f, 0f);
            position = focus - orbit * Vector3.forward * distance;
            rotation = Quaternion.LookRotation(focus - position, Vector3.up);
        }

        private void Awake()
        {
            var lensObject = new GameObject("Debug Third Person Lens");
            lensObject.transform.SetParent(transform, false);
            outside = lensObject.AddComponent<Camera>();
            outside.enabled = false;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f4Key.wasPressedThisFrame)
            {
                View next = Next(Current);
                if (next != View.FirstPerson && !Bind()) next = View.FirstPerson;
                if (Current == View.FirstPerson && next != View.FirstPerson) Open();
                Current = next;
            }

            Mouse mouse = Mouse.current;
            if (Current == View.FirstPerson || mouse == null) return;
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f) distance = Mathf.Clamp(distance - Mathf.Sign(wheel) * .3f, MinDistance, MaxDistance);
            if (eye != null && !eye.isActiveAndEnabled && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw += delta.x * MouseDegreesPerPixel;
                pitch = Mathf.Clamp(pitch - delta.y * MouseDegreesPerPixel, -10f, 60f);
            }
        }

        private bool Bind()
        {
            if (eyeLens != null && eyeLens.isActiveAndEnabled && body != null) return true;
            eye = null; eyeLens = null; body = null;
            foreach (ZombieHeadCamera candidate in FindObjectsByType<ZombieHeadCamera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var lens = candidate.GetComponent<Camera>();
                var owner = candidate.GetComponentInParent<PlayerZombieMover>();
                if (lens == null || !lens.isActiveAndEnabled || owner == null) continue;
                eye = candidate; eyeLens = lens; body = owner;
                break;
            }

            if (eyeLens == null) return false;
            Animator rig = body.GetComponentInChildren<Animator>();
            hips = rig != null && rig.isHuman ? rig.GetBoneTransform(HumanBodyBones.Hips) : null;
            headHide = body.GetComponentInChildren<HeadSelfHide>();
            return true;
        }

        private void Open()
        {
            Vector3 euler = eyeLens.transform.eulerAngles;
            yaw = euler.y;
            pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, euler.x), -10f, 60f);
        }

        private void LateUpdate()
        {
            if (Current != View.FirstPerson && (eyeLens == null || !eyeLens.isActiveAndEnabled || body == null) && !Bind())
                Current = View.FirstPerson;
            if (Current == View.FirstPerson)
            {
                if (outside.enabled) outside.enabled = false;
                return;
            }

            if (!outside.enabled)
            {
                // Same lens settings and layers as the eye, drawn over it; nothing else looks this camera up.
                outside.CopyFrom(eyeLens);
                outside.depth = eyeLens.depth + 10f;
                outside.targetTexture = eyeLens.targetTexture;
                outside.enabled = true;
            }

            // Driven body: the orbit follows the player's look. Ragdoll or get-up: the eye rides the skull, so the
            // mouse turns the orbit on its own (see Update).
            if (eye != null && eye.isActiveAndEnabled)
            {
                Vector3 euler = eyeLens.transform.eulerAngles;
                yaw = euler.y;
                pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, euler.x), -10f, 60f);
            }

            // The hips follow the crawl and the ragdoll; the root alone would leave a fallen body out of frame.
            Vector3 focus = hips != null ? hips.position + Vector3.up * .25f : body.transform.position + Vector3.up;
            Pose(focus, Quaternion.Euler(pitch, yaw, 0f), Current, distance, out Vector3 position, out Quaternion rotation);
            position = focus + ClearOffset(focus, position - focus);
            outside.transform.SetPositionAndRotation(position, rotation);

            if (headHide != null && headHide.isActiveAndEnabled && headHide.HeadBone != null)
                headHide.HeadBone.localScale = headHide.VisibleHeadScale;
        }

        /// <summary>Shortens the boom so the lens stays in front of walls; the body's own colliders are ignored.</summary>
        private Vector3 ClearOffset(Vector3 focus, Vector3 offset)
        {
            float length = offset.magnitude;
            if (length < 1e-4f) return offset;
            Vector3 direction = offset / length;
            int count = Physics.SphereCastNonAlloc(focus, ProbeRadius, direction, Hits, length, ~0, QueryTriggerInteraction.Ignore);
            float clear = length;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].collider.transform.IsChildOf(body.transform) || Hits[i].distance <= 0f) continue;
                clear = Mathf.Min(clear, Hits[i].distance);
            }

            return direction * Mathf.Max(clear, .3f);
        }
    }
}
