namespace DarkFantasy
{
    public sealed class ArtifactActionGate
    {
        private string token;
        private double expires;
        public bool Begin(string id, double now, double duration)
        {
            if (string.IsNullOrEmpty(id) || !ArtifactUseProfile.FiniteNonnegative(now)
                || !ArtifactUseProfile.FiniteNonnegative(duration) || duration <= 0) return false;
            token = id; expires = now + duration; return true;
        }
        public bool Blocked(double now) => token != null && now < expires;
        public void Complete(string id) { if (token == id) Clear(); }
        public void Clear() { token = null; expires = 0; }
    }
}
