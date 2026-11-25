using Bindings = DarkFantasy.UI.ControlBindings;
using System.Collections;
using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.Inspection
{
    [DefaultExecutionOrder(-8000)]
    public sealed class QuestSheetViewer : MonoBehaviour, IUiWindow
    {
        [SerializeField] private Behaviour movement;
        [SerializeField] private Behaviour itemInput;
        private InspectableItem inspected;
        private string itemTitle;
        private readonly List<Mesh> bakedMeshes = new List<Mesh>();
        private readonly List<Material> snapshotMaterials = new List<Material>();
        [SerializeField] private float rotationSensitivity = .35f;
        private GameObject previewRoot;
        private Transform sheet;
        private Camera previewCamera;
        private RenderTexture target;
        private Texture renderedItem;
        private InspectionPresentation presentation;
        private Coroutine backdropCapture;
        private bool pendingClose, dragging, focused, showDetails;
        private Vector2 readingScroll;
        private string thoughts;
        private int openedFrame;
        private GUIStyle title, body, interpretation, hint, action;
        private GUIStyle readingSection, noteHeading, impressionHeading;
        private Texture2D sectionBacking;
        public bool IsOpen { get; private set; }
        public void Configure(Behaviour input, Behaviour hands) { movement = input; itemInput = hands; }
        public bool Open(InspectableItem item, string text)
        {
            if (IsOpen || !isActiveAndEnabled || text == null || item == null || WindowRouter.HasOpenWindows) return false;
            EnsurePreview(item.VisualRoot);
            inspected = item;
            itemTitle = item.TryGetComponent<DarkFantasy.Items.HeldItem>(out var held)
                ? DarkFantasy.Items.HeldItemPresentation.CaptionFor(held) : item.Title;
            thoughts = text;
            showDetails = item.IsDocument;
            readingScroll = Vector2.zero;
            pendingClose = false;
            IsOpen = true; openedFrame = Time.frameCount;
            ResetView();
            if (Application.isPlaying && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                presentation = new InspectionPresentation();
                var hands = itemInput as ItemHands ?? GetComponentInParent<ItemHands>();
                var camera = hands && hands.OwnerViewCamera ? hands.OwnerViewCamera : Camera.main;
                if (presentation.IsAvailable && !presentation.CaptureCamera(camera))
                    backdropCapture = StartCoroutine(CaptureBackdrop());
            }
            WindowRouter.Open(this, this);
            return true;
        }
        public void RequestClose() { if (IsOpen) pendingClose = true; }
        public void CloseNow()
        {
            IsOpen = false; pendingClose = dragging = false;
            if (backdropCapture != null) { StopCoroutine(backdropCapture); backdropCapture = null; }
            presentation?.Dispose();
            presentation = null;
            renderedItem = null;
            if (previewRoot != null) previewRoot.SetActive(false);
            ReleaseSnapshotResources();
            WindowRouter.Close(this);
        }
        private void Update()
        {
            if (!IsOpen) return;
            if (inspected == null || !inspected.gameObject.activeInHierarchy) { RequestClose(); return; }
            var keyboard = Keyboard.current; var mouse = Mouse.current;
            if (!focused) return;
            if (Time.frameCount != openedFrame && keyboard != null && keyboard[Bindings.KeyFor(Bindings.Action.Equipment, Key.Tab)].wasPressedThisFrame) RequestClose();
            if (Time.frameCount != openedFrame && keyboard != null && Bindings.ConfirmPressed(keyboard)) ToggleDetails();
            if (mouse != null)
            {
                var p = mouse.position.ReadValue(); p.y = Screen.height - p.y;
                if (mouse.leftButton.wasPressedThisFrame) dragging = PreviewRect().Contains(p);
                if (!mouse.leftButton.isPressed) dragging = false;
                if (dragging)
                {
                    var delta = mouse.delta.ReadValue();
                    sheet.Rotate(Vector3.up, -delta.x * rotationSensitivity, Space.World);
                    sheet.Rotate(Vector3.right, delta.y * rotationSensitivity, Space.World);
                }
                if (PreviewRect().Contains(p)) previewCamera.orthographicSize = Mathf.Clamp(previewCamera.orthographicSize - mouse.scroll.ReadValue().y * .001f, .32f, .95f);
            }
        }
        private void LateUpdate()
        {
            if (pendingClose) CloseNow();
            if (!IsOpen || !focused || !previewCamera || !target) return;
            previewCamera.Render();
            renderedItem = presentation?.RenderItem(target) ?? target;
        }
        private IEnumerator CaptureBackdrop()
        {
            yield return new WaitForEndOfFrame();
            try { presentation?.CaptureScreen(); }
            finally { backdropCapture = null; }
        }
        public void ResetView()
        {
            if (sheet != null) sheet.localRotation = Quaternion.identity;
            if (previewCamera != null) previewCamera.orthographicSize = .55f;
        }
        private void EnsurePreview(Transform visual)
        {
            if (previewRoot != null) ReleaseObject(previewRoot);
            ReleaseSnapshotResources();
            if (target != null) { target.Release(); ReleaseObject(target); }
            previewRoot = new GameObject("Quest sheet preview — local only") { hideFlags = HideFlags.DontSave };
            previewRoot.transform.position = new Vector3(1000, 1000, 1000);
            var model = new GameObject("Inspectable visual only"); model.transform.SetParent(previewRoot.transform, false); sheet = model.transform;
            CopyVisual(visual, sheet, true);
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds; foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                float scale = 1 / Mathf.Max(.01f, Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)));
                var offset = bounds.center - sheet.position;
                foreach (Transform child in sheet) child.localPosition -= offset;
                sheet.localScale = Vector3.one * scale;
            }
            var camObject = new GameObject("Inspection camera", typeof(Camera)); camObject.transform.SetParent(previewRoot.transform, false);
            camObject.transform.localPosition = new Vector3(0, 0, -3); previewCamera = camObject.GetComponent<Camera>();
            previewCamera.enabled = false; previewCamera.orthographic = true; previewCamera.nearClipPlane = .1f; previewCamera.farClipPlane = 5;
            previewCamera.clearFlags = CameraClearFlags.SolidColor; previewCamera.backgroundColor = new Color(.025f, .03f, .035f, 0);
            previewCamera.cullingMask = 1 << 31;
            // URP FullScreenPass features skip Preview cameras; this keeps world grading/fog
            // out of the inspection texture without mutating the shared renderer or pipeline.
            previewCamera.cameraType = CameraType.Preview;
            previewCamera.allowHDR = false;
            var cameraData = previewCamera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = false;
            cameraData.volumeLayerMask = 0;
            cameraData.renderShadows = false;
            AddPreviewLight(new Vector3(-1.4f, 1.35f, -1.7f), new Color(1f, .82f, .64f), 2.2f);
            AddPreviewLight(new Vector3(1.35f, .45f, .9f), new Color(.57f, .72f, 1f), 1.25f);
            target = new RenderTexture(384, 384, 24, RenderTextureFormat.ARGB32) { name = "Local quest preview", hideFlags = HideFlags.DontSave };
            target.Create(); previewCamera.targetTexture = target;
        }
        private void AddPreviewLight(Vector3 position, Color color, float intensity)
        {
            var light = new GameObject("Inspection light", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(previewRoot.transform, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = 4.5f;
            light.cullingMask = 1 << 31;
        }
        private void CopyVisual(Transform source, Transform parent, bool root)
        {
            if (!root && !source.gameObject.activeSelf) return;
            var clone = new GameObject(source.name + " visual"); clone.layer = 31; clone.transform.SetParent(parent, false);
            if (root) clone.transform.localScale = source.lossyScale;
            if (!root) { clone.transform.localPosition = source.localPosition; clone.transform.localRotation = source.localRotation; clone.transform.localScale = source.localScale; }
            var mesh = source.GetComponent<MeshFilter>(); var renderer = source.GetComponent<MeshRenderer>();
            if (mesh != null && renderer != null && renderer.enabled)
            {
                var visualMesh = mesh.sharedMesh; var materials = renderer.sharedMaterials;
                // Billboard resources belong to the live component and can be rebuilt or destroyed.
                // An inspection is an independent snapshot, just like the baked skinned pose below.
                if (source.GetComponent<DarkFantasy.Rendering.AnimatedBillboard>() != null)
                {
                    if (visualMesh != null) { visualMesh = Instantiate(visualMesh); bakedMeshes.Add(visualMesh); }
                    for (int i = 0; i < materials.Length; i++)
                        if (materials[i] != null) { materials[i] = new Material(materials[i]); snapshotMaterials.Add(materials[i]); }
                }
                clone.AddComponent<MeshFilter>().sharedMesh = visualMesh;
                clone.AddComponent<MeshRenderer>().sharedMaterials = materials;
            }
            var skinned = source.GetComponent<SkinnedMeshRenderer>();
            if (skinned != null && skinned.enabled && skinned.sharedMesh != null)
            {
                var baked = new Mesh { name = "Inspection baked pose" }; skinned.BakeMesh(baked); bakedMeshes.Add(baked);
                clone.AddComponent<MeshFilter>().sharedMesh = baked; clone.AddComponent<MeshRenderer>().sharedMaterials = skinned.sharedMaterials;
            }
            foreach (Transform child in source) CopyVisual(child, clone.transform, false);
        }
        private Rect PreviewRect()
        {
            float width = Screen.width;
            if (showDetails) width -= ReadingWidth();
            return new Rect(12f, 49f, Mathf.Max(1f, width - 24f), Mathf.Max(1f, Screen.height - 100f));
        }

        private static float ReadingWidth() => Mathf.Min(560f, Screen.width * .42f);

        private void ToggleDetails()
        {
            showDetails = !showDetails;
            dragging = false;
            readingScroll = Vector2.zero;
        }

        private void OnGUI()
        {
            if (!IsOpen || !focused || backdropCapture != null) return;
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontSize = 22, wordWrap = true };
                title.normal.textColor = AshenUi.Bone;
                body = new GUIStyle(title) { fontSize = 18, richText = false };
                interpretation = new GUIStyle(body);
                interpretation.normal.textColor = new Color32(196, 178, 222, 255);
                hint = new GUIStyle(GUI.skin.label) { font = MenuUi.Font, fontSize = 13 };
                hint.normal.textColor = AshenUi.Bone;
                action = new GUIStyle(hint) { alignment = TextAnchor.MiddleCenter };
                action.hover.textColor = AshenUi.Ember;
                sectionBacking = new Texture2D(1, 2, TextureFormat.RGBA32, false)
                    { name = "Inspection reading section", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                sectionBacking.SetPixels32(new Color32[] { new Color32(9, 11, 17, 202), new Color32(110, 103, 114, 190) });
                sectionBacking.Apply(false, true);
                readingSection = new GUIStyle
                {
                    border = new RectOffset(0, 0, 1, 0),
                    padding = new RectOffset(14, 14, 12, 13),
                };
                readingSection.normal.background = sectionBacking;
                noteHeading = new GUIStyle(hint) { fontSize = 15 };
                impressionHeading = new GUIStyle(noteHeading);
                impressionHeading.normal.textColor = interpretation.normal.textColor;
            }
            var old = GUI.color; int depth = GUI.depth;
            try
            {
                GUI.depth = -1500;
                var fullScreen = new Rect(0, 0, Screen.width, Screen.height);
                var backdrop = presentation?.Backdrop;
                if (backdrop)
                {
                    GUI.color = Color.white;
                    GUI.DrawTexture(fullScreen, backdrop, ScaleMode.ScaleAndCrop, false);
                }
                else
                {
                    GUI.color = new Color32(10, 11, 15, 255);
                    GUI.DrawTexture(fullScreen, Texture2D.whiteTexture);
                }
                GUI.color = Color.white;
                title.font = ReadableFont(itemTitle);
                GUI.Label(new Rect(20, 13, Screen.width - 40, 36), itemTitle, title);
                if (renderedItem) GUI.DrawTexture(PreviewRect(), renderedItem, ScaleMode.ScaleToFit, true);
                if (showDetails) DrawReading();
                float footer = Screen.height - 39;
                GUI.Label(new Rect(18, footer + 4, Mathf.Max(1f, Mathf.Min(320f, Screen.width - 290f)), 28), "LMB drag · Rotate   Wheel · Zoom", hint);
                if (Screen.width >= 720 && GUI.Button(new Rect(305, footer, 94, 28), "Reset view", action)) ResetView();
                if (GUI.Button(new Rect(Screen.width - 272, footer, 146, 28),
                    $"{Bindings.Name(Bindings.MenuConfirm)} · {(showDetails ? "Hide text" : "Read")}", action)) ToggleDetails();
                if (GUI.Button(new Rect(Screen.width - 119, footer, 104, 28),
                    $"{Bindings.Name(Bindings.Back)} · Close", action)) RequestClose();
            }
            finally { GUI.color = old; GUI.depth = depth; }
        }
        private void DrawReading()
        {
            string document = inspected ? inspected.DocumentText : string.Empty;
            float width = ReadingWidth();
            GUILayout.BeginArea(new Rect(Screen.width - width + 10, 61, Mathf.Max(1, width - 26), Mathf.Max(1, Screen.height - 117)));
            readingScroll = GUILayout.BeginScrollView(readingScroll);
            if (!string.IsNullOrWhiteSpace(document))
            {
                DrawReadingSection("Note", document, noteHeading, body);
                GUILayout.Space(12);
            }
            if (!string.IsNullOrWhiteSpace(thoughts))
                DrawReadingSection("My impression", thoughts, impressionHeading, interpretation);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
        private void DrawReadingSection(string label, string content, GUIStyle heading, GUIStyle style)
        {
            style.font = ReadableFont(content);
            GUILayout.BeginVertical(readingSection);
            GUILayout.Label(label, heading);
            GUILayout.Space(5);
            GUILayout.Label(content, style);
            GUILayout.EndVertical();
        }
        private static Font ReadableFont(string text)
        {
            var pixel = MenuUi.Font;
            if (text != null)
                foreach (char glyph in text)
                    if (!char.IsWhiteSpace(glyph) && !pixel.HasCharacter(glyph)) return AshenUi.BodyFont;
            return pixel;
        }
        public void SetWindowFocus(bool value)
        {
            focused = value;
            if (previewRoot != null) previewRoot.SetActive(IsOpen && value);
        }
        public void HandleBack() => RequestClose();
        public void CloseWindow() => CloseNow();
        private void OnDisable() => CloseNow();
        private void OnApplicationFocus(bool focus) { if (!focus) CloseNow(); }
        private void ReleaseSnapshotResources()
        {
            foreach (var mesh in bakedMeshes) ReleaseObject(mesh); bakedMeshes.Clear();
            foreach (var material in snapshotMaterials) ReleaseObject(material); snapshotMaterials.Clear();
        }
        private static void ReleaseObject(Object value) { if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
        private void OnDestroy()
        {
            CloseNow();
            if (previewRoot != null) ReleaseObject(previewRoot);
            ReleaseObject(sectionBacking);
            ReleaseSnapshotResources();
            if (target != null) { target.Release(); ReleaseObject(target); }
        }
    }
}
