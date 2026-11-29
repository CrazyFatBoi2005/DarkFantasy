using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class PortalVfxPrefabTests
    {
        const string PrefabPath = "Assets/Game/Prefabs/VFX/QuestPortalVFX.prefab";
        GameObject Prefab => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

        [Test]
        public void ExportedAssetHasPortableOriginAndAuthoredSurfaces()
        {
            var prefab = Prefab;
            Assert.That(prefab, Is.Not.Null, "Extract the conveyor VFX first.");
            Assert.That(prefab.transform.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(prefab.transform.localRotation, Is.EqualTo(Quaternion.identity));
            Assert.That(prefab.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(prefab.GetComponentsInChildren<Renderer>(true), Has.Length.EqualTo(2));
            Assert.That(prefab.GetComponentsInChildren<Light>(true).Length, Is.GreaterThan(0));
        }

        [Test]
        public void MeshesAndMaterialsRemainPersistentAndShadersCompile()
        {
            Assert.That(Prefab, Is.Not.Null);
            foreach (var renderer in Prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh, Is.Not.Null);
                Assert.That(EditorUtility.IsPersistent(mesh), Is.True);
                Assert.That(mesh.vertexCount, Is.GreaterThan(0));
                foreach (var material in renderer.sharedMaterials)
                {
                    Assert.That(material, Is.Not.Null);
                    Assert.That(EditorUtility.IsPersistent(material), Is.True);
                    Assert.That(material.shader, Is.Not.Null);
                    Assert.That(ShaderUtil.ShaderHasError(material.shader), Is.False, material.shader.name);
                }
            }
        }

        [Test]
        public void EffectDoesNotCarryScenePhysicsCameraOrQuestLogic()
        {
            Assert.That(Prefab, Is.Not.Null);
            Assert.That(Prefab.GetComponentsInChildren<Collider>(true), Is.Empty);
            Assert.That(Prefab.GetComponentsInChildren<Camera>(true), Is.Empty);
            var scripts = Prefab.GetComponentsInChildren<MonoBehaviour>(true);
            Assert.That(scripts.All(s => s != null && s.GetType().Namespace != null && s.GetType().Namespace.StartsWith("UnityEngine.Rendering")), Is.True,
                "Only the rendering pipeline's optional light data belongs in the reusable VFX.");
        }

        [Test]
        public void ConveyorUsesOneSharedEffectAndKeepsItsSpillLightsInsideIt()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/FranksConveyor.unity");
            try
            {
                var root = scene.GetRootGameObjects().Single(go => go.name == "Portal arrival | art pass");
                var effect = root.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Portal R4 volume");
                Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(effect.gameObject), Is.EqualTo(PrefabPath));
                Assert.That(PrefabUtility.IsAnyPrefabInstanceRoot(effect.gameObject), Is.True);
                Assert.That(effect.GetComponentsInChildren<Renderer>(true), Has.Length.EqualTo(2));
                var spillLights = root.GetComponentsInChildren<Light>(true).Where(light => light.name == "Curtain stone spill").ToArray();
                Assert.That(spillLights, Has.Length.EqualTo(2));
                Assert.That(spillLights.All(light => light.transform.IsChildOf(effect)), Is.True,
                    "Loose spill lights would duplicate the source prefab after a scene merge.");
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void SerializedReferencesAreSelfContainedOrProjectAssets()
        {
            Assert.That(Prefab, Is.Not.Null);
            foreach (var component in Prefab.GetComponentsInChildren<Component>(true))
            {
                Assert.That(component, Is.Not.Null, "Missing script in prefab.");
                var serialized = new SerializedObject(component);
                var property = serialized.GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    if (property.objectReferenceValue != null)
                        Assert.That(EditorUtility.IsPersistent(property.objectReferenceValue), Is.True, component.name + ": " + property.propertyPath);
                    else
                        AssertEmptyReference(property.objectReferenceEntityIdValue, component.name + ": missing " + property.propertyPath);
                }
            }
        }

        static void AssertEmptyReference<T>(T value, string message) => Assert.That(value, Is.EqualTo(default(T)), message);
    }
}
