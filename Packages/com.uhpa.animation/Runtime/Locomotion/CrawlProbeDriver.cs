using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Contacts;
using UHPA.Poses;
using UHPA.Recovery;
using UnityEngine;
namespace UHPA.Locomotion
{
    public readonly struct CrawlProbeInput
    {
        public Pose RootPose
        {
            get;
        }
        public Vector3 ActualVelocity
        {
            get;
        }
        public BodyState Body
        {
            get;
        }
        public CrawlProbeInput(Pose root, Vector3 velocity, BodyState state)
        {
            RootPose = root;
            ActualVelocity = velocity;
            Body = state;
        }
    }
    public readonly struct CrawlProbeResult
    {
        public bool Failed
        {
            get;
        }
        public string Reason
        {
            get;
        }
        public BodyPose TargetPose
        {
            get;
        }
        public float ContactError
        {
            get;
        }
        public IReadOnlyList<BoneRole> SupportRoles
        {
            get;
        }
        public CrawlProbeResult(bool failed, string reason, BodyPose pose, float error, IReadOnlyList<BoneRole> supports)
        {
            Failed = failed;
            Reason = reason;
            TargetPose = pose;
            ContactError = error;
            SupportRoles = supports;
        }
    }
    public sealed class CrawlProbeDriver
    {
        private sealed class ContactState
        {
            public SupportContact Source;
            public Vector3 LocalOffset, Anchor, SwingStart, SwingEnd, Point, SettleTarget;
            public bool Swing, Settling;
            public float SwingProgress;
            public int StartedCycle = int.MinValue;
        }
        private readonly RigBinding rig; private readonly RecoveryPlan plan; private readonly ContactState[] contacts; private readonly BoneRole[] roles; private readonly float strideLength; private float phase;
        public CrawlProbeDriver(RigBinding binding, RecoveryPlan recovery)
        {
            rig = binding ?? throw new ArgumentNullException(nameof(binding));
            plan = recovery ?? throw new ArgumentNullException(nameof(recovery));
            contacts = plan.Supports.Select(c => new ContactState { Source = c, Anchor = c.WorldPoint, Point = c.WorldPoint, LocalOffset = Quaternion.Inverse(plan.TargetPose.Root.rotation) * (c.WorldPoint - plan.TargetPose.Root.position) }).ToArray();
            roles = contacts.Select(c => c.Source.Role).ToArray();
            strideLength = contacts.Min(c => Reach(c.Source.Role)) * .18f;
        }
        public CrawlProbeResult Step(in CrawlProbeInput input, float dt)
        {
            if (dt < 0 || float.IsNaN(dt) || float.IsInfinity(dt))
                throw new ArgumentOutOfRangeException(nameof(dt));
            if (input.Body.Revision != plan.Body.Revision || input.Body.Available != plan.Body.Available)
                return new CrawlProbeResult(true, "Body changed; rebuild crawl supports.", null, 0, roles);
            if (contacts.Any(c => !c.Source.Valid))
                return new CrawlProbeResult(true, "A support surface disappeared.", null, 0, roles);
            float height = rig.Height, stride = strideLength;
            var planarVelocity = Vector3.ProjectOnPlane(input.ActualVelocity, Vector3.up);
            float speed = planarVelocity.magnitude;
            float phaseAdvance = speed * dt / stride;
            phase += phaseAdvance;
            var direction = speed > .0001f ? planarVelocity.normalized : input.RootPose.rotation * Vector3.forward;
            var targets = new List<SupportContact>(contacts.Length);
            for (int i = 0; i < contacts.Length; i++)
            {
                var contact = contacts[i];
                float offsetPhase = phase + (float)i / contacts.Length;
                float local = Mathf.Repeat(offsetPhase, 1);
                int cycle = Mathf.FloorToInt(offsetPhase);
                if (speed <= .0001f && contact.Swing)
                {
                    contact.Swing = false;
                    contact.Settling = true;
                    contact.SettleTarget = ProjectToSupport(contact.Point, contact.Source);
                }
                if (contact.Settling)
                {
                    contact.Point = Vector3.MoveTowards(contact.Point, contact.SettleTarget, height * .3f * dt);
                    if (Vector3.Distance(contact.Point, contact.SettleTarget) < height * 1e-6f)
                    {
                        contact.Anchor = contact.Point;
                        contact.Settling = false;
                    }
                }
                else
                {
                    bool started = false;
                    if (!contact.Swing && speed > .0001f && local > .65f && contact.StartedCycle != cycle)
                    {
                        contact.Swing = true;
                        contact.StartedCycle = cycle;
                        contact.SwingProgress = 0;
                        contact.SwingStart = contact.Anchor;
                        contact.SwingEnd = ProjectToSupport(input.RootPose.position + input.RootPose.rotation * contact.LocalOffset + direction * stride * .25f, contact.Source);
                        started = true;
                    }
                    if (contact.Swing)
                    {
                        if (!started)
                            contact.SwingProgress = Mathf.Clamp01(contact.SwingProgress + phaseAdvance / .35f);
                        float fraction = contact.SwingProgress;
                        contact.Point = Vector3.Lerp(contact.SwingStart, contact.SwingEnd, fraction) + contact.Source.Normal * (Mathf.Sin(fraction * Mathf.PI) * height * .06f);
                        if (fraction >= 1)
                        {
                            contact.Anchor = contact.SwingEnd;
                            contact.Swing = false;
                        }
                    }
                    else
                        contact.Point = contact.Anchor;
                }
                targets.Add(new SupportContact(contact.Source.Role, contact.Point, contact.Source.Normal));
            }
            float error = LowPoseSolver.Apply(rig, input.Body, targets, input.RootPose);
            bool failed = error > plan.Quality.RelativeContactError;
            string reason = failed ? "Contact target exceeded frozen reach tolerance: " + error.ToString("F5") + ". " + string.Join("; ", targets.Select(c => c.Role + " target " + c.WorldPoint + " joint " + rig[c.Role].position)) : null;
            return new CrawlProbeResult(failed, reason, new BodyPose(rig), error, roles);
        }
        private float Reach(BoneRole end)
        {
            var middle = (BoneRole)((int)end - 1);
            var upper = (BoneRole)((int)end - 2);
            return rig.SegmentLength(upper, middle) + rig.SegmentLength(middle, end);
        }
        private static Vector3 ProjectToSupport(Vector3 point, SupportContact support) =>
            point - support.Normal * Vector3.Dot(point - support.WorldPoint, support.Normal);
    }
}
