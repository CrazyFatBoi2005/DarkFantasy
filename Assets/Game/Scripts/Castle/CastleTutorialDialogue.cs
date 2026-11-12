using DarkFantasy.Dialogue;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Glue between the castle tutorial and the dialogue system: the meeting-hall conversation is a Group
    /// dialogue (Solo fallback for a one-player session); finishing it completes the tutorial's dialogue stage.
    /// Placeholder text — the conversation content is not approved design.
    /// </summary>
    [RequireComponent(typeof(DialogueSource))]
    public sealed class CastleTutorialDialogue : MonoBehaviour
    {
        public const string SourceId = "castle.tutorial.necromancer";
        public const string Json = "{\"mode\":\"group\",\"entry_rules_first_match\":[{\"node\":\"greet\"}],\"nodes\":[" +
            "{\"id\":\"greet\",\"text\":\"Кости держатся? Хорошо. Снаружи вас ждёт работа. Что скажете, прежде чем идти?\",\"choices\":[" +
            "{\"id\":\"greet_obey\",\"text\":\"Мы готовы служить.\",\"next\":\"task\"}," +
            "{\"id\":\"greet_ask\",\"text\":\"Сначала объясни, зачем поднял нас.\",\"next\":\"task\"}," +
            "{\"id\":\"greet_defy\",\"text\":\"Мы тебе ничего не должны.\",\"next\":\"task\"}]}," +
            "{\"id\":\"task\",\"text\":\"Решайте вместе: спорите — решит колесо. Загляните в мой шар и возьмите по вещи в дорогу.\",\"choices\":[" +
            "{\"id\":\"task_go\",\"text\":\"Идём к шару.\",\"next\":\"END\"}]}]}";

        [SerializeField, Min(1f)] private float startRadius = 16f;
        private DialogueSource source;

        private void Awake()
        {
            source = GetComponent<DialogueSource>();
            source.Configure(SourceId, Json, "Некромант", startRadius, true);
        }
        private void OnEnable() { if (source != null) source.Completed += OnCompleted; }
        private void OnDisable() { if (source != null) source.Completed -= OnCompleted; }

        private void OnCompleted(DialogueCompletion completion)
        {
            if (completion.Reason != DialogueEndReason.Completed) return;
            var controller = CastleTutorialController.Instance;
            if (controller != null) controller.ServerCompleteGroupDialogueStage();
        }
    }
}
