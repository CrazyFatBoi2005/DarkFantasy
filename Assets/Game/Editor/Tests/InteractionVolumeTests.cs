using System.Collections;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Interaction;
using DarkFantasy.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public sealed class InteractionVolumeTests
    {
        private static bool IsItem(Collider collider) => collider.GetComponentInParent<HeldItem>();

        [Test]
        public void AimAndSolidUseIndependentShapesAndWallsStillBlock()
        {
            var item = new GameObject("Item");
            var wall = new GameObject("Wall");
            try
            {
                var solid = item.AddComponent<BoxCollider>();
                var owner = item.AddComponent<HeldItem>();
                item.transform.position = new Vector3(9300f, 9300f, 9302f);
                var volume = InteractionVolume.Ensure(owner, solid);
                volume.Shape.size = new Vector3(2, 1, 1);
                var edge = new Ray(new Vector3(9300.8f, 9300f, 9300f), Vector3.forward);
                Physics.SyncTransforms();

                Assert.That(Physics.Raycast(edge, 3f, ~0, QueryTriggerInteraction.Ignore), Is.False);
                Assert.That(Physics.Raycast(edge, 3f), Is.False, "Ordinary queries must not hit the interaction volume.");
                Assert.That(InteractionAim.TryHit(edge, 3f, null, IsItem, out var hit), Is.True);
                Assert.That(hit.collider, Is.SameAs(volume.Shape));
                Assert.That(InteractionAim.PhysicalSurface(hit.collider), Is.SameAs(solid));

                var blocker = wall.AddComponent<BoxCollider>();
                wall.transform.position = new Vector3(9300f, 9300f, 9301f);
                blocker.size = new Vector3(2f, 2f, .2f);
                Physics.SyncTransforms();
                Assert.That(InteractionAim.TryHit(edge, 3f, null, IsItem, out _), Is.False, "A solid wall blocks the volume.");
            }
            finally
            {
                Object.DestroyImmediate(item);
                Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void NarrowAuthoredVolumeDoesNotFallBackToTheSolid()
        {
            var item = new GameObject("Item");
            try
            {
                item.transform.position = new Vector3(9310f, 9310f, 9312f);
                var solid = item.AddComponent<BoxCollider>();
                var owner = item.AddComponent<HeldItem>();
                InteractionVolume.Ensure(owner, solid).Shape.size = Vector3.one * .2f;
                var ray = new Ray(new Vector3(9310.4f, 9310f, 9310f), Vector3.forward);
                Physics.SyncTransforms();
                Assert.That(Physics.Raycast(ray, 3f, ~0, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(InteractionAim.TryHit(ray, 3f, null, IsItem, out _), Is.False);
            }
            finally { Object.DestroyImmediate(item); }
        }

        [Test]
        public void FarmLanternPrefabHasEditableAimColliderBesideUnchangedSolidCollider()
        {
            var lantern = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/FarmSheepIntake/FarmNetworkLantern.prefab");
            var body = lantern.GetComponent<BoxCollider>();
            var volume = lantern.GetComponentInChildren<InteractionVolume>(true);
            Assert.That(volume, Is.Not.Null);
            Assert.That(volume.PhysicalCollider, Is.SameAs(body));
            Assert.That(volume.Shape.isTrigger, Is.True);
            Assert.That(body.isTrigger, Is.False);
            Assert.That(body.size.y, Is.EqualTo(.35f).Within(.001f));
            Assert.That(volume.Shape.size.x, Is.GreaterThan(body.size.x + .2f));
            Assert.That(volume.Shape.size.y, Is.GreaterThan(body.size.y + .15f));
        }

        [Test]
        public void FarmLanternCanBePickedUpOutsideItsPhysicalBody()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/FarmSheepIntake/FarmNetworkLantern.prefab");
            var lantern = (GameObject)PrefabUtility.InstantiatePrefab(source);
            var player = new GameObject("Pickup player");
            try
            {
                var origin = new Vector3(9350f, 9350f, 9350f);
                lantern.transform.SetPositionAndRotation(origin + Vector3.forward * 1.35f, Quaternion.identity);
                var eye = new GameObject("Eye").AddComponent<Camera>();
                eye.transform.SetParent(player.transform);
                eye.transform.SetPositionAndRotation(origin + Vector3.right * .18f + Vector3.up * .24f, Quaternion.identity);
                var socket = new GameObject("Socket").transform;
                socket.SetParent(player.transform);
                var hands = player.AddComponent<ItemHands>();
                var data = new SerializedObject(hands);
                data.FindProperty("rightSocket").objectReferenceValue = socket;
                data.FindProperty("lens").objectReferenceValue = eye;
                data.FindProperty("reachSeconds").floatValue = 0f;
                data.ApplyModifiedPropertiesWithoutUndo();
                var body = lantern.GetComponent<BoxCollider>();
                var ray = new Ray(eye.transform.position, eye.transform.forward);
                Physics.SyncTransforms();

                Assert.That(body.Raycast(ray, out _, 2f), Is.False);
                Assert.That(hands.GetPickupTarget(), Is.SameAs(lantern.GetComponent<HeldItem>()));
                Assert.That(hands.TryTake(), Is.True);
                Assert.That(hands.Held, Is.SameAs(lantern.GetComponent<HeldItem>()));
                Assert.That(lantern.GetComponentInChildren<InteractionVolume>().Shape.enabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(lantern);
                Object.DestroyImmediate(player);
            }
        }

        [UnityTest]
        public IEnumerator FarmLanternOutlinesAtTheEdgeOfItsAimVolume()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("The lantern outline check needs graphics.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return null;
            var oldSimulation = DarkFantasy.UI.GameplayCursor.SimulateLocked;
            try
            {
                DarkFantasy.UI.GameplayCursor.SimulateLocked = true;
                var shelf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shelf.transform.position = new Vector3(0f, 1.27f, 1.04f);
                shelf.transform.localScale = new Vector3(.95f, .08f, .54f);
                var light = new GameObject("Lamp test key").AddComponent<Light>();
                light.type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(38f, -34f, 0f);
                light.intensity = 1.4f;
                var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/FarmSheepIntake/FarmNetworkLantern.prefab");
                var lantern = (GameObject)PrefabUtility.InstantiatePrefab(source);
                lantern.transform.SetPositionAndRotation(new Vector3(0f, 1.32f, 1.08f), Quaternion.identity);
                lantern.GetComponent<Rigidbody>().isKinematic = true;
                var volume = lantern.GetComponentInChildren<InteractionVolume>();
                var item = lantern.GetComponent<HeldItem>();

                var player = new GameObject("Lantern aim fixture");
                player.SetActive(false);
                var eye = new GameObject("Eye").AddComponent<Camera>();
                eye.transform.SetParent(player.transform, false);
                eye.transform.localPosition = new Vector3(.173f, 1.54f, 0f);
                eye.fieldOfView = 42f;
                eye.clearFlags = CameraClearFlags.SolidColor;
                eye.backgroundColor = new Color(.075f, .09f, .115f);
                var socket = new GameObject("Hand socket").transform;
                socket.SetParent(player.transform, false);
                var hands = player.AddComponent<ItemHands>();
                var data = new SerializedObject(hands);
                data.FindProperty("lens").objectReferenceValue = eye;
                data.FindProperty("rightSocket").objectReferenceValue = socket;
                data.FindProperty("reachSeconds").floatValue = 0f;
                data.ApplyModifiedPropertiesWithoutUndo();
                var highlight = player.AddComponent<ConveyorAimHighlight>();
                player.SetActive(true);

                var ray = new Ray(eye.transform.position, eye.transform.forward);
                volume.Shape.enabled = false;
                Physics.SyncTransforms();
                yield return null;
                yield return null;
                Assert.That(volume.PhysicalCollider.Raycast(ray, out _, 2f), Is.False);
                Assert.That(hands.GetPickupTarget(), Is.Null);
                Assert.That(highlight.HighlightedTarget, Is.Null);
                CaptureControlFrame("lantern-physical-only");
                yield return null;

                volume.Shape.enabled = true;
                Physics.SyncTransforms();
                yield return null;
                yield return null;
                Assert.That(hands.GetPickupTarget(), Is.SameAs(item));
                Assert.That(highlight.HighlightedTarget, Is.SameAs(item));
                float renderDeadline = Time.realtimeSinceStartup + 4f;
                while (highlight.RenderedFrames == 0 && Time.realtimeSinceStartup < renderDeadline) yield return null;
                Assert.That(highlight.RenderedFrames, Is.GreaterThan(0), "The production outline renders when the lantern is selected.");
                CaptureControlFrame("lantern-aim-volume");
                yield return null;
                Assert.That(hands.TryTake(), Is.True);
                Assert.That(hands.Held, Is.SameAs(item));
            }
            finally { DarkFantasy.UI.GameplayCursor.SimulateLocked = oldSimulation; }
            yield return new ExitPlayMode();
            if (setup.Length > 0 && !string.IsNullOrEmpty(setup[0].path)) EditorSceneManager.RestoreSceneManagerSetup(setup);
        }

        [UnityTest]
        public IEnumerator RealKeysKeepHeldItemOnEAndPlaceOrThrowOnQ()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return null;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            var oldUpdates = InputSystem.settings.updateMode;
            var oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldSimulation = DarkFantasy.UI.GameplayCursor.SimulateLocked;
            var oldRate = Time.captureFramerate;
            Keyboard keyboard = null;
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                DarkFantasy.UI.GameplayCursor.SimulateLocked = true;
                Time.captureFramerate = 60;
                keyboard = InputSystem.AddDevice<Keyboard>("Q release test keyboard");
                keyboard.MakeCurrent();

                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.transform.position = new Vector3(0, -.1f, 1f);
                floor.transform.localScale = new Vector3(7, .2f, 7);
                var light = new GameObject("Test light").AddComponent<Light>();
                light.type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(42, -35, 0);
                light.intensity = 1.35f;
                var colors = new MaterialPropertyBlock();
                colors.SetColor("_BaseColor", new Color(.23f, .27f, .33f));
                floor.GetComponent<MeshRenderer>().SetPropertyBlock(colors);
                var player = new GameObject("Q release fixture");
                player.SetActive(false);
                var eye = new GameObject("Eye").AddComponent<Camera>();
                eye.transform.SetParent(player.transform, false);
                eye.transform.localPosition = Vector3.up * 1.2f;
                eye.transform.localRotation = Quaternion.Euler(55f, 0, 0);
                var socket = new GameObject("Grip").transform;
                socket.SetParent(player.transform, false);
                socket.localPosition = new Vector3(.36f, .93f, .32f);
                var hands = player.AddComponent<ItemHands>();
                var serialized = new SerializedObject(hands);
                serialized.FindProperty("rightSocket").objectReferenceValue = socket;
                serialized.FindProperty("lens").objectReferenceValue = eye;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                player.SetActive(true);
                var stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stone.transform.localScale = Vector3.one * .18f;
                colors.SetColor("_BaseColor", new Color(.93f, .48f, .16f));
                stone.GetComponent<MeshRenderer>().SetPropertyBlock(colors);
                var body = stone.AddComponent<Rigidbody>();
                body.useGravity = false;
                var item = stone.AddComponent<HeldItem>();
                hands.ApplyNetworkHeldItem(item, true);
                Physics.SyncTransforms();
                yield return null;

                IEnumerator Tap(Key key)
                {
                    yield return SendKeyState(keyboard, new KeyboardState(key));
                    yield return SendKeyState(keyboard, new KeyboardState());
                }

                var placementPress = DarkFantasy.UI.ControlBindings.KeyFor(DarkFantasy.UI.ControlBindings.Action.Throw, Key.Q);
                var takePress = DarkFantasy.UI.ControlBindings.KeyFor(DarkFantasy.UI.ControlBindings.Action.Take, Key.E);
                Assert.That(placementPress, Is.EqualTo(Key.Q), "Fresh test profile uses the Q release binding.");
                yield return Tap(takePress);
                Assert.That(hands.Held, Is.SameAs(item), "E may use or take, but cannot release the item.");
                CaptureControlFrame("e-keeps-item");
                yield return null;
                yield return Tap(placementPress);
                Assert.That(hands.Held, Is.Null, "Q puts the item down on a reachable surface.");
                Assert.That(stone.transform.position.y, Is.LessThan(.3f), "This release rested on the floor, not at the hand.");
                Assert.That(body.linearVelocity.magnitude, Is.LessThan(.5f));
                CaptureControlFrame("q-places-item");
                yield return null;
                hands.ApplyNetworkHeldItem(item, true);
                eye.transform.localRotation = Quaternion.identity;
                Physics.SyncTransforms();
                yield return null;

                yield return Tap(placementPress);
                Assert.That(hands.Held, Is.Null, "Q into open space quick-throws the item.");
                Assert.That(body.linearVelocity.z, Is.GreaterThan(.5f));
            }
            finally
            {
                DarkFantasy.UI.GameplayCursor.SimulateLocked = oldSimulation;
                InputSystem.settings.backgroundBehavior = oldBackground;
                InputSystem.settings.updateMode = oldUpdates;
                InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
                Time.captureFramerate = oldRate;
                if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            }
            yield return new ExitPlayMode();
            if (setup.Length > 0 && !string.IsNullOrEmpty(setup[0].path)) EditorSceneManager.RestoreSceneManagerSetup(setup);
        }

        private static void CaptureControlFrame(string name)
        {
            var directory = System.Environment.GetEnvironmentVariable("DF_INTERACTION_EVIDENCE");
            if (!string.IsNullOrWhiteSpace(directory))
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(directory, name + ".png"));
        }

        internal static IEnumerator SendKeyState(Keyboard keyboard, KeyboardState state)
        {
            bool sent = false;
            void QueueBeforeUpdate()
            {
                if (sent || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                keyboard.MakeCurrent();
                InputSystem.QueueStateEvent(keyboard, state);
                sent = true;
            }
            InputSystem.onBeforeUpdate += QueueBeforeUpdate;
            try
            {
                for (int frame = 0; frame < 30 && !sent; frame++) yield return null;
                Assert.That(sent, Is.True, "The fixture must send the event into a dynamic gameplay input update.");
                yield return null;
            }
            finally { InputSystem.onBeforeUpdate -= QueueBeforeUpdate; }
        }

        [Test]
        public void FarmControlUsesAimVolumeWhenPhysicalShapeIsMissed()
        {
            var player = new GameObject("Player");
            var button = new GameObject("Button");
            try
            {
                player.transform.position = new Vector3(9320f, 9320f, 9320f);
                button.transform.position = player.transform.position + Vector3.forward * 2f + Vector3.up * 1.2f;
                var interaction = button.AddComponent<ConveyorInteraction>();
                var physical = button.AddComponent<BoxCollider>();
                physical.size = Vector3.one * .2f;
                InteractionVolume.Ensure(interaction, physical).Shape.size = Vector3.one * .7f;
                var actor = player.AddComponent<ConveyorPlayerInteraction>();
                var ray = new Ray(player.transform.position + Vector3.up * 1.2f + Vector3.right * .25f, Vector3.forward);
                Physics.SyncTransforms();
                Assert.That(Physics.Raycast(ray, 3f, ~0, QueryTriggerInteraction.Ignore), Is.False);
                Assert.That(actor.PickTarget(ray), Is.SameAs(interaction));
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(button);
            }
        }
    }
}
