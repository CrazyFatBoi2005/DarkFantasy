#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Diagnostics;
using UHPA.Transitions;
using UnityEngine;
using UnityEngine.TestTools;

namespace UHPA.Playground.Tests
{
    public sealed class PhysicsClearanceTests
    {
        private float previousFixedStep;
        [SetUp]
        public void UseAValidatedPhysicsStep()
        {
            previousFixedStep = Time.fixedDeltaTime;
            Time.fixedDeltaTime = Mathf.Min(previousFixedStep, LabPhysicsClock.ValidatedMaximumStep);
        }
        [TearDown]
        public void RestorePhysicsStep()
        {
            Time.fixedDeltaTime = previousFixedStep;
        }
        [Serializable]
        private sealed class Row
        {
            public string fixture, loss, worstVolume, worstJoint, jointType; public int worstStep, worstJointStep; public float penetration, jointResidual, anchorClosure, transformLag, fixedStep; public int selfCollisionPairs;
        }
        [Serializable]
        private sealed class Report
        {
            public List<Row> rows = new List<Row>();
        }
        [UnityTest]
        public IEnumerator ReferencePoseHasNoInternalConstraintExplosion()
        {
            var matrix = UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            foreach (var fixture in matrix.Fixtures)
            {
                var actor = UnityEngine.Object.Instantiate(fixture.Prefab, new Vector3(50, 10, 0), Quaternion.identity);
                try
                {
                    var coordinator = actor.AddComponent<LabBodyCoordinator>();
                    coordinator.Automatic = false;
                    coordinator.Initialize(actor.transform.Find("Visual"), fixture.Profile, new BodyState(LimbAvailability.All, HandMask.None, 0));
                    coordinator.Damage(new DamageEvent(1, 1, LimbAvailability.LeftLeg));
                    foreach (var body in coordinator.Physical.Bodies)
                        body.useGravity = false;
                    float maximum = 0;
                    for (int step = 0; step < Mathf.CeilToInt(1 / Time.fixedDeltaTime); step++)
                    {
                        yield return new WaitForFixedUpdate();
                        foreach (var body in coordinator.Physical.Bodies)
                        {
                            var joint = body.GetComponent<Joint>();
                            if (joint == null)
                                continue;
                            float error = Vector3.Distance(body.position + body.rotation * joint.anchor,
                                joint.connectedBody.position + joint.connectedBody.rotation * joint.connectedAnchor) / coordinator.Rig.Height;
                            maximum = Mathf.Max(maximum, error);
                        }
                    }
                    Assert.That(maximum, Is.LessThan(.001f), fixture.Name + " internal anchor closure without gravity/contacts: " + maximum);
                }
                finally { UnityEngine.Object.DestroyImmediate(actor); }
            }
        }
        [UnityTest]
        public IEnumerator PhysicalFallRespectsTheFrozenPenetrationLimit()
        {
            var matrix = UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            var limits = UnityEditor.AssetDatabase.LoadAssetAtPath<RigQualityLimits>("Assets/UHPAPlayground/Data/Profiles/QualityLimits-v1.asset");
            var report = new Report();
            foreach (var fixture in matrix.Fixtures)
                foreach (var loss in new[] { LimbAvailability.LeftLeg, LimbAvailability.LeftLeg | LimbAvailability.RightArm })
                {
                    var row = new Row { fixture = fixture.Name, loss = loss.ToString(), fixedStep = Time.fixedDeltaTime };
                    report.rows.Add(row);
                    var floor = new GameObject("Owned clearance floor");
                    floor.transform.position = new Vector3(50, -.5f, 0);
                    var collider = floor.AddComponent<BoxCollider>();
                    collider.size = new Vector3(20, 1, 20);
                    var actor = UnityEngine.Object.Instantiate(fixture.Prefab, new Vector3(50, .01f, 0), Quaternion.identity);
                    try
                    {
                        var coordinator = actor.AddComponent<LabBodyCoordinator>();
                        coordinator.RecoveryAllowed = false;
                        coordinator.Initialize(actor.transform.Find("Visual"), fixture.Profile, new BodyState(LimbAvailability.All, HandMask.None, 0));
                        coordinator.DesiredVelocity = Vector3.forward * coordinator.Rig.Height * .12f;
                        for (int step = 0; step < Mathf.CeilToInt(.4f / Time.fixedDeltaTime); step++)
                            yield return new WaitForFixedUpdate();
                        coordinator.Damage(new DamageEvent(1, 1, loss));
                        for (int step = 0; step < Mathf.CeilToInt(4 / Time.fixedDeltaTime); step++)
                        {
                            yield return new WaitForFixedUpdate();
                            coordinator.Physical.SyncVisualPose();
                            foreach (var body in coordinator.Physical.Bodies)
                            {
                                row.transformLag = Mathf.Max(row.transformLag, Vector3.Distance(body.position, body.transform.position) / coordinator.Rig.Height);
                                var joint = body.GetComponent<Joint>();
                                if (joint != null && joint.connectedBody != null)
                                {
                                    row.jointType = joint.GetType().Name;
                                    var a = body.position + body.rotation * joint.anchor;
                                    var b = joint.connectedBody.position + joint.connectedBody.rotation * joint.connectedAnchor;
                                    row.anchorClosure = Mathf.Max(row.anchorClosure, Vector3.Distance(a, b) / coordinator.Rig.Height);
                                }
                                if (Enum.TryParse(body.name, out BoneRole role))
                                {
                                    float error = Vector3.Distance(body.position, coordinator.Rig[role].position) / coordinator.Rig.Height;
                                    if (error > row.jointResidual)
                                    {
                                        row.jointResidual = error;
                                        row.worstJoint = body.name;
                                        row.worstJointStep = step;
                                    }
                                }
                                foreach (var volume in body.GetComponentsInChildren<Collider>())
                                {
                                    if (!volume.enabled)
                                        continue;
                                    if (UnityEngine.Physics.ComputePenetration(volume, volume.transform.position, volume.transform.rotation,
                                        collider, collider.transform.position, collider.transform.rotation, out _, out float depth))
                                    {
                                        float relative = depth / coordinator.Rig.Height;
                                        if (relative > row.penetration)
                                        {
                                            row.penetration = relative;
                                            row.worstVolume = body.name;
                                            row.worstStep = step;
                                        }
                                    }
                                }
                            }
                            var all = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(System.Linq.Enumerable.SelectMany(coordinator.Physical.Bodies, b => b.GetComponentsInChildren<Collider>()), c => c.enabled));
                            for (int i = 0; i < all.Length; i++)
                                for (int j = i + 1; j < all.Length; j++)
                                    if (!UnityEngine.Physics.GetIgnoreCollision(all[i], all[j]))
                                        row.selfCollisionPairs++;
                        }
                    }
                    finally { UnityEngine.Object.DestroyImmediate(actor); UnityEngine.Object.DestroyImmediate(floor); }
                }
            Directory.CreateDirectory("output/uhpa/runs/physics-clearance");
            File.WriteAllText("output/uhpa/runs/physics-clearance/results.json", JsonUtility.ToJson(report, true));
            foreach (var row in report.rows)
            {
                Assert.That(row.penetration, Is.LessThanOrEqualTo(limits.RelativePenetration), row.fixture);
                Assert.That(row.jointResidual, Is.LessThanOrEqualTo(limits.RelativeContactError), row.fixture);
            }
        }
    }
}
#endif
