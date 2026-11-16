using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>Optional niche with extra currency: reaching the volume pays once per player; the marker hides for those who took it.</summary>
    public sealed class TutorialSecretObstacle : TutorialObstacle
    {
        [SerializeField] private TutorialVolume reward;
        [SerializeField] private GameObject marker;

        public override ObstacleFlow Flow => ObstacleFlow.Side;

        public override ObstacleResult ServerTick(CastleTutorialController controller, ulong clientId, NetworkObject player, float dt) =>
            reward != null && reward.Contains(player.transform.position) ? ObstacleResult.Completed : ObstacleResult.None;

        protected override void Update()
        {
            base.Update();
            var controller = CastleTutorialController.Instance;
            if (marker == null || controller == null || !controller.IsSpawned || NetworkManager.Singleton == null) return;
            bool taken = controller.StepDone(NetworkManager.Singleton.LocalClientId, step) && controller.CorridorOf(NetworkManager.Singleton.LocalClientId) == corridor;
            if (marker.activeSelf == taken) marker.SetActive(!taken);
        }
    }
}
