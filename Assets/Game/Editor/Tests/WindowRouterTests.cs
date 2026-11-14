using System;
using System.Collections.Generic;
using System.Reflection;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class RouterWindowProbe : MonoBehaviour, IUiWindow
    {
        public bool Focused;
        public int BackCount;
        public void SetWindowFocus(bool focused) => Focused = focused;
        public void HandleBack() { BackCount++; CloseWindow(); }
        public void CloseWindow() => WindowRouter.Close(this);
    }

    public sealed class WindowRouterTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();
        private CursorLockMode oldLock;
        private bool oldVisible;
        [SetUp] public void SetUp()
        {
            oldLock = Cursor.lockState; oldVisible = Cursor.visible;
            Reset();
        }
        [TearDown] public void TearDown()
        {
            for (int i = objects.Count - 1; i >= 0; i--) if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
            Reset();
            Cursor.lockState = oldLock; Cursor.visible = oldVisible;
        }
        private static void Reset()
        {
            foreach (var router in Resources.FindObjectsOfTypeAll<WindowRouter>()) Object.DestroyImmediate(router.gameObject);
            typeof(GameplayInputGate).GetMethod("ResetStatics", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            typeof(WindowRouter).GetMethod("ResetStatics", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
        }
        private RouterWindowProbe Window(string name)
        {
            var root = new GameObject(name); objects.Add(root);
            return root.AddComponent<RouterWindowProbe>();
        }

        [Test] public void ABackPressClosesOnlyOneWindowAndDoesNotReachGameplay()
        {
            var first = Window("Equipment"); var second = Window("Menu");
            WindowRouter.Open(first, first); WindowRouter.Open(second, second);
            Assert.That(WindowRouter.RouteBack(), Is.True);
            Assert.That(second.BackCount, Is.EqualTo(1));
            Assert.That(first.BackCount, Is.Zero);
            Assert.That(WindowRouter.IsTop(first), Is.True);
            Assert.That(WindowRouter.RouteBack(), Is.False);
            Assert.That(GameplayInputGate.IsBlocked, Is.True);
        }

        [Test] public void RepeatedRegistrationDoesNotStealFocusFromAnotherWindow()
        {
            var first = Window("Equipment"); var second = Window("Menu");
            WindowRouter.Open(first, first); WindowRouter.Open(second, second);
            WindowRouter.Open(first, first);
            Assert.That(WindowRouter.IsTop(second), Is.True);
            Assert.That(first.Focused, Is.False);
        }

        [Test] public void ClosingUiPreservesIndependentInputLocks()
        {
            var first = Window("Equipment");
            using (var otherSystem = GameplayInputGate.Acquire())
            {
                WindowRouter.Open(first, first); first.CloseWindow();
                Assert.That(WindowRouter.HasOpenWindows, Is.False);
                Assert.That(GameplayInputGate.HasLocks, Is.True);
            }
            Assert.That(GameplayInputGate.HasLocks, Is.False);
        }

        [Test] public void LeasesAreIndependentAndDisposalIsIdempotent()
        {
            var first = GameplayInputGate.Acquire(); var second = GameplayInputGate.Acquire();
            first.Dispose(); first.Dispose();
            Assert.That(GameplayInputGate.HasLocks, Is.True);
            second.Dispose();
            Assert.That(GameplayInputGate.HasLocks, Is.False);
        }

        [Test] public void DisabledOwnersReleaseTheirWindowsOnTheNextRouterUpdate()
        {
            var first = Window("Equipment");
            WindowRouter.Open(first, first); first.enabled = false;
            var router = Resources.FindObjectsOfTypeAll<WindowRouter>()[0];
            typeof(WindowRouter).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(router, null);
            Assert.That(WindowRouter.HasOpenWindows, Is.False);
            Assert.That(GameplayInputGate.HasLocks, Is.False);
        }

        [Test] public void GlobalUiLocksDoNotBlockActorsWithoutALocalView()
        {
            var actor = Window("NPC"); var player = Window("Local view");
            player.gameObject.AddComponent<Camera>();
            using (var lease = GameplayInputGate.Acquire())
            {
                Assert.That(GameplayInputGate.Blocks(player), Is.True);
                Assert.That(GameplayInputGate.Blocks(actor), Is.False);
            }
        }
    }
}
