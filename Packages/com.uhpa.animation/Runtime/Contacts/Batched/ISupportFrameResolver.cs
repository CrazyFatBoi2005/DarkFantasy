using UnityEngine;

namespace UHPA.Contacts.Batched
{
    /// <summary>Main-thread collider identity and current rigid pose lookup, shared by all bodies.</summary>
    public interface ISupportFrameResolver : ISupportFrameSource
    {
        SupportFrame Resolve(Collider collider);
    }
}
