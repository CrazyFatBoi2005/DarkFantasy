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
    /// Personal uGUI shop menu of one player inside the orb, built in code with the project's menu helpers and font (with a
    /// Cyrillic fallback, see <see cref="CastleUiFont"/>). Left: the offers with price and state. Right: the selected item with
    /// its slot, a plain description of its real stats and effects, the price, the balance and the reason a purchase is refused.
    /// Mouse or keyboard (Up/Down, Enter). The text says that the purchase is mandatory before leaving the tutorial.
    /// </summary>
    public sealed class OrbShopMenu
    {
        private const float Left = 140f, RightX = 820f, RowStep = 54f, ListTop = -230f;
        private readonly CastleTutorialController controller;
        private readonly NetworkEquipment equipment;
        private readonly ulong localId;
        private readonly GameObject root;
        private readonly Text balance, status, message, itemName, itemSlot, itemEffects, itemPrice, itemHint, help;
        private readonly Button buy;
        private readonly Text buyLabel;
        private readonly List<Button> rows = new List<Button>();
        private readonly List<Text> rowLabels = new List<Text>();
        private IReadOnlyList<CastleRules.Offer> offers;
        private int selected;
        private string lastMessage = string.Empty;
        private string cache = string.Empty;

        public event Action ExitRequested;

        public OrbShopMenu(CastleTutorialController controller, NetworkEquipment equipment, ulong localId)
        {
            this.controller = controller; this.equipment = equipment; this.localId = localId;
            offers = controller.Rules.Offers;
            MenuUi.EnsureEventSystem();
            var canvas = MenuUi.Canvas("Necromancer Orb Menu", null, 200);
            root = canvas.gameObject;
            MenuUi.Panel(canvas.transform, "Dim", new Vector2(4000f, 2400f), new Vector2(-1200f, 750f), new Color(.02f, .01f, .04f, .9f));
            MenuUi.Label(canvas.transform, "Title", CastleText.ShopTitle, 38, new Vector2(1320f, 52f), new Vector2(Left, -40f), MenuUi.Gold);
            balance = MenuUi.Label(canvas.transform, "Balance", string.Empty, 26, new Vector2(1320f, 34f), new Vector2(Left, -100f));
            status = MenuUi.Label(canvas.transform, "Status", string.Empty, 22, new Vector2(1320f, 60f), new Vector2(Left, -140f), MenuUi.Muted);

            for (int i = 0; i < offers.Count; i++)
            {
                int index = i;
                var row = MenuUi.Button(canvas.transform, "Offer " + i, string.Empty, ListTop - i * RowStep, () => Select(index));
                var rect = (RectTransform)row.transform;
                rect.anchoredPosition = new Vector2(Left, ListTop - i * RowStep); rect.sizeDelta = new Vector2(640f, 48f);
                var label = row.GetComponentInChildren<Text>();
                ((RectTransform)label.transform).sizeDelta = new Vector2(612f, 48f);
                label.fontSize = 20;
                rows.Add(row); rowLabels.Add(label);
            }

            itemName = MenuUi.Label(canvas.transform, "Item name", string.Empty, 30, new Vector2(660f, 80f), new Vector2(RightX, -226f), MenuUi.Gold);
            itemSlot = MenuUi.Label(canvas.transform, "Item slot", string.Empty, 22, new Vector2(660f, 30f), new Vector2(RightX, -312f), MenuUi.Muted);
            itemEffects = MenuUi.Label(canvas.transform, "Item effects", string.Empty, 22, new Vector2(660f, 200f), new Vector2(RightX, -352f));
            itemPrice = MenuUi.Label(canvas.transform, "Item price", string.Empty, 24, new Vector2(660f, 34f), new Vector2(RightX, -560f), MenuUi.Gold);
            itemHint = MenuUi.Label(canvas.transform, "Item hint", string.Empty, 22, new Vector2(660f, 64f), new Vector2(RightX, -600f), MenuUi.Muted);
            buy = MenuUi.Button(canvas.transform, "Buy", "Купить  [Enter]", -690f, BuySelected);
            var buyRect = (RectTransform)buy.transform;
            buyRect.anchoredPosition = new Vector2(RightX, -690f); buyRect.sizeDelta = new Vector2(660f, 48f);
            buyLabel = buy.GetComponentInChildren<Text>();
            ((RectTransform)buyLabel.transform).sizeDelta = new Vector2(632f, 48f);

            message = MenuUi.Label(canvas.transform, "Message", string.Empty, 22, new Vector2(1320f, 34f), new Vector2(Left, -752f), MenuUi.Green);
            var exit = MenuUi.Button(canvas.transform, "Exit", CastleText.ShopLeaveButton, -790f, () => ExitRequested?.Invoke());
            ((RectTransform)exit.transform).anchoredPosition = new Vector2(Left, -800f);
            ((RectTransform)exit.transform).sizeDelta = new Vector2(640f, 48f);
            ((RectTransform)exit.GetComponentInChildren<Text>().transform).sizeDelta = new Vector2(612f, 48f);
            help = MenuUi.Label(canvas.transform, "Help", CastleText.ShopHowToLeave, 18, new Vector2(1320f, 30f), new Vector2(Left, -856f), MenuUi.Muted);

            var samples = new List<string>();
            for (int i = 0; i < offers.Count; i++) samples.Add(Describe(offers[i].ItemId).Name + Describe(offers[i].ItemId).Effects);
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
            CastleItemText.Describe(equipment.Catalog != null ? equipment.Catalog.Item(id) : null, id);

        private int FirstUnowned()
        {
            for (int i = 0; i < offers.Count; i++) if (!equipment.Snapshot.Owns(offers[i].ItemId)) return i;
            return 0;
        }

        private void Select(int index) { selected = Mathf.Clamp(index, 0, Math.Max(0, offers.Count - 1)); cache = string.Empty; }

        private void OnResult(PurchaseStatus result, ushort itemId, int newBalance)
        {
            lastMessage = CastleText.Purchase(result);
            message.text = lastMessage;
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
            bool owned = equipment.Snapshot.Owns(offer.ItemId);
            bool known = equipment.Catalog != null && equipment.Catalog.Item(offer.ItemId) != null;
            int have = controller.Balance(localId);
            why = CastleText.BuyHint(owned, have >= offer.Price, Math.Max(0, offer.Price - have));
            return !owned && known && have >= offer.Price;
        }

        /// <summary>Reads keys and refreshes labels when replicated state or ownership changed.</summary>
        public void Tick()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && offers.Count > 0)
            {
                if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) Select((selected + 1) % offers.Count);
                if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) Select((selected + offers.Count - 1) % offers.Count);
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) BuySelected();
            }
            int have = controller.Balance(localId);
            string currency = controller.CurrencyName;
            balance.text = CastleText.ShopBalance(currency, have);
            status.text = controller.HasFirstPick(localId) ? CastleText.ShopDone : CastleText.ShopMandatory;

            string key = $"{controller.StateVersion}:{equipment.Snapshot.Owned}:{have}:{selected}:{equipment.Ready}";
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
                bool owned = equipment.Snapshot.Owns(offer.ItemId), afford = have >= offer.Price;
                string state = owned ? CastleText.OwnedMark : afford ? offer.Price.ToString() : offer.Price + " · " + CastleText.ShortBy(offer.Price - have);
                rowLabels[i].text = (i == selected ? "> " : "  ") + info.Name + "   " + state;
                rowLabels[i].color = owned ? MenuUi.Green : afford ? MenuUi.Ivory : MenuUi.Muted;
                var colors = rows[i].colors;
                colors.normalColor = i == selected ? new Color(.17f, .125f, .065f) : new Color(0f, 0f, 0f, 0f);
                rows[i].colors = colors;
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
            buyLabel.text = can ? "Купить  [Enter]" : equipment.Snapshot.Owns(current.ItemId) ? "Уже есть" : "Купить нельзя";
        }
    }
}
