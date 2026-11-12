using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>Paid once when a player reaches the volume (end of the obstacle strip, end of the stealth lane).</summary>
    [RequireComponent(typeof(TutorialVolume))]
    public sealed class TutorialReachZone : TutorialStepTrigger
    {
        private TutorialVolume volume;
        private void Awake() => volume = GetComponent<TutorialVolume>();
        protected override bool Satisfied(ulong clientId, NetworkObject player) => volume.Contains(player.transform.position);
    }
}
