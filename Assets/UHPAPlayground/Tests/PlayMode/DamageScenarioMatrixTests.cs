#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Diagnostics;
using UHPA.Transitions;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class DamageScenarioMatrixTests
    {
        [Serializable]
        private sealed class Frame
        {
            public int step; public string mode, owner; public Vector3 root, hips, view; public float contactError;
        }
        [Serializable]
        private sealed class CaseResult
        {
            public string fixture, loss, reason, captureFolder, profileFingerprint, qualityDigest; public bool held, optional, passed, sawPhysics, sawRecovery;
            public float height, bodyLength, crawlDistance, maxSegmentError, maxContactError, maxSupportPenetration, maxRootHandoff, maxViewStep, maxPhysicsPenetration, maxPhysicsResidual, fixedStep, elapsedSeconds;
            public int maxOwners, drops, physicsIterations;
            public string jointBackend;
            public bool jointPreprocessing;
            public float physicsContactSkin, massRatio, inertiaRatio, maximumAngularSpeed; public List<Frame> frames = new List<Frame>();
        }
        [Serializable]
        private sealed class MatrixReport
        {
            public string unityVersion, runId, qualityDigest; public int limitsVersion; public List<CaseResult> cases = new List<CaseResult>();
        }
        private MatrixReport report;
        private string runFolder;
        [UnityTest, Timeout(1800000)]
        public IEnumerator DamageRiskOnThreeIndependentSkeletons()
        {
            var matrix = UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            Assert.That(matrix, Is.Not.Null);
            Assert.That(matrix.Fixtures.Count, Is.EqualTo(3));
            var limits = UnityEditor.AssetDatabase.LoadAssetAtPath<RigQualityLimits>("Assets/UHPAPlayground/Data/Profiles/QualityLimits-v1.asset");
            Assert.That(limits, Is.Not.Null);
            report = new MatrixReport { unityVersion = Application.unityVersion, runId = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"), limitsVersion = limits.Version, qualityDigest = limits.Signature };
            runFolder = Path.GetFullPath("output/uhpa/runs/damage-matrix/" + report.runId);
            Directory.CreateDirectory(runFolder);
            var losses = new[] { LimbAvailability.LeftLeg, LimbAvailability.RightLeg, LimbAvailability.LeftLeg | LimbAvailability.RightArm, LimbAvailability.RightLeg | LimbAvailability.LeftArm };
            foreach (var fixture in matrix.Fixtures)
            {
                foreach (var loss in losses)
                    foreach (bool held in new[] { false, true })
                    {
                        yield return RunCase(fixture, loss, held, false, limits);
                        SaveReport();
                    }
                foreach (var loss in new[] { LimbAvailability.LeftLeg | LimbAvailability.RightLeg | LimbAvailability.RightArm, LimbAvailability.LeftLeg | LimbAvailability.LeftArm | LimbAvailability.RightArm })
                {
                    yield return RunCase(fixture, loss, false, true, limits);
                    SaveReport();
                }
            }
            var failed = report.cases.Where(c => !c.passed).ToArray();
            Assert.That(failed.Length, Is.Zero, string.Join("\n", failed.Select(c => c.fixture + " / " + c.loss + " / held=" + c.held + ": " + c.reason)));
        }
        private IEnumerator RunCase(LabRigFixture fixture, LimbAvailability loss, bool held, bool optional, RigQualityLimits limits)
        {
            var result = new CaseResult { fixture = fixture.Name, loss = loss.ToString(), held = held, optional = optional, profileFingerprint = fixture.Profile.Fingerprint };
            report.cases.Add(result);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Owned matrix floor";
            floor.transform.position = new Vector3(50, -.5f, 0);
            floor.transform.localScale = new Vector3(20, 1, 20);
            var grid = new GameObject("Owned spatial reference grid");
            var gridMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            gridMaterial.SetColor("_BaseColor", new Color(.15f, .18f, .22f));
            var lamp = new GameObject("Owned matrix light");
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            lamp.transform.rotation = Quaternion.Euler(50, -30, 0);
            var actor = UnityEngine.Object.Instantiate(fixture.Prefab, new Vector3(50, .01f, 0), Quaternion.identity);
            var viewHost = new GameObject("Owned views");
            var first = new GameObject("Owned first view").AddComponent<Camera>();
            var observer = new GameObject("Owned observer").AddComponent<Camera>();
            var prop = new GameObject("Owned two handed prop");
            LabDualViewCapture capture = null;
            try
            {
                var coordinator = actor.AddComponent<LabBodyCoordinator>();
                var inventory = actor.AddComponent<LabHandInventory>();
                LabHeldItem item = null;
                if (held)
                {
                    item = prop.AddComponent<LabHeldItem>();
                    var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    mesh.name = "Prop visual";
                    mesh.transform.SetParent(prop.transform, false);
                    mesh.transform.localScale = new Vector3(.15f, .08f, .3f);
                    UnityEngine.Object.DestroyImmediate(mesh.GetComponent<Collider>());
                    inventory.Hold(item, HandMask.Both);
                }
                coordinator.Initialize(actor.transform.Find("Visual"), fixture.Profile, new BodyState(LimbAvailability.All, held ? HandMask.Both : HandMask.None, 0), limits);
                float h = coordinator.Rig.Height;
                result.height = h;
                result.qualityDigest = coordinator.Quality.Signature;
                Assert.That(result.qualityDigest, Is.EqualTo(limits.Signature));
                result.fixedStep = Time.fixedDeltaTime;
                var physicalBodies = coordinator.Physical.Bodies;
                result.physicsIterations = physicalBodies.Max(b => b.solverIterations);
                var firstJoint = physicalBodies.Select(b => b.GetComponent<Joint>()).First(j => j != null);
                result.jointBackend = firstJoint.GetType().Name;
                result.jointPreprocessing = firstJoint.enablePreprocessing;
                result.physicsContactSkin = physicalBodies.SelectMany(b => b.GetComponentsInChildren<Collider>()).Max(c => c.contactOffset) / h;
                result.massRatio = physicalBodies.Max(b => b.mass) / physicalBodies.Min(b => b.mass);
                var inertia = physicalBodies.SelectMany(b => new[] { b.inertiaTensor.x, b.inertiaTensor.y, b.inertiaTensor.z }).ToArray();
                result.inertiaRatio = inertia.Max() / inertia.Min();
                result.maximumAngularSpeed = physicalBodies.Max(b => b.maxAngularVelocity);
                if (!RigGeometry.TryMeasureWorldBounds(actor.transform, out var measured))
                    throw new System.InvalidOperationException("Cannot measure current body geometry.");
                result.bodyLength = Mathf.Max(h, measured.size.y);
                for (int i = -20; i <= 20; i++)
                    for (int axis = 0; axis < 2; axis++)
                    {
                        var line = new GameObject("Grid line").AddComponent<LineRenderer>();
                        line.transform.SetParent(grid.transform, false);
                        line.sharedMaterial = gridMaterial;
                        line.widthMultiplier = h * .004f;
                        line.positionCount = 2;
                        float offset = i * h * .25f;
                        line.SetPosition(0, new Vector3(50 + (axis == 0 ? -5 * h : offset), h * .002f, axis == 0 ? offset : -5 * h));
                        line.SetPosition(1, new Vector3(50 + (axis == 0 ? 5 * h : offset), h * .002f, axis == 0 ? offset : 5 * h));
                    }
                if (item != null)
                {
                    prop.transform.SetParent(coordinator.Rig[BoneRole.RightHand], false);
                    prop.transform.localPosition = Vector3.zero;
                    inventory.BeginChargedThrow(50);
                }
                var anchor = viewHost.AddComponent<LabStableViewAnchor>();
                first.nearClipPlane = h * .015f;
                observer.nearClipPlane = h * .015f;
                first.farClipPlane = observer.farClipPlane = 100;
                first.fieldOfView = 75;
                observer.fieldOfView = 55;
                foreach (var camera in new[] { first, observer })
                {
                    camera.backgroundColor = new Color(.05f, .06f, .08f);
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.enabled = false;
                }
                bool record = !optional && held && loss == LimbAvailability.LeftLeg;
                if (record)
                {
                    result.captureFolder = Path.GetFullPath("output/uhpa/captures/" + report.runId + "-" + fixture.Name);
                    capture = viewHost.AddComponent<LabDualViewCapture>();
                    capture.Begin(first, observer, result.captureFolder);
                }
                var chains = new[] { new[] { BoneRole.LeftUpperLeg, BoneRole.LeftLowerLeg, BoneRole.LeftFoot }, new[] { BoneRole.RightUpperLeg, BoneRole.RightLowerLeg, BoneRole.RightFoot }, new[] { BoneRole.LeftUpperArm, BoneRole.LeftLowerArm, BoneRole.LeftHand }, new[] { BoneRole.RightUpperArm, BoneRole.RightLowerArm, BoneRole.RightHand } };
                var lengths = chains.SelectMany(c => new[] { coordinator.Rig.SegmentLength(c[0], c[1]), coordinator.Rig.SegmentLength(c[1], c[2]) }).ToArray();
                coordinator.DesiredVelocity = Vector3.forward * h * .12f;
                for (int i = 0; i < Mathf.CeilToInt(.4f / Time.fixedDeltaTime); i++)
                    yield return new WaitForFixedUpdate();
                coordinator.Damage(new DamageEvent(1, 1, loss));
                var previousOwner = coordinator.Owner;
                var previousRoot = actor.transform.position;
                Pose previousView = default;
                bool hasView = false;
                Vector3 crawlStart = default;
                bool crawled = false;
                int crawlFrames = 0;
                int sampleEvery = Mathf.Max(1, Mathf.RoundToInt(.1f / Time.fixedDeltaTime));
                for (int step = 0; step < Mathf.CeilToInt(20 / Time.fixedDeltaTime); step++)
                {
                    yield return new WaitForFixedUpdate();
                    result.elapsedSeconds = (step + 1) * Time.fixedDeltaTime;
                    if (coordinator.Owner == LabRootOwner.Physics)
                    {
                        coordinator.Physical.SyncVisualPose();
                        foreach (var body in coordinator.Physical.Bodies)
                        {
                            if (Enum.TryParse(body.name, out BoneRole role))
                                result.maxPhysicsResidual = Mathf.Max(result.maxPhysicsResidual, Vector3.Distance(body.position, coordinator.Rig[role].position) / h);
                            foreach (var volume in body.GetComponentsInChildren<Collider>())
                                if (volume.enabled && UnityEngine.Physics.ComputePenetration(volume, volume.transform.position, volume.transform.rotation,
                                    floor.GetComponent<Collider>(), floor.transform.position, floor.transform.rotation, out _, out float depth))
                                    result.maxPhysicsPenetration = Mathf.Max(result.maxPhysicsPenetration, depth / h);
                        }
                    }
                    result.sawPhysics |= coordinator.Owner == LabRootOwner.Physics;
                    result.sawRecovery |= coordinator.Owner == LabRootOwner.Recovery;
                    result.maxOwners = Mathf.Max(result.maxOwners, coordinator.ActiveWriterCount);
                    if (coordinator.Owner != previousOwner)
                        result.maxRootHandoff = Mathf.Max(result.maxRootHandoff, Vector3.Distance(previousRoot, actor.transform.position) / h);
                    previousOwner = coordinator.Owner;
                    previousRoot = actor.transform.position;
                    int n = 0;
                    foreach (var chain in chains)
                        for (int j = 0; j < 2; j++)
                        {
                            float length = coordinator.Rig.SegmentLength(chain[j], chain[j + 1]);
                            result.maxSegmentError = Mathf.Max(result.maxSegmentError, Mathf.Abs(length - lengths[n]) / lengths[n]);
                            n++;
                        }
                    var hips = coordinator.Rig[BoneRole.Hips].position;
                    var ground = coordinator.Owner == LabRootOwner.Controller ? actor.transform.position : hips - Vector3.up * h * .16f;
                    var pose = anchor.Evaluate(new LabBodyViewState(ground, Quaternion.Euler(12, 0, 0), coordinator.Mode, h, coordinator.Mode == TransitionMode.Normal ? coordinator.StandingViewForward : coordinator.LowViewForward), Time.fixedDeltaTime);
                    first.transform.SetPositionAndRotation(pose.position, pose.rotation);
                    var target = hips + Vector3.up * h * .1f;
                    observer.transform.position = target + new Vector3(-1.7f, 1.2f, 2) * h;
                    observer.transform.LookAt(target);
                    if (hasView)
                        result.maxViewStep = Mathf.Max(result.maxViewStep, Vector3.Distance(previousView.position, pose.position) / h);
                    previousView = pose;
                    hasView = true;
                    if (step % sampleEvery == 0)
                    {
                        result.frames.Add(new Frame { step = step, mode = coordinator.Mode.ToString(), owner = coordinator.Owner.ToString(), root = actor.transform.position, hips = hips, view = pose.position, contactError = coordinator.ContactError });
                        capture?.Capture(step / sampleEvery, step * Time.fixedDeltaTime);
                    }
                    if (coordinator.Mode == TransitionMode.Crawling)
                    {
                        if (!crawled)
                        {
                            crawled = true;
                            crawlStart = actor.transform.position;
                        }
                        crawlFrames++;
                        coordinator.DesiredVelocity = Vector3.forward * h * .15f;
                        result.crawlDistance = Vector3.ProjectOnPlane(actor.transform.position - crawlStart, Vector3.up).magnitude;
                        result.maxContactError = Mathf.Max(result.maxContactError, coordinator.ContactError);
                        foreach (var bone in fixture.Profile.Bones.Where(b => b.Role == BoneRole.LeftFoot || b.Role == BoneRole.RightFoot || b.Role == BoneRole.LeftHand || b.Role == BoneRole.RightHand))
                        {
                            if ((coordinator.State.Available & UHPA.Physics.PhysicsPoseBridge.LimbFor(bone.Role)) == 0)
                                continue;
                            float y = coordinator.Rig[bone.Role].TransformPoint(bone.SupportOffset).y;
                            result.maxSupportPenetration = Mathf.Max(result.maxSupportPenetration, -y / h);
                        }
                        if (result.crawlDistance >= result.bodyLength)
                            break;
                    }
                    if (coordinator.Mode == TransitionMode.SafePose || coordinator.Mode == TransitionMode.Unsupported || !string.IsNullOrEmpty(coordinator.LastFailure))
                    {
                        result.reason = coordinator.LastFailure ?? coordinator.Mode.ToString();
                        break;
                    }
                }
                result.drops = item != null ? item.DropCount : 0;
                if (optional)
                {
                    result.passed = result.sawPhysics && coordinator.Mode == TransitionMode.SafePose;
                    result.reason = "Exploratory combination: " + coordinator.Mode + "; locomotion remains unvalidated.";
                }
                else
                {
                    result.passed = result.sawPhysics && result.sawRecovery && crawled && result.crawlDistance >= result.bodyLength && result.maxOwners == 1 && result.maxSegmentError <= limits.RelativeSegmentError && result.maxContactError <= limits.RelativeContactError && result.maxSupportPenetration <= limits.RelativePenetration && result.maxPhysicsPenetration <= limits.RelativePenetration && result.maxPhysicsResidual <= limits.RelativeContactError && result.maxRootHandoff <= limits.RelativeRootJump && result.maxViewStep <= limits.RelativeCameraJump && (!held || result.drops == 1);
                    if (!result.passed && string.IsNullOrEmpty(result.reason))
                        result.reason = "mode=" + coordinator.Mode + " distance=" + result.crawlDistance / h + " segment=" + result.maxSegmentError + " contact=" + result.maxContactError + " penetration=" + result.maxSupportPenetration + " physicalPen=" + result.maxPhysicsPenetration + " physicalResidual=" + result.maxPhysicsResidual + " root=" + result.maxRootHandoff + " view=" + result.maxViewStep + " drops=" + result.drops;
                }
            }
            finally { capture?.Stop(); UnityEngine.Object.DestroyImmediate(actor); UnityEngine.Object.DestroyImmediate(floor); UnityEngine.Object.DestroyImmediate(grid); UnityEngine.Object.DestroyImmediate(gridMaterial); UnityEngine.Object.DestroyImmediate(lamp); UnityEngine.Object.DestroyImmediate(viewHost); UnityEngine.Object.DestroyImmediate(first.gameObject); UnityEngine.Object.DestroyImmediate(observer.gameObject); UnityEngine.Object.DestroyImmediate(prop); }
        }
        private void SaveReport()
        {
            File.WriteAllText(Path.Combine(runFolder, "results.json"), JsonUtility.ToJson(report, true));
            File.WriteAllText(Path.GetFullPath("output/uhpa/latest-matrix.txt"), runFolder);
        }
    }
}
#endif
