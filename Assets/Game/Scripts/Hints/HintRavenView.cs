using System;
using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Net;
using UnityEngine;

namespace DarkFantasy.Hints
{
    /// <summary>The five visual phases an artist's Animator must cover. See <see cref="HintRavenView"/> for the parameter types.</summary>
    public enum HintRavenAnim : byte { Fly, Land, Idle, Talk, TakeOff }

    /// <summary>
    /// Everything the hint system needs from one raven body. The placeholder built from primitives and an artist's prefab both end up as one of these.
    ///
    /// Art contract (Animator parameters, all optional, missing ones are skipped):
    ///   bool  Fly      - in flight (arrival and departure)
    ///   bool  Idle     - calm on the perch
    ///   bool  Talk     - speaking (beak and head). Idle stays true while Talk is true.
    ///   trigger Land   - fired once when the flare/touch-down starts
    ///   trigger TakeOff - fired once when the hop from the perch starts
    ///   trigger PushFlap - vent hatch only: the head pushes the flap
    ///   float Speed    - 0..1 flight intensity, for blend trees
    /// If an Animator with a controller is present the procedural wing/beak motion is switched off.
    /// The hit-detection collider is a TRIGGER on its own child: it never blocks movement.
    /// </summary>
    public sealed class HintRavenView : MonoBehaviour
    {
        public const string ParamFly = "Fly", ParamIdle = "Idle", ParamTalk = "Talk", ParamLand = "Land", ParamTakeOff = "TakeOff", ParamPush = "PushFlap", ParamSpeed = "Speed";
        /// <summary>Speed (m/s) a moving body needs to count as a hit when it is not a thrown stone.</summary>
        public const float MinimumHitSpeed = 2.5f;

        [SerializeField] private Animator animator;
        [SerializeField] private Transform wingLeft, wingRight, head, beakUpper, beakLower, neck;
        [SerializeField] private Collider hitCollider;
        [SerializeField] private Renderer[] renderers = Array.Empty<Renderer>();

        private readonly HashSet<string> animatorParameters = new HashSet<string>();
        private bool proceduralMotion = true;
        private float flapPhase;
        private float wingSpread, wingShown, talk, neckExtension;
        private Vector3 headRest, neckRestScale, neckRestPosition;
        private Vector3 headLook;

        /// <summary>A projectile passed through the raven: world point on the hit collider, outward normal, the object that hit.</summary>
        public event Action<Vector3, Vector3, Collider> Hit;
        public Collider HitCollider => hitCollider;
        public bool HasAnimator => !proceduralMotion;

        // ------------------------------------------------------------------ construction

        /// <summary>Builds the placeholder raven (primitives only) under <paramref name="parent"/>.</summary>
        public static HintRavenView CreatePlaceholder(Transform parent)
        {
            var root = new GameObject("Raven (placeholder)");
            if (parent != null) root.transform.SetParent(parent, false);
            var view = root.AddComponent<HintRavenView>();
            var dark = HintMaterials.Opaque(new Color(.035f, .035f, .045f), .45f);
            var beak = HintMaterials.Opaque(new Color(.34f, .29f, .2f), .2f);
            var list = new List<Renderer>();
            Renderer R(GameObject g) { var r = g.GetComponent<Renderer>(); list.Add(r); return r; }

            var body = HintMaterials.Primitive(PrimitiveType.Sphere, "body", root.transform, new Vector3(0, .2f, 0), new Vector3(.24f, .2f, .42f), dark); R(body);
            R(HintMaterials.Primitive(PrimitiveType.Cube, "tail", root.transform, new Vector3(0, .2f, -.3f), new Vector3(.14f, .02f, .26f), dark));
            // The neck is a thin bar between body and head. Normally hidden inside the body; a vent hatch stretches it so only head and neck leave the wall.
            var neckBar = HintMaterials.Primitive(PrimitiveType.Cube, "neck", root.transform, new Vector3(0, .29f, .14f), new Vector3(.07f, .07f, .1f), dark); R(neckBar);
            view.neck = neckBar.transform; view.neckRestPosition = neckBar.transform.localPosition; view.neckRestScale = neckBar.transform.localScale;
            var headPivot = new GameObject("head").transform; headPivot.SetParent(root.transform, false); headPivot.localPosition = new Vector3(0, .31f, .18f);
            R(HintMaterials.Primitive(PrimitiveType.Sphere, "skull", headPivot, Vector3.zero, new Vector3(.15f, .14f, .17f), dark));
            var upper = new GameObject("beak upper").transform; upper.SetParent(headPivot, false); upper.localPosition = new Vector3(0, -.005f, .08f);
            R(HintMaterials.Primitive(PrimitiveType.Cube, "beak", upper, new Vector3(0, 0, .06f), new Vector3(.04f, .03f, .15f), beak));
            var lower = new GameObject("beak lower").transform; lower.SetParent(headPivot, false); lower.localPosition = new Vector3(0, -.03f, .075f);
            R(HintMaterials.Primitive(PrimitiveType.Cube, "beak", lower, new Vector3(0, 0, .05f), new Vector3(.034f, .022f, .12f), beak));
            Transform Wing(string name, float side)
            {
                var pivot = new GameObject(name).transform; pivot.SetParent(root.transform, false); pivot.localPosition = new Vector3(side * .12f, .23f, .02f);
                R(HintMaterials.Primitive(PrimitiveType.Cube, "feathers", pivot, new Vector3(side * .26f, 0, -.04f), new Vector3(.52f, .025f, .3f), dark));
                return pivot;
            }
            view.wingLeft = Wing("wing left", -1f); view.wingRight = Wing("wing right", 1f);
            view.head = headPivot; view.beakUpper = upper; view.beakLower = lower; view.headRest = headPivot.localPosition;
            view.renderers = list.ToArray();
            view.hitCollider = AddHitVolume(root.transform, .38f, new Vector3(0, .24f, 0));
            view.ConfigureRuntime();
            return view;
        }

        /// <summary>Uses an artist's prefab instance as the raven. Missing pieces are added or skipped.</summary>
        public static HintRavenView Adopt(GameObject instance)
        {
            var view = instance.GetComponent<HintRavenView>();
            if (view == null) view = instance.AddComponent<HintRavenView>();
            if (view.animator == null) view.animator = instance.GetComponentInChildren<Animator>(true);
            if (view.renderers == null || view.renderers.Length == 0) view.renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (view.hitCollider == null)
            {
                var existing = instance.GetComponentInChildren<Collider>(true);
                view.hitCollider = existing != null ? existing : AddHitVolume(instance.transform, .38f, new Vector3(0, .24f, 0));
            }
            view.ConfigureRuntime();
            return view;
        }

        private static Collider AddHitVolume(Transform root, float radius, Vector3 center)
        {
            var hit = new GameObject("Hit detection (trigger, never blocks movement)");
            hit.transform.SetParent(root, false); hit.transform.localPosition = center;
            var sphere = hit.AddComponent<SphereCollider>(); sphere.radius = radius; sphere.isTrigger = true;
            return sphere;
        }

        private void ConfigureRuntime()
        {
            // Make absolutely sure no collider of this body can obstruct movement: the hit volume is a trigger, everything else is removed.
            foreach (var c in GetComponentsInChildren<Collider>(true))
                if (c == hitCollider) c.isTrigger = true; else c.enabled = false;
            if (hitCollider != null)
            {
                var receiver = hitCollider.GetComponent<HintRavenHitReceiver>();
                if (receiver == null) receiver = hitCollider.gameObject.AddComponent<HintRavenHitReceiver>();
                receiver.Owner = this;
                // A trigger needs a Rigidbody on one side to report moving projectiles. A kinematic one never pushes anything.
                var body = GetComponent<Rigidbody>();
                if (body == null) body = gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true; body.useGravity = false; body.detectCollisions = true;
            }
            animatorParameters.Clear();
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                foreach (var p in animator.parameters) animatorParameters.Add(p.name);
                proceduralMotion = false;
            }
        }

        // ------------------------------------------------------------------ driven by the presenter

        public void SetVisible(bool visible)
        {
            foreach (var r in renderers) if (r != null) r.enabled = visible;
            if (hitCollider != null) hitCollider.enabled = visible;
        }

        /// <summary>Tells the Animator (and the procedural placeholder) which phase the raven is in.</summary>
        public void SetAnim(HintRavenAnim anim, bool talking = false)
        {
            switch (anim)
            {
                case HintRavenAnim.Fly: wingSpread = 1f; Bool(ParamFly, true); Bool(ParamIdle, false); break;
                case HintRavenAnim.Land: wingSpread = 1f; Trigger(ParamLand); break;
                case HintRavenAnim.TakeOff: wingSpread = 1f; Trigger(ParamTakeOff); Bool(ParamIdle, false); break;
                case HintRavenAnim.Idle: case HintRavenAnim.Talk: wingSpread = 0f; Bool(ParamFly, false); Bool(ParamIdle, true); break;
            }
            Bool(ParamTalk, talking || anim == HintRavenAnim.Talk);
        }

        /// <summary>
        /// Stretches the head forward by <paramref name="metres"/> on a neck. A vent hatch uses it so the body stays behind the wall while only
        /// the head and neck come out. Has no effect on an artist's prefab that has no neck.
        /// </summary>
        public void SetNeck(float metres)
        {
            neckExtension = Mathf.Max(0f, metres);
            if (neck == null || head == null || !proceduralMotion) return;
            head.localPosition = headRest + new Vector3(0, 0, neckExtension);
            neck.localScale = new Vector3(neckRestScale.x, neckRestScale.y, neckRestScale.z + neckExtension);
            neck.localPosition = neckRestPosition + new Vector3(0, 0, neckExtension * .5f);
        }

        public void PushFlap() => Trigger(ParamPush);
        public void SetSpeed(float value) { if (animatorParameters.Contains(ParamSpeed)) animator.SetFloat(ParamSpeed, value); }

        /// <summary>Procedural placeholder motion. Does nothing when an Animator controls the body.</summary>
        /// <param name="flapRate">Wing beats per second while spread (0 = glide).</param>
        /// <param name="talkAmount">0..1 beak opening activity.</param>
        /// <param name="lookTarget">World point the head turns toward (clamped).</param>
        public void Tick(float deltaTime, float flapRate, float talkAmount, Vector3 lookTarget)
        {
            if (!proceduralMotion) return;
            talk = Mathf.MoveTowards(talk, talkAmount, deltaTime * 8f);
            flapPhase += flapRate * deltaTime * Mathf.PI * 2f;
            // Wings are folded along the flanks (pointing back and a little down) unless the raven is in flight. They only spread and flap in flight.
            wingShown = Mathf.MoveTowards(wingShown, wingSpread, deltaTime * 4f);
            float spread = wingShown;
            float beat = flapRate > .01f ? Mathf.Sin(flapPhase) : .15f;
            float wingYaw = Mathf.Lerp(90f, 0f, spread);
            float flap = beat * 38f * spread;
            // Rolling the plate a quarter turn about its own length stands it on edge, flat against the flank like a folded wing.
            var fold = Quaternion.Euler(90f * (1f - spread), 0, 0);
            if (wingRight != null) { wingRight.localRotation = Quaternion.Euler(0, wingYaw, 0) * Quaternion.Euler(0, 0, flap) * fold; wingRight.localScale = new Vector3(Mathf.Lerp(.65f, 1f, spread), 1f, 1f); }
            if (wingLeft != null) { wingLeft.localRotation = Quaternion.Euler(0, -wingYaw, 0) * Quaternion.Euler(0, 0, -flap) * fold; wingLeft.localScale = new Vector3(Mathf.Lerp(.65f, 1f, spread), 1f, 1f); }
            if (head != null)
            {
                Vector3 local = transform.InverseTransformPoint(lookTarget) - head.localPosition;
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, Mathf.Max(.01f, local.z)) * Mathf.Rad2Deg, -65f, 65f);
                float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, Mathf.Max(.01f, new Vector2(local.x, local.z).magnitude)) * Mathf.Rad2Deg, -25f, 35f);
                headLook = Vector3.Lerp(headLook, new Vector3(pitch, yaw, 0f), 1f - Mathf.Exp(-6f * deltaTime));
                float nod = talk > .01f ? Mathf.Sin(Time.unscaledTime * 9f) * 7f * talk : 0f;
                head.localRotation = Quaternion.Euler(headLook.x + nod, headLook.y, 0f);
            }
            // A clearly visible beak: it opens wide and closes about six times a second while the raven speaks.
            float open = talk * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f * Mathf.PI)) * 34f;
            if (beakUpper != null) beakUpper.localRotation = Quaternion.Euler(-open * .45f, 0, 0);
            if (beakLower != null) beakLower.localRotation = Quaternion.Euler(open, 0, 0);
        }

        private void Bool(string name, bool value) { if (animatorParameters.Contains(name)) animator.SetBool(name, value); }
        private void Trigger(string name) { if (animatorParameters.Contains(name)) animator.SetTrigger(name); }

        // ------------------------------------------------------------------ hits

        internal void RaiseHit(Collider other)
        {
            if (other == null || hitCollider == null) return;
            if (other.transform.IsChildOf(transform)) return;
            if (other.GetComponentInParent<NetPlayer>() != null) return;
            var body = other.attachedRigidbody;
            if (body == null || body.isKinematic) return;
            // A stone from the existing item system counts only while it is in flight. Any other fast body counts too.
            var stone = other.GetComponentInParent<ThrownStone>();
            if (stone != null) { if (!stone.Armed) return; }
            else if (body.linearVelocity.sqrMagnitude < MinimumHitSpeed * MinimumHitSpeed) return;
            Vector3 point = hitCollider.ClosestPoint(other.bounds.center);
            Vector3 normal = point - hitCollider.bounds.center;
            normal = normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.up;
            Hit?.Invoke(point, normal, other);
        }
    }

    /// <summary>Forwards trigger events of the hit volume. Lives on the trigger child, not on the raven root.</summary>
    [DisallowMultipleComponent]
    public sealed class HintRavenHitReceiver : MonoBehaviour
    {
        public HintRavenView Owner;
        private void OnTriggerEnter(Collider other) { if (Owner != null) Owner.RaiseHit(other); }
    }
}
