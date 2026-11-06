using DarkFantasy.Equipment;
using DarkFantasy.Items;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Inspection
{
    [DefaultExecutionOrder(-250)]
    [RequireComponent(typeof(PlayerCharacteristics), typeof(QuestSheetViewer), typeof(ItemHands))]
    public sealed class QuestDoorLab : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private QuestItemDoor door;
        [SerializeField] private ClassDefinition[] readerClasses;
        [SerializeField, Min(.5f)] private float interactDistance = 3;
        [SerializeField] private UnityEngine.Rendering.RenderPipelineAsset reviewPipeline;
        private UnityEngine.Rendering.RenderPipelineAsset previousPipeline;
        private bool ownsPipeline, suppressingHands, handsWereEnabled;
        private QuestSheetViewer viewer; private ItemHands hands; private PlayerCharacteristics stats;
        public void Configure(Camera camera, QuestItemDoor target, ClassDefinition[] classes) { view = camera; door = target; readerClasses = classes; }
        public void SetReviewPipeline(UnityEngine.Rendering.RenderPipelineAsset pipeline) => reviewPipeline = pipeline;
        private void Awake() { viewer = GetComponent<QuestSheetViewer>(); hands = GetComponent<ItemHands>(); stats = GetComponent<PlayerCharacteristics>(); }
        private void OnEnable()
        { if (reviewPipeline != null) { previousPipeline = QualitySettings.renderPipeline; QualitySettings.renderPipeline = reviewPipeline; ownsPipeline = true; } }
        private void OnDisable()
        {
            if (viewer != null) viewer.CloseNow(); RestoreHands();
            if (ownsPipeline && QualitySettings.renderPipeline == reviewPipeline) QualitySettings.renderPipeline = previousPipeline;
            ownsPipeline = false;
        }
        private bool LookingAtDoor() => view != null && door != null && Physics.Raycast(view.transform.position, view.transform.forward, out var hit, interactDistance) && hit.collider.GetComponent<QuestItemDoor>() == door;
        private void RestoreHands() { if (!suppressingHands) return; if (hands != null) hands.enabled = handsWereEnabled; suppressingHands = false; }
        private void Update()
        {
            if (viewer == null || viewer.IsOpen || hands == null) return;
            bool atDoor = LookingAtDoor();
            if (atDoor && !suppressingHands) { handsWereEnabled = hands.enabled; hands.enabled = false; suppressingHands = true; }
            else if (!atDoor) RestoreHands();
            var k = Keyboard.current; if (k == null) return;
            if (k.digit1Key.wasPressedThisFrame) SelectClass(0);
            if (k.digit2Key.wasPressedThisFrame) SelectClass(1);
            if (k.digit3Key.wasPressedThisFrame) SelectClass(2);
            if (k.f5Key.wasPressedThisFrame) door.SetCanIssue(!door.State.CanIssue);
            if (k.f6Key.wasPressedThisFrame) door.SetCanReceive(!door.State.CanReceive);
            if (atDoor && k.eKey.wasPressedThisFrame) door.TryInteract(hands);
        }
        private void SelectClass(int i) { if (readerClasses != null && i < readerClasses.Length && readerClasses[i] != null) stats.SetClass(readerClasses[i]); }
        private void OnGUI()
        {
            if (viewer == null || viewer.IsOpen || door == null) return;
            GUILayout.BeginArea(new Rect(20, 20, Mathf.Min(670, Screen.width - 40), 235), GUI.skin.box);
            GUILayout.Label("ЛОКАЛЬНЫЙ ПРОТОТИП — обозреваемые предметы и дверь. Без сети.");
            GUILayout.Label("WASD / мышь • E предмет — взять / положить; удержать — бросить");
            GUILayout.Label("R — осмотреть предмет в руке или под взглядом • Esc — курсор");
            GUILayout.Label("1 / 2 / 3 — профиль Интеллекта: " + (stats != null ? stats.Get(Characteristic.Intelligence).ToString() : "—") + ". Первая мысль о предмете запоминается.");
            GUILayout.Label("F5 — выдача: " + (door.State.CanIssue ? "разрешена" : "закрыта") + " • F6 — приём: " + (door.State.CanReceive ? "разрешён" : "закрыт"));
            GUILayout.Label("Проверка приёма: возьмите печать со стола, включите F6, подойдите к двери и E.");
            GUILayout.Label(door.State.Received ? "Печать принята. Событие приёма вызвано один раз." : door.State.Issued ? "Лист выдан в лоток. Наведитесь на него: R осмотр, E взять." : "Подойдите к металлической двери и E — получить лист.");
            if (LookingAtDoor()) GUILayout.Label(hands.Held != null ? "E — передать предмет (неверный останется у вас)" : "E — запросить выдачу");
            GUILayout.EndArea();
            GUI.Label(new Rect(Screen.width / 2f - 5, Screen.height / 2f - 10, 20, 20), "+");
        }
    }
}
