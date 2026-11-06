using System;
using System.IO;
using UnityEngine;
namespace UHPA.Playground
{
    public sealed class LabDualViewCapture : MonoBehaviour
    {
        [SerializeField, Min(32)] private int width = 640;
        [SerializeField, Min(32)] private int height = 360;
        private Camera[] cameras; private RenderTexture[] previous, targets; private bool[] enabledBefore; private Texture2D pixels; private string folder; private bool running;
        public bool Running => running;
        public void Begin(Camera firstPerson, Camera observer, string outputFolder)
        {
            if (firstPerson == null || observer == null || firstPerson == observer)
                throw new ArgumentException("Two different cameras are required.");
            Stop();
            string permitted = Path.GetFullPath("output/uhpa/captures") + Path.DirectorySeparatorChar;
            folder = Path.GetFullPath(outputFolder);
            if (!folder.StartsWith(permitted, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Capture output must stay under output/uhpa/captures.");
            Directory.CreateDirectory(folder);
            cameras = new[] { firstPerson, observer };
            previous = new RenderTexture[2];
            targets = new RenderTexture[2];
            enabledBefore = new bool[2];
            pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            running = true;
            for (int i = 0; i < 2; i++)
            {
                previous[i] = cameras[i].targetTexture;
                enabledBefore[i] = cameras[i].enabled;
            }
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    targets[i] = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                    targets[i].Create();
                }
            }
            catch { Stop(); throw; }
        }
        public void Capture(int frame, double seconds)
        {
            if (!running)
                throw new InvalidOperationException("Begin capture first.");
            var active = RenderTexture.active;
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    var camera = cameras[i];
                    var liveTarget = camera.targetTexture;
                    var liveRect = camera.rect;
                    bool liveEnabled = camera.enabled;
                    try
                    {
                        camera.enabled = false;
                        camera.targetTexture = targets[i];
                        camera.rect = new Rect(0, 0, 1, 1);
                        camera.Render();
                        RenderTexture.active = targets[i];
                        pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                        pixels.Apply();
                        File.WriteAllBytes(Path.Combine(folder, (i == 0 ? "first" : "observer") + "-" + frame.ToString("D5") + ".png"), pixels.EncodeToPNG());
                    }
                    finally
                    {
                        camera.targetTexture = liveTarget;
                        camera.rect = liveRect;
                        camera.enabled = liveEnabled;
                    }
                }
                File.AppendAllText(Path.Combine(folder, "frames.jsonl"), "{\"frame\":" + frame + ",\"seconds\":" + seconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "}" + Environment.NewLine);
            }
            catch { Stop(); throw; }
            finally { RenderTexture.active = active; }
        }
        public void Stop()
        {
            if (!running)
                return;
            running = false;
            for (int i = 0; i < 2; i++)
            {
                if (cameras[i] != null)
                {
                    cameras[i].targetTexture = previous[i];
                    cameras[i].enabled = enabledBefore[i];
                }
                if (targets[i] != null)
                {
                    targets[i].Release();
                    DestroyOwned(targets[i]);
                }
            }
            if (pixels != null)
                DestroyOwned(pixels);
            pixels = null;
        }
        private static void DestroyOwned(UnityEngine.Object value)
        {
            if (Application.isPlaying)
                Destroy(value);
            else
                DestroyImmediate(value);
        }
        private void OnDisable() => Stop(); private void OnDestroy() => Stop();
    }
}
