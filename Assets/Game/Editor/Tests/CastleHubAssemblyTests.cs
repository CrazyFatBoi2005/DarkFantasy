using DarkFantasy.Castle;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class CastleHubAssemblyTests
    {
        [TestCase(false, 3f, 2f, .7f, false)]
        [TestCase(true, 0f, 2f, .7f, false)]
        [TestCase(true, 2f, .4f, .7f, false)]
        [TestCase(true, 2f, .8f, .7f, true)]
        [TestCase(true, 5f, .8f, .7f, true)]
        public void FootstepDustRequiresGroundMovementAndStride(bool grounded,float speed,float distance,float stride,bool expected)
            => Assert.That(CarpetDustSurface.CanEmit(grounded,speed,distance,stride),Is.EqualTo(expected));

        [Test]
        public void EnvironmentReusesOneSharedPortalAndOneCarpetEmitter()
        {
            var environment=AssetDatabase.LoadAssetAtPath<GameObject>(EditorTools.CastleHubAuthoring.PrefabPath);
            Assert.That(environment,Is.Not.Null,"Build the hub before validating its references.");
            int portals=0;
            foreach(var transform in environment.GetComponentsInChildren<Transform>(true))
                if(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(transform.gameObject)=="Assets/Game/Prefabs/VFX/QuestPortalVFX.prefab" && PrefabUtility.IsAnyPrefabInstanceRoot(transform.gameObject))portals++;
            Assert.That(portals,Is.EqualTo(1));
            Assert.That(environment.GetComponentsInChildren<CarpetDustSurface>(true),Has.Length.EqualTo(1));
            Assert.That(environment.GetComponentsInChildren<ParticleSystem>(true),Has.Length.EqualTo(1));
        }

        [Test]
        public void DecorativeLanternHeapHasNoPhysicsBodyOrCamera()
        {
            var environment=AssetDatabase.LoadAssetAtPath<GameObject>(EditorTools.CastleHubAuthoring.PrefabPath);
            Assert.That(environment,Is.Not.Null);
            Assert.That(environment.GetComponentsInChildren<Rigidbody>(true),Is.Empty);
            Assert.That(environment.GetComponentsInChildren<Camera>(true),Is.Empty);
            Assert.That(environment.GetComponentsInChildren<Light>(true).Length,Is.LessThanOrEqualTo(16));
            foreach(var renderer in environment.GetComponentsInChildren<MeshRenderer>(true))
                Assert.That(renderer.GetComponent<MeshFilter>().sharedMesh,Is.Not.Null,renderer.name);
        }

        [Test]
        public void AuthoredMeshAndMaterialReferencesSurvivePrefabReload()
        {
            var environment=AssetDatabase.LoadAssetAtPath<GameObject>(EditorTools.CastleHubAuthoring.PrefabPath);
            Assert.That(environment,Is.Not.Null);
            foreach(var renderer in environment.GetComponentsInChildren<MeshRenderer>(true))
            {
                Assert.That(EditorUtility.IsPersistent(renderer.GetComponent<MeshFilter>().sharedMesh),Is.True,renderer.name);
                foreach(var material in renderer.sharedMaterials)
                {
                    Assert.That(material,Is.Not.Null,renderer.name);
                    Assert.That(ShaderUtil.ShaderHasError(material.shader),Is.False,material.name);
                }
            }
        }
    }
}
