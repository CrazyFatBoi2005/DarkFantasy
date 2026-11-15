using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.Items
{
    /// <summary>Two positions share the player's existing single usable hand.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ItemHands))]
    public sealed class HandItemLoadout : MonoBehaviour
    {
        public const int Capacity = 2;
        private ItemHands hands;
        private HeldItem reserve;
        private HeldItem observedActive, observedReserve;
        private Transform storage;
        private bool changing;
        public int ActiveIndex { get; private set; }
        public bool HasReserve => reserve != null;
        public event Action Changed;
        private void Awake() => hands = GetComponent<ItemHands>();
        private void OnEnable() => RefreshFromHands();
        private void Update() => RefreshFromHands();
        private void OnDisable() => ReleaseReserve();
        private void OnDestroy() => ReleaseReserve();

        public HeldItem GetItem(int index)
        {
            if (index < 0 || index >= Capacity) return null;
            if (hands == null) hands = GetComponent<ItemHands>();
            return index == ActiveIndex ? (hands != null ? hands.Held : null) : reserve;
        }
        public bool CanActivate(int index) => GetActivationBlockReason(index) == null;
        public string GetActivationBlockReason(int index)
        {
            if (index < 0 || index >= Capacity) return "Нет такой позиции руки.";
            if (hands == null) hands = GetComponent<ItemHands>();
            if (!isActiveAndEnabled || hands == null || !hands.isActiveAndEnabled) return "Рука сейчас недоступна.";
            if (index == ActiveIndex) return null;
            if (changing || !hands.CanSwitchLoadout) return "Дождись завершения действия рукой.";
            if (hands.Held != null && hands.Held.HandCount != 1) return "Сначала поставь предмет, который держишь двумя руками.";
            if (reserve != null && (reserve.HandCount != 1 || !hands.CanCarryItem(reserve))) return "Этот предмет нельзя держать одной рукой.";
            return null;
        }
        public bool TryActivate(int index)
        {
            RefreshFromHands();
            if (!CanActivate(index)) return false;
            if (index == ActiveIndex) return true;
            changing = true;
            try
            {
                HeldItem incoming = reserve;
                Transform target = hands.Held != null ? EnsureStorage() : storage;
                if (!hands.StoreForLoadout(target, out HeldItem outgoing)) return false;
                if (incoming != null && !hands.RestoreFromLoadout(incoming))
                {
                    if (outgoing != null) hands.RestoreFromLoadout(outgoing);
                    return false;
                }
                reserve = outgoing;
                ActiveIndex = index;
                if (reserve == null) DestroyStorage();
            }
            finally { changing = false; }
            RefreshFromHands(true);
            return true;
        }
        private Transform EnsureStorage()
        {
            if (storage != null) return storage;
            // Unity forbids detaching a child during its parent's activation/deactivation.
            // A separate scene root lets owner disable/destruction release the same real item safely.
            var root = new GameObject("Inactive hand item storage") { hideFlags = HideFlags.DontSave };
            if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            root.transform.position = transform.position;
            storage = root.transform;
            return storage;
        }
        private void DestroyStorage()
        {
            if (storage == null) return;
            var root = storage.gameObject;
            storage = null;
            if (Application.isPlaying) Destroy(root); else DestroyImmediate(root);
        }
        internal void RefreshFromHands() => RefreshFromHands(false);
        private void RefreshFromHands(bool force)
        {
            if (changing) return;
            if (hands == null) hands = GetComponent<ItemHands>();
            if (reserve != null && (!reserve.IsHeld || reserve.transform.parent != storage))
            {
                HeldItem released = reserve;
                reserve = null;
                released.gameObject.SetActive(true);
            }
            HeldItem active = hands != null ? hands.Held : null;
            if (active == null) active = null;
            if (reserve == null) { reserve = null; DestroyStorage(); }
            if (!force && ReferenceEquals(active, observedActive) && ReferenceEquals(reserve, observedReserve)) return;
            observedActive = active;
            observedReserve = reserve;
            Changed?.Invoke();
        }
        internal void ReleaseReserve()
        {
            HeldItem item = reserve;
            reserve = null;
            if (item != null)
            {
                Transform socket = hands != null ? hands.RightSocket : null;
                item.transform.position = socket != null ? socket.position : transform.position;
                item.Release(Vector3.zero);
                item.gameObject.SetActive(true);
            }
            DestroyStorage();
            RefreshFromHands();
        }
    }
}
