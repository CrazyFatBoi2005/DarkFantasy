using System.Collections.Generic;
using System.Linq;
using DarkFantasy.Net;
using DarkFantasy.Locomotion;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(NetworkManager))]
    public sealed class FrankHousePlaytest : MonoBehaviour
    {
        [SerializeField] private Transform house;
        [SerializeField] private Transform approachPaving;
        [SerializeField, Tooltip("Pace for this house playtest, as fractions of the shared player's walk and sprint speeds.")]
        private Vector2 movementPace = new Vector2(.75f,.90f);
        private NavMeshData navigation;
        private NavMeshDataInstance navigationInstance;
        public void ConfigureNavigation(Transform geometry) => house = geometry;

        private void BakeNavigation()
        {
            var sources = new List<NavMeshBuildSource>();
            foreach (var collider in house.GetComponentsInChildren<BoxCollider>().Concat(approachPaving ? approachPaving.GetComponentsInChildren<BoxCollider>() : System.Array.Empty<BoxCollider>()))
            {
                if (!collider.enabled || collider.isTrigger || collider.GetComponentInParent<DoorInteract>() || collider.GetComponentInParent<HouseWindowLadder>()) continue;
                sources.Add(new NavMeshBuildSource {
                    transform = collider.transform.localToWorldMatrix * Matrix4x4.Translate(collider.center),
                    shape = NavMeshBuildSourceShape.Box, size = collider.size
                });
            }
            var settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = .53f;
            settings.agentHeight = 1.1f;
            settings.agentClimb = .18f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = .065f;
            navigation = NavMeshBuilder.BuildNavMeshData(settings, sources,
                new Bounds(Vector3.zero, new Vector3(36,18,24)), Vector3.zero, Quaternion.identity);
            if (navigation) navigationInstance = NavMesh.AddNavMeshData(navigation);
        }

        private void OnDestroy()
        {
            if (navigationInstance.valid) navigationInstance.Remove();
            if (navigation) Destroy(navigation);
        }

        private void Start()
        {
            if (house) BakeNavigation();
            var manager = GetComponent<NetworkManager>();
            manager.AddNetworkPrefab(manager.NetworkConfig.PlayerPrefab);
            if (!manager.StartHost())
            {
                Debug.LogError("Frank house preview could not start its local session.");
                return;
            }
            if (manager.LocalClient?.PlayerObject is { } player)
            {
                player.GetComponent<PlayerBodyMover>().SetScenePace(movementPace);
                player.GetComponent<NetPlayer>().Teleport(transform.position, transform.rotation);
            }
        }
    }
}
