namespace DarkFantasy.Inspection
{
    public sealed class ItemExchangeState
    {
        public bool CanIssue { get; set; } = true;
        public bool CanReceive { get; set; }
        public bool Issued { get; private set; }
        public bool Received { get; private set; }
        public string AcceptedItemId { get; }
        public ItemExchangeState(string acceptedItemId) { AcceptedItemId = acceptedItemId; }
        public bool TryIssue() { if (!CanIssue || Issued) return false; Issued = true; return true; }
        public bool Accepts(string id) => CanReceive && !Received && !string.IsNullOrEmpty(id) && id == AcceptedItemId;
        public bool TryReceive(string id) { if (!Accepts(id)) return false; Received = true; return true; }
    }
}
