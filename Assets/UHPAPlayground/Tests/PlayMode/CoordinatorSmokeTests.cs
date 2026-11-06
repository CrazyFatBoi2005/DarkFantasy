#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UHPA.Body;
using UHPA.Transitions;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class CoordinatorSmokeTests
    {
        [UnityTest]
        public IEnumerator GloomSproutCanFallRecoverAndCrawlWithOneLeg()
        {
            var matrix = UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            Assert.That(matrix, Is.Not.Null, "Build isolated lab fixtures first.");
            var fixture = matrix.Fixtures[0];
            var floor = new GameObject("Owned smoke floor");
            floor.transform.position = new Vector3(50, -.5f, 0);
            floor.AddComponent<BoxCollider>().size = new Vector3(20, 1, 20);
            var actor = Object.Instantiate(fixture.Prefab, new Vector3(50, .02f, 0), Quaternion.identity);
            try
            {
                var coordinator = actor.AddComponent<LabBodyCoordinator>();
                coordinator.Initialize(actor.transform.Find("Visual"), fixture.Profile, new BodyState(LimbAvailability.All, HandMask.None, 0));
                coordinator.DesiredVelocity = Vector3.forward * .1f;
                yield return new WaitForFixedUpdate();
                coordinator.Damage(new DamageEvent(1, 1, LimbAvailability.LeftLeg));
                for (int i = 0; i < Mathf.CeilToInt(6 / Time.fixedDeltaTime) && coordinator.Mode != TransitionMode.Crawling; i++)
                {
                    yield return new WaitForFixedUpdate();
                    Assert.That(coordinator.ActiveWriterCount, Is.EqualTo(1));
                }
                Assert.That(coordinator.Mode, Is.EqualTo(TransitionMode.Crawling), coordinator.LastFailure);
                var start = actor.transform.position;
                coordinator.DesiredVelocity = Vector3.forward * coordinator.Rig.Height * .15f;
                for (int i = 0; i < Mathf.CeilToInt(7.2f / Time.fixedDeltaTime); i++)
                {
                    yield return new WaitForFixedUpdate();
                    Assert.That(coordinator.ActiveWriterCount, Is.EqualTo(1));
                    Assert.That(coordinator.Owner, Is.EqualTo(LabRootOwner.Controller), coordinator.LastFailure);
                }
                Assert.That(Vector3.Distance(actor.transform.position, start), Is.GreaterThanOrEqualTo(coordinator.Rig.Height));
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(floor); }
        }
    }
}

#endif
