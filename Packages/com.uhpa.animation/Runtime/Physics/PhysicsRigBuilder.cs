using System;
using System.Collections.Generic;
using System.Linq;
using UHPA.Anatomy;
using UnityEngine;
namespace UHPA.Physics
{
    public static class PhysicsRigBuilder
    {
        public static PhysicsPoseBridge Build(RigBinding visual, PhysicsRigDefinition settings)
        {
            if (visual == null)
                throw new ArgumentNullException(nameof(visual));
            bool temporary = settings == null;
            if (temporary)
                settings = ScriptableObject.CreateInstance<PhysicsRigDefinition>();
            var root = new GameObject("UHPA owned physical rig");
            root.transform.SetPositionAndRotation(visual.Root.position, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            var bodies = new Dictionary<BoneRole, Rigidbody>();
            var colliders = new Dictionary<BoneRole, Collider[]>();
            var volumes = new Dictionary<BoneRole, float>();
            try
            {
                foreach (var role in RigDefinition.RequiredRoles)
                {
                    var bone = visual[role];
                    if (bone == null)
                        throw new InvalidOperationException("Missing physical role: " + role);
                    var go = new GameObject(role.ToString());
                    go.transform.SetParent(root.transform, false);
                    go.transform.SetPositionAndRotation(bone.position, bone.rotation);
                    var body = go.AddComponent<Rigidbody>();
                    body.isKinematic = true;
                    body.mass = settings.TotalMass / RigDefinition.RequiredRoles.Count;
                    body.linearDamping = settings.LinearDamping;
                    body.angularDamping = settings.AngularDamping;
                    body.maxAngularVelocity = settings.MaxAngularSpeed;
                    body.solverIterations = settings.SolverIterations;
                    body.solverVelocityIterations = settings.SolverIterations;
                    body.maxDepenetrationVelocity = Mathf.Max(1, visual.Height * 6);
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    bodies[role] = body;
                    var next = Next(role);
                    var endpoint = next.HasValue ? visual[next.Value] : null;
                    var shape = new GameObject("Contact volume");
                    shape.transform.SetParent(go.transform, false);
                    float radius = Mathf.Max(.005f, visual.Height * settings.RadiusFraction);
                    if (endpoint != null)
                    {
                        var direction = go.transform.InverseTransformDirection(endpoint.position - bone.position);
                        float length = direction.magnitude;
                        shape.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction);
                        var capsule = shape.AddComponent<CapsuleCollider>();
                        capsule.direction = 1;
                        capsule.radius = radius;
                        capsule.height = Mathf.Max(length + radius * 2, radius * 2);
                        capsule.center = Vector3.up * length * .5f;
                        colliders[role] = new Collider[] { capsule };
                        volumes[role] = Mathf.PI * radius * radius * length + 4f / 3f * Mathf.PI * radius * radius * radius;
                    }
                    else
                    {
                        var sphere = shape.AddComponent<SphereCollider>();
                        sphere.radius = role == BoneRole.Head ? radius * 1.6f : radius;
                        var mapping = visual.Definition.Bones.FirstOrDefault(b => b.Role == role);
                        if (mapping != null && (role == BoneRole.LeftFoot || role == BoneRole.RightFoot || role == BoneRole.LeftHand || role == BoneRole.RightHand))
                            shape.transform.localPosition = Quaternion.Inverse(body.rotation) * (bone.TransformVector(mapping.SupportOffset) + visual.Root.up * sphere.radius);
                        if (role == BoneRole.Head && mapping != null && mapping.PhysicsRadius > 0)
                        {
                            shape.transform.localPosition = Quaternion.Inverse(body.rotation) * bone.TransformVector(mapping.PhysicsCenter);
                            sphere.radius = mapping.PhysicsRadius * Mathf.Max(bone.lossyScale.x, Mathf.Max(bone.lossyScale.y, bone.lossyScale.z));
                        }
                        else if (role == BoneRole.Head && visual.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s => s.sharedMesh != null && !s.sharedMesh.isReadable))
                            throw new InvalidOperationException("Head collision geometry is not calibrated for this read-only mesh. Run editor geometry calibration; do not change the source importer.");
                        else if (role == BoneRole.Head && TryHeadVolume(visual, go.transform, out var center, out var measuredRadius))
                        {
                            shape.transform.localPosition = center;
                            sphere.radius = Mathf.Max(radius, measuredRadius);
                        }
                        colliders[role] = new Collider[] { sphere };
                        volumes[role] = 4f / 3f * Mathf.PI * sphere.radius * sphere.radius * sphere.radius;
                    }
                }
                var ordered = volumes.Values.OrderBy(v => v).ToArray();
                float median = ordered[ordered.Length / 2];
                float bound = Mathf.Sqrt(settings.MaxMassRatio);
                var massWeights = volumes.ToDictionary(p => p.Key, p => Mathf.Clamp(p.Value, median / bound, median * bound));
                float volume = massWeights.Values.Sum();
                foreach (var pair in bodies)
                    pair.Value.mass = Mathf.Max(.01f, settings.TotalMass * massWeights[pair.Key] / volume);
                foreach (var pair in bodies)
                {
                    var body = pair.Value;
                    var shape = colliders[pair.Key][0];
                    // Native kinematic bodies have not yet calculated their shape inertia and can still return unit defaults.
                    // Calculate metric mass properties before Enter rather than freezing those defaults into the ragdoll.
                    if (shape is CapsuleCollider capsule)
                    {
                        body.centerOfMass = body.transform.InverseTransformPoint(capsule.transform.TransformPoint(capsule.center));
                        body.inertiaTensorRotation = Quaternion.Inverse(body.rotation) * capsule.transform.rotation;
                        body.inertiaTensor = PhysicsMassProperties.Capsule(body.mass, capsule.radius, Mathf.Max(0, capsule.height - capsule.radius * 2));
                    }
                    else if (shape is SphereCollider sphere)
                    {
                        body.centerOfMass = body.transform.InverseTransformPoint(sphere.transform.TransformPoint(sphere.center));
                        body.inertiaTensorRotation = Quaternion.identity;
                        body.inertiaTensor = PhysicsMassProperties.Sphere(body.mass, sphere.radius);
                    }
                }
                var principal = bodies.Values.SelectMany(b => new[] { b.inertiaTensor.x, b.inertiaTensor.y, b.inertiaTensor.z }).OrderBy(v => v).ToArray();
                float medianInertia = principal[principal.Length / 2];
                float inertiaBound = Mathf.Sqrt(settings.MaxInertiaRatio);
                foreach (var body in bodies.Values)
                {
                    var tensor = body.inertiaTensor;
                    body.inertiaTensor = new Vector3(Mathf.Clamp(tensor.x, medianInertia / inertiaBound, medianInertia * inertiaBound),
                        Mathf.Clamp(tensor.y, medianInertia / inertiaBound, medianInertia * inertiaBound),
                        Mathf.Clamp(tensor.z, medianInertia / inertiaBound, medianInertia * inertiaBound));
                }
                foreach (var pair in bodies)
                {
                    var parent = Parent(pair.Key);
                    if (!parent.HasValue)
                        continue;
                    var body = pair.Value;
                    var connected = bodies[parent.Value];
                    var joint = body.gameObject.AddComponent<CharacterJoint>();
                    joint.connectedBody = connected;
                    joint.autoConfigureConnectedAnchor = false;
                    joint.anchor = Vector3.zero;
                    joint.connectedAnchor = connected.transform.InverseTransformPoint(body.position);
                    var mapping = visual.Definition.Bones.FirstOrDefault(b => b.Role == pair.Key);
                    Vector3 primary = mapping?.PrimaryAxis ?? Vector3.up, bend = mapping?.BendAxis ?? Vector3.forward;
                    var hinge = PhysicsJointCalibration.UnityHingeAxis(primary, bend);
                    joint.axis = hinge.sqrMagnitude > .001f ? hinge.normalized : Vector3.right;
                    joint.swingAxis = Vector3.ProjectOnPlane(primary, joint.axis).normalized;
                    bool distal = pair.Key == BoneRole.LeftLowerLeg || pair.Key == BoneRole.RightLowerLeg || pair.Key == BoneRole.LeftLowerArm || pair.Key == BoneRole.RightLowerArm;
                    var relativeLimits = new Vector2(-65, 65);
                    var tipRole = Next(pair.Key);
                    if (distal && parent.HasValue && tipRole.HasValue)
                    {
                        float referenceFlexion = PhysicsJointCalibration.Flexion(visual[parent.Value].position, visual[pair.Key].position, visual[tipRole.Value].position);
                        relativeLimits = PhysicsJointCalibration.RelativeLimits(mapping?.FlexionLimits ?? new Vector2(0, 155), referenceFlexion);
                    }
                    joint.lowTwistLimit = new SoftJointLimit { limit = Mathf.Clamp(relativeLimits.x, -177, 177) };
                    joint.highTwistLimit = new SoftJointLimit { limit = Mathf.Clamp(relativeLimits.y, -177, 177) };
                    joint.swing1Limit = new SoftJointLimit { limit = distal ? 15 : 40 };
                    joint.swing2Limit = new SoftJointLimit { limit = distal ? 15 : 40 };
                    // Projection teleports joints after contact resolution and can push a constrained limb through the floor.
                    joint.enableProjection = false;
                    joint.enablePreprocessing = false;
                }
                var all = colliders.Values.SelectMany(v => v).ToArray();
                foreach (var collider in all)
                    collider.contactOffset = Mathf.Max(.0001f, visual.Height * settings.ContactOffsetFraction);
                for (int i = 0; i < all.Length; i++)
                    for (int j = i + 1; j < all.Length; j++)
                        UnityEngine.Physics.IgnoreCollision(all[i], all[j], true);
                return new PhysicsPoseBridge(visual, root, bodies, colliders);
            }
            catch { UnityEngine.Object.DestroyImmediate(root); throw; }
            finally { if (temporary) UnityEngine.Object.DestroyImmediate(settings); }
        }
        private static BoneRole? Next(BoneRole role)
        {
            switch (role)
            {
                case BoneRole.Hips:
                    return BoneRole.Spine;
                case BoneRole.Spine:
                    return BoneRole.Head;
                case BoneRole.LeftUpperArm:
                    return BoneRole.LeftLowerArm;
                case BoneRole.LeftLowerArm:
                    return BoneRole.LeftHand;
                case BoneRole.RightUpperArm:
                    return BoneRole.RightLowerArm;
                case BoneRole.RightLowerArm:
                    return BoneRole.RightHand;
                case BoneRole.LeftUpperLeg:
                    return BoneRole.LeftLowerLeg;
                case BoneRole.LeftLowerLeg:
                    return BoneRole.LeftFoot;
                case BoneRole.RightUpperLeg:
                    return BoneRole.RightLowerLeg;
                case BoneRole.RightLowerLeg:
                    return BoneRole.RightFoot;
                default:
                    return null;
            }
        }
        private static bool TryHeadVolume(RigBinding rig, Transform physical, out Vector3 center, out float radius)
        {
            var points = new List<Vector3>();
            var head = rig[BoneRole.Head];
            foreach (var skin in rig.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = skin.sharedMesh;
                if (mesh == null || !mesh.isReadable)
                    continue;
                var weights = mesh.boneWeights;
                var vertices = mesh.vertices;
                var included = skin.bones.Select(b => b != null && (b == head || b.IsChildOf(head))).ToArray();
                bool HeadIndex(int index) => index >= 0 && index < included.Length && included[index];
                for (int i = 0; i < Math.Min(weights.Length, vertices.Length); i++)
                {
                    var w = weights[i];
                    float weight = (HeadIndex(w.boneIndex0) ? w.weight0 : 0) + (HeadIndex(w.boneIndex1) ? w.weight1 : 0) + (HeadIndex(w.boneIndex2) ? w.weight2 : 0) + (HeadIndex(w.boneIndex3) ? w.weight3 : 0);
                    if (weight > .5f)
                        points.Add(physical.InverseTransformPoint(skin.transform.TransformPoint(vertices[i])));
                }
            }
            center = Vector3.zero;
            radius = 0;
            if (points.Count == 0)
                return false;
            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (var p in points)
                bounds.Encapsulate(p);
            center = bounds.center;
            foreach (var p in points)
                radius = Mathf.Max(radius, Vector3.Distance(center, p));
            return true;
        }
        private static BoneRole? Parent(BoneRole role)
        {
            switch (role)
            {
                case BoneRole.Hips:
                    return null;
                case BoneRole.Spine:
                    return BoneRole.Hips;
                case BoneRole.Head:
                    return BoneRole.Spine;
                case BoneRole.LeftUpperArm:
                case BoneRole.RightUpperArm:
                    return BoneRole.Spine;
                case BoneRole.LeftLowerArm:
                    return BoneRole.LeftUpperArm;
                case BoneRole.LeftHand:
                    return BoneRole.LeftLowerArm;
                case BoneRole.RightLowerArm:
                    return BoneRole.RightUpperArm;
                case BoneRole.RightHand:
                    return BoneRole.RightLowerArm;
                case BoneRole.LeftUpperLeg:
                case BoneRole.RightUpperLeg:
                    return BoneRole.Hips;
                case BoneRole.LeftLowerLeg:
                    return BoneRole.LeftUpperLeg;
                case BoneRole.LeftFoot:
                    return BoneRole.LeftLowerLeg;
                case BoneRole.RightLowerLeg:
                    return BoneRole.RightUpperLeg;
                case BoneRole.RightFoot:
                    return BoneRole.RightLowerLeg;
                default:
                    return BoneRole.Hips;
            }
        }
    }
}
