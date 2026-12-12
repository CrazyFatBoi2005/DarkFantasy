using System;
using System.Collections;
using System.Linq;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;
using DarkFantasy.Equipment;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    public sealed class EquipmentWindowViewTests
    {
        private GameObject root;
        private EventSystem previousEventSystem;
        private EquipmentWindowView view;
        [UnitySetUp] public IEnumerator Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            previousEventSystem = EventSystem.current;
            root = new GameObject("Equipment view test");
            view = root.AddComponent<EquipmentWindowView>();
            view.Build(() => { });
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Object.DestroyImmediate(root);
            if (previousEventSystem == null && EventSystem.current != null) Object.DestroyImmediate(EventSystem.current.gameObject);
            if (Application.isPlaying) yield return new ExitPlayMode();
        }
        private Button Button(string name) => Array.Find(root.GetComponentsInChildren<Button>(true), button => button.name == name && button.gameObject.activeInHierarchy) ?? Array.Find(root.GetComponentsInChildren<Button>(true), button => button.name == name);
        private Text Text(string name) => Array.Find(root.GetComponentsInChildren<Text>(true), label => label.name == name);
        [UnityTest] public IEnumerator AspectPreservedHandIconAndPortraitDrawAtTheCenterOfTheirAreas()
        {
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one * .5f);
            var mesh = new Mesh();
            try
            {
                var data = new EquipmentWindowData { Ready = true, CanEdit = true };
                data.Hands[0] = new EquipmentWindowHandItem(1, "Torch", "", true, null);
                view.Render(data, _ => { }, _ => { }, null, null, _ => sprite);
                view.SelectCell(EquipmentHudCell.HandPrimary);
                view.Show(true);
                Assert.That(root.GetComponentsInChildren<Image>().Any(image => image.name == "Item portrait"), Is.False);
                view.OpenInventory(EquipmentHudCell.HandPrimary);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var icon = Button("Cell HandPrimary").GetComponentsInChildren<Image>().First(image => image.name == "Item icon");
                var portrait = root.GetComponentsInChildren<Image>().First(image => image.name == "Item portrait");
                foreach (var image in new[] { icon, portrait })
                {
                    mesh.Clear();
                    var rendered = image.canvasRenderer.GetMesh();
                    Assert.That(rendered, Is.Not.Null, image.name);
                    mesh.vertices = rendered.vertices; mesh.RecalculateBounds();
                    Assert.That(mesh.vertexCount, Is.GreaterThan(0), image.name);
                    Assert.That(Vector2.Distance(mesh.bounds.center, image.rectTransform.rect.center), Is.LessThan(.75f),
                        image.name + " must center the generated sprite geometry, including when the target is wider than the sprite.");
                }
            }
            finally { Object.DestroyImmediate(mesh); Object.DestroyImmediate(sprite); }
        }
        [Test] public void CameraFocusRequiresOpeningASlotAndReturnsToOverviewOnBackOrReopen()
        {
            view.Render(new EquipmentWindowData { Ready = true, CanEdit = true }, _ => { }, _ => { });
            view.SelectCell(EquipmentHudCell.HandPrimary);
            Assert.That(view.CameraFocus, Is.Null);
            view.OpenInventory(EquipmentHudCell.Head);
            Assert.That(view.CameraFocus, Is.EqualTo(EquipmentHudCell.Head));
            Assert.That(view.InspectedCell, Is.EqualTo(EquipmentHudCell.HandPrimary));
            view.OpenInventory(EquipmentHudCell.Pants);
            Assert.That(view.CameraFocus, Is.EqualTo(EquipmentHudCell.Pants));
            Assert.That(view.Back(), Is.True); Assert.That(view.CameraFocus, Is.Null);
            view.OpenInventory(EquipmentHudCell.Amulet);
            view.Show(false); view.Show(true);
            Assert.That(view.CameraFocus, Is.Null);
        }
        [Test] public void FocusAlsoControlsTheIsolatedDetailsCanvas()
        {
            view.Render(new EquipmentWindowData { Ready = true, CanEdit = true }, _ => { }, _ => { });
            view.SetFocused(false);
            foreach (var group in root.GetComponentsInChildren<CanvasGroup>(true))
            {
                Assert.That(group.alpha, Is.Zero);
                Assert.That(group.interactable || group.blocksRaycasts, Is.False);
            }
            view.SetFocused(true);
            foreach (var group in root.GetComponentsInChildren<CanvasGroup>(true))
                Assert.That(group.alpha == 1 && group.interactable && group.blocksRaycasts, Is.True);
        }
        [Test] public void EmptyHudHasExactlySevenRealCellsAndNoInventedEquipment()
        {
            view.Render(new EquipmentWindowData { Ready = true, CanEdit = true }, _ => Assert.Fail(), _ => Assert.Fail());
            Assert.That(Array.FindAll(root.GetComponentsInChildren<Button>(true), button => button.name.StartsWith("Cell ")).Length, Is.EqualTo(7));
            foreach (EquipmentHudCell cell in Enum.GetValues(typeof(EquipmentHudCell))) Assert.That(Button("Cell " + cell), Is.Not.Null);
            foreach (EquipmentHudCell cell in Enum.GetValues(typeof(EquipmentHudCell)))
            {
                var ghost = Button("Cell " + cell).GetComponentsInChildren<Image>(true).First(image => image.name == "Item icon");
                Assert.That(ghost.sprite, Is.Null, cell + " must not invent a model for an empty slot");
                Assert.That(ghost.gameObject.activeSelf, Is.False);
            }
            Assert.That(root.GetComponentsInChildren<EquipmentSlotGlyph>(true), Is.Empty);
            Assert.That(root.GetComponentsInChildren<TerminalText>(true), Is.Empty);
            Assert.That(Array.Exists(root.GetComponentsInChildren<Button>(true), button => button.name.StartsWith("Class ")), Is.False);
            Assert.That(Button("Equipment action").interactable, Is.False);
            Button("Cell Amulet").onClick.Invoke();
            Assert.That(view.SelectedCell, Is.EqualTo(EquipmentHudCell.Amulet));
            Assert.That(view.InventoryOpen, Is.True);
            Assert.That(Button("Cell HandReserve").GetComponentsInChildren<Text>(true).All(label => string.IsNullOrEmpty(label.text)), Is.True);
            Assert.That(Text("Equipped state").text, Is.EqualTo(UiLanguage.Text("Слот пуст", "Slot is empty")));
            Assert.That(Text("No item portrait").gameObject.activeSelf, Is.False);
            Assert.That(Text("Stat heading").gameObject.activeInHierarchy, Is.False);
            foreach (var cell in root.GetComponentsInChildren<Button>(true).Where(button => button.name.StartsWith("Cell ")))
            {
                var pocket = cell.transform.Find("Canvas pocket").GetComponent<Image>();
                Assert.That(pocket.sprite.name, Is.EqualTo("EquipmentPocketB"));
                Assert.That(pocket.raycastTarget, Is.False);
            }
        }
        [Test] public void SelectionInspectsAndOnlyTheExplicitActionMutatesAuthoritativeEquipment()
        {
            int equipped = -1, unequipped = -1;
            var data = new EquipmentWindowData { Ready = true, CanEdit = true };
            data.Slots[0] = new EquipmentWindowItem(1, EquipmentSlot.Head, "Hood", true);
            data.Owned = new[] { data.Slots[0], new EquipmentWindowItem(2, EquipmentSlot.Head, "Cap", false) };
            view.Render(data, id => equipped = id, slot => unequipped = (int)slot);
            view.SetFocused(true);
            Button("Cell Head").onClick.Invoke();
            Assert.That(equipped, Is.EqualTo(-1)); Assert.That(unequipped, Is.EqualTo(-1));
            var candidate = Button("Item 2");
            EventSystem.current.SetSelectedGameObject(candidate.gameObject);
            candidate.onClick.Invoke();
            Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("Item 2"));
            Assert.That(Text("Item name").text, Is.EqualTo("Cap"));
            Button("Equipment action").onClick.Invoke();
            Assert.That(equipped, Is.EqualTo(2)); Assert.That(unequipped, Is.EqualTo(-1));
            data.Pending = true; data.CanEdit = false;
            view.Render(data, id => equipped = id, slot => unequipped = (int)slot);
            Assert.That(Button("Equipment action").interactable, Is.False);
            equipped = -1; Button("Equipment action").onClick.Invoke();
            Assert.That(equipped, Is.EqualTo(-1));
        }
        [Test] public void HandInspectionAndActivationAreDifferentActionsAndDoNotTouchClothing()
        {
            int activated = -1;
            var data = new EquipmentWindowData { Ready = true, CanEdit = true, ActiveHand = 0 };
            data.Hands[1] = new EquipmentWindowHandItem(1, "Lantern", "A real item", true, null);
            view.Render(data, _ => Assert.Fail(), _ => Assert.Fail(), index => activated = index);
            Button("Cell HandReserve").onClick.Invoke();
            Assert.That(activated, Is.EqualTo(-1));
            Button("Hand item 1").onClick.Invoke();
            Assert.That(Text("Item name").text, Is.EqualTo("Lantern"));
            Assert.That(Text("Equipped state").text, Is.EqualTo(UiLanguage.Text("Неактивный предмет", "Inactive item")));
            Button("Equipment action").onClick.Invoke(); Assert.That(activated, Is.EqualTo(1));
            Assert.That(data.ActiveHand, Is.Zero, "The view must not optimistically change the real hand");
        }
        [Test] public void FutureItemIconAndPlainDescriptionComeFromTheProvider()
        {
            var texture = new Texture2D(2, 2);
            var icon = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * .5f);
            try
            {
                var data = new EquipmentWindowData { Ready = true, CanEdit = true };
                data.Slots[0] = new EquipmentWindowItem(1, EquipmentSlot.Head, "<b>Hood</b>", true, description: "Description from the definition");
                data.Owned = new[] { data.Slots[0] };
                view.Render(data, _ => { }, _ => { }, onEquipmentIcon: id => id == 1 ? icon : null);
                Assert.That(Text("Item name").supportRichText, Is.False);
                Assert.That(Text("Item name").text, Is.EqualTo("<b>Hood</b>"));
                Assert.That(Text("Description").text, Is.EqualTo("Description from the definition"));
                var portrait = Array.Find(root.GetComponentsInChildren<Image>(true), image => image.name == "Item portrait");
                Assert.That(portrait.sprite, Is.SameAs(icon));
                Assert.That(portrait.gameObject.activeSelf, Is.True);
            }
            finally { Object.DestroyImmediate(icon); Object.DestroyImmediate(texture); }
        }
        [Test] public void SlotInventoryFiltersItemsAndRetainsTheLastInspectedCardUntilAnotherItemIsChosen()
        {
            int equipped = 0;
            var data = new EquipmentWindowData { Ready = true, CanEdit = true };
            data.Slots[(int)EquipmentSlot.Head] = new EquipmentWindowItem(1, EquipmentSlot.Head, "Hood", true);
            data.Owned = new[] { data.Slots[0], new EquipmentWindowItem(2, EquipmentSlot.Head, "Hat", false),
                new EquipmentWindowItem(3, EquipmentSlot.Torso, "Cloak", false) };
            view.Render(data, id => equipped++, _ => { });
            view.SetFocused(true);
            Button("Cell Torso").onClick.Invoke();
            Assert.That(view.InventoryOpen, Is.True);
            Assert.That(Text("Item name").text, Is.EqualTo("Hood"));
            var candidates = root.GetComponentsInChildren<Button>().Where(button => button.name.StartsWith("Item ")).ToArray();
            Assert.That(candidates.Select(button => button.name).ToArray(), Is.EqualTo(new[] { "Item 3" }));
            Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("Item 3"));
            Assert.That(Button("Cell Head").gameObject.activeInHierarchy, Is.True);
            Button("Item 3").onClick.Invoke();
            Assert.That(Text("Item name").text, Is.EqualTo("Cloak")); Assert.That(equipped, Is.Zero);
            Assert.That(view.Back(), Is.True); Assert.That(view.InventoryOpen, Is.False);
            Assert.That(Text("Item name").text, Is.EqualTo("Cloak"));
            Button("Cell Amulet").onClick.Invoke();
            Assert.That(Text("Empty inventory").gameObject.activeInHierarchy, Is.True);
            Assert.That(Text("Item name").text, Is.EqualTo("Cloak"));
            Assert.That(Button("Equipment action").gameObject.activeInHierarchy, Is.False);
            Button("Equipment action").onClick.Invoke(); Assert.That(equipped, Is.Zero);
            Assert.That(view.Back(), Is.True); Assert.That(view.Back(), Is.False);
        }
        [Test] public void OpeningInventoryMovesTheWholePaperdollRightWithoutHidingOrCoveringAnySlot()
        {
            view.Render(new EquipmentWindowData { Ready = true, CanEdit = true }, _ => { }, _ => { });
            Canvas.ForceUpdateCanvases();
            float beforeAxis = view.SubjectViewportX;
            float titleLeft = WorldRect(Text("Equipment heading").rectTransform).xMin;
            var before = Enum.GetValues(typeof(EquipmentHudCell)).Cast<EquipmentHudCell>()
                .ToDictionary(cell => cell, cell => WorldRect(Button("Cell " + cell).GetComponent<RectTransform>()));
            view.OpenInventory(EquipmentHudCell.Head);
            Canvas.ForceUpdateCanvases();
            var browser = root.GetComponentsInChildren<RectTransform>().First(rect => rect.name == "Slot inventory");
            var details = root.GetComponentsInChildren<RectTransform>().First(rect => rect.name == "Item details");
            Rect browserRect = WorldRect(browser), detailsRect = WorldRect(details);
            Assert.That(view.SubjectViewportX, Is.GreaterThan(beforeAxis), "The real rendered actor must move with its slots.");
            Assert.That(WorldRect(Text("Equipment heading").rectTransform).xMin,
                Is.EqualTo(titleLeft).Within(8), "Only paperdoll/slots move; the title stays at the safe screen edge.");
            foreach (EquipmentHudCell cell in Enum.GetValues(typeof(EquipmentHudCell)))
            {
                var button = Button("Cell " + cell);
                Assert.That(button.gameObject.activeInHierarchy && button.interactable, Is.True, cell.ToString());
                var rect = WorldRect(button.GetComponent<RectTransform>());
                Assert.That(rect.center.x, Is.GreaterThan(before[cell].center.x), cell + " must follow the actor to the right.");
                Assert.That(rect.Overlaps(browserRect), Is.False, cell + " must remain clear of the item browser.");
                Assert.That(rect.Overlaps(detailsRect), Is.False, cell + " must remain clear of the item card.");
            }
            float axis = (WorldRect(Button("Cell Head").GetComponent<RectTransform>()).center.x
                + WorldRect(Button("Cell Amulet").GetComponent<RectTransform>()).center.x) * .5f;
            Assert.That(axis / Screen.width, Is.EqualTo(view.SubjectViewportX).Within(.002f));
            Button("Cell Torso").onClick.Invoke();
            Assert.That(Text("Inventory category").text, Is.EqualTo("BODY"), "Visible slots must switch the filtered browser.");
            Assert.That(view.Back(), Is.True);
            Canvas.ForceUpdateCanvases();
            Assert.That(view.SubjectViewportX, Is.EqualTo(beforeAxis).Within(.0001f));
            foreach (var pair in before)
                Assert.That(Vector2.Distance(WorldRect(Button("Cell " + pair.Key).GetComponent<RectTransform>()).center, pair.Value.center), Is.LessThan(.5f));
        }

        private static Rect WorldRect(RectTransform transform)
        {
            var corners = new Vector3[4]; transform.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
        [UnityTest] public IEnumerator CandidateRowsHaveReadableNamesAndScrollingRetainsAllOwnedItems()
        {
            var data = new EquipmentWindowData { Ready = true, CanEdit = true };
            data.Owned = Enumerable.Range(1, 12).Select(id => new EquipmentWindowItem((ushort)id,
                EquipmentSlot.Head, "Капюшон пепельного странника", false)).ToArray();
            view.Render(data, _ => { }, _ => { }); view.OpenInventory(EquipmentHudCell.Head);
            yield return null; Canvas.ForceUpdateCanvases();
            var candidates = root.GetComponentsInChildren<Button>().Where(button => button.name.StartsWith("Item ")).ToArray();
            Assert.That(candidates.Length, Is.EqualTo(12));
            var scroll = root.GetComponentInChildren<ScrollRect>();
            Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
            foreach (var button in candidates)
            {
                var label = button.GetComponentsInChildren<Text>().Single(text => text.name == "Candidate name");
                Assert.That(label.rectTransform.rect.width, Is.GreaterThanOrEqualTo(170));
                Assert.That(label.preferredHeight, Is.LessThanOrEqualTo(label.rectTransform.rect.height + .1f));
                Assert.That(button.GetComponent<RectTransform>().rect.width, Is.GreaterThanOrEqualTo(250));
            }
            scroll.verticalNormalizedPosition = 0; yield return null; Canvas.ForceUpdateCanvases();
            var last = WorldRect(candidates.Last().GetComponent<RectTransform>());
            Assert.That(last.Overlaps(WorldRect(scroll.viewport)), Is.True, "Last owned item must be reachable by scrolling.");
            Assert.That(candidates.Last().interactable, Is.True);
        }
        [Test] public void SerifStatRowsProduceVisibleGlyphsWithoutHeightClipping()
        {
            var data = new EquipmentWindowData { Ready = true, CanEdit = true, Characteristics = new[] { 2, -1, 0, 4, 0, 1 } };
            data.Slots[0] = new EquipmentWindowItem(1, EquipmentSlot.Head, "Hood", true, modifiers: new[] { 2, -1, 0, 4, 0, 1 });
            data.Owned = new[] { data.Slots[0] };
            view.Render(data, _ => { }, _ => { });
            Assert.That(Text("Stat heading").gameObject.activeInHierarchy, Is.True);
            for (int i = 0; i < 6; i++)
                foreach (var name in new[] { "Stat " + i, "Total " + i })
                {
                    var label = Text(name);
                    Assert.That(label.cachedTextGenerator.Populate(label.text, label.GetGenerationSettings(label.rectTransform.rect.size)), Is.True, name);
                    Assert.That(label.cachedTextGenerator.vertexCount, Is.GreaterThanOrEqualTo(4), name + " must contain visible glyph geometry");
                }
        }
        [UnityTest] public IEnumerator CategoryChangesKeepStatGlyphUvsCurrent()
        {
            var data = new EquipmentWindowData { Ready = true, CanEdit = true };
            data.Slots[0] = new EquipmentWindowItem(1, EquipmentSlot.Head, "Hood", true);
            data.Owned = new[] { data.Slots[0] };
            data.Hands[0] = new EquipmentWindowHandItem(1, "Фонарь с кольцом", "", true, null);
            view.Render(data, _ => { }, _ => { });
            yield return null; Canvas.ForceUpdateCanvases();
            view.OpenInventory(EquipmentHudCell.Torso);
            yield return null; Canvas.ForceUpdateCanvases();
            view.OpenInventory(EquipmentHudCell.HandPrimary); Button("Hand item 0").onClick.Invoke();
            yield return null; Canvas.ForceUpdateCanvases();
            Assert.That(Text("Stat heading").gameObject.activeInHierarchy, Is.False);
            Assert.That(view.Back(), Is.True);
            view.SelectCell(EquipmentHudCell.Head);
            yield return null; Canvas.ForceUpdateCanvases();
            for (int i = 0; i < 6; i++)
            {
                var label = Text("Stat " + i);
                var mesh = label.canvasRenderer.GetMesh();
                var candidates = new[] { label.font.fontSize, Mathf.FloorToInt(label.fontSize * label.canvas.scaleFactor),
                    Mathf.RoundToInt(label.fontSize * label.canvas.scaleFactor), Mathf.CeilToInt(label.fontSize * label.canvas.scaleFactor) }.Distinct();
                bool current = false;
                foreach (int size in candidates)
                {
                    if (!label.font.GetCharacterInfo(label.text[0], out var info, size)) continue;
                    var expected = new[] { info.uvBottomLeft, info.uvBottomRight, info.uvTopLeft, info.uvTopRight };
                    if (mesh.uv.Take(4).All(uv => expected.Any(point => Vector2.Distance(point, uv) < .0001f))) current = true;
                }
                Assert.That(current, Is.True, label.text + " must use current glyph UVs at the actual raster point size. mesh="
                    + string.Join(",", mesh.uv.Take(4).Select(uv => uv.ToString("F4"))));
            }
        }
    }
}
