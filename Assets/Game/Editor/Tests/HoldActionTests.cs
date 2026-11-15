using DarkFantasy.FranksConveyor;
using DarkFantasy.UI;
using DarkFantasy.Skeleton;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class HoldActionTests
    {
        [Test]
        public void PreviewIsEmptyAndBlockedPreviewStaysVisible()
        {
            var ui = new HoldActionPresentation();
            ui.Tick(new HoldActionState(1, 100, false), .016f, .18f);
            Assert.IsTrue(ui.State.Visible);
            Assert.IsFalse(ui.State.Ready);
            Assert.AreEqual(0f, ui.State.Progress);
            ui.Tick(new HoldActionState(1, 100, true), .016f, .18f);
            Assert.IsTrue(ui.State.Ready);
            Assert.AreEqual(0f, ui.State.Progress);
        }

        [Test]
        public void ProgressComesFromActionAndReleaseClearsIt()
        {
            var ui = new HoldActionPresentation();
            ui.Tick(new HoldActionState(1, 100, true, true, .43f), 3f, .18f);
            Assert.AreEqual(.43f, ui.State.Progress);
            ui.Tick(new HoldActionState(1, 100, true, false, .43f), .016f, .18f);
            Assert.IsTrue(ui.State.Visible);
            Assert.AreEqual(0f, ui.State.Progress);
            ui.Tick(default, .016f, .18f);
            Assert.IsFalse(ui.State.Visible);
        }

        [Test]
        public void ConfirmationShowsFullRingThenHidesWithoutRetriggering()
        {
            var ui = new HoldActionPresentation();
            var success = new HoldActionState(1, 10, true, false, 1f, true);
            ui.Tick(success, .016f, .18f);
            Assert.AreEqual(1f, ui.State.Progress);
            ui.Tick(success, .1f, .18f);
            Assert.IsTrue(ui.State.Visible);
            ui.Tick(success, .1f, .18f);
            Assert.IsFalse(ui.State.Visible);
        }

        [Test]
        public void HeldAbilityWinsOverLookTargetAndInactiveSourcesDoNotMaskIt()
        {
            var target = new HoldActionState(1, 10, true);
            var skull = new HoldActionState(2, 100, false);
            Assert.AreEqual(2, HoldActionPresentation.Prefer(target, skull).Id);
            Assert.AreEqual(2, HoldActionPresentation.Prefer(skull, target).Id);
            Assert.AreEqual(2, HoldActionPresentation.Prefer(skull, default).Id);
            var activeTarget = new HoldActionState(1, 10, true, true, .5f);
            Assert.AreEqual(1, HoldActionPresentation.Prefer(skull, activeTarget).Id);
            Assert.AreEqual(1, HoldActionPresentation.Prefer(activeTarget, skull).Id);
        }

        [TestCase(FarmAction.Feed, true)]
        [TestCase(FarmAction.Pump, true)]
        [TestCase(FarmAction.Brush, true)]
        [TestCase(FarmAction.Key, false)]
        [TestCase(FarmAction.Inspect, false)]
        [TestCase(FarmAction.LiftToggle, false)]
        public void OnlyExistingLongInteractionsAdvertiseHold(FarmAction action, bool expected) =>
            Assert.AreEqual(expected, ConveyorPlayerInteraction.RequiresHold(action));

        [Test]
        public void InvalidProgressCannotReachTheGraphic()
        {
            Assert.AreEqual(0f, new HoldActionState(1, 1, true, true, float.NaN).Progress);
            Assert.AreEqual(0f, new HoldActionState(1, 1, true, true, -1f).Progress);
            Assert.AreEqual(1f, new HoldActionState(1, 1, true, true, 2f).Progress);
        }

        [Test]
        public void SkullPullStaysInHandThenReachesDockBeforeCompletion()
        {
            Assert.AreEqual(0f, SkeletonPartView.ResolveRevivePull(0f));
            Assert.AreEqual(0f, SkeletonPartView.ResolveRevivePull(.76f));
            Assert.That(SkeletonPartView.ResolveRevivePull(.875f), Is.EqualTo(.5f).Within(.001f));
            Assert.AreEqual(1f, SkeletonPartView.ResolveRevivePull(.99f));
            Assert.AreEqual(1f, SkeletonPartView.ResolveRevivePull(1f));
        }
        [Test]
        public void PresentationRayKeepsHeadHeightAndPhysicalReach()
        {
            var origin = new Vector3(.1f, .3f, 0f);
            var direction = new Vector3(.4f, 0f, 1f);
            Assert.IsTrue(SkeletonRevivePose.TryResolvePresentationTarget(Vector3.zero, .6f,
                origin, direction, out var target));
            Assert.That(target.magnitude, Is.EqualTo(.6f).Within(.00001f));
            Assert.That(target.y, Is.EqualTo(origin.y).Within(.00001f));
            Assert.That(Vector3.Cross(target - origin, direction).magnitude, Is.LessThan(.00001f));
        }

        [Test]
        public void UnreachablePresentationRayRetainsAnatomicalFallback()
        {
            Assert.IsFalse(SkeletonRevivePose.TryResolvePresentationTarget(Vector3.zero, .6f,
                Vector3.up, Vector3.forward, out _));
        }

        [Test]
        public void PresentationRayCannotPullTheHandBehindItsOrigin()
        {
            Assert.IsFalse(SkeletonRevivePose.TryResolvePresentationTarget(Vector3.zero, .6f,
                Vector3.forward, Vector3.forward, out _));
            Assert.IsFalse(SkeletonRevivePose.TryResolvePresentationTarget(Vector3.zero, .6f,
                Vector3.zero, Vector3.zero, out _));
        }
    }
}
