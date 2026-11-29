using System.IO;
using System.Linq;
using DarkFantasy.Castle;
using DarkFantasy.Dialogue;
using DarkFantasy.Equipment;
using DarkFantasy.Hints;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Renders the castle tutorial's player-facing text in the real tutorial scene, without Play Mode or a network session, so its look
    /// can be reviewed as an image: a corridor frame with a world text, the raven subtitle, the reward toast and the balance badge; and the
    /// orb shop. Screen-space canvases are switched to camera space for the capture, so they land in the same image as the world.
    ///
    /// Batch: Unity -batchmode -quit -projectPath . -executeMethod DarkFantasy.EditorTools.CastleUiCapture.CaptureAll
    /// Output: output/castle-tutorial-ux/*.png
    /// </summary>
    public static class CastleUiCapture
    {
        public const string Scene = "Assets/Game/Scenes/Tests/CastleTutorialLab.unity";
        public const string Folder = "output/castle-tutorial-ux";
        private const int Width = 1600, Height = 900;

        [MenuItem("Dark Fantasy/Castle/Capture Tutorial UI")]
        public static void CaptureAll()
        {
            Directory.CreateDirectory(Folder);
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var keys = CastleKeyNames.Default;
            var camera = new GameObject("Capture camera").AddComponent<Camera>();
            camera.fieldOfView = 70f; camera.nearClipPlane = .05f; camera.farClipPlane = 300f;

            foreach (var step in new[] { TutorialStep.Jump, TutorialStep.PickupThrow, TutorialStep.Stealth })
            {
                var text = HintWorldText.Find(CastleHintIds.Text(0, step)) ?? FindById(CastleHintIds.Text(0, step));
                if (text == null) { Debug.LogWarning("[Capture] No world text for " + step); continue; }
                string phrase = step == TutorialStep.PickupThrow ? CastleHintLines.Control3(step, keys) : CastleHintLines.Control(step, keys);
                text.ShowForCapture(phrase);
                Aim(camera, text.transform);
                var canvas = Overlay(camera);
                var subtitle = SubtitleStripView.Build(canvas.transform);
                subtitle.Set(CastleLocale.Text("speaker.necromancer"), CastleHintLines.RavenIntro(step, keys));
                subtitle.Root.gameObject.SetActive(true);
                var hud = CastleHudView.Build(canvas.transform);
                hud.SetBalance(CastleText.DefaultCurrency, 45);
                hud.SetToast(CastleText.Reward(15, CastleText.DefaultCurrency), .8f, 3.2f);
                Save(camera, "corridor-" + step.ToString().ToLowerInvariant());
                Object.DestroyImmediate(canvas.gameObject);
            }

            CaptureShop(camera);
            Object.DestroyImmediate(camera.gameObject);
            Debug.Log("[Capture] Castle tutorial UI written to " + Folder);
        }

        private static HintWorldText FindById(string id) =>
            Object.FindObjectsByType<HintWorldText>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.Id == id);

        private static void Aim(Camera camera, Transform target)
        {
            // Stand in front of the readable side of the text (TMP is read looking along +Z of its transform), a little below its centre.
            Vector3 front = target.position - target.forward * 4.2f + Vector3.down * .7f;
            camera.transform.position = front;
            camera.transform.rotation = Quaternion.LookRotation(target.position + Vector3.down * .2f - front, Vector3.up);
        }

        private static Canvas Overlay(Camera camera)
        {
            var canvas = CastleUi.Canvas("Capture overlay", null, 200);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + .01f;
            return canvas;
        }

        private static void CaptureShop(Camera camera)
        {
            var host = new GameObject("Capture shop host");
            try
            {
                var controller = host.AddComponent<CastleTutorialController>();
                var tuning = AssetDatabase.LoadAssetAtPath<CastleTuning>("Assets/Game/Data/Castle/CastleTuning.asset");
                var so = new SerializedObject(controller); so.FindProperty("tuning").objectReferenceValue = tuning; so.ApplyModifiedPropertiesWithoutUndo();
                var equipment = host.AddComponent<NetworkEquipment>();
                var catalog = AssetDatabase.LoadAssetAtPath<EquipmentCatalog>(NetworkEquipmentSetup.CatalogPath);
                var eso = new SerializedObject(equipment); eso.FindProperty("catalog").objectReferenceValue = catalog; eso.ApplyModifiedPropertiesWithoutUndo();
                var menu = new OrbShopMenu(controller, equipment, 0);
                foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (c.name == "Necromancer Orb Menu") { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = camera; c.planeDistance = camera.nearClipPlane + .01f; }
                menu.Tick();
                Save(camera, "orb-shop");
                menu.Dispose();
                foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (c.name == "Necromancer Orb Menu") Object.DestroyImmediate(c.gameObject);
            }
            catch (System.Exception e) { Debug.LogWarning("[Capture] Orb shop could not be drawn offline: " + e); }
            finally { Object.DestroyImmediate(host); }
        }

        private static void Save(Camera camera, string name)
        {
            Canvas.ForceUpdateCanvases();
            var rt = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
            var previous = camera.targetTexture;
            camera.targetTexture = rt;
            camera.Render();
            var active = RenderTexture.active; RenderTexture.active = rt;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); image.Apply();
            RenderTexture.active = active; camera.targetTexture = previous; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }
    }
}
