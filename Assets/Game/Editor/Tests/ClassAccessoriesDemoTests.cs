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
        [Test] public void BeltOpeningClearsMeasuredTunicBand()
        {
            var panel = Open(); var animator = panel.Wardrobe.ModelRoot.GetComponent<Animator>();
            var skin = animator.GetComponentInChildren<SkinnedMeshRenderer>();
            var metrics = DarkFantasy.Locomotion.RigMetrics.Measure(animator, skin);
            float y = animator.GetBoneTransform(HumanBodyBones.Hips).position.y + metrics.Height * .07f;
            var instance = panel.Wardrobe.GetEquippedInstance("waist");
            var points = ClassAccessoriesDemoSetup.TrunkPoints(skin, animator, y, metrics.Height * .05f);
            foreach (var p in points)
            {
                var local = instance.transform.InverseTransformPoint(p) - new Vector3(0, 0, -.06f);
                float radius = Mathf.Sqrt(Mathf.Pow(local.x / .295f, 2) + Mathf.Pow(local.z / .315f, 2));
                Assert.That(radius, Is.LessThan(.952f), "Tunic cross-section must fit inside the ten-sided authored belt hole.");
            }
        }
        static Bounds WorldBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            var result = renderers[0].bounds; foreach (var r in renderers.Skip(1)) result.Encapsulate(r.bounds); return result;
        }
    }
}
