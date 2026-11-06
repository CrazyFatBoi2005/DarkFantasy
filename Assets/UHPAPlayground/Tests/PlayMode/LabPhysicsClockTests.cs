using NUnit.Framework;
using UnityEngine;
namespace UHPA.Playground.Tests
{
    public sealed class LabPhysicsClockTests
    {
        [Test]
        public void NestedClockLeasesRestoreTheOriginalStep()
        {
            float before = Time.fixedDeltaTime;
            using (LabPhysicsClock.Acquire(.0025f))
            {
                Assert.That(Time.fixedDeltaTime, Is.EqualTo(Mathf.Min(before, .0025f)).Within(1e-7f));
                using (LabPhysicsClock.Acquire(.001f))
                    Assert.That(Time.fixedDeltaTime, Is.EqualTo(Mathf.Min(before, .001f)).Within(1e-7f));
                Assert.That(Time.fixedDeltaTime, Is.EqualTo(Mathf.Min(before, .0025f)).Within(1e-7f));
            }
            Assert.That(Time.fixedDeltaTime, Is.EqualTo(before));
        }
        [Test]
        public void ReacquireAfterExternalChangeRestoresTheExternalBaseline()
        {
            float before = Time.fixedDeltaTime;
            try
            {
                using (LabPhysicsClock.Acquire(.0025f))
                {
                    Time.fixedDeltaTime = .007f;
                    using (LabPhysicsClock.Acquire(.001f))
                    {
                    }
                }
                Assert.That(Time.fixedDeltaTime, Is.EqualTo(.007f).Within(1e-7f));
            }
            finally { Time.fixedDeltaTime = before; }
        }
        [Test]
        public void ExternalClockChangeIsNotOverwrittenOnDispose()
        {
            float before = Time.fixedDeltaTime;
            try
            {
                using (LabPhysicsClock.Acquire())
                    Time.fixedDeltaTime = .007f;
                Assert.That(Time.fixedDeltaTime, Is.EqualTo(.007f).Within(1e-7f));
            }
            finally { Time.fixedDeltaTime = before; }
        }
    }
}
