using NUnit.Framework;
using System.Collections;
using DarkFantasy.Items;
using DarkFantasy.EventFocus;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
namespace DarkFantasy.EditorTests
{
    public sealed class ArtifactInputTests
    {
        [TestCase(false, true, false, true, true)]
        [TestCase(true, false, false, true, true)]
        [TestCase(true, true, true, true, true)]
        [TestCase(true, true, false, false, true)]
        [TestCase(true, true, false, true, false)]
        public void InspectionRemoteOwnerLocksAndPauseRejectUse(bool hands, bool owner, bool locked, bool cursor, bool running)
            => Assert.IsFalse(ArtifactInput.Allowed(hands, owner, locked, cursor, running));
        [Test] public void EligibleLocalPlayerCanUse()
            => Assert.IsTrue(ArtifactInput.Allowed(true, true, false, true, true));

        private GameObject player, item;
        private Keyboard keyboard;
        private Mouse mouse;
        private CursorLockMode oldCursor;
        private bool oldVisible;
        private float oldTimeScale;
        private ItemHands hands;
        private ArtifactInputFrameReceiver receiver;
        private Camera camera;
        private InputSettings.UpdateMode oldUpdateMode;
        private InputSettings.BackgroundBehavior oldBackground;

        private void SetUpFrameFixture()
        {
            var gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (!Application.isBatchMode && gameViewType != null) EditorWindow.GetWindow(gameViewType).Focus();
            oldUpdateMode = InputSystem.settings.updateMode;
            oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            oldCursor = Cursor.lockState; oldVisible = Cursor.visible; oldTimeScale = Time.timeScale;
            Time.timeScale = 1; Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            keyboard = InputSystem.AddDevice<Keyboard>(); keyboard.MakeCurrent();
            mouse = InputSystem.AddDevice<Mouse>(); mouse.MakeCurrent();
            player = new GameObject("Artifact input player"); player.SetActive(false);
            camera = new GameObject("Artifact input view").AddComponent<Camera>();
            camera.transform.SetParent(player.transform, false);
            var grip = new GameObject("Artifact input grip").transform; grip.SetParent(player.transform, false);
            hands = player.AddComponent<ItemHands>();
            var settings = new SerializedObject(hands);
            settings.FindProperty("rightSocket").objectReferenceValue = grip;
            settings.FindProperty("lens").objectReferenceValue = camera;
            settings.ApplyModifiedPropertiesWithoutUndo();
            player.AddComponent<ArtifactInputFrameEnvironment>();
            player.AddComponent<ArtifactInput>().SelfUseKey = Key.F;
            player.AddComponent<PlayerActionLocks>();
            player.SetActive(true);
            item = new GameObject("Artifact input held receiver");
            item.AddComponent<Rigidbody>().useGravity = false; item.AddComponent<BoxCollider>();
            var held = item.AddComponent<HeldItem>(); receiver = item.AddComponent<ArtifactInputFrameReceiver>();
            hands.ApplyNetworkHeldItem(held, true);
            Assert.That(hands.Held, Is.SameAs(held));
        }

        // These native cursor tests require a focused Game view: runTests without -batchmode.
        // Queue into the real input loop; never call ArtifactInput lifecycle methods or BeginUse.
        private IEnumerator FrameInput(bool primary = false, params Key[] keys)
        {
            var environment = player.GetComponent<ArtifactInputFrameEnvironment>();
            environment.Queue(keyboard, mouse, new KeyboardState(keys), new MouseState().WithButton(MouseButton.Left, primary));
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator RealFramesRoutePrimarySelfCarryAndActionLock()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            SetUpFrameFixture();
            yield return null;
            yield return FrameInput(true);
            Assert.That(receiver.Begins, Is.EqualTo(1), FrameDiagnostic());
            Assert.That(receiver.BeginCursor, Is.EqualTo(CursorLockMode.Locked));
            Assert.That(receiver.Mode, Is.EqualTo(ArtifactUseMode.Primary));
            Assert.That(receiver.Continues, Is.GreaterThan(0));
            yield return FrameInput();
            Assert.That(receiver.Ends, Is.EqualTo(1));
            yield return FrameInput(false, Key.F);
            Assert.That(receiver.Begins, Is.EqualTo(2));
            Assert.That(receiver.Mode, Is.EqualTo(ArtifactUseMode.Self));
            using (player.GetComponent<PlayerActionLocks>().Acquire())
            {
                yield return null; yield return null;
                Assert.That(receiver.Ends, Is.EqualTo(2), "An active use must cancel when player actions lock.");
                yield return FrameInput();
                yield return FrameInput(true);
                Assert.That(receiver.Begins, Is.EqualTo(2), "Locked input must not begin a use.");
            }
            yield return FrameInput();
            yield return FrameInput(true, Key.E);
            Assert.That(receiver.Begins, Is.EqualTo(2), "Carry takes priority over simultaneous LMB.");
            // Clear the mouse while E stays down, then press LMB on E's release edge.
            yield return FrameInput(false, Key.E);
            yield return FrameInput(true);
            Assert.That(receiver.Begins, Is.EqualTo(2), "Carry release must also suppress artifact use.");
        }

        [UnityTest]
        public IEnumerator PrimaryAimUsesTheCurrentLateUpdatedView()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            SetUpFrameFixture();
            // The actual head camera updates at order150; this fixture makes that phase visible.
            camera.gameObject.AddComponent<ArtifactInputLateCamera>();
            yield return null;
            yield return FrameInput(true);
            Assert.That(receiver.Begins, Is.EqualTo(1), FrameDiagnostic());
            Assert.That(Vector3.Angle(camera.transform.forward, Vector3.right), Is.LessThan(.01f));
            Assert.That(Vector3.Angle(receiver.BeginAim.direction, camera.transform.forward), Is.LessThan(.01f),
                "A same-frame click must use the view rendered after the head-camera update.");
        }

        private string FrameDiagnostic()
        {
            var e = player.GetComponent<ArtifactInputFrameEnvironment>();
            var input = player.GetComponent<ArtifactInput>();
            var boundHands = typeof(ArtifactInput).GetField("hands", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(input);
            return $"updates={e.Updates} captured={e.Captured} pressed={e.Presses} mouseCurrent={Mouse.current == mouse} mouseHeld={mouse.leftButton.isPressed} keyCurrent={Keyboard.current == keyboard} cursorNow={Cursor.lockState} hands={hands.isActiveAndEnabled} bound={boundHands != null} held={hands.Held} pending={hands.ArtifactCarryInputPending} camera={hands.OwnerViewCamera} input={input.isActiveAndEnabled} time={Time.timeScale}";
        }

        [UnityTearDown]
        public IEnumerator CleanUpFrames()
        {
            if (player)
            {
                InputSystem.settings.updateMode = oldUpdateMode;
                InputSystem.settings.backgroundBehavior = oldBackground;
                Object.DestroyImmediate(player);
            }
            if (item) Object.DestroyImmediate(item);
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            keyboard = null; mouse = null;
            if (Application.isPlaying)
            {
                Cursor.lockState = oldCursor; Cursor.visible = oldVisible; Time.timeScale = oldTimeScale;
                yield return new ExitPlayMode();
            }
        }
    }
    public sealed class ArtifactInputFrameReceiver : MonoBehaviour, IArtifactInputReceiver
    {
        public int Begins, Continues, Ends;
        public ArtifactUseMode Mode;
        [System.NonSerialized] public Ray BeginAim;
        public CursorLockMode BeginCursor;
        public string Status => "input fixture";
        public void BeginUse(ArtifactUseMode mode, Ray aim) { Begins++; Mode = mode; BeginAim = aim; BeginCursor = Cursor.lockState; }
        public void ContinueUse(Ray aim) { Continues++; }
        public void EndUse() { Ends++; }
    }

    // Keep normal gameplay capture stable as the graphical test harness changes focus.
    // This still uses the native cursor and never bypasses ArtifactInput.CanUse.
    [DefaultExecutionOrder(-10000)]
    public sealed class ArtifactInputFrameEnvironment : MonoBehaviour
    {
        public int Updates, Captured, Presses;
        private Keyboard keyboard;
        private Mouse mouse;
        private KeyboardState keyState;
        private MouseState mouseState;
        private bool pending;
        private void OnEnable() => InputSystem.onBeforeUpdate += SendInput;
        private void OnDisable() => InputSystem.onBeforeUpdate -= SendInput;
        public void Queue(Keyboard keys, Mouse pointer, KeyboardState keysState, MouseState pointerState)
        { keyboard = keys; mouse = pointer; keyState = keysState; mouseState = pointerState; pending = true; }
        private void SendInput()
        {
            if (!pending || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            InputSystem.QueueStateEvent(keyboard, keyState);
            InputSystem.QueueStateEvent(mouse, mouseState);
            pending = false;
        }
        private void Update()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Updates++;
            if (Cursor.lockState == CursorLockMode.Locked) Captured++;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) Presses++;
        }
    }

    [DefaultExecutionOrder(150)]
    public sealed class ArtifactInputLateCamera : MonoBehaviour
    {
        private void LateUpdate()
        {
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                transform.rotation = Quaternion.LookRotation(Vector3.right);
        }
    }
}
