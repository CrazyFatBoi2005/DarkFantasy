using System.Collections.Generic;
using DarkFantasy.EventFocus;
using DarkFantasy.Items;
using DarkFantasy.Rendering;
using DarkFantasy.Skeleton;
using DarkFantasy.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Bindings = DarkFantasy.UI.ControlBindings;

namespace DarkFantasy.FranksConveyor
{
    [DefaultExecutionOrder(10050)]
    public sealed class LowerManifestDesk : MonoBehaviour, IUiWindow
    {
        [SerializeField] private Transform lookPoint, sheet, stamp, stampContact;
        [SerializeField] private Vector2 paperSize = new(.58f, .46f);
        [SerializeField] private GameObject receipt, sheetSeal;

        private static readonly Rect SpeciesField = new(.08f, .27f, .84f, .20f);
        private static readonly Rect PenField = new(.08f, .48f, .84f, .20f);
        private static readonly Rect SealField = new(.12f, .71f, .76f, .19f);
        private static readonly Color Ink = new(.15f, .09f, .055f);
        private static readonly Color Accent = new(.47f, .15f, .08f);

        [SerializeField] private ConveyorLevel level;
        private Camera framedCamera;
        private float originalFov;
        private ConveyorPlayerInteraction actor;
        private EventFocusPlayer focus;
        private string focusId;
        private bool focused;
        private int generation, openedFrame, openCount, seenGeneration = -1;
        private PaperManifestStage seenStage;
        private float pressAt = -1, receiptAt = -1;
        private Vector3 stampRest, receiptRest;
        private Canvas canvas;
        private RectTransform canvasRect;
        private LowerManifestInk title, number, speciesLabel, speciesValue, penLabel, penValue, seal;
        private UiOverlaySurface hint;
        private Transform carried;
        private readonly List<Renderer> hiddenHeldRenderers = new();
        private ulong shownHolder = ulong.MaxValue;

        internal bool IsOpen => actor;
        private Camera View => focus ? focus.View : null;

        private void Awake()
        {
            if (!level) level = GetComponentInParent<ConveyorLevel>();
            if (stamp) stampRest = stamp.localPosition;
            if (receipt) receiptRest = receipt.transform.localPosition;
        }

        internal bool TryOpen(ConveyorLevel owner, ConveyorPlayerInteraction player)
        {
            if (IsOpen || !player || !lookPoint || !sheet || WindowRouter.HasOpenWindows) return false;
            level = owner;
            if (!player.ViewCamera) return false;
            focus = player.GetComponent<EventFocusPlayer>();
            if (!focus) focus = player.gameObject.AddComponent<EventFocusPlayer>();
            if (focus.IsFocusing) return false;
            focus.SetView(player.ViewCamera);
            focusId = $"conveyor-manifest-{GetEntityId()}-{++openCount}";
            if (!focus.Begin(focusId, lookPoint, lookPoint.position, 260f, 180f, playCue: false)) return false;
            generation = level.CargoState.Generation;
            actor = player;
            framedCamera = player.ViewCamera;
            originalFov = framedCamera.fieldOfView;
            openedFrame = Time.frameCount;
            if (player.TryGetComponent<ItemHands>(out var hands) && hands.Held)
                foreach (var renderer in hands.Held.GetComponentsInChildren<Renderer>())
                    if (!renderer.forceRenderingOff)
                    {
                        renderer.forceRenderingOff = true;
                        hiddenHeldRenderers.Add(renderer);
                    }
            UiAudio.Play(UiCue.Select, .2f);
            if (WindowRouter.Open(this, player)) return true;
            CloseWindow();
            return false;
        }

        internal bool OwnsOnlyFocus(ConveyorPlayerInteraction player) =>
            actor == player && focus && focus.HasOnlyOwnLock(focusId);

        public void SetWindowFocus(bool value) => focused = value;
        public void HandleBack() => CloseWindow();

        public void CloseWindow()
        {
            if (focus) focus.Complete(focusId);
            if (framedCamera) framedCamera.fieldOfView = originalFov;
            framedCamera = null;
            foreach (var renderer in hiddenHeldRenderers)
                if (renderer) renderer.forceRenderingOff = false;
            hiddenHeldRenderers.Clear();
            actor = null;
            focus = null;
            focused = false;
            if (canvas) canvas.enabled = false;
            hint?.Hide();
            WindowRouter.Close(this);
        }

        private void LateUpdate()
        {
            if (!level || !sheet || !level.HasPaperManifest)
            {
                if (IsOpen) CloseWindow();
                return;
            }
            var cargo = level.CargoState;
            PresentProps(cargo);
            if (!IsOpen) return;
            bool stampAnimation = IsPressing;
            if (!actor.isActiveAndEnabled || cargo.Generation != generation ||
                (!stampAnimation && (cargo.ManifestStage != PaperManifestStage.Draft || !level.CanFillPaperManifest)) ||
                !focus || focus.ActiveEventId != focusId || !View)
            {
                CloseWindow();
                return;
            }
            if (!focused) { if (canvas) canvas.enabled = false; hint?.Hide(); return; }

            var desired = lookPoint.position - View.transform.position;
            float targetFov = 2 * Mathf.Atan2(paperSize.x * .60f, desired.magnitude * View.aspect) * Mathf.Rad2Deg;
            float verticalFov = 2 * Mathf.Atan2(paperSize.y * .66f, desired.magnitude) * Mathf.Rad2Deg;
            float readingFov = Mathf.Clamp(Mathf.Max(targetFov, verticalFov), 22f, originalFov);
            framedCamera.fieldOfView = Mathf.Lerp(framedCamera.fieldOfView, readingFov, 1 - Mathf.Exp(-10 * Time.unscaledDeltaTime));
            if (Vector3.Angle(desired, View.transform.forward) > 3f) return;
            EnsureInk();

            bool hasSpecies = (cargo.ManifestFields & PaperManifestFields.Species) != 0;
            bool hasPen = (cargo.ManifestFields & PaperManifestFields.Pen) != 0;
            Vector2? pointer = PaperPointer();
            PresentInk(cargo, hasSpecies, hasPen, pointer, stampAnimation);
            if (!stampAnimation && Time.frameCount != openedFrame)
                ReadInkInput(pointer, hasSpecies && hasPen);
        }

        private void ReadInkInput(Vector2? pointer, bool complete)
        {
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (Bindings.ConfirmPressed(keys) && complete)
                {
                    level.StampPaperManifest(actor);
                    return;
                }
                int species = Arrow(keys, Bindings.MenuPrevious, Bindings.MenuNext);
                int pen = Arrow(keys, Bindings.KeyFor(Bindings.Action.StationPrevious, Key.LeftArrow),
                    Bindings.KeyFor(Bindings.Action.StationNext, Key.RightArrow));
                if (species != 0) level.EditPaperManifest(actor, true, species);
                else if (pen != 0) level.EditPaperManifest(actor, false, pen);
            }
            if (!pointer.HasValue || Mouse.current?.leftButton.wasPressedThisFrame != true) return;
            var point = pointer.Value;
            if (SpeciesField.Contains(point)) level.EditPaperManifest(actor, true, point.x < .5f ? -1 : 1);
            else if (PenField.Contains(point)) level.EditPaperManifest(actor, false, point.x < .5f ? -1 : 1);
            else if (SealField.Contains(point) && complete) level.StampPaperManifest(actor);
        }

        private static int Arrow(Keyboard keys, Key back, Key next) =>
            (keys[next].wasPressedThisFrame ? 1 : 0) - (keys[back].wasPressedThisFrame ? 1 : 0);

        private void EnsureInk()
        {
            if (!canvas)
            {
                canvas = MenuUi.Canvas("Manifest paper ink", transform, 85);
                canvas.pixelPerfect = false;
                canvasRect = (RectTransform)canvas.transform;
                var scaler = canvas.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = 1;
                title = NewLine("Heading", 56);
                number = NewLine("Delivery number", 30);
                speciesLabel = NewLine("Species heading", 38);
                speciesValue = NewLine("Species value", 42);
                penLabel = NewLine("Pen heading", 38);
                penValue = NewLine("Pen value", 42);
                seal = NewLine("Stamp field", 42);
            }
            canvas.enabled = true;
        }

        private LowerManifestInk NewLine(string name, int fontSize)
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(LowerManifestInk));
            item.transform.SetParent(canvasRect, false);
            var ink = item.GetComponent<LowerManifestInk>();
            ink.font = MenuUi.Font;
            ink.fontSize = fontSize;
            ink.alignment = TextAnchor.MiddleCenter;
            ink.raycastTarget = false;
            ink.supportRichText = false;
            return ink;
        }

        private void PresentInk(CargoSnapshot cargo, bool hasSpecies, bool hasPen, Vector2? pointer, bool stamped)
        {
            Write(title, new Rect(.08f, .065f, .84f, .15f), UiLanguage.Text("НАКЛАДНАЯ", "MANIFEST"), Ink);
            Write(number, new Rect(.10f, .19f, .80f, .075f),
                UiLanguage.Text($"ГРУЗ {cargo.Index + 1:00}", $"CARGO {cargo.Index + 1:00}"), Accent);
            Write(speciesLabel, new Rect(.12f, .28f, .76f, .065f), UiLanguage.Text("ВИД", "SPECIES"), Ink);
            string species = hasSpecies ? level.PaperManifestSpeciesName : UiLanguage.Text("Выбрать вид", "Select species");
            Write(speciesValue, new Rect(.12f, .35f, .76f, .105f), $"<  {species}  >",
                Hot(pointer, SpeciesField) ? Accent : Ink);
            Write(penLabel, new Rect(.12f, .49f, .76f, .065f), UiLanguage.Text("ЗАГОН", "PEN"), Ink);
            string pen = hasPen ? $"{cargo.Pen + 1:00}" : UiLanguage.Text("Выбрать загон", "Select pen");
            Write(penValue, new Rect(.12f, .56f, .76f, .105f), $"<  {pen}  >",
                Hot(pointer, PenField) ? Accent : Ink);
            var sealColor = hasSpecies && hasPen
                ? (Hot(pointer, SealField) ? Ink : Accent) : new Color(Ink.r, Ink.g, Ink.b, .56f);
            string sealText = stamped
                ? UiLanguage.Text("[ ПРОШТАМПОВАНО ]", "[ SEALED ]")
                : UiLanguage.Text("[ ПОСТАВИТЬ ПЕЧАТЬ ]", "[ STAMP MANIFEST ]");
            Write(seal, SealField, sealText, sealColor);

            hint ??= new UiOverlaySurface("Manifest desk controls", 84);
            float scale = GameplayHudView.ResolveScale(Screen.safeArea);
            hint.Begin(scale);
            float width = Screen.width / scale;
            string controls = UiLanguage.Text("Клик — выбрать · Esc — выйти", "Click to select · Esc to leave");
            hint.Label("inputs", new Rect((width - 480) * .5f, Screen.height / scale - 59, 480, 34),
                controls, "Prompt", true, TextAnchor.MiddleCenter);
            hint.End();
        }

        private static bool Hot(Vector2? pointer, Rect area) => pointer.HasValue && area.Contains(pointer.Value);

        private void Write(LowerManifestInk ink, Rect rect, string value, Color color)
        {
            // Build glyphs at native resolution, then project the glyph vertices onto the physical paper.
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Project(rect.min), null, out var topLeft);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Project(new Vector2(rect.xMax, rect.yMin)), null, out var topRight);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Project(new Vector2(rect.xMin, rect.yMax)), null, out var bottomLeft);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Project(rect.max), null, out var bottomRight);
            ink.text = value;
            ink.color = color;
            ink.SetCorners(topLeft, topRight, bottomLeft, bottomRight);
        }

        private Rect DisplayRect() => View.TryGetComponent<ReadablePixelCanvas>(out var pixels) && pixels.TryGetDisplayRect(out var rect)
            ? rect : View.pixelRect;

        private Vector2 Project(Vector2 uv)
        {
            var world = sheet.TransformPoint(new Vector3((uv.x - .5f) * paperSize.x, .002f, (.5f - uv.y) * paperSize.y));
            var position = View.WorldToViewportPoint(world);
            var display = DisplayRect();
            return display.min + Vector2.Scale(new Vector2(position.x, position.y), display.size);
        }

        private Vector2? PaperPointer()
        {
            if (Mouse.current == null) return null;
            var display = DisplayRect();
            var cursor = Mouse.current.position.ReadValue();
            if (!display.Contains(cursor)) return null;
            var ray = View.ViewportPointToRay((cursor - display.min) / display.size);
            var plane = new Plane(sheet.up, sheet.position);
            if (!plane.Raycast(ray, out var distance)) return null;
            var point = sheet.InverseTransformPoint(ray.GetPoint(distance));
            return new Vector2(.5f + point.x / paperSize.x, .5f - point.z / paperSize.y);
        }

        private bool IsPressing => pressAt >= 0 && Time.unscaledTime - pressAt < .50f;

        private void PresentProps(CargoSnapshot cargo)
        {
            bool stamped = cargo.ManifestStage == PaperManifestStage.Stamped;
            if (seenGeneration == cargo.Generation && seenStage == PaperManifestStage.Draft && stamped)
                pressAt = Time.unscaledTime;
            if (seenGeneration == cargo.Generation && seenStage != PaperManifestStage.Accepted &&
                cargo.ManifestStage == PaperManifestStage.Accepted)
                receiptAt = Time.unscaledTime;
            seenGeneration = cargo.Generation;
            seenStage = cargo.ManifestStage;
            float clock = Time.unscaledTime - pressAt;
            bool pressing = pressAt >= 0 && clock < .32f;
            if (stamp)
            {
                float pressure = pressing ? Mathf.Sin(clock / .32f * Mathf.PI) : 0;
                var contact = stampContact ? stamp.parent.InverseTransformPoint(stampContact.position) : stampRest + Vector3.down * .08f;
                stamp.localPosition = Vector3.Lerp(stampRest, contact, pressure);
            }
            if (sheetSeal) sheetSeal.SetActive(cargo.ManifestStage != PaperManifestStage.Draft &&
                (!IsPressing || clock >= .115f));
            sheet.gameObject.SetActive(cargo.ManifestStage == PaperManifestStage.Draft || IsPressing);
            if (receipt)
            {
                bool receiving = receiptAt >= 0 && cargo.ManifestStage == PaperManifestStage.Accepted;
                float received = Mathf.Clamp01((Time.unscaledTime - receiptAt) / .65f);
                receipt.SetActive(receiving && received < 1);
                receipt.transform.localPosition = receiptRest + Vector3.forward * Mathf.Lerp(-.195f, .36f,
                    Mathf.SmoothStep(0, 1, received));
            }
            UpdateCarriedPaper(stamped && !IsPressing ? cargo.ManifestHolder : ulong.MaxValue);
        }

        private void UpdateCarriedPaper(ulong holder)
        {
            if (shownHolder == holder && carried || holder == ulong.MaxValue && !carried) return;
            if (carried) Destroy(carried.gameObject);
            carried = null;
            shownHolder = holder;
            if (holder == ulong.MaxValue) return;

            var network = NetworkManager.Singleton;
            Transform owner = null;
            if (!network || !network.IsListening) owner = level.LocalManifestActor;
            else
                foreach (var playerObject in network.SpawnManager.SpawnedObjectsList)
                    if (playerObject.IsPlayerObject && playerObject.OwnerClientId == holder)
                    {
                        owner = playerObject.transform;
                        break;
                    }
            if (!owner) return;
            var body = owner.GetComponent<SkeletonBody>();
            var hands = owner.GetComponent<ItemHands>();
            bool local = !network || !network.IsListening || network.LocalClientId == holder;
            Transform anchor = local && owner.TryGetComponent<ConveyorPlayerInteraction>(out var interactor)
                ? interactor.ViewCamera?.transform : hands && hands.Held ? body?.Socket(SkeletonSlot.LeftArm) : body?.Grip;
            if (!anchor) return;

            carried = Instantiate(sheet, anchor);
            carried.name = "Carried manifest";
            foreach (var collider in carried.GetComponentsInChildren<Collider>(true)) Destroy(collider);
            carried.localScale = Vector3.one * .62f;
            carried.localPosition = local ? new Vector3(-.30f, -.27f, .62f) : new Vector3(.06f, -.03f, .10f);
            carried.localRotation = Quaternion.Euler(local ? -42f : 15f, local ? -8f : 0f, local ? 14f : 20f);
            carried.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            CloseWindow();
            if (carried) Destroy(carried.gameObject);
            carried = null;
        }

        private void OnDestroy() => hint?.Dispose();
    }
}
