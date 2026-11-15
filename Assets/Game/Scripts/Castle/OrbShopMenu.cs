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
        private const float Left = 140f, RightX = 820f, RowStep = 54f, ListTop = -230f, RowWidth = 640f, PriceWidth = 230f;
        private readonly CastleTutorialController controller;
        private readonly NetworkEquipmentView view;
        private readonly ulong localId;
        private readonly GameObject root;
        private readonly Text balance, status, message, itemName, itemSlot, itemEffects, itemPrice, itemHint, help, buyLabel;
        private readonly Button buy;
        private readonly List<Button> rows = new List<Button>();
        private readonly List<Text> nameLabels = new List<Text>(), priceLabels = new List<Text>();
        private readonly List<RectTransform> rowRects = new List<RectTransform>();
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
            CastleUi.Panel(canvas.transform, "Dim", new Vector2(4000f, 2400f), new Vector2(-1200f, 750f), new Color(.02f, .01f, .04f, .9f));
            CastleUi.Panel(canvas.transform, "Header backing", new Vector2(1380f, 150f), new Vector2(Left - 20f, -24f), CastleUi.Backing);
            CastleUi.Panel(canvas.transform, "List backing", new Vector2(RowWidth + 40f, 470f), new Vector2(Left - 20f, ListTop + 18f), CastleUi.Backing);
            CastleUi.Panel(canvas.transform, "Detail backing", new Vector2(700f, 540f), new Vector2(RightX - 20f, ListTop + 18f), CastleUi.Backing);
            CastleUi.Panel(canvas.transform, "Footer backing", new Vector2(1380f, 150f), new Vector2(Left - 20f, -742f), CastleUi.Backing);
            CastleUi.Label(canvas.transform, "Title", CastleText.ShopTitle, 38, new Vector2(1320f, 52f), new Vector2(Left, -36f), MenuUi.Gold);
            balance = CastleUi.Label(canvas.transform, "Balance", string.Empty, 26, new Vector2(1320f, 34f), new Vector2(Left, -92f));
            status = CastleUi.Label(canvas.transform, "Status", string.Empty, 20, new Vector2(1320f, 60f), new Vector2(Left, -130f), MenuUi.Muted);

            for (int i = 0; i < offers.Count; i++)
            {
                int index = i;
                float y = ListTop - i * RowStep;
                var row = CastleUi.Button(canvas.transform, "Offer " + i, new Vector2(RowWidth, 48f), new Vector2(Left, y), () => { Select(index); }, out var label);
                label.fontSize = 20; label.alignment = TextAnchor.MiddleLeft;
                // The whole bare name, never cut with an ellipsis: a long name shrinks to fit the row.
                label.resizeTextForBestFit = true; label.resizeTextMinSize = 14; label.resizeTextMaxSize = 20;
                ((RectTransform)label.transform).sizeDelta = new Vector2(RowWidth - PriceWidth - 24f, 48f);
                var priceLabel = CastleUi.Label(row.transform, "Price", string.Empty, 20, new Vector2(PriceWidth, 48f), new Vector2(RowWidth - PriceWidth - 12f, 0f), null, TextAnchor.MiddleRight);
                rows.Add(row); nameLabels.Add(label); priceLabels.Add(priceLabel); rowRects.Add((RectTransform)row.transform);
            }

            itemName = CastleUi.Label(canvas.transform, "Item name", string.Empty, 30, new Vector2(660f, 80f), new Vector2(RightX, -226f), MenuUi.Gold);
            itemSlot = CastleUi.Label(canvas.transform, "Item slot", string.Empty, 22, new Vector2(660f, 30f), new Vector2(RightX, -312f), MenuUi.Muted);
            itemEffects = CastleUi.Label(canvas.transform, "Item effects", string.Empty, 22, new Vector2(660f, 200f), new Vector2(RightX, -352f));
            itemPrice = CastleUi.Label(canvas.transform, "Item price", string.Empty, 24, new Vector2(660f, 34f), new Vector2(RightX, -560f), MenuUi.Gold);
            itemHint = CastleUi.Label(canvas.transform, "Item hint", string.Empty, 22, new Vector2(660f, 64f), new Vector2(RightX, -600f), MenuUi.Muted);
            buy = CastleUi.Button(canvas.transform, "Buy", new Vector2(660f, 48f), new Vector2(RightX, -690f), BuySelected, out buyLabel);

            message = CastleUi.Label(canvas.transform, "Message", string.Empty, 22, new Vector2(1320f, 34f), new Vector2(Left, -752f), MenuUi.Green);
            var exit = CastleUi.Button(canvas.transform, "Exit", new Vector2(RowWidth, 48f), new Vector2(Left, -796f), () => ExitRequested?.Invoke(), out var exitLabel);
            exitLabel.text = CastleText.ShopLeaveButton;
            // Right half: the hub's equipment prompt is drawn by IMGUI in the bottom left corner and must not overlap this line.
            help = CastleUi.Label(canvas.transform, "Help", CastleText.ShopHowToLeave, 18, new Vector2(660f, 60f), new Vector2(RightX, -800f), MenuUi.Muted);
            CastleUi.SetButtonColor(exit, new Color(0f, 0f, 0f, 0f));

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
            message.color = result == PurchaseStatus.Ok ? MenuUi.Green : MenuUi.Gold;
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
                if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) Select((selected + 1) % offers.Count);
                if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) Select((selected + offers.Count - 1) % offers.Count);
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) BuySelected();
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
            balance.text = CastleText.ShopBalance(currency, have);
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
                nameLabels[i].text = info.Name;
                priceLabels[i].text = owned ? CastleText.OwnedMark : afford ? offer.Price.ToString() : $"{offer.Price} · {CastleText.NeedMore(offer.Price - have)}";
                var color = owned ? MenuUi.Green : enabled ? MenuUi.Ivory : MenuUi.Muted;
                nameLabels[i].color = priceLabels[i].color = color;
                CastleUi.SetButtonColor(rows[i], i == selected ? CastleUi.Selected : new Color(0f, 0f, 0f, 0f));
            }
            if (offers.Count == 0) { itemName.text = CastleText.ShopEmpty; buy.interactable = false; return; }
            var current = offers[selected];
            var detail = Describe(current.ItemId);
            itemName.text = detail.Name;
            itemSlot.text = CastleText.SlotLine(detail.Slot);
            itemEffects.text = detail.Effects;
            itemPrice.text = CastleText.PriceLine(current.Price, currency);
            bool can = CanBuy(current, out string why);
            itemHint.text = why;
            buy.interactable = can;
            buyLabel.color = can ? MenuUi.Ivory : MenuUi.Muted;
            buyLabel.text = can ? "Купить  [Enter]" : view.Snapshot.Owns(current.ItemId) ? "Уже есть" : "Купить нельзя";
        }
    }
}
