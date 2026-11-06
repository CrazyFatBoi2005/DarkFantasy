using NUnit.Framework;
using UHPA.Transitions;
using UnityEngine;
namespace UHPA.Playground.Tests
{
    public sealed class StableViewTests
    {
        [Test]
        public void RecordingDoesNotBlankTheLiveCameraViews()
        {
            var host = new GameObject("Capture");
            var first = new GameObject("First").AddComponent<Camera>();
            var observer = new GameObject("Observer").AddComponent<Camera>();
            try
            {
                var capture = host.AddComponent<LabDualViewCapture>();
                capture.Begin(first, observer, "output/uhpa/captures/live-camera-test");
                Assert.That(first.enabled, Is.True);
                Assert.That(observer.enabled, Is.True);
                Assert.That(first.targetTexture, Is.Null);
            }
            finally { Object.DestroyImmediate(host); Object.DestroyImmediate(first.gameObject); Object.DestroyImmediate(observer.gameObject); }
        }
        [Test]
        public void IdleViewDoesNotFollowHeadOscillation()
        {
            var host = new GameObject("View");
            var head = new GameObject("Unrelated visual head");
            try
            {
                var anchor = host.AddComponent<LabStableViewAnchor>();
                var input = new LabBodyViewState(Vector3.zero, Quaternion.identity, TransitionMode.Normal, 2);
                var first = anchor.Evaluate(input, .02f);
                for (int i = 0; i < 100; i++)
                {
                    head.transform.localRotation = Quaternion.Euler(i * 31, 0, 0);
                    Assert.That(anchor.Evaluate(input, .02f).position, Is.EqualTo(first.position));
                }
            }
            finally { Object.DestroyImmediate(host); Object.DestroyImmediate(head); }
        }
        [Test]
        public void CrawlViewHeightFollowsBodyMode()
        {
            var host = new GameObject("View");
            try
            {
                var anchor = host.AddComponent<LabStableViewAnchor>();
                float standing = anchor.Evaluate(new LabBodyViewState(Vector3.zero, Quaternion.identity, TransitionMode.Normal, 2), .02f).position.y;
                Pose low = default;
                for (int i = 0; i < 100; i++)
                    low = anchor.Evaluate(new LabBodyViewState(Vector3.zero, Quaternion.identity, TransitionMode.Crawling, 2), .02f);
                Assert.That(low.position.y, Is.LessThan(standing - .5f));
            }
            finally { Object.DestroyImmediate(host); }
        }
        [Test]
        public void ViewTransitionDoesNotSnapOnRootHandoff()
        {
            var host = new GameObject("View");
            try
            {
                var anchor = host.AddComponent<LabStableViewAnchor>();
                var first = anchor.Evaluate(new LabBodyViewState(Vector3.zero, Quaternion.identity, TransitionMode.Normal, 2), .02f);
                var next = anchor.Evaluate(new LabBodyViewState(Vector3.up * 5, Quaternion.identity, TransitionMode.Crawling, 2), .02f);
                Assert.That(Vector3.Distance(first.position, next.position), Is.LessThanOrEqualTo(.0481f));
            }
            finally { Object.DestroyImmediate(host); }
        }
        [Test]
        public void InterruptedCaptureRestoresCameraAndInput()
        {
            var host = new GameObject("Capture");
            var a = new GameObject("First camera").AddComponent<Camera>();
            var b = new GameObject("Third camera").AddComponent<Camera>();
            var original = new RenderTexture(8, 8, 0);
            a.targetTexture = original;
            var cursor = Cursor.lockState;
            try
            {
                var capture = host.AddComponent<LabDualViewCapture>();
                capture.Begin(a, b, "output/uhpa/captures/interruption-test");
                capture.enabled = false;
                Assert.That(a.targetTexture, Is.SameAs(original));
                Assert.That(a.enabled, Is.True);
                Assert.That(Cursor.lockState, Is.EqualTo(cursor));
            }
            finally { Object.DestroyImmediate(host); Object.DestroyImmediate(a.gameObject); Object.DestroyImmediate(b.gameObject); Object.DestroyImmediate(original); }
        }
    }
}
