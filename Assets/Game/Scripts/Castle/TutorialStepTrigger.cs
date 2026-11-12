using DarkFantasy.Equipment;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Base of the step trigger family. Evaluation runs on the server only and reports to the controller;
    /// clients have no way to grant themselves currency (the one exception is <see cref="TutorialThrowTarget"/>).
    /// </summary>
    public abstract class TutorialStepTrigger : MonoBehaviour
    {
        [SerializeField] protected TutorialStep step = TutorialStep.MoveJumpCrouch;
        public TutorialStep Step => step;

        protected abstract bool Satisfied(ulong clientId, NetworkObject player);
        protected virtual void ClientTick(CastleTutorialController controller, ulong localId) { }

        private void Update()
        {
            var manager = NetworkManager.Singleton;
            var controller = CastleTutorialController.Instance;
            if (manager == null || !manager.IsListening || controller == null || !controller.IsSpawned) return;
            if (manager.IsServer)
            {
                var ids = manager.ConnectedClientsIds;
                for (int i = 0; i < ids.Count; i++)
                {
                    ulong id = ids[i];
                    if (controller.ServerHasStep(id, step)) continue;
                    if (!manager.ConnectedClients.TryGetValue(id, out var client) || client.PlayerObject == null) continue;
                    if (Satisfied(id, client.PlayerObject)) controller.ServerReportStep(id, step);
                }
            }
            ClientTick(controller, manager.LocalClientId);
        }
    }
}
