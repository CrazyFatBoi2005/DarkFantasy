namespace DarkFantasy.Inspection
{
    // Local ownership is deliberately separate from the disposable visual sheet.
    public sealed class QuestCopy
    {
        public bool Owned { get; private set; }
        public bool Interpreted { get; private set; }
        public int IntelligenceAtReading { get; private set; }
        private string cachedThought;
        public bool Issue() { if (Owned) return false; Owned = true; return true; }
        public string Read(int intelligence) => Read(intelligence, Thought);
        public string Read(int intelligence, System.Func<int, string> interpret)
        {
            if (!Owned || interpret == null) return null;
            if (!Interpreted) { IntelligenceAtReading = intelligence; cachedThought = interpret(intelligence); Interpreted = true; }
            return cachedThought;
        }
        public static string Thought(int intelligence)
        {
            if (intelligence <= 0) return "Овца. Руки. Дверь. Нести овцу?..\n\nОн мог бы нарисовать понятнее.";
            if (intelligence < 3) return "Сначала загон. Потом кто-то держит овцу за голову. Наверное, это важно.\n\nНазад нужно принести её.";
            return "На среднем рисунке смотрят друг другу в глаза. Он выделил именно взгляд.\n\nЧто-то должно измениться, когда мы встретимся глазами.";
        }
    }
}
