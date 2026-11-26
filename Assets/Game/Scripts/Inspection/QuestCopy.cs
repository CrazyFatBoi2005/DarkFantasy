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
            if (intelligence <= 0) return "Sheep. Hands. Door. Carry the sheep?...\n\nHe could have drawn that more clearly.";
            if (intelligence < 3) return "First the pen. Then someone is holding a sheep by the head. That must matter.\n\nWe need to bring it back.";
            return "In the middle drawing, they look each other in the eye. He made a point of showing their gaze.\n\nSomething should change when we meet its eyes.";
        }
    }
}
