using Bindings = DarkFantasy.UI.ControlBindings;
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
        [SerializeField, Min(640f)] private float referenceWidth = 1120f;
        [SerializeField, Min(400f)] private float referenceHeight = 630f;
        [SerializeField] private Font equipmentFont;
        [Header("Ashen cabinet")]
        [SerializeField] private Color panelColor = new Color(.035f, .032f, .030f, .48f);
        [SerializeField] private Color boneColor = new Color(.82f, .79f, .70f);
        [SerializeField] private Color mutedColor = new Color(.48f, .46f, .42f);
        [SerializeField] private Color ruleColor = new Color(.46f, .43f, .38f);
        [SerializeField] private Color selectionColor = new Color(.072f, .063f, .050f, .96f);
        [Header("Paperdoll layout")]
        [SerializeField] private float bodyAxis = 440f;
        [SerializeField, Min(100)] private float columnDistance = 170f;
        [SerializeField, Min(0)] private float inventoryGap = 16f;
        private float InventoryShift => inventoryOpen && inventory != null ?
            EquipmentHudLayout.DrawerShift(inventory.anchoredPosition.x + inventory.rect.width, inventoryGap, bodyAxis - columnDistance - 42) : 0f;
        private float LayoutWidth => referenceWidth + InventoryShift;
        private static readonly string[] StatNames = { "Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma" };
        private const float HeadingSidePadding = 24f;
        private const string Glyphs = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,:;!?+−-—–·/()[]<>«»%#…‹›•";
        private static readonly int[] FontSizes = { 10, 11, 12, 14, 15, 16, 21, 23, 25 };
        private float prewarmedScale = -1;
        private readonly Button[] cellButtons = new Button[EquipmentHudLayout.CellCount];
        private readonly Image[] cellIcons = new Image[EquipmentHudLayout.CellCount];
        private readonly Text[] cellCaptions = new Text[EquipmentHudLayout.CellCount];
        private readonly Image[] activeMarks = new Image[2];
        private readonly Text[] totalLabels = new Text[6];
        private Canvas canvas;
        private CanvasScaler scaler;
        private CanvasGroup group, detailsGroup;
        private RectTransform frame, loadout, rightPanel, inventory, ownedArea, ownedContent, headingTab, portraitViewport;
        private RectTransform detailWash, portraitFrame, itemDivider, itemBonuses;
        private Text heading;
        private Text itemName, itemState, description, status, portraitEmpty, inventoryTitle, inventoryCount, emptyInventory;
        private Image itemIcon;
        private RawImage worldImage, characterImage;
        private Image shade;
        private EquipmentBackdropGraphic backdrop;
        private EquipmentGroundShadowGraphic groundShadow;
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
        public Vector2 PortraitLogicalSize => portraitViewport ? portraitViewport.rect.size : new Vector2(308, EquipmentHudLayout.OverviewPortraitHeight);
        public float SubjectViewportX => canvas == null || Screen.width <= 0 ? .5f :
            (Screen.width * .5f + (frame.anchoredPosition.x + bodyAxis + InventoryShift - LayoutWidth * .5f) * canvas.scaleFactor) / Screen.width;
        public float SubjectViewportWidth => canvas == null || Screen.width <= 0 ? .2f :
            Mathf.Clamp((columnDistance * 2 - 84) * canvas.scaleFactor / Screen.width, .1f, .4f);

        public void Build(Action onClose)
        {
            if (canvas != null) return;
            if (equipmentFont == null) equipmentFont = Resources.Load<Font>("Fonts/PTSerif-Equipment");
            if (equipmentFont == null) equipmentFont = Resources.Load<Font>("Fonts/PTSerif-Regular");
            if (equipmentFont == null) equipmentFont = MenuUi.Font;
            PrewarmFont(Mathf.Max(.1f, Mathf.Min(Screen.width / referenceWidth, Screen.height / referenceHeight)));
            MenuUi.EnsureEventSystem();
            canvas = MenuUi.Canvas("Equipment Window", transform, 60);
            scaler = canvas.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            worldImage = UiLayout.At<RawImage>("ModelViewport",canvas.transform,"Live hub background",Vector2.zero,Vector2.zero);
            MenuUi.Stretch(worldImage.rectTransform); worldImage.raycastTarget = false; worldImage.gameObject.SetActive(false);
            shade = MenuUi.Panel(canvas.transform, "Backdrop", Vector2.zero, Vector2.zero, new Color(.015f, .02f, .025f, .52f));
            MenuUi.Stretch(shade.rectTransform); shade.raycastTarget = true;
            backdrop = UiLayout.At<EquipmentBackdropGraphic>("EquipmentBackdrop",canvas.transform,"Location vignette",Vector2.zero,Vector2.zero);
            MenuUi.Stretch(backdrop.rectTransform); backdrop.raycastTarget = false;
            frame = At(canvas.transform, "Ashen Cabinet", 0, 0, referenceWidth, referenceHeight);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f);
            headingTab = Cloth(frame, "Cloth title tab", 40, 28, 218, 43, "EquipmentTitleB");
            heading = Label(headingTab, "Equipment heading",
                UiLanguage.Text("Э К И П И Р О В К А", "E Q U I P M E N T"), 21, 0, 0, 218, 43, boneColor);
            heading.alignment = TextAnchor.MiddleCenter;
            heading.horizontalOverflow = HorizontalWrapMode.Overflow;
            MenuUi.Stretch(heading.rectTransform);
            heading.rectTransform.offsetMin = new Vector2(HeadingSidePadding, 0);
            heading.rectTransform.offsetMax = new Vector2(-HeadingSidePadding, 0);
            loadout = At(frame, "Character equipment", 20, 0, 740, 570);
            float axis = bodyAxis - 20;
            float left = axis - columnDistance - 32, right = axis + columnDistance - 32;
            groundShadow = UiLayout.At<EquipmentGroundShadowGraphic>("EquipmentShadow",loadout,"Portrait grounding shadow",new Vector2(130,18),new Vector2(axis-65,-496));
            portraitViewport = At(loadout, "Character portrait viewport", axis - 154, 100, 308, 440);
            // The render texture already clips the portrait. A second Canvas scissor is unnecessary.
            characterImage = UiLayout.At<RawImage>("ModelViewport",portraitViewport,"Actual character portrait",new Vector2(308,440),Vector2.zero);
            MenuUi.Stretch(characterImage.rectTransform);
            characterImage.raycastTarget = false; characterImage.gameObject.SetActive(false);
            Cloth(loadout, "Clothing cloth", left - 5, 176, 74, 320, "EquipmentColumnB");
            Cloth(loadout, "Equipment cloth", right - 5, 176, 74, 242, "EquipmentColumnB");
            for (int i = 0; i < 4; i++) BuildCell((EquipmentHudCell)(i + 2), left, 185 + i * 78, 64, 68);
            BuildCell(EquipmentHudCell.Amulet, right, 185, 64, 68);
            BuildCell(EquipmentHudCell.HandPrimary, right, 263, 64, 68);
            BuildCell(EquipmentHudCell.HandReserve, right, 341, 64, 68);
            rightPanel = At(frame, "Item details", 800, 185, 300, 358);
            // Keep unmasked details out of the chooser's clipped Canvas batches.
            var detailCanvas = rightPanel.gameObject.AddComponent<Canvas>();
            detailCanvas.overrideSorting = true; detailCanvas.sortingOrder = canvas.sortingOrder + 1;
            detailCanvas.overridePixelPerfect = true; detailCanvas.pixelPerfect = false;
            detailsGroup = rightPanel.gameObject.AddComponent<CanvasGroup>();
            rightPanel.gameObject.AddComponent<GraphicRaycaster>();
            var wash = UiLayout.At<Image>("Icon", rightPanel, "Detail wash", new Vector2(300, 358), Vector2.zero);
            wash.color = new Color(.012f, .015f, .019f, .28f); wash.raycastTarget = false;
            detailWash = wash.rectTransform;
            portraitFrame = Border(rightPanel, "Portrait frame", 0, 0, 300, 50, ruleColor * .6f, 1);
            itemIcon = Icon(rightPanel, "Item portrait", 105, -12, 90, 74);
            CenterAspectImage(itemIcon);
            portraitEmpty = Label(rightPanel, "No item portrait", "No item", 15, 0, 10, 300, 30, mutedColor);
            portraitEmpty.alignment = TextAnchor.MiddleCenter;
            itemName = Label(rightPanel, "Item name", "Head", 25, 8, 63, 284, 38, boneColor);
            itemDivider = Rule(rightPanel, "Item divider", 8, 104, 284);
            itemState = Label(rightPanel, "Equipped state", "", 15, 8, 108, 284, 25, mutedColor);
            description = Label(rightPanel, "Description", "", 14, 8, 139, 284, 52, mutedColor);
            itemBonuses = UiLayout.At("Container", rightPanel, "Item bonuses", new Vector2(300, 358), Vector2.zero);
            Rule(itemBonuses, "Stat divider", 8, 198, 284);
            Label(itemBonuses, "Stat heading", "ITEM BONUSES", 16, 8, 203, 284, 28, boneColor);
            for (int i = 0; i < totalLabels.Length; i++)
            {
                Label(itemBonuses, "Stat " + i, StatNames[i], 14, 12, 233 + i * 19, 235, 25, boneColor);
                totalLabels[i] = Label(itemBonuses, "Total " + i, "—", 14, 257, 233 + i * 19, 35, 25, boneColor);
                totalLabels[i].alignment = TextAnchor.MiddleRight;
                Rule(itemBonuses, "Stat rule " + i, 8, 253 + i * 19, 284);
            }
            action = Button(rightPanel, "Equipment action", "EQUIP", 8, 363, 284, 28, ApplySelected);
            inventory = Cloth(frame, "Slot inventory", 24, 110, 300, 440);
            back = Button(inventory, "Back to equipment", "‹ Back", 20, 20, 100, 28, () => Back());
            back.GetComponentInChildren<Text>().fontSize = 14;
            inventoryTitle = Label(inventory, "Inventory category", "HEAD", 21, 20, 62, 260, 32, boneColor);
            inventoryCount = Label(inventory, "Inventory count", "", 14, 20, 98, 260, 26, mutedColor);
            Rule(inventory, "Inventory divider", 20, 132, 260);
            ownedArea = At(inventory, "Owned items viewport", 20, 146, 260, 266);
            ownedContent = Scroll(ownedArea, "Owned items");
            emptyInventory = Label(inventory, "Empty inventory", "No suitable items yet.", 16, 24, 210, 252, 100, mutedColor);
            emptyInventory.alignment = TextAnchor.MiddleCenter;
            inventory.gameObject.SetActive(false);
            status = Label(frame, "Window status", "", 14, 42, 600, 760, 25, boneColor);
            close = Button(frame, "Close", $"{Bindings.Name(Bindings.KeyFor(Bindings.Action.Back, UnityEngine.InputSystem.Key.Escape))} — close", 880, 598, 200, 26, () => { if (!Back()) onClose?.Invoke(); });
            close.targetGraphic.color = Color.clear;
            close.transform.Find("Frame").gameObject.SetActive(false);
            close.GetComponentInChildren<Text>().fontSize = 14;
            close.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleRight;
            LayoutWindow();
        }
        private void BuildCell(EquipmentHudCell cell, float x, float y, float width, float height)
        {
            int i = (int)cell;
            var button = Button(loadout, "Cell " + cell, "", x, y, width, height, () => OpenInventory(cell), showFrame: false);
            cellButtons[i] = button;
            Cloth(button.transform, "Canvas pocket", 0, 0, width, height, "EquipmentPocketB").SetAsFirstSibling();
            var icon = Icon(button.transform, "Item icon", 7, 4, width - 14, cell == EquipmentHudCell.HandReserve ? height - 8 : height - 24);
            CenterAspectImage(icon); cellIcons[i] = icon;
            if (cell != EquipmentHudCell.HandReserve)
            {
                var captionBand = Icon(button.transform, "Slot caption band", 1, height - 20, width - 2, 19);
                captionBand.color = new Color(.012f, .011f, .010f, .32f); captionBand.raycastTarget = false;
            }
            cellCaptions[i] = Label(button.transform, "Slot label", cell == EquipmentHudCell.HandReserve ? "" : SlotLabel(cell), 11, 2, height - 20, width - 4, 20, boneColor);
            cellCaptions[i].alignment = TextAnchor.MiddleCenter;
            var focusFrame = UiPrefabLibrary.Require<EquipmentFrameGraphic>(button.transform, "Focus frame");
            focusFrame.Configure(Color.clear, 1f, 0f, false);
            focusFrame.rectTransform.offsetMin = new Vector2(2, 2);
            focusFrame.rectTransform.offsetMax = new Vector2(-2, -2);
            focusFrame.transform.SetAsLastSibling();
            if (i < 2)
            {
                activeMarks[i] = Icon(button.transform, "Active hand", 8, height - 21, width - 16, .5f);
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
            if (selectedCell != cell || inspectedCell != cell) UiAudio.Play(UiCue.Select, .18f);
            selectedCell = inspectedCell = cell; inspectedId = EquippedId(cell); RenderSelection();
        }
        public void OpenInventory(EquipmentHudCell cell)
        {
            if (data == null || !EquipmentHudLayout.IsValid(cell)) return;
            if (selectedCell != cell || !inventoryOpen) UiAudio.Play(UiCue.Select, .18f);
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
            UiAudio.Play(UiCue.Back, .2f);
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
            groundShadow.gameObject.SetActive(!inventoryOpen);
            for (int i = 0; i < cellButtons.Length; i++)
            {
                var cell = (EquipmentHudCell)i;
                cellButtons[i].gameObject.SetActive(true);
                cellIcons[i].sprite = IconFor(cell); cellIcons[i].color = Color.white;
                cellIcons[i].gameObject.SetActive(cellIcons[i].sprite != null);
                cellButtons[i].GetComponent<UiWidgetStates>().Apply(cell==selectedCell?UiWidgetState.Selected:UiWidgetState.Normal);
                if (i < 2)
                {
                    cellCaptions[i].text = i == 1 ? "" : SlotLabel(cell);
                    activeMarks[i].gameObject.SetActive(data.Hands[i].Occupied && data.ActiveHand == i);
                }
            }
            RenderCard(); RenderCandidates();
            string back = Bindings.Name(Bindings.Back);
            string submit = Bindings.Name(Bindings.MenuConfirm);
            string equipment = DarkFantasy.Castle.CastleControls.Name(DarkFantasy.Castle.CastleControls.EquipmentKey);
            status.text = data.Error ?? (data.Pending ? "Applying changes…" : !data.Ready ? "Loading equipment…" : data.Result ??
                (inventoryOpen ? UiLanguage.Text($"{submit} — осмотреть", $"{submit} — inspect")
                    : UiLanguage.Text($"{submit} — открыть слот", $"{submit} — open slot")));
            close.GetComponentInChildren<Text>().text = inventoryOpen ? UiLanguage.Text($"{back} — назад", $"{back} — back")
                : UiLanguage.Text($"{equipment} / {back} — закрыть", $"{equipment} / {back} — close");
        }
        private void RenderCard()
        {
            bool isHand = EquipmentHudLayout.IsHand(inspectedCell);
            var item = InspectedItem(); var hand = isHand ? data.Hands[(int)inspectedCell] : default;
            bool occupied = isHand ? hand.Occupied : item.Id != 0;
            bool compact = !occupied || (isHand && !inventoryOpen);
            itemName.text = occupied ? (isHand ? hand.Name : item.Name) : SlotLabel(inspectedCell);
            itemState.text = !data.Ready ? UiLanguage.Text("Загрузка экипировки…", "Loading equipment…")
                : !occupied ? UiLanguage.Text("Слот пуст", "Slot is empty")
                : isHand ? (data.ActiveHand == (int)inspectedCell ? UiLanguage.Text("В руке", "Held in hand") : UiLanguage.Text("Неактивный предмет", "Inactive item"))
                : item.Equipped ? UiLanguage.Text("Надето", "Equipped") : UiLanguage.Text("В инвентаре", "In inventory");
            description.text = occupied ? (isHand ? hand.Description : item.Description) ?? "" : "";
            description.gameObject.SetActive(!compact && !string.IsNullOrEmpty(description.text));
            itemIcon.sprite = compact ? null : isHand ? handIcon?.Invoke((int)inspectedCell) : equipmentIcon?.Invoke(item.Id);
            itemIcon.color = Color.white; itemIcon.gameObject.SetActive(itemIcon.sprite != null);
            portraitEmpty.text = occupied ? "No model attached" : "No item";
            portraitEmpty.gameObject.SetActive(!compact && itemIcon.sprite == null);
            portraitFrame.gameObject.SetActive(!compact);
            itemBonuses.gameObject.SetActive(occupied && !isHand);
            SetRect(detailWash, 0, compact ? 49 : 0, 300, compact ? 86 : 358);
            SetRect(itemName.rectTransform, 8, compact ? 53 : 63, 284, 38);
            itemDivider.anchoredPosition = new Vector2(8, compact ? -93 : -104);
            SetRect(itemState.rectTransform, 8, compact ? 96 : 108, 284, 25);
            for (int i = 0; i < totalLabels.Length; i++)
                totalLabels[i].text = !isHand && item.Id != 0 && i < item.Modifiers.Length ? Signed(item.Modifiers[i]) : "—";
            bool sameCategory = !inventoryOpen || EquipmentHudLayout.IsHand(selectedCell) == isHand &&
                (isHand || EquipmentHudLayout.TryEquipmentSlot(selectedCell, out var slot) && item.Slot == slot);
            bool available = isHand ? data.ActiveHand != (int)inspectedCell && hand.CanActivate : item.Id != 0;
            action.GetComponentInChildren<Text>().text = data.Pending ? "APPLYING…" : isHand ? "TAKE IN HAND" : item.Equipped ? "UNEQUIP" : "EQUIP";
            action.interactable = data.CanEdit && available && sameCategory;
            action.gameObject.SetActive(available && sameCategory);
        }
        private void RenderCandidates()
        {
            inventory.gameObject.SetActive(inventoryOpen);
            if (!inventoryOpen) return;
            string previous = CurrentSelectionName();
            Clear(ownedContent);
            inventoryTitle.text = EquipmentHudLayout.IsHand(selectedCell) ? "ITEMS IN HAND" : EquipmentHudLayout.Name(selectedCell).ToUpperInvariant();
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
            inventoryCount.text = count + (count == 1 ? " item" : " items");
            emptyInventory.gameObject.SetActive(count == 0);
            ownedArea.gameObject.SetActive(count != 0);
            RestoreSelection(previous);
        }
        private void Candidate(string name, string title, Sprite icon, bool equipped, bool selected, Action inspect)
        {
            const float width = 260, height = 76;
            var button = Button(ownedContent, name, "", 0, 0, width, height, () =>
            {
                if (!selected) UiAudio.Play(UiCue.Select, .18f);
                inspect?.Invoke();
            });
            button.GetComponent<LayoutElement>().preferredHeight = height;
            button.GetComponent<UiWidgetStates>().Apply(selected?UiWidgetState.Selected:UiWidgetState.Normal);
            var image = Icon(button.transform, "Candidate model", 8, 7, 54, 60);
            image.sprite = icon; CenterAspectImage(image); image.gameObject.SetActive(icon != null);
            var label = Label(button.transform, "Candidate name", title, 15, 74, 9, 176, 44, boneColor);
            label.alignment = TextAnchor.MiddleLeft;
            if (equipped) Label(button.transform, "Equipped marker", "In use", 11, 74, 52, 176, 20, mutedColor);
            if (selected) Border(button.transform, "Inspected item", 0, 0, width, height, boneColor, 1);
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
            shade.color = new Color(.008f, .011f, .016f, texture != null ? .52f : .94f);
        }
        public void SetPortraitTexture(Texture texture)
        {
            if (characterImage == null) return;
            characterImage.texture = texture; characterImage.gameObject.SetActive(texture != null);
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
            // An independently sorted Canvas stops parent raycast-filter traversal.
            detailsGroup.interactable = detailsGroup.blocksRaycasts = value; detailsGroup.alpha = value ? 1 : 0;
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
            SetRect(loadout, 20 + shift, 0, 740, 570);
            SetRect(rightPanel, 800 + shift, 185, 300, 358);
            float fit = Mathf.Min(width / LayoutWidth, height / referenceHeight);
            float scale = fit >= 2 ? Mathf.Floor(fit) : Mathf.Max(.1f, fit);
            scaler.scaleFactor = canvas.scaleFactor = scale;
            PrewarmFont(scale);
            var screenRect = new Rect((LayoutWidth - width / scale) * .5f - 20 - shift, 0, width / scale, height / scale);
            var portraitRect = EquipmentHudLayout.PortraitViewport(bodyAxis - 20, screenRect, referenceHeight);
            SetRect(portraitViewport, portraitRect.x, portraitRect.y, portraitRect.width, portraitRect.height);
            // The drawer changes the composition width, but title/help stay anchored to the safe screen.
            float outerLeft = (LayoutWidth - width / scale) * .5f;
            float outerTop = (referenceHeight - height / scale) * .5f;
            float inset = width * .04f / scale;
            float headingY = outerTop + height * .055f / scale;
            float footerY = outerTop + height * .93f / scale;
            float headingWidth = Mathf.Max(218f, Mathf.Ceil(heading.preferredWidth) + 2 * HeadingSidePadding);
            SetRect(headingTab, outerLeft + inset, headingY, headingWidth, 43);
            SetRect(status.rectTransform, outerLeft + inset, footerY, 760 + shift, 25);
            SetRect(close.GetComponent<RectTransform>(), outerLeft + width / scale - inset - 200, footerY, 200, 26);
            frame.anchoredPosition = safe.width > 0 && safe.height > 0
                ? new Vector2(Mathf.Round((safe.center.x - Screen.width * .5f) / scale), Mathf.Round((safe.center.y - Screen.height * .5f) / scale)) : Vector2.zero;
            if (backdrop != null)
            {
                float y = frame.anchoredPosition.y + referenceHeight * .5f;
                float lower = .5f + (y - 585) * scale / Mathf.Max(1, Screen.height);
                float upper = .5f + (y - 65) * scale / Mathf.Max(1, Screen.height);
                backdrop.SetFrame(SubjectViewportX, lower, upper);
            }
        }
        private static string Signed(int value) => value.ToString("+0;-0;0");
        private static string SlotLabel(EquipmentHudCell cell)
            => UiLanguage.Text(cell switch
            {
                EquipmentHudCell.Head => "Голова",
                EquipmentHudCell.Torso => "Тело",
                EquipmentHudCell.HandPrimary or EquipmentHudCell.HandReserve => "Рука",
                EquipmentHudCell.Amulet => "Амулет",
                EquipmentHudCell.Bracers => "Наручи",
                EquipmentHudCell.Pants => "Штаны",
                _ => EquipmentHudLayout.Name(cell)
            }, cell == EquipmentHudCell.HandPrimary ? "Hand" : EquipmentHudLayout.Name(cell));
        private void PrewarmFont(float scale)
        {
            if (!equipmentFont || !equipmentFont.dynamic || Mathf.Approximately(prewarmedScale, scale)) return;
            prewarmedScale = scale;
            // Build the atlas before labels draw; late glyph packing can leave other labels with stale UVs.
            foreach (int size in FontSizes)
            {
                equipmentFont.RequestCharactersInTexture(Glyphs, size, FontStyle.Normal);
                equipmentFont.RequestCharactersInTexture(Glyphs, Mathf.Max(1, Mathf.FloorToInt(size * scale)), FontStyle.Normal);
                equipmentFont.RequestCharactersInTexture(Glyphs, Mathf.Max(1, Mathf.RoundToInt(size * scale)), FontStyle.Normal);
                equipmentFont.RequestCharactersInTexture(Glyphs, Mathf.Max(1, Mathf.CeilToInt(size * scale)), FontStyle.Normal);
            }
            if (canvas != null)
                foreach (var label in canvas.GetComponentsInChildren<Text>(true))
                { label.cachedTextGenerator.Invalidate(); label.SetVerticesDirty(); }
        }
        private static void CenterAspectImage(Image image)
        {
            var rect = image.rectTransform;
            // Unity fits aspect-preserved sprites around the pivot, so top-left pivots shift narrow icons.
            rect.anchoredPosition += Vector2.Scale(rect.sizeDelta, new Vector2(.5f, -.5f));
            rect.pivot = Vector2.one * .5f;
            image.preserveAspect = true; image.raycastTarget = false;
        }
        private static Image Icon(Transform parent,string name,float x,float y,float width,float height)
            => UiLayout.At<Image>("Icon",parent,name,new Vector2(width,height),new Vector2(x,-y));
        private static RectTransform At(Transform parent, string name, float x, float y, float width, float height)
            => MenuUi.Rect(name, parent, new Vector2(width, height), new Vector2(x, -y));
        private static void SetRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(Mathf.Round(x), -Mathf.Round(y));
            rect.sizeDelta = new Vector2(Mathf.Round(width), Mathf.Round(height));
        }
        internal static Sprite ClothBacking => Resources.Load<Sprite>("UI/Cloth/Backing");
        internal static float ClothBorderScale(Sprite sprite) => Mathf.Max(sprite.border.x, sprite.border.y) / 12f;

        private static RectTransform Cloth(Transform parent, string name, float x, float y, float width, float height,
            string prefab = "EquipmentCloth")
            => UiLayout.At(prefab, parent, name, new Vector2(width, height), new Vector2(x, -y));
        private RectTransform Rule(Transform parent, string name, float x, float y, float width)
        {
            var image = UiLayout.At<Image>("Icon",parent,name,new Vector2(width,.5f),new Vector2(x,-y));
            image.color = ruleColor; image.raycastTarget = false; return image.rectTransform;
        }
        private RectTransform Border(Transform parent, string name, float x, float y, float width, float height, Color color, float thickness)
        {
            var root = UiLayout.At("EquipmentFrame",parent,name,new Vector2(width,height),new Vector2(x,-y));
            var graphic = root.GetComponent<EquipmentFrameGraphic>();
            graphic.Configure(color, thickness * .5f, 0, false);
            return root;
        }
        private Text Label(Transform parent, string name, string text, int size,
            float x, float y, float width, float height, Color color)
        {
            var label = UiLayout.Text("Equipment"+size,parent,name,text,new Vector2(width,height),new Vector2(x,-y));
            label.color=color;
            label.supportRichText = false; label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }
        private Button Button(Transform parent, string name, string text, float x, float y,
            float width, float height, Action command, bool showFrame = true)
        {
            var button=UiLayout.At<Button>("EquipmentButton",parent,name,new Vector2(width,height),new Vector2(x,-y));
            var image=button.GetComponent<Image>();image.color=panelColor;button.transition=Selectable.Transition.ColorTint;
            if (showFrame)
            {
                var border = Border(button.transform, "Frame", 0, 0, width, height, ruleColor, 1);
                MenuUi.Stretch(border);
            }
            var label=UiPrefabLibrary.Require<Text>(button.transform,"Label");label.text=text;label.color=boneColor;
            label.rectTransform.offsetMin=new Vector2(5,2);label.rectTransform.offsetMax=new Vector2(-5,-2);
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
            var region=UiPrefabLibrary.Instantiate("ScrollRegion",root);MenuUi.Stretch(region);
            var scroll=region.GetComponent<ScrollRect>();
            var content=UiPrefabLibrary.Instantiate("ScrollContent",scroll.viewport);scroll.content=content;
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
