using System.Collections.Generic;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        private const float HubArrivalSpacing = 1.1f;
        private const string SheepDeliveredNotice = "The sheep is safe. The others can still return for their teammate.";
        private const string AbandonedCaptiveNotice = "The sheep is safe. The party left a teammate at Frank's farm.";
        private const string HubRitualNotice = "Home. Approach the circle and activate the ritual seal.";
        private readonly HashSet<Transform> nightExtractionMembers = new();
        private ConveyorInteraction nightRitualSeal;
        private bool sheepDelivered;
        private bool leftCaptive;

        internal bool NightSheepDelivered => sheepDelivered;
        internal bool IsNightExtractionMember(Transform member) => member && nightExtractionMembers.Contains(member);

        public static bool NightExtractionReady(bool sheepInHub, int freeMembersOnFarm) =>
            sheepInHub && freeMembersOnFarm == 0;

        internal string NightExtractionObjective(Transform actor)
        {
            if (!sheepDelivered || !Escaping || !actor || !hubSpawn) return null;
            var local = hubSpawn.InverseTransformPoint(actor.position);
            bool inHub = IsNightExtractionMember(actor) || Mathf.Abs(local.x) < 16f &&
                Mathf.Abs(local.y) < 8f && Mathf.Abs(local.z) < 24f;
            return inHub ? "The sheep is safe. Wait for the others to return."
                : "The sheep is safe. Return through the portal when your party is ready.";
        }

        private bool CanCountFarmMember(Transform member)
        {
            if (!member || !member.gameObject.activeInHierarchy ||
                IsNightExtractionMember(member) || IsNightCaptive(member)) return false;
            if (!NetworkManager.Singleton || !NetworkManager.Singleton.IsListening) return true;
            return member.TryGetComponent<NetPlayer>(out var net) && net.IsSpawned &&
                NetworkManager.Singleton.ConnectedClients.ContainsKey(net.OwnerClientId);
        }

        private void EnterNightExtraction(Transform member)
        {
            if (!Escaping || !IsHuntTarget(member) || !hubSpawn || !ritualSpot) return;
            if (!sheepDelivered && (!sheep || sheepCarrier != member))
            {
                Say("Pick up the sheep and bring it to the portal first.");
                return;
            }

            if (!sheepDelivered)
            {
                sheepDelivered = true;
                sheepCarrier = null;
                droppedPosition = ritualSpot.position;
                PlaceDroppedSheep(droppedPosition, canPickUp: false);
            }
            PlayPersonalFarmCue(FarmCue.Portal, member);
            MoveNightMemberToHub(member);
            if (!TryFinalizeNightExtraction()) Say(SheepDeliveredNotice);
        }

        private bool TryFinalizeNightExtraction(bool waitForDefeatedMembers = false)
        {
            if (!NightCaptureConfigured || !Escaping || !sheepDelivered) return false;
            int remaining = 0;
            foreach (var member in partyCheckpoint.Members)
                if (CanCountFarmMember(member) &&
                    (waitForDefeatedMembers || !member.TryGetComponent<SkeletonBody>(out var body) || !body.AshDead))
                    remaining++;
            if (!NightExtractionReady(sheepDelivered, remaining)) return false;

            var captive = ReleaseNightCaptiveForExtraction();
            leftCaptive = captive;
            if (captive) MoveNightMemberToHub(captive);
            foreach (var member in partyCheckpoint.Members)
                if (CanCountFarmMember(member) && member.TryGetComponent<SkeletonBody>(out var body) && body.AshDead)
                    RecoverDefeatedMemberAtHub(member, body);

            phase = ConveyorPhase.Hub;
            StopMic();
            if (frank) frank.SetActive(false);
            hunt?.ResetHunt();
            if (sun) sun.intensity = .35f;
            Say(leftCaptive ? AbandonedCaptiveNotice : HubRitualNotice, 12f);
            return true;
        }

        private Pose MoveNightMemberToHub(Transform member)
        {
            int slot = nightExtractionMembers.Count;
            nightExtractionMembers.Add(member);
            int column = slot == 0 ? 0 : (slot % 2 == 0 ? -1 : 1) * ((slot + 1) / 2);
            var pose = new Pose(hubSpawn.position + hubSpawn.right * (column * HubArrivalSpacing), hubSpawn.rotation);
            PlaceCheckpointMember(member, pose);
            return pose;
        }

        private void RecoverDefeatedMemberAtHub(Transform member, SkeletonBody body)
        {
            var pose = MoveNightMemberToHub(member);
            if (!skeletonWorld) return;
            var skull = skeletonWorld.Part(body.BodyId * 3);
            if (!skull || skull.Location != PartLocation.World) return;
            if (!skull.Returning && !skeletonWorld.BeginSkullReturn(skull, pose.position)) return;
            pendingReturn.Remove(body.BodyId);
            skeletonWorld.EndSkullReturn(skull, pose.position + Vector3.up * .3f);
        }

        private void ResetNightExtraction()
        {
            nightExtractionMembers.Clear();
            sheepDelivered = false;
            leftCaptive = false;
        }

        private void UseNightRitualSeal(ConveyorPlayerInteraction actor)
        {
            if (!actor || !sheepDelivered || phase != ConveyorPhase.Hub)
            {
                if (Escaping && sheepDelivered) Say("The party is still at the farm.");
                return;
            }
            if (!HuntAuthority)
            {
                if (sheepRound) sheepRound.RequestEscapeInteraction(FarmAction.Ritual);
                return;
            }
            if (!IsNightExtractionMember(actor.transform)) return;
            if (!nightRitualSeal)
                foreach (var interaction in FindObjectsByType<ConveyorInteraction>(FindObjectsInactive.Exclude))
                    if (interaction.gameObject.scene == gameObject.scene && interaction.Action == FarmAction.Ritual)
                    {
                        nightRitualSeal = interaction;
                        break;
                    }
            if (nightRitualSeal && nightRitualSeal.TryGetComponent<Collider>(out var collider) &&
                actor.CanReach(nightRitualSeal.transform, collider))
                Interact(FarmAction.Ritual);
        }
    }
}
