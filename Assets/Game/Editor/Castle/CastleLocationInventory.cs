using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DarkFantasy.Castle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Inventory and reference shots of the castle tutorial location, for the art and sound lists: a text dump of what the builder
    /// placed (names, counts, sizes) and camera shots of each station plus a numbered overview. Output: output/castle-tutorial-lists/.
    /// Batch: -executeMethod DarkFantasy.EditorTools.CastleLocationInventory.Run
    /// </summary>
    public static class CastleLocationInventory
    {
        public const string Folder = "output/castle-tutorial-lists";

        [MenuItem("Dark Fantasy/Castle/Capture Location Reference And Inventory")]
        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            EditorSceneManager.OpenScene(CastleTutorialBuilder.LabScenePath, OpenSceneMode.Single);
            DumpHierarchy();
            CaptureSheet();
        }

        private const int TileW = 640, TileH = 360, Cols = 3;

        private static Transform Find(string path)
        {
            var parts = path.Split('/');
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name != parts[0]) continue;
                var t = root.transform;
                for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
                if (t != null) return t;
            }
            return null;
        }

        /// <summary>One shot per station from its start toward its end, captioned with the number used in the object list; and an overview.</summary>
        private static void CaptureSheet()
        {
            var stations = new (string path, string caption)[]
            {
                ("Castle Tutorial/Corridor 1/Obstacle Jump", CastleLocale.Text("inventory.jump")),
                ("Castle Tutorial/Corridor 1/Obstacle Crouch", CastleLocale.Text("inventory.crouch")),
                ("Castle Tutorial/Corridor 1/Obstacle Secret", CastleLocale.Text("inventory.secret")),
                ("Castle Tutorial/Corridor 1/Obstacle PickupThrow", CastleLocale.Text("inventory.throw")),
                ("Castle Tutorial/Corridor 1/Obstacle Skeleton", CastleLocale.Text("inventory.skeleton")),
                ("Castle Tutorial/Corridor 1/Obstacle Stealth", CastleLocale.Text("inventory.stealth")),
                ("Castle Tutorial/Meeting Hall/Dialogue Table", CastleLocale.Text("inventory.hall")),
                ("Castle Tutorial/Orb Room/Necromancer Orb", CastleLocale.Text("inventory.orb")),
                ("Castle Tutorial/Corridor 1/Obstacle InspectEquip", CastleLocale.Text("inventory.equip")),
                ("Castle Tutorial/Exit Lane/Exit Portal Zone", CastleLocale.Text("inventory.exit")),
            };
            int rows = (stations.Length + Cols - 1) / Cols;
            var sheet = new Texture2D(TileW * Cols, TileH * rows, TextureFormat.RGB24, false);
            var fill = new Color32(20, 18, 17, 255);
            var px = sheet.GetPixels32(); for (int i = 0; i < px.Length; i++) px[i] = fill; sheet.SetPixels32(px);
            var cam = new GameObject("Reference camera").AddComponent<Camera>();
            cam.fieldOfView = 62f; cam.nearClipPlane = .05f; cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.05f, .05f, .06f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.32f, .31f, .30f);
            for (int i = 0; i < stations.Length; i++)
            {
                var t = Find(stations[i].path);
                if (t == null) { Debug.LogWarning("[Inventory] missing " + stations[i].path); continue; }
                Aim(cam, t);
                Tile(cam, sheet, i, rows, stations[i].caption);
            }
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(Folder, "castle-tutorial-reference.jpg"), sheet.EncodeToJPG(82));
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
        }

        private static void Aim(Camera cam, Transform station)
        {
            cam.orthographic = false;
            var start = station.Find("Start"); var end = station.Find("End");
            Vector3 from, to;
            if (start != null && end != null) { from = start.position - (end.position - start.position).normalized * 1.5f + Vector3.up * 2.2f; to = end.position + Vector3.up * .6f; }
            else
            {
                // A single object (the table, the orb, the portal zone): look at it from 6 m in front, slightly above, from the entrance side.
                var renderers = station.GetComponentsInChildren<Renderer>();
                Vector3 centre = station.position;
                if (renderers.Length > 0) { var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds); centre = b.center; }
                from = centre + new Vector3(0f, 1.8f, -6f);
                to = centre;
            }
            cam.transform.position = from;
            cam.transform.rotation = Quaternion.LookRotation(to - from);
        }

        private static void Tile(Camera cam, Texture2D sheet, int index, int rows, string caption)
        {
            var canvas = CastleUi.Canvas("Caption", null, 300);
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = cam.nearClipPlane + .02f;
            var plate = DarkFantasy.UI.AshenUi.FramedPanel(canvas.transform, "Plate", new Vector2(900f, 64f), new Vector2(24f, -24f), null, 5f);
            var label = DarkFantasy.UI.AshenUi.Body(CastleUi.Label(plate.transform, "Text", caption, 34, new Vector2(870f, 64f), new Vector2(18f, 0f), DarkFantasy.UI.AshenUi.Bone, TextAnchor.MiddleLeft));
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            Canvas.ForceUpdateCanvases();
            var rt = RenderTexture.GetTemporary(TileW, TileH, 24);
            cam.targetTexture = rt; cam.aspect = (float)TileW / TileH; cam.Render();
            RenderTexture.active = rt;
            int x = (index % Cols) * TileW, y = (rows - 1 - index / Cols) * TileH;
            sheet.ReadPixels(new Rect(0, 0, TileW, TileH), x, y);
            RenderTexture.active = null; cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(canvas.gameObject);
        }

        private static void DumpHierarchy()
        {
            var sb = new StringBuilder();
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                Walk(root.transform, 0, sb);
            File.WriteAllText(Path.Combine(Folder, "hierarchy.txt"), sb.ToString());
            var counts = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(t => System.Text.RegularExpressions.Regex.Replace(t.name, @"[ _]?\d+$", ""))
                .GroupBy(n => n).OrderByDescending(g => g.Count()).Select(g => $"{g.Count(),4}  {g.Key}");
            File.WriteAllLines(Path.Combine(Folder, "name-counts.txt"), counts);
        }

        private static void Walk(Transform t, int depth, StringBuilder sb)
        {
            if (depth > 4) return;
            var r = t.GetComponent<Renderer>();
            string size = r != null ? $"  [{r.bounds.size.x:0.0}×{r.bounds.size.y:0.0}×{r.bounds.size.z:0.0} m]" : string.Empty;
            var comps = string.Join(",", t.GetComponents<Component>().Where(c => c != null && !(c is Transform) && !(c is MeshFilter) && !(c is MeshRenderer)).Select(c => c.GetType().Name));
            sb.AppendLine(new string(' ', depth * 2) + t.name + size + (comps.Length > 0 ? "  {" + comps + "}" : ""));
            if (t.childCount > 40 && depth >= 2) { sb.AppendLine(new string(' ', depth * 2 + 2) + $"… {t.childCount} children"); return; }
            foreach (Transform c in t) Walk(c, depth + 1, sb);
        }
    }
}
