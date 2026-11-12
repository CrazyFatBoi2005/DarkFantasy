using System;
using DarkFantasy.Equipment;
using DarkFantasy.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Castle
{
    /// <summary>Personal uGUI shop menu of one player inside the orb, built in code with the project's menu helpers.</summary>
    public sealed class OrbShopMenu
    {
        private const float Left = 140f, RowStep = 54f;
        private readonly CastleTutorialController controller;
        private readonly NetworkEquipment equipment;
        private readonly ulong localId;
        private readonly GameObject root;
        private readonly RectTransform list;
        private readonly Text balance, status, message;
        private int builtVersion = -1;
        private int builtBalance = int.MinValue;
        private string lastMessage = string.Empty;

        public event Action ExitRequested;

        public OrbShopMenu(CastleTutorialController controller, NetworkEquipment equipment, ulong localId)
        {
            this.controller = controller; this.equipment = equipment; this.localId = localId;
            MenuUi.EnsureEventSystem();
            var canvas = MenuUi.Canvas("Necromancer Orb Menu", null, 200);
            root = canvas.gameObject;
            MenuUi.Panel(canvas.transform, "Dim", new Vector2(1600f, 900f), Vector2.zero, new Color(.02f, .01f, .04f, .86f));
            MenuUi.Label(canvas.transform, "Title", "ШАР НЕКРОМАНТА", 38, new Vector2(1320f, 52f), new Vector2(Left, -50f), MenuUi.Gold);
            balance = MenuUi.Label(canvas.transform, "Balance", string.Empty, 24, new Vector2(1320f, 34f), new Vector2(Left, -112f));
            status = MenuUi.Label(canvas.transform, "Status", string.Empty, 22, new Vector2(1320f, 60f), new Vector2(Left, -152f), MenuUi.Muted);
            list = MenuUi.Rect("Offers", canvas.transform, new Vector2(1320f, 520f), new Vector2(Left, -230f));
            message = MenuUi.Label(canvas.transform, "Message", string.Empty, 22, new Vector2(1320f, 34f), new Vector2(Left, -760f), MenuUi.Green);
            var exit = MenuUi.Button(canvas.transform, "Exit", "Выйти из шара  [Esc]", -810f, () => ExitRequested?.Invoke());
            ((RectTransform)exit.transform).anchoredPosition = new Vector2(Left, -810f);
            controller.PurchaseResultReceived += OnResult;
        }

        public void Dispose()
        {
            controller.PurchaseResultReceived -= OnResult;
            if (root != null) UnityEngine.Object.Destroy(root);
        }

        private void OnResult(PurchaseStatus result, ushort itemId, int newBalance)
        {
            lastMessage = CastleText.Purchase(result);
            message.text = lastMessage;
            message.color = result == PurchaseStatus.Ok ? MenuUi.Green : MenuUi.Gold;
        }

        /// <summary>Refreshes labels and rebuilds the offer rows when replicated state or ownership changed.</summary>
        public void Tick()
        {
            int current = controller.Balance(localId);
            balance.text = $"{controller.CurrencyName}: {current}";
            bool picked = controller.HasFirstPick(localId);
            status.text = picked
                ? "Первый предмет получен. Можно выходить и идти дальше."
                : "Чтобы покинуть обучение, нужно получить хотя бы один предмет. Просто открыть меню недостаточно.";
            int version = controller.StateVersion * 31 + (int)(equipment.Snapshot.Owned & 0x7FFFFFFF);
            if (version == builtVersion && current == builtBalance) return;
            builtVersion = version; builtBalance = current;
            Rebuild(current);
        }

        private void Rebuild(int current)
        {
            for (int i = list.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(list.GetChild(i).gameObject);
            var offers = controller.Rules.Offers;
            for (int i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                var item = equipment.Catalog != null ? equipment.Catalog.Item(offer.ItemId) : null;
                string name = item != null ? item.DisplayName : "Предмет " + offer.ItemId;
                bool owned = equipment.Snapshot.Owns(offer.ItemId);
                bool afford = current >= offer.Price;
                string suffix = owned ? "   [уже есть]" : afford ? "   [КУПИТЬ]" : "   [не хватает]";
                ushort id = offer.ItemId;
                var button = MenuUi.Button(list, "Offer " + id, $"{name}   ·   {offer.Price}{suffix}", -i * RowStep, () => controller.RequestPurchase(id));
                button.interactable = !owned && afford && item != null;
                var label = button.GetComponentInChildren<Text>();
                if (label != null && !button.interactable) label.color = MenuUi.Muted;
            }
        }
    }
}
