using Bindings = DarkFantasy.UI.ControlBindings;
using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Personal uGUI shop menu of one player inside the orb. Left: the offers, name on the left and price in its own right-aligned column.
    /// Right: the selected item with slot, a plain description of its real stats and effects, price, balance and why a purchase is refused.
    /// Both sit on dark, mostly opaque backing panels, so the text never lies on the pale orb. There is ONE highlight: the selected row, moved
    /// by the keyboard (Up/Down, Enter buys) or by the mouse pointer. Items that cannot be bought look disabled and say how much is missing.
    /// </summary>
    public sealed class OrbShopMenu
    {
        // One framed window on the 1600×900 reference canvas: header, list on the left, the selected item on the right, footer.
        private const float WinX = 160f, WinY = -84f, WinW = 1280f, WinH = 732f;
        private const float Left = 200f, RightX = 830f, RowStep = 50f, ListTop = -236f, RowWidth = 580f, PriceWidth = 210f, DetailW = 570f;
        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
        private readonly CastleTutorialController controller;
        private readonly NetworkEquipmentView view;
        private readonly ulong localId;
        private readonly GameObject root;
        private readonly Text balance, balanceLabel, status, message, itemName, itemSlot, itemEffects, itemPrice, itemHint, help, buyLabel;
        private readonly Button buy;
        private readonly List<Button> rows = new List<Button>();
        private readonly List<Text> nameLabels = new List<Text>(), priceLabels = new List<Text>();
        private readonly List<RectTransform> rowRects = new List<RectTransform>();
        private readonly List<Image> markers = new List<Image>();
        private readonly IReadOnlyList<CastleRules.Offer> offers;
        private int selected;
        private Vector2 lastPointer;
        private string cache = string.Empty;

        public event Action ExitRequested;

        /// <summary>The slice of the local player's equipment the menu needs.</summary>
        public sealed class NetworkEquipmentView
        {
            private readonly NetworkEquipment equipment;
            public NetworkEquipmentView(NetworkEquipment equipment) { this.equipment = equipment; }
            public EquipmentSnapshot Snapshot => equipment.Snapshot;
            public EquipmentCatalog Catalog => equipment.Catalog;
            public bool Ready => equipment.Ready;
        }

        public OrbShopMenu(CastleTutorialController controller, NetworkEquipment equipment, ulong localId)
        {
            this.controller = controller; view = new NetworkEquipmentView(equipment); this.localId = localId;
            offers = controller.Rules.Offers;
            MenuUi.EnsureEventSystem();
            var canvas = CastleUi.Canvas("Necromancer Orb Menu", null, 200);
            root = canvas.gameObject;
            CastleUi.Panel(canvas.transform, "Dim", new Vector2(4000f, 2400f), new Vector2(-1200f, 750f), new Color(.012f, .010f, .016f, .92f));
            AshenUi.FramedPanel(canvas.transform, "Window", new Vector2(WinW, WinH), new Vector2(WinX, WinY), new Color(AshenUi.Panel.r, AshenUi.Panel.g, AshenUi.Panel.b, .97f), 9f);
            CastleUi.Label(canvas.transform, "Title", Spaced(CastleText.ShopTitle), 26, new Vector2(700f, 36f), new Vector2(Left, -116f), AshenUi.Ember);
            status = AshenUi.Body(CastleUi.Label(canvas.transform, "Status", string.Empty, 18, new Vector2(760f, 50f), new Vector2(Left, -158f), AshenUi.Muted));
            balanceLabel = AshenUi.Body(CastleUi.Label(canvas.transform, "Balance label", string.Empty, 14, new Vector2(360f, 20f), new Vector2(WinX + WinW - 400f, -114f), AshenUi.Muted, TextAnchor.UpperRight));
            balance = AshenUi.Body(CastleUi.Label(canvas.transform, "Balance", string.Empty, 30, new Vector2(360f, 44f), new Vector2(WinX + WinW - 400f, -136f), AshenUi.Bone, TextAnchor.UpperRight));
            AshenUi.Rule1(canvas.transform, "Header rule", WinW - 80f, new Vector2(WinX + 40f, -210f));
            MenuUi.Panel(canvas.transform, "Column rule", new Vector2(1f, 470f), new Vector2(RightX - 30f, -226f), new Color(AshenUi.Rule.r, AshenUi.Rule.g, AshenUi.Rule.b, .5f));

            for (int i = 0; i < offers.Count; i++)
            {
                int index = i;
                float y = ListTop - i * RowStep;
                var row = CastleUi.Button(canvas.transform, "Offer " + i, new Vector2(RowWidth, 44f), new Vector2(Left - 14f, y), () => { Select(index); }, out var label);
                AshenUi.Body(label); label.fontSize = 19; label.alignment = TextAnchor.MiddleLeft;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                ((RectTransform)label.transform).sizeDelta = new Vector2(RowWidth - PriceWidth - 30f, 44f);
                ((RectTransform)label.transform).anchoredPosition = new Vector2(18f, 0f);
                var priceLabel = AshenUi.Body(CastleUi.Label(row.transform, "Price", string.Empty, 18, new Vector2(PriceWidth, 44f), new Vector2(RowWidth - PriceWidth - 14f, 0f), null, TextAnchor.MiddleRight));
                var marker = MenuUi.Panel(row.transform, "Marker", new Vector2(3f, 44f), Vector2.zero, AshenUi.Ember);
                rows.Add(row); nameLabels.Add(label); priceLabels.Add(priceLabel); rowRects.Add((RectTransform)row.transform); markers.Add(marker);
            }

            itemName = AshenUi.Body(CastleUi.Label(canvas.transform, "Item name", string.Empty, 30, new Vector2(DetailW, 74f), new Vector2(RightX, -232f), AshenUi.Bone));
            itemSlot = AshenUi.Body(CastleUi.Label(canvas.transform, "Item slot", string.Empty, 14, new Vector2(DetailW, 22f), new Vector2(RightX, -306f), AshenUi.Muted));
            AshenUi.Rule1(canvas.transform, "Detail rule", DetailW, new Vector2(RightX, -336f), new Color(AshenUi.Rule.r, AshenUi.Rule.g, AshenUi.Rule.b, .45f));
            itemEffects = AshenUi.Body(CastleUi.Label(canvas.transform, "Item effects", string.Empty, 20, new Vector2(DetailW, 210f), new Vector2(RightX, -352f), AshenUi.Bone));
            itemEffects.lineSpacing = 1.15f;
            itemPrice = AshenUi.Body(CastleUi.Label(canvas.transform, "Item price", string.Empty, 20, new Vector2(DetailW, 30f), new Vector2(RightX, -572f), AshenUi.Ember));
            itemHint = AshenUi.Body(CastleUi.Label(canvas.transform, "Item hint", string.Empty, 17, new Vector2(DetailW, 46f), new Vector2(RightX, -604f), AshenUi.Muted));
            var buyPanel = AshenUi.FramedPanel(canvas.transform, "Buy frame", new Vector2(DetailW, 46f), new Vector2(RightX, -656f), Clear, 5f);
            buy = CastleUi.Button(buyPanel.transform, "Buy", new Vector2(DetailW, 46f), Vector2.zero, BuySelected, out buyLabel);
            AshenUi.Body(buyLabel); buyLabel.fontSize = 19; buyLabel.alignment = TextAnchor.MiddleCenter; ((RectTransform)buyLabel.transform).anchoredPosition = Vector2.zero;
            ((RectTransform)buyLabel.transform).sizeDelta = new Vector2(DetailW, 46f);
            buyPanel.transform.Find("Frame").SetAsLastSibling();   // the frame draws over the button fill

            AshenUi.Rule1(canvas.transform, "Footer rule", WinW - 80f, new Vector2(WinX + 40f, -722f));
            var exitPanel = AshenUi.FramedPanel(canvas.transform, "Exit frame", new Vector2(220f, 44f), new Vector2(Left - 14f, -744f), Clear, 5f);
            var exit = CastleUi.Button(exitPanel.transform, "Exit", new Vector2(220f, 44f), Vector2.zero, () => ExitRequested?.Invoke(), out var exitLabel);
            AshenUi.Body(exitLabel); exitLabel.text = CastleText.ShopLeaveButton; exitLabel.fontSize = 18; exitLabel.color = AshenUi.Bone;
            exitLabel.alignment = TextAnchor.MiddleCenter; ((RectTransform)exitLabel.transform).anchoredPosition = Vector2.zero;
            ((RectTransform)exitLabel.transform).sizeDelta = new Vector2(220f, 44f);
            exitPanel.transform.Find("Frame").SetAsLastSibling();
            message = AshenUi.Body(CastleUi.Label(canvas.transform, "Message", string.Empty, 18, new Vector2(380f, 44f), new Vector2(Left + 230f, -744f), AshenUi.Moss, TextAnchor.MiddleLeft));
            // Right half: the hub's equipment prompt is drawn by IMGUI in the bottom left corner and must not overlap this line.
            help = AshenUi.Body(CastleUi.Label(canvas.transform, "Help", CastleText.ShopHowToLeave, 16, new Vector2(DetailW, 44f), new Vector2(RightX, -744f), AshenUi.Muted, TextAnchor.MiddleRight));
            CastleUi.SetButtonColor(exit, Clear);

            var samples = new List<string>();
            for (int i = 0; i < offers.Count; i++) { var d = Describe(offers[i].ItemId); samples.Add(d.Name + d.Effects); }
            CastleUiFont.Apply(root, samples);
            selected = FirstUnowned();
            controller.PurchaseResultReceived += OnResult;
        }

        public void Dispose()
        {
            controller.PurchaseResultReceived -= OnResult;
            if (root != null) UnityEngine.Object.Destroy(root);
        }

        /// <summary>The item's own name. Catalog names carry their stats after a colon ("Колпак учёного: интеллект +1"); the stats are listed below.</summary>
        private static string ShortName(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            int colon = name.IndexOf(':');
            return colon > 0 ? name.Substring(0, colon).Trim() : name;
        }

        /// <summary>Letter-spaced capitals for a title: reads as an engraved label.</summary>
        private static string Spaced(string text) => string.Join(" ", (text ?? string.Empty).ToCharArray()).Replace("   ", "   ");

        private CastleItemText.Info Describe(ushort id) =>
            CastleItemText.Describe(view.Catalog != null ? view.Catalog.Item(id) : null, id);

        private int FirstUnowned()
        {
            for (int i = 0; i < offers.Count; i++) if (!view.Snapshot.Owns(offers[i].ItemId)) return i;
            return 0;
        }

        private void Select(int index) { selected = Mathf.Clamp(index, 0, Math.Max(0, offers.Count - 1)); cache = string.Empty; }

        private void OnResult(PurchaseStatus result, ushort itemId, int newBalance)
        {
            message.text = CastleText.Purchase(result);
            message.color = result == PurchaseStatus.Ok ? AshenUi.Moss : AshenUi.Rust;
        }

        private void BuySelected()
        {
            if (offers.Count == 0) return;
            var offer = offers[selected];
            if (CanBuy(offer, out _)) controller.RequestPurchase(offer.ItemId);
        }

        private bool CanBuy(CastleRules.Offer offer, out string why)
        {
            bool owned = view.Snapshot.Owns(offer.ItemId);
            bool known = view.Catalog != null && view.Catalog.Item(offer.ItemId) != null;
            int have = controller.Balance(localId);
            why = CastleText.BuyHint(owned, have >= offer.Price, Math.Max(0, offer.Price - have));
            return !owned && known && have >= offer.Price;
        }

        /// <summary>Reads keys and pointer, refreshes labels when replicated state or the selection changed.</summary>
        public void Tick()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && offers.Count > 0)
            {
                if (keyboard[Bindings.MenuNext].wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) Select((selected + 1) % offers.Count);
                if (keyboard[Bindings.MenuPrevious].wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) Select((selected + offers.Count - 1) % offers.Count);
                if (Bindings.ConfirmPressed(keyboard)) BuySelected();
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 pointer = mouse.position.ReadValue();
                if ((pointer - lastPointer).sqrMagnitude > 1f)      // only a MOVING pointer takes the selection, so it never fights the keyboard
                {
                    lastPointer = pointer;
                    for (int i = 0; i < rowRects.Count; i++)
                        if (RectTransformUtility.RectangleContainsScreenPoint(rowRects[i], pointer, null)) { if (i != selected) Select(i); break; }
                }
            }
            int have = controller.Balance(localId);
            string currency = controller.CurrencyName;
            balanceLabel.text = currency.ToUpperInvariant();
            balance.text = have.ToString();
            status.text = controller.HasFirstPick(localId) ? CastleText.ShopDone : CastleText.ShopMandatory;

            string key = $"{controller.StateVersion}:{view.Snapshot.Owned}:{have}:{selected}:{view.Ready}";
            if (key == cache) return;
            cache = key;
            Refresh(have, currency);
        }

        private void Refresh(int have, string currency)
        {
            for (int i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                var info = Describe(offer.ItemId);
                bool owned = view.Snapshot.Owns(offer.ItemId), afford = have >= offer.Price;
                bool enabled = !owned && afford;
                nameLabels[i].text = ShortName(info.Name);
                priceLabels[i].text = owned ? CastleText.OwnedMark : offer.Price.ToString();
                bool isSelected = i == selected;
                nameLabels[i].color = owned ? AshenUi.Moss : enabled ? AshenUi.Bone : AshenUi.Muted;
                priceLabels[i].color = owned ? AshenUi.Moss : enabled ? AshenUi.Ember : AshenUi.Muted;
                CastleUi.SetButtonColor(rows[i], isSelected ? AshenUi.Selection : Clear);
                markers[i].enabled = isSelected;
            }
            if (offers.Count == 0) { itemName.text = CastleText.ShopEmpty; buy.interactable = false; return; }
            var current = offers[selected];
            var detail = Describe(current.ItemId);
            itemName.text = ShortName(detail.Name);
            itemSlot.text = CastleText.SlotLine(detail.Slot).ToUpperInvariant();
            itemEffects.text = detail.Effects;
            itemPrice.text = CastleText.PriceLine(current.Price, currency);
            bool can = CanBuy(current, out string why);
            itemHint.text = why;
            buy.interactable = can;
            buyLabel.color = can ? AshenUi.Ember : AshenUi.Muted;
            buyLabel.text = can ? "Buy  ·  Enter" : view.Snapshot.Owns(current.ItemId) ? "Owned" : "Cannot afford yet";
            CastleUi.SetButtonColor(buy, can ? AshenUi.Selection : Clear);
        }
    }
}
