using System.Collections;
using System.IO;
using System.Reflection;
using DarkFantasy.Locomotion;
using DarkFantasy.Rendering;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class EquipmentWorldViewTests
    {
        private GameObject actor, light;
        private EquipmentWorldView world;

        [TestCase(false)]
        [TestCase(true)]
        public void CachedDroppedOrHeldItemDoesNotChangeTheBodyFraming(bool heldItem)
        {
            var root = new GameObject("Framing owner");
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            var prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                body.transform.SetParent(root.transform, false);
                prop.transform.SetParent(root.transform, false);
                prop.transform.localScale = heldItem ? Vector3.one * 20 : Vector3.one * .1f;
                if (heldItem) prop.AddComponent<DarkFantasy.Items.HeldItem>();
                var renderer = body.GetComponent<Renderer>();
                var cached = new[] { renderer, prop.GetComponent<Renderer>() };
                Assert.That(EquipmentWorldView.TryGetSubjectBounds(root.transform, cached, ~0, out var before), Is.True);
                Assert.That(before, Is.EqualTo(renderer.bounds));
                prop.transform.SetParent(null, true);
                prop.transform.position = new Vector3(100, -20, 60);
                Assert.That(EquipmentWorldView.TryGetSubjectBounds(root.transform, cached, ~0, out var after), Is.True);
                Assert.That(after, Is.EqualTo(before), "A cached renderer dropped into the world must not change preview size or center.");
            }
            finally { Object.DestroyImmediate(prop); Object.DestroyImmediate(root); }
        }

        [UnityTest] public IEnumerator FullBodyVisibilityLeasesRestoreTheFirstPersonHeadOnlyAfterTheLastRelease()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            var root = new GameObject("Visibility test");
            try
            {
                var head = new GameObject("Head"); head.transform.SetParent(root.transform);
                var hide = root.AddComponent<HeadSelfHide>();
                typeof(HeadSelfHide).GetField("head", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hide, head.transform);
                typeof(HeadSelfHide).GetField("restScale", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(hide, Vector3.one);
                var first = hide.ShowWholeBody(); var second = hide.ShowWholeBody();
                Assert.That(head.transform.localScale, Is.EqualTo(Vector3.one));
                first.Dispose(); first.Dispose();
                Assert.That(head.transform.localScale, Is.EqualTo(Vector3.one));
                second.Dispose();
                Assert.That(head.transform.localScale, Is.EqualTo(Vector3.one * .0001f));
                hide.enabled = false;
                Assert.That(head.transform.localScale, Is.EqualTo(Vector3.one));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test] public void TheInventoryCameraUsesThePlayersFogObserverAndReleasesTheOverride()
        {
            var root = new GameObject("Fog view test");
            RenderTexture target = null;
            try
            {
                var fog = root.AddComponent<FogController>();
                var eyeObject = new GameObject("Player eye"); eyeObject.transform.SetParent(root.transform);
                var eye = eyeObject.AddComponent<Camera>(); eye.cullingMask = 0;
                eye.transform.position = Vector3.forward;
                var viewObject = new GameObject("Inventory camera"); viewObject.transform.SetParent(root.transform);
                var view = viewObject.AddComponent<Camera>();
                view.transform.position = Vector3.forward * 9;
                var route = root.AddComponent<FogRoute>();
                Set(route, "from", new FogState(.1f, Color.blue, 1, 10, 0));
                Set(route, "to", new FogState(.9f, Color.gray, 1, 10, 0));
                Set(route, "priority", int.MaxValue);
                Set(route, "transition", AnimationCurve.Linear(0, 0, 1, 1));
                Set(fog, "targetCamera", eye);
                route.Invalidate();
                target = new RenderTexture(32, 32, 16); view.targetTexture = target;
                using (FogController.RegisterCameraView(view, eye))
                {
                    FogController.ApplyForCamera(view);
                    Assert.That(Shader.GetGlobalFloat("_DFWorldFogActive"), Is.EqualTo(1));
                    Assert.That(fog.TryGetState(eye, out _), Is.True, "Route progress belongs to the player's eye, not the displaced inventory camera");
                    Assert.That(Shader.GetGlobalVector("_DFWorldFogParams").x, Is.EqualTo(.18f).Within(.001f));
                    view.transform.position = Vector3.forward * 10;
                    FogController.ApplyForCamera(view);
                    Assert.That(Shader.GetGlobalVector("_DFWorldFogParams").x, Is.EqualTo(.18f).Within(.001f),
                        "Moving the inspection camera cannot advance the player's route fog");
                }
                FogController.ApplyForCamera(view);
                Assert.That(Shader.GetGlobalFloat("_DFWorldFogActive"), Is.Zero);
            }
            finally { Object.DestroyImmediate(root); if (target != null) Object.DestroyImmediate(target); }
        }

        [UnityTest] public IEnumerator LiveWorldRendersTheActualBodyAndRestoresTheEye()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("A graphics device is required.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Models/GloomSprout/GloomSprout.prefab");
            Assert.That(prefab, Is.Not.Null);
            actor = Object.Instantiate(prefab);
            actor.name = "Existing GloomSprout live render test";
            yield return null; yield return null;
            var animator = actor.GetComponentInChildren<Animator>();
            animator.Rebind(); animator.Update(0f);
            var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.That(skin, Is.Not.Null);
            skin.gameObject.layer = 28;
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            Vector3 headScale = head.localScale;
            actor.AddComponent<HeadSelfHide>();
            var eyeObject = new GameObject("Player eye");
            eyeObject.transform.SetParent(actor.transform, false);
            var eye = eyeObject.AddComponent<Camera>(); eye.cullingMask = ~(1 << 28);
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(.05f, .07f, .1f, 1);
            light = new GameObject("Capture test light", typeof(Light));
            light.GetComponent<Light>().type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(35, 150, 0);
            var originalPosition = actor.transform.position;
            world = actor.AddComponent<EquipmentWorldView>();
            Texture shown = null;
            Assert.That(world.Open(actor.transform, eye, value => shown = value, null), Is.True);
            Assert.That(eye.enabled, Is.True, "Ragdoll ownership still sees the actual eye");
            Assert.That(eye.cullingMask, Is.Zero);
            Assert.That(world.CaptureCamera.GetComponent<AudioListener>(), Is.Null);
            Assert.That(world.CaptureCamera.transform.IsChildOf(actor.transform), Is.False);
            for (int frame = 0; shown == null && frame < 30; frame++) yield return null;
            Assert.That(actor, Is.Not.Null, "The fixture actor must survive scene initialization.");
            Assert.That(world.IsOpen, Is.True);
            Assert.That(world.Texture, Is.Not.Null);
            Assert.That(shown, Is.SameAs(world.Texture));
            Assert.That(head.localScale, Is.EqualTo(headScale * .0001f));
            Assert.That(actor.GetComponentsInChildren<SkinnedMeshRenderer>().Length,
                Is.EqualTo(prefab.GetComponentsInChildren<SkinnedMeshRenderer>().Length), "The actor is not cloned for its view");
            Assert.That(world.PortraitTexture, Is.Not.Null);
            Assert.That(world.Portrait.VisualRoot.GetComponentsInChildren<MonoBehaviour>(true), Is.Empty);
            Color32[] visible = Capture(world.PortraitTexture, "equipment-existing-gloom-sprout.png");
            skin.enabled = false; world.Reframe();
            yield return null; yield return null;
            Assert.That(skin.enabled, Is.False, "The live camera must not clone or re-enable the subject");
            Color32[] hidden = Capture(world.PortraitTexture, null);
            int changed = 0;
            for (int i = 0; i < visible.Length; i++)
                if (visible[i].r != hidden[i].r || visible[i].g != hidden[i].g || visible[i].b != hidden[i].b) changed++;
            Assert.That(changed, Is.GreaterThan(32), "Readback must contain actual model pixels, not just a valid RenderTexture");
            world.Close();
            Assert.That(eye.cullingMask, Is.EqualTo(~(1 << 28)));
            Assert.That(eye.enabled, Is.True);
            Assert.That(shown, Is.Null);
            Assert.That(actor.transform.position, Is.EqualTo(originalPosition));
            Assert.That(world.CaptureCamera, Is.Null);
            Assert.That(world.Texture, Is.Null);
            Assert.That(head.localScale, Is.EqualTo(headScale * .0001f));
            int invalidations = 0;
            Assert.That(world.Open(actor.transform, eye, value => shown = value, () => invalidations++), Is.True);
            eye.enabled = false;
            for (int frame = 0; world.IsOpen && frame < 4; frame++) yield return null;
            Assert.That(world.IsOpen, Is.False);
            Assert.That(eye.cullingMask, Is.EqualTo(~(1 << 28)));
            Assert.That(eye.enabled, Is.False, "Closing must not undo another system disabling the eye");
            Assert.That(invalidations, Is.EqualTo(1));
        }

        [Test] public void ThrowingPresentationCallbackCannotInterruptOwnedResourceCleanup()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("A graphics device is required.");
            var subject = new GameObject("Cleanup test");
            try
            {
                var eyeObject = new GameObject("Player eye"); eyeObject.transform.SetParent(subject.transform);
                var eye = eyeObject.AddComponent<Camera>(); eye.cullingMask = ~0;
                var view = subject.AddComponent<EquipmentWorldView>();
                Assert.That(view.Open(subject.transform, eye, _ => throw new System.InvalidOperationException("UI was disposed"), null), Is.True);
                Assert.Throws<System.InvalidOperationException>(() => view.Close());
                Assert.That(eye.cullingMask, Is.EqualTo(~0));
                Assert.That(view.CaptureCamera, Is.Null);
                Assert.That(view.Texture, Is.Null);
                Assert.That(view.IsOpen, Is.False);
                Assert.DoesNotThrow(() => view.Close());
            }
            finally { Object.DestroyImmediate(subject); }
        }

        [Test] public void FocusLossRestoresTheEyeAndInvalidatesOnlyOnce()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("A graphics device is required.");
            var subject = new GameObject("Focus test");
            try
            {
                var eyeObject = new GameObject("Player eye"); eyeObject.transform.SetParent(subject.transform);
                var eye = eyeObject.AddComponent<Camera>(); eye.cullingMask = ~0;
                var view = subject.AddComponent<EquipmentWorldView>();
                int invalidations = 0;
                Assert.That(view.Open(subject.transform, eye, null, () => invalidations++), Is.True);
                typeof(EquipmentWorldView).GetMethod("OnApplicationFocus", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, new object[] { false });
                typeof(EquipmentWorldView).GetMethod("OnApplicationFocus", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, new object[] { false });
                Assert.That(invalidations, Is.EqualTo(1));
                Assert.That(eye.isActiveAndEnabled, Is.True);
                Assert.That(eye.cullingMask, Is.EqualTo(~0));
                Assert.That(view.CaptureCamera, Is.Null);
                Assert.That(view.Texture, Is.Null);
            }
            finally { Object.DestroyImmediate(subject); }
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (world != null) world.Close();
            if (actor != null) Object.DestroyImmediate(actor);
            if (light != null) Object.DestroyImmediate(light);
            if (Application.isPlaying) yield return new ExitPlayMode();
        }

        private static void AssertBoundsInsideCenter(Camera camera, Bounds bounds)
        {
            for (int i = 0; i < 8; i++)
            {
                var corner = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var point = camera.WorldToViewportPoint(corner);
                Assert.That(point.z, Is.GreaterThan(camera.nearClipPlane));
                Assert.That(point.x, Is.InRange(.33f, .67f));
                Assert.That(point.y, Is.InRange(0f, 1f));
            }
        }

        private static Color32[] Capture(RenderTexture target, string filename)
        {
            var previous = RenderTexture.active;
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); pixels.Apply();
                if (filename != null)
                {
                    string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "output/ui-windows");
                    Directory.CreateDirectory(folder);
                    File.WriteAllBytes(Path.Combine(folder, filename), pixels.EncodeToPNG());
                }
                return pixels.GetPixels32();
            }
            finally { RenderTexture.active = previous; Object.DestroyImmediate(pixels); }
        }

        private static void Set(object value, string field, object data)
            => value.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(value, data);
    }
}
