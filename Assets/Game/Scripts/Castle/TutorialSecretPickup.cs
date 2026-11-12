using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>Optional secret: touching the volume pays once per player; the marker hides for those who took it.</summary>
    [RequireComponent(typeof(TutorialVolume))]
    public sealed class TutorialSecretPickup : TutorialStepTrigger
    {
        [SerializeField] private GameObject visual;
        private TutorialVolume volume;
        private void Awake() { volume = GetComponent<TutorialVolume>(); step = TutorialStep.Secret; }
        protected override bool Satisfied(ulong clientId, NetworkObject player) => volume.Contains(player.transform.position);
        protected override void ClientTick(CastleTutorialController controller, ulong localId)
        {
            if (visual == null) return;
            bool taken = controller.StepDone(localId, step);
            if (visual.activeSelf == taken) visual.SetActive(!taken);
        }
    }
}
