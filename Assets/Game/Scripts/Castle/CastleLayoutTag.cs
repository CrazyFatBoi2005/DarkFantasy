using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>Marks the version of the geometry the builder produced, so an older tutorial root can be recognised and rebuilt.</summary>
    public sealed class CastleLayoutTag : MonoBehaviour
    {
        /// <summary>Bump when the builder's layout changes in a way that older scenes cannot be patched.</summary>
        public const int CurrentVersion = 3;
        [SerializeField] private int version = CurrentVersion;
        public int Version => version;
    }
}
