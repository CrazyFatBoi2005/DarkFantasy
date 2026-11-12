using System.Collections.Generic;

namespace DarkFantasy.Castle
{
    /// <summary>Player-facing Russian strings in one place.</summary>
    public static class CastleText
    {
        public static string StepName(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.MoveJumpCrouch: return "Полоса препятствий пройдена";
                case TutorialStep.PickupThrow: return "Бросок в цель";
                case TutorialStep.InspectEquip: return "Предмет надет";
                case TutorialStep.StealthPass: return "Тихий проход";
                case TutorialStep.Secret: return "Секрет найден";
                default: return "Задание выполнено";
            }
        }

        public static string Reward(TutorialStep step, int amount, string currency) =>
            $"{StepName(step)}: +{amount} · {currency}";

        public static string Purchase(PurchaseStatus status) 
        {
            switch (status)
            {
                case PurchaseStatus.Ok: return "Предмет получен.";
                case PurchaseStatus.UnknownOffer: return "Такого предложения нет.";
                case PurchaseStatus.AlreadyOwned: return "Этот предмет у вас уже есть.";
                case PurchaseStatus.Insufficient: return "Не хватает валюты.";
                case PurchaseStatus.GrantFailed: return "Не удалось выдать предмет, валюта возвращена.";
                default: return "Покупка сейчас недоступна.";
            }
        }

        /// <summary>Why the exit is closed; <paramref name="label"/> turns a client id into a player name.</summary>
        public static string GateReason(IReadOnlyList<ulong> missingPick, bool dialogueMissing, System.Func<ulong, string> label)
        {
            if (missingPick != null && missingPick.Count > 0)
            {
                var names = new List<string>();
                foreach (ulong id in missingPick) names.Add(label(id));
                return "Выход закрыт: предмет в шаре ещё должен получить " + string.Join(", ", names) + ".";
            }
            return dialogueMissing ? "Выход закрыт: команда должна завершить разговор." : string.Empty;
        }

        public static string PlayerLabel(ulong clientId) => "Игрок " + (clientId + 1);
    }
}
