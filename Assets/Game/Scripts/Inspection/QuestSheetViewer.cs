using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace DarkFantasy.Inspection
{
    [DefaultExecutionOrder(-200)]
    public sealed class QuestSheetViewer : MonoBehaviour
    {
        [SerializeField] private Behaviour movement;
        [SerializeField] private Behaviour itemInput;
        private bool itemInputWasEnabled;
        private InspectableItem inspected;
        private string itemTitle;
        private readonly List<Mesh> bakedMeshes = new List<Mesh>();
        private readonly List<Material> snapshotMaterials = new List<Material>();
        [SerializeField] private float rotationSensitivity = .35f;
        private GameObject previewRoot;
        private Transform sheet;
        private Camera previewCamera;
        private RenderTexture target;
        private bool movementWasEnabled, ownsInput, oldVisible, pendingClose, dragging;
        private CursorLockMode oldLock;
        private string thoughts;
        private int openedFrame;
        private GUIStyle title, body, hint;
        public bool IsOpen { get; private set; }
        public void Configure(Behaviour input, Behaviour hands) { movement = input; itemInput = hands; }
        public bool Open(InspectableItem item, string text)
        {
            if (IsOpen || !isActiveAndEnabled || text == null || item == null) return false;
            EnsurePreview(item.VisualRoot); inspected = item; itemTitle = item.Title; thoughts = text; pendingClose = false;
            oldLock = Cursor.lockState; oldVisible = Cursor.visible; movementWasEnabled = movement != null && movement.enabled; itemInputWasEnabled = itemInput != null && itemInput.enabled;
            ownsInput = true; IsOpen = true; openedFrame = Time.frameCount;
            if (movement != null) movement.enabled = false;
            if (itemInput != null) itemInput.enabled = false;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            ResetView(); previewRoot.SetActive(true);
            return true;
        }
        public void RequestClose() { if (IsOpen) pendingClose = true; }
        public void CloseNow()
        {
            IsOpen = false; pendingClose = dragging = false;
            if (previewRoot != null) previewRoot.SetActive(false);
            ReleaseSnapshotResources();
            if (!ownsInput) return;
            ownsInput = false;
            var ragdoll = GetComponentInChildren<DarkFantasy.Locomotion.PlayerRagdoll>();
            bool activeBody = ragdoll == null || (!ragdoll.Dead && !ragdoll.KnockedDown && !ragdoll.Rising);
            if (movement != null) movement.enabled = movementWasEnabled && activeBody;
            if (itemInput != null) itemInput.enabled = itemInputWasEnabled && activeBody;
            Cursor.lockState = oldLock; Cursor.visible = oldVisible;
        }
        private void Update()
        {
            if (!IsOpen) return;
            if (inspected == null || !inspected.gameObject.activeInHierarchy) { RequestClose(); return; }
            var keyboard = Keyboard.current; var mouse = Mouse.current;
            if (Time.frameCount != openedFrame && keyboard != null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.tabKey.wasPressedThisFrame)) RequestClose();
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
            // Restore after the controller's Update so Esc cannot also unlock its cursor this frame.
            if (pendingClose) CloseNow();
            if (IsOpen && previewCamera != null) previewCamera.Render();
        }
        public void ResetView() { if (sheet != null) sheet.localRotation = Quaternion.identity; if (previewCamera != null) previewCamera.orthographicSize = .64f; }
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
            target = new RenderTexture(768, 768, 24) { name = "Local quest preview", hideFlags = HideFlags.DontSave };
            target.Create(); previewCamera.targetTexture = target;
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
        private Rect PreviewRect() => new Rect(20, 95, Screen.width * .60f - 30, Mathf.Max(140, Screen.height - 190));
        private void OnGUI()
        {
            if (!IsOpen) return;
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, wordWrap = true };
                body = new GUIStyle(GUI.skin.label) { fontSize = 19, wordWrap = true };
                hint = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            }
            var old = GUI.color; int depth = GUI.depth;
            try
            {
                GUI.depth = -1500; GUI.color = new Color(0, 0, 0, .65f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(30, 22, Screen.width - 60, 60), itemTitle, title);
                GUI.DrawTexture(PreviewRect(), target, ScaleMode.ScaleToFit, true);
                var panel = new Rect(Screen.width * .62f, 100, Screen.width * .36f - 15, Mathf.Max(160, Screen.height - 200));
                GUI.color = new Color(.08f, .09f, .10f, .82f); GUI.DrawTexture(panel, Texture2D.whiteTexture); GUI.color = Color.white;
                GUILayout.BeginArea(new Rect(panel.x + 18, panel.y + 18, panel.width - 36, panel.height - 36));
                GUILayout.Label("МЫСЛИ", title); GUILayout.Space(18); GUILayout.Label(thoughts, body); GUILayout.EndArea();
                GUI.Label(new Rect(30, Screen.height - 83, Screen.width * .62f - 30, 65), "ЛКМ + движение — повернуть • колесо — приблизить\nОбъект общий. Понимание — ваше. Мир продолжает жить.", hint);
                if (GUI.Button(new Rect(Screen.width * .65f, Screen.height - 70, 120, 34), "Сбросить вид")) ResetView();
                if (GUI.Button(new Rect(Screen.width * .65f + 130, Screen.height - 70, 130, 34), "Закрыть [Esc]")) RequestClose();
            }
            finally { GUI.color = old; GUI.depth = depth; }
        }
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
            ReleaseSnapshotResources();
            if (target != null) { target.Release(); ReleaseObject(target); }
        }
    }
}
