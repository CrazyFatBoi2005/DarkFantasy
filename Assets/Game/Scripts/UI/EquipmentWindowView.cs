using System;
using DarkFantasy.Equipment;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    public sealed class EquipmentWindowView : MonoBehaviour
    {
        [Header("Equipment canvas")]
        [SerializeField, Min(640f)] private float referenceWidth = 800f;
        [SerializeField, Min(400f)] private float referenceHeight = 448f;
        [SerializeField] private Font equipmentFont;
        [Header("Ashen cabinet")]
        [SerializeField] private Color panelColor = new Color(.035f, .032f, .030f, .94f);
        [SerializeField] private Color boneColor = new Color(.82f, .79f, .70f);
        [SerializeField] private Color mutedColor = new Color(.48f, .46f, .42f);
        [SerializeField] private Color ruleColor = new Color(.46f, .43f, .38f);
        [SerializeField] private Color selectionColor = new Color(.072f, .063f, .050f, .96f);
        [Header("Paperdoll layout")]
        [SerializeField] private float bodyAxis = 273f;
        [SerializeField, Min(100)] private float columnDistance = 124f;
        [SerializeField, Min(0)] private float inventoryGap = 12f;
        private RectTransform ornament, headerRule, footerRule;
        private float InventoryShift => inventoryOpen && inventory != null ? inventory.rect.width + inventoryGap : 0f;
        private float LayoutWidth => referenceWidth + InventoryShift;
        private static readonly string[] StatNames = { "Сила", "Ловкость", "Телосложение", "Интеллект", "Мудрость", "Харизма" };
        private readonly Button[] cellButtons = new Button[EquipmentHudLayout.CellCount];
        private readonly Image[] cellIcons = new Image[EquipmentHudLayout.CellCount];
        private readonly Text[] cellCaptions = new Text[EquipmentHudLayout.CellCount];
        private readonly RectTransform[] selectedFrames = new RectTransform[EquipmentHudLayout.CellCount];
        private readonly Image[] activeMarks = new Image[2];
        private readonly Text[] totalLabels = new Text[6];
        private Canvas canvas;
        private CanvasScaler scaler;
        private CanvasGroup group;
        private RectTransform frame, loadout, rightPanel, inventory, ownedArea, ownedContent;
        private Text itemName, itemState, description, status, portraitEmpty, inventoryTitle, inventoryCount, emptyInventory;
        private Image itemIcon;
        private RawImage worldImage;
        private Image shade;
        private EquipmentBackdropGraphic backdrop;
        private Button action, close, back;
        private EquipmentWindowData data;
        private EquipmentHudCell selectedCell = EquipmentHudCell.Head, inspectedCell = EquipmentHudCell.Head;
        private ushort inspectedId;
        private bool initialized, focused, inventoryOpen;
        private Action<ushort> equip;
        private Action<EquipmentSlot> unequip;
        private Action<int> activateHand;
        private Func<ushort, Sprite> equipmentIcon;
        private Func<int, Sprite> handIcon;
        public EquipmentHudCell SelectedCell => selectedCell;
        public EquipmentHudCell InspectedCell => inspectedCell;
        public bool InventoryOpen => inventoryOpen;
        public EquipmentHudCell? CameraFocus => inventoryOpen ? selectedCell : (EquipmentHudCell?)null;
        public int CellCount => cellButtons.Length;
        public float SubjectViewportX => canvas == null || Screen.width <= 0 ? .5f :
            (Screen.width * .5f + (frame.anchoredPosition.x + bodyAxis + InventoryShift - LayoutWidth * .5f) * canvas.scaleFactor) / Screen.width;
        public float SubjectViewportWidth => canvas == null || Screen.width <= 0 ? .2f :
            Mathf.Clamp((columnDistance * 2 - 84) * canvas.scaleFactor / Screen.width, .1f, .4f);

        public void Build(Action onClose)
        {
            if (canvas != null) return;
            if (equipmentFont == null) equipmentFont = Resources.Load<Font>("Fonts/PTSerif-Regular");
            if (equipmentFont == null) equipmentFont = MenuUi.Font;
            MenuUi.EnsureEventSystem();
            canvas = MenuUi.Canvas("Equipment Window", transform, 60);
            scaler = canvas.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            worldImage = At(canvas.transform, "Live hub background", 0, 0, 0, 0).gameObject.AddComponent<RawImage>();
            MenuUi.Stretch(worldImage.rectTransform); worldImage.raycastTarget = false; worldImage.gameObject.SetActive(false);
            shade = MenuUi.Panel(canvas.transform, "Backdrop", Vector2.zero, Vector2.zero, new Color(.015f, .02f, .025f, .52f));
            MenuUi.Stretch(shade.rectTransform); shade.raycastTarget = true;
            backdrop = At(canvas.transform, "Location vignette", 0, 0, 0, 0).gameObject.AddComponent<EquipmentBackdropGraphic>();
            MenuUi.Stretch(backdrop.rectTransform); backdrop.raycastTarget = false;
            frame = At(canvas.transform, "Ashen Cabinet", 0, 0, referenceWidth, referenceHeight);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f);
            var surround = At(frame, "Gothic cabinet surround", 0, 0, referenceWidth, referenceHeight);
            MenuUi.Stretch(surround);
            surround.gameObject.AddComponent<EquipmentGothicGraphic>().Configure(ruleColor, false);
            Label(frame, "Equipment heading", "ЭКИПИРОВКА", 22, 32, 8, 500, 34, boneColor);
            headerRule = Rule(frame, "Header rule", 220, 32, 562);
            loadout = At(frame, "Character equipment", 18, 50, 510, 346);
            float axis = bodyAxis - 18;
            float left = axis - columnDistance - 32, right = axis + columnDistance - 32;
            var arch = At(loadout, "Character pointed arch", axis - 91, 3, 182, 337);
            arch.gameObject.AddComponent<EquipmentGothicGraphic>().Configure(ruleColor * .72f, true);
            ornament = At(loadout, "Equipment headings", 0, 0, 510, 346);
            var leftTitle = Label(ornament, "Clothing heading", "ОБЛАЧЕНИЕ", 9, left - 20, 3, 104, 18, mutedColor);
            var rightTitle = Label(ornament, "Equipment heading", "СНАРЯЖЕНИЕ", 9, right - 20, 3, 104, 18, mutedColor);
            leftTitle.alignment = rightTitle.alignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < 4; i++) BuildCell((EquipmentHudCell)(i + 2), left, 24 + i * 76, 64, 68);
            BuildCell(EquipmentHudCell.Amulet, right, 24, 64, 68);
            BuildCell(EquipmentHudCell.HandPrimary, right, 100, 64, 68);
            BuildCell(EquipmentHudCell.HandReserve, right, 176, 64, 68);
            rightPanel = Panel(frame, "Item details", 540, 50, 242, 346);
            Border(rightPanel, "Portrait frame", 22, 8, 198, 98, ruleColor * .6f, 1);
            itemIcon = At(rightPanel, "Item portrait", 65, 8, 112, 98).gameObject.AddComponent<Image>();
            CenterAspectImage(itemIcon);
            portraitEmpty = Label(rightPanel, "No item portrait", "Нет предмета", 11, 12, 42, 218, 28, mutedColor);
            portraitEmpty.alignment = TextAnchor.MiddleCenter;
            itemName = Label(rightPanel, "Item name", "Голова", 20, 12, 110, 218, 28, boneColor);
            Rule(rightPanel, "Item divider", 12, 140, 218);
            itemState = Label(rightPanel, "Equipped state", "", 11, 12, 144, 218, 20, mutedColor);
            description = Label(rightPanel, "Description", "", 10, 12, 166, 218, 30, mutedColor);
            Rule(rightPanel, "Stat divider", 12, 198, 218);
            Label(rightPanel, "Stat heading", "БОНУСЫ ПРЕДМЕТА", 12, 12, 202, 218, 22, mutedColor);
            for (int i = 0; i < totalLabels.Length; i++)
            {
                Label(rightPanel, "Stat " + i, StatNames[i], 10, 15, 225 + i * 15, 170, 20, boneColor);
                totalLabels[i] = Label(rightPanel, "Total " + i, "—", 10, 195, 225 + i * 15, 32, 20, boneColor);
                totalLabels[i].alignment = TextAnchor.MiddleRight;
                Rule(rightPanel, "Stat rule " + i, 12, 240 + i * 15, 218);
            }
            action = Button(rightPanel, "Equipment action", "НАДЕТЬ", 12, 321, 218, 20, ApplySelected);
            inventory = Panel(frame, "Slot inventory", 18, 50, 195, 346);
            back = Button(inventory, "Back to equipment", "‹ Назад", 12, 9, 76, 22, () => Back());
            inventoryTitle = Label(inventory, "Inventory category", "ГОЛОВА", 16, 12, 40, 171, 26, boneColor);
            inventoryCount = Label(inventory, "Inventory count", "", 10, 12, 67, 171, 20, mutedColor);
            Rule(inventory, "Inventory divider", 12, 90, 171);
            ownedArea = At(inventory, "Owned items viewport", 12, 98, 171, 226);
            ownedContent = Scroll(ownedArea, "Owned items");
            emptyInventory = Label(inventory, "Empty inventory", "Подходящих предметов пока нет.", 12, 18, 125, 159, 84, mutedColor);
            emptyInventory.alignment = TextAnchor.MiddleCenter;
            inventory.gameObject.SetActive(false);
            footerRule = Rule(frame, "Footer rule", 18, 414, 764);
            status = Label(frame, "Window status", "", 10, 20, 420, 520, 20, mutedColor);
            close = Button(frame, "Close", "ESC — закрыть", 610, 420, 172, 20, () => { if (!Back()) onClose?.Invoke(); });
            LayoutWindow();
        }
        private void BuildCell(EquipmentHudCell cell, float x, float y, float width, float height)
        {
            int i = (int)cell;
            var button = Button(loadout, "Cell " + cell, "", x, y, width, height, () => OpenInventory(cell));
            cellButtons[i] = button;
            var icon = At(button.transform, "Item icon", 4, 4, width - 8, cell == EquipmentHudCell.HandReserve ? height - 8 : height - 28).gameObject.AddComponent<Image>();
            CenterAspectImage(icon); cellIcons[i] = icon;
            if (cell != EquipmentHudCell.HandReserve)
            {
                var captionBand = At(button.transform, "Slot caption band", 1, height - 20, width - 2, 19).gameObject.AddComponent<Image>();
                captionBand.color = new Color(.012f, .011f, .010f, .65f); captionBand.raycastTarget = false;
                Rule(button.transform, "Slot caption divider", 5, height - 20, width - 10);
            }
            cellCaptions[i] = Label(button.transform, "Slot label", cell == EquipmentHudCell.HandReserve ? "" : EquipmentHudLayout.Name(cell), 9, 2, height - 19, width - 4, 17, boneColor);
            cellCaptions[i].alignment = TextAnchor.MiddleCenter;
            selectedFrames[i] = Border(button.transform, "Selected", 0, 0, width, height, boneColor, 1);
            selectedFrames[i].gameObject.SetActive(false);
            if (i < 2)
            {
                activeMarks[i] = At(button.transform, "Active hand", 5, height - 22, width - 10, .5f).gameObject.AddComponent<Image>();
                activeMarks[i].color = boneColor; activeMarks[i].raycastTarget = false;
            }
        }
        public void Render(EquipmentWindowData value, Action<ushort> onEquip, Action<EquipmentSlot> onUnequip,
            Action<int> onActivateHand = null, Func<ushort, Sprite> onEquipmentIcon = null, Func<int, Sprite> onHandIcon = null)
        {
            if (canvas == null) throw new InvalidOperationException("Build the equipment view first.");
            string previous = CurrentSelectionName();
            data = value ?? new EquipmentWindowData(); equip = onEquip; unequip = onUnequip;
            activateHand = onActivateHand; equipmentIcon = onEquipmentIcon; handIcon = onHandIcon;
            if (!initialized) { inspectedCell = selectedCell; inspectedId = EquippedId(selectedCell); initialized = true; }
            RenderSelection(); LayoutWindow(); RestoreSelection(previous);
        }
        private ushort EquippedId(EquipmentHudCell cell)
            => EquipmentHudLayout.TryEquipmentSlot(cell, out var slot) && data != null && data.Ready ? data.Slots[(int)slot].Id : (ushort)0;
        public void SelectCell(EquipmentHudCell cell)
        {
            if (data == null || !EquipmentHudLayout.IsValid(cell)) return;
            selectedCell = inspectedCell = cell; inspectedId = EquippedId(cell); RenderSelection();
        }
        public void OpenInventory(EquipmentHudCell cell)
        {
            if (data == null || !EquipmentHudLayout.IsValid(cell)) return;
            selectedCell = cell; inventoryOpen = true;
            RenderSelection(); RestoreSelection(null);
        }
        public void SelectSlot(EquipmentSlot slot)
        {
            for (int i = 2; i < EquipmentHudLayout.CellCount; i++)
                if (EquipmentHudLayout.TryEquipmentSlot((EquipmentHudCell)i, out var found) && found == slot)
                { OpenInventory((EquipmentHudCell)i); return; }
        }
        public bool Back()
        {
            if (!inventoryOpen) return false;
            inventoryOpen = false; RenderSelection();
            if (focused && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(cellButtons[(int)selectedCell].gameObject);
            return true;
        }
        private EquipmentWindowItem InspectedItem()
        {
            foreach (var item in data.Owned) if (item.Id == inspectedId && item.Id != 0) return item;
            return default;
        }
        private Sprite IconFor(EquipmentHudCell cell)
        {
            if (EquipmentHudLayout.IsHand(cell)) return data.Hands[(int)cell].Occupied ? handIcon?.Invoke((int)cell) : null;
            ushort id = EquippedId(cell); return id != 0 ? equipmentIcon?.Invoke(id) : null;
        }
        private void RenderSelection()
        {
            LayoutWindow();
            ornament.gameObject.SetActive(true);
            for (int i = 0; i < cellButtons.Length; i++)
            {
                var cell = (EquipmentHudCell)i;
                cellButtons[i].gameObject.SetActive(true);
                cellIcons[i].sprite = IconFor(cell); cellIcons[i].color = Color.white;
                cellIcons[i].gameObject.SetActive(cellIcons[i].sprite != null);
                cellButtons[i].targetGraphic.color = cell == selectedCell ? selectionColor : panelColor;
                selectedFrames[i].gameObject.SetActive(cell == selectedCell);
                if (i < 2)
                {
                    cellCaptions[i].text = i == 1 ? "" : "Рука";
                    activeMarks[i].gameObject.SetActive(data.Hands[i].Occupied && data.ActiveHand == i);
                }
            }
            RenderCard(); RenderCandidates();
            status.text = data.Error ?? (data.Pending ? "Применение изменений…" : !data.Ready ? "Получаем экипировку…" : data.Result ??
                (inventoryOpen ? "Enter — осмотреть · Esc — назад" : "Enter — открыть слот · Tab / Esc — закрыть"));
            close.GetComponentInChildren<Text>().text = inventoryOpen ? "ESC — назад" : "ESC — закрыть";
        }
        private void RenderCard()
        {
            bool isHand = EquipmentHudLayout.IsHand(inspectedCell);
            var item = InspectedItem(); var hand = isHand ? data.Hands[(int)inspectedCell] : default;
            bool occupied = isHand ? hand.Occupied : item.Id != 0;
            itemName.text = occupied ? (isHand ? hand.Name : item.Name) : EquipmentHudLayout.Name(inspectedCell);
            itemState.text = !data.Ready ? "Получаем экипировку…" : !occupied ? "Слот свободен" : isHand ?
                (data.ActiveHand == (int)inspectedCell ? "Сейчас в руке" : "Неактивный предмет") : item.Equipped ? "Надето" : "В инвентаре";
            description.text = occupied ? (isHand ? hand.Description : item.Description) ?? "" : "Выберите слот, чтобы посмотреть подходящие вещи.";
            itemIcon.sprite = occupied ? (isHand ? handIcon?.Invoke((int)inspectedCell) : equipmentIcon?.Invoke(item.Id)) : null;
            itemIcon.color = Color.white; itemIcon.gameObject.SetActive(itemIcon.sprite != null);
            portraitEmpty.text = occupied ? "Модель не подключена" : "Нет предмета";
            portraitEmpty.gameObject.SetActive(itemIcon.sprite == null);
            for (int i = 0; i < totalLabels.Length; i++)
                totalLabels[i].text = !isHand && item.Id != 0 && i < item.Modifiers.Length ? Signed(item.Modifiers[i]) : "—";
            bool sameCategory = !inventoryOpen || EquipmentHudLayout.IsHand(selectedCell) == isHand &&
                (isHand || EquipmentHudLayout.TryEquipmentSlot(selectedCell, out var slot) && item.Slot == slot);
            bool available = isHand ? data.ActiveHand != (int)inspectedCell && hand.CanActivate : item.Id != 0;
            action.GetComponentInChildren<Text>().text = data.Pending ? "ПРИМЕНЕНИЕ…" : isHand ? "ВЗЯТЬ В РУКУ" : item.Equipped ? "СНЯТЬ" : "НАДЕТЬ";
            action.interactable = data.CanEdit && available && sameCategory;
            action.gameObject.SetActive(available && sameCategory);
        }
        private void RenderCandidates()
        {
            inventory.gameObject.SetActive(inventoryOpen);
            if (!inventoryOpen) return;
            string previous = CurrentSelectionName();
            Clear(ownedContent);
            inventoryTitle.text = EquipmentHudLayout.IsHand(selectedCell) ? "ПРЕДМЕТЫ В РУКЕ" : EquipmentHudLayout.Name(selectedCell).ToUpperInvariant();
            int count = 0;
            if (EquipmentHudLayout.IsHand(selectedCell))
            {
                for (int i = 0; i < data.Hands.Length; i++)
                {
                    if (!data.Hands[i].Occupied) continue;
                    int index = i; count++;
                    Candidate("Hand item " + i, data.Hands[i].Name, handIcon?.Invoke(i), data.ActiveHand == i,
                        inspectedCell == (EquipmentHudCell)i, () => { inspectedCell = (EquipmentHudCell)index; inspectedId = 0; RenderSelection(); RestoreSelection("Hand item " + index); });
                }
            }
            else if (EquipmentHudLayout.TryEquipmentSlot(selectedCell, out var slot))
                foreach (var row in data.Owned)
                {
                    if (row.Slot != slot) continue;
                    var item = row; count++;
                    Candidate("Item " + item.Id, item.Name, equipmentIcon?.Invoke(item.Id), item.Equipped,
                        inspectedCell == selectedCell && inspectedId == item.Id,
                        () => { inspectedCell = selectedCell; inspectedId = item.Id; RenderSelection(); RestoreSelection("Item " + item.Id); });
                }
            inventoryCount.text = count + " предметов";
            emptyInventory.gameObject.SetActive(count == 0);
            ownedArea.gameObject.SetActive(count != 0);
            RestoreSelection(previous);
        }
        private void Candidate(string name, string title, Sprite icon, bool equipped, bool selected, Action inspect)
        {
            var button = Button(ownedContent, name, "", 0, 0, 53, 66, inspect);
            button.targetGraphic.color = selected ? selectionColor : panelColor;
            var image = At(button.transform, "Candidate model", 4, 3, 45, 42).gameObject.AddComponent<Image>();
            image.sprite = icon; CenterAspectImage(image); image.gameObject.SetActive(icon != null);
            var label = Label(button.transform, "Candidate name", title, 9, 3, 45, 47, 21, boneColor);
            label.alignment = TextAnchor.MiddleCenter;
            if (equipped) Label(button.transform, "Equipped marker", "•", 13, 3, 0, 12, 20, boneColor);
            if (selected) Border(button.transform, "Inspected item", 0, 0, 53, 66, boneColor, 1);
        }
        private void ApplySelected()
        {
            if (data == null || !data.CanEdit || !action.IsInteractable()) return;
            if (EquipmentHudLayout.IsHand(inspectedCell)) { activateHand?.Invoke((int)inspectedCell); return; }
            var item = InspectedItem();
            if (item.Id == 0) return;
            if (item.Equipped) unequip?.Invoke(item.Slot); else equip?.Invoke(item.Id);
        }
        private string CurrentSelectionName()
        {
            var current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return current != null && canvas != null && current.transform.IsChildOf(canvas.transform) ? current.name : null;
        }
        private void RestoreSelection(string name)
        {
            if (!focused || EventSystem.current == null) return;
            if (name != null)
                foreach (var button in canvas.GetComponentsInChildren<Button>())
                    if (button.name == name && button.IsInteractable()) { EventSystem.current.SetSelectedGameObject(button.gameObject); return; }
            if (inventoryOpen)
                foreach (var candidate in ownedContent.GetComponentsInChildren<Button>())
                    if (candidate.IsInteractable()) { EventSystem.current.SetSelectedGameObject(candidate.gameObject); return; }
            EventSystem.current.SetSelectedGameObject(inventoryOpen ? back.gameObject : cellButtons[(int)selectedCell].gameObject);
        }
        public void SetWorldTexture(Texture texture)
        {
            if (worldImage == null) return;
            worldImage.texture = texture; worldImage.gameObject.SetActive(texture != null);
            shade.color = new Color(.015f, .02f, .025f, texture != null ? .12f : .52f);
        }
        public void Show(bool show)
        {
            if (canvas == null) return;
            if (show && !canvas.gameObject.activeSelf)
            {
                inventoryOpen = false;
                if (initialized) RenderSelection();
            }
            canvas.gameObject.SetActive(show);
        }
        public void SetFocused(bool value)
        {
            focused = value;
            if (group == null) return;
            group.interactable = group.blocksRaycasts = value; group.alpha = value ? 1 : 0;
            if (value) RestoreSelection(null);
        }
        private void LateUpdate() { if (canvas != null && canvas.gameObject.activeSelf) LayoutWindow(); }
        private void LayoutWindow()
        {
            var safe = Screen.safeArea;
            float width = safe.width > 0 ? safe.width : Mathf.Max(Screen.width, referenceWidth);
            float height = safe.height > 0 ? safe.height : Mathf.Max(Screen.height, referenceHeight);
            float shift = InventoryShift;
            frame.sizeDelta = new Vector2(LayoutWidth, referenceHeight);
            SetRect(loadout, 18 + shift, 50, 510, 346);
            SetRect(rightPanel, 540 + shift, 50, 242, 346);
            SetRect(headerRule, 220, 32, 562 + shift, .5f);
            SetRect(footerRule, 18, 414, 764 + shift, .5f);
            SetRect(close.GetComponent<RectTransform>(), 610 + shift, 420, 172, 20);
            status.rectTransform.sizeDelta = new Vector2(520 + shift, 20);
            float fit = Mathf.Min(width / LayoutWidth, height / referenceHeight);
            float scale = fit >= 2 ? Mathf.Floor(fit) : Mathf.Max(.1f, fit);
            scaler.scaleFactor = canvas.scaleFactor = scale;
            frame.anchoredPosition = safe.width > 0 && safe.height > 0
                ? new Vector2(Mathf.Round((safe.center.x - Screen.width * .5f) / scale), Mathf.Round((safe.center.y - Screen.height * .5f) / scale)) : Vector2.zero;
            if (backdrop != null)
            {
                float y = frame.anchoredPosition.y + referenceHeight * .5f;
                float lower = .5f + (y - 396) * scale / Mathf.Max(1, Screen.height);
                float upper = .5f + (y - 50) * scale / Mathf.Max(1, Screen.height);
                backdrop.SetFrame(SubjectViewportX, lower, upper);
            }
        }
        private static string Signed(int value) => value.ToString("+0;-0;0");
        private static void CenterAspectImage(Image image)
        {
            var rect = image.rectTransform;
            // Unity fits aspect-preserved sprites around the pivot, so top-left pivots shift narrow icons.
            rect.anchoredPosition += Vector2.Scale(rect.sizeDelta, new Vector2(.5f, -.5f));
            rect.pivot = Vector2.one * .5f;
            image.preserveAspect = true; image.raycastTarget = false;
        }
        private static RectTransform At(Transform parent, string name, float x, float y, float width, float height)
            => MenuUi.Rect(name, parent, new Vector2(width, height), new Vector2(x, -y));
        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(Mathf.Round(x), -Mathf.Round(y));
            rect.sizeDelta = new Vector2(Mathf.Round(width), Mathf.Round(height));
        }
        private RectTransform Panel(Transform parent, string name, float x, float y, float width, float height)
        {
            var image = At(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
            image.color = panelColor; image.raycastTarget = true;
            var border = Border(image.transform, "Frame", 0, 0, width, height, ruleColor, 1);
            MenuUi.Stretch(border);
            return image.rectTransform;
        }
        private RectTransform Rule(Transform parent, string name, float x, float y, float width)
        {
            var image = At(parent, name, x, y, width, .5f).gameObject.AddComponent<Image>();
            image.color = ruleColor; image.raycastTarget = false; return image.rectTransform;
        }
        private RectTransform Border(Transform parent, string name, float x, float y, float width, float height, Color color, float thickness)
        {
            var root = At(parent, name, x, y, width, height);
            var graphic = root.gameObject.AddComponent<EquipmentFrameGraphic>();
            graphic.Configure(color, thickness * .5f, 0, false);
            return root;
        }
        private Text Label(Transform parent, string name, string text, int size,
            float x, float y, float width, float height, Color color)
        {
            var label = At(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
            label.font = equipmentFont; label.text = text; label.fontSize = size; label.color = color;
            label.supportRichText = false; label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }
        private Button Button(Transform parent, string name, string text, float x, float y,
            float width, float height, Action command)
        {
            var image = At(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
            image.color = panelColor; image.raycastTarget = true;
            var border = Border(image.transform, "Frame", 0, 0, width, height, ruleColor, 1);
            MenuUi.Stretch(border);
            var label = Label(image.transform, "Label", text, 10, 5, 2, width - 10f, height - 4f, boneColor);
            MenuUi.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(5, 2);
            label.rectTransform.offsetMax = new Vector2(-5, -2);
            label.alignment = TextAnchor.MiddleLeft;
            var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.13f, 1.08f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(.45f, .45f, .45f);
            colors.fadeDuration = 0f; button.colors = colors;
            button.onClick.AddListener(() => command?.Invoke());
            return button;
        }
        private static RectTransform Scroll(RectTransform root, string name)
        {
            var viewport = At(root, name + " mask", 0, 0, 0, 0); MenuUi.Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var capture = viewport.gameObject.AddComponent<Image>(); capture.color = Color.clear; capture.raycastTarget = true;
            var content = At(viewport, name + " content", 0, 0, 0, 0);
            content.anchorMin = Vector2.up; content.anchorMax = Vector2.one;
            content.offsetMin = content.offsetMax = Vector2.zero;
            var layout = content.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(53, 66); layout.spacing = new Vector2(5, 6);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount; layout.constraintCount = 3;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 18;
            return content;
        }
        private static void Clear(Transform parent, Transform keep = null)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i);
                if (child == keep) continue;
                child.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(child.gameObject); else DestroyImmediate(child.gameObject);
            }
        }
    }
}
