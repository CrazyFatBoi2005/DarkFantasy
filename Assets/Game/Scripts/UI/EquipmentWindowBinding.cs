using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.Items;
using UnityEngine;

namespace DarkFantasy.UI
{
    public sealed class EquipmentWindowBinding : IDisposable
    {
        private readonly EquipmentItemPreviewCache previews = new EquipmentItemPreviewCache();
        private readonly NetworkEquipment network;
        private readonly PlayerCharacteristics stats;
        private readonly HandItemLoadout hands;
        private Func<EquipmentSnapshot, bool> confirmation;
        private double expiresAt;
        private string errorAtRequest, localError, result;
        public bool IsLocal => network != null && network.isActiveAndEnabled && network.IsSpawned && network.IsOwner;
        public bool Pending => confirmation != null;

        public EquipmentWindowBinding(NetworkEquipment network, PlayerCharacteristics stats, HandItemLoadout hands = null)
        { this.network = network; this.stats = stats; this.hands = hands; }

        public EquipmentWindowData Read(double now)
        {
            RefreshPending(now);
            var data = new EquipmentWindowData
            {
                Ready = IsLocal && network.Ready && network.Catalog != null,
                CanEdit = IsLocal && network.Ready && !Pending,
                Pending = Pending,
                Error = localError ?? (network != null ? network.LastError : null),
                Result = result
            };
            if (hands != null && IsLocal)
            {
                data.ActiveHand = hands.ActiveIndex;
                for (int i = 0; i < data.Hands.Length; i++)
                {
                    var held = hands.GetItem(i);
                    var art = held != null ? held.GetComponent<ItemInventoryPresentation>() : null;
                    data.Hands[i] = new EquipmentWindowHandItem(held != null ? held.GetEntityId().GetHashCode() : 0,
                        held != null ? held.DisplayName : null, art != null ? art.Description : null,
                        hands.CanActivate(i), hands.GetActivationBlockReason(i));
                }
            }
            if (!data.Ready) return data;
            var snapshot = network.Snapshot;
            var catalog = network.Catalog;
            data.Revision = snapshot.Revision;
            data.ClassName = stats != null && stats.CharacterClass != null ? stats.CharacterClass.DisplayName : null;
            for (int i = 0; i < data.Characteristics.Length; i++)
                data.Characteristics[i] = stats != null ? stats.Get((Characteristic)i) : 0;
            for (int i = 0; i < data.Slots.Length; i++)
            {
                var definition = catalog.Item(snapshot.Get((EquipmentSlot)i));
                data.Slots[i] = definition != null ? Describe(definition, true)
                    : new EquipmentWindowItem(0, (EquipmentSlot)i, null, false);
            }
            var owned = new List<EquipmentWindowItem>();
            for (int i = 0; i < catalog.ItemCount; i++)
            {
                var definition = catalog.ItemAt(i);
                if (snapshot.Owns(definition.Id))
                    owned.Add(Describe(definition, snapshot.Get(definition.Slot) == definition.Id));
            }
            data.Owned = owned.ToArray();
            return data;
        }

        private static EquipmentWindowItem Describe(EquipmentDefinition definition, bool equipped)
        {
            var modifiers = new int[6];
            for (int i = 0; i < modifiers.Length; i++) modifiers[i] = definition.Get((Characteristic)i);
            var effects = new string[definition.EffectCount];
            for (int i = 0; i < effects.Length; i++)
                effects[i] = definition.EffectAt(i) != null ? definition.EffectAt(i).Description : "";
            return new EquipmentWindowItem(definition.Id, definition.Slot, definition.DisplayName, equipped, modifiers, effects, definition.Description);
        }

        public Sprite Icon(ushort id)
        {
            var definition = network != null && network.Catalog != null ? network.Catalog.Item(id) : null;
            if (definition == null) return null;
            network.TryGetComponent<EquipmentVisuals>(out var visuals);
            return previews.Get(EquipmentItemPreviewCache.ModelFor(definition,visuals));
        }
        public Sprite HandIcon(int index)
        {
            var held = hands != null ? hands.GetItem(index) : null;
            return held != null ? previews.Get(held.gameObject) : null;
        }
        public void ReleasePreviews() => previews.Dispose();
        public void Dispose() => previews.Dispose();
        public bool ActivateHand(int index) => IsLocal && hands != null && !Pending && hands.TryActivate(index);

        public bool Equip(ushort id, double now, double timeout)
        {
            if (!CanRequest() || !network.Snapshot.Owns(id)) return false;
            var item = network.Catalog.Item(id);
            if (item == null) return false;
            return Begin(network.RequestEquip(id), value => value.Get(item.Slot) == id, now, timeout);
        }

        public bool Unequip(EquipmentSlot slot, double now, double timeout)
        {
            if (!CanRequest() || (int)slot < 0 || (int)slot >= EquipmentRules.SlotCount) return false;
            return Begin(network.RequestUnequip(slot), value => value.Get(slot) == 0, now, timeout);
        }

        private bool CanRequest() => IsLocal && network.Ready && network.Catalog != null && !Pending;
        private bool Begin(bool sent, Func<EquipmentSnapshot, bool> accepted, double now, double timeout)
        {
            localError = null;
            if (!sent) { localError = "Action not available. Showing the confirmed state."; return false; }
            errorAtRequest = network.LastError;
            confirmation = accepted;
            expiresAt = now + Math.Max(.1, timeout);
            RefreshPending(now);
            return true;
        }
        private void RefreshPending(double now)
        {
            if (!Pending) return;
            if (!IsLocal) confirmation = null;
            else if (confirmation(network.Snapshot))
            {
                confirmation = null;
                UiAudio.Play(UiCue.Equip, .27f);
            }
            else if (network.LastError != errorAtRequest)
            {
                confirmation = null;
                UiAudio.Play(UiCue.Denied, .2f);
            }
            else if (now >= expiresAt)
            {
                confirmation = null;
                UiAudio.Play(UiCue.Denied, .2f);
                localError = "No confirmation from the host. Showing the last received state.";
            }
        }
        public void SetCheckResult(DiceCheckResult value)
            => result = $"d20 {value.Natural} + {value.Modifier} = {value.Total}: {(value.Success ? "success" : "failure")}";
    }
}
