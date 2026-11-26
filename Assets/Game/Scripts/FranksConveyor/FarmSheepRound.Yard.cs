using System;
using System.Collections.Generic;
using DarkFantasy.Hints;
using Unity.Netcode.Components;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class FarmSheepRound
    {
        [Serializable]
        private struct QuarantineSlot
        {
            public Transform opening, door, seat;
            public BoxCollider interactionVolume;
            public HintSignal signal;
        }

        [Header("Surface sheep yard")]
        [SerializeField] private DoorInteract pastureGate, healthyGate;
        [SerializeField] private BoxCollider healthyEnclosure;
        [SerializeField] private Transform pastureExit, pastureMouth, healthyMouth, healthyExit;
        [SerializeField] private Transform[] pastureWalk = Array.Empty<Transform>();
        [SerializeField] private Transform[] healthyWalk = Array.Empty<Transform>();
        [SerializeField] private QuarantineSlot[] quarantine = Array.Empty<QuarantineSlot>();
        [SerializeField] private HintSignal healthySignal;
        [SerializeField, Min(.1f)] private float roamSpeed = .65f;

        private struct Roam
        {
            public Transform Target;
            public float NextChoice, LastProgress;
            public int Choices;
            public Vector3 Detour;
            public bool HasDetour;
        }

        private Roam[] roam;
        private Quaternion[] cageOpenRotations;
        private readonly Dictionary<ulong, HintSignal> destinationHints = new();

        private void InitializeYard()
        {
            roam = new Roam[animals.Length];
            // Old authoring tools still create the original one-cage layout.
            if (quarantine.Length == 0 && cage && cageDoor && cageSeat)
                quarantine = new[] { new QuarantineSlot { opening = cage, door = cageDoor, seat = cageSeat } };
            cageOpenRotations = new Quaternion[quarantine.Length];
            for (int i = 0; i < quarantine.Length; i++) cageOpenRotations[i] = quarantine[i].door.localRotation;
        }

        private void AdvanceRoaming(int index, SheepState state)
        {
            if (animals[index].IsAnomalous || pastureWalk.Length == 0 || healthyWalk.Length == 0) return;
            var sheep = animals[index];
            var p = sheep.transform.position;
            ref var walk = ref roam[index];
            bool inHealthy = healthyEnclosure && InsidePen(healthyEnclosure, p);
            if (state.Status == Step.Delivered && healthyEnclosure && !inHealthy)
                flock[index] = new SheepState { Owner = Nobody };

            float now = Time.time;
            if (walk.Target && (walk.Target == pastureExit && !pastureGate.Open || walk.Target == healthyExit && !healthyGate.Open))
            {
                walk.Target = null;
                walk.HasDetour = false;
            }
            if (walk.Target)
            {
                var destination = walk.HasDetour ? walk.Detour : walk.Target.position;
                var to = Vector3.ProjectOnPlane(destination - p, Vector3.up);
                bool arrived = to.sqrMagnitude < .12f * .12f;
                if (walk.HasDetour && arrived)
                {
                    walk.HasDetour = false;
                    walk.LastProgress = now;
                }
                else if (arrived || now - walk.LastProgress > 2.25f)
                {
                    walk.Target = null;
                    walk.HasDetour = false;
                    walk.NextChoice = now + UnityEngine.Random.Range(.7f, 2f);
                }
                else if (sheep.Walk(destination, ground, roamSpeed, float.PositiveInfinity, Time.deltaTime))
                    walk.LastProgress = now;
                else if (!walk.HasDetour && sheep.TryRoamingDetour(destination, ground, out walk.Detour))
                    walk.HasDetour = true;
                return;
            }

            if (now < walk.NextChoice) return;
            bool tryExit = (++walk.Choices % 3) != 0;
            if (inHealthy)
            {
                if (healthyGate.Open && tryExit)
                    walk.Target = CrossVia(p, healthyMouth, healthyExit);
                else walk.Target = healthyWalk[UnityEngine.Random.Range(0, healthyWalk.Length)];
            }
            else if (pastureGate.Open && tryExit)
            {
                // Once outside, stay close enough to the escape route for the party to recover the sheep.
                walk.Target = CrossVia(p, pastureMouth, pastureExit);
            }
            else if (pastureMouth && p.x > pastureMouth.position.x && pastureExit && p.x > pastureExit.position.x - 2f)
            {
                if (pastureGate.Open) walk.Target = pastureMouth;
            }
            else walk.Target = pastureWalk[UnityEngine.Random.Range(0, pastureWalk.Length)];

            walk.LastProgress = now;
            walk.NextChoice = now + .5f;
        }

        private static Transform CrossVia(Vector3 from, Transform mouth, Transform exit)
            => Vector3.ProjectOnPlane(from - mouth.position, Vector3.up).sqrMagnitude < .25f ? exit : mouth;

        private int FocusedCage(Ray ray, float solidDistance, Transform player)
        {
            int closest = -1;
            float distance = Mathf.Min(solidDistance + .12f, reach);
            for (int i = 0; i < cageOccupants.Count; i++)
            {
                var slot = quarantine[i];
                if (cageOccupants[i] != -1 || !slot.interactionVolume || !CanUseCageFromOutside(slot.opening, player.position)) continue;
                if (!slot.interactionVolume.Raycast(ray, out var hit, distance)) continue;
                distance = hit.distance;
                closest = i;
            }
            return closest;
        }

        private void TryCageSheep(int index, int slotIndex, Transform player)
        {
            if (slotIndex < 0 || slotIndex >= cageOccupants.Count || cageOccupants[slotIndex] != -1) return;
            var slot = quarantine[slotIndex];
            var opening = slot.opening;
            var destination = opening.position + Vector3.up * .65f;
            if (Vector3.Distance(animals[index].transform.position, opening.position) > reach + 1.15f ||
                !CanUseCageFromOutside(opening, player.position) || !CanReach(player, destination, opening)) return;
            var animal = animals[index].transform;
            animals[index].GetComponent<NetworkTransform>().Teleport(slot.seat.position, slot.seat.rotation, animal.localScale);
            cageOccupants[slotIndex] = -index - 2;
            Deliver(index);
        }

        private void AdvanceCageDoors()
        {
            for (int i = 0; i < cageOccupants.Count; i++)
            {
                if (cageOccupants[i] >= -1) continue;
                bool occupied = false;
                foreach (var client in NetworkManager.ConnectedClientsList)
                    if (client.PlayerObject && CageHasOccupant(quarantine[i].opening, client.PlayerObject.transform.position))
                    { occupied = true; break; }
                if (!occupied) cageOccupants[i] = -cageOccupants[i] - 2;
            }
        }

        private void PresentCageDoors()
        {
            for (int i = 0; i < cageOccupants.Count; i++)
            {
                var door = quarantine[i].door;
                var target = cageOccupants[i] >= 0 ? Quaternion.identity : cageOpenRotations[i];
                door.localRotation = Quaternion.RotateTowards(door.localRotation, target, 170f * Time.deltaTime);
            }
        }

        private HintSignal DestinationHint(bool anomaly)
        {
            if (!anomaly) return healthySignal;
            for (int i = 0; i < cageOccupants.Count; i++)
                if (cageOccupants[i] == -1) return quarantine[i].signal;
            return null;
        }

        private void ShowDestinationHint(ulong client, bool anomaly)
        {
            ReleaseDestinationHint(client);
            var signal = DestinationHint(anomaly);
            if (!signal) return;
            destinationHints.Add(client, signal);
            signal.ServerSetActiveFor(client, true);
        }

        private void ReleaseDestinationHint(ulong client)
        {
            if (destinationHints.Remove(client, out var signal) && signal) signal.ServerSetActiveFor(client, false);
        }
    }
}
