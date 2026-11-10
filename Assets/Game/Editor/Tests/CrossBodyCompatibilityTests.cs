using System.Reflection;
using DarkFantasy.Skeleton;
using NUnit.Framework;
using UnityEngine;
namespace DarkFantasy.EditorTests
{
    public sealed class CrossBodyCompatibilityTests
    {
        [Test] public void RouteValidationIsOptInAndUnassembledCrossBodyRefusesActions()
        {
            var actor=new GameObject("Cross body actor");var coordinator=new GameObject("Cross body coordinator");
            actor.SetActive(false);coordinator.SetActive(false);
            try
            {
                Assert.That(SkeletonControlRouter.ValidateRequest(actor.transform,default),Is.True);
                var body=actor.AddComponent<SkeletonBody>();
                Assert.That(SkeletonControlRouter.ValidateRequest(body,default),Is.True);
                var world=coordinator.AddComponent<SkeletonWorld>();var router=coordinator.AddComponent<SkeletonControlRouter>();
                typeof(SkeletonWorld).GetField("<Controls>k__BackingField",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(world,router);
                typeof(SkeletonControlRouter).GetField("world",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(router,world);
                body.Bind(world);
                // Activate only the routing object; no model/physics fixture or implicit lab registration.
                router.enabled=false;
                Assert.That(SkeletonControlRouter.ValidateRequest(body,default),Is.True);
                coordinator.SetActive(true);router.enabled=true;
                Assert.That(SkeletonControlRouter.ValidateRequest(body,default),Is.False);
                router.enabled=false;
                Assert.That(SkeletonControlRouter.ValidateRequest(body,default),Is.True);
            }
            finally { Object.DestroyImmediate(actor);Object.DestroyImmediate(coordinator); }
        }
    }
}
