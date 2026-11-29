using DarkFantasy.EventFocus;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Noise;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        [SerializeField] private AudioClip escapeSheepBleat;
        private FrankHunt hunt;
        private NoiseChannel huntNoise;
        private ConveyorInteraction rescueInteraction;
        private BoxCollider rescueCollider;
        private Transform sheepCarrier;
        private Vector3 droppedPosition;
        private float nextBleat;
        private byte lastEscapeBleat;
        private bool sentLoudNoise, navigationTried;
        private ConveyorInteraction portalInteraction;

        private bool HuntAuthority => !NetworkManager.Singleton || !NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsServer;
        private bool Escaping => phase == ConveyorPhase.Escape || phase == ConveyorPhase.Chase;
        internal bool CanRecoverSheep => Escaping && !sheepDelivered && sheep && sheepCarrier == null && rescueCollider && rescueCollider.enabled;

        private void PrepareHunt()
        {
            if (!frank || !frontDoor) return;
            ConfigureHuntGeometry();
            huntNoise = GetComponent<NoiseChannel>() ?? gameObject.AddComponent<NoiseChannel>();
            var relay = GetComponent<NoiseNetworkRelay>() ?? gameObject.AddComponent<NoiseNetworkRelay>();
            relay.ShowDiagnostics = false;
            huntNoise.Confirmed += OnHuntNoise;
            DarkFantasy.Items.StoneImpactAudio.WorldImpact += OnStoneNoise;
        }

        private void ConfigureHuntGeometry()
        {
            hunt = GetComponent<FrankHunt>() ?? gameObject.AddComponent<FrankHunt>();
            var home = houseInterior ? houseInterior.transform : frontDoor.transform.root;
            var front = frontDoor.GetComponentInParent<DoorInteract>();
            var bedroom = houseInterior ? home.TransformPoint(new Vector3(-5.9f, 2.72f, 3.8f))
                : frankWakePoint ? frankWakePoint.position - Vector3.up * .5f : frank.transform.position - Vector3.up * .5f;
            hunt.Configure(frank.transform, home, front, bedroom, chaseSpeed);
            foreach (var interaction in FindObjectsByType<ConveyorInteraction>(FindObjectsInactive.Include))
                if (interaction.gameObject.scene == gameObject.scene && interaction.Action == FarmAction.Portal)
                { portalInteraction = interaction; break; }
        }

#if UNITY_EDITOR
        public UnityEngine.AI.NavMeshData BakeFrankNavigation()
        {
            ConfigureHuntGeometry();
            return hunt.BakeNavigation(HuntBounds());
        }
#endif

        private void MainHuntTick()
        {
            if (!Escaping || !hunt) return;
            bool loud = NoiseExceeded(micLevel, noiseLimit, loudTime, loudSeconds);
            if (loud && !sentLoudNoise)
            {
                sentLoudNoise = true;
                huntNoise.Submit(new NoiseEvent("farm microphone", player.position, Time.timeAsDouble, 1f, NoiseKind.Microphone));
            }
            else if (micLevel <= noiseLimit) sentLoudNoise = false;
            if (!HuntAuthority) return;
            TrackRescuedSheep();
            if (NightCapturePending) return;

            // The authored road trigger is beyond the front door, on its original side of the house.
            if (doorOpen && Time.time >= ignoreChaseUntil &&
                (phase == ConveyorPhase.Escape || NightCaptureConfigured && phase == ConveyorPhase.Chase))
            {
                foreach (var member in partyCheckpoint.Members)
                {
                    if (!IsHuntTarget(member) || member.position.z >= -8f || Mathf.Abs(member.position.y-houseFloorOffset) > 5f) continue;
                    var clue = new Vector3(member.position.x, member.position.y, -8f);
                    if (phase == ConveyorPhase.Escape) StartHuntIfReady(clue, true);
                    else hunt.FollowNightEscapeTrail(clue);
                    break;
                }
            }
            if (phase == ConveyorPhase.Chase)
            {
                hunt.Tick(partyCheckpoint.Members, IsHuntTarget, IsHuntVictimAvailable, BeginFrankGrab, FinishFrankGrab);
                hunt.ApplyPresentation(hunt.Stage, hunt.Attack, hunt.AttackStarted, hunt.Victim, hunt.MissedGrab);
            }
        }

        private bool IsHuntTarget(Transform member) => IsHuntVictimAvailable(member) &&
            !IsNightCaptive(member) && !IsNightExtractionMember(member) && !PlayerActionLocks.Blocks(member);

        private bool IsHuntVictimAvailable(Transform member)
        {
            if (!member || !member.gameObject.activeInHierarchy) return false;
            if (member.TryGetComponent<NetPlayer>(out var net) && net.IsSpawned &&
                (!NetworkManager.Singleton.ConnectedClients.ContainsKey(net.OwnerClientId) || net.Escaped)) return false;
            if (member.TryGetComponent<SkeletonBody>(out var body) && (body.AshDead || !body.HasHead)) return false;
            return !member.TryGetComponent<PlayerRagdoll>(out var ragdoll) || !ragdoll.Dead;
        }

        private void OnHuntNoise(NoiseEvent sound)
        {
            if (!HuntAuthority || !Escaping || !hunt || Time.time < ignoreChaseUntil ||
                rollbackPending || NightCapturePending) return;
            if (Mathf.Abs(sound.Position.y - houseFloorOffset) > 7f || !IsNearEscapeRoute(sound.Position) && !hunt.AwakeForHunt) return;
            if (!EnsureHuntNavigation()) return;
            float strength = hunt.Audible(sound);
            if (sound.Kind == NoiseKind.Microphone && hunt.HasHouseRooms)
            {
                if (strength >= noiseLimit) hunt.HearHouseVoice(sound.Position, Time.timeAsDouble);
                return;
            }
            if (phase == ConveyorPhase.Escape && FrankHunt.CanWake(true, false, strength, noiseLimit, false))
                StartHuntIfReady(sound.Position, false);
            else if (phase == ConveyorPhase.Chase && strength >= noiseLimit) hunt.Hear(sound.Position, strength);
        }

        private void OnStoneNoise(DarkFantasy.Items.StoneImpactAudio source, float strength)
        {
            if (HuntAuthority && Escaping && source.gameObject.scene == gameObject.scene)
                huntNoise.Confirm(new NoiseEvent("stone impact", source.transform.position, Time.timeAsDouble, strength, NoiseKind.Impact));
        }

        private bool IsNearEscapeRoute(Vector3 point) => houseInterior ? InsideHouse(point) ||
            (point.z >= 0 && point.z <= 26 && Mathf.Abs(point.x) < 15) :
            point.z >= 0 && point.z <= 24 && Mathf.Abs(point.x) < 12;

        private bool EnsureHuntNavigation()
        {
            if (navigationTried) return hunt.Ready;
            navigationTried = true;
            return hunt.BuildNavigation(HuntBounds());
        }

        private Bounds HuntBounds()
        {
            var bounds = new Bounds(frontDoor.transform.position, new Vector3(44, 23, 62));
            if (portalInteraction)
            {
                bounds.Encapsulate(portalInteraction.transform.position + new Vector3(22, 14, 15));
                bounds.Encapsulate(portalInteraction.transform.position - new Vector3(22, 14, 15));
            }
            return bounds;
        }

        private void StartHuntIfReady(Vector3 clue, bool trail)
        {
            if (!EnsureHuntNavigation() || !hunt.Wake(clue, trail)) return;
            phase = ConveyorPhase.Chase;
            PresentWake();
            Say("Frank is awake. Can you hear his footsteps?");
        }

        private void BeginNightHousePatrol()
        {
            if (!HuntAuthority || !Escaping || !hunt || !EnsureHuntNavigation() || !hunt.BeginAwakePatrol()) return;
            phase = ConveyorPhase.Chase;
            PresentWake();
        }

        private void PresentWake()
        {
            if (windowFire) windowFire.Ignite();
            if (windowLight) windowLight.enabled = true;
        }

        private void BeginFrankGrab(Transform member)
        {
            if (skeletonWorld && member.TryGetComponent<SkeletonBody>(out var body))
                skeletonWorld.DropHeldItems(body.BodyId);
            if (sheepCarrier == member) DropRescuedSheep();
        }

        private void FinishFrankGrab(Transform member)
        {
            if (!skeletonWorld || !member.TryGetComponent<SkeletonBody>(out var body)) return;
            var skull = skeletonWorld.Installed(body.BodyId, SkeletonSlot.Skull);
            Vector3 impact = skull ? skull.transform.position : body.Socket(SkeletonSlot.Skull).position;
            if (!skeletonWorld.TryKill(body.BodyId, hunt.SkullLaunch(), boostSkullFlight: true)) return;
            PlayFrankContact(member.position, impact, body.BodyId);
            if (sheepRound) sheepRound.SendFrankContact(member.position, impact, body.BodyId);
            if (sheepCarrier == member) DropRescuedSheep();
            RecordFrankDefeat(body);
        }

        internal void PlayFrankContact(Vector3 feet, Vector3 impact, ulong victimId)
        {
            var body = skeletonWorld ? skeletonWorld.Body(victimId) : null;
            hunt?.PlayContact(feet, impact, body ? body.PlayerView : null);
        }

        private void AttachRescuedSheep(Transform carrier)
        {
            sheepCarrier = carrier;
            nextBleat = Time.time + 18f;
            PrepareRescueInteraction();
            rescueCollider.enabled = false;
            sheep.transform.SetParent(carrier == player && carryAnchor ? carryAnchor : null, true);
            TrackRescuedSheep();
        }

        private void PrepareRescueInteraction()
        {
            if (rescueInteraction && rescueInteraction.gameObject == sheep) return;
            rescueInteraction = sheep.AddComponent<ConveyorInteraction>();
            rescueInteraction.Configure(FarmAction.RecoverSheep, "Pick up the sheep", this);
            rescueCollider = sheep.AddComponent<BoxCollider>();
            rescueCollider.isTrigger = true;
            rescueCollider.size = new Vector3(.75f, 1.1f, 1.1f);
            rescueCollider.center = Vector3.up * .55f;
            rescueCollider.enabled = false;
        }

        private void TrackRescuedSheep()
        {
            if (!sheep || sheepDelivered) return;
            if (sheepCarrier == null)
            {
                if (rescueCollider && !rescueCollider.enabled) DropRescuedSheep();
                return;
            }
            if (HuntAuthority && !IsConnectedCarrier(sheepCarrier))
            {
                DropRescuedSheep();
                return;
            }
            var offset = new Vector3(.7f, -1.4f, 2.2f);
            var facing = Quaternion.Euler(0, 90, 0);
            if (sheepCarrier == player && carryAnchor)
                sheep.transform.SetLocalPositionAndRotation(offset, facing);
            else
                sheep.transform.SetPositionAndRotation(sheepCarrier.TransformPoint(new Vector3(.7f, .15f, 1.4f)), sheepCarrier.rotation * facing);
            droppedPosition = sheepCarrier.position;
            if (!Escaping || !HuntAuthority || Time.time < nextBleat || !IsNearEscapeRoute(droppedPosition)) return;
            nextBleat = Time.time + 18f;
            SheepCried(1f);
        }

        private bool IsConnectedCarrier(Transform carrier)
        {
            if (!carrier || !carrier.gameObject.activeInHierarchy) return false;
            return !carrier.TryGetComponent<NetPlayer>(out var net) || !net.IsSpawned ||
                NetworkManager.Singleton.ConnectedClients.ContainsKey(net.OwnerClientId);
        }

        private void DropRescuedSheep(Vector3? at = null)
        {
            if (!sheep) return;
            var point = at ?? (sheepCarrier ? sheepCarrier.position : droppedPosition);
            if (Physics.Raycast(point + Vector3.up * .15f, Vector3.down, out var floor, 1.1f, ~0, QueryTriggerInteraction.Ignore))
                point.y = floor.point.y;
            sheepCarrier = null;
            droppedPosition = point;
            PlaceDroppedSheep(point);
            SheepCried(.85f);
        }

        private void PlaceDroppedSheep(Vector3 point, bool canPickUp = true)
        {
            PrepareRescueInteraction();
            sheep.transform.SetParent(null, true);
            sheep.transform.SetPositionAndRotation(point, Quaternion.identity);
            rescueCollider.enabled = canPickUp;
        }

        private void SheepCried(float strength)
        {
            lastEscapeBleat = FarmAudio.NextBleat(lastEscapeBleat);
            PlayRemoteBleat(sheep.transform.position, lastEscapeBleat);
            huntNoise?.Confirm(new NoiseEvent("released sheep", sheep.transform.position, Time.timeAsDouble, strength, NoiseKind.Creature));
            if (sheepRound) sheepRound.PlayEscapeBleat(sheep.transform.position, lastEscapeBleat);
        }

        internal void PlayRemoteBleat(Vector3 position, byte variant)
        {
            var selected = FarmAudio.Bleat(variant, escapeSheepBleat);
            if (selected) AudioSource.PlayClipAtPoint(selected, position, .7f);
        }

        internal void InteractFrom(FarmAction action, ConveyorPlayerInteraction actor)
        {
            if (NightCaptureConfigured && action == FarmAction.Ritual)
            {
                UseNightRitualSeal(actor);
                return;
            }
            if (actor && !HuntAuthority && (Escaping || phase == ConveyorPhase.Hub && action == FarmAction.Portal) &&
                (action == FarmAction.Key || action == FarmAction.Exit || action == FarmAction.Portal || action == FarmAction.RecoverSheep))
            {
                if (sheepRound) sheepRound.RequestEscapeInteraction(action);
                return;
            }
            if (action == FarmAction.RecoverSheep)
            {
                if (HuntAuthority && actor && CanRecoverSheep && actor.CanReach(sheep.transform, rescueCollider) &&
                    actor.TryGetComponent<SkeletonBody>(out var body) && body.CanInteract && body.ArmCount >= 2)
                {
                    AttachRescuedSheep(actor.transform);
                    Say("You have the sheep again.");
                }
                return;
            }
            if (action == FarmAction.Portal)
            {
                EnterHuntPortal(actor ? actor.transform : player);
                return;
            }
            Interact(action);
        }

        internal void RemoteEscapeInteraction(FarmAction action, Transform sender)
        {
            if (HuntAuthority && NightCaptureConfigured && action == FarmAction.Ritual)
            {
                if (sender && sender.TryGetComponent<ConveyorPlayerInteraction>(out var ritualActor))
                    UseNightRitualSeal(ritualActor);
                return;
            }
            if (!HuntAuthority || !Escaping && !(phase == ConveyorPhase.Hub && action == FarmAction.Portal) || !IsHuntTarget(sender) || !sender.TryGetComponent<ConveyorPlayerInteraction>(out var actor)) return;
            var target = action switch
            {
                FarmAction.Key when !hasKey => key,
                FarmAction.Exit when hasKey => frontDoor,
                FarmAction.Portal when portalInteraction => portalInteraction.gameObject,
                FarmAction.RecoverSheep when CanRecoverSheep => sheep,
                _ => null
            };
            if (!target) return;
            var collider = action == FarmAction.RecoverSheep ? rescueCollider : target.GetComponentInChildren<Collider>();
            if (!collider || !actor.CanReach(target.transform, collider)) return;
            InteractFrom(action, actor);
        }

        internal FarmSheepRound.HuntState CaptureHuntState() => new()
        {
            Phase = phase,
            Stage = hunt ? hunt.Stage : FrankHuntStage.Asleep,
            Attack = hunt ? hunt.Attack : DarkFantasy.Frank.FrankAttack.None,
            AttackStarted = hunt ? hunt.AttackStarted : 0d,
            MissedGrab = hunt && hunt.MissedGrab,
            Victim = hunt && hunt.Victim && hunt.Victim.TryGetComponent<NetPlayer>(out var victim)
                ? victim.OwnerClientId : FarmSheepRound.Nobody,
            HasKey = hasKey,
            DoorOpen = doorOpen,
            HasSheep = sheep,
            SheepDelivered = sheepDelivered,
            LeftCaptive = leftCaptive,
            FrankActive = frank && frank.activeSelf,
            Carrier = sheepCarrier && sheepCarrier.TryGetComponent<NetPlayer>(out var net) ? net.OwnerClientId : FarmSheepRound.Nobody,
            FrankPosition = frank ? frank.transform.position : Vector3.zero,
            FrankRotation = frank ? frank.transform.rotation : Quaternion.identity,
            SheepPosition = sheep && phase == ConveyorPhase.Complete ? sheep.transform.position : droppedPosition
        };

        internal void ApplyHuntState(FarmSheepRound.HuntState state, Transform carrier, Transform victim)
        {
            bool starting = phase < ConveyorPhase.Escape;
            if (starting && (state.Phase == ConveyorPhase.Escape || state.Phase == ConveyorPhase.Chase))
            {
                ApplyNightLighting();
                FarmAudio.World("Latch", sorting.IntakePosition);
                if (surfaceGreeting) surfaceGreeting.SetActive(false);
            }
            if (phase != state.Phase)
            {
                phase = state.Phase;
                if (state.Stage != FrankHuntStage.Asleep) PresentWake();
                else
                {
                    if (windowFire) windowFire.Extinguish();
                    if (windowLight) windowLight.enabled = false;
                }
                if (phase == ConveyorPhase.Hub)
                {
                    StopMic();
                    sun.intensity = .35f;
                    if (state.SheepDelivered) Say(state.LeftCaptive ? AbandonedCaptiveNotice : HubRitualNotice, 12f);
                }
            }
            if (state.SheepDelivered && !sheepDelivered && Escaping) Say(SheepDeliveredNotice);
            sheepDelivered = state.SheepDelivered;
            leftCaptive = state.LeftCaptive;
            hasKey = state.HasKey;
            if (key && key.activeSelf == hasKey) key.SetActive(!hasKey);
            if (doorOpen != state.DoorOpen)
            {
                doorOpen = state.DoorOpen;
                SetFrontDoorOpen(doorOpen);
            }
            if (state.HasSheep)
            {
                if (!sheep) sheep = sorting.AnimalVisual(7);
                if (sheep)
                {
                    sheep.SetActive(true);
                    if (carrier)
                    {
                        if (carrier != sheepCarrier) AttachRescuedSheep(carrier);
                        TrackRescuedSheep();
                    }
                    else
                    {
                        sheepCarrier = null;
                        PlaceDroppedSheep(state.SheepPosition, !sheepDelivered && phase != ConveyorPhase.Complete);
                    }
                }
            }
            else if (sheep)
            {
                sheep.SetActive(false);
                sheep = null;
                sheepCarrier = null;
            }
            if (!frank) return;
            // The capture clock drives the lunge on both peers. Smoothing snapshots would announce the reveal late.
            if (sheepRound && sheepRound.NightCapture.Stage is NightCaptureStage.Grabbed or NightCaptureStage.Escorting)
                return;
            bool show = state.FrankActive;
            if (frank.activeSelf != show || starting)
            {
                frank.transform.SetPositionAndRotation(state.FrankPosition, state.FrankRotation);
                frank.SetActive(show);
            }
            if (!show) { hunt?.ReleaseGrab(); return; }
            float blend = 1f - Mathf.Exp(-18f * Time.deltaTime);
            frank.transform.SetPositionAndRotation(Vector3.Lerp(frank.transform.position, state.FrankPosition, blend),
                Quaternion.Slerp(frank.transform.rotation, state.FrankRotation, blend));
            hunt?.ApplyPresentation(state.Stage, state.Attack, state.AttackStarted, victim, state.MissedGrab);
        }

        private void EnterHuntPortal(Transform member)
        {
            if (!HuntAuthority || !member) return;
            if (NightCaptureConfigured)
            {
                EnterNightExtraction(member);
                return;
            }
            if (phase != ConveyorPhase.Hub)
            {
                if (!Escaping || !sheep || sheepCarrier != member)
                {
                    Say("Pick up the sheep and bring it to the portal first.");
                    return;
                }
                phase = ConveyorPhase.Hub;
                StopMic();
                frank.SetActive(false);
                hunt?.ResetHunt();
                sun.intensity = .35f;
            }
            PlayPersonalFarmCue(FarmCue.Portal, member);
            if (member.TryGetComponent<NetPlayer>(out var net) && net.IsSpawned)
                net.Teleport(hubSpawn.position, hubSpawn.rotation);
            else if (member == player)
            {
                Teleport(hubSpawn.position);
                player.rotation = hubSpawn.rotation;
                var look = player.GetComponent<PlayerBodyMover>();
                look.BeginRecoveryLook(hubSpawn.rotation);
                look.EndRecoveryLook();
            }
            Say("Home. Put the sheep in the circle and finish the ritual.");
        }
    }
}
