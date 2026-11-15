using System;
using DarkFantasy.Equipment;

namespace DarkFantasy.Castle
{
    /// <summary>Shop rules over the wallet. The item grant is injected so the core never touches Netcode.</summary>
    public sealed class CastleShop
    {
        private readonly CastleRules rules;
        private readonly WalletLedger wallet;
        private readonly TutorialProgress progress;

        public CastleShop(CastleRules rules, WalletLedger wallet, TutorialProgress progress)
        { this.rules = rules; this.wallet = wallet; this.progress = progress; }

        /// <summary>Read-only check used by the UI to decide whether the buy button is live.</summary>
        public PurchaseStatus Quote(ulong player, ushort itemId, EquipmentSnapshot owned)
        {
            if (!rules.TryOffer(itemId, out var offer)) return PurchaseStatus.UnknownOffer;
            if (owned.Owns(itemId)) return PurchaseStatus.AlreadyOwned;
            return wallet.Balance(player) < offer.Price ? PurchaseStatus.Insufficient : PurchaseStatus.Ok;
        }

        /// <summary>
        /// Spend, grant, and only then count the first pick. A failed grant refunds so currency never
        /// disappears without an item (selecting a card or opening the menu never reaches this point).
        /// </summary>
        public PurchaseResult Purchase(ulong player, ushort itemId, EquipmentSnapshot owned, Func<ushort, bool> grant)
        {
            var status = Quote(player, itemId, owned);
            rules.TryOffer(itemId, out var offer);
            if (status != PurchaseStatus.Ok) return new PurchaseResult(status, itemId, offer.Price, wallet.Balance(player));
            if (!wallet.TrySpend(player, offer.Price, "shop:" + itemId))
                return new PurchaseResult(PurchaseStatus.Insufficient, itemId, offer.Price, wallet.Balance(player));
            if (grant == null || !grant(itemId))
            {
                wallet.Earn(player, offer.Price, "refund:" + itemId);
                return new PurchaseResult(PurchaseStatus.GrantFailed, itemId, offer.Price, wallet.Balance(player));
            }
            progress.MarkFirstPick(player);
            return new PurchaseResult(PurchaseStatus.Ok, itemId, offer.Price, wallet.Balance(player));
        }
    }
}
