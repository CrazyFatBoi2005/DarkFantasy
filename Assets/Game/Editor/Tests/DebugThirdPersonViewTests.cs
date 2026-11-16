using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class DebugThirdPersonViewTests
    {
        [Test]
        public void F4CyclesThroughEveryViewAndBackToFirstPerson()
        {
            var view = DebugThirdPersonView.View.FirstPerson;
            view = DebugThirdPersonView.Next(view);
            Assert.That(view, Is.EqualTo(DebugThirdPersonView.View.Behind));
            view = DebugThirdPersonView.Next(view);
            Assert.That(view, Is.EqualTo(DebugThirdPersonView.View.Side));
            view = DebugThirdPersonView.Next(view);
            Assert.That(view, Is.EqualTo(DebugThirdPersonView.View.Front));
            Assert.That(DebugThirdPersonView.Next(view), Is.EqualTo(DebugThirdPersonView.View.FirstPerson));
        }

        [TestCase(DebugThirdPersonView.View.Behind, 0f, 0f, -1f)]
        [TestCase(DebugThirdPersonView.View.Side, -1f, 0f, 0f)]
        [TestCase(DebugThirdPersonView.View.Front, 0f, 0f, 1f)]
        public void LensSitsAtTheChosenSideAndLooksAtTheBody(DebugThirdPersonView.View view, float x, float y, float z)
        {
            var focus = new Vector3(3f, 1f, -2f);
            DebugThirdPersonView.Pose(focus, Quaternion.identity, view, 2.5f, out Vector3 position, out Quaternion rotation);

            Assert.That(Vector3.Distance(position, focus + new Vector3(x, y, z) * 2.5f), Is.LessThan(1e-4f));
            // Vector3.Angle loses precision near zero (acos), so compare the directions themselves.
            Assert.That(Vector3.Distance(rotation * Vector3.forward, (focus - position).normalized), Is.LessThan(1e-4f));
        }

        [Test]
        public void LookingDownRaisesTheLensButNeverPutsItUnderTheFloorSide()
        {
            Vector3 focus = Vector3.up;
            DebugThirdPersonView.Pose(focus, Quaternion.Euler(80f, 0f, 0f), DebugThirdPersonView.View.Behind, 2f,
                out Vector3 down, out _);
            DebugThirdPersonView.Pose(focus, Quaternion.Euler(-80f, 0f, 0f), DebugThirdPersonView.View.Behind, 2f,
                out Vector3 up, out _);

            Assert.That(down.y, Is.GreaterThan(focus.y + 1f), "looking down lifts the lens above the body");
            Assert.That(up.y, Is.GreaterThan(focus.y - .5f), "looking up does not sink the lens deep below the body");
        }
    }
}
