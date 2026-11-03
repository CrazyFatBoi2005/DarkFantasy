using System.Linq;
using DarkFantasy.EditorTools;
using DarkFantasy.Wardrobe;
using DarkFantasy.WardrobeDemo;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class ClassAccessoriesDemoTests
    {
        ClassAccessoriesDemoController Open()
        {
            EditorSceneManager.OpenScene(ClassAccessoriesDemoSetup.ScenePath);
            return Object.FindAnyObjectByType<ClassAccessoriesDemoController>();
        }
        [Test] public void SavedNativeFittingSceneHasFourIndependentTexturedItems()
        {
            var panel = Open(); Assert.That(panel, Is.Not.Null);
            var animator = panel.Wardrobe.ModelRoot.GetComponent<Animator>();
            Assert.That(animator.isHuman && animator.avatar.isValid, Is.True);
            foreach (var slot in ClassAccessoriesDemoSetup.SlotIds)
            {
                var instance = panel.Wardrobe.GetEquippedInstance(slot); Assert.That(instance, Is.Not.Null, slot);
                Assert.That(instance.GetComponentsInChildren<Collider>(true), Is.Empty);
                Assert.That(instance.transform.localScale.x > 0 && instance.transform.localScale.y > 0 && instance.transform.localScale.z > 0, Is.True);
                foreach (var mesh in instance.GetComponentsInChildren<MeshFilter>(true)) Assert.That(mesh.sharedMesh.uv.Length, Is.EqualTo(mesh.sharedMesh.vertexCount));
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                {
                    var texture = renderer.sharedMaterial.GetTexture("_BaseMap") as Texture2D;
                    Assert.That(texture, Is.Not.Null); Assert.That(texture.width, Is.EqualTo(256));
                    Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Point));
                }
            }
            Assert.That(panel.LeftBoot.Prefab, Is.Not.SameAs(panel.RightBoot.Prefab), "The opposite foot uses mirrored mesh geometry, not a negative bone scale.");
        }
        [Test] public void ControlsEquipClearAndReplaceWithoutDuplicates()
        {
            var panel = Open(); panel.Clear();
            foreach (var slot in ClassAccessoriesDemoSetup.SlotIds) Assert.That(panel.Wardrobe.GetEquippedInstance(slot), Is.Null);
            panel.EquipAll(); panel.EquipAll();
            Assert.That(panel.Wardrobe.GetComponentsInChildren<WardrobeInstance>(true).Length, Is.EqualTo(4));
            panel.ToggleHat(); Assert.That(panel.Wardrobe.GetEquippedInstance("head"), Is.Null);
            panel.ToggleHat(); Assert.That(panel.Wardrobe.GetEquippedInstance("head"), Is.Not.Null);
            panel.ToggleBoots(); Assert.That(panel.Wardrobe.GetEquippedInstance("left-foot"), Is.Null); Assert.That(panel.Wardrobe.GetEquippedInstance("right-foot"), Is.Null);
            panel.ToggleBoots(); panel.ToggleBelt(); panel.ToggleBelt();
            Assert.That(panel.Wardrobe.GetComponentsInChildren<WardrobeInstance>(true).Length, Is.EqualTo(4));
        }
        [Test] public void HatKeepsFaceClearAndBootsEncloseWeightedFeet()
        {
            var panel = Open(); var animator = panel.Wardrobe.ModelRoot.GetComponent<Animator>();
            var skin = animator.GetComponentInChildren<SkinnedMeshRenderer>();
            var head = ClassAccessoriesDemoSetup.WeightedBounds(skin, animator, HumanBodyBones.Head);
            var hat = WorldBounds(panel.Wardrobe.GetEquippedInstance("head"));
            Assert.That(hat.min.y, Is.GreaterThan(head.center.y + head.size.y * .15f), "Brim must remain above the eye/face band.");
            foreach (bool left in new[] { true, false })
            {
                var foot = ClassAccessoriesDemoSetup.WeightedBounds(skin, animator,
                    left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                var boot = WorldBounds(panel.Wardrobe.GetEquippedInstance(left ? "left-foot" : "right-foot"));
                Assert.That(boot.min.y, Is.LessThanOrEqualTo(foot.min.y));
                Assert.That(boot.max.y, Is.GreaterThanOrEqualTo(foot.max.y));
                Assert.That(boot.min.x, Is.LessThanOrEqualTo(foot.min.x)); Assert.That(boot.max.x, Is.GreaterThanOrEqualTo(foot.max.x));
                Assert.That(boot.min.z, Is.LessThanOrEqualTo(foot.min.z)); Assert.That(boot.max.z, Is.GreaterThanOrEqualTo(foot.max.z));
            }
        }
        [Test] public void ShoeToeAndCuffFollowEachAnkleInsteadOfSceneAxes()
        {
            var panel = Open(); var animator = panel.Wardrobe.ModelRoot.GetComponent<Animator>();
            foreach (bool left in new[] { true, false })
            {
                var ankle = animator.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                var toe = animator.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                var item = left ? panel.LeftBoot : panel.RightBoot;
                var boot = panel.Wardrobe.GetEquippedInstance(item.SlotId).transform;
                Assert.That(Vector3.Dot(boot.TransformDirection(ClassAccessoriesDemoSetup.BootForward(item.Prefab)),
                    ClassAccessoriesDemoSetup.FootFrame(animator, left) * Vector3.forward), Is.GreaterThan(.999f),
                    "Each shoe must point along its own ankle-to-toe direction.");
                var cuff = ClassAccessoriesDemoSetup.BootCuffCenter(item.Prefab);
                var shaftAxis = boot.TransformPoint(new Vector3(cuff.x, 0, cuff.z));
                Assert.That(Vector3.ProjectOnPlane(shaftAxis - ankle.position, boot.up).magnitude, Is.LessThan(.003f),
                    "The ankle must enter the shaft, not the centre of the entire shoe bounds.");
                var before = ankle.localRotation;
                var beforeAnkleWorld = ankle.rotation;
                var beforeBootWorld = boot.rotation;
                try
                {
                    ankle.localRotation = before * Quaternion.Euler(12, 7, 0);
                    var expected = ankle.rotation * Quaternion.Inverse(beforeAnkleWorld) * beforeBootWorld;
                    Assert.That(Quaternion.Angle(boot.rotation, expected), Is.LessThan(.01f));
                }
                finally { ankle.localRotation = before; }
            }
        }
        [Test] public void ShoeShellCoversFootVerticesBelowEachAnkle()
        {
            var panel = Open(); var animator = panel.Wardrobe.ModelRoot.GetComponent<Animator>();
            var skin = animator.GetComponentInChildren<SkinnedMeshRenderer>();
            foreach (bool left in new[] { true, false })
            {
                var ankle = animator.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                var boot = panel.Wardrobe.GetEquippedInstance(left ? "left-foot" : "right-foot");
                var points = ClassAccessoriesDemoSetup.WeightedPoints(skin, animator,
                    left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes)
                    .Where(p => p.y < ankle.position.y - .005f).ToArray();
                Assert.That(points.Length, Is.GreaterThan(5));
                foreach (var point in points)
                    Assert.That(InsideShell(boot, point), Is.True, $"{boot.name}: visible foot vertex protrudes at {point}");
            }
        }
        static bool InsideShell(GameObject root, Vector3 worldPoint)
        {
            var ray = new Ray(root.transform.InverseTransformPoint(worldPoint), new Vector3(1f, .013f, .007f).normalized);
            var hits = new System.Collections.Generic.List<float>();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var vertices = filter.sharedMesh.vertices.Select(v => root.transform.InverseTransformPoint(filter.transform.TransformPoint(v))).ToArray();
                var triangles = filter.sharedMesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var a = vertices[triangles[i]]; var edge1 = vertices[triangles[i + 1]] - a; var edge2 = vertices[triangles[i + 2]] - a;
                    var h = Vector3.Cross(ray.direction, edge2); float det = Vector3.Dot(edge1, h);
                    if (Mathf.Abs(det) < 1e-7f) continue;
                    var offset = ray.origin - a; float u = Vector3.Dot(offset, h) / det;
                    if (u < 0 || u > 1) continue;
                    var q = Vector3.Cross(offset, edge1); float v = Vector3.Dot(ray.direction, q) / det;
                    if (v < 0 || u + v > 1) continue;
                    float distance = Vector3.Dot(edge2, q) / det;
                    if (distance > .00001f && !hits.Any(t => Mathf.Abs(t - distance) < .00001f)) hits.Add(distance);
                }
            }
            return hits.Count % 2 == 1;
        }
        [Test] public void BeltOpeningClearsMeasuredTunicBand()
        {
            var panel = Open(); var animator = panel.Wardrobe.ModelRoot.GetComponent<Animator>();
            var skin = animator.GetComponentInChildren<SkinnedMeshRenderer>();
            var metrics = DarkFantasy.Locomotion.RigMetrics.Measure(animator, skin);
            float y = animator.GetBoneTransform(HumanBodyBones.Hips).position.y + metrics.Height * .07f;
            var instance = panel.Wardrobe.GetEquippedInstance("waist");
            var points = ClassAccessoriesDemoSetup.TrunkPoints(skin, animator, y, metrics.Height * .015f);
            foreach (var p in points)
            {
                var local = instance.transform.InverseTransformPoint(p) - new Vector3(0, 0, -.06f);
                float radius = Mathf.Sqrt(Mathf.Pow(local.x / .295f, 2) + Mathf.Pow(local.z / .315f, 2));
                Assert.That(radius, Is.LessThan(.952f), "Tunic cross-section must fit inside the authored belt hole.");
            }
        }
        [Test] public void FittedBeltPreservesThePaintedSourceUvLayout()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ClassAccessoriesDemoSetup.ArtFolder + "/RogueBelt.fbx").GetComponentInChildren<MeshFilter>().sharedMesh;
            var fitted = AssetDatabase.LoadAssetAtPath<GameObject>(ClassAccessoriesDemoSetup.ItemsFolder + "/RogueBelt.prefab").GetComponentInChildren<MeshFilter>().sharedMesh;
            CollectionAssert.AreEqual(source.uv, fitted.uv, "Conforming the leather band must preserve its painted UVs.");
            CollectionAssert.AreEqual(source.triangles, fitted.triangles);
        }
        [Test] public void RealBeltInnerWallStaysCloseToTheTunic()
        {
            var panel = Open(); var animator = panel.Wardrobe.ModelRoot.GetComponent<Animator>();
            var skin = animator.GetComponentInChildren<SkinnedMeshRenderer>();
            var metrics = DarkFantasy.Locomotion.RigMetrics.Measure(animator, skin);
            float y = animator.GetBoneTransform(HumanBodyBones.Hips).position.y + metrics.Height * .07f;
            var points = ClassAccessoriesDemoSetup.TrunkPoints(skin, animator, y, metrics.Height * .015f);
            var bounds = new Bounds(points[0], Vector3.zero); foreach (var p in points) bounds.Encapsulate(p);
            var belt = panel.Wardrobe.GetEquippedInstance("waist");
            foreach (var point in points)
            {
                var origin = new Vector3(bounds.center.x, point.y, bounds.center.z);
                var delta = point - origin; float hit = FirstWall(belt, new Ray(origin, delta.normalized));
                Assert.That(hit, Is.Not.EqualTo(float.PositiveInfinity), "The belt must form a continuous enclosing band.");
                Assert.That(hit - delta.magnitude, Is.InRange(-.001f, .025f), "Real strap wall must clear the cloth without floating far away.");
            }
        }
        static float FirstWall(GameObject root, Ray ray)
        {
            float nearest = float.PositiveInfinity;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var vertices = filter.sharedMesh.vertices.Select(v => filter.transform.TransformPoint(v)).ToArray();
                var triangles = filter.sharedMesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var a = vertices[triangles[i]]; var e1 = vertices[triangles[i + 1]] - a; var e2 = vertices[triangles[i + 2]] - a;
                    var h = Vector3.Cross(ray.direction, e2); float det = Vector3.Dot(e1, h);
                    if (Mathf.Abs(det) < 1e-8f) continue;
                    var offset = ray.origin - a; float u = Vector3.Dot(offset, h) / det;
                    if (u < 0 || u > 1) continue;
                    var q = Vector3.Cross(offset, e1); float v = Vector3.Dot(ray.direction, q) / det;
                    if (v < 0 || u + v > 1) continue;
                    float t = Vector3.Dot(e2, q) / det;
                    if (t > 0) nearest = Mathf.Min(nearest, t);
                }
            }
            return nearest;
        }
        static Bounds WorldBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            var result = renderers[0].bounds; foreach (var r in renderers.Skip(1)) result.Encapsulate(r.bounds); return result;
        }
    }
}
